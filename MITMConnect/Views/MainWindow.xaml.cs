using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using MaterialDesignThemes.Wpf;
using MITMConnect.Services;
using MITMConnect.ViewModels;
using MITMConnect.Views.Dialogs;
using Application = System.Windows.Application;
using Control = System.Windows.Controls.Control;
using Point = System.Windows.Point;

namespace MITMConnect.Views
{
    public partial class MainWindow : Window
    {
        private readonly SettingsService settingsService;
        private readonly TrayIconService trayService;
        private readonly MainViewModel viewModel;
        private readonly DispatcherTimer windowSaveTimer;

        private bool forceExit;
        private bool askDialogInFlight;
        private bool restoringWindowState;

        static MainWindow()
        {
            FocusVisualStyleProperty.OverrideMetadata(typeof(Control), new FrameworkPropertyMetadata(null));
        }

        public MainWindow()
        {
            InitializeComponent();

            settingsService = new SettingsService();
            App.ApplyTheme(settingsService.Settings.IsDarkTheme);
            App.ApplyLanguage(settingsService.Settings.Language);
            trayService = new TrayIconService();
            viewModel = new MainViewModel(new CoreService(), new CertificateService(), settingsService);
            DataContext = viewModel;

            windowSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            windowSaveTimer.Tick += (_, _) =>
            {
                windowSaveTimer.Stop();
                PersistWindowPlacement();
            };

            RestoreWindowPlacement();

            viewModel.TrafficUpdated += (_, _) => Dispatcher.BeginInvoke(UpdateCharts);
            viewModel.ConnectionStateChanged += () => Dispatcher.BeginInvoke(() =>
                trayService.UpdateState(viewModel.IsConnected, viewModel.IsConnecting));

            trayService.RequestShow += (_, _) => Dispatcher.BeginInvoke(ShowFromTray);
            trayService.RequestToggleConnection += (_, _) => Dispatcher.BeginInvoke(async () => await viewModel.ToggleConnectionAsync());
            trayService.RequestExit += (_, _) => Dispatcher.BeginInvoke(ExitApplicationAsync);

            LocationChanged += (_, _) => ScheduleWindowStateSave();
            SizeChanged += (_, _) => ScheduleWindowStateSave();
            StateChanged += OnWindowStateChanged;
            Closing += OnWindowClosing;

            Loaded += OnWindowLoaded;
            CanvasDL.SizeChanged += (_, _) => UpdateCharts();
            CanvasUL.SizeChanged += (_, _) => UpdateCharts();
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            EnsureVisibleOnSomeScreen();

            if (settingsService.Settings.WindowMaximized && WindowState == WindowState.Normal)
            {
                restoringWindowState = true;
                try { WindowState = WindowState.Maximized; }
                finally { restoringWindowState = false; }
            }

            UpdateCharts();
            trayService.Initialize();
            trayService.UpdateState(viewModel.IsConnected, viewModel.IsConnecting);

            if (settingsService.Settings.StartMinimized)
            {
                HideToTray();
            }

            if (settingsService.Settings.AutoConnect && !viewModel.IsConnected && !viewModel.IsConnecting)
            {
                await viewModel.ConnectProxyAsync();
            }
        }

        private void RestoreWindowPlacement()
        {
            restoringWindowState = true;
            try
            {
                var s = settingsService.Settings;
                if (s.WindowWidth is { } w && double.IsFinite(w) && w >= MinWidth && w <= MaxWidth)
                    Width = w;
                if (s.WindowHeight is { } h && double.IsFinite(h) && h >= MinHeight && h <= MaxHeight)
                    Height = h;
                if (s.WindowLeft is { } left && s.WindowTop is { } top && double.IsFinite(left) && double.IsFinite(top))
                {
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Left = left;
                    Top = top;
                }
                if (s.SidebarCompact.HasValue)
                {
                    ApplySidebarCompactState(s.SidebarCompact.Value);
                }
            }
            finally
            {
                restoringWindowState = false;
            }
        }

        private void ScheduleWindowStateSave()
        {
            if (restoringWindowState || !IsLoaded) return;
            windowSaveTimer.Stop();
            windowSaveTimer.Start();
        }

        private void PersistWindowPlacement()
        {
            windowSaveTimer.Stop();
            var s = settingsService.Settings;
            bool changed = false;

            if (WindowState != WindowState.Minimized)
            {
                bool isMax = WindowState == WindowState.Maximized;
                if (s.WindowMaximized != isMax)
                {
                    s.WindowMaximized = isMax;
                    changed = true;
                }
            }

            Rect bounds = WindowState == WindowState.Normal
                ? new Rect(Left, Top, ActualWidth > 0 ? ActualWidth : Width, ActualHeight > 0 ? ActualHeight : Height)
                : RestoreBounds;

            if (bounds != Rect.Empty &&
                double.IsFinite(bounds.Left) && double.IsFinite(bounds.Top) &&
                double.IsFinite(bounds.Width) && double.IsFinite(bounds.Height) &&
                bounds.Width >= MinWidth && bounds.Height >= MinHeight)
            {
                if (s.WindowLeft != bounds.Left) { s.WindowLeft = bounds.Left; changed = true; }
                if (s.WindowTop != bounds.Top) { s.WindowTop = bounds.Top; changed = true; }
                if (s.WindowWidth != bounds.Width) { s.WindowWidth = bounds.Width; changed = true; }
                if (s.WindowHeight != bounds.Height) { s.WindowHeight = bounds.Height; changed = true; }
            }

            if (changed)
            {
                settingsService.SaveQuietly();
            }
        }

        private void EnsureVisibleOnSomeScreen()
        {
            if (WindowState != WindowState.Normal) return;

            double workWidth = SystemParameters.WorkArea.Width;
            double workHeight = SystemParameters.WorkArea.Height;
            if (workWidth > 0 && Width > workWidth) Width = Math.Max(MinWidth, workWidth);
            if (workHeight > 0 && Height > workHeight) Height = Math.Max(MinHeight, workHeight);

            double deskLeft = SystemParameters.VirtualScreenLeft;
            double deskTop = SystemParameters.VirtualScreenTop;
            double deskWidth = SystemParameters.VirtualScreenWidth;
            double deskHeight = SystemParameters.VirtualScreenHeight;
            if (deskWidth <= 0 || deskHeight <= 0) return;

            double curWidth = ActualWidth > 0 ? Math.Min(ActualWidth, Width) : (Width > 0 ? Width : 1000);
            double curHeight = ActualHeight > 0 ? Math.Min(ActualHeight, Height) : (Height > 0 ? Height : 680);

            const double keepVisible = 120;
            bool offScreen =
                Left + curWidth < deskLeft + keepVisible ||
                Left > deskLeft + deskWidth - keepVisible ||
                Top + curHeight < deskTop + keepVisible ||
                Top > deskTop + deskHeight - keepVisible ||
                Top < SystemParameters.WorkArea.Top;

            if (!offScreen) return;

            Left = SystemParameters.WorkArea.Left + Math.Max(0, (workWidth - curWidth) / 2);
            Top = SystemParameters.WorkArea.Top + Math.Max(0, (workHeight - curHeight) / 2);
        }

        private void OnWindowStateChanged(object? sender, EventArgs e)
        {
            ScheduleWindowStateSave();

            if (IconMaximize != null)
            {
                IconMaximize.Kind = WindowState == WindowState.Maximized
                    ? PackIconKind.WindowRestore
                    : PackIconKind.WindowMaximize;
            }

            if (WindowState == WindowState.Minimized && !forceExit && settingsService.Settings.MinimizeToTray)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
                {
                    if (WindowState == WindowState.Minimized && !forceExit)
                    {
                        HideToTray();
                    }
                }));
            }
        }

        private void OnWindowClosing(object? sender, CancelEventArgs e)
        {
            PersistWindowPlacement();
            if (forceExit) return;

            string action = (settingsService.Settings.OnCloseAction ?? "ask").ToLowerInvariant();
            switch (action)
            {
                case "exit":
                    e.Cancel = true;
                    _ = ExitApplicationAsync();
                    return;

                case "minimize":
                case "tray":
                    e.Cancel = true;
                    HideToTray();
                    return;

                default:
                    e.Cancel = true;
                    if (askDialogInFlight) return;
                    askDialogInFlight = true;
                    Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(ShowCloseConfirmation));
                    return;
            }
        }

        private void ShowCloseConfirmation()
        {
            try
            {
                var dialog = new CloseConfirmationDialog { Owner = this };
                bool? ok = dialog.ShowDialog();
                if (ok != true || dialog.Result == CloseAction.Cancel) return;

                if (dialog.RememberChoice)
                {
                    viewModel.OnCloseAction = dialog.Result == CloseAction.Minimize ? "minimize" : "exit";
                }

                if (dialog.Result == CloseAction.Minimize)
                {
                    HideToTray();
                }
                else
                {
                    _ = ExitApplicationAsync();
                }
            }
            finally
            {
                askDialogInFlight = false;
            }
        }

        private async Task ExitApplicationAsync()
        {
            if (forceExit) return;
            forceExit = true;

            try
            {
                await viewModel.DisconnectProxyAsync();
            }
            catch
            {
            }

            viewModel.Dispose();
            trayService.Dispose();
            Application.Current.Shutdown();
        }

        private void HideToTray()
        {
            Hide();
            trayService.ShowMinimizedNotification();
        }

        private void ShowFromTray()
        {
            Show();
            if (WindowState == WindowState.Minimized)
            {
                WindowState = WindowState.Normal;
            }
            Activate();
            Focus();
        }

        public void BringToFrontFromSingleInstance()
        {
            ShowFromTray();
            Topmost = true;
            Topmost = false;
        }

        private void BtnMinimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e) => Close();

        public static readonly DependencyProperty IsSidebarCompactProperty = DependencyProperty.Register(
            nameof(IsSidebarCompact), typeof(bool), typeof(MainWindow), new PropertyMetadata(false));

        public bool IsSidebarCompact
        {
            get => (bool)GetValue(IsSidebarCompactProperty);
            set => SetValue(IsSidebarCompactProperty, value);
        }

        private void OnToggleSidebarClicked(object sender, RoutedEventArgs e)
        {
            ApplySidebarCompactState(!IsSidebarCompact);
            settingsService.Settings.SidebarCompact = IsSidebarCompact;
            settingsService.SaveQuietly();
        }

        private void ApplySidebarCompactState(bool compact)
        {
            IsSidebarCompact = compact;
            SidebarColumn.Width = new GridLength(compact ? 72 : 210);
            var textVis = compact ? Visibility.Collapsed : Visibility.Visible;
            if (TelegramLabel != null) TelegramLabel.Visibility = textVis;
            if (SidebarVersionText != null) SidebarVersionText.Visibility = textVis;
        }

        private void ConsoleLogBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is System.Windows.Controls.TextBox textBox)
            {
                textBox.ScrollToEnd();
            }
        }

        private void UpdateCharts()
        {
            long[] dlData;
            long[] ulData;

            lock (viewModel.DlHistory) dlData = viewModel.DlHistory.ToArray();
            lock (viewModel.UlHistory) ulData = viewModel.UlHistory.ToArray();

            DrawChart(dlData, PolyDL, CanvasDL, 1024 * 500);
            DrawChart(ulData, PolyUL, CanvasUL, 1024 * 500);
        }

        private static void DrawChart(long[] data, Polygon polygon, Canvas canvas, long baselineMax)
        {
            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;
            if (width <= 0 || height <= 0) return;

            long max = data.Length > 0 ? data.Max() : 0;
            if (max < baselineMax) max = baselineMax;

            var points = new PointCollection { new Point(0, height) };
            double stepX = width / 49.0;
            for (int i = 0; i < data.Length; i++)
            {
                double x = i * stepX;
                double y = height - ((double)data[i] / max * (height - 4)) - 2;
                points.Add(new Point(x, y));
            }
            points.Add(new Point(width, height));
            polygon.Points = points;
        }

        #region Win32 WM_GETMINMAXINFO (DPI-aware Maximization)

        private const int WM_GETMINMAXINFO = 0x0024;
        private const int MONITOR_DEFAULTTONEAREST = 2;

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle)?.AddHook(WindowProc);
        }

        private IntPtr WindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_GETMINMAXINFO)
            {
                WmGetMinMaxInfo(hwnd, lParam);
                handled = true;
            }
            return IntPtr.Zero;
        }

        private void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
        {
            MINMAXINFO mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                var info = new MONITORINFO { cbSize = Marshal.SizeOf(typeof(MONITORINFO)) };
                if (GetMonitorInfo(monitor, ref info))
                {
                    mmi.ptMaxPosition.X = Math.Abs(info.rcWork.Left - info.rcMonitor.Left);
                    mmi.ptMaxPosition.Y = Math.Abs(info.rcWork.Top - info.rcMonitor.Top);
                    mmi.ptMaxSize.X = Math.Abs(info.rcWork.Right - info.rcWork.Left);
                    mmi.ptMaxSize.Y = Math.Abs(info.rcWork.Bottom - info.rcWork.Top);
                }
            }

            var source = HwndSource.FromHwnd(hwnd);
            double dpiX = source?.CompositionTarget?.TransformToDevice.M11 ?? 1.0;
            double dpiY = source?.CompositionTarget?.TransformToDevice.M22 ?? 1.0;
            mmi.ptMinTrackSize.X = (int)Math.Ceiling(MinWidth * dpiX);
            mmi.ptMinTrackSize.Y = (int)Math.Ceiling(MinHeight * dpiY);

            Marshal.StructureToPtr(mmi, lParam, true);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X; public int Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MINMAXINFO
        {
            public POINT ptReserved;
            public POINT ptMaxSize;
            public POINT ptMaxPosition;
            public POINT ptMinTrackSize;
            public POINT ptMaxTrackSize;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public int dwFlags;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left; public int Top; public int Right; public int Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        #endregion
    }
}
