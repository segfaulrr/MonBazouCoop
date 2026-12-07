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
        ConcurrentQueue<(int hour, int minute, int cash, int day, int weatherIdx)> IncomingWorldSync { get; }
        ConcurrentQueue<RemoteVehicleState> IncomingVehicles { get; }
        ConcurrentQueue<bool> IncomingWakeUps { get; }
        ConcurrentQueue<RemoteItemSync> IncomingItems { get; }
        ConcurrentQueue<RemoteDoorState> IncomingDoors { get; }
        ConcurrentQueue<RemotePlantState> IncomingPlants { get; }
        ConcurrentQueue<RemoteSugarShackState> IncomingSugarShack { get; }
        ConcurrentQueue<bool> IncomingSpawnSecondCar { get; }

        void Start(CoopConfig cfg);
        void Stop();
        void Tick(CoopConfig cfg, float now);

        void SendPlayerState(
            string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running,
            int vehIdx, string holding, byte pose, byte holdMode, bool sleeping,
            bool hasBag, Vector3 bagPos, float bagYaw, byte emoteId);
        void SendVehicleState(string vehKey, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer);
        void SendWorldSync(int hour, int minute, int cash, int day, int weatherIdx);
        void SendItemSync(string prefab, Vector3 prevPos, Vector3 pos, Quaternion rot);
        void SendDoorState(byte kind, int idx, bool isOpen);
        void SendPlantSync(RemotePlantState st);
        void SendSugarShackSync(RemoteSugarShackState st);
        void SendSpawnSecondCar();
        void SendChat(string text);
        void SendGiftCash(int amount);
        void SendWakeUp();
    }
}
