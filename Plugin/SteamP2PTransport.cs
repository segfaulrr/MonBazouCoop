using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Steamworks;
using UnityEngine;

namespace MonBazouCoop
{
    public struct SteamFriendEntry
    {
        public CSteamID Id;
        public string Name;
        public bool Online;
    }

    public class SteamP2PTransport : ICoopTransport
    {
        private const int CHANNEL = 42;

        private bool _running;
        private bool _steamReady;
        private CSteamID _remoteSteamId = CSteamID.Nil;
        private Callback<P2PSessionRequest_t> _p2pReqCb;
        private Callback<P2PSessionConnectFail_t> _p2pFailCb;
        private float _lastHelloSent;
        private float _lastPacketTime;
        private readonly byte[] _recvBuf = new byte[4096];

        public int HelloSentCount { get; private set; }
        public string LastStatusText { get; private set; } = "Ожидание...";
        public ulong TargetSteamId => _remoteSteamId.m_SteamID;

        public bool IsStarted => _running;
        public bool IsConnected { get; private set; }
        public RemotePlayerState RemotePlayer { get; private set; }
        public bool HasRemotePlayer { get; private set; }

        public ConcurrentQueue<string> IncomingChats { get; } = new ConcurrentQueue<string>();
        public ConcurrentQueue<int> IncomingGiftCash { get; } = new ConcurrentQueue<int>();
        public ConcurrentQueue<(int hour, int minute, int cash, int day, int weatherIdx)> IncomingWorldSync { get; } = new ConcurrentQueue<(int, int, int, int, int)>();
        public ConcurrentQueue<RemoteVehicleState> IncomingVehicles { get; } = new ConcurrentQueue<RemoteVehicleState>();
        public ConcurrentQueue<bool> IncomingWakeUps { get; } = new ConcurrentQueue<bool>();
        public ConcurrentQueue<RemoteItemSync> IncomingItems { get; } = new ConcurrentQueue<RemoteItemSync>();
        public ConcurrentQueue<RemoteDoorState> IncomingDoors { get; } = new ConcurrentQueue<RemoteDoorState>();
        public ConcurrentQueue<RemotePlantState> IncomingPlants { get; } = new ConcurrentQueue<RemotePlantState>();
        public ConcurrentQueue<RemoteSugarShackState> IncomingSugarShack { get; } = new ConcurrentQueue<RemoteSugarShackState>();
        public ConcurrentQueue<bool> IncomingSpawnSecondCar { get; } = new ConcurrentQueue<bool>();

        public static bool EnsureSteamInitialized()
        {
            try
            {
                if (!SteamAPI.IsSteamRunning()) return false;
                // Если игра сама уже инициализировала Steam — GetSteamID() сработает сразу
                var id = SteamUser.GetSteamID();
                if (id.IsValid()) return true;
                return SteamAPI.Init();
            }
            catch
            {
                return false;
            }
        }

        public static string GetMySteamIdText()
        {
            try
            {
                if (EnsureSteamInitialized())
                    return SteamUser.GetSteamID().m_SteamID.ToString();
            }
            catch { }
            return "Steam не активен";
        }

        public static string GetMySteamName()
        {
            try
            {
                if (EnsureSteamInitialized())
                    return SteamFriends.GetPersonaName();
            }
            catch { }
            return null;
        }

        public static List<SteamFriendEntry> GetOnlineFriends()
        {
            var list = new List<SteamFriendEntry>();
            try
            {
                if (!EnsureSteamInitialized()) return list;
                int count = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
                for (int i = 0; i < count; i++)
                {
                    var fid = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                    var st = SteamFriends.GetFriendPersonaState(fid);
                    bool online = st != EPersonaState.k_EPersonaStateOffline;
                    list.Add(new SteamFriendEntry
                    {
                        Id = fid,
                        Name = SteamFriends.GetFriendPersonaName(fid),
                        Online = online
                    });
                }
                list.Sort((a, b) => b.Online.CompareTo(a.Online));
            }
            catch { }
            return list;
        }

        public void ConnectToFriend(CSteamID friendId, string myName)
        {
            _remoteSteamId = friendId;
            _lastHelloSent = 0f;
            if (_running && _steamReady && _remoteSteamId.IsValid())
                SendRaw(CoopPackets.BuildHello(myName), true);
        }

        public void Start(CoopConfig cfg)
        {
            Stop();
            _steamReady = EnsureSteamInitialized();
            if (!_steamReady)
            {
                // Игра сама инициализирует Steam чуть позже Awake — тихо подождём в Tick()
                _running = true;
                return;
            }

            InitCallbacks(cfg);
        }

        private void InitCallbacks(CoopConfig cfg)
        {
            try
            {
                SteamNetworking.AllowP2PPacketRelay(true);
                _p2pReqCb?.Dispose();
                _p2pReqCb = Callback<P2PSessionRequest_t>.Create(OnP2PRequest);
                _p2pFailCb?.Dispose();
                _p2pFailCb = Callback<P2PSessionConnectFail_t>.Create(OnP2PFail);

                if (cfg.Mode == CoopMode.Client && cfg.HostSteamId != 0)
                {
                    _remoteSteamId = new CSteamID(cfg.HostSteamId);
                    LastStatusText = $"Подключаемся к {_remoteSteamId.m_SteamID}...";
                }
                else
                {
                    _remoteSteamId = CSteamID.Nil;
                    LastStatusText = cfg.Mode == CoopMode.Host ? "Хост ждёт подключения друга..." : "Выбери друга или введи SteamID";
                }

                HelloSentCount = 0;
                _running = true;
                IsConnected = false;
                HasRemotePlayer = false;
                Plugin.Log?.LogInfo($"Steam P2P запущен ({cfg.Mode}), мой SteamID: {SteamUser.GetSteamID().m_SteamID}");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("Ошибка запуска Steam P2P: " + ex.Message);
                Stop();
            }
        }

        public void Stop()
        {
            if (_running && _steamReady && IsConnected && _remoteSteamId.IsValid())
            {
                SendRaw(CoopPackets.BuildSimple(PacketType.Bye), true);
                try { SteamNetworking.CloseP2PSessionWithUser(_remoteSteamId); } catch { }
            }
            _running = false;
            IsConnected = false;
            HasRemotePlayer = false;
            _remoteSteamId = CSteamID.Nil;
            _p2pReqCb?.Dispose();
            _p2pReqCb = null;
            _p2pFailCb?.Dispose();
            _p2pFailCb = null;
        }

        private void OnP2PFail(P2PSessionConnectFail_t fail)
        {
            LastStatusText = $"Ошибка P2P ({fail.m_eP2PSessionError})! Попробуйте Spacewar (480).";
            IncomingChats.Enqueue($"[Steam] Ошибка соединения: {fail.m_eP2PSessionError}");
        }

        private void OnP2PRequest(P2PSessionRequest_t req)
        {
            try
            {
                SteamNetworking.AcceptP2PSessionWithUser(req.m_steamIDRemote);
                if (!_remoteSteamId.IsValid())
                    _remoteSteamId = req.m_steamIDRemote;
                Plugin.Log?.LogInfo($"Принята Steam P2P сессия от {req.m_steamIDRemote.m_SteamID}");
            }
            catch { }
        }

        public void Tick(CoopConfig cfg, float now)
        {
            if (!_running) return;
            if (!_steamReady)
            {
                _steamReady = EnsureSteamInitialized();
                if (_steamReady)
                    InitCallbacks(cfg);
                else
                    return;
            }

            try { SteamAPI.RunCallbacks(); } catch { }

            // Читаем все входящие P2P-пакеты
            try
            {
                while (SteamNetworking.IsP2PPacketAvailable(out uint size, CHANNEL))
                {
                    if (size > _recvBuf.Length)
                    {
                        byte[] big = new byte[size];
                        if (SteamNetworking.ReadP2PPacket(big, size, out uint read, out CSteamID sender, CHANNEL))
                            HandlePacket(big, (int)read, sender);
                    }
                    else
                    {
                        if (SteamNetworking.ReadP2PPacket(_recvBuf, (uint)_recvBuf.Length, out uint read, out CSteamID sender, CHANNEL))
                            HandlePacket(_recvBuf, (int)read, sender);
                    }
                }
            }
            catch { }

            // Клиент шлёт Hello пока не соединится
            if (cfg.Mode == CoopMode.Client && _remoteSteamId.IsValid() && now - _lastHelloSent >= 1.2f)
            {
                if (!IsConnected || now - _lastPacketTime > 3.0f)
                {
                    _lastHelloSent = now;
                    HelloSentCount++;
                    LastStatusText = $"Стучимся к {_remoteSteamId.m_SteamID} (попытка #{HelloSentCount})...";
                    SendRaw(CoopPackets.BuildHello(cfg.PlayerName), true);
                }
            }

            if (IsConnected && now - _lastPacketTime > 10.0f)
                IsConnected = false;
        }

        private void HandlePacket(byte[] data, int len, CSteamID sender)
        {
            if (len <= 0) return;
            using var ms = new MemoryStream(data, 0, len);
            using var br = new BinaryReader(ms, Encoding.UTF8);
            var type = (PacketType)br.ReadByte();

            if (!_remoteSteamId.IsValid() || type == PacketType.Hello)
                _remoteSteamId = sender;

            _lastPacketTime = Time.unscaledTime;
            IsConnected = true;

            switch (type)
            {
                case PacketType.Hello:
                    var rp = RemotePlayer;
                    rp.Name = br.ReadString();
                    RemotePlayer = rp;
                    SendRaw(CoopPackets.BuildSimple(PacketType.Welcome), true);
                    IncomingChats.Enqueue($"[Steam] {rp.Name} подключился!");
                    break;

                case PacketType.Welcome:
                    IncomingChats.Enqueue("[Steam] Подключение к другу установлено!");
                    break;

                case PacketType.PlayerState:
                    RemotePlayer = CoopPackets.ReadPlayerState(br, Time.unscaledTime);
                    HasRemotePlayer = true;
                    break;

                case PacketType.WakeUp:
                    IncomingWakeUps.Enqueue(true);
                    break;

                case PacketType.VehicleState:
                    IncomingVehicles.Enqueue(new RemoteVehicleState
                    {
                        VehicleKey = br.ReadString(),
                        Pos = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                        Rot = new Quaternion(br.ReadSingle(), br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                        Vel = new Vector3(br.ReadSingle(), br.ReadSingle(), br.ReadSingle()),
                        EngineRunning = br.ReadBoolean(),
                        SteerAngle = br.ReadSingle(),
                        LastUpdateTime = Time.unscaledTime
                    });
                    break;

                case PacketType.WorldSync:
                    IncomingWorldSync.Enqueue((br.ReadInt32(), br.ReadInt32(), br.ReadInt32(), br.ReadInt32(), br.ReadInt32()));
                    break;

                case PacketType.ItemSync:
                    IncomingItems.Enqueue(CoopPackets.ReadItemSync(br));
                    break;

                case PacketType.DoorState:
                    IncomingDoors.Enqueue(CoopPackets.ReadDoorState(br));
                    break;

                case PacketType.PlantSync:
                    IncomingPlants.Enqueue(CoopPackets.ReadPlantSync(br));
                    break;

                case PacketType.SugarShackSync:
                    IncomingSugarShack.Enqueue(CoopPackets.ReadSugarShackSync(br));
                    break;

                case PacketType.SpawnSecondCar:
                    IncomingSpawnSecondCar.Enqueue(true);
                    break;

                case PacketType.Chat:
                    IncomingChats.Enqueue(br.ReadString());
                    break;

                case PacketType.GiftCash:
                    IncomingGiftCash.Enqueue(br.ReadInt32());
                    break;

                case PacketType.Bye:
                    IsConnected = false;
                    HasRemotePlayer = false;
                    IncomingChats.Enqueue("[Steam] Напарник отключился.");
                    break;
            }
        }

        private void SendRaw(byte[] bytes, bool reliable)
        {
            if (!_running || !_steamReady || !_remoteSteamId.IsValid()) return;
            try
            {
                var mode = reliable ? EP2PSend.k_EP2PSendReliable : EP2PSend.k_EP2PSendUnreliableNoDelay;
                SteamNetworking.SendP2PPacket(_remoteSteamId, bytes, (uint)bytes.Length, mode, CHANNEL);
            }
            catch { }
        }

        public void SendPlayerState(
            string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running,
            int vehIdx, string holding, byte pose, byte holdMode, bool sleeping,
            bool hasBag, Vector3 bagPos, float bagYaw, byte emoteId)
            => SendRaw(CoopPackets.BuildPlayerState(name, pos, yaw, pitch, crouch, running, vehIdx, holding, pose, holdMode, sleeping, hasBag, bagPos, bagYaw, emoteId), false);

        public void SendVehicleState(string vehKey, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer)
            => SendRaw(CoopPackets.BuildVehicleState(vehKey, pos, rot, vel, engine, steer), false);

        public void SendWorldSync(int hour, int minute, int cash, int day, int weatherIdx)
            => SendRaw(CoopPackets.BuildWorldSync(hour, minute, cash, day, weatherIdx), true);

        public void SendItemSync(string prefab, Vector3 prevPos, Vector3 pos, Quaternion rot)
            => SendRaw(CoopPackets.BuildItemSync(prefab, prevPos, pos, rot), false);

        public void SendDoorState(byte kind, int idx, bool isOpen)
            => SendRaw(CoopPackets.BuildDoorState(kind, idx, isOpen), true);

        public void SendPlantSync(RemotePlantState st)
            => SendRaw(CoopPackets.BuildPlantSync(st), true);

        public void SendSugarShackSync(RemoteSugarShackState st)
            => SendRaw(CoopPackets.BuildSugarShackSync(st), false);

        public void SendSpawnSecondCar()
            => SendRaw(CoopPackets.BuildSimple(PacketType.SpawnSecondCar), true);

        public void SendChat(string text)
            => SendRaw(CoopPackets.BuildChat(text), true);

        public void SendGiftCash(int amount)
            => SendRaw(CoopPackets.BuildGiftCash(amount), true);

        public void SendWakeUp()
            => SendRaw(CoopPackets.BuildSimple(PacketType.WakeUp), true);
    }
}
