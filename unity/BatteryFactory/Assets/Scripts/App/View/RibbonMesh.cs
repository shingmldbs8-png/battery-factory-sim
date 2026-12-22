// 길(WebPath)을 따라 휘는 띠 한 겹 (docs/design/13_visual_pilot.md 13.4).
// 정점 배열을 한 번만 만들고 계속 고쳐 쓴다 (재생 중 새 메모리를 만들지 않음, IT-83).
using UnityEngine;
using UnityEngine.Rendering;

namespace BatteryFactory.App
{
    public sealed class RibbonMesh
    {
        /// <summary>길이 방향 최대 점 수.</summary>
        public const int MaxStations = 128;
        const int Ring = 8;   // 윗면 2 · 아랫면 2 · 앞면 2 · 뒷면 2

        struct Vert
        {
            public Vector3 Pos, Nor;
            public Vector4 Tan;
            public Vector2 Uv;
        }

        // 정점 버퍼는 늘 최대 크기로 두고, 쓰는 만큼만 채운다 (띠가 길어졌다 짧아져도 버퍼를 다시 만들지 않는다)
        readonly Vert[] verts = new Vert[MaxStations * Ring + 8];
        static readonly float[] stations = new float[MaxStations];
        readonly Mesh mesh;
        public readonly Transform T;
        public readonly MeshRenderer R;
        static MaterialPropertyBlock mpb;

        public int Count { get; private set; }
        public Mesh Mesh => mesh;

        public RibbonMesh(Transform parent, string name, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            T = go.transform;
            R = go.AddComponent<MeshRenderer>();
            R.sharedMaterial = mat;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            var idx = new ushort[12 + (MaxStations - 1) * 24];
            int k = 0;
            // 양 끝 뚜껑: 정점 0~3 앞끝, 4~7 뒤끝
            foreach (int q in new[] { 0, 1, 2, 2, 1, 3, 4, 6, 5, 5, 6, 7 }) idx[k++] = (ushort)q;
            for (int i = 0; i + 1 < MaxStations; i++)
                for (int f = 0; f < 4; f++)
                {
                    int a = 8 + i * Ring + f * 2, b = a + 1, c = a + Ring, d = c + 1;
                    idx[k++] = (ushort)a; idx[k++] = (ushort)b; idx[k++] = (ushort)c;
                    idx[k++] = (ushort)c; idx[k++] = (ushort)b; idx[k++] = (ushort)d;
                }
            mesh.SetVertexBufferParams(verts.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetVertexBufferData(verts, 0, 0, verts.Length);
            mesh.SetIndexBufferParams(idx.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(idx, 0, 0, idx.Length);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>한 겹의 두께를 정하는 방법. 가운데선에서 법선 방향으로 lo ~ hi.</summary>
        public struct Layer
        {
            public float Lo, Hi;
            /// <summary>압착 롤 앞에서 두꺼운 코팅이 틈에서 얇아지는 띠: +1 윗면 코팅, -1 아랫면 코팅, 0 해당 없음.</summary>
            public int Nip;
            public float Before, After;
            /// <summary>가장자리 버: 높이. 자리마다 들쭉날쭉하고 띠와 함께 움직인다.</summary>
            public float Burr;
        }

        /// <summary>길의 s0~s1을 z0~z1 폭으로 그린다. travel은 띠가 지금까지 움직인 거리(무늬가 함께 흐른다).</summary>
        public void Shape(WebPath path, float s0, float s1, float z0, float z1, in Layer layer, float travel, float lineStep = 0.25f)
        {
            int n = path.Stations(s0, s1, stations, 0.14f, lineStep);
            Count = n;
            bool on = n >= 2 && z1 - z0 > 1e-4f;
            if (T.gameObject.activeSelf != on) T.gameObject.SetActive(on);
            if (!on) return;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (int i = 0; i < n; i++)
            {
                float s = stations[i];
                var p = path.At(s);
                float lo = layer.Lo, hi = layer.Hi;
                if (layer.Nip != 0)
                {
                    float h = SlitLayout.CoatAt(p.Pos.x, layer.Before, layer.After);
                    if (layer.Nip > 0) hi = lo + h; else lo = hi - h;
                }
                if (layer.Burr > 0f) hi += layer.Burr * Jag((s - travel) * 26f);
                Vector2 nn = p.Normal, a = p.Pos + nn * lo, b = p.Pos + nn * hi;
                Vector3 up = new Vector3(nn.x, nn.y, 0f), t = new Vector3(p.Dir.x, p.Dir.y, 0f);
                int v = 8 + i * Ring;
                float u = s - travel;
                Put(v, b, z0, up, t, u, z0); Put(v + 1, b, z1, up, t, u, z1);
                Put(v + 2, a, z1, -up, t, u, z1); Put(v + 3, a, z0, -up, t, u, z0);
                Put(v + 4, a, z0, Vector3.back, t, u, lo); Put(v + 5, b, z0, Vector3.back, t, u, hi);
                Put(v + 6, b, z1, Vector3.forward, t, u, hi); Put(v + 7, a, z1, Vector3.forward, t, u, lo);
                if (i == 0 || i == n - 1)
                {
                    int c = i == 0 ? 0 : 4;
                    var cn = i == 0 ? -t : t;
                    Put(c, a, z0, cn, Vector3.forward, z0, lo); Put(c + 1, a, z1, cn, Vector3.forward, z1, lo);
                    Put(c + 2, b, z0, cn, Vector3.forward, z0, hi); Put(c + 3, b, z1, cn, Vector3.forward, z1, hi);
                }
                min = Vector3.Min(min, Vector3.Min(new Vector3(a.x, a.y, z0), new Vector3(b.x, b.y, z0)));
                max = Vector3.Max(max, Vector3.Max(new Vector3(a.x, a.y, z1), new Vector3(b.x, b.y, z1)));
            }
            int used = 8 + n * Ring;
            const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
            mesh.SetVertexBufferData(verts, 0, 0, used, 0, Quiet);
            var sub = new SubMeshDescriptor(0, 12 + (n - 1) * 24) { vertexCount = used };
            var b2 = new Bounds();
            b2.SetMinMax(min, max);
            sub.bounds = b2;
            mesh.SetSubMesh(0, sub, Quiet);
            mesh.bounds = b2;
        }

        void Put(int i, Vector2 p, float z, Vector3 n, Vector3 t, float u, float v)
        {
            verts[i].Pos = new Vector3(p.x, p.y, z);
            verts[i].Nor = n;
            verts[i].Tan = new Vector4(t.x, t.y, t.z, -1f);
            verts[i].Uv = new Vector2(u, v);
        }

        /// <summary>들쭉날쭉한 높이 (0~1). 대부분 낮고 가끔 솟는다.</summary>
        static float Jag(float x)
        {
            float a = Mathf.PerlinNoise(x, 0.37f), b = Mathf.PerlinNoise(x * 0.31f, 7.1f);
            return Mathf.Clamp01(a * a * 1.3f) * Mathf.Clamp01(0.35f + b);
        }

        public void Paint(Color c, float smooth, float metal)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            R.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetFloat("_Smoothness", smooth);
            mpb.SetFloat("_Metallic", metal);
            R.SetPropertyBlock(mpb);
        }

        public bool On { set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }
        public void Dispose() => FactoryLine.Kill(mesh);
    }
}
