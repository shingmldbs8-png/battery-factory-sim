// 파우치 공장 라인: 양극 라인(위)·음극 라인(아래) → 조립 → 활성화 순으로 설비를 기본 도형으로 배치한다.
// 나중에 Blender 모델로 바꿀 때는 Build*() 함수만 프리팹 생성으로 바꾸면 된다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class FactoryLine : MonoBehaviour
    {
        /// <summary>라인 전체를 45° 돌려 로컬 x = 화면 오른쪽, 로컬 z = 화면 안쪽(위)으로 맞춘다.</summary>
        public const float LineYaw = 45f;
        public const float CathodeZ = 3.6f;
        public const float AnodeZ = -3.6f;
        /// <summary>처음 시점에서 화면에 다 보여야 하는 라인 길이 (믹서 ~ 에이징, 여유 포함).</summary>
        public const float LineLength = 35f;
        /// <summary>라인 앞뒤 깊이 (월드 단위, 바닥 기준). 세로로도 다 보이게 맞출 때 쓴다.</summary>
        public const float LineDepth = 19f;
        public const float ActivationZ = -9.5f;

        public readonly List<EquipmentNode> Nodes = new List<EquipmentNode>();
        public readonly List<(string text, Vector3 world, string cls)> ZoneLabels = new List<(string, Vector3, string)>();

        Transform root;
        string builtStacking;
        readonly List<Transform> spinners = new List<Transform>();

        static readonly Color Floor = new Color(0.80f, 0.82f, 0.85f);
        static readonly Color CathodeZone = new Color(0.93f, 0.84f, 0.80f);
        static readonly Color AnodeZone = new Color(0.80f, 0.86f, 0.93f);
        static readonly Color AssemblyZone = new Color(0.84f, 0.90f, 0.82f);
        static readonly Color ActivationZone = new Color(0.90f, 0.86f, 0.94f);
        static readonly Color Steel = new Color(0.62f, 0.66f, 0.70f);
        static readonly Color Dark = new Color(0.25f, 0.27f, 0.30f);
        static readonly Color Belt = new Color(0.20f, 0.21f, 0.23f);
        static readonly Color CathodeFoil = new Color(0.78f, 0.78f, 0.80f);   // 알루미늄 집전체 + 양극 활물질(검정)
        static readonly Color AnodeFoil = new Color(0.80f, 0.50f, 0.30f);     // 구리 집전체
        static readonly Color Accent = new Color(0.20f, 0.55f, 0.90f);
        static readonly Color Warm = new Color(0.95f, 0.55f, 0.25f);

        /// <summary>플레이 중엔 Destroy, 에디터(테스트)에선 DestroyImmediate.</summary>
        internal static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o); else DestroyImmediate(o);
        }

        public EquipmentNode Find(string stepId) => Nodes.Find(n => n.StepId == stepId);

        /// <summary>적층 방식이 바뀌면 다시 짓는다.</summary>
        public void Build(string stackingMethod)
        {
            if (root != null && builtStacking == stackingMethod) return;
            if (root != null) Kill(root.gameObject);
            Nodes.Clear();
            ZoneLabels.Clear();
            spinners.Clear();
            builtStacking = stackingMethod;

            root = new GameObject("Line").transform;
            root.SetParent(transform, false);
            root.localRotation = Quaternion.Euler(0f, LineYaw, 0f);

            // 바닥과 구역
            Slab("바닥", new Vector3(-1f, -0.06f, -3.2f), new Vector3(34f, 0.1f, 19.5f), Floor);
            Slab("양극 구역", new Vector3(-8f, -0.04f, CathodeZ), new Vector3(20f, 0.08f, 5f), CathodeZone);
            Slab("음극 구역", new Vector3(-8f, -0.04f, AnodeZ), new Vector3(20f, 0.08f, 5f), AnodeZone);
            Slab("조립 구역", new Vector3(8.5f, -0.04f, 0f), new Vector3(12f, 0.08f, 6f), AssemblyZone);
            Slab("활성화 구역", new Vector3(7.5f, -0.04f, ActivationZ), new Vector3(15f, 0.08f, 5.5f), ActivationZone);
            ZoneLabels.Add(("양극 라인", L(-12f, 0.2f, CathodeZ + 2.5f), "zone-cathode"));
            ZoneLabels.Add(("음극 라인", L(-12f, 0.2f, AnodeZ - 2.6f), "zone-anode"));
            ZoneLabels.Add(("조립", L(8.5f, 0.2f, -2.9f), "zone-assembly"));
            ZoneLabels.Add(("활성화", L(-2f, 0.2f, ActivationZ), "zone-activation"));

            // 전극 라인 (양극·음극 같은 설비, 집전체 색만 다름)
            foreach (var (pol, z, foil) in new[] { ("cathode", CathodeZ, CathodeFoil), ("anode", AnodeZ, AnodeFoil) })
            {
                string kor = pol == "cathode" ? "양극" : "음극";
                Mixer(pol + ".mixing", kor + " 믹서", new Vector3(-15f, 0, z));
                Coater(pol + ".coating", kor + " 코터·건조로", new Vector3(-8.5f, 0, z), foil);
                RollPress(pol + ".rs", kor + " 롤프레스·슬리터", new Vector3(-1.5f, 0, z), foil);
                Conveyor(new[] { new Vector3(-13.6f, 0, z), new Vector3(-12f, 0, z) }, foil, 2, 0.6f, false);
                Conveyor(new[] { new Vector3(-4.5f, 0, z), new Vector3(-3f, 0, z) }, foil, 2, 0.8f, true);
                Conveyor(new[] { new Vector3(1.2f, 0, z), new Vector3(3.5f, 0, z), new Vector3(3.5f, 0, z * 0.25f) },
                    foil, 4, 1.2f, true);
            }

            // 조립
            Notcher("nd", "노칭기·진공건조", new Vector3(4.5f, 0, 0f));
            if (stackingMethod == "azs") Stacker("azs", "AZS 스태커", new Vector3(8.5f, 0, 0f), true);
            else Stacker("lami_stack", "라미·스태커", new Vector3(8.5f, 0, 0f), false);
            Sealer("pkg", "파우치 실링기", new Vector3(12.5f, 0, 0f));
            Conveyor(new[] { new Vector3(5.6f, 0, 0), new Vector3(7.2f, 0, 0) }, Steel, 2, 1f, true);
            Conveyor(new[] { new Vector3(9.8f, 0, 0), new Vector3(11.3f, 0, 0) }, Steel, 2, 1f, false);

            // 활성화
            // 활성화는 아래 줄에서 오른쪽 → 왼쪽으로 (U자 배치, 화면을 넓게 씀)
            Filler("filling", "주액기", new Vector3(12.5f, 0, ActivationZ));
            Formation("formation", "충방전기 (포메이션)", new Vector3(7.5f, 0, ActivationZ));
            Aging("aging_degassing", "에이징 챔버·디개싱", new Vector3(2.5f, 0, ActivationZ));
            Conveyor(new[] { new Vector3(13.7f, 0, 0), new Vector3(14.6f, 0, 0), new Vector3(14.6f, 0, ActivationZ), new Vector3(13.7f, 0, ActivationZ) }, PouchColor, 5, 1f, false);
            Conveyor(new[] { new Vector3(11.4f, 0, ActivationZ), new Vector3(8.8f, 0, ActivationZ) }, PouchColor, 2, 1f, false);
            Conveyor(new[] { new Vector3(6.2f, 0, ActivationZ), new Vector3(3.9f, 0, ActivationZ) }, PouchColor, 2, 1f, false);

            foreach (var n in Nodes) n.BuildCollider();
        }

        static readonly Color PouchColor = new Color(0.75f, 0.72f, 0.62f);

        /// <summary>카메라 초점이 움직일 수 있는 바닥 영역 (월드 x, z).</summary>
        public Rect WorldBounds()
        {
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var n in Nodes)
            {
                var p = n.transform.position;
                min = Vector2.Min(min, new Vector2(p.x, p.z));
                max = Vector2.Max(max, new Vector2(p.x, p.z));
            }
            if (Nodes.Count == 0) return new Rect(-10, -10, 20, 20);
            return Rect.MinMaxRect(min.x - 2f, min.y - 2f, max.x + 2f, max.y + 2f);
        }

        /// <summary>라인 가운데 (월드).</summary>
        public Vector3 Center()
        {
            var r = WorldBounds();
            return new Vector3(r.center.x, 0f, r.center.y);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            foreach (var s in spinners) if (s != null) s.Rotate(Vector3.up, 180f * dt, Space.Self);
        }

        // ── 도형 도우미 ──────────────────────────────────

        Vector3 L(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));

        void Slab(string name, Vector3 pos, Vector3 size, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            Kill(go.GetComponent<Collider>());
            Tint(go.GetComponent<Renderer>(), c);
        }

        static void Tint(Renderer r, Color c)
        {
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            r.SetPropertyBlock(mpb);
        }

        EquipmentNode Node(string stepId, string title, Vector3 pos)
        {
            var go = new GameObject(stepId);
            go.transform.SetParent(root, false);
            go.transform.localPosition = pos;
            var n = go.AddComponent<EquipmentNode>();
            n.StepId = stepId;
            n.Title = title;
            Nodes.Add(n);
            return n;
        }

        Transform Part(EquipmentNode n, PrimitiveType type, Vector3 pos, Vector3 scale, Color c, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(n.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            Kill(go.GetComponent<Collider>());
            n.Register(go.GetComponent<Renderer>(), c);
            return go.transform;
        }

        // ── 설비 (기본 도형) ─────────────────────────────

        void Mixer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(2.4f, 0.5f, 2.4f), Dark);
            Part(n, PrimitiveType.Cylinder, new Vector3(0, 1.3f, 0), new Vector3(1.6f, 0.8f, 1.6f), Steel);
            Part(n, PrimitiveType.Cylinder, new Vector3(0, 2.3f, 0), new Vector3(0.6f, 0.25f, 0.6f), Accent);
            spinners.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(1.4f, 0.08f, 0.12f), Dark));
        }

        void Coater(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id, title, p);
            // 코팅 헤드 + 언와인더 롤
            Part(n, PrimitiveType.Cylinder, new Vector3(-3.0f, 0.9f, 0), new Vector3(0.9f, 0.5f, 0.9f), foil, new Vector3(90, 0, 0));
            Part(n, PrimitiveType.Cube, new Vector3(-2.1f, 0.7f, 0), new Vector3(0.6f, 1.4f, 1.6f), Accent);
            // 건조로 (길게)
            Part(n, PrimitiveType.Cube, new Vector3(0.6f, 0.75f, 0), new Vector3(4.6f, 1.5f, 1.8f), Warm);
            Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.6f, 0), new Vector3(4.6f, 0.2f, 1.2f), Dark);
            // 리와인더
            Part(n, PrimitiveType.Cylinder, new Vector3(3.4f, 0.9f, 0), new Vector3(0.9f, 0.5f, 0.9f), foil, new Vector3(90, 0, 0));
        }

        void RollPress(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 0.4f, 0), new Vector3(1.6f, 0.8f, 2.0f), Dark);
            Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 1.2f, 0), new Vector3(0.8f, 1.0f, 0.8f), Steel, new Vector3(90, 0, 0));
            Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 2.0f, 0), new Vector3(0.8f, 1.0f, 0.8f), Steel, new Vector3(90, 0, 0));
            Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 2.6f, 0), new Vector3(1.6f, 0.2f, 2.0f), Accent);
            // 슬리터 (칼날 원판)
            Part(n, PrimitiveType.Cube, new Vector3(1.3f, 0.4f, 0), new Vector3(1.2f, 0.8f, 1.6f), Dark);
            for (int i = -1; i <= 1; i++)
                Part(n, PrimitiveType.Cylinder, new Vector3(1.3f, 1.05f, i * 0.45f), new Vector3(0.6f, 0.03f, 0.6f), Steel, new Vector3(90, 0, 0));
            Part(n, PrimitiveType.Cylinder, new Vector3(2.3f, 0.8f, 0), new Vector3(0.7f, 0.4f, 0.7f), foil, new Vector3(90, 0, 0));
        }

        void Notcher(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(1.8f, 1.0f, 2.4f), Dark);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.6f, 0), new Vector3(1.2f, 1.2f, 1.2f), Accent);
            Part(n, PrimitiveType.Cube, new Vector3(0, 2.3f, 0), new Vector3(0.4f, 0.2f, 0.4f), Warm);
            // 진공건조기
            Part(n, PrimitiveType.Cylinder, new Vector3(0, 0.6f, -2.2f), new Vector3(1.0f, 0.6f, 1.0f), Steel);
        }

        void Stacker(string id, string title, Vector3 p, bool azs)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(2.4f, 0.8f, 2.4f), Dark);
            for (int i = 0; i < 6; i++)
                Part(n, PrimitiveType.Cube, new Vector3(0, 0.9f + i * 0.12f, 0), new Vector3(1.2f, 0.06f, 1.4f),
                    i % 2 == 0 ? CathodeFoil : AnodeFoil);
            if (azs)
            {
                // 분리막 롤 + 히트프레스
                Part(n, PrimitiveType.Cylinder, new Vector3(0, 2.4f, 0), new Vector3(0.6f, 0.6f, 0.6f), Color.white, new Vector3(90, 0, 0));
                Part(n, PrimitiveType.Cube, new Vector3(1.6f, 0.8f, 0), new Vector3(0.8f, 1.6f, 1.6f), Warm);
            }
            else
            {
                // 라미네이션 롤러 쌍
                Part(n, PrimitiveType.Cylinder, new Vector3(-1.5f, 0.9f, 0), new Vector3(0.5f, 0.9f, 0.5f), Warm, new Vector3(90, 0, 0));
                Part(n, PrimitiveType.Cylinder, new Vector3(-1.5f, 1.4f, 0), new Vector3(0.5f, 0.9f, 0.5f), Warm, new Vector3(90, 0, 0));
                Part(n, PrimitiveType.Cube, new Vector3(0, 2.2f, 0), new Vector3(0.3f, 0.3f, 1.8f), Accent);
            }
        }

        void Sealer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 2.2f), Dark);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(1.2f, 0.1f, 1.5f), PouchColor);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.8f, 0), new Vector3(1.8f, 0.3f, 0.4f), Warm);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.4f, 0.9f), new Vector3(0.2f, 1.0f, 0.2f), Steel);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.4f, -0.9f), new Vector3(0.2f, 1.0f, 0.2f), Steel);
        }

        void Filler(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 2.0f), Dark);
            Part(n, PrimitiveType.Cylinder, new Vector3(0.5f, 1.7f, 0.5f), new Vector3(0.8f, 0.8f, 0.8f), Accent);
            Part(n, PrimitiveType.Cylinder, new Vector3(-0.2f, 1.4f, -0.2f), new Vector3(0.12f, 0.5f, 0.12f), Steel);
            Part(n, PrimitiveType.Cube, new Vector3(-0.2f, 1.0f, -0.2f), new Vector3(0.6f, 0.1f, 0.9f), PouchColor);
        }

        void Formation(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.3f, 0), new Vector3(2.2f, 2.6f, 1.6f), Dark);
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                Part(n, PrimitiveType.Cube, new Vector3(-0.6f + c * 0.6f, 0.6f + r * 0.75f, -0.82f), new Vector3(0.4f, 0.12f, 0.05f),
                    r == 2 ? new Color(0.3f, 0.9f, 0.4f) : new Color(0.95f, 0.8f, 0.2f));
        }

        void Aging(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, 0), new Vector3(2.4f, 2.2f, 2.0f), new Color(0.55f, 0.50f, 0.70f));
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, -1.02f), new Vector3(1.6f, 1.6f, 0.05f), new Color(0.75f, 0.85f, 0.95f));
            // 디개싱 진공 펌프
            Part(n, PrimitiveType.Cylinder, new Vector3(1.6f, 0.5f, 0.4f), new Vector3(0.6f, 0.5f, 0.6f), Steel);
        }

        /// <summary>바닥 컨베이어 + 그 위를 움직이는 시트(전극)나 셀.</summary>
        void Conveyor(Vector3[] localPath, Color itemColor, int count, float speed, bool sheet)
        {
            var path = new Vector3[localPath.Length];
            for (int i = 0; i < localPath.Length; i++) path[i] = localPath[i];
            for (int i = 0; i < path.Length - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                go.name = "컨베이어";
                go.transform.SetParent(root, false);
                go.transform.localPosition = (a + b) * 0.5f + Vector3.up * 0.08f;
                var d = b - a;
                go.transform.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up);
                go.transform.localScale = new Vector3(0.7f, 0.1f, d.magnitude + 0.7f);
                Kill(go.GetComponent<Collider>());
                Tint(go.GetComponent<Renderer>(), Belt);
            }
            var mover = new GameObject("이동 물체").AddComponent<ItemMover>();
            mover.transform.SetParent(root, false);
            mover.Init(path, itemColor, count, speed, sheet);
        }
    }
}
