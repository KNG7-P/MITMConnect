using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace MITMConnect.Services
{
    public class CoreService : ICoreService
    {
        private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
        private const int XrayShutdownTimeoutMs = 3000;
        private const int XrayHealthCheckDelayMs = 1500;
        private static readonly int[] InternalMitmPorts = { 11666, 11777 };

        private Process? xrayProcess;
        private bool isRunning;
        private bool intentionalStop;
        private bool firewallRuleEnsured;

        private bool hasSavedProxy;
        private object? savedProxyEnable;
        private object? savedProxyServer;
        private object? savedProxyOverride;

        [DllImport("wininet.dll")]
        public static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);
        public const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
        public const int INTERNET_OPTION_REFRESH = 37;

        public bool IsRunning => isRunning;
        public event EventHandler? CoreExitedUnexpectedly;

        public async Task<bool> StartCoreAsync(Action<string> logCallback, int port)
        {
            try
            {
                string coreFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
                string xrayPath = Path.Combine(coreFolder, "xray.exe");
                string configPath = Path.Combine(coreFolder, "MITM-DomainFronting.json");

                if (!File.Exists(xrayPath) || !File.Exists(configPath))
                {
                    logCallback("Error: xray.exe or MITM-DomainFronting.json not found in Core folder!");
                    return false;
                }

                await StopTrackedProcessAsync(logCallback);
                var occupiedPorts = await Task.Run(() =>
                {
                    CleanupOwnOrphanedXray(xrayPath, logCallback);
                    EnsureFirewallRule(xrayPath);
                    return FindOccupiedPorts(new[] { port }.Concat(InternalMitmPorts));
                });

                if (occupiedPorts.Count > 0)
                {
                    string portList = string.Join(", ", occupiedPorts);
                    logCallback($"[CRITICAL] Port Conflict: Port(s) {portList} already in use by another application!");
                    if (occupiedPorts.Contains(port))
                    {
                        logCallback("Suggestion: Close the conflicting application or change Local Port in Settings.");
                    }
                    return false;
                }

                logCallback("Starting Xray core in background...");
                intentionalStop = false;

                var proc = new Process();
                proc.StartInfo.FileName = xrayPath;
                proc.StartInfo.Arguments = "-c MITM-DomainFronting.json";
                proc.StartInfo.WorkingDirectory = coreFolder;
                proc.StartInfo.CreateNoWindow = true;
                proc.StartInfo.UseShellExecute = false;
                proc.StartInfo.RedirectStandardError = true;
                proc.StartInfo.RedirectStandardOutput = true;
                proc.EnableRaisingEvents = true;

                proc.OutputDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        logCallback($"[Core] {e.Data}");
                };

                proc.ErrorDataReceived += (_, e) =>
                {
                    if (!string.IsNullOrEmpty(e.Data))
                        logCallback($"[Core Error] {e.Data}");
                };

                proc.Exited += (_, _) =>
                {
                    if (!intentionalStop && isRunning)
                    {
                        isRunning = false;
                        logCallback("[CRITICAL] Xray core exited unexpectedly. Restoring system proxy...");
                        try { SetSystemProxy(false, string.Empty); } catch { }
                        CoreExitedUnexpectedly?.Invoke(this, EventArgs.Empty);
                    }
                };

                try
                {
                    await Task.Run(() => proc.Start());
                }
                catch (System.ComponentModel.Win32Exception winEx)
                {
                    logCallback($"Core Start Critical Error: Permission denied or file locked. Details: {winEx.Message}");
                    proc.Dispose();
                    return false;
                }

                xrayProcess = proc;
                proc.BeginOutputReadLine();
                proc.BeginErrorReadLine();

                await Task.Delay(XrayHealthCheckDelayMs);

                if (proc.HasExited)
                {
                    intentionalStop = true;
                    logCallback($"Xray exited unexpectedly with exit code {proc.ExitCode}. Check configuration or port {port}.");
                    proc.Dispose();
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
                    logCallback($"Warning: System proxy write failed: {regEx.Message}.");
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
            intentionalStop = true;
            try
            {
                try
                {
                    await Task.Run(() => SetSystemProxy(false, string.Empty));
                    logCallback("System proxy restored/disabled.");
                }
                catch (Exception regEx)
                {
                    logCallback($"Warning: System proxy disable failed: {regEx.Message}.");
                }

                await StopTrackedProcessAsync(logCallback);

                string xrayPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core", "xray.exe");
                CleanupOwnOrphanedXray(xrayPath, logCallback);

                logCallback("Xray core stopped.");
                isRunning = false;
            }
            catch (Exception ex)
            {
                logCallback($"Core Stop Error: {ex.Message}");
            }
        }

        private async Task StopTrackedProcessAsync(Action<string> logCallback)
        {
            if (xrayProcess == null) return;

            var proc = xrayProcess;
            xrayProcess = null;
            try
            {
                if (!proc.HasExited)
                {
                    proc.Kill();
                    await Task.Run(() => proc.WaitForExit(XrayShutdownTimeoutMs));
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
                proc.Dispose();
            }
        }

        private static void CleanupOwnOrphanedXray(string expectedXrayPath, Action<string> logCallback)
        {
            try
            {
                string fullExpected = Path.GetFullPath(expectedXrayPath);
                foreach (var p in Process.GetProcessesByName("xray"))
                {
                    try
                    {
                        string? procPath = p.MainModule?.FileName;
                        if (procPath != null && string.Equals(Path.GetFullPath(procPath), fullExpected, StringComparison.OrdinalIgnoreCase))
                        {
                            p.Kill();
                            p.WaitForExit(1500);
                            logCallback($"Cleaned up existing MITMConnect xray.exe process (PID: {p.Id}).");
                        }
                    }
                    catch
                    {
                    }
                    finally
                    {
                        p.Dispose();
                    }
                }
            }
            catch
            {
            }
        }

        private void EnsureFirewallRule(string xrayPath)
        {
            if (firewallRuleEnsured) return;
            firewallRuleEnsured = true;

            try
            {
                string fullPath = Path.GetFullPath(xrayPath);
                const string ruleName = "MITMConnect Xray Core";

                using var checkProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = $"advfirewall firewall show rule name=\"{ruleName}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                });

                if (checkProc != null)
                {
                    string output = checkProc.StandardOutput.ReadToEnd();
                    checkProc.WaitForExit(3000);
                    if (checkProc.ExitCode == 0 && output.Contains(fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        return;
                    }
                }

                using var delProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = $"advfirewall firewall delete rule name=\"{ruleName}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                delProc?.WaitForExit(3000);

                using var addProc = Process.Start(new ProcessStartInfo
                {
                    FileName = "netsh",
                    Arguments = $"advfirewall firewall add rule name=\"{ruleName}\" dir=in action=allow program=\"{fullPath}\" enable=yes profile=any",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                addProc?.WaitForExit(3000);
            }
            catch
            {
            }
        }

        private static List<int> FindOccupiedPorts(IEnumerable<int> portsToCheck)
        {
            var occupied = new List<int>();
            try
            {
                var activeListeners = IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
                var activeSet = new HashSet<int>(activeListeners.Select(l => l.Port));
                foreach (int port in portsToCheck.Distinct())
                {
                    if (activeSet.Contains(port))
                    {
                        occupied.Add(port);
                    }
                }
            }
            catch
            {
            }
            return occupied;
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

            key.SetValue("ProxyEnable", savedProxyEnable ?? 0);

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
