using UnityEngine;

namespace MonBazouCoop
{
    public class RemoteAvatar
    {
        public GameObject Root { get; private set; }
        private Transform _headPivot;
        private Transform _bodyPivot;
        private TextMesh _nameTag;
        private Vector3 _targetPos;
        private float _targetYaw;
        private float _targetPitch;
        private bool _targetCrouch;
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
                var actors = Object.FindObjectsOfType<Actor>();
                foreach (var act in actors)
                {
                    if (act == null || act.gameObject == null) continue;
                    var smr = act.GetComponentInChildren<SkinnedMeshRenderer>(true);
                    if (smr == null) continue;

                    var clone = Object.Instantiate(act.gameObject, parent, false);
                    clone.name = "ClonedActorVisual";
                    clone.transform.localPosition = Vector3.zero;
                    clone.transform.localRotation = Quaternion.identity;

                    // Удаляем всю логику AI/коллайдеры/аудио, оставляем только визуал
                    foreach (var c in clone.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                    foreach (var rb in clone.GetComponentsInChildren<Rigidbody>(true)) Object.Destroy(rb);
                    foreach (var au in clone.GetComponentsInChildren<AudioSource>(true)) Object.Destroy(au);
                    foreach (var mb in clone.GetComponentsInChildren<MonoBehaviour>(true))
                        Object.Destroy(mb);

                    var anim = clone.GetComponentInChildren<Animator>(true);
                    if (anim != null) anim.applyRootMotion = false;
                    return true;
                }
            }
            catch { }
            return false;
        }

        private void BuildStylizedCharacter(Transform parent)
        {
            // Ноги (джинсы)
            var jeans = new Color(0.18f, 0.28f, 0.48f);
            var shirt = new Color(0.75f, 0.22f, 0.18f);
            var skin = new Color(0.90f, 0.72f, 0.56f);
            var cap = new Color(0.15f, 0.15f, 0.18f);

            MakePart(parent, PrimitiveType.Cube, new Vector3(-0.11f, 0.42f, 0f), new Vector3(0.18f, 0.84f, 0.18f), jeans);
            MakePart(parent, PrimitiveType.Cube, new Vector3(0.11f, 0.42f, 0f), new Vector3(0.18f, 0.84f, 0.18f), jeans);
            // Торс
            MakePart(parent, PrimitiveType.Cube, new Vector3(0f, 1.15f, 0f), new Vector3(0.46f, 0.62f, 0.24f), shirt);
            // Руки
            MakePart(parent, PrimitiveType.Cube, new Vector3(-0.32f, 1.12f, 0f), new Vector3(0.14f, 0.58f, 0.16f), shirt);
            MakePart(parent, PrimitiveType.Cube, new Vector3(0.32f, 1.12f, 0f), new Vector3(0.14f, 0.58f, 0.16f), shirt);

            // Голова + кепка
            _headPivot = new GameObject("HeadPivot").transform;
            _headPivot.SetParent(parent, false);
            _headPivot.localPosition = new Vector3(0f, 1.56f, 0f);
            MakePart(_headPivot, PrimitiveType.Cube, new Vector3(0f, 0.12f, 0f), new Vector3(0.30f, 0.30f, 0.30f), skin);
            MakePart(_headPivot, PrimitiveType.Cube, new Vector3(0f, 0.29f, 0.04f), new Vector3(0.32f, 0.09f, 0.36f), cap);
        }

        private void MakePart(Transform parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(type);
            var col = go.GetComponent<Collider>();
            if (col != null) Object.Destroy(col);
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

            string display = string.IsNullOrEmpty(st.HoldingItemName)
                ? st.Name
                : $"{st.Name}\n[{st.HoldingItemName}]";
            if (_nameTag != null && _lastDisplay != display)
            {
                _lastDisplay = display;
                _nameTag.text = display;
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
                float targetScaleY = _targetCrouch ? 0.65f : 1.0f;
                Vector3 sc = _bodyPivot.localScale;
                sc.y = Mathf.Lerp(sc.y, targetScaleY, dt * 14f);
                _bodyPivot.localScale = sc;
            }

            if (_headPivot != null)
                _headPivot.localRotation = Quaternion.Euler(_targetPitch, 0f, 0f);
        }

        public void Destroy()
        {
            if (Root != null)
            {
                Object.Destroy(Root);
                Root = null;
            }
            _headPivot = null;
            _bodyPivot = null;
            _nameTag = null;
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
