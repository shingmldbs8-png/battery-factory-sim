// 심을 따라 감기는 전극과 분리막. 풀리는 띠와 나선을 같은 단면으로 잇는다.
using UnityEngine;
using UnityEngine.Rendering;

namespace BatteryFactory.App
{
    public sealed class SpiralMesh
    {
        // 화면용 값. 네 겹 × (14바퀴 × 22칸 + 끝 16칸 + 공급 176칸) × 8삼각형.
        const int Steps = 22, FeedSteps = 176, Ring = 8;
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
            int capacity = feed ? FeedSteps : Steps * WorkpieceSpec.MaxShownTurns + 16;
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

        // 네 겹의 각도 칸을 맞춘다. 접점 부근은 원을 따라가고 반대쪽에서 한 겹 안으로 들어간다.
        public void Wind(Vector3 origin, in CylinderPath path, float fraction, float layer, float width,
                         float height, float cone, float rotation = 0f, float entry = 0f)
        {
            Begin();
            float turns = path.TurnsAt(fraction);
            if (turns <= 0f) { Upload(); return; }
            float pitch = WinderLayout.Pack(path, fraction);
            const float turn = 2f*Mathf.PI, step = turn/Steps;
            float start = entry-rotation, end = entry + turns*turn;
            float a = start;
            for (int i = 0; ; i++)
            {
                float loss = a <= entry ? 0f : (a-entry - (Mathf.Sin(a)-Mathf.Sin(entry)))/turn;
                float left = Mathf.Max(0f, turns-loss);
                float r = path.CoreRadius + (left+layer)*pitch;
                var radial = new Vector3(Mathf.Sin(a+rotation), 0f, -Mathf.Cos(a+rotation));
                Section(origin + radial * r + Vector3.up * (cone * left/turns), radial, width * pitch * .5f,
                    height, -Mathf.PI * (r + path.CoreRadius) * left);
                if (a >= end) break;
                // 첫 현은 짧게 두어 입구 직선과의 방향 차이를 1도 안으로 맞춘다.
                float next = i == 0 ? start+.02f : (Mathf.FloorToInt(a/step+.0001f)+1)*step;
                a = Mathf.Min(end, next);
            }
            Upload();
        }

        public void Feed(in WinderLayout.Run run, float end, float sag, float y, float height,
                         float width, float cone, float travel)
        {
            Begin();
            int n = run.Stations(end, stations);
            for (int i = 0; i < n; i++)
            {
                float s = stations[i];
                var pt = run.Sample(s, sag);
                // 무대 위는 계산 좌표의 -z, 앞뒤 방향은 y다.
                float shift = run.Shift(s, cone);
                var right = new Vector3(-pt.Dir.y, 0f, -pt.Dir.x);
                Section(new Vector3(pt.Pos.x, y+shift, -pt.Pos.y), right, width*.5f, height, s-travel);
            }
            Upload();
        }

        public void Feed(WebPath p, float end, float mergeStart, float mergeEnd, float shift, float sag,
                         float y, float height, float width, float cone, float travel)
        {
            Begin();
            int n = p.Stations(0f, end, stations, .145f, .039f);
            for (int i = 0; i < n; i++)
            {
                float s = stations[i];
                var pt = p.At(s);
                float u = Mathf.InverseLerp(mergeStart, mergeEnd, pt.Pos.x);
                float blend = u*u*(3f - 2f*u);
                // 무대 위쪽은 계산 좌표의 -z. 띠 폭 방향인 y는 정렬 오차에만 쓴다.
                float z = -pt.Pos.y + shift * blend + sag * Mathf.Sin(u * Mathf.PI);
                pt.Dir.y -= (shift*6f*u*(1f-u) + sag*Mathf.PI*Mathf.Cos(u*Mathf.PI)) *
                    (u > 0f && u < 1f ? pt.Dir.x / (mergeEnd - mergeStart) : 0f);
                var right = new Vector3(-pt.Dir.y, 0f, -pt.Dir.x).normalized;
                Section(new Vector3(pt.Pos.x, y + cone * blend, z), right, width * .5f, height, s - travel);
            }
            Upload();
        }

        public void Dispose() => FactoryLine.Kill(mesh);
    }
}
