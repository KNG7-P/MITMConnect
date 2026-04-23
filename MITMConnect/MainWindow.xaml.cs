using System;
using System.IO;
using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace MITM_Client
{
    public partial class MainWindow : Window
    {
        private bool isConnected = false;
        private bool isConnecting = false;
        private CoreManager coreManager;
        private DispatcherTimer speedTimer;
        private long previousBytesReceived = 0;
        private long previousBytesSent = 0;
        private long totalSessionBytesReceived = 0;
        private long totalSessionBytesSent = 0;

        private const string DEFAULT_JSON = @"{
  ""remarks"": ""MITM-DomainFronting_v1"",
  ""version"": { ""min"": ""26.2.6"" },
  ""log"": { ""loglevel"": ""warning"", ""dnsLog"": false, ""access"": ""none"" },
  ""dns"": {
    ""hosts"": { ""geosite:category-ads-all"": ""#3"", ""google-main-services.redirect"": ""216.239.38.120"" },
    ""servers"": [ ""fakedns"", ""localhost"" ],
    ""queryStrategy"": ""UseSystem"",
    ""tag"": ""dns_inbound""
  },
  ""inbounds"": [
    {
      ""tag"": ""mixed-in"",
      ""port"": 10808,
      ""protocol"": ""mixed"",
      ""sniffing"": { ""enabled"": true, ""destOverride"": [""fakedns"", ""tls""], ""routeOnly"": false },
      ""settings"": { ""udp"": true, ""ip"": ""127.0.0.1"" }
    }
  ],
  ""outbounds"": [
    { ""tag"": ""direct"", ""protocol"": ""direct"" },
    { ""tag"": ""block"", ""protocol"": ""block"" }
  ],
  ""routing"": {
    ""domainStrategy"": ""AsIs"",
    ""rules"": [
      { ""outboundTag"": ""direct"", ""domain"": [""domain:ir"", ""geosite:category-ir""] },
      { ""outboundTag"": ""direct"", ""port"": ""0-65535"" }
    ]
  }
}";

        private string ConfigPath => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "MITM-DomainFronting.json");

        public MainWindow()
        {
            InitializeComponent();
            coreManager = new CoreManager();
            speedTimer = new DispatcherTimer();
            speedTimer.Interval = TimeSpan.FromSeconds(1);
            speedTimer.Tick += SpeedTimer_Tick;
            NetworkChange.NetworkAvailabilityChanged += NetworkChange_NetworkAvailabilityChanged;
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                this.DragMove();
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (isConnected) coreManager.StopCore(UpdateLog);
            Application.Current.Shutdown();
        }

        private async void BtnToggle_Click(object sender, RoutedEventArgs e)
        {
            if (isConnecting) return;
            if (!isConnected) await ConnectProxyAsync();
            else DisconnectProxy();
        }

        private async Task ConnectProxyAsync()
        {
            isConnecting = true;
            UpdateUIState("CONNECTING");
            UpdateLog("Checking requirements...");
            bool certReady = await CertificateManager.SetupCertificateAsync(UpdateLog);
            if (certReady)
            {
                bool coreStarted = coreManager.StartCore(UpdateLog);
                if (coreStarted)
                {
                    isConnected = true;
                    ResetTrafficStats();
                    speedTimer.Start();
                    UpdateUIState("CONNECTED");
                    UpdateLog("Connection established.");
                }
                else
                {
                    UpdateUIState("DISCONNECTED");
                    UpdateLog("Core execution error.");
                }
            }
            else
            {
                UpdateUIState("DISCONNECTED");
                UpdateLog("Certificate installation error.");
            }
            isConnecting = false;
        }

        private void DisconnectProxy()
        {
            coreManager.StopCore(UpdateLog);
            speedTimer.Stop();
            isConnected = false;
            UpdateUIState("DISCONNECTED");
            UpdateLog("Connection closed.");
        }

        private void NetworkChange_NetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            Dispatcher.Invoke(async () =>
            {
                if (e.IsAvailable)
                {
                    if (isConnected && !isConnecting)
                    {
                        UpdateLog("Network changed; retrying...");
                        coreManager.StopCore(UpdateLog);
                        await ConnectProxyAsync();
                    }
                }
                else UpdateLog("Internet disconnected.");
            });
        }

        private void SpeedTimer_Tick(object sender, EventArgs e)
        {
            long currentBytesReceived = GetTotalBytes(true);
            long currentBytesSent = GetTotalBytes(false);
            long dlSpeedBytes = Math.Max(0, currentBytesReceived - previousBytesReceived);
            long ulSpeedBytes = Math.Max(0, currentBytesSent - previousBytesSent);
            totalSessionBytesReceived += dlSpeedBytes;
            totalSessionBytesSent += ulSpeedBytes;
            previousBytesReceived = currentBytesReceived;
            previousBytesSent = currentBytesSent;
            TxtDlSpeed.Text = FormatSize(dlSpeedBytes) + "/s";
            TxtUlSpeed.Text = FormatSize(ulSpeedBytes) + "/s";
            TxtDlTotal.Text = "Total: " + FormatSize(totalSessionBytesReceived);
            TxtUlTotal.Text = "Total: " + FormatSize(totalSessionBytesSent);
        }

        private void ResetTrafficStats()
        {
            previousBytesReceived = GetTotalBytes(true);
            previousBytesSent = GetTotalBytes(false);
            totalSessionBytesReceived = 0;
            totalSessionBytesSent = 0;
        }

        private long GetTotalBytes(bool isReceived)
        {
            long total = 0;
            foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                {
                    IPv4InterfaceStatistics stats = ni.GetIPv4Statistics();
                    total += isReceived ? stats.BytesReceived : stats.BytesSent;
                }
            }
            return total;
        }

        private string FormatSize(long bytes)
        {
            if (bytes >= 1048576) return (bytes / 1048576.0).ToString("0.00") + " MB";
            if (bytes >= 1024) return (bytes / 1024.0).ToString("0.00") + " KB";
            return bytes + " B";
        }

        private void UpdateUIState(string state)
        {
            if (state == "CONNECTING")
            {
                BtnToggle.IsEnabled = false;
                BtnToggle.Content = "CONNECTING...";
                TxtIcon.Visibility = Visibility.Collapsed;
                IconSpinner.Visibility = Visibility.Visible;
            }
            else if (state == "CONNECTED")
            {
                BtnToggle.IsEnabled = true;
                BtnToggle.Content = "DISCONNECT";
                BtnToggle.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF4081"));
                StatusIndicator.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1A3B32"));
                StatusIndicator.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00E676"));
                IconSpinner.Visibility = Visibility.Collapsed;
                TxtIcon.Visibility = Visibility.Visible;
                TxtIcon.Text = "ON";
                TxtIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#00E676"));
            }
            else
            {
                BtnToggle.IsEnabled = true;
                BtnToggle.Content = "CONNECT";
                BtnToggle.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#6C63FF"));
                StatusIndicator.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1C1C2D"));
                StatusIndicator.BorderBrush = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3D3D5C"));
                IconSpinner.Visibility = Visibility.Collapsed;
                TxtIcon.Visibility = Visibility.Visible;
                TxtIcon.Text = "OFF";
                TxtIcon.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#7A7A99"));
                TxtDlSpeed.Text = "0 KB/s";
                TxtUlSpeed.Text = "0 KB/s";
            }
        }

        private void UpdateLog(string message) => Dispatcher.Invoke(() => { TxtLog.Text = message; });

        private void BtnTelegram_Click(object sender, RoutedEventArgs e) => Process.Start(new ProcessStartInfo("https://t.me/King_network7") { UseShellExecute = true });

        private void BtnSettings_Click(object sender, RoutedEventArgs e)
        {
            try { TxtJsonConfig.Text = File.ReadAllText(ConfigPath); SettingsPanel.Visibility = Visibility.Visible; MainUI.Opacity = 0.2; }
            catch (Exception ex) { UpdateLog("Load Error: " + ex.Message); }
        }

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            try { File.WriteAllText(ConfigPath, TxtJsonConfig.Text); CloseSettings(); UpdateLog("Settings saved."); }
            catch (Exception ex) { MessageBox.Show(ex.Message); }
        }

        private void BtnRestoreDefault_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("Restore default config?", "Restore", MessageBoxButton.YesNo) == MessageBoxResult.Yes) TxtJsonConfig.Text = DEFAULT_JSON;
        }

        private void BtnCancelSettings_Click(object sender, RoutedEventArgs e) => CloseSettings();
        private void CloseSettings() { SettingsPanel.Visibility = Visibility.Collapsed; MainUI.Opacity = 1.0; }
    }
}