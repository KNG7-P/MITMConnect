using System;

namespace MITMConnect.Models
{
    public sealed class CertificateInfo
    {
        public bool FileExists { get; init; }
        public bool KeyExists { get; init; }
        public bool IsInstalledInStore { get; init; }
        public bool IsExpired { get; init; }
        public bool IsExpiringSoon { get; init; }
        public string Subject { get; init; } = "Not Generated";
        public string Thumbprint { get; init; } = "-";
        public DateTime? ExpiresAt { get; init; }
        public int DaysRemaining { get; init; }

        public bool IsValidAndTrusted => FileExists && KeyExists && IsInstalledInStore && !IsExpired;

        public string StatusSummary
        {
            get
            {
                if (!FileExists || !KeyExists)
                    return "Not Generated";
                if (IsExpired)
                    return $"Expired ({ExpiresAt:yyyy-MM-dd})";
                if (!IsInstalledInStore)
                    return "Not Trusted in Windows Store";
                if (IsExpiringSoon)
                    return $"Expiring Soon ({DaysRemaining}d left)";
                return $"Trusted & Valid ({DaysRemaining}d left)";
            }
        }
    }
}
