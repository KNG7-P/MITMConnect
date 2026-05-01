using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;

namespace MITM_Client
{
    public partial class MainWindow : Window
    {
        private bool isConnected = false;
        private bool isConnecting = false;
        private CoreManager coreManager;
        private DispatcherTimer monitorTimer;

        private long previousBytesReceived = 0;
        private long previousBytesSent = 0;
        private long totalSessionBytesReceived = 0;
        private long totalSessionBytesSent = 0;

        private Queue<long> dlHistory = new Queue<long>(new long[50]);
        private Queue<long> ulHistory = new Queue<long>(new long[50]);

        private const string DEFAULT_JSON = @"{
  ""__Credits__"": {
    ""creator"": ""@patterniha"",
    ""donate1"": ""USDT (BEP20): 0x76a768B53Ca77B43086946315f0BDF21156bF424"",
    ""donate2"": ""USDT (TRC20): TU5gKvKqcXPn8itp1DouBCwcqGHMemBm8o""
  },
  ""remarks"": ""MITM-DomainFronting_v4"",
  ""version"": { ""min"": ""26.2.6"" },
  ""log"": { ""loglevel"": ""warning"", ""dnsLog"": false, ""access"": ""none"" },
  ""policy"": { ""levels"": { ""0"": { ""uplinkOnly"": 0, ""downlinkOnly"": 0 } } },
  ""dns"": {
    ""hosts"": {
      ""geosite:category-ads-all"": ""#3"",
      ""google-main-services.redirect"": ""216.239.38.120"",
      ""vercel-sites.redirect"": ""react.dev"",
      ""fastly.redirect"": ""www.python.org"",
      ""amazon-cloudfront.redirect"": ""letsencrypt.org""
    },
    ""servers"": [ ""fakedns"", ""localhost"" ],
    ""queryStrategy"": ""UseSystem"",
    ""useSystemHosts"": true,
    ""tag"": ""dns_inbound""
  },
  ""inbounds"": [
    {
      ""tag"": ""mixed-in"",
      ""port"": 10808,
      ""protocol"": ""mixed"",
      ""sniffing"": { ""enabled"": true, ""destOverride"": [ ""fakedns"", ""tls"" ], ""routeOnly"": false },
      ""settings"": { ""udp"": true, ""ip"": ""127.0.0.1"" },
      ""streamSettings"": { ""sockopt"": { ""tcpKeepAliveInterval"": 1, ""tcpKeepAliveIdle"": 11 } }
    },
    {
      ""port"": 11666,
      ""tag"": ""tls-decrypt-h11"",
      ""protocol"": ""tunnel"",
      ""settings"": { ""network"": ""tcp"", ""port"": 443, ""followRedirect"": true },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""alpn"": [ ""http/1.1"" ], ""certificates"": [ { ""usage"": ""issue"", ""certificateFile"": ""mycert.crt"", ""keyFile"": ""mycert.key"" } ] }
      }
    },
    {
      ""port"": 11777,
      ""tag"": ""tls-decrypt-h211"",
      ""protocol"": ""tunnel"",
      ""settings"": { ""network"": ""tcp"", ""port"": 443, ""followRedirect"": true },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""alpn"": [ ""h2"", ""http/1.1"" ], ""certificates"": [ { ""usage"": ""issue"", ""certificateFile"": ""mycert.crt"", ""keyFile"": ""mycert.key"" } ] }
      }
    }
  ],
  ""outbounds"": [
    { ""tag"": ""block"", ""protocol"": ""block"" },
    { ""tag"": ""direct"", ""protocol"": ""direct"", ""streamSettings"": { ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } } } },
    { ""tag"": ""dns-out"", ""protocol"": ""dns"", ""settings"": { ""nonIPQuery"": ""reject"", ""blockTypes"": [ 0, 65 ] } },
    { ""tag"": ""redirect-out-h11"", ""protocol"": ""direct"", ""settings"": { ""redirect"": ""127.0.0.1:11666"", ""ipsBlocked"": [] } },
    { ""tag"": ""redirect-out-h211"", ""protocol"": ""direct"", ""settings"": { ""redirect"": ""127.0.0.1:11777"", ""ipsBlocked"": [] } },
    {
      ""tag"": ""tls-repack-googlevideo"",
      ""protocol"": ""direct"",
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""serverName"": ""www.google.com"", ""verifyPeerCertByName"": ""fromMitM,www.google.com,dns.google,www.googlevideo.com,www.youtube.com"", ""alpn"": [ ""fromMitM"" ], ""fingerprint"": ""chrome"" },
        ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } }
      }
    },
    {
      ""tag"": ""tls-repack-google-main-services"",
      ""protocol"": ""direct"",
      ""settings"": { ""redirect"": ""google-main-services.redirect:443"" },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""serverName"": ""www.google.com"", ""verifyPeerCertByName"": ""fromMitM,www.google.com,dns.google,www.googlevideo.com,www.youtube.com"", ""alpn"": [ ""fromMitM"" ], ""fingerprint"": ""chrome"" },
        ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } }
      }
    },
    {
      ""tag"": ""tls-repack-vercel-sites"",
      ""protocol"": ""direct"",
      ""settings"": { ""redirect"": ""vercel-sites.redirect:443"" },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""serverName"": ""react.dev"", ""verifyPeerCertByName"": ""fromMitM,react.dev,cursor.com,ai-sdk.dev,err.sh,hyper.is,nextjs.org,now.sh,skills.sh,static.fun,title.sh,turborepo.org,vercel-dns.com,vercel-status.com,vercel.app,vercel.blog,vercel.com,vercel.dev,vercel.events,vercel.live,vercel.pub,vercel.sh,vercel.store,zeit-world.co.uk,zeit-world.com,zeit-world.net,zeit-world.org,zeit.co,zeit.sh,zeitworld.com"", ""alpn"": [ ""fromMitM"" ], ""fingerprint"": ""chrome"" },
        ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } }
      }
    },
    {
      ""tag"": ""tls-repack-fastly"",
      ""protocol"": ""direct"",
      ""settings"": { ""redirect"": ""fastly.redirect:443"" },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""serverName"": ""www.python.org"", ""verifyPeerCertByName"": ""fromMitM,www.python.org,pypi.org,fastly.com,www.fastly.com,developer.fastly.com,reddit.com,githubassets.com,github.com,github.io,githubusercontent.com"", ""alpn"": [ ""fromMitM"" ], ""fingerprint"": ""chrome"" },
        ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } }
      }
    },
    {
      ""tag"": ""tls-repack-amazon-cloudfront"",
      ""protocol"": ""direct"",
      ""settings"": { ""redirect"": ""amazon-cloudfront.redirect:443"" },
      ""streamSettings"": {
        ""security"": ""tls"",
        ""tlsSettings"": { ""serverName"": ""letsencrypt.org"", ""verifyPeerCertByName"": ""fromMitM,letsencrypt.org,aws.amazon.com,aws-us-west-2.amazon.com,www.aws.amazon.com,1.aws-lbr.amazonaws.com,amazonaws-china.com,www.amazonaws-china.com,aws-us-east-1.amazon.com"", ""alpn"": [ ""fromMitM"" ], ""fingerprint"": ""chrome"" },
        ""sockopt"": { ""domainStrategy"": ""ForceIP"", ""happyEyeballs"": { ""tryDelayMs"": 300, ""prioritizeIPv6"": false, ""interleave"": 2, ""maxConcurrentTry"": 20 } }
      }
    }
  ],
  ""routing"": {
    ""domainStrategy"": ""IPOnDemand"",
    ""rules"": [
      { ""outboundTag"": ""block"", ""domain"": [ ""geosite:category-ads-all"" ] },
      { ""outboundTag"": ""direct"", ""inboundTag"": [ ""dns_inbound"" ], ""port"": 53 },
      { ""outboundTag"": ""dns-out"", ""port"": 53 },
      { ""outboundTag"": ""direct"", ""domain"": [ ""domain:ir"", ""geosite:private"", ""geosite:category-ir"" ] },
      { ""outboundTag"": ""tls-repack-googlevideo"", ""domain"": [ ""domain:googlevideo.com"" ], ""inboundTag"": [ ""tls-decrypt-h11"" ] },
      { ""outboundTag"": ""tls-repack-google-main-services"", ""domain"": [ ""geosite:google"" ], ""inboundTag"": [ ""tls-decrypt-h211"" ] },
      { ""outboundTag"": ""tls-repack-vercel-sites"", ""domain"": [ ""geosite:vercel"" ], ""inboundTag"": [ ""tls-decrypt-h211"" ] },
      { ""outboundTag"": ""tls-repack-fastly"", ""domain"": [ ""geosite:fastly"", ""geosite:reddit"", ""domain:githubassets.com"", ""domain:githubusercontent.com"" ], ""inboundTag"": [ ""tls-decrypt-h211"" ] },
      { ""outboundTag"": ""tls-repack-amazon-cloudfront"", ""domain"": [ ""geosite:netlify"" ], ""inboundTag"": [ ""tls-decrypt-h211"" ] },
      { ""outboundTag"": ""tls-repack-fastly"", ""ip"": [ ""geoip:fastly"" ], ""inboundTag"": [ ""tls-decrypt-h211"" ] },
      { ""outboundTag"": ""block"", ""inboundTag"": [ ""tls-decrypt-h211"", ""tls-decrypt-h11"" ] },
      { ""outboundTag"": ""redirect-out-h11"", ""network"": ""tcp"", ""port"": 443, ""domain"": [ ""domain:googlevideo.com"" ] },
      { ""outboundTag"": ""redirect-out-h211"", ""network"": ""tcp"", ""port"": 443, ""domain"": [ ""geosite:google"", ""geosite:vercel"", ""geosite:fastly"", ""geosite:reddit"", ""domain:githubassets.com"", ""domain:githubusercontent.com"", ""geosite:netlify"" ] },
      { ""outboundTag"": ""direct"", ""ip"": [ ""geoip:private"", ""geoip:ir"" ] },
      { ""outboundTag"": ""redirect-out-h211"", ""network"": ""tcp"", ""port"": 443, ""ip"": [ ""geoip:fastly"" ] },
      { ""outboundTag"": ""direct"", ""port"": ""0-65535"" }
    ]
  }
}";

        private string CoreFolder => System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
        private string ConfigPath => System.IO.Path.Combine(CoreFolder, "MITM-DomainFronting.json");

        public MainWindow()
        {
            InitializeComponent();
            coreManager = new CoreManager();
            monitorTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            monitorTimer.Tick += MonitorTimer_Tick;

            if (!Directory.Exists(CoreFolder)) Directory.CreateDirectory(CoreFolder);
            if (!File.Exists(ConfigPath)) File.WriteAllText(ConfigPath, DEFAULT_JSON);

            NetworkChange.NetworkAvailabilityChanged += NetworkChange_NetworkAvailabilityChanged;
            UpdateCharts(0, 0);
            UpdateUI(false);
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            if (ViewHome == null) return;
            ViewHome.Visibility = ViewConfig.Visibility = Visibility.Collapsed;

            var rb = sender as RadioButton;
            if (rb == TabHome)
            {
                TxtHeader.Text = "MITM Connect";
                ViewHome.Visibility = Visibility.Visible;
            }
            else if (rb == TabConfig)
            {
                TxtHeader.Text = "CONFIGURATION";
                ViewConfig.Visibility = Visibility.Visible;
                TxtJsonConfig.Text = File.ReadAllText(ConfigPath);
            }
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
            UpdateLog("Initializing Engine...");
            UpdateUI(false, true);

            await EnsureCertificateGenerated();

            bool certReady = await CertificateManager.SetupCertificateAsync(UpdateLog);
            if (certReady)
            {
                bool coreStarted = coreManager.StartCore(UpdateLog);
                if (coreStarted)
                {
                    isConnected = true;
                    ResetTrafficStats();
                    monitorTimer.Start();
                    UpdateUI(true, false);
                    UpdateLog("Secure Tunnel Established.");
                }
                else
                {
                    UpdateUI(false, false);
                    UpdateLog("Engine failed to start.");
                }
            }
            else
            {
                UpdateUI(false, false);
                UpdateLog("Certificate authorization failed.");
            }
            isConnecting = false;
        }

        private void DisconnectProxy()
        {
            coreManager.StopCore(UpdateLog);
            monitorTimer.Stop();
            isConnected = false;
            UpdateUI(false, false);
            UpdateLog("System Offline.");

            dlHistory = new Queue<long>(new long[50]);
            ulHistory = new Queue<long>(new long[50]);
            UpdateCharts(0, 0);
        }

        private void NetworkChange_NetworkAvailabilityChanged(object sender, NetworkAvailabilityEventArgs e)
        {
            Dispatcher.Invoke(async () =>
            {
                if (e.IsAvailable && isConnected && !isConnecting)
                {
                    UpdateLog("Network adapted; re-routing...");
                    coreManager.StopCore(UpdateLog);
                    await ConnectProxyAsync();
                }
            });
        }

        private async Task EnsureCertificateGenerated()
        {
            string crtPath = System.IO.Path.Combine(CoreFolder, "mycert.crt");
            string xrayPath = System.IO.Path.Combine(CoreFolder, "xray.exe");

            if (!File.Exists(crtPath) && File.Exists(xrayPath))
            {
                UpdateLog("Generating RSA-Certificates...");
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = xrayPath,
                        Arguments = "tls cert -ca -file=mycert",
                        WorkingDirectory = CoreFolder,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using (Process process = Process.Start(psi)) { await Task.Run(() => process.WaitForExit()); }
                }
                catch { }
            }
        }

        private async void MonitorTimer_Tick(object sender, EventArgs e)
        {
            long currentBytesReceived = GetTotalBytes(true);
            long currentBytesSent = GetTotalBytes(false);

            long dlSpeed = Math.Max(0, currentBytesReceived - previousBytesReceived);
            long ulSpeed = Math.Max(0, currentBytesSent - previousBytesSent);

            totalSessionBytesReceived += dlSpeed;
            totalSessionBytesSent += ulSpeed;

            previousBytesReceived = currentBytesReceived;
            previousBytesSent = currentBytesSent;

            TxtDlSpeed.Text = FormatSize(dlSpeed) + "/s";
            TxtUlSpeed.Text = FormatSize(ulSpeed) + "/s";
            TxtDlTotal.Text = "Total: " + FormatSize(totalSessionBytesReceived);
            TxtUlTotal.Text = "Total: " + FormatSize(totalSessionBytesSent);

            UpdateCharts(dlSpeed, ulSpeed);

            long latency = await CheckTcpLatencyAsync("www.google.com", 443);
            TxtPing.Text = latency != -1 ? $"{latency} ms" : "Timeout";
        }

        private void UpdateCharts(long dlSpeed, long ulSpeed)
        {
            if (dlHistory.Count >= 50) dlHistory.Dequeue();
            if (ulHistory.Count >= 50) ulHistory.Dequeue();

            dlHistory.Enqueue(dlSpeed);
            ulHistory.Enqueue(ulSpeed);

            DrawChart(dlHistory, PolyDL, CanvasDL, 1024 * 500);
            DrawChart(ulHistory, PolyUL, CanvasUL, 1024 * 500);
        }

        private void DrawChart(Queue<long> data, Polygon polygon, Canvas canvas, long baselineMax)
        {
            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;
            if (width == 0 || height == 0) return;

            long max = data.Max();
            if (max < baselineMax) max = baselineMax;

            PointCollection points = new PointCollection();
            points.Add(new Point(0, height));

            double stepX = width / 49.0;
            int i = 0;
            foreach (var val in data)
            {
                double x = i * stepX;
                double y = height - ((double)val / max * (height - 4)) - 2;
                points.Add(new Point(x, y));
                i++;
            }

            points.Add(new Point(width, height));
            polygon.Points = points;
        }

        private async Task<long> CheckTcpLatencyAsync(string host, int port)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    var sw = Stopwatch.StartNew();
                    var connectTask = tcp.ConnectAsync(host, port);
                    if (await Task.WhenAny(connectTask, Task.Delay(2000)) == connectTask && tcp.Connected)
                    {
                        sw.Stop();
                        return sw.ElapsedMilliseconds;
                    }
                }
            }
            catch { }
            return -1;
        }

        private void ResetTrafficStats()
        {
            previousBytesReceived = GetTotalBytes(true);
            previousBytesSent = GetTotalBytes(false);
            totalSessionBytesReceived = 0;
            totalSessionBytesSent = 0;
            TxtDlTotal.Text = "Total: 0 MB";
            TxtUlTotal.Text = "Total: 0 MB";
            TxtDlSpeed.Text = "0 KB/s";
            TxtUlSpeed.Text = "0 KB/s";
            TxtPing.Text = "-- ms";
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

        private void UpdateUI(bool connected, bool isLoading = false)
        {
            if (isLoading)
            {
                BtnToggle.IsEnabled = false;
                BtnIcon.Visibility = Visibility.Collapsed;
                SpinnerCircle.Visibility = Visibility.Visible;

                BtnToggle.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
                BtnToggle.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));

                TxtStatusText.Text = "CONNECTING...";
                TxtStatusText.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                BtnShadow.Color = Color.FromRgb(56, 189, 248);
            }
            else
            {
                BtnToggle.IsEnabled = true;
                BtnIcon.Visibility = Visibility.Visible;
                SpinnerCircle.Visibility = Visibility.Collapsed;

                if (connected)
                {
                    BtnToggle.Background = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                    BtnToggle.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                    BtnIcon.Kind = PackIconKind.ShieldCheck;
                    BtnIcon.Foreground = new SolidColorBrush(Color.FromRgb(15, 17, 21)); 
                    BtnShadow.Color = Color.FromRgb(56, 189, 248);

                    TxtStatusText.Text = "PROTECTION SECURED";
                    TxtStatusText.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                }
                else
                {
                    BtnToggle.Background = new SolidColorBrush(Color.FromRgb(30, 41, 59));
                    BtnToggle.BorderBrush = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                    BtnIcon.Kind = PackIconKind.Power;
                    BtnIcon.Foreground = new SolidColorBrush(Color.FromRgb(56, 189, 248));
                    BtnShadow.Color = Color.FromRgb(0, 0, 0);

                    TxtStatusText.Text = "SYSTEM STANDBY";
                    TxtStatusText.Foreground = new SolidColorBrush(Color.FromRgb(100, 116, 139));

                    TxtDlSpeed.Text = "0 KB/s";
                    TxtUlSpeed.Text = "0 KB/s";
                    TxtPing.Text = "-- ms";
                }
            }
        }

        private void UpdateLog(string msg) => TxtLog.Text = msg;

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            if (isConnected) coreManager.StopCore(UpdateLog);
            Application.Current.Shutdown();
        }

        private void BtnTelegram_Click(object sender, RoutedEventArgs e) => System.Diagnostics.Process.Start(new ProcessStartInfo("https://t.me/King_network7") { UseShellExecute = true });

        private void BtnSaveSettings_Click(object sender, RoutedEventArgs e)
        {
            File.WriteAllText(ConfigPath, TxtJsonConfig.Text);
            MessageBox.Show("Configuration Saved Successfully!", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnRestoreDefault_Click(object sender, RoutedEventArgs e)
        {
            TxtJsonConfig.Text = DEFAULT_JSON;
            File.WriteAllText(ConfigPath, DEFAULT_JSON);
            MessageBox.Show("Stable Configuration Restored!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}