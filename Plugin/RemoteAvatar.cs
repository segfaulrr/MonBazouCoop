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
                    best = act;
                    var a = act.GetComponentInChildren<Animator>(true);
                    if (a != null && a.enabled && !a.GetBool("isSitting") && !a.GetBool("isDriving") && !a.GetBool("isWalking"))
                        break;
                }

                if (best != null)
                {
                    var clone = UnityEngine.Object.Instantiate(best.gameObject, parent, false);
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
            EnsureCreated();
            _targetPos = st.Pos;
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
                _poseController.SetState(_targetPose, _targetHoldMode, _targetPitch, _targetYaw);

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
            bool isSeated = _targetPose == PlayerPoseMode.Sitting || _targetPose == PlayerPoseMode.Driving;
            float bodyYaw = isSeated ? _lockedSitYaw : _targetYaw;
            Quaternion targetRot = Quaternion.Euler(0f, bodyYaw, 0f);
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
        private AnimationClip _idleClip;
        private PlayerPoseMode _pose = PlayerPoseMode.Idle;
        private PlayerPoseMode _appliedPose = (PlayerPoseMode)255;
        private byte _holdMode;
        private float _pitch;
        private float _yaw;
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
            FindIdleClip();
            ResetToIdle();
        }

        private void FindIdleClip()
        {
            if (_anim == null || _anim.runtimeAnimatorController == null) return;
            try
            {
                foreach (var clip in _anim.runtimeAnimatorController.animationClips)
                {
                    if (clip == null) continue;
                    string n = clip.name;
                    if (n.IndexOf("idle", StringComparison.OrdinalIgnoreCase) >= 0 &&
                        n.IndexOf("sit", StringComparison.OrdinalIgnoreCase) < 0 &&
                        n.IndexOf("driv", StringComparison.OrdinalIgnoreCase) < 0 &&
                        n.IndexOf("walk", StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        _idleClip = clip;
                        break;
                    }
                }
            }
            catch { }
        }

        private void ResetToIdle()
        {
            if (_anim == null) return;
            try
            {
                _anim.enabled = true;
                _anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                _anim.Rebind();
                _anim.SetBool("isWalking", false);
                _anim.SetBool("isDriving", false);
                _anim.SetBool("isSitting", false);
                _anim.Update(0f);
            }
            catch { }
        }

        public void SetState(PlayerPoseMode pose, byte holdMode, float pitch, float yaw)
        {
            _pose = pose;
            _holdMode = holdMode;
            _pitch = pitch;
            _yaw = yaw;

            if (_anim == null || _pose == _appliedPose) return;
            _appliedPose = _pose;

            try
            {
                _anim.enabled = true;
                bool isWalk = _pose == PlayerPoseMode.Walking;
                bool isDrive = _pose == PlayerPoseMode.Driving;
                bool isSit = _pose == PlayerPoseMode.Sitting;

                _anim.SetBool("isWalking", isWalk);
                _anim.SetBool("isDriving", isDrive);
                _anim.SetBool("isSitting", isSit);

                int targetHash = isWalk ? HashWalk : (isDrive ? HashDrive : (isSit ? HashSit : HashIdle));
                if (_anim.HasState(0, targetHash))
                    _anim.CrossFadeInFixedTime(targetHash, 0.12f, 0);
            }
            catch { }
        }

        private void Update()
        {
            if (_anim != null)
            {
                _anim.enabled = true;
                _anim.SetBool("isWalking", _pose == PlayerPoseMode.Walking);
                _anim.SetBool("isDriving", _pose == PlayerPoseMode.Driving);
                _anim.SetBool("isSitting", _pose == PlayerPoseMode.Sitting);
            }
            float target = (_holdMode > 0 && _pose != PlayerPoseMode.Lying && _pose != PlayerPoseMode.Driving) ? 1f : 0f;
            _ikBlend = Mathf.Lerp(_ikBlend, target, Time.deltaTime * 12f);
        }

        private void LateUpdate()
        {
            if (_anim == null || _pose != PlayerPoseMode.Idle || _idleClip == null) return;
            try
            {
                var clips = _anim.GetCurrentAnimatorClipInfo(0);
                if (clips == null || clips.Length == 0 || clips[0].clip != _idleClip)
                {
                    float len = Mathf.Max(0.1f, _idleClip.length);
                    _idleClip.SampleAnimation(_anim.gameObject, Time.time % len);
                }
            }
            catch { }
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
