using System;
using System.Linq;
using System.Threading;
using System.Windows;
using MaterialDesignThemes.Wpf;
using MITMConnect.Views;

namespace MITMConnect
{
    public partial class App : System.Windows.Application
    {
        private const string SingleInstanceMutexName = @"Local\MITMConnect_SingleInstance_Mutex";
        private const string ShowWindowEventName = @"Local\MITMConnect_ShowWindow_Event";

        private Mutex? singleInstanceMutex;
        private EventWaitHandle? showWindowEvent;
        private Thread? showWindowListener;
        private volatile bool shuttingDown;

        protected override void OnStartup(StartupEventArgs e)
        {
            bool createdNew;
            try
            {
                singleInstanceMutex = new Mutex(true, SingleInstanceMutexName, out createdNew);
            }
            catch (AbandonedMutexException)
            {
                createdNew = true;
            }

            if (!createdNew)
            {
                try
                {
                    if (EventWaitHandle.TryOpenExisting(ShowWindowEventName, out var existingEvent))
                    {
                        using (existingEvent)
                        {
                            existingEvent.Set();
                        }
                    }
                }
                catch
                {
                }

                Shutdown();
                return;
            }

            try
            {
                showWindowEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowWindowEventName);
                showWindowListener = new Thread(ListenForShowWindowSignal)
                {
                    IsBackground = true,
                    Name = "SingleInstanceWakeup"
                };
                showWindowListener.Start();
            }
            catch
            {
            }

            base.OnStartup(e);
        }

        private void ListenForShowWindowSignal()
        {
            while (!shuttingDown && showWindowEvent != null)
            {
                try
                {
                    if (!showWindowEvent.WaitOne()) continue;
                    if (shuttingDown) break;

                    Dispatcher?.BeginInvoke(() =>
                    {
                        if (MainWindow is MainWindow mw)
                        {
                            mw.BringToFrontFromSingleInstance();
                        }
                    });
                }
                catch
                {
                    break;
                }
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            shuttingDown = true;
            try { showWindowEvent?.Set(); } catch { }
            try { showWindowEvent?.Dispose(); } catch { }
            showWindowEvent = null;

            try { singleInstanceMutex?.ReleaseMutex(); } catch { }
            try { singleInstanceMutex?.Dispose(); } catch { }
            singleInstanceMutex = null;

            base.OnExit(e);
        }

        public static void ApplyTheme(bool isDark)
        {
            if (Current == null) return;

            var paletteHelper = new PaletteHelper();
            var theme = paletteHelper.GetTheme();
            theme.SetBaseTheme(isDark ? BaseTheme.Dark : BaseTheme.Light);
            paletteHelper.SetTheme(theme);

            var dicts = Current.Resources.MergedDictionaries;
            var existing = dicts.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.Contains("Theme.Dark.xaml") ||
                 d.Source.OriginalString.Contains("Theme.Light.xaml")));

            if (existing != null)
            {
                dicts.Remove(existing);
            }

            string target = isDark
                ? "pack://application:,,,/Resources/Theme.Dark.xaml"
                : "pack://application:,,,/Resources/Theme.Light.xaml";

            dicts.Insert(2, new ResourceDictionary { Source = new Uri(target, UriKind.Absolute) });
        }

        public static void ApplyLanguage(string? language)
        {
            if (Current == null) return;

            string lang = string.Equals(language, "fa", StringComparison.OrdinalIgnoreCase) ? "fa" : "en";
            var dicts = Current.Resources.MergedDictionaries;

            var existing = dicts.FirstOrDefault(d =>
                d.Source != null &&
                (d.Source.OriginalString.Contains("Strings.en.xaml") ||
                 d.Source.OriginalString.Contains("Strings.fa.xaml")));

            if (existing != null)
            {
                dicts.Remove(existing);
            }

            string target = $"pack://application:,,,/Resources/Strings.{lang}.xaml";
            dicts.Add(new ResourceDictionary { Source = new Uri(target, UriKind.Absolute) });

            Current.Resources["UI.FlowDirection"] = lang == "fa"
                ? System.Windows.FlowDirection.RightToLeft
                : System.Windows.FlowDirection.LeftToRight;
        }
    }
}
