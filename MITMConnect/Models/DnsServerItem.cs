using MITMConnect.ViewModels;

namespace MITMConnect.Models
{
    public sealed class DnsServerItem : ViewModelBase
    {
        private string name = string.Empty;
        private string dohUrl = string.Empty;
        private string testIp = string.Empty;
        private string sni = "www.microsoft.com";
        private string verifyNames = "fromMitM,www.microsoft.com,www.google.com,dns.google,cloudflare-dns.com,one.one.one.one";
        private string latencyText = "Not Tested";
        private long latencyMs = 99999;
        private bool isSelected;
        private bool isTesting;

        public string Name
        {
            get => name;
            set => SetProperty(ref name, value);
        }

        public string DohUrl
        {
            get => dohUrl;
            set => SetProperty(ref dohUrl, value);
        }

        public string TestIp
        {
            get => testIp;
            set => SetProperty(ref testIp, value);
        }

        public string Sni
        {
            get => sni;
            set => SetProperty(ref sni, value);
        }

        public string VerifyNames
        {
            get => verifyNames;
            set => SetProperty(ref verifyNames, value);
        }

        public string LatencyText
        {
            get => latencyText;
            set => SetProperty(ref latencyText, value);
        }

        public long LatencyMs
        {
            get => latencyMs;
            set => SetProperty(ref latencyMs, value);
        }

        public bool IsSelected
        {
            get => isSelected;
            set => SetProperty(ref isSelected, value);
        }

        public bool IsTesting
        {
            get => isTesting;
            set => SetProperty(ref isTesting, value);
        }
    }
}
