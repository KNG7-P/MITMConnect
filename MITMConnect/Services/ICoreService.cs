using System;
using System.Threading.Tasks;

namespace MITMConnect.Services
{
    public interface ICoreService
    {
        bool IsRunning { get; }
        Task<bool> StartCoreAsync(Action<string> logCallback, int port);
        Task StopCoreAsync(Action<string> logCallback);
    }
}
