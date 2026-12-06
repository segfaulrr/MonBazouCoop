using System.IO;
using System.Text;
using UnityEngine;

namespace MonBazouCoop
{
    public enum PacketType : byte
    {
        Hello = 1,
        Welcome = 2,
        PlayerState = 3,
        VehicleState = 4,
        WorldSync = 5,
        Chat = 6,
        GiftCash = 7,
        Bye = 8
    }

    public struct RemotePlayerState
    {
        public string Name;
        public Vector3 Pos;
        public float Yaw;
        public float Pitch;
        public bool IsCrouch;
        public bool IsRunning;
        public int VehicleIndex;
        public string HoldingItemName;
        public float LastUpdateTime;
    }

    public struct RemoteVehicleState
    {
        public int Index;
        public Vector3 Pos;
        public Quaternion Rot;
        public Vector3 Vel;
        public bool EngineRunning;
        public float SteerAngle;
        public float LastUpdateTime;
    }

    public static class CoopPackets
    {
        public static byte[] BuildSimple(PacketType t) => new[] { (byte)t };

        public static byte[] BuildHello(string name)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.Hello);
            bw.Write(name ?? "Player");
            return ms.ToArray();
        }

        public static byte[] BuildPlayerState(string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running, int vehIdx, string holding)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.PlayerState);
            bw.Write(name ?? "Player");
            bw.Write(pos.x); bw.Write(pos.y); bw.Write(pos.z);
            bw.Write(yaw);
            bw.Write(pitch);
            bw.Write(crouch);
            bw.Write(running);
            bw.Write(vehIdx);
            bw.Write(holding ?? "");
            return ms.ToArray();
        }

        public static byte[] BuildVehicleState(int idx, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.VehicleState);
            bw.Write(idx);
            bw.Write(pos.x); bw.Write(pos.y); bw.Write(pos.z);
            bw.Write(rot.x); bw.Write(rot.y); bw.Write(rot.z); bw.Write(rot.w);
            bw.Write(vel.x); bw.Write(vel.y); bw.Write(vel.z);
            bw.Write(engine);
            bw.Write(steer);
            return ms.ToArray();
        }

        public static byte[] BuildWorldSync(int hour, int minute, int cash)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.WorldSync);
            bw.Write(hour);
            bw.Write(minute);
            bw.Write(cash);
            return ms.ToArray();
        }

        public static byte[] BuildChat(string text)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.Chat);
            bw.Write(text ?? "");
            return ms.ToArray();
        }

        public static byte[] BuildGiftCash(int amount)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.GiftCash);
            bw.Write(amount);
            return ms.ToArray();
        }
    }
}
