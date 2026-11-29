using MITMConnect.Models;

namespace MITMConnect.Services
{
    public interface ISettingsService
    {
        AppSettings Settings { get; }
        void Save();
        void SaveQuietly();
        void ApplyStartWithWindows(bool enable);
    }
}
