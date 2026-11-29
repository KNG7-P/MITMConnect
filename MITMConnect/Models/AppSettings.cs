namespace MITMConnect.Models
{
    public sealed class AppSettings
    {
        public double? WindowWidth { get; set; } = 1000;
        public double? WindowHeight { get; set; } = 680;
        public double? WindowLeft { get; set; }
        public double? WindowTop { get; set; }
        public bool WindowMaximized { get; set; }

        public string OnCloseAction { get; set; } = "ask";
        public bool MinimizeToTray { get; set; } = true;
        public bool StartWithWindows { get; set; }
        public bool StartMinimized { get; set; }
        public bool AutoConnect { get; set; }
        public bool IsDarkTheme { get; set; } = true;
        public string Language { get; set; } = "en";
        public bool? SidebarCompact { get; set; }

        public int ProxyPort { get; set; } = 10808;
        public string LogLevel { get; set; } = "warning";
        public bool DnsLogEnabled { get; set; }
        public bool AccessLogEnabled { get; set; }
        public bool GoogleIpSwitcherEnabled { get; set; }
        public string? SelectedGoogleIp { get; set; }
        public string? SelectedDnsUrl { get; set; }
    }
}
