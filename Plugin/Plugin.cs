using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using Steamworks;
using UnityEngine;
using UnityEngine.InputSystem;

namespace MonBazouCoop
{
    [BepInPlugin("com.mivaplay.monbazou.coop", "Mon Bazou Coop", "1.5.0")]
    public class Plugin : BaseUnityPlugin
    {
        public static ManualLogSource Log { get; private set; }

        private CoopConfig _cfg;
        private ICoopTransport _net;
        private CoopSync _sync;
        private RemoteAvatar _avatar;
        private SleepingBagManager _bags;
        private CoopLoadingScreen _loading;

        private bool _menuOpen;
        private bool _chatInputOpen;
        private bool _emoteMenuOpen;
        private byte _localEmote;
        private string _chatDraft = "";
        private readonly List<string> _chatLog = new List<string>();
        private List<SteamFriendEntry> _friends = new List<SteamFriendEntry>();
        private Vector2 _friendsScroll;

        private float _nextPlayerSend;
        private float _nextWorldSend;
        private float _nextRoundRobinVeh;
        private float _nextItemSync;
        private float _nextDoorSync;
        private float _nextPlantShackSync;
        private float _sleepWakeCooldown;
        private float _menuWaitTimer;
        private bool _autoContinued;
        private string _ipEdit;
        private string _portEdit;
        private string _nameEdit;
        private string _steamIdEdit;

        private void Awake()
        {
            Log = Logger;
            _cfg = CoopConfigStorage.Load();

            string steamName = SteamP2PTransport.GetMySteamName();
            if (!string.IsNullOrWhiteSpace(steamName) && _cfg.PlayerName == "Игрок")
                _cfg.PlayerName = steamName;

            _ipEdit = _cfg.HostIp;
            _portEdit = _cfg.Port.ToString();
            _nameEdit = _cfg.PlayerName;
            _steamIdEdit = _cfg.HostSteamId > 0 ? _cfg.HostSteamId.ToString() : "";

            _sync = new CoopSync();
            _avatar = new RemoteAvatar();
            _bags = new SleepingBagManager();
            _loading = new CoopLoadingScreen();

            RestartTransport();
            Log.LogInfo("MonBazouCoop v1.5 (Steam P2P / Spacewar + UDP) загружен! [F9] Меню, [T] Чат, [B] Спальник.");
        }

        private void RestartTransport()
        {
            _net?.Stop();
            _net = _cfg.Transport == TransportType.SteamP2P
                ? (ICoopTransport)new SteamP2PTransport()
                : new UdpCoopTransport();

            if (_cfg.AutoConnect)
                _net.Start(_cfg);
        }

        private void Update()
        {
            float now = Time.unscaledTime;
            _net?.Tick(_cfg, now);
            _loading?.Update(_sync.IsInGameplay(), Time.unscaledDeltaTime);

            while (_net != null && _net.IncomingChats.TryDequeue(out string msg))
                AddChat(msg);

            if (!_sync.IsInGameplay())
            {
                if (_menuOpen || _chatInputOpen)
                {
                    _menuOpen = false;
                    _chatInputOpen = false;
                    _sync.SetMenuControl(false);
                }
                _avatar.Destroy();
                _bags.DestroyAll();
                _sync.Reset();

                if (_cfg.AutoJoinWorld && !_autoContinued)
                {
                    if (!_loading.IsActive)
                        _loading.BeginLoading("Запуск сохранения и подключение к кооперативу");
                    _menuWaitTimer += Time.unscaledDeltaTime;
                    if (_menuWaitTimer >= 1.2f)
                    {
                        TryAutoContinueFromMenu();
                    }
                }
                else if (_autoContinued && !_loading.IsActive)
                {
                    _loading.BeginLoading("Загрузка мира Mon Bazou");
                }
                return;
            }

            if (_cfg.PlayerName == "Игрок")
            {
                string sn = SteamP2PTransport.GetMySteamName();
                if (!string.IsNullOrWhiteSpace(sn))
                {
                    _cfg.PlayerName = sn;
                    _nameEdit = sn;
                }
            }

            if (_sync.IsPaused()) return;

            if (WasKeyPressed(Key.F9, KeyCode.F9))
            {
                _menuOpen = !_menuOpen;
                _chatInputOpen = false;
                _emoteMenuOpen = false;
                if (_menuOpen && _cfg.Transport == TransportType.SteamP2P)
                    _friends = SteamP2PTransport.GetOnlineFriends();
                _sync.SetMenuControl(_menuOpen);
            }
            else if (WasKeyPressed(Key.T, KeyCode.T) && !_menuOpen && !_chatInputOpen)
            {
                _emoteMenuOpen = !_emoteMenuOpen;
                _sync.SetMenuControl(_emoteMenuOpen);
            }
            else if (WasKeyPressed(Key.Y, KeyCode.Y) && !_menuOpen && !_chatInputOpen && !_emoteMenuOpen)
            {
                _chatInputOpen = true;
                _chatDraft = "";
                _sync.SetMenuControl(true);
            }
            else if (WasKeyPressed(Key.Escape, KeyCode.Escape) && (_menuOpen || _chatInputOpen || _emoteMenuOpen))
            {
                _menuOpen = false;
                _chatInputOpen = false;
                _emoteMenuOpen = false;
                _sync.SetMenuControl(false);
            }
            else if (!_menuOpen && !_chatInputOpen && !_emoteMenuOpen)
            {
                if (WasKeyPressed(Key.B, KeyCode.B))
                {
                    _bags.PlaceOrMoveLocalBag(_sync.GetLocalPlayerTransform());
                }
                else if (WasKeyPressed(Key.E, KeyCode.E))
                {
                    if (_bags.LocalSleeping)
                        _bags.ExitSleep(_sync.GameplayRef);
                    else if (_bags.IsLookingAtLocalBag())
                    {
                        if (_sync.CanLocalSleep(out string blockReason))
                            _bags.EnterSleep(_sync.GameplayRef);
                        else
                            _sync.ShowNotice("Сон невозможен", blockReason);
                    }
                }
                else if (WasKeyPressed(Key.G, KeyCode.G))
                {
                    if (_bags.LocalSleeping || _bags.IsLookingAtLocalBag())
                        _bags.PickUpLocalBag(_sync.GameplayRef);
                }
            }

            while (_net.IncomingWakeUps.TryDequeue(out _))
            {
                _bags.ExitSleep(_sync.GameplayRef);
                _sync.PerformClientWakeUp();
                _sync.GetTime(out int wh, out int wm);
                _sync.ShowNotice("Доброе утро!", $"Вы оба выспались! Сейчас {wh:D2}:{wm:D2}.");
            }

            while (_net.IncomingGiftCash.TryDequeue(out int gift))
            {
                _sync.AddCash(gift);
                _sync.ShowNotice("Перевод от друга", $"Получено +${gift}!");
                AddChat($"[Система] Друг перевёл вам ${gift}");
            }

            while (_net.IncomingVehicles.TryDequeue(out var vst))
                _sync.ApplyRemoteVehicle(vst);

            while (_net.IncomingItems.TryDequeue(out var ist))
                _sync.ApplyRemoteItem(ist);

            while (_net.IncomingDoors.TryDequeue(out var dst))
                _sync.ApplyRemoteDoor(dst);

            while (_net.IncomingPlants.TryDequeue(out var pst))
                _sync.ApplyRemotePlant(pst);

            while (_net.IncomingSugarShack.TryDequeue(out var sst))
                _sync.ApplyRemoteSugarShack(sst);

            while (_net.IncomingSpawnSecondCar.TryDequeue(out _))
                _sync.SpawnSecondProjectCarWithParts();

            while (_net.IncomingWorldSync.TryDequeue(out var ws))
            {
                if (_cfg.Mode == CoopMode.Client)
                {
                    if (_cfg.SyncTime)
                    {
                        _sync.SetTime(ws.hour, ws.minute);
                        _sync.SetWorldDayAndWeather(ws.day, ws.weatherIdx);
                    }
                    if (_cfg.SharedCash) _sync.SyncCashToTarget(ws.cash);
                }
            }

            if (_net.IsConnected && _net.HasRemotePlayer)
            {
                _avatar.ApplyRemoteState(_net.RemotePlayer);
                _avatar.UpdateSmooth(Time.deltaTime);
                _bags.UpdateRemoteBag(_net.RemotePlayer.HasBag, _net.RemotePlayer.BagPos, _net.RemotePlayer.BagYaw);

                if (_cfg.Mode == CoopMode.Host && _bags.LocalSleeping && _net.RemotePlayer.IsSleeping && now >= _sleepWakeCooldown)
                {
                    _sleepWakeCooldown = now + 2.0f;
                    _bags.ExitSleep(_sync.GameplayRef);
                    _sync.PerformDynamicSleepHost(out int sleptH, out int wakeH, out int wakeM);
                    _sync.GetWorldDayAndWeather(out int sDay, out int sWeath);
                    _net.SendWorldSync(wakeH, wakeM, _sync.GetCash(), sDay, sWeath);
                    _net.SendWakeUp();
                    _sync.ShowNotice("Доброе утро!", $"Поспали {sleptH} ч. (подъём в {wakeH:D2}:{wakeM:D2}).");
                }
            }
            else
            {
                _avatar.Destroy();
                _bags.UpdateRemoteBag(false, Vector3.zero, 0f);
            }

            if (_net.IsConnected && now >= _nextPlayerSend)
            {
                _nextPlayerSend = now + 0.05f;
                _sync.ReadLocalPlayer(_bags.LocalSleeping, out var pos, out float yaw, out float pitch, out bool crouch, out bool run, out int vehIdx, out string hold, out byte pose, out byte holdMode);
                if (pose != (byte)PlayerPoseMode.Idle) _localEmote = 0;
                _net.SendPlayerState(_cfg.PlayerName, pos, yaw, pitch, crouch, run, vehIdx, hold, pose, holdMode, _bags.LocalSleeping, _bags.HasLocalBag, _bags.LocalBagPos, _bags.LocalBagYaw, _localEmote);

                if (vehIdx >= 0 && _sync.TryReadVehicle(vehIdx, out string vKey, out var vpos, out var vrot, out var vvel, out bool eng, out float steer))
                    _net.SendVehicleState(vKey, vpos, vrot, vvel, eng, steer);

                if (_cfg.Mode == CoopMode.Host && now >= _nextRoundRobinVeh)
                {
                    _nextRoundRobinVeh = now + 0.18f;
                    _sync.SyncRoundRobinVehicle(_net, vehIdx);
                }
            }

            if (_net.IsConnected && now >= _nextItemSync)
            {
                _nextItemSync = now + 0.2f;
                _sync.ScanAndSyncMovedItems(_net);
            }

            if (_net.IsConnected && now >= _nextDoorSync)
            {
                _nextDoorSync = now + 0.15f;
                _sync.ScanAndSyncDoors(_net);
            }

            if (_net.IsConnected && now >= _nextPlantShackSync)
            {
                _nextPlantShackSync = now + 0.5f;
                _sync.ScanAndSyncPlants(_net);
                _sync.ScanAndSyncSugarShack(_net);
            }

            if (_net.IsConnected && _cfg.Mode == CoopMode.Host && now >= _nextWorldSend)
            {
                _nextWorldSend = now + 0.5f;
                _sync.GetTime(out int hr, out int min);
                _sync.GetWorldDayAndWeather(out int day, out int weatherIdx);
                _net.SendWorldSync(hr, min, _sync.GetCash(), day, weatherIdx);
            }
        }

        private void AddChat(string line)
        {
            _chatLog.Add(line);
            if (_chatLog.Count > 8) _chatLog.RemoveAt(0);
        }

        private void DrawCleanHudText(Rect rect, string text, Color color, TextAnchor align = TextAnchor.MiddleCenter, int fontSize = 14)
        {
            var st = new GUIStyle(GUI.skin.label)
            {
                alignment = align,
                fontSize = fontSize,
                fontStyle = FontStyle.Bold
            };
            st.normal.textColor = new Color(0f, 0f, 0f, 0.78f);
            GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, st);
            st.normal.textColor = color;
            GUI.Label(rect, text, st);
        }

        private void OnGUI()
        {
            if (_sync.IsInGameplay() && !_sync.IsPaused())
            {
                if (!_net.IsConnected && _net.IsStarted)
                {
                    string trName = _cfg.Transport == TransportType.SteamP2P ? "Steam" : "UDP";
                    string waitTxt = _cfg.Mode == CoopMode.Host
                        ? $"COOP ({trName} Хост): ждём друга..."
                        : $"COOP ({trName} Клиент): подключение...";
                    DrawCleanHudText(new Rect(Screen.width - 360, 14, 344, 26), waitTxt, new Color(0.95f, 0.85f, 0.45f), TextAnchor.MiddleRight, 13);
                }

                bool remoteSleeping = _net.IsConnected && _net.HasRemotePlayer && _net.RemotePlayer.IsSleeping;
                if (_bags.LocalSleeping || remoteSleeping)
                {
                    int count = (_bags.LocalSleeping ? 1 : 0) + (remoteSleeping ? 1 : 0);
                    DrawCleanHudText(new Rect((Screen.width - 460) * 0.5f, 18, 460, 28),
                        $"СОН: {count}/2 игроков легли (нужны оба для наступления утра)",
                        new Color(0.65f, 0.90f, 1f), TextAnchor.MiddleCenter, 15);
                }

                if (!_menuOpen && !_chatInputOpen)
                {
                    if (_bags.LocalSleeping)
                        DrawCleanHudText(new Rect((Screen.width - 380) * 0.5f, Screen.height - 82, 380, 28),
                            "[E] Встать   |   [G] Забрать спальник",
                            Color.white, TextAnchor.MiddleCenter, 15);
                    else if (_bags.IsLookingAtLocalBag())
                        DrawCleanHudText(new Rect((Screen.width - 380) * 0.5f, Screen.height - 82, 380, 28),
                            "[E] Лечь спать   |   [G] Забрать спальник",
                            Color.white, TextAnchor.MiddleCenter, 15);
                }

                DrawChatAndMenu();

                if (_emoteMenuOpen)
                {
                    float ew = 270f;
                    float eh = 285f;
                    GUILayout.BeginArea(new Rect((Screen.width - ew) * 0.5f, (Screen.height - eh) * 0.5f, ew, eh), GUI.skin.box);
                    GUILayout.Label("<b>ЭМОЦИИ И ТАНЦЫ [T]</b>");
                    string[] emotes = { "Остановить (0)", "1. Тверк", "2. Рампэйдж", "3. Руки вверх", "4. Хайп / Флосс", "5. Помахать рукой", "6. Присядка" };
                    for (byte i = 0; i < emotes.Length; i++)
                    {
                        string label = _localEmote == i && i > 0 ? $"[▶] {emotes[i]}" : emotes[i];
                        if (GUILayout.Button(label, GUILayout.Height(28)))
                        {
                            _localEmote = i;
                            _emoteMenuOpen = false;
                            _sync.SetMenuControl(false);
                        }
                    }
                    if (GUILayout.Button("Закрыть [T / Esc]", GUILayout.Height(26)))
                    {
                        _emoteMenuOpen = false;
                        _sync.SetMenuControl(false);
                    }
                    GUILayout.EndArea();
                }
            }

            _loading?.Draw();
        }

        private void DrawChatAndMenu()
        {

            if (_chatLog.Count > 0 || _chatInputOpen)
            {
                GUILayout.BeginArea(new Rect(18, Screen.height - 220, 440, 200));
                foreach (var l in _chatLog)
                    GUILayout.Label(l);
                if (_chatInputOpen)
                {
                    GUI.SetNextControlName("CoopChatInput");
                    _chatDraft = GUILayout.TextField(_chatDraft, 120);
                    GUI.FocusControl("CoopChatInput");
                    if (Event.current.isKey && Event.current.keyCode == KeyCode.Return)
                    {
                        if (!string.IsNullOrWhiteSpace(_chatDraft))
                        {
                            string full = $"{_cfg.PlayerName}: {_chatDraft.Trim()}";
                            AddChat(full);
                            _net.SendChat(full);
                        }
                        _chatInputOpen = false;
                        _sync.SetMenuControl(false);
                    }
                }
                GUILayout.EndArea();
            }

            if (_menuOpen)
            {
                float mw = Mathf.Min(500f, Screen.width - 40f);
                float mh = Mathf.Min(470f, Screen.height - 40f);
                GUILayout.BeginArea(new Rect((Screen.width - mw) * 0.5f, (Screen.height - mh) * 0.5f, mw, mh), GUI.skin.box);
                GUILayout.Label("<b>MON BAZOU COOP — СЕТЬ [F9]</b>");
                GUILayout.Space(4);

                GUILayout.BeginHorizontal();
                GUILayout.Label("Транспорт:", GUILayout.Width(95));
                if (GUILayout.Button(_cfg.Transport == TransportType.SteamP2P ? "[Steam / Spacewar]" : "Steam / Spacewar"))
                    _cfg.Transport = TransportType.SteamP2P;
                if (GUILayout.Button(_cfg.Transport == TransportType.Udp ? "[UDP / Radmin]" : "UDP / Radmin"))
                    _cfg.Transport = TransportType.Udp;
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Ник:", GUILayout.Width(95));
                _nameEdit = GUILayout.TextField(_nameEdit, 24);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Режим:", GUILayout.Width(95));
                if (GUILayout.Button(_cfg.Mode == CoopMode.Host ? "[ХОСТ]" : "Хост")) _cfg.Mode = CoopMode.Host;
                if (GUILayout.Button(_cfg.Mode == CoopMode.Client ? "[КЛИЕНТ]" : "Клиент"))
                {
                    _cfg.Mode = CoopMode.Client;
                    if (_cfg.Transport == TransportType.SteamP2P)
                        _friends = SteamP2PTransport.GetOnlineFriends();
                }
                GUILayout.EndHorizontal();

                if (_cfg.Transport == TransportType.SteamP2P)
                {
                    GUILayout.Label($"Твой SteamID: {SteamP2PTransport.GetMySteamIdText()}");
                    if (_net is SteamP2PTransport spInfo)
                        GUILayout.Label($"Статус: {spInfo.LastStatusText}");

                    if (_cfg.Mode == CoopMode.Client)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("SteamID хоста:", GUILayout.Width(95));
                        _steamIdEdit = GUILayout.TextField(_steamIdEdit, 24);
                        if (GUILayout.Button("Подкл. по ID", GUILayout.Width(100)))
                        {
                            if (ulong.TryParse(_steamIdEdit.Trim(), out ulong sid) && sid > 0)
                            {
                                _cfg.Mode = CoopMode.Client;
                                _cfg.HostSteamId = sid;
                                CoopConfigStorage.Save(_cfg);
                                if (_net is SteamP2PTransport sp2p)
                                    sp2p.ConnectToFriend(new CSteamID(sid), _cfg.PlayerName);
                                else
                                    RestartTransport();
                            }
                        }
                        if (GUILayout.Button("Друзья", GUILayout.Width(64)))
                            _friends = SteamP2PTransport.GetOnlineFriends();
                        GUILayout.EndHorizontal();

                        _friendsScroll = GUILayout.BeginScrollView(_friendsScroll, GUILayout.Height(110));
                        foreach (var fr in _friends)
                        {
                            GUILayout.BeginHorizontal();
                            string stTag = fr.Online ? "[Online]" : "[Offline]";
                            GUILayout.Label($"{fr.Name} {stTag}", GUILayout.Width(240));
                            if (GUILayout.Button("Подключиться", GUILayout.Height(24)))
                            {
                                _cfg.Mode = CoopMode.Client;
                                _cfg.HostSteamId = fr.Id.m_SteamID;
                                _steamIdEdit = fr.Id.m_SteamID.ToString();
                                CoopConfigStorage.Save(_cfg);
                                if (_net is SteamP2PTransport sp2p)
                                    sp2p.ConnectToFriend(fr.Id, _cfg.PlayerName);
                                else
                                    RestartTransport();
                            }
                            GUILayout.EndHorizontal();
                        }
                        if (_friends.Count == 0)
                            GUILayout.Label("Список друзей пуст — введи SteamID хоста выше и жми 'Подкл. по ID'.");
                        GUILayout.EndScrollView();
                    }
                    else
                    {
                        GUILayout.Label("Ты Хост: скопируй свой SteamID и скинь другу, он нажмёт 'Подключиться'.");
                    }
                }
                else
                {
                    if (_cfg.Mode == CoopMode.Client)
                    {
                        GUILayout.BeginHorizontal();
                        GUILayout.Label("IP хоста:", GUILayout.Width(95));
                        _ipEdit = GUILayout.TextField(_ipEdit, 32);
                        GUILayout.EndHorizontal();
                    }
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Порт UDP:", GUILayout.Width(95));
                    _portEdit = GUILayout.TextField(_portEdit, 8);
                    GUILayout.EndHorizontal();
                }

                _cfg.SharedCash = GUILayout.Toggle(_cfg.SharedCash, "Общий кошелёк (хост -> клиент)");
                _cfg.SyncTime = GUILayout.Toggle(_cfg.SyncTime, "Синхронизация времени суток");

                GUILayout.Space(6);
                if (GUILayout.Button("Сохранить и Перезапустить сеть", GUILayout.Height(28)))
                {
                    _cfg.PlayerName = string.IsNullOrWhiteSpace(_nameEdit) ? "Игрок" : _nameEdit.Trim();
                    _cfg.HostIp = string.IsNullOrWhiteSpace(_ipEdit) ? "127.0.0.1" : _ipEdit.Trim();
                    if (ulong.TryParse(_steamIdEdit, out ulong sid)) _cfg.HostSteamId = sid;
                    if (int.TryParse(_portEdit, out int p) && p > 0 && p <= 65535) _cfg.Port = p;
                    CoopConfigStorage.Save(_cfg);
                    RestartTransport();
                }

                GUILayout.Space(6);
                GUI.enabled = _net.IsConnected && _net.HasRemotePlayer;
                GUILayout.BeginHorizontal();
                if (GUILayout.Button("Телепорт к другу", GUILayout.Height(26)))
                {
                    _sync.TeleportTo(_net.RemotePlayer.Pos);
                    _menuOpen = false;
                    _sync.SetMenuControl(false);
                }
                if (GUILayout.Button("Передать $100", GUILayout.Height(26)))
                {
                    if (_sync.SpendCash(100))
                        _net.SendGiftCash(100);
                }
                GUILayout.EndHorizontal();
                if (_cfg.Mode == CoopMode.Host)
                {
                    if (GUILayout.Button("2-я проектная машина + детали (для друга)", GUILayout.Height(26)))
                    {
                        if (_sync.SpawnSecondProjectCarWithParts())
                            _net.SendSpawnSecondCar();
                    }
                }
                GUI.enabled = true;

                GUILayout.Space(6);
                if (GUILayout.Button("Закрыть [Esc / F9]", GUILayout.Height(26)))
                {
                    _menuOpen = false;
                    _sync.SetMenuControl(false);
                }
                GUILayout.EndArea();
            }
        }

        private void TryAutoContinueFromMenu()
        {
            try
            {
                var menu = FindObjectOfType<MainMenu_Manager>();
                if (menu == null) return;
                var f = typeof(MainMenu_Manager).GetField("CONTINUEGAME_Button",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                var btnComp = f?.GetValue(menu) as Component;
                if (btnComp != null && btnComp.gameObject.activeInHierarchy)
                {
                    _autoContinued = true;
                    Log.LogInfo("AutoJoinWorld: кнопка Продолжить активна, запускаем сохранение...");
                    menu.Button_Continue();
                }
                else if (_menuWaitTimer >= 3.5f)
                {
                    _autoContinued = true;
                    if (SaveSystem.GetLastSaveData() != null)
                    {
                        Log.LogInfo("AutoJoinWorld: запускаем последнее сохранение...");
                        menu.Button_Continue();
                    }
                }
            }
            catch { }
        }

        private bool WasKeyPressed(Key k, KeyCode legacy)
        {
            try
            {
                if (Keyboard.current != null)
                    return Keyboard.current[k].wasPressedThisFrame;
            }
            catch { }
            try { return Input.GetKeyDown(legacy); } catch { return false; }
        }

        private void OnApplicationQuit()
        {
            _net?.Stop();
        }
    }
}
