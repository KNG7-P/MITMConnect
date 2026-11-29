using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using MITMConnect.Helpers;
using MITMConnect.Models;
using MITMConnect.Services;
using Application = System.Windows.Application;
using MessageBox = System.Windows.MessageBox;
using Timer = System.Timers.Timer;

namespace MITMConnect.ViewModels
{
    public class MainViewModel : ViewModelBase, IDisposable
    {
        private const string DefaultConfigResourceName = "MITMConnect.Resources.DefaultConfig.json";
        private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";

        private readonly ICoreService coreService;
        private readonly ICertificateService certService;
        private readonly ISettingsService settingsService;
        private readonly Timer monitorTimer;
        private readonly Stopwatch monitorStopwatch = new();
        private readonly SemaphoreSlim connectionLock = new(1, 1);

        private bool isConnected;
        private bool isConnecting;
        private string statusText = "Disconnected";
        private string logText = "Ready to route traffic";
        private string dlSpeedText = "0 B/s";
        private string ulSpeedText = "0 B/s";
        private string dlTotalText = "Total: 0 B";
        private string ulTotalText = "Total: 0 B";
        private string pingText = "-- ms";
        private string jsonConfigText = string.Empty;

        private int proxyPort = 10808;
        private string selectedLogLevel = "warning";
        private bool dnsLogEnabled;
        private bool isGoogleIpSwitcherEnabled;
        private bool accessLogEnabled;

        private string customDnsUrl = string.Empty;
        private string activeDnsName = "Cloudflare (1.1.1.1)";
        private bool isUpdatingConfig;

        private string certStatusText = "Checking...";
        private string certExpiryText = "-";
        private string certThumbprintText = "-";
        private bool isCertValid;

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

        private readonly Queue<long> dlHistory = new(new long[50]);
        private readonly Queue<long> ulHistory = new(new long[50]);

        private int isMonitoringFlag;
        private bool isDisposed;

        private static readonly Lazy<HttpClient> DohTestClient = new(() =>
        {
            var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(6) };
        });

        public event Action<long, long>? TrafficUpdated;
        public event Action? ConnectionStateChanged;

        private string CoreFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
        private string ConfigPath => Path.Combine(CoreFolder, "MITM-DomainFronting.json");

        public MainViewModel() : this(new CoreService(), new CertificateService(), new SettingsService())
        {
        }

        public MainViewModel(ICoreService coreService, ICertificateService certService, ISettingsService settingsService)
        {
            this.coreService = coreService;
            this.certService = certService;
            this.settingsService = settingsService;

            this.coreService.CoreExitedUnexpectedly += CoreService_CoreExitedUnexpectedly;

            DnsServers = new ObservableCollection<DnsServerItem>
            {
                new() { Name = "Cloudflare", DohUrl = "https://1.1.1.1/dns-query", TestIp = "1.1.1.1", Sni = "www.microsoft.com", VerifyNames = "fromMitM,www.microsoft.com,cloudflare-dns.com,one.one.one.one" },
                new() { Name = "Cloudflare Alt", DohUrl = "https://1.0.0.1/dns-query", TestIp = "1.0.0.1", Sni = "www.microsoft.com", VerifyNames = "fromMitM,www.microsoft.com,cloudflare-dns.com,one.one.one.one" },
                new() { Name = "Cloudflare Family", DohUrl = "https://1.1.1.3/dns-query", TestIp = "1.1.1.3", Sni = "www.microsoft.com", VerifyNames = "fromMitM,www.microsoft.com,cloudflare-dns.com,one.one.one.one" },
                new() { Name = "Google DNS", DohUrl = "https://8.8.8.8/dns-query", TestIp = "8.8.8.8", Sni = "www.google.com", VerifyNames = "fromMitM,www.google.com,dns.google" },
                new() { Name = "Google DNS Alt", DohUrl = "https://8.8.4.4/dns-query", TestIp = "8.8.4.4", Sni = "www.google.com", VerifyNames = "fromMitM,www.google.com,dns.google" },
                new() { Name = "Quad9", DohUrl = "https://9.9.9.9/dns-query", TestIp = "9.9.9.9", Sni = "dns.quad9.net", VerifyNames = "fromMitM,dns.quad9.net" },
                new() { Name = "Quad9 Alt", DohUrl = "https://149.112.112.112/dns-query", TestIp = "149.112.112.112", Sni = "dns.quad9.net", VerifyNames = "fromMitM,dns.quad9.net" },
                new() { Name = "OpenDNS", DohUrl = "https://208.67.222.222/dns-query", TestIp = "208.67.222.222", Sni = "doh.opendns.com", VerifyNames = "fromMitM,doh.opendns.com" },
                new() { Name = "AdGuard", DohUrl = "https://94.140.14.140/dns-query", TestIp = "94.140.14.140", Sni = "dns.adguard-dns.com", VerifyNames = "fromMitM,dns.adguard-dns.com,unfiltered.adguard-dns.com" },
                new() { Name = "DNS.SB", DohUrl = "https://185.222.222.222/dns-query", TestIp = "185.222.222.222", Sni = "doh.dns.sb", VerifyNames = "fromMitM,doh.dns.sb" },
                new() { Name = "Mullvad DNS", DohUrl = "https://194.242.2.2/dns-query", TestIp = "194.242.2.2", Sni = "dns.mullvad.net", VerifyNames = "fromMitM,dns.mullvad.net" },
                new() { Name = "CleanBrowsing", DohUrl = "https://185.228.168.168/dns-query", TestIp = "185.228.168.168", Sni = "doh.cleanbrowsing.org", VerifyNames = "fromMitM,doh.cleanbrowsing.org" }
            };

            GoogleIps = new ObservableCollection<GoogleIpItem>
            {
                new() { Ip = "216.239.38.120" },
                new() { Ip = "142.250.180.14" },
                new() { Ip = "172.217.18.99" },
                new() { Ip = "172.217.16.142" },
                new() { Ip = "142.250.185.142" },
                new() { Ip = "216.58.212.142" },
                new() { Ip = "142.251.36.46" },
                new() { Ip = "142.250.186.46" }
            };

            ToggleConnectionCommand = new RelayCommand(async () => await ToggleConnectionAsync());
            SaveSettingsCommand = new RelayCommand(SaveSettings);
            RestoreDefaultCommand = new RelayCommand(RestoreDefault);
            InstallOrRepairCertCommand = new RelayCommand(async () => await InstallOrRepairCertAsync());
            RegenerateCertCommand = new RelayCommand(async () => await RegenerateCertAsync());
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
            ApplyCustomDnsCommand = new RelayCommand(ApplyCustomDns);
            ToggleThemeCommand = new RelayCommand(() => IsDarkTheme = !IsDarkTheme);

            try
            {
                if (!Directory.Exists(CoreFolder)) Directory.CreateDirectory(CoreFolder);
                if (!File.Exists(ConfigPath)) File.WriteAllText(ConfigPath, LoadDefaultConfig());
                JsonConfigText = File.ReadAllText(ConfigPath);

                LoadSettingsFromJson();
                SyncPersistedSettingsToConfig();
            }
            catch (Exception ex)
            {
                UpdateLog($"Initialization error: {ex.Message}");
            }

            RefreshCertificateInfo();

            monitorTimer = new Timer(1000);
            monitorTimer.Elapsed += MonitorTimer_Elapsed;

            NetworkChange.NetworkAvailabilityChanged += NetworkChange_NetworkAvailabilityChanged;
        }

        #region Collections & Commands

        public ObservableCollection<GoogleIpItem> GoogleIps { get; }
        public ObservableCollection<DnsServerItem> DnsServers { get; }
        public List<string> LogLevels { get; } = new() { "debug", "info", "warning", "error", "none" };
        public List<string> CloseActionOptions { get; } = new() { "ask", "minimize", "exit" };
        public List<LanguageOption> LanguageOptions { get; } = new()
        {
            new("en", "English"),
            new("fa", "فارسی")
        };

        public Queue<long> DlHistory => dlHistory;
        public Queue<long> UlHistory => ulHistory;

        public ICommand ToggleConnectionCommand { get; }
        public ICommand SaveSettingsCommand { get; }
        public ICommand RestoreDefaultCommand { get; }
        public ICommand InstallOrRepairCertCommand { get; }
        public ICommand RegenerateCertCommand { get; }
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
        public ICommand ToggleThemeCommand { get; }

        #endregion

        #region Properties

        public bool IsConnected
        {
            get => isConnected;
            private set
            {
                if (SetProperty(ref isConnected, value))
                {
                    UpdateStatusText();
                    ConnectionStateChanged?.Invoke();
                }
            }
        }

        public bool IsConnecting
        {
            get => isConnecting;
            private set
            {
                if (SetProperty(ref isConnecting, value))
                {
                    UpdateStatusText();
                    ConnectionStateChanged?.Invoke();
                }
            }
        }

        public string StatusText { get => statusText; set => SetProperty(ref statusText, value); }
        public string LogText { get => logText; set => SetProperty(ref logText, value); }
        public string DlSpeedText { get => dlSpeedText; set => SetProperty(ref dlSpeedText, value); }
        public string UlSpeedText { get => ulSpeedText; set => SetProperty(ref ulSpeedText, value); }
        public string DlTotalText { get => dlTotalText; set => SetProperty(ref dlTotalText, value); }
        public string UlTotalText { get => ulTotalText; set => SetProperty(ref ulTotalText, value); }
        public string PingText { get => pingText; set => SetProperty(ref pingText, value); }
        public string JsonConfigText { get => jsonConfigText; set => SetProperty(ref jsonConfigText, value); }

        public int ProxyPort
        {
            get => proxyPort;
            set
            {
                if (SetProperty(ref proxyPort, value) && value is >= 1 and <= 65535)
                {
                    settingsService.Settings.ProxyPort = value;
                    settingsService.SaveQuietly();
                }
            }
        }

        public string SelectedLogLevel
        {
            get => selectedLogLevel;
            set
            {
                if (SetProperty(ref selectedLogLevel, value))
                {
                    settingsService.Settings.LogLevel = value;
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool DnsLogEnabled
        {
            get => dnsLogEnabled;
            set
            {
                if (SetProperty(ref dnsLogEnabled, value))
                {
                    settingsService.Settings.DnsLogEnabled = value;
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool IsGoogleIpSwitcherEnabled
        {
            get => isGoogleIpSwitcherEnabled;
            set
            {
                if (SetProperty(ref isGoogleIpSwitcherEnabled, value))
                {
                    settingsService.Settings.GoogleIpSwitcherEnabled = value;
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool AccessLogEnabled
        {
            get => accessLogEnabled;
            set
            {
                if (SetProperty(ref accessLogEnabled, value))
                {
                    settingsService.Settings.AccessLogEnabled = value;
                    settingsService.SaveQuietly();
                }
            }
        }
        public string CustomDnsUrl { get => customDnsUrl; set => SetProperty(ref customDnsUrl, value); }
        public bool IsUpdatingConfig { get => isUpdatingConfig; set => SetProperty(ref isUpdatingConfig, value); }

        public bool MinimizeToTray
        {
            get => settingsService.Settings.MinimizeToTray;
            set
            {
                if (settingsService.Settings.MinimizeToTray != value)
                {
                    settingsService.Settings.MinimizeToTray = value;
                    OnPropertyChanged();
                    settingsService.SaveQuietly();
                }
            }
        }

        public string OnCloseAction
        {
            get => settingsService.Settings.OnCloseAction;
            set
            {
                if (settingsService.Settings.OnCloseAction != value)
                {
                    settingsService.Settings.OnCloseAction = value;
                    OnPropertyChanged();
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool StartWithWindows
        {
            get => settingsService.Settings.StartWithWindows;
            set
            {
                if (settingsService.Settings.StartWithWindows != value)
                {
                    settingsService.Settings.StartWithWindows = value;
                    OnPropertyChanged();
                    settingsService.ApplyStartWithWindows(value);
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool StartMinimized
        {
            get => settingsService.Settings.StartMinimized;
            set
            {
                if (settingsService.Settings.StartMinimized != value)
                {
                    settingsService.Settings.StartMinimized = value;
                    OnPropertyChanged();
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool AutoConnect
        {
            get => settingsService.Settings.AutoConnect;
            set
            {
                if (settingsService.Settings.AutoConnect != value)
                {
                    settingsService.Settings.AutoConnect = value;
                    OnPropertyChanged();
                    settingsService.SaveQuietly();
                }
            }
        }

        public bool IsDarkTheme
        {
            get => settingsService.Settings.IsDarkTheme;
            set
            {
                if (settingsService.Settings.IsDarkTheme != value)
                {
                    settingsService.Settings.IsDarkTheme = value;
                    OnPropertyChanged();
                    App.ApplyTheme(value);
                    settingsService.SaveQuietly();
                }
            }
        }

        public string SelectedLanguage
        {
            get => settingsService.Settings.Language;
            set
            {
                string normalized = string.Equals(value, "fa", StringComparison.OrdinalIgnoreCase) ? "fa" : "en";
                if (!string.Equals(settingsService.Settings.Language, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    settingsService.Settings.Language = normalized;
                    OnPropertyChanged();
                    App.ApplyLanguage(normalized);
                    settingsService.SaveQuietly();
                }
            }
        }

        public string ActiveDnsName
        {
            get => activeDnsName;
            set => SetProperty(ref activeDnsName, value);
        }

        public string CertStatusText { get => certStatusText; set => SetProperty(ref certStatusText, value); }
        public string CertExpiryText { get => certExpiryText; set => SetProperty(ref certExpiryText, value); }
        public string CertThumbprintText { get => certThumbprintText; set => SetProperty(ref certThumbprintText, value); }
        public bool IsCertValid { get => isCertValid; set => SetProperty(ref isCertValid, value); }

        public string DiagInternetStatus { get => diagInternetStatus; set => SetProperty(ref diagInternetStatus, value); }
        public string DiagCoreStatus { get => diagCoreStatus; set => SetProperty(ref diagCoreStatus, value); }
        public string DiagPortStatus { get => diagPortStatus; set => SetProperty(ref diagPortStatus, value); }
        public string DiagCertStatus { get => diagCertStatus; set => SetProperty(ref diagCertStatus, value); }
        public string DiagProxyStatus { get => diagProxyStatus; set => SetProperty(ref diagProxyStatus, value); }
        public bool IsDiagnosing { get => isDiagnosing; set => SetProperty(ref isDiagnosing, value); }
        public bool ShowRepairButton { get => showRepairButton; set => SetProperty(ref showRepairButton, value); }
        public string DiagnosticsLogs { get => diagnosticsLogs; set => SetProperty(ref diagnosticsLogs, value); }

        #endregion

        #region Certificate Management

        public void RefreshCertificateInfo()
        {
            var info = certService.GetCertificateInfo();
            CertStatusText = info.StatusSummary;
            CertExpiryText = info.ExpiresAt.HasValue
                ? $"{info.ExpiresAt.Value:yyyy-MM-dd} ({info.DaysRemaining} days remaining)"
                : "Not generated yet";
            CertThumbprintText = info.Thumbprint;
            IsCertValid = info.IsValidAndTrusted;
        }

        private async Task InstallOrRepairCertAsync()
        {
            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before modifying the certificate.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UpdateLog("Verifying / installing 10-year Root CA certificate...");
            bool ok = await certService.SetupCertificateAsync(UpdateLog);
            RefreshCertificateInfo();

            MessageBox.Show(
                ok ? "Root CA certificate is installed and trusted!" : "Certificate setup failed. Check logs for details.",
                "Certificate Setup",
                MessageBoxButton.OK,
                ok ? MessageBoxImage.Information : MessageBoxImage.Error);
        }

        private async Task RegenerateCertAsync()
        {
            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before regenerating the certificate.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var confirm = MessageBox.Show(
                "This will remove the current Root CA and generate a fresh 10-year certificate.\n\nContinue?",
                "Regenerate Certificate",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (confirm != MessageBoxResult.Yes) return;

            bool ok = await certService.RegenerateCertificateAsync(UpdateLog);
            RefreshCertificateInfo();

            MessageBox.Show(
                ok ? "New 10-year Root CA certificate generated and installed!" : "Failed to regenerate certificate. See logs for details.",
                "Regenerate Certificate",
                MessageBoxButton.OK,
                ok ? MessageBoxImage.Information : MessageBoxImage.Error);
        }

        private async Task UninstallCertAsync()
        {
            try
            {
                if (IsConnected || IsConnecting)
                {
                    MessageBox.Show("Please disconnect before uninstalling the certificate.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var confirm = MessageBox.Show(
                    "This will remove the local Root CA from the Windows trust store and delete mycert.crt / mycert.key.\n\n" +
                    "A new 10-year certificate will be generated automatically the next time you Connect.\n\nContinue?",
                    "Uninstall Certificate",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirm != MessageBoxResult.Yes) return;

                UpdateLog("Uninstalling certificate...");
                bool ok = await certService.UninstallCertificateAsync(UpdateLog);
                RefreshCertificateInfo();

                MessageBox.Show(
                    ok ? "Certificate has been completely removed." : "Certificate uninstall failed; see logs for details.",
                    "Uninstall Certificate",
                    MessageBoxButton.OK,
                    ok ? MessageBoxImage.Information : MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                UpdateLog($"Uninstall error: {ex.Message}");
                MessageBox.Show($"Unexpected error during uninstall:\n\n{ex.Message}", "Uninstall Certificate", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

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
                if (portVal.HasValue && portVal.Value is >= 1 and <= 65535)
                {
                    proxyPort = portVal.Value;
                }

                var levelVal = root["log"]?["loglevel"]?.GetValue<string>();
                if (levelVal != null) selectedLogLevel = levelVal;

                var dnsLogVal = root["log"]?["dnsLog"]?.GetValue<bool>();
                if (dnsLogVal.HasValue) dnsLogEnabled = dnsLogVal.Value;

                var accessVal = root["log"]?["access"]?.GetValue<string>();
                accessLogEnabled = !string.IsNullOrEmpty(accessVal) && accessVal != "none";

                var hosts = root["dns"]?["hosts"] as JsonObject;
                string? selectedIp = hosts?["google.redirect"]?.GetValue<string>()
                    ?? hosts?["google-main-services.redirect"]?.GetValue<string>();

                isGoogleIpSwitcherEnabled = !string.IsNullOrEmpty(selectedIp);
                OnPropertyChanged(nameof(IsGoogleIpSwitcherEnabled));

                foreach (var item in GoogleIps)
                {
                    item.IsSelected = isGoogleIpSwitcherEnabled && item.Ip == selectedIp;
                }

                if (root["dns"]?["servers"] is JsonArray dnsServers)
                {
                    foreach (var server in dnsServers)
                    {
                        if (server is not JsonObject serverObj) continue;
                        if (serverObj["tag"]?.GetValue<string>() == "no-filter-dns")
                        {
                            var activeDnsAddress = serverObj["address"]?.GetValue<string>();
                            if (!string.IsNullOrEmpty(activeDnsAddress))
                            {
                                string matchUrl = activeDnsAddress.Replace("h2c://", "https://");
                                bool matchedPreset = false;
                                foreach (var dns in DnsServers)
                                {
                                    bool isMatch = dns.DohUrl == matchUrl;
                                    dns.IsSelected = isMatch;
                                    if (isMatch)
                                    {
                                        matchedPreset = true;
                                        ActiveDnsName = $"{dns.Name} ({dns.TestIp})";
                                    }
                                }

                                if (!matchedPreset)
                                {
                                    CustomDnsUrl = matchUrl;
                                    ActiveDnsName = matchUrl;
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

        private void SyncPersistedSettingsToConfig()
        {
            try
            {
                var s = settingsService.Settings;
                if (s.ProxyPort is < 1 or > 65535) return;

                var root = JsonNode.Parse(JsonConfigText);
                if (root == null) return;

                bool changed = false;
                if (root["inbounds"]?[0] is JsonObject inbound && inbound["port"]?.GetValue<int>() != s.ProxyPort)
                {
                    inbound["port"] = s.ProxyPort;
                    changed = true;
                }

                if (root["log"] is JsonObject log)
                {
                    if (!string.IsNullOrWhiteSpace(s.LogLevel) && log["loglevel"]?.GetValue<string>() != s.LogLevel)
                    {
                        log["loglevel"] = s.LogLevel;
                        changed = true;
                    }
                    if (log["dnsLog"]?.GetValue<bool>() != s.DnsLogEnabled)
                    {
                        log["dnsLog"] = s.DnsLogEnabled;
                        changed = true;
                    }
                    string expectedAccess = s.AccessLogEnabled ? "access.log" : "none";
                    if (log["access"]?.GetValue<string>() != expectedAccess)
                    {
                        log["access"] = expectedAccess;
                        changed = true;
                    }
                }

                if (s.GoogleIpSwitcherEnabled && !string.IsNullOrWhiteSpace(s.SelectedGoogleIp))
                {
                    ApplyGoogleRedirectToJson(root, s.SelectedGoogleIp);
                    changed = true;
                }

                if (changed)
                {
                    JsonConfigText = FormatJson(root);
                    File.WriteAllText(ConfigPath, JsonConfigText);
                    LoadSettingsFromJson();
                }
            }
            catch
            {
            }
        }

        private void SaveEasySettings()
        {
            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before changing settings.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (ProxyPort is < 1 or > 65535)
            {
                MessageBox.Show("Local Port must be between 1 and 65535.", "Invalid Port", MessageBoxButton.OK, MessageBoxImage.Warning);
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

                string? activeGoogleIp = IsGoogleIpSwitcherEnabled
                    ? (GoogleIps.FirstOrDefault(x => x.IsSelected)?.Ip ?? GoogleIps[0].Ip)
                    : null;

                ApplyGoogleRedirectToJson(root, activeGoogleIp);

                JsonConfigText = FormatJson(root);
                File.WriteAllText(ConfigPath, JsonConfigText);
                LoadSettingsFromJson();

                MessageBox.Show("Settings saved and applied successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to save settings: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void ApplyGoogleRedirectToJson(JsonNode root, string? googleIp)
        {
            if (root["dns"]?["hosts"] is JsonObject hosts)
            {
                hosts.Remove("google-main-services.redirect");
                if (!string.IsNullOrEmpty(googleIp))
                {
                    hosts["google.redirect"] = googleIp;
                }
                else
                {
                    hosts.Remove("google.redirect");
                }
            }

            if (root["outbounds"] is JsonArray outbounds)
            {
                foreach (var ob in outbounds)
                {
                    if (ob is not JsonObject obObj) continue;
                    if (obObj["tag"]?.GetValue<string>() == "tls-repack-google")
                    {
                        if (!string.IsNullOrEmpty(googleIp))
                        {
                            if (obObj["settings"] is not JsonObject settingsObj)
                            {
                                settingsObj = new JsonObject();
                                obObj["settings"] = settingsObj;
                            }
                            settingsObj["redirect"] = "google.redirect:443";
                        }
                        else
                        {
                            obObj.Remove("settings");
                        }
                        break;
                    }
                }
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

            ApplyGoogleRedirectToJson(root, selectedItem.Ip);

            JsonConfigText = FormatJson(root);
            File.WriteAllText(ConfigPath, JsonConfigText);

            IsGoogleIpSwitcherEnabled = true;
            settingsService.Settings.SelectedGoogleIp = selectedItem.Ip;
            settingsService.SaveQuietly();
            foreach (var item in GoogleIps)
            {
                item.IsSelected = item.Ip == selectedItem.Ip;
            }
        }

        private void SelectGoogleIp(GoogleIpItem? selectedItem)
        {
            if (selectedItem == null) return;

            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before changing the Google IP.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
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
                UpdateLog("Smart IP select failed: All Google IPs timed out.");
                MessageBox.Show("All tested Google IPs timed out. Please check your internet connection.", "No Response", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            UpdateLog($"Smart IP selection found fastest: {bestItem.Ip} ({bestItem.LatencyMs} ms)");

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
                    UpdateLog("Reconnecting proxy on fastest IP...");
                    await ConnectProxyAsync();
                }
                else
                {
                    MessageBox.Show($"Fastest IP ({bestItem.Ip} — {bestItem.LatencyMs} ms) selected and applied!", "Smart IP Select", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                UpdateLog($"Smart Select Error: {ex.Message}");
                MessageBox.Show($"Failed to apply smart IP: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region DNS Server Methods

        private async Task TestDnsServersAsync()
        {
            using var semaphore = new SemaphoreSlim(4);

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
                            break;
                        }
                        if (attempt == 0) await Task.Delay(300);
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

        private async Task<long> TestDohLatencyAsync(string dnsIp)
        {
            try
            {
                var client = DohTestClient.Value;
                const string dnsQuery = "AAABAAABAAAAAAAAB2V4YW1wbGUDY29tAAABAAE";
                string hostPart = dnsIp.Contains(':') && !dnsIp.StartsWith('[') ? $"[{dnsIp}]" : dnsIp;

                using var request = new HttpRequestMessage(HttpMethod.Get, $"https://{hostPart}/dns-query?dns={dnsQuery}");
                request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/dns-message"));

                var sw = Stopwatch.StartNew();
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                using var response = await client.SendAsync(request, cts.Token).ConfigureAwait(false);
                sw.Stop();

                return (int)response.StatusCode < 500 ? sw.ElapsedMilliseconds : -1;
            }
            catch
            {
                return -1;
            }
        }

        private void ApplyDnsToConfig(string dnsIp, string dohUrl, string? sni = null, string? verifyNames = null)
        {
            var root = JsonNode.Parse(JsonConfigText);
            if (root == null) return;

            string cleanIp = dnsIp.Trim('[', ']');
            string h2cAddress = dohUrl.Replace("https://", "h2c://");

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
                hosts["dns.redirect"] = new JsonArray(cleanIp);
            }

            if (root["outbounds"] is JsonArray outbounds)
            {
                foreach (var ob in outbounds)
                {
                    if (ob is not JsonObject obObj) continue;
                    if (obObj["tag"]?.GetValue<string>() == "tls-repack-dns")
                    {
                        if (obObj["streamSettings"]?["tlsSettings"] is JsonObject tls)
                        {
                            if (!string.IsNullOrWhiteSpace(sni))
                                tls["serverName"] = sni;
                            if (!string.IsNullOrWhiteSpace(verifyNames))
                                tls["verifyPeerCertByName"] = verifyNames;
                        }
                        break;
                    }
                }
            }

            JsonConfigText = FormatJson(root);
            File.WriteAllText(ConfigPath, JsonConfigText);
            settingsService.Settings.SelectedDnsUrl = dohUrl;
            settingsService.SaveQuietly();
            var matched = DnsServers.FirstOrDefault(d => d.DohUrl == dohUrl);
            ActiveDnsName = matched != null ? $"{matched.Name} ({cleanIp})" : cleanIp;
            UpdateLog($"DNS server changed to: {cleanIp} ({dohUrl})");
        }

        private void SelectDns(DnsServerItem? selectedItem)
        {
            if (selectedItem == null) return;

            if (IsConnected || IsConnecting)
            {
                MessageBox.Show("Please disconnect before changing the DNS server.", "Disconnect First", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                ApplyDnsToConfig(selectedItem.TestIp, selectedItem.DohUrl, selectedItem.Sni, selectedItem.VerifyNames);
                foreach (var item in DnsServers) item.IsSelected = item.DohUrl == selectedItem.DohUrl;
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
                MessageBox.Show("All DNS servers are blocked or timed out.\nTry entering a custom DNS URL manually.", "No Response", MessageBoxButton.OK, MessageBoxImage.Warning);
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

                ApplyDnsToConfig(bestItem.TestIp, bestItem.DohUrl, bestItem.Sni, bestItem.VerifyNames);
                foreach (var item in DnsServers) item.IsSelected = item.DohUrl == bestItem.DohUrl;

                if (wasActive)
                {
                    UpdateLog("Reconnecting proxy with fastest DNS...");
                    await ConnectProxyAsync();
                }
                else
                {
                    MessageBox.Show($"Fastest DNS ({bestItem.Name} — {bestItem.LatencyMs} ms) selected and applied!", "Smart DNS Select", MessageBoxButton.OK, MessageBoxImage.Information);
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
            if (!url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !url.StartsWith("h2c://", StringComparison.OrdinalIgnoreCase))
            {
                url = "https://" + url;
            }

            try
            {
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    MessageBox.Show("Invalid URL format.", "Invalid URL", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string cleanIp = uri.Host.Trim('[', ']');
                if (!IPAddress.TryParse(cleanIp, out _))
                {
                    MessageBox.Show(
                        $"The DNS URL must use an IP address (e.g. https://1.1.1.1/dns-query).\nHostname-based URLs like '{cleanIp}' cannot be used for dns.redirect.",
                        "IP Required",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                    return;
                }

                ApplyDnsToConfig(cleanIp, url);
                foreach (var item in DnsServers) item.IsSelected = false;
                MessageBox.Show($"Custom DNS applied: {url}", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Failed to apply custom DNS: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        #endregion

        #region Diagnostics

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

            bool hasFixableErrors = false;

            DiagnosticsLogs += "[1/5] Verifying Xray core executable...\n";
            await Task.Delay(250);
            string xrayPath = Path.Combine(CoreFolder, "xray.exe");
            if (File.Exists(xrayPath))
            {
                DiagCoreStatus = "Passed";
                DiagnosticsLogs += "  >> xray.exe exists in Core folder.\n\n";
            }
            else
            {
                DiagCoreStatus = "Failed";
                DiagnosticsLogs += "  >> ERROR: xray.exe is missing from Core folder!\n\n";
            }

            DiagnosticsLogs += $"[2/5] Checking local port {ProxyPort} availability...\n";
            await Task.Delay(250);
            bool portFree = IsConnected && coreService.IsRunning;
            if (!portFree)
            {
                try
                {
                    using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                    socket.Bind(new IPEndPoint(IPAddress.Loopback, ProxyPort));
                    portFree = true;
                }
                catch
                {
                    portFree = false;
                }
            }

            if (portFree)
            {
                DiagPortStatus = "Passed";
                DiagnosticsLogs += $"  >> Port {ProxyPort} is ready.\n\n";
            }
            else
            {
                DiagPortStatus = "Failed";
                DiagnosticsLogs += $"  >> ERROR: Port {ProxyPort} is occupied by another application!\n\n";
            }

            DiagnosticsLogs += "[3/5] Checking SSL Root CA certificate (validity & trust)...\n";
            await Task.Delay(250);
            var certInfo = certService.GetCertificateInfo();
            RefreshCertificateInfo();

            if (certInfo.IsValidAndTrusted && !certInfo.IsExpiringSoon)
            {
                DiagCertStatus = "Passed";
                DiagnosticsLogs += $"  >> Root CA is trusted and valid until {certInfo.ExpiresAt:yyyy-MM-dd} ({certInfo.DaysRemaining}d left).\n\n";
            }
            else
            {
                DiagCertStatus = "Failed";
                DiagnosticsLogs += $"  >> ERROR: Certificate issue ({certInfo.StatusSummary}).\n\n";
                hasFixableErrors = true;
            }

            DiagnosticsLogs += "[4/5] Checking system registry proxy settings...\n";
            await Task.Delay(250);
            bool regProxyOk = true;
            string details = string.Empty;
            try
            {
                using RegistryKey? key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, false);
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
                            details = $"System proxy should point to 127.0.0.1:{ProxyPort}, but points to '{proxyServer ?? "none"}'.";
                        }
                    }
                    else if (proxyEnabled != null && Convert.ToInt32(proxyEnabled) == 1)
                    {
                        regProxyOk = false;
                        details = $"System proxy is still ENABLED ({proxyServer}) while disconnected.";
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
                DiagnosticsLogs += "  >> Windows proxy settings are aligned.\n\n";
            }
            else
            {
                DiagProxyStatus = "Failed";
                DiagnosticsLogs += $"  >> ERROR: {details}\n\n";
                hasFixableErrors = true;
            }

            DiagnosticsLogs += "[5/5] Checking internet connectivity...\n";
            await Task.Delay(250);

            bool intlOk = await CanConnectAnyAsync(new[] { "1.1.1.1", "8.8.8.8" }, 443);
            bool domesticOk = intlOk || await CanConnectAnyAsync(new[] { "217.218.155.155", "178.22.122.100" }, 53);

            if (intlOk)
            {
                DiagInternetStatus = "Passed";
                DiagnosticsLogs += "  >> International internet connectivity is active.\n\n";
            }
            else if (domesticOk)
            {
                DiagInternetStatus = "Passed";
                DiagnosticsLogs += "  >> WARNING: Domestic network reachable, international direct HTTPS blocked/offline.\n\n";
            }
            else
            {
                DiagInternetStatus = "Failed";
                DiagnosticsLogs += "  >> ERROR: No outbound network connectivity detected.\n\n";
            }

            IsDiagnosing = false;
            ShowRepairButton = hasFixableErrors;

            DiagnosticsLogs += "---------------------------------------------------------\n";
            DiagnosticsLogs += hasFixableErrors
                ? "SCAN COMPLETE: Fixable issues detected. Click 'AUTO-FIX ISSUES' to repair."
                : "SCAN COMPLETE: Diagnostics finished.";
        }

        private static async Task<bool> CanConnectAnyAsync(IEnumerable<string> hosts, int port)
        {
            foreach (var host in hosts)
            {
                try
                {
                    using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                    using var tcp = new TcpClient();
                    await tcp.ConnectAsync(host, port, cts.Token);
                    return true;
                }
                catch
                {
                }
            }
            return false;
        }

        private async Task AutoFixDiagnosticsAsync()
        {
            if (IsDiagnosing) return;

            IsDiagnosing = true;
            DiagnosticsLogs += "\n\n---------------------------------------------------------\n";
            DiagnosticsLogs += "AUTOMATIC REPAIR STARTED...\n\n";

            try
            {
                if (DiagCertStatus == "Failed")
                {
                    DiagnosticsLogs += "[1/2] Repairing 10-year SSL Root CA certificate...\n";
                    bool certFixed = await certService.SetupCertificateAsync(msg => DiagnosticsLogs += $"  >> {msg}\n");
                    RefreshCertificateInfo();
                    if (certFixed)
                    {
                        DiagCertStatus = "Passed";
                        DiagnosticsLogs += "  >> Certificate repaired and trusted.\n\n";
                    }
                }

                if (DiagProxyStatus == "Failed")
                {
                    DiagnosticsLogs += "[2/2] Repairing Windows registry proxy settings...\n";
                    try
                    {
                        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true);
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
                        CoreService.InternetSetOption(IntPtr.Zero, CoreService.INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
                        CoreService.InternetSetOption(IntPtr.Zero, CoreService.INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
                        DiagProxyStatus = "Passed";
                        DiagnosticsLogs += "  >> Proxy registry settings repaired.\n\n";
                    }
                    catch (Exception ex)
                    {
                        DiagnosticsLogs += $"  >> ERROR: Registry repair failed: {ex.Message}\n\n";
                    }
                }

                IsDiagnosing = false;
                await RunDiagnosticsAsync();
            }
            catch (Exception ex)
            {
                DiagnosticsLogs += $"Repair error: {ex.Message}\n";
                IsDiagnosing = false;
            }
        }

        #endregion

        #region Connection & Config Commands

        public async Task ToggleConnectionAsync()
        {
            if (IsConnecting) return;

            try
            {
                if (!IsConnected)
                    await ConnectProxyAsync();
                else
                    await DisconnectProxyAsync();
            }
            catch (Exception ex)
            {
                IsConnecting = false;
                IsConnected = false;
                UpdateLog($"Connection toggle error: {ex.Message}");
            }
        }

        public async Task ConnectProxyAsync()
        {
            await connectionLock.WaitAsync();
            try
            {
                if (IsConnected || IsConnecting) return;

                IsConnecting = true;
                UpdateLog("Initializing Engine...");

                bool certReady = await certService.SetupCertificateAsync(UpdateLog);
                RefreshCertificateInfo();

                if (certReady)
                {
                    bool coreStarted = await coreService.StartCoreAsync(UpdateLog, ProxyPort);
                    if (coreStarted)
                    {
                        IsConnected = true;
                        ResetTrafficStats();
                        monitorStopwatch.Restart();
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
            }
            finally
            {
                IsConnecting = false;
                connectionLock.Release();
            }
        }

        public async Task DisconnectProxyAsync()
        {
            await connectionLock.WaitAsync();
            try
            {
                monitorTimer.Stop();
                monitorStopwatch.Reset();
                await coreService.StopCoreAsync(UpdateLog);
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
            finally
            {
                connectionLock.Release();
            }
        }

        private void CoreService_CoreExitedUnexpectedly(object? sender, EventArgs e)
        {
            monitorTimer.Stop();
            monitorStopwatch.Reset();
            IsConnected = false;
            IsConnecting = false;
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
                MessageBox.Show($"Invalid JSON — nothing was saved.\n\n{ex.Message}", "Save Failed", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            try
            {
                File.WriteAllText(ConfigPath, JsonConfigText);
                LoadSettingsFromJson();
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
            if (IsConnecting || IsUpdatingConfig) return;

            IsUpdatingConfig = true;
            UpdateLog("Starting configuration update from GitHub...");

            string[] urls =
            {
                "https://raw.githubusercontent.com/patterniha/MITM-DomainFronting/refs/heads/main/Subscription/MITM-DomainFronting.json",
                "https://raw.githubusercontent.com/patterniha/MITM-DomainFronting/main/Xray-config/MITM-DomainFronting.json"
            };

            bool wasConnected = IsConnected;

            try
            {
                string? downloadedJson = null;

                var handler = new HttpClientHandler();
                if (wasConnected)
                {
                    handler.Proxy = new WebProxy($"http://127.0.0.1:{ProxyPort}");
                    handler.UseProxy = true;
                    UpdateLog($"Using active tunnel proxy (127.0.0.1:{ProxyPort}) for GitHub download...");
                }

                using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) MITMConnect/1.3");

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
                        UpdateLog($"Failed ({url}): {urlEx.Message}");
                    }
                }

                if (string.IsNullOrWhiteSpace(downloadedJson))
                {
                    throw new Exception("All download URLs failed. Try connecting first or check your internet connection.");
                }

                var githubRoot = JsonNode.Parse(downloadedJson) ?? throw new Exception("Failed to parse downloaded JSON.");
                UpdateLog("Merging user settings into downloaded config...");

                if (githubRoot["inbounds"]?[0] is JsonObject inbound)
                {
                    inbound["port"] = ProxyPort;
                }

                if (githubRoot["log"] is JsonObject log)
                {
                    log["loglevel"] = SelectedLogLevel;
                    log["dnsLog"] = DnsLogEnabled;
                    log["access"] = AccessLogEnabled ? "access.log" : "none";
                }

                var activeGoogleIp = IsGoogleIpSwitcherEnabled ? GoogleIps.FirstOrDefault(x => x.IsSelected)?.Ip : null;
                if (!string.IsNullOrEmpty(activeGoogleIp))
                {
                    ApplyGoogleRedirectToJson(githubRoot, activeGoogleIp);
                }

                var activeDnsItem = DnsServers.FirstOrDefault(x => x.IsSelected);
                if (activeDnsItem != null)
                {
                    string h2cAddr = activeDnsItem.DohUrl.Replace("https://", "h2c://");
                    if (githubRoot["dns"]?["servers"] is JsonArray dnsServers)
                    {
                        foreach (var srv in dnsServers)
                        {
                            if (srv is JsonObject srvObj && srvObj["tag"]?.GetValue<string>() == "no-filter-dns")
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
                }

                if (githubRoot["dns"]?["servers"] is JsonArray srvArray)
                {
                    bool hasUniversalLocalhost = srvArray
                        .OfType<JsonObject>()
                        .Any(s => s["address"]?.GetValue<string>() == "localhost" && s["domains"] == null);

                    if (!hasUniversalLocalhost)
                    {
                        srvArray.Add(new JsonObject
                        {
                            ["address"] = "localhost",
                            ["finalQuery"] = true
                        });
                    }
                }

                if (wasConnected)
                {
                    await DisconnectProxyAsync();
                }

                string mergedJson = FormatJson(githubRoot);
                File.WriteAllText(ConfigPath, mergedJson);
                JsonConfigText = mergedJson;
                LoadSettingsFromJson();

                if (wasConnected)
                {
                    await ConnectProxyAsync();
                }

                UpdateLog("Configuration successfully updated from GitHub!");
                MessageBox.Show("Latest configuration downloaded and merged successfully!", "Update Successful", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                UpdateLog($"GitHub Update Error: {ex.Message}");
                MessageBox.Show($"Failed to update configuration from GitHub:\n\n{ex.Message}", "Update Failed", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                IsUpdatingConfig = false;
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
            if (Interlocked.Exchange(ref isMonitoringFlag, 1) == 1) return;

            try
            {
                double elapsedSec = Math.Max(0.5, monitorStopwatch.Elapsed.TotalSeconds);
                monitorStopwatch.Restart();

                long currentBytesReceived = GetTotalBytes(true);
                long currentBytesSent = GetTotalBytes(false);

                long dlDelta = Math.Max(0, currentBytesReceived - previousBytesReceived);
                long ulDelta = Math.Max(0, currentBytesSent - previousBytesSent);

                long dlSpeed = (long)(dlDelta / elapsedSec);
                long ulSpeed = (long)(ulDelta / elapsedSec);

                totalSessionBytesReceived += dlDelta;
                totalSessionBytesSent += ulDelta;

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

                long latency = await CheckTcpLatencyAsync("216.239.38.120", 443);
                PingText = latency != -1 ? $"{latency} ms" : "Timeout";
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Monitor tick error: {ex.Message}");
            }
            finally
            {
                Interlocked.Exchange(ref isMonitoringFlag, 0);
            }
        }

        private void NetworkChange_NetworkAvailabilityChanged(object? sender, NetworkAvailabilityEventArgs e)
        {
            if (!e.IsAvailable || !IsConnected || IsConnecting) return;

            _ = Task.Run(async () =>
            {
                try
                {
                    if (IsConnected && !IsConnecting)
                    {
                        UpdateLog("Network changed; re-establishing tunnel...");
                        await DisconnectProxyAsync();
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
                IPAddress[] addresses = IPAddress.TryParse(hostOrIp, out var ipAddress)
                    ? new[] { ipAddress }
                    : await Dns.GetHostAddressesAsync(hostOrIp).ConfigureAwait(false);

                if (addresses.Length == 0) return -1;

                var targetAddress = addresses.FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork) ?? addresses[0];

                using var socket = new Socket(targetAddress.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                var sw = Stopwatch.StartNew();

                var connectTask = socket.ConnectAsync(targetAddress, port);
                var delayTask = Task.Delay(2000);

                var completedTask = await Task.WhenAny(connectTask, delayTask).ConfigureAwait(false);
                sw.Stop();

                if (completedTask == connectTask && socket.Connected)
                {
                    return sw.ElapsedMilliseconds;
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

        private static long GetTotalBytes(bool isReceived)
        {
            long total = 0;
            try
            {
                foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                        ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;

                    try
                    {
                        var stats = ni.GetIPv4Statistics();
                        total += isReceived ? stats.BytesReceived : stats.BytesSent;
                    }
                    catch (NetworkInformationException)
                    {
                    }
                }
            }
            catch
            {
            }
            return total;
        }

        private static string FormatSize(long bytes)
        {
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("0.00") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.00") + " KB";
            return bytes + " B";
        }

        #endregion

        #region Helpers

        private readonly List<string> logLines = new() { "--- MITMCONNECT SYSTEM LOGS ---" };
        private string logHistoryText = "--- MITMCONNECT SYSTEM LOGS ---";

        public string LogHistoryText
        {
            get => logHistoryText;
            set => SetProperty(ref logHistoryText, value);
        }

        private void UpdateLog(string msg)
        {
            string timestamp = DateTime.Now.ToString("HH:mm:ss");
            string line = $"[{timestamp}] {msg}";
            string snapshot;

            lock (logLines)
            {
                logLines.Add(line);
                while (logLines.Count > 300)
                {
                    logLines.RemoveAt(1);
                }

                var sb = new StringBuilder(logLines.Count * 60);
                for (int i = 0; i < logLines.Count; i++)
                {
                    if (i > 0) sb.AppendLine();
                    sb.Append(logLines[i]);
                }
                snapshot = sb.ToString();
            }

            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher != null && !dispatcher.CheckAccess())
            {
                dispatcher.BeginInvoke(() =>
                {
                    LogText = msg;
                    LogHistoryText = snapshot;
                });
            }
            else
            {
                LogText = msg;
                LogHistoryText = snapshot;
            }
        }

        private void ClearLogs()
        {
            lock (logLines)
            {
                logLines.Clear();
                logLines.Add("--- MITMCONNECT SYSTEM LOGS ---");
                LogHistoryText = string.Join(Environment.NewLine, logLines);
            }
        }

        private void UpdateStatusText()
        {
            if (IsConnecting) StatusText = "Connecting...";
            else if (IsConnected) StatusText = "Connected";
            else StatusText = "Disconnected";
        }

        private static string FormatJson(JsonNode node)
        {
            return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        }

        private static string LoadDefaultConfig()
        {
            var assembly = typeof(MainViewModel).Assembly;
            using Stream? stream = assembly.GetManifestResourceStream(DefaultConfigResourceName)
                ?? throw new InvalidOperationException($"Embedded resource '{DefaultConfigResourceName}' was not found.");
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
            if (isDisposed) return;

            if (disposing)
            {
                try { NetworkChange.NetworkAvailabilityChanged -= NetworkChange_NetworkAvailabilityChanged; } catch { }
                try { coreService.CoreExitedUnexpectedly -= CoreService_CoreExitedUnexpectedly; } catch { }
                try { monitorTimer.Stop(); monitorTimer.Dispose(); } catch { }
                connectionLock.Dispose();
            }

            isDisposed = true;
        }

        ~MainViewModel()
        {
            Dispose(false);
        }

        #endregion
    }

    public sealed record LanguageOption(string Code, string DisplayName)
    {
        public override string ToString() => DisplayName;
    }
}
