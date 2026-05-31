using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;

namespace MITMConnect.Services
{
    public class CertificateService : ICertificateService
    {
        private const int CertGenerationTimeoutMs = 15_000;

        private static string CoreFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
        private static string CertificatePath => Path.Combine(CoreFolder, "mycert.crt");
        private static string PrivateKeyPath => Path.Combine(CoreFolder, "mycert.key");

        public async Task<bool> SetupCertificateAsync(Action<string> logCallback)
        {
            try
            {
                string xrayPath = Path.Combine(CoreFolder, "xray.exe");

                if (!File.Exists(xrayPath))
                {
                    logCallback("Error: xray.exe not found in Core folder!");
                    return false;
                }

                if (!File.Exists(CertificatePath) || !File.Exists(PrivateKeyPath))
                {
                    logCallback("Generating new certificate...");
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = xrayPath,
                        Arguments = "tls cert -ca -file=mycert",
                        WorkingDirectory = CoreFolder,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };

                    using (Process? process = Process.Start(psi))
                    {
                        if (process == null)
                        {
                            logCallback("Failed to start xray for certificate generation.");
                            return false;
                        }

                        bool exitedInTime = await Task.Run(() => process.WaitForExit(CertGenerationTimeoutMs));
                        if (!exitedInTime)
                        {
                            try { process.Kill(); } catch { }
                            logCallback($"Certificate generation timed out after {CertGenerationTimeoutMs / 1000}s.");
                            return false;
                        }

                        if (process.ExitCode != 0)
                        {
                            logCallback($"Certificate generation failed (exit code {process.ExitCode}).");
                            return false;
                        }
                    }
                }

                logCallback("Installing certificate to Current User store...");
                X509Certificate2 cert = new X509Certificate2(CertificatePath);

                using (X509Store storeUser = new X509Store(StoreName.Root, StoreLocation.CurrentUser))
                {
                    storeUser.Open(OpenFlags.ReadWrite);
                    if (!storeUser.Certificates.Contains(cert))
                    {
                        storeUser.Add(cert);
                    }
                    storeUser.Close();
                }

                logCallback("Certificate installed & verified for Current User.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Error in Cert Setup: {ex.Message}");
                return false;
            }
        }

        public Task<bool> UninstallCertificateAsync(Action<string> logCallback)
        {
            return Task.Run(() =>
            {
                bool removedFromStore = false;

                try
                {
                    if (File.Exists(CertificatePath))
                    {
                        X509Certificate2 cert = new X509Certificate2(CertificatePath);
                        removedFromStore = TryRemoveFromStore(StoreLocation.CurrentUser, cert, logCallback);
                    }
                    else
                    {
                        logCallback("Certificate file not found; will only delete key files if present.");
                    }

                    SafeDelete(CertificatePath, logCallback);
                    SafeDelete(PrivateKeyPath, logCallback);

                    logCallback(removedFromStore
                        ? "Certificate removed from Current User trust store."
                        : "Certificate was not present in the trust store.");
                    return true;
                }
                catch (Exception ex)
                {
                    logCallback($"Error uninstalling certificate: {ex.Message}");
                    return false;
                }
            });
        }

        private static bool TryRemoveFromStore(StoreLocation location, X509Certificate2 cert, Action<string> logCallback)
        {
            try
            {
                using X509Store store = new X509Store(StoreName.Root, location);
                store.Open(OpenFlags.ReadWrite);

                X509Certificate2Collection matches = store.Certificates.Find(
                    X509FindType.FindByThumbprint, cert.Thumbprint, validOnly: false);

                if (matches.Count == 0) return false;

                store.RemoveRange(matches);
                logCallback($"Removed certificate from {location}\\Root.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Could not access {location}\\Root: {ex.Message}");
                return false;
            }
        }

        private static void SafeDelete(string path, Action<string> logCallback)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                    logCallback($"Deleted {Path.GetFileName(path)}.");
                }
            }
            catch (Exception ex)
            {
                logCallback($"Could not delete {Path.GetFileName(path)}: {ex.Message}");
            }
        }

        public bool IsCertificateInstalled()
        {
            try
            {
                if (!File.Exists(CertificatePath)) return false;
                X509Certificate2 cert = new X509Certificate2(CertificatePath);
                using (X509Store store = new X509Store(StoreName.Root, StoreLocation.CurrentUser))
                {
                    store.Open(OpenFlags.ReadOnly);
                    X509Certificate2Collection matches = store.Certificates.Find(
                        X509FindType.FindByThumbprint, cert.Thumbprint, validOnly: false);
                    store.Close();
                    return matches.Count > 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
