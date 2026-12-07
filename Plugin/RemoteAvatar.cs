using System;
using UnityEngine;

namespace MonBazouCoop
{
    public class RemoteAvatar
    {
        public GameObject Root { get; private set; }
        private Transform _headPivot;
        private Transform _bodyPivot;
        private Transform _clonedVisual;
        private TextMesh _nameTag;
        private AvatarPoseAndIK _poseController;
        private GameObject _heldProp;
        private Transform _rightHandBone;

        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _targetCrouch;
        private PlayerPoseMode _targetPose = PlayerPoseMode.Idle;
        private PlayerPoseMode _prevPose = PlayerPoseMode.Idle;
        private float _lockedSitYaw;
        private byte _targetHoldMode;
        private string _lastDisplay = "";

        public void EnsureCreated()
        {
            if (Root != null) return;

            Root = new GameObject("MonBazouCoop_RemotePlayer");
            _bodyPivot = new GameObject("BodyPivot").transform;
            _bodyPivot.SetParent(Root.transform, false);

            bool clonedActor = TryCloneGameActor(_bodyPivot);
            if (!clonedActor)
                BuildStylizedCharacter(_bodyPivot);

            BuildHeldProp();

            // Ник над головой
            var tagGo = new GameObject("NameTag");
            tagGo.transform.SetParent(Root.transform, false);
            tagGo.transform.localPosition = new Vector3(0f, 2.08f, 0f);
            _nameTag = tagGo.AddComponent<TextMesh>();
            _nameTag.characterSize = 0.032f;
            _nameTag.fontSize = 32;
            _nameTag.anchor = TextAnchor.MiddleCenter;
            _nameTag.alignment = TextAlignment.Center;
            _nameTag.color = new Color(0.45f, 0.95f, 1.0f);
            tagGo.AddComponent<BillboardTag>();
        }

        private bool TryCloneGameActor(Transform parent)
        {
            try
            {
                var actors = UnityEngine.Object.FindObjectsOfType<Actor>();
                Actor best = null;
                foreach (var act in actors)
                {
                    if (act == null || act.gameObject == null) continue;
                    if (act.GetComponentInChildren<SkinnedMeshRenderer>(true) == null) continue;
                    var a = act.GetComponentInChildren<Animator>(true);
                    if (a == null) continue;
                    best = act;
                    if (a.enabled && !a.GetBool("isSitting") && !a.GetBool("isDriving") && !a.GetBool("isWalking"))
                        break;
                }

                if (best != null)
                {
                    var clone = UnityEngine.Object.Instantiate(best.gameObject, parent, false);
                    clone.name = "ClonedActorVisual";
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;
                    _clonedVisual = clone.transform;

                    // Удаляем всю логику AI/NavMesh/коллайдеры/аудио, оставляем только визуал и Animator
                    foreach (var c in clone.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                    foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.Destroy(rb);
                    foreach (var au in clone.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.Destroy(au);
                    foreach (var beh in clone.GetComponentsInChildren<Behaviour>(true))
                    {
                        if (beh is Animator) continue;
                        if (beh is MonoBehaviour || beh.GetType().Name.IndexOf("NavMesh", StringComparison.OrdinalIgnoreCase) >= 0)
                            UnityEngine.Object.Destroy(beh);
                    }

                    var anim = clone.GetComponentInChildren<Animator>(true);
                    if (anim != null)
                    {
                        anim.enabled = true;
                        anim.applyRootMotion = false;
                        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                        if (anim.isHuman)
                            _rightHandBone = anim.GetBoneTransform(HumanBodyBones.RightHand);
                        _poseController = anim.gameObject.AddComponent<AvatarPoseAndIK>();
                        _poseController.Init(anim, Root.transform, _bodyPivot);
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void BuildStylizedCharacter(Transform parent)
        {
            var jeans = new Color(0.18f, 0.28f, 0.48f);
            var shirt = new Color(0.75f, 0.22f, 0.18f);
            var skin = new Color(0.90f, 0.72f, 0.56f);
            var cap = new Color(0.15f, 0.15f, 0.18f);

            MakePart(parent, PrimitiveType.Cube, new Vector3(-0.11f, 0.42f, 0f), new Vector3(0.18f, 0.84f, 0.18f), jeans);
            MakePart(parent, PrimitiveType.Cube, new Vector3(0.11f, 0.42f, 0f), new Vector3(0.18f, 0.84f, 0.18f), jeans);
            MakePart(parent, PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.46f, 0.62f, 0.24f), shirt);
            MakePart(parent, PrimitiveType.Cube, new Vector3(-0.32f, 1.12f, 0f), new Vector3(0.14f, 0.58f, 0.16f), shirt);
            MakePart(parent, PrimitiveType.Cube, new Vector3(0.32f, 1.12f, 0f), new Vector3(0.14f, 0.58f, 0.16f), shirt);

            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(parent, false);
            _headPivot.localPosition = new Vector3(0f, 1.56f, 0f);
            MakePart(_headPivot, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.30f, 0.30f, 0.30f), skin);
            MakePart(_headPivot, PrimitiveType.Cube, new Vector3(0f, 0.29f, 0.04f), new Vector3(0.32f, 0.09f, 0.36f), cap);
        }

        private void BuildHeldProp()
        {
            _heldProp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _heldProp.name = "RemoteHeldProp";
            var col = _heldProp.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            _heldProp.transform.SetParent(_bodyPivot, false);
            var r = _heldProp.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = new Material(Shader.Find("Standard"));
                r.material.color = new Color(0.78f, 0.56f, 0.26f);
            }
            _heldProp.SetActive(false);
        }

        private void MakePart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null)
            {
                r.material = new Material(Shader.Find("Standard"));
                r.material.color = color;
            }
        }

        public void ApplyRemoteState(RemotePlayerState st)
        {
            if (float.IsNaN(st.Pos.x) || float.IsNaN(st.Pos.y) || float.IsNaN(st.Pos.z) ||
                float.IsInfinity(st.Pos.x) || float.IsInfinity(st.Pos.y) || float.IsInfinity(st.Pos.z))
                return;

            bool firstSpawn = Root == null;
            EnsureCreated();
            _targetPos = st.Pos;
            if (firstSpawn)
                Root.transform.position = st.Pos;
            _targetYaw = st.Yaw;
            _targetPitch = st.Pitch;
            _targetCrouch = st.IsCrouch;
            var newPose = (PlayerPoseMode)st.Pose;
            bool wasSeated = _prevPose == PlayerPoseMode.Sitting || _prevPose == PlayerPoseMode.Driving;
            bool nowSeated = newPose == PlayerPoseMode.Sitting || newPose == PlayerPoseMode.Driving;
            if (nowSeated && !wasSeated)
                _lockedSitYaw = st.Yaw;
            _prevPose = newPose;
            _targetPose = newPose;
            _targetHoldMode = st.HoldingMode;

            if (_poseController != null)
                _poseController.SetState(_targetPose, _targetHoldMode, _targetPitch, _targetYaw, st.EmoteId);

            UpdateHeldPropVisual();

            string poseTag = _targetPose == PlayerPoseMode.Lying ? " [Спит]" : "";
            string holdTag = string.IsNullOrEmpty(st.HoldingItemName)
                ? ""
                : $"\n[{st.HoldingItemName}]{(_targetHoldMode == 2 ? " (2р)" : _targetHoldMode == 1 ? " (1р)" : "")}";
            string display = $"{st.Name}{poseTag}{holdTag}";

            if (_nameTag != null && _lastDisplay != display)
            {
                _lastDisplay = display;
                _nameTag.text = display;
            }
        }

        private void UpdateHeldPropVisual()
        {
            if (_heldProp == null) return;
            if (_targetHoldMode == 0 || _targetPose == PlayerPoseMode.Lying)
            {
                _heldProp.SetActive(false);
                return;
            }

            _heldProp.SetActive(true);
            if (_targetHoldMode == 1)
            {
                // Маленький предмет в одной (правой) руке
                if (_rightHandBone != null)
                {
                    _heldProp.transform.SetParent(_rightHandBone, false);
                    _heldProp.transform.localPosition = new Vector3(0f, 0.06f, 0.06f);
                    _heldProp.transform.localRotation = Quaternion.identity;
                    _heldProp.transform.localScale = new Vector3(0.14f, 0.14f, 0.22f);
                }
                else
                {
                    _heldProp.transform.SetParent(_bodyPivot, false);
                    _heldProp.transform.localPosition = new Vector3(0.26f, 1.06f, 0.42f);
                    _heldProp.transform.localRotation = Quaternion.identity;
                    _heldProp.transform.localScale = new Vector3(0.14f, 0.14f, 0.22f);
                }
            }
            else
            {
                // Большой предмет в двух руках перед грудью
                _heldProp.transform.SetParent(_bodyPivot, false);
                _heldProp.transform.localPosition = new Vector3(0f, 1.08f, 0.48f);
                _heldProp.transform.localRotation = Quaternion.identity;
                _heldProp.transform.localScale = new Vector3(0.42f, 0.34f, 0.42f);
            }
        }

        public void UpdateSmooth(float dt)
        {
            if (Root == null) return;
            dt = Mathf.Min(dt, 0.05f);
            if ((Root.transform.position - _targetPos).sqrMagnitude > 100f)
                Root.transform.position = _targetPos;
            else
                Root.transform.position = Vector3.Lerp(Root.transform.position, _targetPos, dt * 16f);
            bool isSeated = _targetPose == PlayerPoseMode.Sitting || _targetPose == PlayerPoseMode.Driving;
            float bodyYaw = isSeated ? _lockedSitYaw : _targetYaw;
            Quaternion targetRot = Quaternion.Euler(0f, bodyYaw, 0f);
            Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, targetRot, dt * 16f);

            if (_bodyPivot != null)
            {
                if (_clonedVisual != null)
                {
                    _clonedVisual.localPosition = Vector3.zero;
                    _clonedVisual.localRotation = Quaternion.identity;
                }
                bool isLying = _targetPose == PlayerPoseMode.Lying;
                Quaternion targetBodyRot = isLying ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                Vector3 targetBodyPos = isLying
                    ? new Vector3(0f, 0.22f, 0.65f)
                    : Vector3.zero;
                float targetScaleY = (_poseController == null && !isLying && _targetCrouch) ? 0.68f : 1.0f;

                _bodyPivot.localRotation = Quaternion.Slerp(_bodyPivot.localRotation, targetBodyRot, dt * 12f);
                _bodyPivot.localPosition = Vector3.Lerp(_bodyPivot.localPosition, targetBodyPos, dt * 12f);

                Vector3 sc = _bodyPivot.localScale;
                sc.y = Mathf.Lerp(sc.y, targetScaleY, dt * 14f);
                _bodyPivot.localScale = sc;
            }

            if (_nameTag != null)
            {
                float tagY = _targetPose == PlayerPoseMode.Lying ? 0.95f : 2.08f;
                Vector3 tp = _nameTag.transform.localPosition;
                tp.y = Mathf.Lerp(tp.y, tagY, dt * 10f);
                _nameTag.transform.localPosition = tp;
            }

            if (_headPivot != null)
            {
                float relYaw = isSeated ? Mathf.Clamp(Mathf.DeltaAngle(_lockedSitYaw, _targetYaw), -75f, 75f) : 0f;
                _headPivot.localRotation = Quaternion.Euler(_targetPitch, relYaw, 0f);
            }
        }

        public void Destroy()
        {
            if (Root != null)
            {
                UnityEngine.Object.Destroy(Root);
                Root = null;
            }
            _headPivot = null;
            _bodyPivot = null;
            _clonedVisual = null;
            _nameTag = null;
            _poseController = null;
            _heldProp = null;
            _rightHandBone = null;
        }
    }

    public class AvatarPoseAndIK : MonoBehaviour
    {
        private Animator _anim;
        private Transform _root;
        private Transform _bodyPivot;
        private PlayerPoseMode _pose = PlayerPoseMode.Idle;
        private PlayerPoseMode _appliedPose = (PlayerPoseMode)255;
        private byte _holdMode;
        private float _pitch;
        private float _yaw;
        private byte _emoteId;
        private float _ikBlend;
        private float _walkPhase;
        private float _walkWeight;

        private Transform _hips, _spine, _head;
        private Transform _lUpperArm, _lLowerArm, _lHand;
        private Transform _rUpperArm, _rLowerArm, _rHand;
        private Transform _lUpperLeg, _lLowerLeg, _lFoot;
        private Transform _rUpperLeg, _rLowerLeg, _rFoot;
        private Vector3 _hipsBindLocalPos;
        private Quaternion _hipsBindLocalRot;
        private Quaternion _spineBindLocalRot;
        private Quaternion _headBindLocalRot;
        private Quaternion _headRootOffset = Quaternion.identity;
        private Quaternion _lUpperArmBind, _lLowerArmBind, _rUpperArmBind, _rLowerArmBind;
        private Quaternion _lUpperLegBind, _lLowerLegBind, _rUpperLegBind, _rLowerLegBind;
        private bool _hasBindPose;
        private bool _canProceduralRig;

        private static readonly int HashIdle = Animator.StringToHash("Idle");
        private static readonly int HashWalk = Animator.StringToHash("Walking");
        private static readonly int HashSit = Animator.StringToHash("Idle_Sitting");
        private static readonly int HashDrive = Animator.StringToHash("Driving");

        public void Init(Animator anim, Transform root, Transform bodyPivot)
        {
            _anim = anim;
            _root = root;
            _bodyPivot = bodyPivot;
            CacheBones();
            ResetToIdle();
        }

        private void CacheBones()
        {
            if (_anim == null) return;
            if (_anim.isHuman)
            {
                _hips = _anim.GetBoneTransform(HumanBodyBones.Hips);
                _spine = _anim.GetBoneTransform(HumanBodyBones.Spine);
                _head = _anim.GetBoneTransform(HumanBodyBones.Head);

                _lUpperArm = _anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                _lLowerArm = _anim.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                _lHand = _anim.GetBoneTransform(HumanBodyBones.LeftHand);

                _rUpperArm = _anim.GetBoneTransform(HumanBodyBones.RightUpperArm);
                _rLowerArm = _anim.GetBoneTransform(HumanBodyBones.RightLowerArm);
                _rHand = _anim.GetBoneTransform(HumanBodyBones.RightHand);

                _lUpperLeg = _anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                _lLowerLeg = _anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                _lFoot = _anim.GetBoneTransform(HumanBodyBones.LeftFoot);

                _rUpperLeg = _anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                _rLowerLeg = _anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                _rFoot = _anim.GetBoneTransform(HumanBodyBones.RightFoot);
            }

            // Fallback для Generic-ригов (поиск костей по имени с учётом L_/R_ и _L/_R)
            var all = _anim.GetComponentsInChildren<Transform>(true);
            if (_hips == null) _hips = FindBone(all, "hips", "pelvis", "root");
            if (_spine == null) _spine = FindBone(all, "spine", "chest", "torso");
            if (_head == null) _head = FindBone(all, "head");

            if (_lUpperArm == null) _lUpperArm = FindLimbBone(all, true, "upper arm", "upperarm", "upper_arm", "bicep");
            if (_lLowerArm == null) _lLowerArm = FindLimbBone(all, true, "lower arm", "forearm", "lowerarm", "lower_arm", "elbow");
            if (_lHand == null) _lHand = FindLimbBone(all, true, "hand", "wrist");

            if (_rUpperArm == null) _rUpperArm = FindLimbBone(all, false, "upper arm", "upperarm", "upper_arm", "bicep");
            if (_rLowerArm == null) _rLowerArm = FindLimbBone(all, false, "lower arm", "forearm", "lowerarm", "lower_arm", "elbow");
            if (_rHand == null) _rHand = FindLimbBone(all, false, "hand", "wrist");

            if (_lUpperLeg == null) _lUpperLeg = FindLimbBone(all, true, "upper leg", "upleg", "upperleg", "upper_leg", "thigh");
            if (_lLowerLeg == null) _lLowerLeg = FindLimbBone(all, true, "lower leg", "lowerleg", "lower_leg", "calf", "shin", "knee");
            if (_lFoot == null) _lFoot = FindLimbBone(all, true, "foot", "ankle");

            if (_rUpperLeg == null) _rUpperLeg = FindLimbBone(all, false, "upper leg", "upleg", "upperleg", "upper_leg", "thigh");
            if (_rLowerLeg == null) _rLowerLeg = FindLimbBone(all, false, "lower leg", "lowerleg", "lower_leg", "calf", "shin", "knee");
            if (_rFoot == null) _rFoot = FindLimbBone(all, false, "foot", "ankle");

            // Если нижние кости не нашлись по имени, пробуем взять первого ребёнка у бедра/плеча
            if (_lUpperLeg != null && _lLowerLeg == null && _lUpperLeg.childCount > 0) _lLowerLeg = _lUpperLeg.GetChild(0);
            if (_lLowerLeg != null && _lFoot == null && _lLowerLeg.childCount > 0) _lFoot = _lLowerLeg.GetChild(0);
            if (_rUpperLeg != null && _rLowerLeg == null && _rUpperLeg.childCount > 0) _rLowerLeg = _rUpperLeg.GetChild(0);
            if (_rLowerLeg != null && _rFoot == null && _rLowerLeg.childCount > 0) _rFoot = _rLowerLeg.GetChild(0);

            if (_lUpperArm != null && _lLowerArm == null && _lUpperArm.childCount > 0) _lLowerArm = _lUpperArm.GetChild(0);
            if (_lLowerArm != null && _lHand == null && _lLowerArm.childCount > 0) _lHand = _lLowerArm.GetChild(0);
            if (_rUpperArm != null && _rLowerArm == null && _rUpperArm.childCount > 0) _rLowerArm = _rUpperArm.GetChild(0);
            if (_rLowerArm != null && _rHand == null && _rLowerArm.childCount > 0) _rHand = _rLowerArm.GetChild(0);
        }

        private static Transform FindBone(Transform[] all, params string[] keys)
        {
            foreach (var k in keys)
            {
                foreach (var t in all)
                {
                    if (t.name.ToLowerInvariant().Contains(k)) return t;
                }
            }
            return null;
        }

        private static Transform FindLimbBone(Transform[] all, bool left, params string[] keys)
        {
            foreach (var k in keys)
            {
                foreach (var t in all)
                {
                    string n = t.name.ToLowerInvariant();
                    bool isL = n.Contains("left") || n.EndsWith("_l") || n.EndsWith(".l") || n.StartsWith("l_") || n.StartsWith("l.") || n.Contains("_l_") || n.Contains(".l.") || n.Contains(" l ");
                    bool isR = n.Contains("right") || n.EndsWith("_r") || n.EndsWith(".r") || n.StartsWith("r_") || n.StartsWith("r.") || n.Contains("_r_") || n.Contains(".r.") || n.Contains(" r ");
                    if (left && !isL) continue;
                    if (!left && !isR) continue;
                    if (n.Contains(k)) return t;
                }
            }
            return null;
        }

        private void ResetToIdle()
        {
            if (_anim == null) return;
            try
            {
                _anim.enabled = true;
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _anim.Rebind();
                _anim.Update(0f);
                if (_hips != null)
                {
                    _hipsBindLocalPos = _hips.localPosition;
                    _hipsBindLocalRot = _hips.localRotation;
                }
                if (_spine != null) _spineBindLocalRot = _spine.localRotation;
                if (_head != null)
                {
                    _headBindLocalRot = _head.localRotation;
                    if (_root != null) _headRootOffset = Quaternion.Inverse(_root.rotation) * _head.rotation;
                }
                if (_lUpperArm != null) _lUpperArmBind = _lUpperArm.localRotation;
                if (_lLowerArm != null) _lLowerArmBind = _lLowerArm.localRotation;
                if (_rUpperArm != null) _rUpperArmBind = _rUpperArm.localRotation;
                if (_rLowerArm != null) _rLowerArmBind = _rLowerArm.localRotation;
                if (_lUpperLeg != null) _lUpperLegBind = _lUpperLeg.localRotation;
                if (_lLowerLeg != null) _lLowerLegBind = _lLowerLeg.localRotation;
                if (_rUpperLeg != null) _rUpperLegBind = _rUpperLeg.localRotation;
                if (_rLowerLeg != null) _rLowerLegBind = _rLowerLeg.localRotation;

                _canProceduralRig = _lUpperLeg != null && _rUpperLeg != null;
                Plugin.Log?.LogInfo($"RemoteAvatar rig: isHuman={_anim.isHuman}, canProc={_canProceduralRig}, hips={_hips?.name}, lLeg={_lUpperLeg?.name}->{_lLowerLeg?.name}, lArm={_lUpperArm?.name}->{_lLowerArm?.name}");
                _hasBindPose = true;
                _anim.enabled = !_canProceduralRig;
            }
            catch { }
        }

        public void SetState(PlayerPoseMode pose, byte holdMode, float pitch, float yaw, byte emoteId)
        {
            _pose = pose;
            _holdMode = holdMode;
            _pitch = pitch;
            _yaw = yaw;
            _emoteId = emoteId;

            if (_anim == null || _pose == _appliedPose) return;
            _appliedPose = _pose;
            if (_canProceduralRig)
                _anim.enabled = false;
        }

        private void Update()
        {
            if (_pose == PlayerPoseMode.Walking)
            {
                _walkPhase += Time.deltaTime * 8.0f;
                _walkWeight = Mathf.MoveTowards(_walkWeight, 1f, Time.deltaTime * 8f);
            }
            else
            {
                _walkWeight = Mathf.MoveTowards(_walkWeight, 0f, Time.deltaTime * 8f);
                if (_walkWeight <= 0.01f) _walkPhase = 0f;
            }

            float target = (_holdMode > 0 && _pose != PlayerPoseMode.Lying && _pose != PlayerPoseMode.Driving) ? 1f : 0f;
            _ikBlend = Mathf.Lerp(_ikBlend, target, Time.deltaTime * 12f);
        }

        private void LateUpdate()
        {
            if (_anim == null || _root == null || !_canProceduralRig) return;
            _anim.enabled = false;
            ApplyProceduralStandingOrWalking();
        }

        private static void AimLimb(Transform bone, Transform child, Vector3 desiredWorldDir)
        {
            if (bone == null || child == null) return;
            Vector3 cur = child.position - bone.position;
            if (cur.sqrMagnitude < 0.0001f) return;
            Quaternion q = Quaternion.FromToRotation(cur.normalized, desiredWorldDir.normalized);
            bone.rotation = q * bone.rotation;
        }

        private void ApplyProceduralStandingOrWalking()
        {
            Vector3 fwd = _root.forward;
            Vector3 right = _root.right;
            Vector3 up = _root.up;

            float s = _walkWeight > 0.01f ? Mathf.Sin(_walkPhase) * _walkWeight : 0f;

            if (_hasBindPose && _hips != null)
            {
                _hips.localPosition = _hipsBindLocalPos;
                _hips.localRotation = _hipsBindLocalRot;
            }
            if (_hasBindPose && _spine != null)
            {
                _spine.localRotation = _spineBindLocalRot;
            }
            if (_hasBindPose)
            {
                if (_lUpperLeg != null) _lUpperLeg.localRotation = _lUpperLegBind;
                if (_lLowerLeg != null) _lLowerLeg.localRotation = _lLowerLegBind;
                if (_rUpperLeg != null) _rUpperLeg.localRotation = _rUpperLegBind;
                if (_rLowerLeg != null) _rLowerLeg.localRotation = _rLowerLegBind;
                if (_lUpperArm != null) _lUpperArm.localRotation = _lUpperArmBind;
                if (_lLowerArm != null) _lLowerArm.localRotation = _lLowerArmBind;
                if (_rUpperArm != null) _rUpperArm.localRotation = _rUpperArmBind;
                if (_rLowerArm != null) _rLowerArm.localRotation = _rLowerArmBind;
            }

            bool isSeated = _pose == PlayerPoseMode.Sitting || _pose == PlayerPoseMode.Driving;

            if (_emoteId > 0 && _pose == PlayerPoseMode.Idle)
            {
                ApplyEmote(_emoteId, fwd, right, up);
            }
            else
            {
                // Ноги
                if (isSeated)
                {
                    Vector3 thighSit = (fwd * 0.96f - up * 0.14f).normalized;
                    Vector3 shinSit = (-up * 0.98f - fwd * 0.12f).normalized;
                    AimLimb(_lUpperLeg, _lLowerLeg, thighSit);
                    AimLimb(_lLowerLeg, _lFoot, shinSit);
                    AimLimb(_rUpperLeg, _rLowerLeg, thighSit);
                    AimLimb(_rLowerLeg, _rFoot, shinSit);
                }
                else if (_walkWeight > 0.01f)
                {
                    Vector3 lThighDir = (-up + fwd * (s * 0.45f)).normalized;
                    Vector3 rThighDir = (-up + fwd * (-s * 0.45f)).normalized;
                    AimLimb(_lUpperLeg, _lLowerLeg, lThighDir);
                    AimLimb(_rUpperLeg, _rLowerLeg, rThighDir);

                    float lKnee = Mathf.Max(0f, -s) * 0.55f;
                    float rKnee = Mathf.Max(0f, s) * 0.55f;
                    AimLimb(_lLowerLeg, _lFoot, (-up - fwd * lKnee).normalized);
                    AimLimb(_rLowerLeg, _rFoot, (-up - fwd * rKnee).normalized);
                }
                else
                {
                    AimLimb(_lUpperLeg, _lLowerLeg, -up);
                    AimLimb(_lLowerLeg, _lFoot, -up);
                    AimLimb(_rUpperLeg, _rLowerLeg, -up);
                    AimLimb(_rLowerLeg, _rFoot, -up);
                }

                // Руки (руль / сидение / 1 рука / 2 руки / ходьба)
                if (_pose == PlayerPoseMode.Driving)
                {
                    AimLimb(_rUpperArm, _rLowerArm, (fwd * 0.55f - up * 0.65f + right * 0.18f).normalized);
                    AimLimb(_rLowerArm, _rHand, (fwd * 0.85f + up * 0.35f - right * 0.12f).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (fwd * 0.55f - up * 0.65f - right * 0.18f).normalized);
                    AimLimb(_lLowerArm, _lHand, (fwd * 0.85f + up * 0.35f + right * 0.12f).normalized);
                }
                else if (_pose == PlayerPoseMode.Sitting)
                {
                    AimLimb(_rUpperArm, _rLowerArm, (-up * 0.85f + fwd * 0.35f + right * 0.15f).normalized);
                    AimLimb(_rLowerArm, _rHand, (fwd * 0.82f - up * 0.45f - right * 0.15f).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (-up * 0.85f + fwd * 0.35f - right * 0.15f).normalized);
                    AimLimb(_lLowerArm, _lHand, (fwd * 0.82f - up * 0.45f + right * 0.15f).normalized);
                }
                else if (_holdMode == 1 && _pose != PlayerPoseMode.Lying)
                {
                    // Правая рука держит предмет, левая свободна
                    AimLimb(_rUpperArm, _rLowerArm, (fwd * 0.55f - up * 0.75f + right * 0.1f).normalized);
                    AimLimb(_rLowerArm, _rHand, (fwd * 0.92f + up * 0.25f).normalized);

                    Vector3 lArmDir = (-up * 0.95f - right * 0.14f + fwd * (-s * 0.35f)).normalized;
                    AimLimb(_lUpperArm, _lLowerArm, lArmDir);
                    AimLimb(_lLowerArm, _lHand, (-up * 0.90f + fwd * 0.25f).normalized);
                }
                else if (_holdMode == 2 && _pose != PlayerPoseMode.Lying)
                {
                    // Обе руки держат большой предмет перед грудью
                    AimLimb(_rUpperArm, _rLowerArm, (fwd * 0.65f - up * 0.55f + right * 0.08f).normalized);
                    AimLimb(_rLowerArm, _rHand, (fwd * 0.85f + up * 0.2f - right * 0.35f).normalized);

                    AimLimb(_lUpperArm, _lLowerArm, (fwd * 0.65f - up * 0.55f - right * 0.08f).normalized);
                    AimLimb(_lLowerArm, _lHand, (fwd * 0.85f + up * 0.2f + right * 0.35f).normalized);
                }
                else
                {
                    Vector3 rArmDir = (-up * 0.95f + right * 0.14f + fwd * (s * 0.38f)).normalized;
                    Vector3 lArmDir = (-up * 0.95f - right * 0.14f + fwd * (-s * 0.38f)).normalized;
                    AimLimb(_rUpperArm, _rLowerArm, rArmDir);
                    AimLimb(_rLowerArm, _rHand, (-up * 0.88f + fwd * (0.20f + Mathf.Max(0f, s) * 0.28f)).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, lArmDir);
                    AimLimb(_lLowerArm, _lHand, (-up * 0.88f + fwd * (0.20f + Mathf.Max(0f, -s) * 0.28f)).normalized);
                }
            }

            // Голова крутится во все стороны (pitch + yaw)
            if (_hasBindPose && _head != null && _pose != PlayerPoseMode.Lying)
            {
                float relYaw = Mathf.Clamp(Mathf.DeltaAngle(_root.eulerAngles.y, _yaw), -80f, 80f);
                float clampedPitch = Mathf.Clamp(_pitch, -50f, 50f);
                _head.rotation = _root.rotation * Quaternion.Euler(clampedPitch, relYaw, 0f) * _headRootOffset;
            }
        }

        private void ApplyEmote(byte emoteId, Vector3 fwd, Vector3 right, Vector3 up)
        {
            float t = Time.time;
            switch (emoteId)
            {
                case 1: // Тверк
                {
                    float pump = Mathf.Sin(t * 15f);
                    if (_hips != null) _hips.rotation = _root.rotation * Quaternion.Euler(25f + pump * 16f, 0f, 0f) * Quaternion.Inverse(_root.rotation) * _hips.rotation;
                    AimLimb(_lUpperLeg, _lLowerLeg, (-up * 0.72f + fwd * 0.50f - right * 0.18f).normalized);
                    AimLimb(_lLowerLeg, _lFoot, (-up * 0.90f - fwd * 0.35f).normalized);
                    AimLimb(_rUpperLeg, _rLowerLeg, (-up * 0.72f + fwd * 0.50f + right * 0.18f).normalized);
                    AimLimb(_rLowerLeg, _rFoot, (-up * 0.90f - fwd * 0.35f).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (-up * 0.75f + fwd * 0.45f - right * 0.25f).normalized);
                    AimLimb(_lLowerArm, _lHand, (-up * 0.85f + fwd * 0.25f + right * 0.15f).normalized);
                    AimLimb(_rUpperArm, _rLowerArm, (-up * 0.75f + fwd * 0.45f + right * 0.25f).normalized);
                    AimLimb(_rLowerArm, _rHand, (-up * 0.85f + fwd * 0.25f - right * 0.15f).normalized);
                    break;
                }
                case 2: // Рампэйдж / Флекс
                {
                    float beat = Mathf.Sin(t * 11f);
                    AimLimb(_lUpperLeg, _lLowerLeg, (-up * 0.85f + fwd * (0.25f + beat * 0.15f) - right * 0.20f).normalized);
                    AimLimb(_lLowerLeg, _lFoot, (-up * 0.95f - fwd * 0.20f).normalized);
                    AimLimb(_rUpperLeg, _rLowerLeg, (-up * 0.85f + fwd * (0.25f - beat * 0.15f) + right * 0.20f).normalized);
                    AimLimb(_rLowerLeg, _rFoot, (-up * 0.95f - fwd * 0.20f).normalized);
                    AimLimb(_rUpperArm, _rLowerArm, (up * (0.35f + beat * 0.45f) + fwd * 0.45f + right * 0.35f).normalized);
                    AimLimb(_rLowerArm, _rHand, (up * (0.75f + beat * 0.25f) + fwd * 0.40f).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (up * (0.35f - beat * 0.45f) + fwd * 0.45f - right * 0.35f).normalized);
                    AimLimb(_lLowerArm, _lHand, (up * (0.75f - beat * 0.25f) + fwd * 0.40f).normalized);
                    break;
                }
                case 3: // Танец "Руки вверх"
                {
                    float sway = Mathf.Sin(t * 7.5f);
                    AimLimb(_lUpperLeg, _lLowerLeg, (-up * 0.92f + fwd * 0.18f - right * (0.12f + sway * 0.08f)).normalized);
                    AimLimb(_rUpperLeg, _rLowerLeg, (-up * 0.92f + fwd * 0.18f + right * (0.12f - sway * 0.08f)).normalized);
                    AimLimb(_lLowerLeg, _lFoot, -up);
                    AimLimb(_rLowerLeg, _rFoot, -up);
                    AimLimb(_rUpperArm, _rLowerArm, (up * 0.85f + right * (0.35f + sway * 0.25f)).normalized);
                    AimLimb(_rLowerArm, _rHand, (up * 0.90f + right * (sway * 0.45f)).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (up * 0.85f - right * (0.35f - sway * 0.25f)).normalized);
                    AimLimb(_lLowerArm, _lHand, (up * 0.90f + right * (sway * 0.45f)).normalized);
                    break;
                }
                case 4: // Хайп / Флосс
                {
                    float f = Mathf.Sin(t * 9.5f);
                    AimLimb(_lUpperLeg, _lLowerLeg, (-up + right * (f * 0.18f)).normalized);
                    AimLimb(_rUpperLeg, _rLowerLeg, (-up + right * (f * 0.18f)).normalized);
                    AimLimb(_lLowerLeg, _lFoot, -up);
                    AimLimb(_rLowerLeg, _rFoot, -up);
                    AimLimb(_rUpperArm, _rLowerArm, (-up * 0.55f + right * (0.45f + f * 0.45f) + fwd * (f * 0.35f)).normalized);
                    AimLimb(_rLowerArm, _rHand, (-up * 0.45f + right * (f * 0.75f)).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (-up * 0.55f - right * (0.45f - f * 0.45f) - fwd * (f * 0.35f)).normalized);
                    AimLimb(_lLowerArm, _lHand, (-up * 0.45f + right * (f * 0.75f)).normalized);
                    break;
                }
                case 5: // Помахать рукой
                {
                    float w = Mathf.Sin(t * 9f);
                    AimLimb(_lUpperLeg, _lLowerLeg, -up);
                    AimLimb(_lLowerLeg, _lFoot, -up);
                    AimLimb(_rUpperLeg, _rLowerLeg, -up);
                    AimLimb(_rLowerLeg, _rFoot, -up);
                    AimLimb(_lUpperArm, _lLowerArm, (-up * 0.95f - right * 0.14f).normalized);
                    AimLimb(_lLowerArm, _lHand, -up);
                    AimLimb(_rUpperArm, _rLowerArm, (up * 0.65f + right * 0.65f).normalized);
                    AimLimb(_rLowerArm, _rHand, (up * 0.92f + right * (w * 0.45f)).normalized);
                    break;
                }
                case 6: // Присядка / Казачок
                {
                    float k = Mathf.Sin(t * 8.5f);
                    AimLimb(_lUpperLeg, _lLowerLeg, (fwd * Mathf.Max(0.2f, k) * 0.9f - up * 0.45f).normalized);
                    AimLimb(_lLowerLeg, _lFoot, (k > 0 ? fwd * 0.7f - up * 0.4f : -up).normalized);
                    AimLimb(_rUpperLeg, _rLowerLeg, (fwd * Mathf.Max(0.2f, -k) * 0.9f - up * 0.45f).normalized);
                    AimLimb(_rLowerLeg, _rFoot, (k < 0 ? fwd * 0.7f - up * 0.4f : -up).normalized);
                    AimLimb(_rUpperArm, _rLowerArm, (fwd * 0.65f - up * 0.55f).normalized);
                    AimLimb(_rLowerArm, _rHand, (fwd * 0.5f - right * 0.8f).normalized);
                    AimLimb(_lUpperArm, _lLowerArm, (fwd * 0.65f - up * 0.55f).normalized);
                    AimLimb(_lLowerArm, _lHand, (fwd * 0.5f + right * 0.8f).normalized);
                    break;
                }
            }
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_anim == null || !_anim.isHuman || _root == null) return;

            if (_pose != PlayerPoseMode.Lying)
            {
                float bodyYaw = _root.eulerAngles.y;
                float clampedDelta = Mathf.Clamp(Mathf.DeltaAngle(bodyYaw, _yaw), -75f, 75f);
                Vector3 lookDir = Quaternion.Euler(_pitch, bodyYaw + clampedDelta, 0f) * Vector3.forward;
                float bodyWeight = (_pose == PlayerPoseMode.Sitting || _pose == PlayerPoseMode.Driving) ? 0.0f : 0.15f;
                _anim.SetLookAtWeight(0.85f, bodyWeight, 0.90f);
                _anim.SetLookAtPosition(_root.position + Vector3.up * 1.55f + lookDir * 4f);
            }
            else
            {
                _anim.SetLookAtWeight(0f);
            }

            Vector3 fwd = _root.forward;
            Vector3 right = _root.right;
            Vector3 basePos = _root.position;

            if (_pose == PlayerPoseMode.Driving)
            {
                // Обе руки на руле перед водителем
                Vector3 wheelCenter = basePos + fwd * 0.36f + Vector3.up * 1.02f;
                Vector3 rPos = wheelCenter + right * 0.17f;
                Vector3 lPos = wheelCenter - right * 0.17f;
                Quaternion gripRot = Quaternion.LookRotation(fwd, Vector3.up);

                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0.92f);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0.85f);
                _anim.SetIKPosition(AvatarIKGoal.RightHand, rPos);
                _anim.SetIKRotation(AvatarIKGoal.RightHand, gripRot);

                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0.92f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0.85f);
                _anim.SetIKPosition(AvatarIKGoal.LeftHand, lPos);
                _anim.SetIKRotation(AvatarIKGoal.LeftHand, gripRot);
                return;
            }

            if (_ikBlend <= 0.02f)
            {
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }

            if (_holdMode == 1)
            {
                // 1 рука (правая) для маленьких предметов
                Vector3 rPos = basePos + fwd * 0.42f + right * 0.24f + Vector3.up * 1.06f;
                Quaternion rRot = Quaternion.LookRotation(fwd, Vector3.up);
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _ikBlend);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, _ikBlend * 0.75f);
                _anim.SetIKPosition(AvatarIKGoal.RightHand, rPos);
                _anim.SetIKRotation(AvatarIKGoal.RightHand, rRot);

                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
            }
            else if (_holdMode == 2)
            {
                // 2 руки для больших предметов
                Vector3 center = basePos + fwd * 0.48f + Vector3.up * 1.08f;
                Vector3 rPos = center + right * 0.21f;
                Vector3 lPos = center - right * 0.21f;
                Quaternion rRot = Quaternion.LookRotation(fwd - right * 0.35f, Vector3.up);
                Quaternion lRot = Quaternion.LookRotation(fwd + right * 0.35f, Vector3.up);

                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, _ikBlend);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, _ikBlend * 0.8f);
                _anim.SetIKPosition(AvatarIKGoal.RightHand, rPos);
                _anim.SetIKRotation(AvatarIKGoal.RightHand, rRot);

                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, _ikBlend);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, _ikBlend * 0.8f);
                _anim.SetIKPosition(AvatarIKGoal.LeftHand, lPos);
                _anim.SetIKRotation(AvatarIKGoal.LeftHand, lRot);
            }
        }
    }

    public class BillboardTag : MonoBehaviour
    {
        private void LateUpdate()
        {
            if (Camera.main != null)
                transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
        }
    }
}
