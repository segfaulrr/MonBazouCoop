using System;
using UnityEngine;

namespace MonBazouCoop
{
    public class RemoteAvatar
    {
        public GameObject Root { get; private set; }
        private Transform _headPivot;
        private Transform _bodyPivot;
        private TextMesh _nameTag;
        private AvatarPoseAndIK _poseController;
        private GameObject _heldProp;
        private Transform _rightHandBone;

        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _targetCrouch;
        private PlayerPoseMode _targetPose = PlayerPoseMode.Idle;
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
                foreach (var act in actors)
                {
                    if (act == null || act.gameObject == null) continue;
                    var smr = act.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr == null) continue;

                    var clone = UnityEngine.Object.Instantiate(act.gameObject, parent, false);
                    clone.name = "ClonedActorVisual";
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;

                    // Удаляем всю логику AI/коллайдеры/аудио, оставляем только визуал и Animator
                    foreach (var c in clone.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.Destroy(c);
                    foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) UnityEngine.Object.Destroy(rb);
                    foreach (var au in clone.GetComponentsInChildren<AudioSource>(true)) UnityEngine.Object.Destroy(au);
                    foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                        UnityEngine.Object.Destroy(mb);

                    var anim = clone.GetComponentInChildren<Animator>(true);
                    if (anim != null)
                    {
                        anim.applyRootMotion = false;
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
            EnsureCreated();
            _targetPos = st.Pos;
            _targetYaw = st.Yaw;
            _targetPitch = st.Pitch;
            _targetCrouch = st.IsCrouch;
            _targetPose = (PlayerPoseMode)st.Pose;
            _targetHoldMode = st.HoldingMode;

            if (_poseController != null)
                _poseController.SetState(_targetPose, _targetHoldMode, _targetPitch);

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
            Root.transform.position = Vector3.Lerp(Root.transform.position, _targetPos, dt * 16f);
            Quaternion targetRot = Quaternion.Euler(0f, _targetYaw, 0f);
            Root.transform.rotation = Quaternion.Slerp(Root.transform.rotation, targetRot, dt * 16f);

            if (_bodyPivot != null)
            {
                bool isLying = _targetPose == PlayerPoseMode.Lying;
                Quaternion targetBodyRot = isLying ? Quaternion.Euler(-90f, 0f, 0f) : Quaternion.identity;
                Vector3 targetBodyPos = isLying ? new Vector3(0f, 0.22f, 0.65f) : Vector3.zero;
                float targetScaleY = (!isLying && _targetCrouch) ? 0.68f : 1.0f;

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
                _headPivot.localRotation = Quaternion.Euler(_targetPitch, 0f, 0f);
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
        private float _ikBlend;

        private static readonly int HashIdle = Animator.StringToHash("Idle");
        private static readonly int HashWalk = Animator.StringToHash("Walking");
        private static readonly int HashSit = Animator.StringToHash("Idle_Sitting");
        private static readonly int HashDrive = Animator.StringToHash("Driving");

        public void Init(Animator anim, Transform root, Transform bodyPivot)
        {
            _anim = anim;
            _root = root;
            _bodyPivot = bodyPivot;
            ResetToIdle();
        }

        private void ResetToIdle()
        {
            if (_anim == null) return;
            try
            {
                foreach (var p in _anim.parameters)
                {
                    if (p.type == AnimatorControllerParameterType.Bool)
                        _anim.SetBool(p.nameHash, false);
                    else if (p.type == AnimatorControllerParameterType.Int)
                        _anim.SetInteger(p.nameHash, 0);
                    else if (p.type == AnimatorControllerParameterType.Float)
                        _anim.SetFloat(p.nameHash, 0f);
                }
                if (_anim.HasState(0, HashIdle))
                    _anim.Play(HashIdle, 0, 0f);
            }
            catch { }
        }

        public void SetState(PlayerPoseMode pose, byte holdMode, float pitch)
        {
            _pose = pose;
            _holdMode = holdMode;
            _pitch = pitch;

            if (_anim == null || _pose == _appliedPose) return;
            _appliedPose = _pose;

            try
            {
                int targetHash = HashIdle;
                bool isSit = false;
                bool isWalk = false;

                switch (_pose)
                {
                    case PlayerPoseMode.Walking:
                        targetHash = HashWalk;
                        isWalk = true;
                        break;
                    case PlayerPoseMode.Sitting:
                        targetHash = _anim.HasState(0, HashSit) ? HashSit : HashDrive;
                        isSit = true;
                        break;
                    case PlayerPoseMode.Lying:
                    case PlayerPoseMode.Idle:
                    default:
                        targetHash = HashIdle;
                        break;
                }

                // Сброс и установка параметров Animator, если они есть в контроллере NPC
                foreach (var p in _anim.parameters)
                {
                    string n = p.name;
                    if (p.type == AnimatorControllerParameterType.Bool)
                    {
                        if (n.IndexOf("walk", StringComparison.OrdinalIgnoreCase) >= 0)
                            _anim.SetBool(p.nameHash, isWalk);
                        else if (n.IndexOf("sit", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 n.IndexOf("driv", StringComparison.OrdinalIgnoreCase) >= 0)
                            _anim.SetBool(p.nameHash, isSit);
                        else if (n.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0)
                            _anim.SetBool(p.nameHash, !isWalk && !isSit);
                    }
                    else if (p.type == AnimatorControllerParameterType.Int)
                    {
                        if (n.IndexOf("pose", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("state", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            // ActorPose: Idle=1, Idle_Sitting=2, Walking=4
                            int val = isWalk ? 4 : (isSit ? 2 : 1);
                            _anim.SetInteger(p.nameHash, val);
                        }
                    }
                    else if (p.type == AnimatorControllerParameterType.Float)
                    {
                        if (n.IndexOf("speed", StringComparison.OrdinalIgnoreCase) >= 0)
                            _anim.SetFloat(p.nameHash, isWalk ? 1f : 0f);
                    }
                }

                if (_anim.HasState(0, targetHash))
                    _anim.CrossFadeInFixedTime(targetHash, 0.14f, 0);
            }
            catch { }
        }

        private void Update()
        {
            float target = (_holdMode > 0 && _pose != PlayerPoseMode.Lying) ? 1f : 0f;
            _ikBlend = Mathf.Lerp(_ikBlend, target, Time.deltaTime * 12f);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (_anim == null || !_anim.isHuman || _root == null) return;

            if (_pose != PlayerPoseMode.Lying)
            {
                Vector3 lookDir = Quaternion.Euler(_pitch, _root.eulerAngles.y, 0f) * Vector3.forward;
                _anim.SetLookAtWeight(0.55f, 0.15f, 0.75f);
                _anim.SetLookAtPosition(_root.position + Vector3.up * 1.55f + lookDir * 4f);
            }
            else
            {
                _anim.SetLookAtWeight(0f);
            }

            if (_ikBlend <= 0.02f)
            {
                _anim.SetIKPositionWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.RightHand, 0f);
                _anim.SetIKPositionWeight(AvatarIKGoal.LeftHand, 0f);
                _anim.SetIKRotationWeight(AvatarIKGoal.LeftHand, 0f);
                return;
            }

            Vector3 fwd = _root.forward;
            Vector3 right = _root.right;
            Vector3 basePos = _root.position;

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
