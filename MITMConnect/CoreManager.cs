using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace MITM_Client
{
    public class CoreManager
    {
        private Process xrayProcess;

        [DllImport("wininet.dll")]
        public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
        public const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        public const int INTERNET_OPTION_REFRESH = 37;

        public bool StartCore(Action<string> logCallback)
        {
            try
            {
                string coreFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
                string xrayPath = Path.Combine(coreFolder, "xray.exe");
                string configPath = Path.Combine(coreFolder, "MITM-DomainFronting.json");

                if (!File.Exists(xrayPath) || !File.Exists(configPath))
                {
                    logCallback("Error: xray.exe or json config not found in Core folder!");
                    return false;
                }

                StopCore(logCallback);

                logCallback("Starting Xray core in background...");
                xrayProcess = new Process();
                xrayProcess.StartInfo.FileName = xrayPath;
                xrayProcess.StartInfo.Arguments = "-c MITM-DomainFronting.json";
                xrayProcess.StartInfo.WorkingDirectory = coreFolder;
                xrayProcess.StartInfo.CreateNoWindow = true; 
                xrayProcess.StartInfo.UseShellExecute = false;
                xrayProcess.Start();

                SetSystemProxy(true, "127.0.0.1:10808");
                logCallback("System proxy activated (127.0.0.1:10808).");

                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Core Start Error: {ex.Message}");
                return false;
            }
        }

        public void StopCore(Action<string> logCallback)
        {
            try
            {
                SetSystemProxy(false, "");
                logCallback("System proxy disabled.");

                Process[] processes = Process.GetProcessesByName("xray");
                foreach (var process in processes)
                {
                    process.Kill();
                }

                if (xrayProcess != null && !xrayProcess.HasExited)
                {
                    xrayProcess.Kill();
                    xrayProcess.Dispose();
                }
                logCallback("Xray core stopped.");
            }
            catch (Exception ex)
            {
                logCallback($"Core Stop Error: {ex.Message}");
            }
        }

        private void SetSystemProxy(bool enable, string proxyAddress)
        {
            string registryKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(registryKey, true))
            {
                if (enable)
                {
                    key.SetValue("ProxyEnable", 1);
                    key.SetValue("ProxyServer", $"http={proxyAddress};https={proxyAddress}");
                    key.SetValue("ProxyOverride", "<local>;127.0.0.1;localhost");
                }
                else
                {
                    key.SetValue("ProxyEnable", 0);
                }
            }

            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }
    }
}