using System;
using System.Net.Http;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Microsoft.Win32;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Input;
using MITMConnect.Helpers;
using MITMConnect.Services;
using Timer = System.Timers.Timer;

namespace MITMConnect.ViewModels
{
    public class GoogleIpItem : ViewModelBase
    {
        private string ip = string.Empty;
        private string latencyText = "Not Tested";
        private long latencyMs = 99999;
        private bool isSelected;
        private bool isTesting;

        public string Ip
        {
            get => ip;
            set => SetProperty(ref ip, value);
        }

        public string LatencyText
        {
            get => latencyText;
            set => SetProperty(ref latencyText, value);
        }

        public long LatencyMs
        {
            get => latencyMs;
            set => SetProperty(ref latencyMs, value);
        }

        public bool IsSelected
        {
            get => isSelected;
            set => SetProperty(ref isSelected, value);
        }

        public bool IsTesting
        {
            get => isTesting;
            set => SetProperty(ref isTesting, value);
        }
    }

    public class DnsServerItem : ViewModelBase
    {
        private string name = string.Empty;
        private string dohUrl = string.Empty;
        private string testIp = string.Empty;
        private string latencyText = "Not Tested";
        private long latencyMs = 99999;
        private bool isSelected;
        private bool isTesting;

        public string Name
        {
            get => name;
            set => SetProperty(ref name, value);
        }

        public string DohUrl
        {
            get => dohUrl;
            set => SetProperty(ref dohUrl, value);
        }

        /// <summary>IP address of the DNS server for TCP latency testing on port 443</summary>
        public string TestIp
        {
            get => testIp;
            set => SetProperty(ref testIp, value);
        }

        public string LatencyText
        {
            get => latencyText;
            set => SetProperty(ref latencyText, value);
        }

        public long LatencyMs
        {
            get => latencyMs;
            set => SetProperty(ref latencyMs, value);
        }

        public bool IsSelected
        {
            get => isSelected;
            set => SetProperty(ref isSelected, value);
        }

        public bool IsTesting
        {
            get => isTesting;
            set => SetProperty(ref isTesting, value);
        }
    }

    public class MainViewModel : ViewModelBase, IDisposable
    {
        private const string DefaultConfigResourceName = "MITMConnect.Resources.DefaultConfig.json";
        private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

        private readonly ICoreService coreService;
        private readonly ICertificateService certService;
        private readonly Timer monitorTimer;

        private bool isConnected;
        private bool isConnecting;
        private string statusText = "SYSTEM STANDBY";
        private string logText = "Ready to route traffic";
        private string dlSpeedText = "0 B/s";
        private string ulSpeedText = "0 B/s";
        private string dlTotalText = "Total: 0 B";
        private string ulTotalText = "Total: 0 B";
        private string pingText = "-- ms";
        private string jsonConfigText = string.Empty;
        private string trayToolTipText = "MITMConnect — Disconnected";
        private string trayToggleHeader = "Connect";

        private int proxyPort = 10808;
        private string selectedLogLevel = "warning";
        private bool dnsLogEnabled;
        private bool isGoogleIpSwitcherEnabled;
        private bool accessLogEnabled;

        private string customDnsUrl = string.Empty;
        private bool isUpdatingConfig;

        private string diagInternetStatus = "Not Run";
        private string diagCoreStatus = "Not Run";
        private string diagPortStatus = "Not Run";
        private string diagCertStatus = "Not Run";
        private string diagProxyStatus = "Not Run";
        private bool isDiagnosing;
        private bool showRepairButton;
        private string diagnosticsLogs = "Network environment not checked yet. Press 'DIAGNOSE NOW' to begin scan.";

        private long previousBytesReceived;
        private long previousBytesSent;
        private long totalSessionBytesReceived;
        private long totalSessionBytesSent;

        private readonly Queue<long> dlHistory = new Queue<long>(new long[50]);
        private readonly Queue<long> ulHistory = new Queue<long>(new long[50]);

        private bool isMonitoring;
        private bool isDisposed;

        public event Action<long, long>? TrafficUpdated;

        private string CoreFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
        private string ConfigPath => Path.Combine(CoreFolder, "MITM-DomainFronting.json");

        public string DiagInternetStatus
        {
            get => diagInternetStatus;
            set => SetProperty(ref diagInternetStatus, value);
        }

        public string DiagCoreStatus
        {
            get => diagCoreStatus;
            set => SetProperty(ref diagCoreStatus, value);
        }

        public string DiagPortStatus
        {
            get => diagPortStatus;
            set => SetProperty(ref diagPortStatus, value);
        }

        public string DiagCertStatus
        {
            get => diagCertStatus;
            set => SetProperty(ref diagCertStatus, value);
        }

        public string DiagProxyStatus
        {
            get => diagProxyStatus;
            set => SetProperty(ref diagProxyStatus, value);
        }

        public bool IsDiagnosing
        {
            get => isDiagnosing;
            set => SetProperty(ref isDiagnosing, value);
        }

        public bool ShowRepairButton
        {
            get => showRepairButton;
            set => SetProperty(ref showRepairButton, value);
        }

        public string DiagnosticsLogs
        {
            get => diagnosticsLogs;
            set => SetProperty(ref diagnosticsLogs, value);
        }

        public bool IsUpdatingConfig
        {
            get => isUpdatingConfig;
            set => SetProperty(ref isUpdatingConfig, value);
        }

        public ObservableCollection<GoogleIpItem> GoogleIps { get; }
        public ObservableCollection<DnsServerItem> DnsServers { get; }
        public List<string> LogLevels { get; } = new List<string> { "debug", "info", "warning", "error", "none" };

        public string CustomDnsUrl
        {
            get => customDnsUrl;
            set => SetProperty(ref customDnsUrl, value);
        }

        public ICommand ToggleConnectionCommand { get; }
        public ICommand SaveSettingsCommand { get; }
        public ICommand RestoreDefaultCommand { get; }
        public ICommand UninstallCertCommand { get; }
        public ICommand OpenTelegramCommand { get; }
        
        public ICommand SaveEasySettingsCommand { get; }
        public ICommand TestGoogleIpsCommand { get; }
        public ICommand SelectGoogleIpCommand { get; }
        public ICommand ClearLogsCommand { get; }
        public ICommand SmartSelectGoogleIpCommand { get; }
        public ICommand RunDiagnosticsCommand { get; }
        public ICommand AutoFixDiagnosticsCommand { get; }
        public ICommand UpdateConfigFromGithubCommand { get; }

        public ICommand TestDnsServersCommand { get; }
        public ICommand SelectDnsCommand { get; }
        public ICommand SmartSelectDnsCommand { get; }
        public ICommand ApplyCustomDnsCommand { get; }

        public MainViewModel() : this(new CoreService(), new CertificateService())
        {
        }

        public MainViewModel(ICoreService coreService, ICertificateService certService)
        {
            this.coreService = coreService;
            this.certService = certService;

            DnsServers = new ObservableCollection<DnsServerItem>
            {
                new DnsServerItem { Name = "Cloudflare", DohUrl = "https://1.1.1.1/dns-query", TestIp = "1.1.1.1" },
                new DnsServerItem { Name = "Cloudflare Alt", DohUrl = "https://1.0.0.1/dns-query", TestIp = "1.0.0.1" },
                new DnsServerItem { Name = "Cloudflare Family", DohUrl = "https://1.1.1.3/dns-query", TestIp = "1.1.1.3" },
                new DnsServerItem { Name = "Google DNS", DohUrl = "https://8.8.8.8/dns-query", TestIp = "8.8.8.8" },
                new DnsServerItem { Name = "Google DNS Alt", DohUrl = "https://8.8.4.4/dns-query", TestIp = "8.8.4.4" },
                new DnsServerItem { Name = "Quad9", DohUrl = "https://9.9.9.9/dns-query", TestIp = "9.9.9.9" },
                new DnsServerItem { Name = "Quad9 Alt", DohUrl = "https://149.112.112.112/dns-query", TestIp = "149.112.112.112" },
                new DnsServerItem { Name = "OpenDNS", DohUrl = "https://208.67.222.222/dns-query", TestIp = "208.67.222.222" },
                new DnsServerItem { Name = "AdGuard", DohUrl = "https://94.140.14.140/dns-query", TestIp = "94.140.14.140" },
                new DnsServerItem { Name = "DNS.SB", DohUrl = "https://185.222.222.222/dns-query", TestIp = "185.222.222.222" },
                new DnsServerItem { Name = "Mullvad DNS", DohUrl = "https://194.242.2.2/dns-query", TestIp = "194.242.2.2" },
                new DnsServerItem { Name = "NordVPN DNS", DohUrl = "https://103.86.96.100/dns-query", TestIp = "103.86.96.100" },
                new DnsServerItem { Name = "CleanBrowsing", DohUrl = "https://185.228.168.168/dns-query", TestIp = "185.228.168.168" },
                new DnsServerItem { Name = "Comodo DNS", DohUrl = "https://8.26.56.26/dns-query", TestIp = "8.26.56.26" },
                new DnsServerItem { Name = "Avast DNS", DohUrl = "https://5.2.75.75/dns-query", TestIp = "5.2.75.75" },
            };

            GoogleIps = new ObservableCollection<GoogleIpItem>
            {
                new GoogleIpItem { Ip = "216.239.38.120" },
                new GoogleIpItem { Ip = "142.250.180.14" },
                new GoogleIpItem { Ip = "172.217.18.99" },
                new GoogleIpItem { Ip = "172.217.16.142" },
                new GoogleIpItem { Ip = "142.250.185.142" },
                new GoogleIpItem { Ip = "216.58.212.142" },
                new GoogleIpItem { Ip = "142.251.36.46" },
                new GoogleIpItem { Ip = "142.250.186.46" }
            };

            ToggleConnectionCommand = new RelayCommand(async () => await ToggleConnectionAsync());
            SaveSettingsCommand = new RelayCommand(SaveSettings);
            RestoreDefaultCommand = new RelayCommand(RestoreDefault);
            UninstallCertCommand = new RelayCommand(async () => await UninstallCertAsync());
            OpenTelegramCommand = new RelayCommand(OpenTelegram);

            SaveEasySettingsCommand = new RelayCommand(SaveEasySettings);
            TestGoogleIpsCommand = new RelayCommand(async () => await TestGoogleIpsAsync());
            SelectGoogleIpCommand = new RelayCommand(obj => SelectGoogleIp(obj as GoogleIpItem));
            ClearLogsCommand = new RelayCommand(ClearLogs);
            SmartSelectGoogleIpCommand = new RelayCommand(async () => await SmartSelectGoogleIpAsync());
            RunDiagnosticsCommand = new RelayCommand(async () => await RunDiagnosticsAsync());
            AutoFixDiagnosticsCommand = new RelayCommand(async () => await AutoFixDiagnosticsAsync());
            UpdateConfigFromGithubCommand = new RelayCommand(async () => await UpdateConfigFromGithubAsync());

            TestDnsServersCommand = new RelayCommand(async () => await TestDnsServersAsync());
            SelectDnsCommand = new RelayCommand(obj => SelectDns(obj as DnsServerItem));
            SmartSelectDnsCommand = new RelayCommand(async () => await SmartSelectDnsAsync());
            ApplyCustomDnsCommand = new RelayCommand(() => ApplyCustomDns());

            try
            {
                if (!Directory.Exists(CoreFolder)) Directory.CreateDirectory(CoreFolder);
                if (!File.Exists(ConfigPath)) File.WriteAllText(ConfigPath, LoadDefaultConfig());
                JsonConfigText = File.ReadAllText(ConfigPath);
                
                LoadSettingsFromJson();
            }
            catch (Exception ex)
            {
                UpdateLog($"Initialization error: {ex.Message}");
            }

            monitorTimer = new Timer(1000);
            monitorTimer.Elapsed += MonitorTimer_Elapsed;

            NetworkChange.NetworkAvailabilityChanged += NetworkChange_NetworkAvailabilityChanged;
        }

        #region Properties

        public bool IsConnected
        {
            get => isConnected;
            set
            {
                if (SetProperty(ref isConnected, value))
                {
                    UpdateStatusAndTray();
                }
            }
        }

        public bool IsConnecting
        {
            get => isConnecting;
            set
            {
                if (SetProperty(ref isConnecting, value))
                {
                    UpdateStatusAndTray();
                }
            }
        }

        public string StatusText
        {
            get => statusText;
            set => SetProperty(ref statusText, value);
        }

        public string LogText
        {
            get => logText;
            set => SetProperty(ref logText, value);
        }

        public string DlSpeedText
        {
            get => dlSpeedText;
            set => SetProperty(ref dlSpeedText, value);
        }

        public string UlSpeedText
        {
            get => ulSpeedText;
            set => SetProperty(ref ulSpeedText, value);
        }

        public string DlTotalText
        {
            get => dlTotalText;
            set => SetProperty(ref dlTotalText, value);
        }

        public string UlTotalText
        {
            get => ulTotalText;
            set => SetProperty(ref ulTotalText, value);
        }

        public string PingText
        {
            get => pingText;
            set => SetProperty(ref pingText, value);
        }

        public string JsonConfigText
        {
            get => jsonConfigText;
            set => SetProperty(ref jsonConfigText, value);
        }

        public string TrayToolTipText
        {
            get => trayToolTipText;
            set => SetProperty(ref trayToolTipText, value);
        }

        public string TrayToggleHeader
        {
            get => trayToggleHeader;
            set => SetProperty(ref trayToggleHeader, value);
        }

        public int ProxyPort
        {
            get => proxyPort;
            set => SetProperty(ref proxyPort, value);
        }

        public string SelectedLogLevel
        {
            get => selectedLogLevel;
            set => SetProperty(ref selectedLogLevel, value);
        }

        public bool DnsLogEnabled
        {
            get => dnsLogEnabled;
            set => SetProperty(ref dnsLogEnabled, value);
        }

        public bool IsGoogleIpSwitcherEnabled
        {
            get => isGoogleIpSwitcherEnabled;
            set
            {
                if (SetProperty(ref isGoogleIpSwitcherEnabled, value))
                {
                }
            }
        }

        public bool AccessLogEnabled
        {
            get => accessLogEnabled;
            set => SetProperty(ref accessLogEnabled, value);
        }

        public Queue<long> DlHistory => dlHistory;
        public Queue<long> UlHistory => ulHistory;

        #endregion

        #region Settings & Google IP Logic

        private void LoadSettingsFromJson()
        {
            try
            {
                if (string.IsNullOrEmpty(JsonConfigText)) return;
                var root = JsonNode.Parse(JsonConfigText);
                if (root == null) return;

                var portVal = root["inbounds"]?[0]?["port"]?.GetValue<int>();
                if (portVal.HasValue) proxyPort = portVal.Value;

                var levelVal = root["log"]?["loglevel"]?.GetValue<string>();
                if (levelVal != null) selectedLogLevel = levelVal;

                var dnsLogVal = root["log"]?["dnsLog"]?.GetValue<bool>();
                if (dnsLogVal.HasValue) dnsLogEnabled = dnsLogVal.Value;

                var accessVal = root["log"]?["access"]?.GetValue<string>();
                accessLogEnabled = accessVal != "none";

                var selectedIp = root["dns"]?["hosts"]?["google-main-services.redirect"]?.GetValue<string>();
                isGoogleIpSwitcherEnabled = selectedIp != null;
                OnPropertyChanged(nameof(IsGoogleIpSwitcherEnabled));

                if (selectedIp != null)
                {
                    foreach (var item in GoogleIps)
                    {
                        item.IsSelected = (item.Ip == selectedIp);
                    }
                }

                if (root["dns"]?["servers"] is JsonArray dnsServers)
                {
                    foreach (var server in dnsServers)
                    {
                        if (server is not JsonObject serverObj) continue;
                        if (serverObj["tag"]?.GetValue<string>() == "no-filter-dns")
                        {
                            var activeDnsAddress = serverObj["address"]?.GetValue<string>();
                            if (activeDnsAddress != null)
                            {
                                string matchUrl = activeDnsAddress.Replace("h2c://", "https://");
                                foreach (var dns in DnsServers)
                                {
                                    dns.IsSelected = (dns.DohUrl == matchUrl);
                                }
                            }
                            break;
                        }
                    }
                }

                OnPropertyChanged(nameof(ProxyPort));
                OnPropertyChanged(nameof(SelectedLogLevel));
                OnPropertyChanged(nameof(DnsLogEnabled));
                OnPropertyChanged(nameof(AccessLogEnabled));
            }
            catch (Exception ex)
            {
                UpdateLog($"Error parsing settings from JSON: {ex.Message}");
            }
        }

        private void SaveEasySettings()
        {
            if (IsConnected || IsConnecting)
            {
                MessageBox.Show(
                    "Please disconnect before changing settings.",
                    "Disconnect First",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                var root = JsonNode.Parse(JsonConfigText);
                if (root == null) return;

                if (root["inbounds"]?[0] is JsonObject inbound)
                {
                    inbound["port"] = ProxyPort;
                }

                if (root["log"] is JsonObject log)
                {
                    log["loglevel"] = SelectedLogLevel;
                    log["dnsLog"] = DnsLogEnabled;
                    log["access"] = AccessLogEnabled ? "access.log" : "none";
                }

                if (root["dns"]?["hosts"] is JsonObject hosts)
                {
                    if (IsGoogleIpSwitcherEnabled)
                    {
                        var selectedIp = GoogleIps.FirstOrDefault(x => x.IsSelected)?.Ip ?? "216.239.38.120";
                        hosts["google-main-services.redirect"] = selectedIp;
                    }
                    else
                    {
                        hosts.Remove("google-main-services.redirect");
                    }
                }

                JsonConfigText = root.ToString();
                File.WriteAllText(ConfigPath, JsonConfigText);

                MessageBox.Show("Settings saved and applied successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task TestGoogleIpsAsync()
        {
            var tasks = GoogleIps.Select(async item =>
            {
                item.IsTesting = true;
                item.LatencyText = "Testing...";
                long latency = await CheckTcpLatencyAsync(item.Ip, 443);
                item.LatencyMs = latency != -1 ? latency : 99999;
                item.LatencyText = latency != -1 ? $"{latency} ms" : "Timeout";
                item.IsTesting = false;
            });

            await Task.WhenAll(tasks);
        }

        private void ApplyGoogleIp(GoogleIpItem selectedItem)
        {
            var root = JsonNode.Parse(JsonConfigText);
            if (root == null) return;

            if (root["dns"]?["hosts"] is JsonObject hosts)
            {
                hosts["google-main-services.redirect"] = selectedItem.Ip;
            }

            JsonConfigText = root.ToString();
            File.WriteAllText(ConfigPath, JsonConfigText);

            foreach (var item in GoogleIps)
            {
                item.IsSelected = (item.Ip == selectedItem.Ip);
            }
        }

        private void SelectGoogleIp(GoogleIpItem? selectedItem)
        {
            if (selectedItem == null) return;

            if (IsConnected || IsConnecting)
            {
                MessageBox.Show(
                    "Please disconnect before changing the Google IP.",
                    "Disconnect First",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                ApplyGoogleIp(selectedItem);
                MessageBox.Show($"Google IP switched to {selectedItem.Ip} successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to switch IP: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task SmartSelectGoogleIpAsync()
        {
            UpdateLog("Smart IP selection started. Testing Google IPs...");
            
            await TestGoogleIpsAsync();

            var bestItem = GoogleIps
                .Where(x => x.LatencyMs != 99999)
                .OrderBy(x => x.LatencyMs)
                .FirstOrDefault();

            if (bestItem == null)
            {
                UpdateLog("Smart IP select failed: All Google IPs timed out. Check internet.");
                MessageBox.Show(
                    "All tested Google IPs timed out. Please check your internet connection and try again.",
                    "No Response",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            UpdateLog($"Smart IP selection found fastest server: {bestItem.Ip} ({bestItem.LatencyMs} ms)");

            try
            {
                bool wasActive = IsConnected || IsConnecting;
                if (wasActive)
                {
                    UpdateLog("Disconnecting core to apply new IP...");
                    await DisconnectProxyAsync();
                }

                ApplyGoogleIp(bestItem);

                if (wasActive)
                {
                    UpdateLog("Seamlessly reconnecting proxy on fastest IP...");
                    await ConnectProxyAsync();
                }
                else
                {
                    MessageBox.Show(
                        $"Fastest IP ({bestItem.Ip} — {bestItem.LatencyMs} ms) was selected and applied successfully!",
                        "Smart IP Select Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                UpdateLog($"Smart Select Error: {ex.Message}");
                MessageBox.Show($"Failed to apply smart IP: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #region DNS Server Methods

        private static readonly Lazy<HttpClient> _dohTestClient = new(() =>
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(6) };
        });

        private async Task TestDnsServersAsync()
        {
            var semaphore = new SemaphoreSlim(4);

            var tasks = DnsServers.Select(async item =>
            {
                await semaphore.WaitAsync();
                try
                {
                    item.IsTesting = true;
                    item.LatencyText = "Testing...";

                    long bestDoh = -1;
                    for (int attempt = 0; attempt < 2; attempt++)
                    {
                        long dohLatency = await TestDohLatencyAsync(item.TestIp);
                        if (dohLatency != -1)
                        {
                            bestDoh = bestDoh == -1 ? dohLatency : Math.Min(bestDoh, dohLatency);
                            break; // First success is enough
                        }
                        if (attempt == 0) await Task.Delay(300); // Brief pause before retry
                    }

                    if (bestDoh != -1)
                    {
                        item.LatencyMs = bestDoh;
                        item.LatencyText = $"{bestDoh} ms ✓";
                    }
                    else
                    {
                        long bestTcp = -1;
                        for (int attempt = 0; attempt < 2; attempt++)
                        {
                            long tcpLatency = await CheckTcpLatencyAsync(item.TestIp, 443);
                            if (tcpLatency != -1)
                            {
                                bestTcp = bestTcp == -1 ? tcpLatency : Math.Min(bestTcp, tcpLatency);
                                break;
                            }
                            if (attempt == 0) await Task.Delay(200);
                        }

                        if (bestTcp != -1)
                        {
                            item.LatencyMs = bestTcp + 50000;
                            item.LatencyText = $"{bestTcp} ms ⚠ DoH Blocked";
                        }
                        else
                        {
                            item.LatencyMs = 99999;
                            item.LatencyText = "❌ Blocked";
                        }
                    }

                    item.IsTesting = false;
                }
                finally
                {
                    semaphore.Release();
                }
            });

            await Task.WhenAll(tasks);
        }

        /// <summary>
        /// Sends a real DNS-over-HTTPS query using a shared HttpClient for consistent results.
        /// </summary>
        private async Task<long> TestDohLatencyAsync(string dnsIp)
        {
            try
            {
                var client = _dohTestClient.Value;

                string dnsQuery = "AAABAAABAAAAAAAAB2V4YW1wbGUDY29tAAABAAE";

                var request = new HttpRequestMessage(HttpMethod.Get, $"https://{dnsIp}/dns-query?dns={dnsQuery}");
                request.Headers.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/dns-message"));

                var sw = Stopwatch.StartNew();
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var response = await client.SendAsync(request, cts.Token).ConfigureAwait(false);
                sw.Stop();

                if ((int)response.StatusCode < 500)
                    return sw.ElapsedMilliseconds;

                return -1;
            }
            catch
            {
                return -1;
            }
        }


        private void ApplyDnsToConfig(string dnsIp, string dohUrl)
        {
            var root = JsonNode.Parse(JsonConfigText);
            if (root == null) return;

            string h2cAddress = $"h2c://{dnsIp}/dns-query";

            if (root["dns"]?["servers"] is JsonArray servers)
            {
                foreach (var server in servers)
                {
                    if (server is not JsonObject serverObj) continue;
                    if (serverObj["tag"]?.GetValue<string>() == "no-filter-dns")
                    {
                        serverObj["address"] = h2cAddress;
                        break;
                    }
                }
            }

            if (root["dns"]?["hosts"] is JsonObject hosts)
            {
                hosts["dns.redirect"] = new JsonArray(dnsIp);
            }

            JsonConfigText = root.ToString();
            File.WriteAllText(ConfigPath, JsonConfigText);

            UpdateLog($"DNS server changed to: {dnsIp} ({dohUrl})");
        }

        private void SelectDns(DnsServerItem? selectedItem)
        {
            if (selectedItem == null) return;

            if (IsConnected || IsConnecting)
            {
                MessageBox.Show(
                    "Please disconnect before changing the DNS server.",
                    "Disconnect First",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            try
            {
                ApplyDnsToConfig(selectedItem.TestIp, selectedItem.DohUrl);
                foreach (var item in DnsServers) item.IsSelected = (item.DohUrl == selectedItem.DohUrl);
                MessageBox.Show($"DNS switched to {selectedItem.Name} successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to switch DNS: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task SmartSelectDnsAsync()
        {
            UpdateLog("Smart DNS selection started. Testing all DNS servers...");
            await TestDnsServersAsync();

            var bestItem = DnsServers
                .Where(x => x.LatencyMs != 99999)
                .OrderBy(x => x.LatencyMs)
                .FirstOrDefault();

            if (bestItem == null)
            {
                UpdateLog("Smart DNS select failed: All DNS servers timed out or blocked.");
                MessageBox.Show(
                    "All DNS servers are blocked or timed out on your network.\nTry entering a custom DNS URL manually.",
                    "No Response",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            UpdateLog($"Smart DNS selection found fastest: {bestItem.Name} ({bestItem.LatencyMs} ms)");

            try
            {
                bool wasActive = IsConnected || IsConnecting;
                if (wasActive)
                {
                    UpdateLog("Disconnecting core to apply new DNS...");
                    await DisconnectProxyAsync();
                }

                ApplyDnsToConfig(bestItem.TestIp, bestItem.DohUrl);
                foreach (var item in DnsServers) item.IsSelected = (item.DohUrl == bestItem.DohUrl);

                if (wasActive)
                {
                    UpdateLog("Reconnecting proxy with fastest DNS...");
                    await ConnectProxyAsync();
                }
                else
                {
                    MessageBox.Show(
                        $"Fastest DNS ({bestItem.Name} — {bestItem.LatencyMs} ms) selected and applied!",
                        "Smart DNS Select Success",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                UpdateLog($"Smart DNS Select Error: {ex.Message}");
                MessageBox.Show($"Failed to apply DNS: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ApplyCustomDns()
        {
            if (string.IsNullOrWhiteSpace(CustomDnsUrl))
            {
                MessageBox.Show("Please enter a valid DNS-over-HTTPS URL.", "Invalid URL", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before changing the DNS server.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string url = CustomDnsUrl.Trim();
            if (!url.StartsWith("https://") && !url.StartsWith("h2c://"))
            {
                url = "https://" + url;
            }

            try
            {
                Uri.TryCreate(url, UriKind.Absolute, out var uri);
                string dnsIp = uri?.Host ?? url;

                if (!System.Net.IPAddress.TryParse(dnsIp, out _))
                {
                    MessageBox.Show(
                        $"The DNS URL must use an IP address (e.g. https://1.1.1.1/dns-query).\nHostname-based URLs like '{dnsIp}' cannot be used for dns.redirect.",
                        "IP Required",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                ApplyDnsToConfig(dnsIp, url);
                foreach (var item in DnsServers) item.IsSelected = false;
                MessageBox.Show($"Custom DNS applied: {url}", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to apply custom DNS: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        private async Task RunDiagnosticsAsync()
        {
            if (IsDiagnosing) return;

            IsDiagnosing = true;
            ShowRepairButton = false;
            DiagnosticsLogs = "Starting network diagnostics...\n\n";

            DiagInternetStatus = "Checking...";
            DiagCoreStatus = "Checking...";
            DiagPortStatus = "Checking...";
            DiagCertStatus = "Checking...";
            DiagProxyStatus = "Checking...";

            bool hasErrors = false;

            DiagnosticsLogs += "[1/5] Verifying Xray core executable...\n";
            await Task.Delay(400); // Small delay for gorgeous visual scanning effect
            string xrayPath = Path.Combine(CoreFolder, "xray.exe");
            if (File.Exists(xrayPath))
            {
                DiagCoreStatus = "Passed";
                DiagnosticsLogs += "  >> xray.exe exists in Core folder.\n\n";
            }
            else
            {
                DiagCoreStatus = "Failed";
                DiagnosticsLogs += "  >> ERROR: xray.exe is missing from the Core folder!\n\n";
                hasErrors = true;
            }

            DiagnosticsLogs += $"[2/5] Checking local port {ProxyPort} availability...\n";
            await Task.Delay(400);
            bool portFree = false;
            try
            {
                using (var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp))
                {
                    if (IsConnected || IsConnecting)
                    {
                        portFree = true; 
                    }
                    else
                    {
                        socket.Bind(new IPEndPoint(IPAddress.Loopback, ProxyPort));
                        portFree = true;
                    }
                }
            }
            catch
            {
                portFree = false;
            }

            if (portFree)
            {
                DiagPortStatus = "Passed";
                DiagnosticsLogs += $"  >> Port {ProxyPort} is free and ready.\n\n";
            }
            else
            {
                DiagPortStatus = "Failed";
                DiagnosticsLogs += $"  >> ERROR: Port {ProxyPort} is already occupied by another application!\n\n";
                hasErrors = true;
            }

            DiagnosticsLogs += "[3/5] Checking SSL Root CA certificate installation...\n";
            await Task.Delay(400);
            bool certOk = false;
            try
            {
                certOk = certService.IsCertificateInstalled();
            }
            catch { }

            if (certOk)
            {
                DiagCertStatus = "Passed";
                DiagnosticsLogs += "  >> Root CA Certificate is trusted and installed in Current User store.\n\n";
            }
            else
            {
                DiagCertStatus = "Failed";
                DiagnosticsLogs += "  >> ERROR: Root CA Certificate is not found or not trusted by Windows!\n\n";
                hasErrors = true;
            }

            DiagnosticsLogs += "[4/5] Checking system registry proxy settings...\n";
            await Task.Delay(400);
            bool regProxyOk = true;
            string details = "";
            try
            {
                using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, false))
                {
                    if (key != null)
                    {
                        var proxyEnabled = key.GetValue("ProxyEnable");
                        var proxyServer = key.GetValue("ProxyServer") as string;
                        string expectedProxy = $"http=127.0.0.1:{ProxyPort};https=127.0.0.1:{ProxyPort}";

                        if (IsConnected)
                        {
                            if (proxyEnabled == null || Convert.ToInt32(proxyEnabled) != 1 || proxyServer != expectedProxy)
                            {
                                regProxyOk = false;
                                details = $"System proxy should be ENABLED and point to 127.0.0.1:{ProxyPort}, but it is disabled or points to {proxyServer}.";
                            }
                        }
                        else
                        {
                            if (proxyEnabled != null && Convert.ToInt32(proxyEnabled) == 1)
                            {
                                regProxyOk = false;
                                details = $"System proxy should be DISABLED (Disconnected state), but it is enabled and points to {proxyServer}.";
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                regProxyOk = false;
                details = $"Registry read error: {ex.Message}";
            }

            if (regProxyOk)
            {
                DiagProxyStatus = "Passed";
                DiagnosticsLogs += "  >> Windows proxy settings are aligned and correct.\n\n";
            }
            else
            {
                DiagProxyStatus = "Failed";
                DiagnosticsLogs += $"  >> ERROR: {details}\n\n";
                hasErrors = true;
            }

            DiagnosticsLogs += "[5/5] Checking internet connection...\n";
            await Task.Delay(400);
            
            bool intlOk = false;
            bool domesticOk = false;

            string[] intlHosts = { "1.1.1.1", "8.8.8.8" };
            foreach (var host in intlHosts)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                    using var tcp = new System.Net.Sockets.TcpClient();
                    await tcp.ConnectAsync(host, 53, cts.Token);
                    intlOk = true;
                    break;
                }
                catch { }
            }

            string[] domesticHosts = { "217.218.155.155", "178.22.122.100" };
            foreach (var host in domesticHosts)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                    using var tcp = new System.Net.Sockets.TcpClient();
                    await tcp.ConnectAsync(host, 53, cts.Token);
                    domesticOk = true;
                    break;
                }
                catch { }
            }

            if (intlOk)
            {
                DiagInternetStatus = "Passed";
                DiagnosticsLogs += "  >> International internet connectivity is active (Google/Cloudflare reachable).\n\n";
            }
            else if (domesticOk)
            {
                DiagInternetStatus = "Passed";
                DiagnosticsLogs += "  >> WARNING: Intranet (Iran Domestic Network) is connected, but International Internet connectivity is currently blocked or offline!\n\n";
            }
            else
            {
                DiagInternetStatus = "Failed";
                DiagnosticsLogs += "  >> ERROR: Outbound internet connection timed out or is completely blocked! No local or international connection detected.\n\n";
                hasErrors = true;
            }

            IsDiagnosing = false;
            ShowRepairButton = hasErrors;

            if (hasErrors)
            {
                DiagnosticsLogs += "---------------------------------------------------------\n";
                DiagnosticsLogs += "SCAN COMPLETE: Anomalies were detected. Click 'AUTO-FIX NETWORK ISSUES' to repair them.";
            }
            else
            {
                DiagnosticsLogs += "---------------------------------------------------------\n";
                DiagnosticsLogs += "SCAN COMPLETE: No issues found! All diagnostics checks are green.";
            }
        }

        private async Task AutoFixDiagnosticsAsync()
        {
            if (IsDiagnosing) return;

            IsDiagnosing = true;
            DiagnosticsLogs += "\n\n---------------------------------------------------------\n";
            DiagnosticsLogs += "AUTOMATIC REPAIR STARTED. Fixing anomalies...\n\n";

            try
            {
                if (DiagCertStatus == "Failed")
                {
                    DiagnosticsLogs += "[1/3] Repairing SSL Root CA certificate...\n";
                    bool certFixed = await certService.SetupCertificateAsync(msg => DiagnosticsLogs += $"  >> {msg}\n");
                    if (certFixed)
                    {
                        DiagCertStatus = "Passed";
                        DiagnosticsLogs += "  >> Certificate successfully repaired and trusted.\n\n";
                    }
                    else
                    {
                        DiagnosticsLogs += "  >> ERROR: Certificate repair failed. Please approve the Windows Security dialog.\n\n";
                    }
                }

                if (DiagProxyStatus == "Failed")
                {
                    DiagnosticsLogs += "[2/3] Repairing Windows registry proxy settings...\n";
                    try
                    {
                        using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true))
                        {
                            if (key != null)
                            {
                                if (IsConnected)
                                {
                                    key.SetValue("ProxyEnable", 1);
                                    key.SetValue("ProxyServer", $"http=127.0.0.1:{ProxyPort};https=127.0.0.1:{ProxyPort}");
                                    key.SetValue("ProxyOverride", "<local>;127.0.0.1;localhost");
                                }
                                else
                                {
                                    key.SetValue("ProxyEnable", 0);
                                }
                            }
                        }
                        CoreService.InternetSetOption(IntPtr.Zero, CoreService.INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                        CoreService.InternetSetOption(IntPtr.Zero, CoreService.INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
                        
                        DiagProxyStatus = "Passed";
                        DiagnosticsLogs += "  >> Proxy registry settings successfully cleaned and repaired.\n\n";
                    }
                    catch (Exception ex)
                    {
                        DiagnosticsLogs += $"  >> ERROR: Registry repair failed: {ex.Message}\n\n";
                    }
                }

                if (DiagPortStatus == "Failed")
                {
                    DiagnosticsLogs += "[3/3] Handling port conflicts...\n";
                    int suggestedPort = ProxyPort + 1;
                    DiagnosticsLogs += $"  >> Port {ProxyPort} is blocked. Suggestion: Go to Settings and change the Local Port to {suggestedPort}.\n\n";
                }

                IsDiagnosing = false;
                DiagnosticsLogs += "Re-running diagnostics to verify repair...\n\n";
                await RunDiagnosticsAsync();
            }
            catch (Exception ex)
            {
                DiagnosticsLogs += $"Repair encountered unexpected error: {ex.Message}\n";
                IsDiagnosing = false;
            }
        }

        #endregion

        #region Command Methods

        private async Task ToggleConnectionAsync()
        {
            if (IsConnecting) return;

            try
            {
                if (!IsConnected)
                {
                    await ConnectProxyAsync();
                }
                else
                {
                    await DisconnectProxyAsync();
                }
            }
            catch (Exception ex)
            {
                IsConnecting = false;
                IsConnected = false;
                UpdateLog($"Connection toggle error: {ex.Message}");
            }
        }

        private async Task ConnectProxyAsync()
        {
            IsConnecting = true;
            UpdateLog("Initializing Engine...");

            bool certReady = await certService.SetupCertificateAsync(UpdateLog);
            if (certReady)
            {
                bool coreStarted = await coreService.StartCoreAsync(UpdateLog, ProxyPort);
                if (coreStarted)
                {
                    IsConnected = true;
                    ResetTrafficStats();
                    monitorTimer.Start();
                    UpdateLog("Secure Tunnel Established.");
                }
                else
                {
                    IsConnected = false;
                    UpdateLog("Engine failed to start.");
                }
            }
            else
            {
                IsConnected = false;
                UpdateLog("Certificate authorization failed.");
            }
            IsConnecting = false;
        }

        public async Task DisconnectProxyAsync()
        {
            await coreService.StopCoreAsync(UpdateLog);
            monitorTimer.Stop();
            IsConnected = false;
            UpdateLog("System Offline.");

            lock (dlHistory)
            {
                dlHistory.Clear();
                for (int i = 0; i < 50; i++) dlHistory.Enqueue(0);
            }
            lock (ulHistory)
            {
                ulHistory.Clear();
                for (int i = 0; i < 50; i++) ulHistory.Enqueue(0);
            }

            TrafficUpdated?.Invoke(0, 0);
            ResetTrafficStats();
        }

        private void SaveSettings()
        {
            try
            {
                using (JsonDocument.Parse(JsonConfigText)) { }
            }
            catch (JsonException ex)
            {
                MessageBox.Show(
                    $"Invalid JSON \u2014 nothing was saved.\n\n{ex.Message}",
                    "Save Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            try
            {
                File.WriteAllText(ConfigPath, JsonConfigText);
                LoadSettingsFromJson(); // Re-parse values into easy settings
                MessageBox.Show("Configuration Saved Successfully!", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save config: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void RestoreDefault()
        {
            try
            {
                string defaultConfig = LoadDefaultConfig();
                JsonConfigText = defaultConfig;
                File.WriteAllText(ConfigPath, defaultConfig);
                LoadSettingsFromJson();
                MessageBox.Show("Stable Configuration Restored!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to restore defaults: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private async Task UpdateConfigFromGithubAsync()
        {
            if (IsConnected || IsConnecting)
            {
                MessageBox.Show(
                    "Please disconnect before updating the configuration from GitHub.",
                    "Disconnect First",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                return;
            }

            IsUpdatingConfig = true;
            UpdateLog("Starting configuration update from GitHub...");

            string[] urls = new[]
            {
                "https://raw.githubusercontent.com/patterniha/MITM-DomainFronting/main/Xray-config/MITM-DomainFronting.json",
                "https://raw.githubusercontent.com/patterniha/MITM-DomainFronting/refs/heads/main/Xray-config/MITM-DomainFronting.json"
            };

            try
            {
                string? downloadedJson = null;

                using (var client = new HttpClient())
                {
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) MITMConnect/1.0");
                    client.Timeout = TimeSpan.FromSeconds(15);

                    foreach (var url in urls)
                    {
                        try
                        {
                            UpdateLog($"Trying: {url}");
                            downloadedJson = await client.GetStringAsync(url);
                            if (!string.IsNullOrWhiteSpace(downloadedJson))
                            {
                                UpdateLog($"Successfully downloaded from: {url}");
                                break;
                            }
                        }
                        catch (Exception urlEx)
                        {
                            UpdateLog($"Failed ({url}): {urlEx.Message}. Trying next...");
                        }
                    }

                    if (string.IsNullOrWhiteSpace(downloadedJson))
                    {
                        throw new Exception("All download URLs failed. Check your internet connection.");
                    }

                    var githubRoot = JsonNode.Parse(downloadedJson);
                    if (githubRoot == null)
                    {
                        throw new Exception("Failed to parse downloaded JSON.");
                    }

                    UpdateLog("Successfully fetched configuration. Merging user settings...");

                    int currentPort = ProxyPort;
                    string currentLogLevel = SelectedLogLevel;
                    bool currentDnsLog = DnsLogEnabled;
                    bool currentAccessLog = AccessLogEnabled;
                    
                    var activeGoogleIpItem = GoogleIps.FirstOrDefault(x => x.IsSelected);
                    string? activeGoogleIp = activeGoogleIpItem?.Ip;

                    var activeDnsItem = DnsServers.FirstOrDefault(x => x.IsSelected);

                    if (githubRoot["inbounds"]?[0] is JsonObject inbound)
                    {
                        inbound["port"] = currentPort;
                        UpdateLog($"Merged proxy port: {currentPort}");
                    }

                    if (githubRoot["log"] is JsonObject log)
                    {
                        log["loglevel"] = currentLogLevel;
                        log["dnsLog"] = currentDnsLog;
                        log["access"] = currentAccessLog ? "access.log" : "none";
                        UpdateLog($"Merged logging settings");
                    }

                    if (!string.IsNullOrEmpty(activeGoogleIp))
                    {
                        if (githubRoot["dns"]?["hosts"] is JsonObject hosts)
                        {
                            hosts["google-main-services.redirect"] = activeGoogleIp;
                            UpdateLog($"Merged active Google redirect IP: {activeGoogleIp}");
                        }
                    }

                    if (activeDnsItem != null)
                    {
                        string h2cAddr = $"h2c://{activeDnsItem.TestIp}/dns-query";
                        if (githubRoot["dns"]?["servers"] is JsonArray dnsServers)
                        {
                            foreach (var srv in dnsServers)
                            {
                                if (srv is not JsonObject srvObj) continue;
                                if (srvObj["tag"]?.GetValue<string>() == "no-filter-dns")
                                {
                                    srvObj["address"] = h2cAddr;
                                    break;
                                }
                            }
                        }
                        if (githubRoot["dns"]?["hosts"] is JsonObject dnsHosts)
                        {
                            dnsHosts["dns.redirect"] = new JsonArray(activeDnsItem.TestIp);
                        }
                        UpdateLog($"Merged active DNS: {activeDnsItem.Name} ({activeDnsItem.TestIp})");
                    }

                    if (githubRoot["dns"]?["servers"] is JsonArray srvArray)
                    {
                        bool hasUniversalLocalhost = false;
                        foreach (var srv in srvArray)
                        {
                            if (srv is not JsonObject srvObj2) continue;
                            if (srvObj2["address"]?.GetValue<string>() == "localhost" && srvObj2["domains"] == null)
                            {
                                hasUniversalLocalhost = true;
                                break;
                            }
                        }
                        if (!hasUniversalLocalhost)
                        {
                            var fallback = new JsonObject
                            {
                                ["address"] = "localhost",
                                ["finalQuery"] = true
                            };
                            srvArray.Add(fallback);
                            UpdateLog("Added localhost DNS fallback for ISP compatibility.");
                        }
                    }

                    string mergedJson = githubRoot.ToString();
                    File.WriteAllText(ConfigPath, mergedJson);
                    JsonConfigText = mergedJson;

                    LoadSettingsFromJson();

                    UpdateLog("Configuration successfully updated from GitHub and merged!");
                    MessageBox.Show(
                        "Latest configuration downloaded from GitHub and merged with your active settings successfully!",
                        "Update Successful",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                UpdateLog($"GitHub Update Error: {ex.Message}");
                MessageBox.Show(
                    $"Failed to update configuration from GitHub:\n\n{ex.Message}",
                    "Update Failed",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                IsUpdatingConfig = false;
            }
        }

        private async Task UninstallCertAsync()
        {
            try
            {
                if (IsConnected || IsConnecting)
                {
                    MessageBox.Show(
                        "Please disconnect before uninstalling the certificate.",
                        "Disconnect First",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                MessageBoxResult confirm = MessageBox.Show(
                    "This will remove the local Root CA from the Windows trust store and delete the key files.\n\n" +
                    "A new certificate will be generated automatically the next time you press Connect.\n\n" +
                    "Continue?",
                    "Uninstall Certificate",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;

                UpdateLog("Uninstalling certificate...");
                bool ok = await certService.UninstallCertificateAsync(UpdateLog);

                MessageBox.Show(
                    ok ? "Certificate has been uninstalled." : "Certificate uninstall failed; see log for details.",
                    "Uninstall Certificate",
                    MessageBoxButton.OK,
                    ok ? MessageBoxImage.Information : MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                UpdateLog($"Uninstall error: {ex.Message}");
                MessageBox.Show(
                    $"Unexpected error during uninstall:\n\n{ex.Message}",
                    "Uninstall Certificate",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void OpenTelegram()
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://t.me/King_network7") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                UpdateLog($"Failed to open Telegram: {ex.Message}");
            }
        }

        #endregion

        #region Monitoring & Network

        private async void MonitorTimer_Elapsed(object? sender, ElapsedEventArgs e)
        {
            if (isMonitoring) return;
            isMonitoring = true;

            try
            {
                long currentBytesReceived = GetTotalBytes(true);
                long currentBytesSent = GetTotalBytes(false);

                long dlSpeed = Math.Max(0, currentBytesReceived - previousBytesReceived);
                long ulSpeed = Math.Max(0, currentBytesSent - previousBytesSent);

                totalSessionBytesReceived += dlSpeed;
                totalSessionBytesSent += ulSpeed;

                previousBytesReceived = currentBytesReceived;
                previousBytesSent = currentBytesSent;

                DlSpeedText = FormatSize(dlSpeed) + "/s";
                UlSpeedText = FormatSize(ulSpeed) + "/s";
                DlTotalText = "Total: " + FormatSize(totalSessionBytesReceived);
                UlTotalText = "Total: " + FormatSize(totalSessionBytesSent);

                lock (dlHistory)
                {
                    if (dlHistory.Count >= 50) dlHistory.Dequeue();
                    dlHistory.Enqueue(dlSpeed);
                }

                lock (ulHistory)
                {
                    if (ulHistory.Count >= 50) ulHistory.Dequeue();
                    ulHistory.Enqueue(ulSpeed);
                }

                TrafficUpdated?.Invoke(dlSpeed, ulSpeed);

                long latency = await CheckTcpLatencyAsync("www.google.com", 443);
                PingText = latency != -1 ? $"{latency} ms" : "Timeout";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Monitor tick error: {ex.Message}");
            }
            finally
            {
                isMonitoring = false;
            }
        }

        private void NetworkChange_NetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
        {
            Task.Run(async () =>
            {
                try
                {
                    if (e.IsAvailable && IsConnected && !IsConnecting)
                    {
                        UpdateLog("Network adapted; re-routing...");
                        await coreService.StopCoreAsync(UpdateLog);
                        await ConnectProxyAsync();
                    }
                }
                catch (Exception ex)
                {
                    UpdateLog($"Network change handler error: {ex.Message}");
                }
            });
        }

        private async Task<long> CheckTcpLatencyAsync(string hostOrIp, int port)
        {
            try
            {
                System.Net.IPAddress[] addresses;
                
                if (System.Net.IPAddress.TryParse(hostOrIp, out var ipAddress))
                {
                    addresses = new[] { ipAddress };
                }
                else
                {
                    addresses = await System.Net.Dns.GetHostAddressesAsync(hostOrIp).ConfigureAwait(false);
                }

                if (addresses == null || addresses.Length == 0) return -1;
                
                var targetAddress = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];

                using (var socket = new Socket(targetAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp))
                {
                    socket.NoDelay = true; // Disable Nagle's algorithm for instant handshake
                    
                    var sw = Stopwatch.StartNew();
                    
                    var connectTask = socket.ConnectAsync(targetAddress, port);
                    var delayTask = Task.Delay(2000); // 2 seconds timeout
                    
                    var completedTask = await Task.WhenAny(connectTask, delayTask).ConfigureAwait(false);
                    sw.Stop();
                    
                    if (completedTask == connectTask && socket.Connected)
                    {
                        return sw.ElapsedMilliseconds;
                    }
                }
            }
            catch
            {
            }
            return -1;
        }

        private void ResetTrafficStats()
        {
            previousBytesReceived = GetTotalBytes(true);
            previousBytesSent = GetTotalBytes(false);
            totalSessionBytesReceived = 0;
            totalSessionBytesSent = 0;
            DlTotalText = "Total: 0 B";
            UlTotalText = "Total: 0 B";
            DlSpeedText = "0 B/s";
            UlSpeedText = "0 B/s";
            PingText = "-- ms";
        }

        private long GetTotalBytes(bool isReceived)
        {
            long total = 0;
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                    {
                        try
                        {
                            IPv4InterfaceStatistics stats = ni.GetIPv4Statistics();
                            total += isReceived ? stats.BytesReceived : stats.BytesSent;
                        }
                        catch (NetworkInformationException)
                        {
                        }
                    }
                }
            }
            catch (Exception)
            {
            }
            return total;
        }

        private string FormatSize(long bytes)
        {
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("0.00") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.00") + " KB";
            return bytes + " B";
        }

        #endregion

        #region Helpers

        private readonly List<string> logLines = new List<string> { "--- MITMCONNECT SYSTEM LOGS STACK ---" };
        private string logHistoryText = "--- MITMCONNECT SYSTEM LOGS STACK ---";

        public string LogHistoryText
        {
            get => logHistoryText;
            set => SetProperty(ref logHistoryText, value);
        }

        private void UpdateLog(string msg)
        {
            LogText = msg;
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            string line = $"[{timestamp}] {msg}";

            lock (logLines)
            {
                logLines.Add(line);

                while (logLines.Count > 300)
                {
                    logLines.RemoveAt(1); // Keep the header at index 0
                }

                var sb = new System.Text.StringBuilder(logLines.Count * 60);
                for (int i = 0; i < logLines.Count; i++)
                {
                    if (i > 0) sb.AppendLine();
                    sb.Append(logLines[i]);
                }
                LogHistoryText = sb.ToString();
            }
        }

        private void ClearLogs()
        {
            lock (logLines)
            {
                logLines.Clear();
                logLines.Add("--- MITMCONNECT SYSTEM LOGS STACK ---");
                LogHistoryText = string.Join(Environment.NewLine, logLines);
            }
        }

        private void UpdateStatusAndTray()
        {
            if (IsConnecting)
            {
                StatusText = "CONNECTING...";
                TrayToolTipText = "MITMConnect — Connecting...";
                TrayToggleHeader = "Connecting...";
            }
            else if (IsConnected)
            {
                StatusText = "PROTECTION SECURED";
                TrayToolTipText = "MITMConnect — Connected";
                TrayToggleHeader = "Disconnect";
            }
            else
            {
                StatusText = "SYSTEM STANDBY";
                TrayToolTipText = "MITMConnect — Disconnected";
                TrayToggleHeader = "Connect";
            }
        }

        private static string LoadDefaultConfig()
        {
            var assembly = typeof(MainViewModel).Assembly;
            using Stream? stream = assembly.GetManifestResourceStream(DefaultConfigResourceName)
                ?? throw new InvalidOperationException(
                    $"Embedded resource '{DefaultConfigResourceName}' was not found. " +
                    "Verify the EmbeddedResource entry in the project file.");
            using var reader = new StreamReader(stream);
            return reader.ReadToEnd();
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (!isDisposed)
            {
                if (disposing)
                {
                    try
                    {
                        NetworkChange.NetworkAvailabilityChanged -= NetworkChange_NetworkAvailabilityChanged;
                    }
                    catch { }

                    try
                    {
                        monitorTimer.Stop();
                        monitorTimer.Dispose();
                    }
                    catch { }

                    try
                    {
                        Task.Run(async () => await coreService.StopCoreAsync(s => { })).Wait(3000);
                    }
                    catch { }
                }
                isDisposed = true;
            }
        }

        ~MainViewModel()
        {
            Dispose(false);
        }

        #endregion
    }
}
