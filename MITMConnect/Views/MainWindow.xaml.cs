using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using MITMConnect.ViewModels;

namespace MITMConnect.Views
{
    public partial class MainWindow : Window
    {
        private bool isExiting;
        private bool firstHideToTray = true;

        static MainWindow()
        {
            FrameworkElement.FocusVisualStyleProperty.OverrideMetadata(typeof(Control), new FrameworkPropertyMetadata(null));
        }

        public MainWindow()
        {
            InitializeComponent();

            var viewModel = new MainViewModel();
            DataContext = viewModel;

            viewModel.TrafficUpdated += (dl, ul) =>
            {
                Dispatcher.BeginInvoke(new Action(UpdateCharts));
            };

            Loaded += (s, e) => UpdateCharts();

            CanvasDL.SizeChanged += (s, e) => UpdateCharts();
            CanvasUL.SizeChanged += (s, e) => UpdateCharts();
        }

        private void Window_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) DragMove();
        }

        private void UpdateCharts()
        {
            if (DataContext is MainViewModel vm)
            {
                long[] dlData;
                long[] ulData;

                lock (vm.DlHistory)
                {
                    dlData = vm.DlHistory.ToArray();
                }

                lock (vm.UlHistory)
                {
                    ulData = vm.UlHistory.ToArray();
                }

                DrawChart(dlData, PolyDL, CanvasDL, 1024 * 500);
                DrawChart(ulData, PolyUL, CanvasUL, 1024 * 500);
            }
        }

        private void DrawChart(long[] data, Polygon polygon, Canvas canvas, long baselineMax)
        {
            double width = canvas.ActualWidth;
            double height = canvas.ActualHeight;
            if (width == 0 || height == 0) return;

            long max = data.Length > 0 ? data.Max() : 0;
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

        private void BtnMinimize_Click(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void BtnMaximize_Click(object sender, RoutedEventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                WindowState = WindowState.Normal;
            }
            else
            {
                WindowState = WindowState.Maximized;
            }
        }

        private void BtnClose_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void HideToTray()
        {
            Hide();

            if (firstHideToTray)
            {
                firstHideToTray = false;
                try
                {
                    TrayIcon?.ShowNotification(
                        title: "MITMConnect",
                        message: "Still running in the system tray. Right-click the icon to Exit.",
                        icon: H.NotifyIcon.Core.NotificationIcon.Info);
                }
                catch { }
            }
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr handle = new WindowInteropHelper(this).Handle;
            HwndSource.FromHwnd(handle).AddHook(WindowProc);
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

        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState == WindowState.Maximized)
            {
                MainBorder.Margin = new Thickness(0);
                MainBorder.CornerRadius = new CornerRadius(0);
                MainBorder.BorderThickness = new Thickness(0);
                if (LeftNavBarBorder != null)
                    LeftNavBarBorder.CornerRadius = new CornerRadius(0); // Flatten navigation panel in maximized state!
                if (IconMaximize != null)
                    IconMaximize.Kind = MaterialDesignThemes.Wpf.PackIconKind.WindowRestore;
            }
            else if (WindowState == WindowState.Normal)
            {
                MainBorder.Margin = new Thickness(30);
                MainBorder.CornerRadius = new CornerRadius(28);
                MainBorder.BorderThickness = new Thickness(1.5);
                if (LeftNavBarBorder != null)
                    LeftNavBarBorder.CornerRadius = new CornerRadius(28, 0, 0, 28); // Restore rounded navigation corners!
                if (IconMaximize != null)
                    IconMaximize.Kind = MaterialDesignThemes.Wpf.PackIconKind.WindowMaximize;
            }
        }

        private void Window_Closing(object sender, CancelEventArgs e)
        {
            if (isExiting) return;
            e.Cancel = true;
            ExitDialogOverlay.Visibility = Visibility.Visible;
        }

        private void BtnConfirmExit_Click(object sender, RoutedEventArgs e)
        {
            isExiting = true;
            if (DataContext is MainViewModel vm)
            {
                Task.Run(async () => await vm.DisconnectProxyAsync()).Wait(3000);
                vm.Dispose();
            }
            try { TrayIcon?.Dispose(); } catch { }
            Application.Current.Shutdown();
        }

        private void BtnConfirmTray_Click(object sender, RoutedEventArgs e)
        {
            ExitDialogOverlay.Visibility = Visibility.Collapsed;
            HideToTray();
        }

        private void BtnCancelExit_Click(object sender, RoutedEventArgs e)
        {
            ExitDialogOverlay.Visibility = Visibility.Collapsed;
        }

        private void TrayIcon_LeftMouseUp(object sender, RoutedEventArgs e) => ShowFromTray();
        private void TrayShow_Click(object sender, RoutedEventArgs e) => ShowFromTray();

        private void ShowFromTray()
        {
            Show();
            WindowState = WindowState.Normal;
            Activate();
            Focus();
        }

        private void TrayShowBtn_Click(object sender, RoutedEventArgs e)
        {
            CloseTrayMenu();
            ShowFromTray();
        }

        private void TrayToggleBtn_Click(object sender, RoutedEventArgs e)
        {
            CloseTrayMenu();
        }

        private async void TrayExitBtn_Click(object sender, RoutedEventArgs e)
        {
            CloseTrayMenu();
            isExiting = true;
            if (DataContext is MainViewModel vm)
            {
                await vm.DisconnectProxyAsync();
                vm.Dispose();
            }
            try { TrayIcon?.Dispose(); } catch { }
            Application.Current.Shutdown();
        }

        private void CloseTrayMenu()
        {
            if (TrayIcon.ContextMenu != null)
            {
                TrayIcon.ContextMenu.IsOpen = false;
            }
        }

        private void ConsoleLogBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (sender is TextBox textBox)
            {
                textBox.ScrollToEnd();
            }
        }

        #region Win32 P/Invoke for Perfect Maximization

        private const int WM_GETMINMAXINFO = 0x0024;
        private const int MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT
        {
            public int X;
            public int Y;
        }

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
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int dwFlags);

        private void WmGetMinMaxInfo(IntPtr hwnd, IntPtr lParam)
        {
            MINMAXINFO mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);

            IntPtr monitor = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
            if (monitor != IntPtr.Zero)
            {
                MONITORINFO monitorInfo = new MONITORINFO();
                monitorInfo.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                GetMonitorInfo(monitor, ref monitorInfo);

                RECT rcWorkArea = monitorInfo.rcWork;
                RECT rcMonitorArea = monitorInfo.rcMonitor;

                mmi.ptMaxPosition.X = rcWorkArea.Left - rcMonitorArea.Left;
                mmi.ptMaxPosition.Y = rcWorkArea.Top - rcMonitorArea.Top;
                mmi.ptMaxSize.X = rcWorkArea.Right - rcWorkArea.Left;
                mmi.ptMaxSize.Y = rcWorkArea.Bottom - rcWorkArea.Top;
                
                mmi.ptMinTrackSize.X = 800;
                mmi.ptMinTrackSize.Y = 600;
            }

            Marshal.StructureToPtr(mmi, lParam, true);
        }

        #endregion
    }
}
