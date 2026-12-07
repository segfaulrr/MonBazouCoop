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
        private readonly Dictionary<int, float> _remoteControlTimers = new Dictionary<int, float>();
        private float _nextVehicleScan;
        private Vector3 _prevLocalPos;
        private float _prevPosTime;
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
            _remoteControlTimers.Clear();
            _nextLookupTime = 0f;
            _nextVehicleScan = 0f;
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

        public void RefreshVehiclesIfNeeded()
        {
            if (Time.unscaledTime < _nextVehicleScan && _vehicles.Count > 0) return;
            _nextVehicleScan = Time.unscaledTime + 5.0f;
            try
            {
                var found = UnityEngine.Object.FindObjectsOfType<NWH.Vehicle>()
                    .Where(v => v != null && v.gameObject != null)
                    .OrderBy(v => v.gameObject.name, StringComparer.Ordinal)
                    .ToList();
                _vehicles.Clear();
                _vehicles.AddRange(found);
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
                if (_gameplay.PlayerWalking != null)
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
                    if (delta.magnitude > 0.025f)
                        speed = delta.magnitude / (now - _prevPosTime);
                }
                _prevLocalPos = pos;
                _prevPosTime = now;
                _hasPrevPos = true;

                if (localSleeping)
                {
                    pose = (byte)PlayerPoseMode.Lying;
                }
                else if (vehicleIdx >= 0)
                {
                    pose = (byte)PlayerPoseMode.Driving;
                }
                else if (crouch)
                {
                    pose = (byte)PlayerPoseMode.Sitting;
                }
                else if (speed > 0.55f)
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

        public bool TryReadVehicle(int idx, out Vector3 pos, out Quaternion rot, out Vector3 vel, out bool engine, out float steer)
        {
            pos = Vector3.zero; rot = Quaternion.identity; vel = Vector3.zero; engine = false; steer = 0f;
            if (idx < 0 || idx >= _vehicles.Count) return false;
            var v = _vehicles[idx];
            if (v == null) return false;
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
            RefreshVehiclesIfNeeded();
            if (st.Index < 0 || st.Index >= _vehicles.Count) return;
            var v = _vehicles[st.Index];
            if (v == null) return;

            // Не перезаписываем машину, если мы сами сейчас в ней сидим за рулём
            if (_gameplay != null && _gameplay.Get_CurrentVehicleController == v)
                return;

            _remoteControlTimers[st.Index] = Time.unscaledTime;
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
