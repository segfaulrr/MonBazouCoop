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
        Bye = 8,
        WakeUp = 9,
        ItemSync = 10,
        DoorState = 11,
        PlantSync = 12,
        SugarShackSync = 13,
        SpawnSecondCar = 14
    }

    public struct RemotePlantState
    {
        public int Index;
        public int SeedsType;
        public int WateredTick;
        public bool IsInfested;
        public bool IsFertilized;
        public float GrowPercent;
        public bool ReadyToHarvest;
    }

    public struct RemoteSugarShackState
    {
        public int SlabAmountOnPalette;
        public bool SlabBuilt;
        public int WaterTank;
        public int WaterEvap;
        public int SyrupLevel;
        public float FirePower;
        public float WaterTemp;
        public bool ValveTankToEvap;
        public bool ValveSyrupToBarril;
        public bool AutoHeater;
        public bool OutsidePump;
        public int LidsAmount;
    }

    public struct RemoteDoorState
    {
        public byte Kind;
        public int Index;
        public bool IsOpen;
    }

    public struct RemoteItemSync
    {
        public string PrefabName;
        public Vector3 PrevPosHint;
        public Vector3 Pos;
        public Quaternion Rot;
    }

    public enum PlayerPoseMode : byte
    {
        Idle = 0,
        Walking = 1,
        Sitting = 2,
        Lying = 3,
        Driving = 4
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
        public byte Pose;         // PlayerPoseMode
        public byte HoldingMode;  // 0 = none, 1 = 1-hand small, 2 = 2-hand big
        public bool IsSleeping;
        public bool HasBag;
        public Vector3 BagPos;
        public float BagYaw;
        public byte EmoteId;
        public float LastUpdateTime;
    }

    public struct RemoteVehicleState
    {
        public string VehicleKey;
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

        public static byte[] BuildPlayerState(
            string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running,
            int vehIdx, string holding, byte pose, byte holdMode, bool sleeping,
            bool hasBag, Vector3 bagPos, float bagYaw, byte emoteId)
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
            bw.Write(pose);
            bw.Write(holdMode);
            bw.Write(sleeping);
            bw.Write(hasBag);
            bw.Write(bagPos.x); bw.Write(bagPos.y); bw.Write(bagPos.z);
            bw.Write(bagYaw);
            bw.Write(emoteId);
            return ms.ToArray();
        }

        public static RemotePlayerState ReadPlayerState(BinaryReader br, float now)
        {
            return new RemotePlayerState
            {
                Name = br.ReadString(),
                Pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                Yaw = br.ReadSingle(),
                Pitch = br.ReadSingle(),
                IsCrouch = br.ReadBoolean(),
                IsRunning = br.ReadBoolean(),
                VehicleIndex = br.ReadInt32(),
                HoldingItemName = br.ReadString(),
                Pose = br.ReadByte(),
                HoldingMode = br.ReadByte(),
                IsSleeping = br.ReadBoolean(),
                HasBag = br.ReadBoolean(),
                BagPos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                BagYaw = br.ReadSingle(),
                EmoteId = br.ReadByte(),
                LastUpdateTime = now
            };
        }

        public static byte[] BuildVehicleState(string vehKey, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.VehicleState);
            bw.Write(vehKey ?? "");
            bw.Write(pos.x); bw.Write(pos.y); bw.Write(pos.z);
            bw.Write(rot.x); bw.Write(rot.y); bw.Write(rot.z); bw.Write(rot.w);
            bw.Write(vel.x); bw.Write(vel.y); bw.Write(vel.z);
            bw.Write(engine);
            bw.Write(steer);
            return ms.ToArray();
        }

        public static byte[] BuildWorldSync(int hour, int minute, int cash, int day, int weatherIdx)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.WorldSync);
            bw.Write(hour);
            bw.Write(minute);
            bw.Write(cash);
            bw.Write(day);
            bw.Write(weatherIdx);
            return ms.ToArray();
        }

        public static byte[] BuildItemSync(string prefab, Vector3 prevPos, Vector3 pos, Quaternion rot)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.ItemSync);
            bw.Write(prefab ?? "");
            bw.Write(prevPos.x); bw.Write(prevPos.y); bw.Write(prevPos.z);
            bw.Write(pos.x); bw.Write(pos.y); bw.Write(pos.z);
            bw.Write(rot.x); bw.Write(rot.y); bw.Write(rot.z); bw.Write(rot.w);
            return ms.ToArray();
        }

        public static RemoteItemSync ReadItemSync(BinaryReader br)
        {
            return new RemoteItemSync
            {
                PrefabName = br.ReadString(),
                PrevPosHint = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                Pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                Rot = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle())
            };
        }

        public static byte[] BuildDoorState(byte kind, int idx, bool isOpen)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.DoorState);
            bw.Write(kind);
            bw.Write(idx);
            bw.Write(isOpen);
            return ms.ToArray();
        }

        public static RemoteDoorState ReadDoorState(BinaryReader br)
        {
            return new RemoteDoorState
            {
                Kind = br.ReadByte(),
                Index = br.ReadInt32(),
                IsOpen = br.ReadBoolean()
            };
        }

        public static byte[] BuildPlantSync(RemotePlantState p)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.PlantSync);
            bw.Write(p.Index);
            bw.Write(p.SeedsType);
            bw.Write(p.WateredTick);
            bw.Write(p.IsInfested);
            bw.Write(p.IsFertilized);
            bw.Write(p.GrowPercent);
            bw.Write(p.ReadyToHarvest);
            return ms.ToArray();
        }

        public static RemotePlantState ReadPlantSync(BinaryReader br)
        {
            return new RemotePlantState
            {
                Index = br.ReadInt32(),
                SeedsType = br.ReadInt32(),
                WateredTick = br.ReadInt32(),
                IsInfested = br.ReadBoolean(),
                IsFertilized = br.ReadBoolean(),
                GrowPercent = br.ReadSingle(),
                ReadyToHarvest = br.ReadBoolean()
            };
        }

        public static byte[] BuildSugarShackSync(RemoteSugarShackState s)
        {
            using var ms = new MemoryStream();
            using var bw = new BinaryWriter(ms, Encoding.UTF8);
            bw.Write((byte)PacketType.SugarShackSync);
            bw.Write(s.SlabAmountOnPalette);
            bw.Write(s.SlabBuilt);
            bw.Write(s.WaterTank);
            bw.Write(s.WaterEvap);
            bw.Write(s.SyrupLevel);
            bw.Write(s.FirePower);
            bw.Write(s.WaterTemp);
            bw.Write(s.ValveTankToEvap);
            bw.Write(s.ValveSyrupToBarril);
            bw.Write(s.AutoHeater);
            bw.Write(s.OutsidePump);
            bw.Write(s.LidsAmount);
            return ms.ToArray();
        }

        public static RemoteSugarShackState ReadSugarShackSync(BinaryReader br)
        {
            return new RemoteSugarShackState
            {
                SlabAmountOnPalette = br.ReadInt32(),
                SlabBuilt = br.ReadBoolean(),
                WaterTank = br.ReadInt32(),
                WaterEvap = br.ReadInt32(),
                SyrupLevel = br.ReadInt32(),
                FirePower = br.ReadSingle(),
                WaterTemp = br.ReadSingle(),
                ValveTankToEvap = br.ReadBoolean(),
                ValveSyrupToBarril = br.ReadBoolean(),
                AutoHeater = br.ReadBoolean(),
                OutsidePump = br.ReadBoolean(),
                LidsAmount = br.ReadInt32()
            };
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
