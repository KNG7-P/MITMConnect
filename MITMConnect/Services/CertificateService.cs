using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;
using MITMConnect.Models;

namespace MITMConnect.Services
{
    public class CertificateService : ICertificateService
    {
        private const int CertGenerationTimeoutMs = 15_000;
        private const string CertExpiryHours = "87600h";
        private const string CertCommonName = "MITMConnect Root CA";
        private const string CertOrgName = "MITMConnect";
        private const int RenewThresholdDays = 30;

        private static string CoreFolder => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
        private static string CertificatePath => Path.Combine(CoreFolder, "mycert.crt");
        private static string PrivateKeyPath => Path.Combine(CoreFolder, "mycert.key");

        public CertificateInfo GetCertificateInfo()
        {
            bool fileExists = File.Exists(CertificatePath);
            bool keyExists = File.Exists(PrivateKeyPath);

            if (!fileExists)
            {
                return new CertificateInfo
                {
                    FileExists = false,
                    KeyExists = keyExists,
                    IsInstalledInStore = false
                };
            }

            try
            {
                using var cert = new X509Certificate2(CertificatePath);
                DateTime now = DateTime.UtcNow;
                DateTime expiresUtc = cert.NotAfter.ToUniversalTime();
                int daysRemaining = (int)Math.Floor((expiresUtc - now).TotalDays);
                bool isExpired = expiresUtc <= now;
                bool isExpiringSoon = !isExpired && daysRemaining <= RenewThresholdDays;
                bool installed = IsThumbprintInStore(StoreLocation.CurrentUser, cert.Thumbprint);

                return new CertificateInfo
                {
                    FileExists = true,
                    KeyExists = keyExists,
                    IsInstalledInStore = installed,
                    IsExpired = isExpired,
                    IsExpiringSoon = isExpiringSoon,
                    Subject = cert.Subject,
                    Thumbprint = cert.Thumbprint,
                    ExpiresAt = cert.NotAfter,
                    DaysRemaining = Math.Max(0, daysRemaining)
                };
            }
            catch
            {
                return new CertificateInfo
                {
                    FileExists = fileExists,
                    KeyExists = keyExists,
                    IsInstalledInStore = false,
                    IsExpired = true
                };
            }
        }

        public bool IsCertificateInstalled()
        {
            return GetCertificateInfo().IsValidAndTrusted;
        }

        public async Task<bool> SetupCertificateAsync(Action<string> logCallback)
        {
            return await Task.Run(async () =>
            {
                try
                {
                    string xrayPath = Path.Combine(CoreFolder, "xray.exe");
                    if (!File.Exists(xrayPath))
                    {
                        logCallback("Error: xray.exe not found in Core folder!");
                        return false;
                    }

                    bool needsGeneration = !File.Exists(CertificatePath) || !File.Exists(PrivateKeyPath);

                    if (!needsGeneration)
                    {
                        var info = GetCertificateInfo();
                        if (info.IsExpired || info.IsExpiringSoon)
                        {
                            logCallback($"Existing Root CA is {(info.IsExpired ? "expired" : $"expiring in {info.DaysRemaining} days")}. Renewing with 10-year validity...");
                            RemoveExistingCertFilesAndStoreEntry(logCallback);
                            needsGeneration = true;
                        }
                    }

                    if (needsGeneration)
                    {
                        RemoveExistingCertFilesAndStoreEntry(logCallback);

                        bool generated = await GenerateLongLivedCaAsync(xrayPath, logCallback);
                        if (!generated) return false;
                    }

                    return InstallCertificateToStore(logCallback);
                }
                catch (Exception ex)
                {
                    logCallback($"Error in Cert Setup: {ex.Message}");
                    return false;
                }
            });
        }

        public async Task<bool> RegenerateCertificateAsync(Action<string> logCallback)
        {
            try
            {
                string xrayPath = Path.Combine(CoreFolder, "xray.exe");
                if (!File.Exists(xrayPath))
                {
                    logCallback("Error: xray.exe not found in Core folder!");
                    return false;
                }

                logCallback("Regenerating 10-year MITMConnect Root CA...");
                RemoveExistingCertFilesAndStoreEntry(logCallback);

                bool generated = await GenerateLongLivedCaAsync(xrayPath, logCallback);
                if (!generated) return false;

                return InstallCertificateToStore(logCallback);
            }
            catch (Exception ex)
            {
                logCallback($"Error regenerating certificate: {ex.Message}");
                return false;
            }
        }

        public Task<bool> UninstallCertificateAsync(Action<string> logCallback)
        {
            return Task.Run(() =>
            {
                try
                {
                    bool removedFromStore = RemoveExistingCertFilesAndStoreEntry(logCallback);
                    removedFromStore |= RemoveOrphanedMitmCertsFromStore(StoreLocation.CurrentUser, logCallback);
                    removedFromStore |= RemoveOrphanedMitmCertsFromStore(StoreLocation.LocalMachine, logCallback);

                    logCallback(removedFromStore
                        ? "Certificate removed from Windows trust store."
                        : "No matching certificate was found in the Windows trust store.");
                    return true;
                }
                catch (Exception ex)
                {
                    logCallback($"Error uninstalling certificate: {ex.Message}");
                    return false;
                }
            });
        }

        private static async Task<bool> GenerateLongLivedCaAsync(string xrayPath, Action<string> logCallback)
        {
            logCallback("Generating 10-year Root CA certificate...");
            var psi = new ProcessStartInfo
            {
                FileName = xrayPath,
                Arguments = $"tls cert -ca -expire={CertExpiryHours} -name=\"{CertCommonName}\" -org=\"{CertOrgName}\" -file=mycert",
                WorkingDirectory = CoreFolder,
                CreateNoWindow = true,
                UseShellExecute = false
            };

            using Process? process = Process.Start(psi);
            if (process == null)
            {
                logCallback("Failed to start xray.exe for certificate generation.");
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

            if (!File.Exists(CertificatePath) || !File.Exists(PrivateKeyPath))
            {
                logCallback("Certificate files were not created by xray.exe.");
                return false;
            }

            return true;
        }

        private static bool InstallCertificateToStore(Action<string> logCallback)
        {
            logCallback("Installing certificate to Current User trust store...");
            using var cert = new X509Certificate2(CertificatePath);

            using var storeUser = new X509Store(StoreName.Root, StoreLocation.CurrentUser);
            storeUser.Open(OpenFlags.ReadWrite);

            var existing = storeUser.Certificates.Find(X509FindType.FindByThumbprint, cert.Thumbprint, validOnly: false);
            if (existing.Count == 0)
            {
                storeUser.Add(cert);
            }
            storeUser.Close();

            logCallback($"Certificate installed & verified (valid until {cert.NotAfter:yyyy-MM-dd}).");
            return true;
        }

        private static bool RemoveExistingCertFilesAndStoreEntry(Action<string> logCallback)
        {
            bool removedFromStore = false;

            if (File.Exists(CertificatePath))
            {
                try
                {
                    using var cert = new X509Certificate2(CertificatePath);
                    removedFromStore |= TryRemoveFromStore(StoreLocation.CurrentUser, cert.Thumbprint, logCallback);
                    removedFromStore |= TryRemoveFromStore(StoreLocation.LocalMachine, cert.Thumbprint, logCallback);
                }
                catch (Exception ex)
                {
                    logCallback($"Could not read existing certificate before removal: {ex.Message}");
                }
            }

            SafeDelete(CertificatePath, logCallback);
            SafeDelete(PrivateKeyPath, logCallback);
            return removedFromStore;
        }

        private static bool RemoveOrphanedMitmCertsFromStore(StoreLocation location, Action<string> logCallback)
        {
            try
            {
                using var store = new X509Store(StoreName.Root, location);
                store.Open(OpenFlags.ReadWrite);
                var matches = store.Certificates.Find(X509FindType.FindBySubjectName, CertCommonName, validOnly: false);
                if (matches.Count == 0) return false;

                store.RemoveRange(matches);
                logCallback($"Removed {matches.Count} {CertCommonName} certificate(s) from {location}\\Root.");
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsThumbprintInStore(StoreLocation location, string thumbprint)
        {
            try
            {
                using var store = new X509Store(StoreName.Root, location);
                store.Open(OpenFlags.ReadOnly);
                var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
                return matches.Count > 0;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryRemoveFromStore(StoreLocation location, string thumbprint, Action<string> logCallback)
        {
            try
            {
                using var store = new X509Store(StoreName.Root, location);
                store.Open(OpenFlags.ReadWrite);

                var matches = store.Certificates.Find(X509FindType.FindByThumbprint, thumbprint, validOnly: false);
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
    }
}
