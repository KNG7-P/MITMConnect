using MITMConnect.ViewModels;

namespace MITMConnect.Models
{
    public sealed class GoogleIpItem : ViewModelBase
    {
        private string ip = string.Empty;
        private string latencyText = "Not Tested";
        private long latencyMs = 99999;
        private bool isSelected;
        private bool isTesting;

        public string Ip
        {
            get => ip;
            set => SetProperty(ref ip, value);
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
