using System;
using System.Threading.Tasks;
using MITMConnect.Models;

namespace MITMConnect.Services
{
    public interface ICertificateService
    {
        CertificateInfo GetCertificateInfo();
        bool IsCertificateInstalled();
        Task<bool> SetupCertificateAsync(Action<string> logCallback);
        Task<bool> RegenerateCertificateAsync(Action<string> logCallback);
        Task<bool> UninstallCertificateAsync(Action<string> logCallback);
    }
}
