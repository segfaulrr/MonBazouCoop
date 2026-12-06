using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace MonBazouCoop
{
    public class SleepingBagManager
    {
        public bool HasLocalBag { get; private set; }
        public Vector3 LocalBagPos { get; private set; }
        public float LocalBagYaw { get; private set; }
        public bool LocalSleeping { get; private set; }

        private GameObject _localBagGo;
        private GameObject _remoteBagGo;
        private Mesh _cachedMesh;
        private Material _cachedMat;

        private void EnsureAssetsLoaded()
        {
            if (_cachedMesh != null && _cachedMat != null) return;

            string assetsDir = Path.Combine(Paths.PluginPath, "MonBazouCoop_Assets");
            string objPath = Path.Combine(assetsDir, "sleeping_bag.obj");
            string texPath = Path.Combine(assetsDir, "sleeping_bag.png");

            try
            {
                if (File.Exists(objPath))
                    _cachedMesh = LoadObjMesh(objPath);
            }
            catch { }

            if (_cachedMesh == null)
                _cachedMesh = BuildFallbackMesh();

            _cachedMat = new Material(Shader.Find("Standard"));
            _cachedMat.color = Color.white;
            try
            {
                if (File.Exists(texPath))
                {
                    byte[] bytes = File.ReadAllBytes(texPath);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (ImageConversion.LoadImage(tex, bytes))
                        _cachedMat.mainTexture = tex;
                }
                else
                {
                    _cachedMat.color = new Color(0.18f, 0.42f, 0.25f);
                }
            }
            catch
            {
                _cachedMat.color = new Color(0.18f, 0.42f, 0.25f);
            }
        }

        private GameObject CreateBagObject(string name, bool withCollider)
        {
            EnsureAssetsLoaded();
            var go = new GameObject(name);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _cachedMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _cachedMat;

            if (withCollider)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3(0f, 0.14f, 0f);
                bc.size = new Vector3(0.95f, 0.32f, 2.05f);
            }
            return go;
        }

        public void PlaceOrMoveLocalBag(Transform playerTr)
        {
            if (playerTr == null || LocalSleeping) return;

            Vector3 probe = playerTr.position + playerTr.forward * 1.55f + Vector3.up * 1.2f;
            Vector3 finalPos = playerTr.position + playerTr.forward * 1.55f;
            if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 4.0f, ~0, QueryTriggerInteraction.Ignore))
                finalPos = hit.point + Vector3.up * 0.02f;

            LocalBagPos = finalPos;
            LocalBagYaw = playerTr.eulerAngles.y;
            HasLocalBag = true;

            if (_localBagGo == null)
                _localBagGo = CreateBagObject("MonBazouCoop_LocalSleepingBag", true);

            _localBagGo.SetActive(true);
            _localBagGo.transform.position = LocalBagPos;
            _localBagGo.transform.rotation = Quaternion.Euler(0f, LocalBagYaw, 0f);
        }

        public void PickUpLocalBag(Gameplay gameplay)
        {
            if (LocalSleeping)
                ExitSleep(gameplay);

            HasLocalBag = false;
            if (_localBagGo != null)
                _localBagGo.SetActive(false);
        }

        public void EnterSleep(Gameplay gameplay)
        {
            if (!HasLocalBag || LocalSleeping) return;
            LocalSleeping = true;
            try
            {
                if (gameplay?.PlayerWalking != null)
                {
                    gameplay.PlayerWalking.transform.position = LocalBagPos + Vector3.up * 0.35f;
                }
                gameplay?.PlayerControl_Disable();
            }
            catch { }
        }

        public void ExitSleep(Gameplay gameplay)
        {
            if (!LocalSleeping) return;
            LocalSleeping = false;
            try
            {
                gameplay?.PlayerControl_Enable();
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            catch { }
        }

        public bool IsLookingAtLocalBag()
        {
            if (!HasLocalBag || _localBagGo == null || !_localBagGo.activeInHierarchy || Camera.main == null)
                return false;

            Ray ray = new Ray(Camera.main.transform.position, Camera.main.transform.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, 3.6f, ~0, QueryTriggerInteraction.Ignore))
                return hit.collider != null && hit.collider.gameObject == _localBagGo;
            return false;
        }

        public void UpdateRemoteBag(bool hasBag, Vector3 pos, float yaw)
        {
            if (!hasBag)
            {
                if (_remoteBagGo != null && _remoteBagGo.activeSelf)
                    _remoteBagGo.SetActive(false);
                return;
            }

            if (_remoteBagGo == null)
                _remoteBagGo = CreateBagObject("MonBazouCoop_RemoteSleepingBag", false);

            if (!_remoteBagGo.activeSelf)
                _remoteBagGo.SetActive(true);

            _remoteBagGo.transform.position = Vector3.Lerp(_remoteBagGo.transform.position, pos, Time.deltaTime * 16f);
            _remoteBagGo.transform.rotation = Quaternion.Slerp(_remoteBagGo.transform.rotation, Quaternion.Euler(0f, yaw, 0f), Time.deltaTime * 16f);
        }

        public void DestroyAll()
        {
            LocalSleeping = false;
            HasLocalBag = false;
            if (_localBagGo != null) { UnityEngine.Object.Destroy(_localBagGo); _localBagGo = null; }
            if (_remoteBagGo != null) { UnityEngine.Object.Destroy(_remoteBagGo); _remoteBagGo = null; }
        }

        private static Mesh BuildFallbackMesh()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var m = UnityEngine.Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            UnityEngine.Object.Destroy(go);
            var verts = m.vertices;
            for (int i = 0; i < verts.Length; i++)
                verts[i] = new Vector3(verts[i].x * 0.9f, (verts[i].y + 0.5f) * 0.18f, verts[i].z * 1.95f);
            m.vertices = verts;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        private static Mesh LoadObjMesh(string path)
        {
            var srcVerts = new List<Vector3>();
            var srcUvs = new List<Vector2>();
            var srcNorms = new List<Vector3>();

            var outVerts = new List<Vector3>();
            var outUvs = new List<Vector2>();
            var outNorms = new List<Vector3>();
            var tris = new List<int>();
            var vertCache = new Dictionary<string, int>();

            foreach (string rawLine in File.ReadLines(path))
            {
                string line = rawLine.Trim();
                if (line.Length == 0 || line[0] == '#') continue;

                string[] parts = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                if (parts[0] == "v" && parts.Length >= 4)
                {
                    srcVerts.Add(new Vector3(
                        ParseF(parts[1]),
                        ParseF(parts[2]),
                        ParseF(parts[3])));
                }
                else if (parts[0] == "vt" && parts.Length >= 3)
                {
                    srcUvs.Add(new Vector2(ParseF(parts[1]), ParseF(parts[2])));
                }
                else if (parts[0] == "vn" && parts.Length >= 4)
                {
                    srcNorms.Add(new Vector3(ParseF(parts[1]), ParseF(parts[2]), ParseF(parts[3])));
                }
                else if (parts[0] == "f" && parts.Length >= 4)
                {
                    int[] faceIndices = new int[parts.Length - 1];
                    for (int i = 1; i < parts.Length; i++)
                    {
                        string token = parts[i];
                        if (!vertCache.TryGetValue(token, out int idx))
                        {
                            string[] sub = token.Split('/');
                            int vi = int.Parse(sub[0], CultureInfo.InvariantCulture) - 1;
                            Vector3 v = (vi >= 0 && vi < srcVerts.Count) ? srcVerts[vi] : Vector3.zero;
                            Vector2 uv = Vector2.zero;
                            if (sub.Length > 1 && int.TryParse(sub[1], out int ti) && ti - 1 >= 0 && ti - 1 < srcUvs.Count)
                                uv = srcUvs[ti - 1];
                            Vector3 n = Vector3.up;
                            if (sub.Length > 2 && int.TryParse(sub[2], out int ni) && ni - 1 >= 0 && ni - 1 < srcNorms.Count)
                                n = srcNorms[ni - 1];

                            idx = outVerts.Count;
                            outVerts.Add(v);
                            outUvs.Add(uv);
                            outNorms.Add(n);
                            vertCache[token] = idx;
                        }
                        faceIndices[i - 1] = idx;
                    }

                    for (int i = 1; i < faceIndices.Length - 1; i++)
                    {
                        tris.Add(faceIndices[0]);
                        tris.Add(faceIndices[i]);
                        tris.Add(faceIndices[i + 1]);
                    }
                }
            }

            var mesh = new Mesh { name = "SleepingBag_OBJ" };
            mesh.SetVertices(outVerts);
            mesh.SetUVs(0, outUvs);
            mesh.SetNormals(outNorms);
            mesh.SetTriangles(tris, 0);
            if (srcNorms.Count == 0) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static float ParseF(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }
}
