using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using UnityEngine;

namespace MonBazouCoop
{
    public class UdpCoopTransport : ICoopTransport
    {
        private UdpClient _udp;
        private IPEndPoint _remoteEp;
        private bool _running;
        private float _lastHelloSent;
        private float _lastPacketReceivedTime;

        private readonly object _stateLock = new object();
        private RemotePlayerState _remotePlayer;
        private bool _hasRemotePlayer;

        public bool IsStarted => _running;
        public bool IsConnected { get; private set; }
        public RemotePlayerState RemotePlayer
        {
            get { lock (_stateLock) return _remotePlayer; }
            private set { lock (_stateLock) _remotePlayer = value; }
        }
        public bool HasRemotePlayer
        {
            get { lock (_stateLock) return _hasRemotePlayer; }
            private set { lock (_stateLock) _hasRemotePlayer = value; }
        }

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

        public void Start(CoopConfig cfg)
        {
            Stop();
            try
            {
                if (cfg.Mode == CoopMode.Host)
                {
                    _udp = new UdpClient(cfg.Port);
                    _remoteEp = null;
                }
                else
                {
                    _udp = new UdpClient(0);
                    _remoteEp = ResolveEndpoint(cfg.HostIp, cfg.Port);
                }

                try
                {
                    const int SIO_UDP_CONNRESET = -1744830452;
                    _udp.Client.IOControl(SIO_UDP_CONNRESET, new byte[] { 0, 0, 0, 0 }, null);
                }
                catch { }

                _running = true;
                IsConnected = false;
                HasRemotePlayer = false;
                _udp.BeginReceive(OnReceive, null);
                Plugin.Log?.LogInfo($"UDP запущен ({cfg.Mode}, порт {cfg.Port})");
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogError("Ошибка запуска UDP: " + ex.Message);
                Stop();
            }
        }

        public void Stop()
        {
            if (_running && IsConnected)
                SendBytes(CoopPackets.BuildSimple(PacketType.Bye));

            _running = false;
            IsConnected = false;
            HasRemotePlayer = false;
            try { _udp?.Close(); } catch { }
            _udp = null;
            _remoteEp = null;
        }

        private static float NetNow => Environment.TickCount / 1000f;

        public void Tick(CoopConfig cfg, float now)
        {
            if (!_running) return;
            float t = NetNow;
            if (cfg.Mode == CoopMode.Client && _remoteEp != null && t - _lastHelloSent >= 1.0f)
            {
                if (!IsConnected || t - _lastPacketReceivedTime > 3.0f)
                {
                    _lastHelloSent = t;
                    SendBytes(CoopPackets.BuildHello(cfg.PlayerName));
                }
            }
            if (IsConnected && t - _lastPacketReceivedTime > 8.0f)
                IsConnected = false;
        }

        private void OnReceive(IAsyncResult ar)
        {
            if (!_running || _udp == null) return;
            try
            {
                var ep = new IPEndPoint(IPAddress.Any, 0);
                byte[] data = _udp.EndReceive(ar, ref ep);
                if (data != null && data.Length > 0)
                    HandlePacket(data, ep);
            }
            catch { }
            finally
            {
                if (_running && _udp != null)
                {
                    try { _udp.BeginReceive(OnReceive, null); } catch { }
                }
            }
        }

        private void HandlePacket(byte[] data, IPEndPoint sender)
        {
            using var ms = new MemoryStream(data);
            using var br = new BinaryReader(ms, Encoding.UTF8);
            var type = (PacketType)br.ReadByte();

            if (_remoteEp == null || type == PacketType.Hello)
                _remoteEp = sender;

            bool wasConnected = IsConnected;
            _lastPacketReceivedTime = NetNow;
            IsConnected = true;

            switch (type)
            {
                case PacketType.Hello:
                    string hName = br.ReadString();
                    lock (_stateLock)
                    {
                        var rp = _remotePlayer;
                        rp.Name = hName;
                        _remotePlayer = rp;
                    }
                    SendBytes(CoopPackets.BuildSimple(PacketType.Welcome));
                    if (!wasConnected)
                        IncomingChats.Enqueue($"[UDP] {hName} подключился!");
                    break;

                case PacketType.Welcome:
                    if (!wasConnected)
                        IncomingChats.Enqueue("[UDP] Подключение к хосту установлено!");
                    break;

                case PacketType.PlayerState:
                    var pst = CoopPackets.ReadPlayerState(br, NetNow);
                    lock (_stateLock)
                    {
                        _remotePlayer = pst;
                        _hasRemotePlayer = true;
                    }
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
                        LastUpdateTime = NetNow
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
                    IncomingChats.Enqueue("[UDP] Напарник отключился.");
                    break;
            }
        }

        private static IPEndPoint ResolveEndpoint(string rawHost, int defaultPort)
        {
            string h = (rawHost ?? "127.0.0.1").Trim();
            int port = defaultPort;
            int colon = h.LastIndexOf(':');
            if (colon > 0 && colon < h.Length - 1 && int.TryParse(h.Substring(colon + 1), out int parsedPort) && parsedPort > 0 && parsedPort <= 65535)
            {
                port = parsedPort;
                h = h.Substring(0, colon).Trim();
            }

            if (IPAddress.TryParse(h, out var ip))
                return new IPEndPoint(ip, port);

            var addrs = Dns.GetHostAddresses(h);
            foreach (var a in addrs)
            {
                if (a.AddressFamily == AddressFamily.InterNetwork)
                    return new IPEndPoint(a, port);
            }
            if (addrs.Length > 0)
                return new IPEndPoint(addrs[0], port);

            return new IPEndPoint(IPAddress.Loopback, port);
        }

        private void SendBytes(byte[] bytes)
        {
            if (!_running || _udp == null || _remoteEp == null) return;
            try { _udp.Send(bytes, bytes.Length, _remoteEp); } catch { }
        }

        public void SendPlayerState(
            string name, Vector3 pos, float yaw, float pitch, bool crouch, bool running,
            int vehIdx, string holding, byte pose, byte holdMode, bool sleeping,
            bool hasBag, Vector3 bagPos, float bagYaw, byte emoteId)
            => SendBytes(CoopPackets.BuildPlayerState(name, pos, yaw, pitch, crouch, running, vehIdx, holding, pose, holdMode, sleeping, hasBag, bagPos, bagYaw, emoteId));

        public void SendVehicleState(string vehKey, Vector3 pos, Quaternion rot, Vector3 vel, bool engine, float steer)
            => SendBytes(CoopPackets.BuildVehicleState(vehKey, pos, rot, vel, engine, steer));

        public void SendWorldSync(int hour, int minute, int cash, int day, int weatherIdx)
            => SendBytes(CoopPackets.BuildWorldSync(hour, minute, cash, day, weatherIdx));

        public void SendItemSync(string prefab, Vector3 prevPos, Vector3 pos, Quaternion rot)
            => SendBytes(CoopPackets.BuildItemSync(prefab, prevPos, pos, rot));

        public void SendDoorState(byte kind, int idx, bool isOpen)
            => SendBytes(CoopPackets.BuildDoorState(kind, idx, isOpen));

        public void SendPlantSync(RemotePlantState st)
            => SendBytes(CoopPackets.BuildPlantSync(st));

        public void SendSugarShackSync(RemoteSugarShackState st)
            => SendBytes(CoopPackets.BuildSugarShackSync(st));

        public void SendSpawnSecondCar()
            => SendBytes(CoopPackets.BuildSimple(PacketType.SpawnSecondCar));

        public void SendChat(string text)
            => SendBytes(CoopPackets.BuildChat(text));

        public void SendGiftCash(int amount)
            => SendBytes(CoopPackets.BuildGiftCash(amount));

        public void SendWakeUp()
            => SendBytes(CoopPackets.BuildSimple(PacketType.WakeUp));
    }
}
