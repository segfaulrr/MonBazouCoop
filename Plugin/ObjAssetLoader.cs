using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using BepInEx;
using UnityEngine;

namespace MonBazouCoop
{
    public static class ObjAssetLoader
    {
        public static Mesh LoadObj(string fileName)
        {
            string path = Path.Combine(Paths.PluginPath, "MonBazouCoop_Assets", fileName);
            if (!File.Exists(path)) return null;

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
                    srcVerts.Add(new Vector3(ParseF(parts[1]), ParseF(parts[2]), ParseF(parts[3])));
                else if (parts[0] == "vt" && parts.Length >= 3)
                    srcUvs.Add(new Vector2(ParseF(parts[1]), ParseF(parts[2])));
                else if (parts[0] == "vn" && parts.Length >= 4)
                    srcNorms.Add(new Vector3(ParseF(parts[1]), ParseF(parts[2]), ParseF(parts[3])));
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

            var mesh = new Mesh { name = fileName };
            mesh.SetVertices(outVerts);
            mesh.SetUVs(0, outUvs);
            mesh.SetNormals(outNorms);
            mesh.SetTriangles(tris, 0);
            if (srcNorms.Count == 0) mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Material LoadTextureMaterial(string texFileName, Color fallbackColor)
        {
            var mat = new Material(Shader.Find("Standard"));
            mat.color = Color.white;
            try
            {
                string path = Path.Combine(Paths.PluginPath, "MonBazouCoop_Assets", texFileName);
                if (File.Exists(path))
                {
                    byte[] bytes = File.ReadAllBytes(path);
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                    if (ImageConversion.LoadImage(tex, bytes))
                    {
                        mat.mainTexture = tex;
                        return mat;
                    }
                }
            }
            catch { }
            mat.color = fallbackColor;
            return mat;
        }

        private static float ParseF(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }
}
