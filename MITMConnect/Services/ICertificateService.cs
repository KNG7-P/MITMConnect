using System;
using System.Threading.Tasks;

namespace MITMConnect.Services
{
    public interface ICertificateService
    {
        Task<bool> SetupCertificateAsync(Action<string> logCallback);
        Task<bool> UninstallCertificateAsync(Action<string> logCallback);
        bool IsCertificateInstalled();
    }
}
