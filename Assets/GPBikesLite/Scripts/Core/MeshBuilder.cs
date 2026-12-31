using System.Collections.Generic;
using UnityEngine;

namespace GPBikesLite
{
    /// <summary>
    /// Tiny mesh construction helper used to build the whole circuit scenery
    /// (merged static geometry = few draw calls, works on mobile) without
    /// any external models/textures.
    /// </summary>
    public class MeshBuilder
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<Vector3> Normals = new List<Vector3>();
        public readonly List<Vector2> Uvs = new List<Vector2>();
        public readonly List<Color> Colors = new List<Color>();
        public readonly List<int> Triangles = new List<int>();

        public bool UseColor = true;

        void AddVert(Vector3 p, Vector3 n, Vector2 uv, Color c)
        {
            Vertices.Add(p); Normals.Add(n); Uvs.Add(uv); Colors.Add(c);
        }

        public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col)
        {
            // a-b-c-d ordered around the quad
            int i0 = Vertices.Count;
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.up; else n.Normalize();
            AddVert(a, n, new Vector2(0, 0), col);
            AddVert(b, n, new Vector2(1, 0), col);
            AddVert(c, n, new Vector2(1, 1), col);
            AddVert(d, n, new Vector2(0, 1), col);
            Triangles.Add(i0); Triangles.Add(i0 + 1); Triangles.Add(i0 + 2);
            Triangles.Add(i0); Triangles.Add(i0 + 2); Triangles.Add(i0 + 3);
        }

        public void AddQuadUV(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color col, Vector2 uvA, Vector2 uvB, Vector2 uvC, Vector2 uvD)
        {
            int i0 = Vertices.Count;
            Vector3 n = Vector3.Cross(b - a, d - a);
            if (n.sqrMagnitude < 1e-8f) n = Vector3.up; else n.Normalize();
            AddVert(a, n, uvA, col); AddVert(b, n, uvB, col);
            AddVert(c, n, uvC, col); AddVert(d, n, uvD, col);
            Triangles.Add(i0); Triangles.Add(i0 + 1); Triangles.Add(i0 + 2);
            Triangles.Add(i0); Triangles.Add(i0 + 2); Triangles.Add(i0 + 3);
        }

        /// <summary>Axis aligned (in local space) box, transformed by matrix.</summary>
        public void AddBox(Matrix4x4 m, Vector3 size, Color col)
        {
            Vector3 h = size * 0.5f;
            Vector3[] corners =
            {
                new Vector3(-h.x,-h.y,-h.z), new Vector3(h.x,-h.y,-h.z), new Vector3(h.x,h.y,-h.z), new Vector3(-h.x,h.y,-h.z),
                new Vector3(-h.x,-h.y,h.z),  new Vector3(h.x,-h.y,h.z),  new Vector3(h.x,h.y,h.z),  new Vector3(-h.x,h.y,h.z)
            };
            int[][] faces =
            {
                new[]{0,1,2,3}, new[]{5,4,7,6}, new[]{4,0,3,7},
                new[]{1,5,6,2}, new[]{3,2,6,7}, new[]{4,5,1,0}
            };
            for (int f = 0; f < faces.Length; f++)
            {
                Vector3 a = m.MultiplyPoint(corners[faces[f][0]]);
                Vector3 b = m.MultiplyPoint(corners[faces[f][1]]);
                Vector3 c = m.MultiplyPoint(corners[faces[f][2]]);
                Vector3 d = m.MultiplyPoint(corners[faces[f][3]]);
                AddQuad(a, b, c, d, col);
            }
        }

        public void AddBox(Vector3 center, Vector3 size, Quaternion rot, Color col)
        {
            AddBox(Matrix4x4.TRS(center, rot, Vector3.one), size, col);
        }

        /// <summary>Cylinder along local Y, transformed by matrix. radiusTop may differ (cones).</summary>
        public void AddCylinder(Matrix4x4 m, float rBottom, float rTop, float height, int seg, Color col, bool caps = true)
        {
            float hh = height * 0.5f;
            for (int i = 0; i < seg; i++)
            {
                float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * rBottom, -hh, Mathf.Sin(a0) * rBottom);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * rBottom, -hh, Mathf.Sin(a1) * rBottom);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * rTop, hh, Mathf.Sin(a0) * rTop);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * rTop, hh, Mathf.Sin(a1) * rTop);
                AddQuad(m.MultiplyPoint(b0), m.MultiplyPoint(b1), m.MultiplyPoint(t1), m.MultiplyPoint(t0), col);
                if (caps)
                {
                    Vector3 cb = m.MultiplyPoint(new Vector3(0, -hh, 0));
                    Vector3 ct = m.MultiplyPoint(new Vector3(0, hh, 0));
                    // bottom cap (down facing)
                    int ib = Vertices.Count;
                    Vector3 nb = m.MultiplyVector(Vector3.down);
                    AddVert(cb, nb, new Vector2(0.5f, 0.5f), col);
                    AddVert(m.MultiplyPoint(b1), nb, new Vector2(0, 0), col);
                    AddVert(m.MultiplyPoint(b0), nb, new Vector2(1, 0), col);
                    Triangles.Add(ib); Triangles.Add(ib + 1); Triangles.Add(ib + 2);
                    Vector3 nt = m.MultiplyVector(Vector3.up);
                    int it = Vertices.Count;
                    AddVert(ct, nt, new Vector2(0.5f, 0.5f), col);
                    AddVert(m.MultiplyPoint(t0), nt, new Vector2(1, 1), col);
                    AddVert(m.MultiplyPoint(t1), nt, new Vector2(0, 1), col);
                    Triangles.Add(it); Triangles.Add(it + 1); Triangles.Add(it + 2);
                }
            }
        }

        public void AddSphere(Matrix4x4 m, float radius, int seg, int rings, Color col)
        {
            for (int r = 0; r < rings; r++)
            {
                float p0 = -Mathf.PI * 0.5f + Mathf.PI * r / rings;
                float p1 = -Mathf.PI * 0.5f + Mathf.PI * (r + 1) / rings;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 v00 = new Vector3(Mathf.Cos(p0) * Mathf.Cos(a0), Mathf.Sin(p0), Mathf.Cos(p0) * Mathf.Sin(a0)) * radius;
                    Vector3 v10 = new Vector3(Mathf.Cos(p0) * Mathf.Cos(a1), Mathf.Sin(p0), Mathf.Cos(p0) * Mathf.Sin(a1)) * radius;
                    Vector3 v11 = new Vector3(Mathf.Cos(p1) * Mathf.Cos(a1), Mathf.Sin(p1), Mathf.Cos(p1) * Mathf.Sin(a1)) * radius;
                    Vector3 v01 = new Vector3(Mathf.Cos(p1) * Mathf.Cos(a0), Mathf.Sin(p1), Mathf.Cos(p1) * Mathf.Sin(a0)) * radius;
                    AddQuad(m.MultiplyPoint(v00), m.MultiplyPoint(v10), m.MultiplyPoint(v11), m.MultiplyPoint(v01), col);
                }
            }
        }

        public GameObject Build(string name, Material mat, Transform parent = null, bool addCollider = false)
        {
            Mesh mesh = new Mesh();
            mesh.name = name;
            mesh.vertices = Vertices.ToArray();
            mesh.normals = Normals.ToArray();
            mesh.uv = Uvs.ToArray();
            if (UseColor) mesh.colors = Colors.ToArray();
            mesh.triangles = Triangles.ToArray();
            mesh.RecalculateBounds();

            GameObject go = new GameObject(name);
            MeshFilter mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            mr.receiveShadows = true;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            if (parent != null) go.transform.SetParent(parent, false);
            return go;
        }
    }

    /// <summary>Runtime texture factory (noise, checker, stripes...) - no assets needed.</summary>
    public static class TextureFactory
    {
        public static Material StdMat(Color color, float roughness = 0.85f, float metallic = 0f, Texture2D map = null, bool vertexColors = false)
        {
            Shader sh = Shader.Find("Standard");
            Material m = new Material(sh);
            m.color = color;
            if (map != null) m.mainTexture = map;
            m.SetFloat("_Glossiness", 1f - roughness);
            m.SetFloat("_Metallic", metallic);
            if (vertexColors) m.EnableKeyword("_VERTEXCOLOR_ON");
            return m;
        }

        public static Texture2D NoiseTexture(int size, Color baseCol, Color[] speckles, int speckleCount, int seed = 1)
        {
            System.Random rng = new System.Random(seed);
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            Color[] px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = baseCol;
            for (int i = 0; i < speckleCount; i++)
            {
                int cx = rng.Next(size), cy = rng.Next(size);
                int r = rng.Next(1, 4);
                Color c = speckles[rng.Next(speckles.Length)];
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        int xx = (cx + x + size) % size, yy = (cy + y + size) % size;
                        px[yy * size + xx] = Color.Lerp(baseCol, c, 0.5f);
                    }
            }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            return tex;
        }

        public static Texture2D AsphaltTexture()
        {
            int s = 256;
            Texture2D tex = NoiseTexture(s, new Color(0.16f, 0.16f, 0.17f),
                new[] { new Color(0.24f, 0.24f, 0.25f), new Color(0.10f, 0.10f, 0.11f), new Color(0.20f, 0.19f, 0.17f) }, 2600, 7);
            // white edge lines + darker rubbered centre groove, drawn across U (0..1 = across track)
            Color[] px = tex.GetPixels();
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    float u = x / (float)s;
                    Color c = px[y * s + x];
                    if (u < 0.035f || u > 0.965f) c = new Color(0.92f, 0.92f, 0.90f);
                    else if (u > 0.30f && u < 0.70f) c = Color.Lerp(c, new Color(0.07f, 0.07f, 0.08f), 0.55f);
                    px[y * s + x] = c;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        public static Texture2D CheckerTexture(int squares = 8)
        {
            int s = 128;
            Texture2D tex = new Texture2D(s, s);
            Color[] px = new Color[s * s];
            int cell = s / squares;
            for (int y = 0; y < s; y++)
                for (int x = 0; x < s; x++)
                {
                    bool black = ((x / cell) + (y / cell)) % 2 == 0;
                    px[y * s + x] = black ? Color.black : Color.white;
                }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        public static Texture2D CrowdTexture(int seed = 3)
        {
            Texture2D tex = new Texture2D(256, 128, TextureFormat.RGBA32, true);
            System.Random rng = new System.Random(seed);
            Color[] palette =
            {
                new Color(0.9f,0.9f,0.9f), new Color(0.8f,0.2f,0.2f), new Color(0.2f,0.3f,0.8f),
                new Color(0.95f,0.75f,0.2f), new Color(0.3f,0.7f,0.3f), new Color(0.9f,0.6f,0.3f)
            };
            Color[] px = new Color[256 * 128];
            for (int i = 0; i < px.Length; i++) px[i] = palette[rng.Next(palette.Length)];
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            return tex;
        }

        public static Texture2D CamoTexture()
        {
            int s = 256;
            Texture2D tex = new Texture2D(s, s, TextureFormat.RGBA32, true);
            Color[] grays = { new Color(0.13f,0.13f,0.14f), new Color(0.22f,0.22f,0.24f), new Color(0.30f,0.31f,0.33f), new Color(0.08f,0.08f,0.09f) };
            Color[] px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) px[i] = grays[0];
            System.Random rng = new System.Random(42);
            for (int b = 0; b < 90; b++)
            {
                int cx = rng.Next(s), cy = rng.Next(s), r = rng.Next(8, 34);
                Color c = grays[rng.Next(grays.Length)];
                for (int y = -r; y <= r; y++)
                    for (int x = -r; x <= r; x++)
                    {
                        float d = (x * x + y * y) / (float)(r * r);
                        if (d < 1f && rng.NextDouble() > d * 0.55)
                        {
                            int xx = (cx + x + s) % s, yy = (cy + y + s) % s;
                            px[yy * s + xx] = c;
                        }
                    }
            }
            tex.SetPixels(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.Apply();
            return tex;
        }

        public static Texture2D GradientSkyTexture()
        {
            Texture2D tex = new Texture2D(4, 128);
            Color[] px = new Color[4 * 128];
            Color horizon = new Color(0.98f, 0.87f, 0.70f);
            Color zenith = new Color(0.22f, 0.45f, 0.78f);
            for (int y = 0; y < 128; y++)
            {
                Color c = Color.Lerp(horizon, zenith, Mathf.Pow(y / 127f, 0.7f));
                for (int x = 0; x < 4; x++) px[y * 4 + x] = c;
            }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        public static Material UnlitMat(Color color, Texture2D map = null)
        {
            Material m = new Material(Shader.Find("Unlit/Texture"));
            m.color = color;
            if (map != null) m.mainTexture = map;
            return m;
        }
    }
}
