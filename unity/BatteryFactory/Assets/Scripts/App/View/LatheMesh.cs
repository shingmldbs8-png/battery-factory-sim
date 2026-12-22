// 축을 중심으로 돌려 만든 모양 (캔·캡·젤리롤 층). 앞쪽을 잘라 속을 보여줄 수 있다 (docs/design/14_cylindrical.md).
// 정점 배열을 한 번만 만들고 고쳐 쓴다. 값이 그대로면 다시 만들지 않는다.
using UnityEngine;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LatheMesh
    {
        readonly int maxPoints, sides;
        readonly Vector3[] verts, norms;
        readonly Mesh mesh;
        public readonly Transform T;
        public readonly MeshRenderer R;
        static MaterialPropertyBlock mpb;
        int key;
        bool shaped;

        public Mesh Mesh => mesh;

        /// <param name="maxPoints">단면 곡선의 최대 점 수 (끊긴 자리 포함).</param>
        public LatheMesh(Transform parent, string name, Material mat, int maxPoints, int sides = 48)
        {
            this.maxPoints = maxPoints;
            this.sides = sides;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            T = go.transform;
            R = go.AddComponent<MeshRenderer>();
            R.sharedMaterial = mat;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            // 구간마다 바깥 면과 안쪽 면, 양쪽 절단면, 그리고 양 끝을 잇는 띠 두 개
            int seg = maxPoints - 1, ring = sides + 1;
            int surf = (seg * 2 + 2) * 2 * ring, cut = seg * 2 * 4;
            verts = new Vector3[surf + cut];
            norms = new Vector3[surf + cut];
            var tris = new int[(seg * 2 + 2) * sides * 6 + seg * 2 * 6];
            int k = 0;
            for (int g = 0; g < seg * 2 + 2; g++)
                for (int s = 0; s < sides; s++)
                {
                    int a = g * 2 * ring + s, b = a + ring, c = a + 1, d = b + 1;
                    tris[k++] = a; tris[k++] = b; tris[k++] = c;
                    tris[k++] = c; tris[k++] = b; tris[k++] = d;
                }
            for (int q = 0; q < seg * 2; q++)
            {
                int a = surf + q * 4;
                tris[k++] = a; tris[k++] = a + 1; tris[k++] = a + 2;
                tris[k++] = a + 2; tris[k++] = a + 1; tris[k++] = a + 3;
            }
            mesh.indexFormat = verts.Length > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>
        /// 마주 보는 두 곡선(바깥·안쪽)을 돌려 두께가 있는 껍데기를 만든다. 진행 방향의 오른쪽이 바깥이다 (아래 가운데 → 옆 → 위).
        /// gap: 앞쪽(-z)을 잘라낸 각도(도). NaN 점은 곡선을 끊는다. shapeKey가 같으면 다시 만들지 않는다.
        /// </summary>
        public void Shape(int shapeKey, Vector2[] outer, Vector2[] inner, int count, float gap, float scale)
        {
            if (!T.gameObject.activeSelf) T.gameObject.SetActive(true);
            if (shaped && key == shapeKey) return;
            shaped = true;
            key = shapeKey;
            float a0 = (270f + gap * 0.5f) * Mathf.Deg2Rad, a1 = (270f - gap * 0.5f + 360f) * Mathf.Deg2Rad;
            int seg = maxPoints - 1, ring = sides + 1, surf = (seg * 2 + 2) * 2 * ring;
            Vector3 lo = Vector3.positiveInfinity, hi = Vector3.negativeInfinity;
            for (int i = 0; i < seg; i++)
            {
                bool on = i + 1 < count && !float.IsNaN(outer[i].x) && !float.IsNaN(outer[i + 1].x);
                Vector2 a = on ? outer[i] * scale : Vector2.zero, b = on ? outer[i + 1] * scale : Vector2.zero;
                Vector2 c = on ? inner[i] * scale : Vector2.zero, d = on ? inner[i + 1] * scale : Vector2.zero;
                Ring(i * 2, a, b, SmoothNormal(outer, i, count, on, 0), SmoothNormal(outer, i, count, on, 1), a0, a1);
                // 안쪽 면은 순서를 뒤집어 반대쪽을 보게 한다
                Ring(i * 2 + 1, d, c, -SmoothNormal(inner, i, count, on, 1), -SmoothNormal(inner, i, count, on, 0), a0, a1);
                bool open = on && gap > 0.5f;
                Cut(surf + i * 8, a, b, c, d, a0, open, true);
                Cut(surf + i * 8 + 4, a, b, c, d, a1, open, false);
                if (!on) continue;
                float r = Mathf.Max(Mathf.Max(a.x, b.x), Mathf.Max(c.x, d.x));
                lo = Vector3.Min(lo, new Vector3(-r, Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(c.y, d.y)), -r));
                hi = Vector3.Max(hi, new Vector3(r, Mathf.Max(Mathf.Max(a.y, b.y), Mathf.Max(c.y, d.y)), r));
            }
            // 곡선 양 끝의 두께 면
            Vector2 s0 = outer[0] * scale, s1 = inner[0] * scale, e0 = outer[count - 1] * scale, e1 = inner[count - 1] * scale;
            Ring(seg * 2, s1, s0, Right(s0 - s1), Right(s0 - s1), a0, a1);
            Ring(seg * 2 + 1, e0, e1, Right(e1 - e0), Right(e1 - e0), a0, a1);
            mesh.vertices = verts;
            mesh.normals = norms;
            var box = new Bounds();
            if (lo.x <= hi.x) box.SetMinMax(lo, hi);
            mesh.bounds = box;
        }

        static Vector2 Right(Vector2 d) => d.sqrMagnitude < 1e-14f ? Vector2.right : new Vector2(d.y, -d.x).normalized;

        /// <summary>구간 i의 앞(0)·뒤(1) 점 법선. 이웃 구간과 완만하게 이어지면 평균을 낸다.</summary>
        static Vector2 SmoothNormal(Vector2[] p, int i, int count, bool on, int end)
        {
            if (!on) return Vector2.right;
            var me = Right(p[i + 1] - p[i]);
            int j = end == 0 ? i - 1 : i + 1;
            if (j < 0 || j + 1 >= count || float.IsNaN(p[j].x) || float.IsNaN(p[j + 1].x) || (p[j + 1] - p[j]).sqrMagnitude < 1e-12f) return me;
            var you = Right(p[j + 1] - p[j]);
            return Vector2.Dot(me, you) > 0.6f ? (me + you).normalized : me;
        }

        void Ring(int band, Vector2 a, Vector2 b, Vector2 na, Vector2 nb, float a0, float a1)
        {
            int ring = sides + 1, at = band * 2 * ring;
            for (int s = 0; s <= sides; s++)
            {
                float q = Mathf.Lerp(a0, a1, (float)s / sides), x = Mathf.Cos(q), z = Mathf.Sin(q);
                verts[at + s] = new Vector3(a.x * x, a.y, a.x * z);
                verts[at + ring + s] = new Vector3(b.x * x, b.y, b.x * z);
                norms[at + s] = new Vector3(na.x * x, na.y, na.x * z);
                norms[at + ring + s] = new Vector3(nb.x * x, nb.y, nb.x * z);
            }
        }

        void Cut(int at, Vector2 a, Vector2 b, Vector2 c, Vector2 d, float angle, bool on, bool first)
        {
            float x = Mathf.Cos(angle), z = Mathf.Sin(angle);
            Vector3 P(Vector2 p) => on ? new Vector3(p.x * x, p.y, p.x * z) : Vector3.zero;
            // 잘린 두 면은 서로 마주 본다
            var n = first ? new Vector3(z, 0, -x) : new Vector3(-z, 0, x);
            verts[at] = first ? P(c) : P(a);
            verts[at + 1] = first ? P(d) : P(b);
            verts[at + 2] = first ? P(a) : P(c);
            verts[at + 3] = first ? P(b) : P(d);
            for (int i = 0; i < 4; i++) norms[at + i] = n;
        }

        public void Paint(Color c, float smooth, float metal)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            R.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            mpb.SetFloat("_Smoothness", smooth);
            mpb.SetFloat("_Metallic", metal);
            R.SetPropertyBlock(mpb);
        }

        public bool On { set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }
        public void Dispose() => FactoryLine.Kill(mesh);
    }

    /// <summary>
    /// 젤리롤 한 종류 층(양극·음극·분리막)의 겹겹 고리. 위아래 끝면과 잘린 면에 층이 줄무늬로 보인다.
    /// 고리마다 두께가 있고, 옆면은 walls일 때만 만든다 (안쪽 고리의 옆면은 어차피 가려진다).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BandMesh
    {
        readonly int maxBands, sides, faces;
        readonly Vector3[] verts, norms;
        readonly Mesh mesh;
        public readonly Transform T;
        public readonly MeshRenderer R;
        static MaterialPropertyBlock mpb;
        int key;
        bool shaped;

        public Mesh Mesh => mesh;

        public BandMesh(Transform parent, string name, Material mat, int maxBands, bool walls, int sides = 40)
        {
            this.maxBands = maxBands;
            this.sides = sides;
            faces = walls ? 4 : 2;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            T = go.transform;
            R = go.AddComponent<MeshRenderer>();
            R.sharedMaterial = mat;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            int ring = sides + 1, per = faces * 2 * ring + 8;
            verts = new Vector3[maxBands * per];
            norms = new Vector3[maxBands * per];
            var tris = new int[maxBands * (faces * sides * 6 + 12)];
            int k = 0;
            for (int b = 0; b < maxBands; b++)
            {
                int at = b * per;
                for (int f = 0; f < faces; f++)
                    for (int s = 0; s < sides; s++)
                    {
                        int a = at + f * 2 * ring + s;
                        tris[k++] = a; tris[k++] = a + ring; tris[k++] = a + 1;
                        tris[k++] = a + 1; tris[k++] = a + ring; tris[k++] = a + ring + 1;
                    }
                for (int q = 0; q < 2; q++)
                {
                    int a = at + faces * 2 * ring + q * 4;
                    tris[k++] = a; tris[k++] = a + 1; tris[k++] = a + 2;
                    tris[k++] = a + 2; tris[k++] = a + 1; tris[k++] = a + 3;
                }
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>
        /// count개의 고리. i번째 고리는 반지름 first + i × pitch에서 시작해 width만큼 두껍고 y0~y1 높이.
        /// cone: 바깥으로 갈수록 위로 밀려 올라가는 높이 (정렬이 어긋난 젤리롤). gap: 앞쪽을 잘라낸 각도.
        /// </summary>
        public void Shape(int shapeKey, int count, float first, float pitch, float width, float y0, float y1, float cone, float gap)
        {
            if (!T.gameObject.activeSelf) T.gameObject.SetActive(true);
            if (shaped && key == shapeKey) return;
            shaped = true;
            key = shapeKey;
            count = Mathf.Min(count, maxBands);
            float a0 = (270f + gap * 0.5f) * Mathf.Deg2Rad, a1 = (270f - gap * 0.5f + 360f) * Mathf.Deg2Rad;
            int ring = sides + 1, per = faces * 2 * ring + 8;
            for (int b = 0; b < maxBands; b++)
            {
                int at = b * per;
                bool on = b < count;
                float r0 = on ? first + b * pitch : 0f, r1 = on ? r0 + width : 0f, lift = count > 1 ? cone * b / (count - 1) : 0f;
                float lo = on ? y0 + lift : 0f, hi = on ? y1 + lift : 0f;
                for (int s = 0; s <= sides; s++)
                {
                    float q = Mathf.Lerp(a0, a1, (float)s / sides), x = Mathf.Cos(q), z = Mathf.Sin(q);
                    Vector3 p0 = new Vector3(r0 * x, lo, r0 * z), p1 = new Vector3(r1 * x, lo, r1 * z);
                    Vector3 p2 = new Vector3(r1 * x, hi, r1 * z), p3 = new Vector3(r0 * x, hi, r0 * z), side = new Vector3(x, 0, z);
                    Face(at, 0, s, p2, p3, Vector3.up);
                    Face(at, 1, s, p0, p1, Vector3.down);
                    if (faces < 4) continue;
                    Face(at, 2, s, p1, p2, side);
                    Face(at, 3, s, p3, p0, -side);
                }
                bool cut = on && gap > 0.5f;
                for (int e = 0; e < 2; e++)
                {
                    float q = e == 0 ? a0 : a1, x = Mathf.Cos(q), z = Mathf.Sin(q);
                    int v = at + faces * 2 * ring + e * 4;
                    Vector3 i0 = cut ? new Vector3(r0 * x, lo, r0 * z) : Vector3.zero, i1 = cut ? new Vector3(r0 * x, hi, r0 * z) : Vector3.zero;
                    Vector3 o0 = cut ? new Vector3(r1 * x, lo, r1 * z) : Vector3.zero, o1 = cut ? new Vector3(r1 * x, hi, r1 * z) : Vector3.zero;
                    verts[v] = e == 0 ? i0 : o0; verts[v + 1] = e == 0 ? i1 : o1;
                    verts[v + 2] = e == 0 ? o0 : i0; verts[v + 3] = e == 0 ? o1 : i1;
                    var n = e == 0 ? new Vector3(z, 0, -x) : new Vector3(-z, 0, x);
                    for (int i = 0; i < 4; i++) norms[v + i] = n;
                }
            }
            mesh.vertices = verts;
            mesh.normals = norms;
            float r = first + (count - 1) * pitch + width;
            var box = new Bounds();
            box.SetMinMax(new Vector3(-r, y0 + Mathf.Min(0f, cone), -r), new Vector3(r, y1 + Mathf.Max(0f, cone), r));
            mesh.bounds = box;
        }

        void Face(int at, int f, int s, Vector3 a, Vector3 b, Vector3 n)
        {
            int ring = sides + 1, i = at + f * 2 * ring + s;
            verts[i] = a;
            verts[i + ring] = b;
            norms[i] = norms[i + ring] = n;
        }

        public void Paint(Color c, float smooth, float metal)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            R.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            mpb.SetFloat("_Smoothness", smooth);
            mpb.SetFloat("_Metallic", metal);
            R.SetPropertyBlock(mpb);
        }

        public bool On { set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }
        public void Dispose() => FactoryLine.Kill(mesh);
    }
}
