using System.Collections.Concurrent;
using UnityEngine;

namespace MonBazouCoop
{
    public interface ICoopTransport
    {
        bool IsStarted { get; }
        bool IsConnected { get; }
        RemotePlayerState RemotePlayer { get; }
        bool HasRemotePlayer { get; }

        ConcurrentQueue<string> IncomingChats { get; }
        ConcurrentQueue<int> IncomingGiftCash { get; }
        ConcurrentQueue<(int hour, int minute, int cash)> IncomingWorldSync { get; }
        ConcurrentQueue<RemoteVehicleState> IncomingVehicles { get; }

        void Start(CoopConfig cfg);
        void Stop();
        void Tick(CoopConfig cfg, float now);

        void SendPlayerState(string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running, int vehIdx, string holding);
        void SendVehicleState(int idx, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer);
        void SendWorldSync(int hour, int minute, int cash);
        void SendChat(string text);
        void SendGiftCash(int amount);
    }
}
