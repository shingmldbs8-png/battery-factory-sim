// 세로로 선 전극과 분리막. 풀리는 띠와 나선을 같은 단면으로 잇는다.
using UnityEngine;
using UnityEngine.Rendering;

namespace BatteryFactory.App
{
    public sealed class SpiralMesh
    {
        // 화면용 값. 네 겹 × (14바퀴 × 20칸 + 공급 80칸) × 8삼각형.
        const int Steps = 20, FeedSteps = 80, Ring = 8;
        struct Vertex
        {
            public Vector3 Position, Normal;
            public Vector4 Tangent;
            public Vector2 Uv;
        }

        readonly Vertex[] vertices;
        readonly float[] stations = new float[FeedSteps + 1];
        readonly Mesh mesh;
        readonly Transform root;
        Vector3 low, high;
        int count;
        public Mesh Mesh => mesh;
        public bool On { set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); } }

        public SpiralMesh(Transform parent, string name, Material mat, Color color, bool feed = false)
        {
            var go = new GameObject(name);
            root = go.transform;
            root.SetParent(parent, false);
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            var props = new MaterialPropertyBlock();
            props.SetColor("_BaseColor", color);
            props.SetColor("_Color", color);
            renderer.SetPropertyBlock(props);
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            int capacity = feed ? FeedSteps : Steps * WorkpieceSpec.MaxShownTurns;
            vertices = new Vertex[(capacity + 1) * Ring];
            var indices = new ushort[capacity * 24];
            int j = 0;
            for (int i = 0; i < capacity * Ring; i += 2)
            {
                indices[j++] = (ushort)i;
                indices[j++] = (ushort)(i + 1);
                indices[j++] = (ushort)(i + Ring);
                indices[j++] = (ushort)(i + Ring);
                indices[j++] = (ushort)(i + 1);
                indices[j++] = (ushort)(i + Ring + 1);
            }
            mesh.SetVertexBufferParams(vertices.Length,
                new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.Float32, 3),
                new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4),
                new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
            mesh.SetIndexBufferParams(indices.Length, IndexFormat.UInt16);
            mesh.SetIndexBufferData(indices, 0, 0, indices.Length);
            mesh.subMeshCount = 1;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        void Begin()
        {
            count = 0;
            low = Vector3.positiveInfinity;
            high = Vector3.negativeInfinity;
        }

        void Pair(Vector3 a, Vector3 b, Vector3 normal, Vector4 tangent, float u)
        {
            vertices[count++] = new Vertex { Position = a, Normal = normal, Tangent = tangent, Uv = new Vector2(u, a.y) };
            vertices[count++] = new Vertex { Position = b, Normal = normal, Tangent = tangent, Uv = new Vector2(u, b.y) };
        }

        // 진행 방향의 오른쪽 면, 왼쪽 면, 위, 아래. 모서리의 법선을 따로 둔다.
        void Section(Vector3 center, Vector3 right, float half, float height, float u)
        {
            var a = center + right * half;
            var b = center - right * half;
            var up = Vector3.up * height;
            var tangent = new Vector4(-right.z, 0f, right.x, 1f);
            Pair(a, a + up, right, tangent, u);
            Pair(b + up, b, -right, tangent, u);
            Pair(a + up, b + up, Vector3.up, tangent, u);
            Pair(b, a, Vector3.down, tangent, u);
            low = Vector3.Min(low, Vector3.Min(a, b));
            high = Vector3.Max(high, Vector3.Max(a, b) + up);
        }

        void Upload()
        {
            On = count >= 2 * Ring;
            if (count < 2 * Ring) return;
            const MeshUpdateFlags flags = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
            mesh.SetVertexBufferData(vertices, 0, 0, count, 0, flags);
            var bounds = new Bounds();
            bounds.SetMinMax(low, high);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, (count / Ring - 1) * 24)
                { vertexCount = count, bounds = bounds }, flags);
            mesh.bounds = bounds;
        }

        // 바깥 접점에서 심으로 거슬러 간다. 마지막 한 겹의 폭까지 포함해 외경을 맞춘다.
        public void Wind(Vector3 origin, in CylinderPath path, float fraction, float layer, float width,
                         float height, float cone, float rotation = 0f)
        {
            Begin();
            float turns = path.TurnsAt(fraction), angle = path.Angle(fraction);
            int n = Mathf.Min(Mathf.CeilToInt(turns * Steps), vertices.Length / Ring - 1);
            float pitch = (path.Radius(fraction) - path.CoreRadius) / (turns + 1f);
            for (int i = 0; i <= n && n > 0; i++)
            {
                float f = 1f - (float)i / n, a = angle * (1f - f) + rotation;
                var radial = new Vector3(Mathf.Sin(a), 0f, -Mathf.Cos(a));
                float r = path.CoreRadius + (turns * f + layer) * pitch;
                Section(origin + radial * r + Vector3.up * (cone * f), radial, width * pitch * 0.5f,
                    height, -Mathf.PI * (r + path.CoreRadius) * turns * f);
            }
            Upload();
        }

        // 안내 롤 뒤에서 네 띠가 한 접선으로 모인다. 처짐과 정렬 편차도 접점에서 연속이다.
        public void Feed(WebPath p, float end, float mergeStart, float mergeEnd, float shift, float sag,
                         float y, float height, float width, float cone, float travel)
        {
            Begin();
            int n = p.Stations(0f, end, stations, 0.16f, 0.045f);
            for (int i = 0; i < n; i++)
            {
                float s = stations[i];
                var pt = p.At(s);
                float u = Mathf.InverseLerp(mergeStart, mergeEnd, pt.Pos.x);
                float blend = u * u * (3f - 2f * u);
                float slope = shift * 6f * u * (1f - u) / (mergeEnd - mergeStart);
                var right = new Vector3(pt.Dir.y + slope, 0f, -pt.Dir.x).normalized;
                float drop = sag * Mathf.Sin(u * Mathf.PI);
                Section(new Vector3(pt.Pos.x, y - drop + cone * blend, pt.Pos.y + shift * blend),
                    right, width * 0.5f, height, s - travel);
            }
            Upload();
        }

        public void Dispose() => FactoryLine.Kill(mesh);
    }
}
