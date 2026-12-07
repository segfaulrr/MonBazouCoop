using System;
using System.Collections.Generic;
using System.Linq;
using NWH.VehiclePhysics2;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MonBazouCoop
{
    public class CoopSync
    {
        private Gameplay _gameplay;
        private Cash_Manager _cash;
        private UI_EventMessage _eventMsg;
        private float _nextLookupTime;

        private readonly List<NWH.Vehicle> _vehicles = new List<NWH.Vehicle>();
        private readonly Dictionary<string, NWH.Vehicle> _vehicleByKey = new Dictionary<string, NWH.Vehicle>();
        private readonly Dictionary<NWH.Vehicle, string> _keyByVehicle = new Dictionary<NWH.Vehicle, string>();
        private readonly List<string> _vehicleKeys = new List<string>();
        private readonly Dictionary<string, float> _remoteControlTimers = new Dictionary<string, float>();
        private bool _secondCarSpawned;
        private readonly Dictionary<int, Vector3> _trackedItemPos = new Dictionary<int, Vector3>();
        private readonly List<InteractableItems> _cachedItems = new List<InteractableItems>();
        private readonly List<Furniture_Door> _furnDoors = new List<Furniture_Door>();
        private readonly List<Vehicle_Door> _vehDoors = new List<Vehicle_Door>();
        private readonly List<Vehicle_Trunk> _vehTrunks = new List<Vehicle_Trunk>();
        private readonly List<Vehicle_Hood> _vehHoods = new List<Vehicle_Hood>();
        private readonly List<EntreposageGarage_Door> _garageDoors = new List<EntreposageGarage_Door>();
        private readonly List<Furniture_SwitchButton> _switches = new List<Furniture_SwitchButton>();
        private readonly List<Furniture_Radio> _radios = new List<Furniture_Radio>();
        private readonly List<Part_FuelDoor> _fuelDoors = new List<Part_FuelDoor>();
        private readonly List<WoodSplitter> _splitters = new List<WoodSplitter>();
        private readonly List<Garden_DirtPatch> _plants = new List<Garden_DirtPatch>();
        private readonly Dictionary<int, string> _plantHashes = new Dictionary<int, string>();
        private readonly Dictionary<int, bool> _doorStates = new Dictionary<int, bool>();
        private SugarShack _sugarShack;
        private SugarShack_SlabBuild _slabBuild;
        private string _lastShackHash = "";
        private float _nextDoorScan;
        private float _nextPlantScan;
        private float _nextVehicleScan;
        private float _nextItemScan;
        private int _vehicleSyncCursor;
        private Vector3 _prevLocalPos;
        private float _prevPosTime;
        private float _walkHoldUntil;
        private bool _hasPrevPos;

        public Gameplay GameplayRef => _gameplay;

        public Transform GetLocalPlayerTransform()
        {
            if (_gameplay?.PlayerWalking != null) return _gameplay.PlayerWalking.transform;
            if (_gameplay?.Player != null) return _gameplay.Player.transform;
            return null;
        }

        public void Reset()
        {
            _gameplay = null;
            _cash = null;
            _eventMsg = null;
            _vehicles.Clear();
            _vehicleByKey.Clear();
            _keyByVehicle.Clear();
            _vehicleKeys.Clear();
            _remoteControlTimers.Clear();
            _secondCarSpawned = false;
            _trackedItemPos.Clear();
            _cachedItems.Clear();
            _furnDoors.Clear();
            _vehDoors.Clear();
            _vehTrunks.Clear();
            _vehHoods.Clear();
            _garageDoors.Clear();
            _switches.Clear();
            _radios.Clear();
            _fuelDoors.Clear();
            _splitters.Clear();
            _plants.Clear();
            _plantHashes.Clear();
            _doorStates.Clear();
            _sugarShack = null;
            _slabBuild = null;
            _lastShackHash = "";
            _nextLookupTime = 0f;
            _nextDoorScan = 0f;
            _nextPlantScan = 0f;
            _nextVehicleScan = 0f;
            _nextItemScan = 0f;
            _vehicleSyncCursor = 0;
        }

        public bool IsInGameplay()
        {
            try
            {
                string sceneName = SceneManager.GetActiveScene().name;
                if (string.IsNullOrEmpty(sceneName) || sceneName.IndexOf("Menu", StringComparison.OrdinalIgnoreCase) >= 0)
                    return false;

                if (_gameplay == null && Time.unscaledTime >= _nextLookupTime)
                {
                    _nextLookupTime = Time.unscaledTime + 0.5f;
                    _gameplay = UnityEngine.Object.FindObjectOfType<Gameplay>();
                }
                return _gameplay != null && _gameplay.Player != null && _gameplay.Player.gameObject.activeInHierarchy;
            }
            catch
            {
                return false;
            }
        }

        public bool IsPaused()
        {
            try { return _gameplay != null && _gameplay.Get_isGamePaused; }
            catch { return false; }
        }

        public void SetMenuControl(bool open)
        {
            try
            {
                if (_gameplay != null)
                {
                    if (open) _gameplay.PlayerControl_Disable();
                    else _gameplay.PlayerControl_Enable();
                }
                Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
                Cursor.visible = open;
            }
            catch { }
        }

        public void ShowNotice(string title, string text)
        {
            try
            {
                if (_eventMsg == null) _eventMsg = UnityEngine.Object.FindObjectOfType<UI_EventMessage>();
                _eventMsg?.Show(text, title, 4.5f, UI_EventMessage.EventIconType.Talk);
            }
            catch { }
        }

        private static bool IsAiTrafficVehicle(NWH.Vehicle v)
        {
            if (v == null || v.gameObject == null) return true;
            string n = v.gameObject.name;
            if (n.IndexOf("AI_", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("SchoolBus", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Traffic", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("MeetCar", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
            foreach (var mb in v.GetComponents<MonoBehaviour>())
            {
                if (mb != null && mb.GetType().Name.StartsWith("AI_", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public void RefreshVehiclesIfNeeded()
        {
            if (Time.unscaledTime < _nextVehicleScan && _vehicles.Count > 0) return;
            _nextVehicleScan = Time.unscaledTime + 4.0f;
            try
            {
                var found = UnityEngine.Object.FindObjectsOfType<NWH.Vehicle>()
                    .Where(v => v != null && v.gameObject != null)
                    .OrderBy(v => GetPath(v.transform), StringComparer.Ordinal)
                    .ToList();
                _vehicles.Clear();
                _vehicles.AddRange(found);
                _vehicleByKey.Clear();
                _keyByVehicle.Clear();
                _vehicleKeys.Clear();

                var counts = new Dictionary<string, int>(StringComparer.Ordinal);
                foreach (var v in found)
                {
                    string baseName = v.gameObject.name;
                    counts.TryGetValue(baseName, out int c);
                    counts[baseName] = c + 1;
                    string key = $"{baseName}#{c}";
                    _vehicleByKey[key] = v;
                    _keyByVehicle[v] = key;
                    _vehicleKeys.Add(key);
                }
            }
            catch { }
        }

        public void ReadLocalPlayer(
            bool localSleeping,
            out Vector3 pos, out float yaw, out float pitch,
            out bool crouch, out bool running, out int vehicleIdx, out string holding,
            out byte pose, out byte holdMode)
        {
            pos = Vector3.zero;
            yaw = 0f;
            pitch = 0f;
            crouch = false;
            running = false;
            vehicleIdx = -1;
            holding = "";
            pose = (byte)PlayerPoseMode.Idle;
            holdMode = 0;

            try
            {
                if (_gameplay == null) return;
                if (_gameplay.PlayerWalking != null && _gameplay.PlayerWalking.gameObject.activeInHierarchy)
                {
                    pos = _gameplay.PlayerWalking.transform.position;
                    yaw = _gameplay.PlayerWalking.transform.eulerAngles.y;
                    crouch = _gameplay.PlayerWalking.Get_IsCrouch;
                }
                else if (_gameplay.Player != null)
                {
                    pos = _gameplay.Player.transform.position;
                }

                if (Camera.main != null)
                {
                    yaw = Camera.main.transform.eulerAngles.y;
                    float x = Camera.main.transform.eulerAngles.x;
                    if (x > 180f) x -= 360f;
                    pitch = x;
                }

                if (_gameplay.Player != null && _gameplay.Player.Get_HoldingItem != null)
                {
                    var item = _gameplay.Player.Get_HoldingItem;
                    holding = item.PrefabName ?? item.name;
                    holdMode = ClassifyHoldingMode(item);
                }

                var curVeh = _gameplay.Get_CurrentVehicleController;
                if (curVeh != null)
                {
                    RefreshVehiclesIfNeeded();
                    vehicleIdx = _vehicles.IndexOf(curVeh);
                }

                float speed = 0f;
                float now = Time.unscaledTime;
                if (_hasPrevPos && now - _prevPosTime > 0.02f)
                {
                    Vector3 delta = pos - _prevLocalPos;
                    delta.y = 0f;
                    if (delta.magnitude > 0.008f)
                        speed = delta.magnitude / (now - _prevPosTime);
                }
                _prevLocalPos = pos;
                _prevPosTime = now;
                _hasPrevPos = true;

                if (speed > 0.22f)
                    _walkHoldUntil = now + 0.18f;

                var pState = _gameplay.Get_PlayerState;
                if (localSleeping || pState == PlayerState.InCreeper)
                {
                    pose = (byte)PlayerPoseMode.Lying;
                }
                else if (pState == PlayerState.InVehicle_Driver || vehicleIdx >= 0)
                {
                    pose = (byte)PlayerPoseMode.Driving;
                }
                else if (pState == PlayerState.InVehicle_Passenger || pState == PlayerState.InFurnitureChair || crouch)
                {
                    pose = (byte)PlayerPoseMode.Sitting;
                }
                else if (speed > 0.22f || now < _walkHoldUntil)
                {
                    pose = (byte)PlayerPoseMode.Walking;
                    running = speed > 4.2f;
                }
                else
                {
                    pose = (byte)PlayerPoseMode.Idle;
                }
            }
            catch { }
        }

        private static byte ClassifyHoldingMode(MonoBehaviour item)
        {
            try
            {
                var col = item.GetComponentInChildren<Collider>();
                if (col != null)
                    return col.bounds.size.magnitude > 0.65f ? (byte)2 : (byte)1;

                var rend = item.GetComponentInChildren<Renderer>();
                if (rend != null)
                    return rend.bounds.size.magnitude > 0.65f ? (byte)2 : (byte)1;
            }
            catch { }
            return 1;
        }

        public int GetLocalVehicleIndex()
        {
            try
            {
                var cur = _gameplay?.Get_CurrentVehicleController;
                if (cur == null) return -1;
                RefreshVehiclesIfNeeded();
                return _vehicles.IndexOf(cur);
            }
            catch { return -1; }
        }

        public bool TryReadVehicle(int idx, out string vehKey, out Vector3 pos, out Quaternion rot, out Vector3 vel, out bool engine, out float steer)
        {
            vehKey = ""; pos = Vector3.zero; rot = Quaternion.identity; vel = Vector3.zero; engine = false; steer = 0f;
            if (idx < 0 || idx >= _vehicles.Count) return false;
            var v = _vehicles[idx];
            if (v == null || !_keyByVehicle.TryGetValue(v, out vehKey)) return false;
            pos = v.transform.position;
            rot = v.transform.rotation;
            var rb = v.GetComponent<Rigidbody>();
            if (rb != null) vel = rb.velocity;
            if (v is VehicleController vc)
            {
                engine = vc.isEngineRunning;
                steer = vc.steering != null ? vc.steering.Angle : 0f;
            }
            return true;
        }

        public void ApplyRemoteVehicle(RemoteVehicleState st)
        {
            if (string.IsNullOrEmpty(st.VehicleKey)) return;
            RefreshVehiclesIfNeeded();
            if (!_vehicleByKey.TryGetValue(st.VehicleKey, out var v) || v == null) return;

            // Не перезаписываем машину, если мы сами сейчас в ней сидим за рулём
            if (_gameplay != null && _gameplay.Get_CurrentVehicleController == v)
                return;

            _remoteControlTimers[st.VehicleKey] = Time.unscaledTime;
            v.transform.position = Vector3.Lerp(v.transform.position, st.Pos, 0.45f);
            v.transform.rotation = Quaternion.Slerp(v.transform.rotation, st.Rot, 0.45f);
            var rb = v.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.velocity = st.Vel;
                rb.angularVelocity = Vector3.zero;
            }
        }

        public int GetCash()
        {
            try
            {
                if (_cash == null) _cash = UnityEngine.Object.FindObjectOfType<Cash_Manager>();
                return _cash != null ? _cash.GetCash : 0;
            }
            catch { return 0; }
        }

        public void AddCash(int amount)
        {
            try
            {
                if (_cash == null) _cash = UnityEngine.Object.FindObjectOfType<Cash_Manager>();
                if (_cash != null && amount > 0) _cash.Event_Received(amount);
            }
            catch { }
        }

        public bool SpendCash(int amount)
        {
            try
            {
                if (_cash == null) _cash = UnityEngine.Object.FindObjectOfType<Cash_Manager>();
                if (_cash == null || !_cash.isCanAfford(amount)) return false;
                _cash.Event_Spent(amount, true);
                return true;
            }
            catch { return false; }
        }

        public void SyncCashToTarget(int targetCash)
        {
            int cur = GetCash();
            int diff = targetCash - cur;
            if (Mathf.Abs(diff) < 1) return;
            if (diff > 0) AddCash(diff);
            else SpendCash(-diff);
        }

        public void GetTime(out int hour, out int minute)
        {
            hour = 12; minute = 0;
            try
            {
                if (UniStorm.UniStormSystem.Instance != null)
                {
                    hour = UniStorm.UniStormSystem.Instance.Hour;
                    minute = UniStorm.UniStormSystem.Instance.Minute;
                }
            }
            catch { }
        }

        public void SetTime(int hour, int minute)
        {
            try
            {
                if (UniStorm.UniStormSystem.Instance != null)
                {
                    UniStorm.UniStormSystem.Instance.Hour = hour;
                    UniStorm.UniStormSystem.Instance.Minute = minute;
                }
            }
            catch { }
        }

        public void GetWorldDayAndWeather(out int day, out int weatherIdx)
        {
            day = 1;
            weatherIdx = -1;
            try
            {
                var us = UniStorm.UniStormSystem.Instance;
                if (us != null)
                {
                    day = us.Day;
                    if (us.AllWeatherTypes != null && us.CurrentWeatherType != null)
                        weatherIdx = us.AllWeatherTypes.IndexOf(us.CurrentWeatherType);
                }
            }
            catch { }
        }

        public void SetWorldDayAndWeather(int day, int weatherIdx)
        {
            try
            {
                var us = UniStorm.UniStormSystem.Instance;
                if (us == null) return;
                us.Day = day;
                if (weatherIdx >= 0 && us.AllWeatherTypes != null && weatherIdx < us.AllWeatherTypes.Count)
                {
                    var wt = us.AllWeatherTypes[weatherIdx];
                    if (wt != null && us.CurrentWeatherType != wt)
                        us.CurrentWeatherType = wt;
                }
            }
            catch { }
        }

        public void SyncRoundRobinVehicle(ICoopTransport net, int localVehIdx)
        {
            RefreshVehiclesIfNeeded();
            if (_vehicles.Count == 0) return;
            _vehicleSyncCursor = (_vehicleSyncCursor + 1) % _vehicles.Count;
            int idx = _vehicleSyncCursor;
            if (idx == localVehIdx) return;
            var v = _vehicles[idx];
            if (IsAiTrafficVehicle(v)) return;
            if (!_keyByVehicle.TryGetValue(v, out string key)) return;
            if (_remoteControlTimers.TryGetValue(key, out float t) && Time.unscaledTime - t < 3.0f) return;

            if (TryReadVehicle(idx, out string vk, out var pos, out var rot, out var vel, out bool eng, out float steer))
                net.SendVehicleState(vk, pos, rot, vel, eng, steer);
        }

        public bool SpawnSecondProjectCarWithParts()
        {
            if (_secondCarSpawned) return false;
            try
            {
                RefreshVehiclesIfNeeded();
                NWH.Vehicle konig = null;
                var seat = UnityEngine.Object.FindObjectOfType<Konig_Seat>();
                if (seat != null)
                    konig = seat.GetComponentInParent<NWH.Vehicle>();
                if (konig == null)
                    konig = _vehicles.FirstOrDefault(v => v != null && v.gameObject.name.IndexOf("Konig", StringComparison.OrdinalIgnoreCase) >= 0);
                if (konig == null) return false;

                Vector3 carPos = konig.transform.position + konig.transform.right * 3.8f + Vector3.up * 0.25f;
                var carClone = UnityEngine.Object.Instantiate(konig.gameObject, carPos, konig.transform.rotation);
                carClone.name = konig.gameObject.name;

                // Спавним красивую гаражную тумбочку-стеллаж из Blender рядом с 2-й машиной
                Vector3 cabProbe = konig.transform.position + konig.transform.right * 6.8f + Vector3.up * 1.5f;
                Vector3 cabPos = konig.transform.position + konig.transform.right * 6.8f;
                if (Physics.Raycast(cabProbe, Vector3.down, out RaycastHit cabHit, 5.0f, ~0, QueryTriggerInteraction.Ignore))
                    cabPos = cabHit.point + Vector3.up * 0.01f;

                var cabGo = BuildPartsCabinetObject(cabPos, konig.transform.rotation);

                // Собираем все неприкрученные детали проектной машины вокруг дома/гаража
                var looseParts = UnityEngine.Object.FindObjectsOfType<InteractableItems>()
                    .Where(it => it != null && it.gameObject.activeInHierarchy && it.GetComponentInParent<NWH.Vehicle>() == null)
                    .ToList();

                Vector3 kPos = konig.transform.position;
                var clonedParts = new List<(GameObject go, float size)>();
                foreach (var item in looseParts)
                {
                    if ((item.transform.position - kPos).sqrMagnitude > 2025f) continue; // 45м
                    bool isCarPart = false;
                    foreach (var mb in item.GetComponents<MonoBehaviour>())
                    {
                        if (mb != null && mb.GetType().Name.StartsWith("Part_", StringComparison.OrdinalIgnoreCase))
                        {
                            isCarPart = true;
                            break;
                        }
                    }
                    if (!isCarPart) continue;
                    try
                    {
                        var pClone = UnityEngine.Object.Instantiate(item.gameObject, cabPos + Vector3.up * 2.0f, cabGo.transform.rotation);
                        pClone.name = item.gameObject.name;
                        float sz = 0.35f;
                        var col = pClone.GetComponentInChildren<Collider>();
                        if (col != null) sz = col.bounds.size.magnitude;
                        clonedParts.Add((pClone, sz));
                    }
                    catch { }
                }

                // Красиво раскладываем детали: мелкие и средние — на 3 полки тумбочки, крупные — аккуратным рядом у верстака
                clonedParts.Sort((a, b) => a.size.CompareTo(b.size));
                float[] shelfY = new float[] { 0.24f, 0.68f, 1.12f, 1.56f };
                int shelfSlot = 0;
                int bigIdx = 0;
                foreach (var entry in clonedParts)
                {
                    var pGo = entry.go;
                    Vector3 targetWorld;
                    if (entry.size <= 0.78f && shelfSlot < 36)
                    {
                        int tier = (shelfSlot / 9) % shelfY.Length;
                        int colIdx = shelfSlot % 9;
                        float lx = -1.05f + colIdx * 0.26f;
                        float lz = ((shelfSlot / 9) % 2 == 0) ? 0.14f : -0.14f;
                        targetWorld = cabGo.transform.TransformPoint(new Vector3(lx, shelfY[tier], lz));
                        shelfSlot++;
                    }
                    else
                    {
                        float lx = -1.2f + (bigIdx % 6) * 0.62f;
                        float lz = 0.85f + (bigIdx / 6) * 0.65f;
                        targetWorld = cabGo.transform.TransformPoint(new Vector3(lx, 0.28f, lz));
                        bigIdx++;
                    }

                    pGo.transform.position = targetWorld;
                    pGo.transform.rotation = cabGo.transform.rotation;
                    var rb = pGo.GetComponent<Rigidbody>();
                    if (rb != null)
                    {
                        rb.velocity = Vector3.zero;
                        rb.angularVelocity = Vector3.zero;
                    }
                }

                _secondCarSpawned = true;
                _nextVehicleScan = 0f;
                _nextItemScan = 0f;
                _nextDoorScan = 0f;
                RefreshVehiclesIfNeeded();
                RefreshItemsIfNeeded();
                RefreshDoorsIfNeeded();
                ShowNotice("Кооператив", $"Создана 2-я машина и тумбочка с {clonedParts.Count} деталями!");
                return true;
            }
            catch (Exception ex)
            {
                Plugin.Log?.LogWarning("SpawnSecondProjectCarWithParts error: " + ex.Message);
                return false;
            }
        }

        private static GameObject BuildPartsCabinetObject(Vector3 pos, Quaternion rot)
        {
            var go = new GameObject("MonBazouCoop_PartsCabinet");
            go.transform.position = pos;
            go.transform.rotation = rot;

            Mesh mesh = null;
            try { mesh = ObjAssetLoader.LoadObj("parts_cabinet.obj"); } catch { }
            if (mesh != null)
            {
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = ObjAssetLoader.LoadTextureMaterial("parts_cabinet.png", new Color(0.62f, 0.12f, 0.10f));
            }

            // Коллайдеры для 4 полок и задней стенки, чтобы детали не проваливались
            foreach (float sy in new float[] { 0.14f, 0.58f, 1.02f, 1.44f })
            {
                var shelf = new GameObject("ShelfCollider");
                shelf.transform.SetParent(go.transform, false);
                shelf.transform.localPosition = new Vector3(0f, sy, 0f);
                var bc = shelf.AddComponent<BoxCollider>();
                bc.size = new Vector3(2.74f, 0.05f, 0.80f);
            }
            var back = new GameObject("BackCollider");
            back.transform.SetParent(go.transform, false);
            back.transform.localPosition = new Vector3(0f, 0.90f, -0.40f);
            var bbc = back.AddComponent<BoxCollider>();
            bbc.size = new Vector3(2.74f, 1.65f, 0.04f);

            return go;
        }

        private void RefreshItemsIfNeeded()
        {
            if (Time.unscaledTime < _nextItemScan && _cachedItems.Count > 0) return;
            _nextItemScan = Time.unscaledTime + 3.0f;
            try
            {
                _cachedItems.Clear();
                _cachedItems.AddRange(UnityEngine.Object.FindObjectsOfType<InteractableItems>());
            }
            catch { }
        }

        public void ScanAndSyncMovedItems(ICoopTransport net)
        {
            var pTr = GetLocalPlayerTransform();
            if (pTr == null) return;
            RefreshItemsIfNeeded();
            Vector3 pPos = pTr.position;
            InteractableItems held = _gameplay?.Player?.Get_HoldingItem;

            int sent = 0;
            foreach (var it in _cachedItems)
            {
                if (it == null || it == held || !it.gameObject.activeInHierarchy) continue;
                Vector3 ip = it.transform.position;
                if ((ip - pPos).sqrMagnitude > 324f) continue; // 18m

                int id = it.GetInstanceID();
                if (_trackedItemPos.TryGetValue(id, out Vector3 prev))
                {
                    if ((ip - prev).sqrMagnitude > 0.02f) // > 0.14m
                    {
                        _trackedItemPos[id] = ip;
                        string pname = it.PrefabName ?? it.name;
                        net.SendItemSync(pname, prev, ip, it.transform.rotation);
                        if (++sent >= 4) break;
                    }
                }
                else
                {
                    _trackedItemPos[id] = ip;
                }
            }
        }

        public void ApplyRemoteItem(RemoteItemSync st)
        {
            RefreshItemsIfNeeded();
            InteractableItems held = _gameplay?.Player?.Get_HoldingItem;
            InteractableItems best = null;
            float bestDistSq = 64f; // max 8m from hint

            foreach (var it in _cachedItems)
            {
                if (it == null || it == held || !it.gameObject.activeInHierarchy) continue;
                string pname = it.PrefabName ?? it.name;
                if (!string.Equals(pname, st.PrefabName, StringComparison.Ordinal)) continue;

                float dSq = (it.transform.position - st.PrevPosHint).sqrMagnitude;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = it;
                }
            }

            if (best != null)
            {
                best.transform.position = Vector3.Lerp(best.transform.position, st.Pos, 0.7f);
                best.transform.rotation = Quaternion.Slerp(best.transform.rotation, st.Rot, 0.7f);
                var rb = best.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.velocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                _trackedItemPos[best.GetInstanceID()] = best.transform.position;
            }
        }

        private static string GetPath(Transform t)
        {
            if (t == null) return "";
            var sb = new System.Text.StringBuilder(t.name);
            var p = t.parent;
            while (p != null)
            {
                sb.Insert(0, p.name + "/");
                p = p.parent;
            }
            return sb.ToString();
        }

        private void RefreshDoorsIfNeeded()
        {
            if (Time.unscaledTime < _nextDoorScan && (_furnDoors.Count > 0 || _vehDoors.Count > 0)) return;
            _nextDoorScan = Time.unscaledTime + 4.0f;
            try
            {
                _furnDoors.Clear();
                _furnDoors.AddRange(UnityEngine.Object.FindObjectsOfType<Furniture_Door>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _vehDoors.Clear();
                _vehDoors.AddRange(UnityEngine.Object.FindObjectsOfType<Vehicle_Door>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _vehTrunks.Clear();
                _vehTrunks.AddRange(UnityEngine.Object.FindObjectsOfType<Vehicle_Trunk>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _vehHoods.Clear();
                _vehHoods.AddRange(UnityEngine.Object.FindObjectsOfType<Vehicle_Hood>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _garageDoors.Clear();
                _garageDoors.AddRange(UnityEngine.Object.FindObjectsOfType<EntreposageGarage_Door>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _switches.Clear();
                _switches.AddRange(UnityEngine.Object.FindObjectsOfType<Furniture_SwitchButton>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _radios.Clear();
                _radios.AddRange(UnityEngine.Object.FindObjectsOfType<Furniture_Radio>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _fuelDoors.Clear();
                _fuelDoors.AddRange(UnityEngine.Object.FindObjectsOfType<Part_FuelDoor>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
                _splitters.Clear();
                _splitters.AddRange(UnityEngine.Object.FindObjectsOfType<WoodSplitter>().Where(d => d != null).OrderBy(d => GetPath(d.transform), StringComparer.Ordinal));
            }
            catch { }
        }

        private static bool ReadBoolField(object obj, string fieldName)
        {
            if (obj == null) return false;
            var f = obj.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return f != null && f.FieldType == typeof(bool) && (bool)f.GetValue(obj);
        }

        public void ScanAndSyncDoors(ICoopTransport net)
        {
            RefreshDoorsIfNeeded();
            SyncDoorList(net, 0, _furnDoors, d => d.Get_IsOpen);
            SyncDoorList(net, 1, _vehDoors, d => d.Get_IsOpen);
            SyncDoorList(net, 2, _vehTrunks, d => d.Get_IsOpen);
            SyncDoorList(net, 3, _vehHoods, d => d.Get_IsOpen);
            SyncDoorList(net, 4, _garageDoors, d => d.Get_IsDoorOpen);
            SyncDoorList(net, 5, _switches, s => ReadBoolField(s, "isOn"));
            SyncDoorList(net, 6, _radios, r => ReadBoolField(r, "isOn"));
            SyncDoorList(net, 7, _fuelDoors, f => ReadBoolField(f, "isOpen"));
            SyncDoorList(net, 8, _splitters, w => ReadBoolField(w, "isEngineRunning"));
        }

        private void SyncDoorList<T>(ICoopTransport net, byte kind, List<T> list, Func<T, bool> isOpenFn) where T : UnityEngine.Object
        {
            for (int i = 0; i < list.Count; i++)
            {
                var item = list[i];
                if (item == null) continue;
                bool cur = false;
                try { cur = isOpenFn(item); } catch { continue; }
                int key = (kind << 20) | i;
                if (_doorStates.TryGetValue(key, out bool prev))
                {
                    if (prev != cur)
                    {
                        _doorStates[key] = cur;
                        net.SendDoorState(kind, i, cur);
                    }
                }
                else
                {
                    _doorStates[key] = cur;
                }
            }
        }

        public void ApplyRemoteDoor(RemoteDoorState st)
        {
            RefreshDoorsIfNeeded();
            int key = (st.Kind << 20) | st.Index;
            _doorStates[key] = st.IsOpen;
            try
            {
                if (st.Kind == 0 && st.Index >= 0 && st.Index < _furnDoors.Count)
                {
                    var d = _furnDoors[st.Index];
                    if (d != null && d.Get_IsOpen != st.IsOpen)
                        d.ToggleDoor();
                }
                else if (st.Kind == 1 && st.Index >= 0 && st.Index < _vehDoors.Count)
                {
                    var d = _vehDoors[st.Index];
                    if (d != null && d.Get_IsOpen != st.IsOpen)
                        d.ToggleDoor();
                }
                else if (st.Kind == 2 && st.Index >= 0 && st.Index < _vehTrunks.Count)
                {
                    var tr = _vehTrunks[st.Index];
                    if (tr != null && tr.Get_IsOpen != st.IsOpen)
                    {
                        if (!st.IsOpen) tr.CloseTrunk();
                        else tr.Release();
                    }
                }
                else if (st.Kind == 3 && st.Index >= 0 && st.Index < _vehHoods.Count)
                {
                    var h = _vehHoods[st.Index];
                    if (h != null && h.Get_IsOpen != st.IsOpen)
                    {
                        if (st.IsOpen) h.Open();
                        else h.Close();
                    }
                }
                else if (st.Kind == 4 && st.Index >= 0 && st.Index < _garageDoors.Count)
                {
                    var g = _garageDoors[st.Index];
                    if (g != null && g.Get_IsDoorOpen != st.IsOpen)
                    {
                        if (st.IsOpen) g.Door_Open();
                        else g.Door_Close();
                    }
                }
                else if (st.Kind == 5 && st.Index >= 0 && st.Index < _switches.Count)
                {
                    var s = _switches[st.Index];
                    if (s != null && ReadBoolField(s, "isOn") != st.IsOpen)
                        s.MouseDown();
                }
                else if (st.Kind == 6 && st.Index >= 0 && st.Index < _radios.Count)
                {
                    var r = _radios[st.Index];
                    if (r != null && ReadBoolField(r, "isOn") != st.IsOpen)
                        r.Button_Power();
                }
                else if (st.Kind == 7 && st.Index >= 0 && st.Index < _fuelDoors.Count)
                {
                    var f = _fuelDoors[st.Index];
                    if (f != null && ReadBoolField(f, "isOpen") != st.IsOpen)
                        f.MouseDown();
                }
                else if (st.Kind == 8 && st.Index >= 0 && st.Index < _splitters.Count)
                {
                    var w = _splitters[st.Index];
                    if (w != null && ReadBoolField(w, "isEngineRunning") != st.IsOpen)
                    {
                        if (st.IsOpen) w.StartEngine();
                        else w.KillSwitchOn();
                    }
                }
            }
            catch { }
        }

        private void RefreshPlantsIfNeeded()
        {
            if (Time.unscaledTime < _nextPlantScan && _plants.Count > 0) return;
            _nextPlantScan = Time.unscaledTime + 5.0f;
            try
            {
                _plants.Clear();
                _plants.AddRange(UnityEngine.Object.FindObjectsOfType<Garden_DirtPatch>().Where(p => p != null).OrderBy(p => GetPath(p.transform), StringComparer.Ordinal));
                if (_sugarShack == null) _sugarShack = UnityEngine.Object.FindObjectOfType<SugarShack>();
                if (_slabBuild == null) _slabBuild = UnityEngine.Object.FindObjectOfType<SugarShack_SlabBuild>();
            }
            catch { }
        }

        private static float ReadFloatField(object obj, string fieldName)
        {
            if (obj == null) return 0f;
            var f = obj.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            return f != null && f.FieldType == typeof(float) ? (float)f.GetValue(obj) : 0f;
        }

        private static void WriteField(object obj, string fieldName, object val)
        {
            if (obj == null) return;
            var f = obj.GetType().GetField(fieldName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (f != null) f.SetValue(obj, val);
        }

        public void ScanAndSyncPlants(ICoopTransport net)
        {
            RefreshPlantsIfNeeded();
            for (int i = 0; i < _plants.Count; i++)
            {
                var p = _plants[i];
                if (p == null) continue;
                int seeds = p.Get_IntSeedsType;
                int water = p.Get_WateredTick;
                bool inf = p.Get_isInfested;
                bool fert = p.Get_isFertilized;
                float grow = p.Get_GrowPercent;
                bool ready = p.Get_AlreadyFullyGrown || ReadBoolField(p, "ReadyToHarvest");

                string h = $"{seeds}|{water}|{inf}|{fert}|{Mathf.RoundToInt(grow * 100)}|{ready}";
                if (_plantHashes.TryGetValue(i, out string prev))
                {
                    if (prev != h)
                    {
                        _plantHashes[i] = h;
                        net.SendPlantSync(new RemotePlantState
                        {
                            Index = i,
                            SeedsType = seeds,
                            WateredTick = water,
                            IsInfested = inf,
                            IsFertilized = fert,
                            GrowPercent = grow,
                            ReadyToHarvest = ready
                        });
                    }
                }
                else
                {
                    _plantHashes[i] = h;
                }
            }
        }

        public void ApplyRemotePlant(RemotePlantState st)
        {
            RefreshPlantsIfNeeded();
            if (st.Index < 0 || st.Index >= _plants.Count) return;
            var p = _plants[st.Index];
            if (p == null) return;

            _plantHashes[st.Index] = $"{st.SeedsType}|{st.WateredTick}|{st.IsInfested}|{st.IsFertilized}|{Mathf.RoundToInt(st.GrowPercent * 100)}|{st.ReadyToHarvest}";
            try
            {
                if (st.SeedsType <= 0 && p.Get_IntSeedsType > 0)
                {
                    p.RemovePlantFromShovel();
                    return;
                }

                var data = new GardenData_Patch(p)
                {
                    SeedsType = st.SeedsType,
                    IsWatered = st.WateredTick > 0,
                    WateredTick = st.WateredTick,
                    IsInfested = st.IsInfested,
                    IsFertilized = st.IsFertilized,
                    GrowPercent = st.GrowPercent,
                    AlreadyFullyGrown = st.ReadyToHarvest || st.GrowPercent >= 1f
                };
                p.LoadSystem(data);
            }
            catch { }
        }

        public void ScanAndSyncSugarShack(ICoopTransport net)
        {
            RefreshPlantsIfNeeded();
            if (_sugarShack == null && _slabBuild == null) return;

            var st = new RemoteSugarShackState
            {
                SlabAmountOnPalette = _slabBuild != null ? _slabBuild.GetAmountOnPalette : 0,
                SlabBuilt = _slabBuild != null && ReadBoolField(_slabBuild, "isBuildCoroutineStarted"),
                WaterTank = _sugarShack != null ? _sugarShack.Get_WaterLevel_Tank : 0,
                WaterEvap = _sugarShack != null ? _sugarShack.Get_WaterLevel_Evaporator : 0,
                SyrupLevel = _sugarShack != null ? _sugarShack.Get_SyrupLevel : 0,
                FirePower = _sugarShack != null ? ReadFloatField(_sugarShack, "FirePower") : 0f,
                WaterTemp = _sugarShack != null ? ReadFloatField(_sugarShack, "WaterTempInEvap") : 0f,
                ValveTankToEvap = _sugarShack != null && _sugarShack.Get_Valve_TankToEvap,
                ValveSyrupToBarril = _sugarShack != null && ReadBoolField(_sugarShack, "Valve_SyrupToBarril"),
                AutoHeater = _sugarShack != null && _sugarShack.Get_isAutoElectricHeaterOn,
                OutsidePump = _sugarShack != null && _sugarShack.Get_isOutsidePumpOn,
                LidsAmount = _sugarShack != null ? _sugarShack.Get_CrimpingMachine_LidsAmount : 0
            };

            string h = $"{st.SlabAmountOnPalette}|{st.SlabBuilt}|{st.WaterTank}|{st.WaterEvap}|{st.SyrupLevel}|{Mathf.RoundToInt(st.FirePower)}|{Mathf.RoundToInt(st.WaterTemp)}|{st.ValveTankToEvap}|{st.ValveSyrupToBarril}|{st.AutoHeater}|{st.OutsidePump}|{st.LidsAmount}";
            if (!string.IsNullOrEmpty(_lastShackHash) && _lastShackHash != h)
            {
                _lastShackHash = h;
                net.SendSugarShackSync(st);
            }
            else if (string.IsNullOrEmpty(_lastShackHash))
            {
                _lastShackHash = h;
            }
        }

        public void ApplyRemoteSugarShack(RemoteSugarShackState st)
        {
            RefreshPlantsIfNeeded();
            _lastShackHash = $"{st.SlabAmountOnPalette}|{st.SlabBuilt}|{st.WaterTank}|{st.WaterEvap}|{st.SyrupLevel}|{Mathf.RoundToInt(st.FirePower)}|{Mathf.RoundToInt(st.WaterTemp)}|{st.ValveTankToEvap}|{st.ValveSyrupToBarril}|{st.AutoHeater}|{st.OutsidePump}|{st.LidsAmount}";
            try
            {
                if (_slabBuild != null)
                {
                    if (st.SlabBuilt && !ReadBoolField(_slabBuild, "isBuildCoroutineStarted"))
                        _slabBuild.LoadAndShackIsAlreadyBuilt();
                    else if (st.SlabAmountOnPalette > _slabBuild.GetAmountOnPalette)
                        _slabBuild.Load_SpawnLogs(st.SlabAmountOnPalette);
                }

                if (_sugarShack != null)
                {
                    _sugarShack.Get_WaterLevel_Tank = st.WaterTank;
                    _sugarShack.Get_WaterLevel_Evaporator = st.WaterEvap;
                    _sugarShack.Get_SyrupLevel = st.SyrupLevel;
                    WriteField(_sugarShack, "FirePower", st.FirePower);
                    WriteField(_sugarShack, "WaterTempInEvap", st.WaterTemp);
                    _sugarShack.Get_Valve_TankToEvap = st.ValveTankToEvap;
                    WriteField(_sugarShack, "Valve_SyrupToBarril", st.ValveSyrupToBarril);
                    _sugarShack.Get_isAutoElectricHeaterOn = st.AutoHeater;
                    _sugarShack.Get_isOutsidePumpOn = st.OutsidePump;
                    _sugarShack.Get_CrimpingMachine_LidsAmount = st.LidsAmount;
                    _sugarShack.UpdateFluidLevel();
                }
            }
            catch { }
        }

        public bool CanLocalSleep(out string reason)
        {
            reason = "";
            try
            {
                var bn = UnityEngine.Object.FindObjectOfType<BasicNeeds_Manager>();
                if (bn != null)
                {
                    var edField = typeof(BasicNeeds_Manager).GetField("EnergyDrinkInBlood",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                    int energyDrink = edField != null ? (int)edField.GetValue(bn) : 0;
                    if (energyDrink > 0)
                    {
                        reason = "Нельзя спать: в крови ещё действует кофе / энергетик!";
                        return false;
                    }
                    if (bn.GetEnergy > 0.85f)
                    {
                        reason = "Ты ещё не устал, чтобы ложиться спать!";
                        return false;
                    }
                }
            }
            catch { }
            return true;
        }

        public void PerformDynamicSleepHost(out int sleptHours, out int wakeHour, out int wakeMinute)
        {
            GetTime(out int curH, out int curM);
            float energy = 0.2f;
            try
            {
                var bn = UnityEngine.Object.FindObjectOfType<BasicNeeds_Manager>();
                if (bn != null)
                {
                    energy = bn.GetEnergy;
                    bn.Fill_Sleep(true, false, false);
                }
            }
            catch { }

            sleptHours = Mathf.Clamp(Mathf.CeilToInt((1f - energy) * 8.5f), 1, 9);
            wakeHour = (curH + sleptHours) % 24;
            wakeMinute = curM;
            SetTime(wakeHour, wakeMinute);
        }

        public void PerformClientWakeUp()
        {
            try
            {
                var bn = UnityEngine.Object.FindObjectOfType<BasicNeeds_Manager>();
                if (bn != null)
                    bn.Fill_Sleep(true, false, false);
            }
            catch { }
        }

        public void TeleportTo(Vector3 pos)
        {
            try
            {
                if (_gameplay?.PlayerWalking != null)
                    _gameplay.PlayerWalking.transform.position = pos + Vector3.up * 0.5f + Vector3.forward * 1.5f;
                else if (_gameplay?.Player != null)
                    _gameplay.Player.transform.position = pos + Vector3.up * 0.5f + Vector3.forward * 1.5f;
            }
            catch { }
        }
    }
}
