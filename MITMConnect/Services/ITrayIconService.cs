using System;

namespace MITMConnect.Services
{
    public interface ITrayIconService : IDisposable
    {
        event EventHandler? RequestShow;
        event EventHandler? RequestToggleConnection;
        event EventHandler? RequestExit;

        void Initialize();
        void UpdateState(bool isConnected, bool isConnecting);
        void ShowMinimizedNotification();
    }
}
