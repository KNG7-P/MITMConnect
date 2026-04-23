using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography.X509Certificates;
using System.Threading.Tasks;

namespace MITM_Client 
{
    public class CertificateManager
    {
        public static async Task<bool> SetupCertificateAsync(Action<string> logCallback)
        {
            try
            {
                string coreFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Core");
                string xrayPath = Path.Combine(coreFolder, "xray.exe");
                string crtPath = Path.Combine(coreFolder, "mycert.crt");
                string keyPath = Path.Combine(coreFolder, "mycert.key");

                if (!File.Exists(xrayPath))
                {
                    logCallback("Error: xray.exe not found in Core folder!");
                    return false;
                }

                if (!File.Exists(crtPath) || !File.Exists(keyPath))
                {
                    logCallback("Generating new certificate...");
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = xrayPath,
                        Arguments = "tls cert -ca -file=mycert",
                        WorkingDirectory = coreFolder,
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };

                    using (Process process = Process.Start(psi))
                    {
                        await Task.Run(() => process.WaitForExit());
                    }
                }

                logCallback("Installing certificate...");
                X509Certificate2 cert = new X509Certificate2(crtPath);

                using (X509Store storeLocal = new X509Store(StoreName.Root, StoreLocation.LocalMachine))
                {
                    storeLocal.Open(OpenFlags.ReadWrite);
                    if (!storeLocal.Certificates.Contains(cert))
                        storeLocal.Add(cert);
                    storeLocal.Close();
                }

                using (X509Store storeUser = new X509Store(StoreName.Root, StoreLocation.CurrentUser))
                {
                    storeUser.Open(OpenFlags.ReadWrite);
                    if (!storeUser.Certificates.Contains(cert))
                        storeUser.Add(cert);
                    storeUser.Close();
                }

                logCallback("Certificate installed & verified.");
                return true;
            }
            catch (Exception ex)
            {
                logCallback($"Error in Cert Setup: {ex.Message}");
                return false;
            }
        }
    }
}