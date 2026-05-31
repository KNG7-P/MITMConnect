using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MITMConnect.Services
{
    public class CoreService : ICoreService
    {
        private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private const int XrayShutdownTimeoutMs = 3000;
        private const int XrayHealthCheckDelayMs = 1500;

        private Process? xrayProcess;
        private bool isRunning;

        private bool hasSavedProxy;
        private object? savedProxyEnable;
        private object? savedProxyServer;
        private object? savedProxyOverride;

        [DllImport("wininet.dll")]
        public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
        public const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        public const int INTERNET_OPTION_REFRESH = 37;

        public bool IsRunning => isRunning;

        public async Task<bool> StartCoreAsync(Action<string> logCallback, int port)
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

                try
                {
                    var runningXrays = Process.GetProcessesByName("xray");
                    if (runningXrays.Length > 0)
                    {
                        logCallback($"Warning: Found {runningXrays.Length} other instance(s) of xray.exe running. Terminating them to avoid port conflicts...");
                        foreach (var p in runningXrays)
                        {
                            try
                            {
                                p.Kill();
                                p.WaitForExit(1500);
                                logCallback($"Successfully terminated existing xray.exe process (PID: {p.Id}).");
                            }
                            catch (Exception ex)
                            {
                                logCallback($"Warning: Could not terminate existing xray.exe process (PID: {p.Id}): {ex.Message}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    logCallback($"Warning: Error scanning for existing xray.exe processes: {ex.Message}");
                }

                await StopCoreAsync(logCallback);

                try
                {
                    var ipProperties = System.Net.NetworkInformation.IPGlobalProperties.GetIPGlobalProperties();
                    var activeListeners = ipProperties.GetActiveTcpListeners();
                    bool isPortOccupied = false;
                    foreach (var listener in activeListeners)
                    {
                        if (listener.Port == port)
                        {
                            isPortOccupied = true;
                            break;
                        }
                    }

                    if (isPortOccupied)
                    {
                        logCallback($"[CRITICAL] Port Conflict: Local port {port} is already in use by another application on this PC!");
                        logCallback("Suggestion: Please close the conflicting application (e.g. another proxy tool, Clash, v2rayN) or go to 'Settings' and select a different Local Port.");
                        return false;
                    }
                }
                catch (Exception ex)
                {
                    logCallback($"Warning: Could not perform advanced port occupation check: {ex.Message}");
                }

                logCallback("Starting Xray core in background...");
                xrayProcess = new Process();
                xrayProcess.StartInfo.FileName = xrayPath;
                xrayProcess.StartInfo.Arguments = "-c MITM-DomainFronting.json";
                xrayProcess.StartInfo.WorkingDirectory = coreFolder;
                xrayProcess.StartInfo.CreateNoWindow = true;
                xrayProcess.StartInfo.UseShellExecute = false;
                
                xrayProcess.StartInfo.RedirectStandardError = true;
                xrayProcess.StartInfo.RedirectStandardOutput = true;

                xrayProcess.OutputDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        logCallback($"[Core] {e.Data}");
                    }
                };

                xrayProcess.ErrorDataReceived += (sender, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                    {
                        logCallback($"[Core Error] {e.Data}");
                    }
                };

                try
                {
                    xrayProcess.Start();
                }
                catch (System.ComponentModel.Win32Exception winEx)
                {
                    logCallback($"Core Start Critical Error: Permission denied or file locked. Make sure xray.exe is not locked by another program. Details: {winEx.Message}");
                    xrayProcess.Dispose();
                    xrayProcess = null;
                    return false;
                }

                xrayProcess.BeginOutputReadLine();
                xrayProcess.BeginErrorReadLine();

                await Task.Delay(XrayHealthCheckDelayMs);

                if (xrayProcess.HasExited)
                {
                    logCallback($"Xray exited unexpectedly with exit code {xrayProcess.ExitCode}. Port {port} might be occupied by another application. Please check settings.");
                    xrayProcess.Dispose();
                    xrayProcess = null;
                    return false;
                }

                try
                {
                    await Task.Run(() => SetSystemProxy(true, $"127.0.0.1:{port}"));
                    logCallback($"System proxy activated (127.0.0.1:{port}).");
                }
                catch (Exception regEx)
                {
                    logCallback($"Warning: System proxy write failed: {regEx.Message}. Core is running, but Windows proxy settings could not be set automatically.");
                }

                isRunning = true;
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Core Start Error: {ex.Message}");
                isRunning = false;
                return false;
            }
        }

        public async Task StopCoreAsync(Action<string> logCallback)
        {
            try
            {
                try
                {
                    await Task.Run(() => SetSystemProxy(false, ""));
                    logCallback("System proxy disabled.");
                }
                catch (Exception regEx)
                {
                    logCallback($"Warning: System proxy disable failed: {regEx.Message}.");
                }

                if (xrayProcess != null)
                {
                    try
                    {
                        if (!xrayProcess.HasExited)
                        {
                            xrayProcess.Kill();
                            await Task.Run(() => xrayProcess.WaitForExit(XrayShutdownTimeoutMs));
                        }
                    }
                    catch (InvalidOperationException)
                    {
                    }
                    catch (Exception ex)
                    {
                        logCallback($"Could not stop Xray cleanly: {ex.Message}");
                    }
                    finally
                    {
                        xrayProcess.Dispose();
                        xrayProcess = null;
                    }
                }

                try
                {
                    var runningXrays = Process.GetProcessesByName("xray");
                    foreach (var p in runningXrays)
                    {
                        try
                        {
                            p.Kill();
                            logCallback($"Cleaned up leaked xray.exe process (PID: {p.Id}).");
                        }
                        catch { }
                    }
                }
                catch { }

                logCallback("Xray core stopped.");
                isRunning = false;
            }
            catch (Exception ex)
            {
                logCallback($"Core Stop Error: {ex.Message}");
            }
        }

        private void SetSystemProxy(bool enable, string proxyAddress)
        {
            using (RegistryKey? key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true))
            {
                if (key == null) return;

                if (enable)
                {
                    SaveExistingProxy(key);
                    key.SetValue("ProxyEnable", 1);
                    key.SetValue("ProxyServer", $"http={proxyAddress};https={proxyAddress}");
                    key.SetValue("ProxyOverride", "<local>;127.0.0.1;localhost");
                }
                else
                {
                    RestoreSavedProxy(key);
                }
            }

            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }

        private void SaveExistingProxy(RegistryKey key)
        {
            if (hasSavedProxy) return;

            savedProxyEnable = key.GetValue("ProxyEnable");
            savedProxyServer = key.GetValue("ProxyServer");
            savedProxyOverride = key.GetValue("ProxyOverride");
            hasSavedProxy = true;
        }

        private void RestoreSavedProxy(RegistryKey key)
        {
            if (!hasSavedProxy)
            {
                key.SetValue("ProxyEnable", 0);
                return;
            }

            if (savedProxyEnable != null) key.SetValue("ProxyEnable", savedProxyEnable);
            else key.SetValue("ProxyEnable", 0);

            if (savedProxyServer != null) key.SetValue("ProxyServer", savedProxyServer);
            else { try { key.DeleteValue("ProxyServer", false); } catch { } }

            if (savedProxyOverride != null) key.SetValue("ProxyOverride", savedProxyOverride);
            else { try { key.DeleteValue("ProxyOverride", false); } catch { } }

            savedProxyEnable = null;
            savedProxyServer = null;
            savedProxyOverride = null;
            hasSavedProxy = false;
        }
    }
}
