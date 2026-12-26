// 공장 라인: 양극 라인(위)·음극 라인(아래) → 조립 → 활성화 순으로 설비를 기본 도형으로 배치한다.
// 이 파일은 전극 라인과 파우치 조립·활성화, 원통형 조립·활성화는 FactoryLine.Cylinder.cs.
// 나중에 Blender 모델로 바꿀 때는 Build*() 함수만 프리팹 생성으로 바꾸면 된다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine : MonoBehaviour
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
        readonly Dictionary<string, System.Action<VisualParams>> hooks = new Dictionary<string, System.Action<VisualParams>>();
        readonly List<ItemMover> movers = new List<ItemMover>();
        /// <summary>공정 진행률(0~1)에 맞춰 설비 속 소재를 움직이는 함수. 음수면 평소 모습.</summary>
        readonly Dictionary<string, System.Action<float>> passes = new Dictionary<string, System.Action<float>>();
        string passing;

        static readonly Color Floor = new Color(0.80f, 0.82f, 0.85f);
        static readonly Color CathodeZone = new Color(0.93f, 0.84f, 0.80f);
        static readonly Color AnodeZone = new Color(0.80f, 0.86f, 0.93f);
        static readonly Color AssemblyZone = new Color(0.84f, 0.90f, 0.82f);
        static readonly Color ActivationZone = new Color(0.90f, 0.86f, 0.94f);
        static readonly Color Steel = new Color(0.62f, 0.66f, 0.70f);
        static readonly Color Dark = new Color(0.25f, 0.27f, 0.30f);
        static readonly Color Belt = new Color(0.20f, 0.21f, 0.23f);
        static readonly Color CathodeFoil = FoilLook.Metal(true);
        static readonly Color AnodeFoil = FoilLook.Metal(false);
        static readonly Color Accent = new Color(0.20f, 0.55f, 0.90f);
        static readonly Color Warm = new Color(0.95f, 0.55f, 0.25f);

        /// <summary>플레이 중엔 Destroy, 에디터(테스트)에선 DestroyImmediate.</summary>
        /// <summary>
        /// 기본 도형 + 프로젝트 재질. 도형의 기본 재질은 에디터에서만 URP로 보이고 실행 파일에서는 분홍색이 된다.
        /// </summary>
        internal static GameObject Primitive(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            go.GetComponent<Renderer>().sharedMaterial = WorkpieceView.Solid;
            return go;
        }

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
            hooks.Clear();
            passes.Clear();
            passing = null;
            movers.Clear();
            builtStacking = stackingMethod;

            root = new GameObject("Line").transform;
            root.SetParent(transform, false);
            root.localRotation = Quaternion.Euler(0f, LineYaw, 0f);

            // 바닥과 구역
            Slab("바닥", new Vector3(0f, -0.06f, -3.2f), new Vector3(36f, 0.1f, 19.5f), Floor);
            Slab("양극 구역", new Vector3(-8f, -0.04f, CathodeZ), new Vector3(20f, 0.08f, 5f), CathodeZone);
            Slab("음극 구역", new Vector3(-8f, -0.04f, AnodeZ), new Vector3(20f, 0.08f, 5f), AnodeZone);
            Slab("조립 구역", new Vector3(9.4f, -0.04f, 0f), new Vector3(13.2f, 0.08f, 6f), AssemblyZone);
            Slab("조립 구역 2", new Vector3(11.6f, -0.04f, ActivationZ), new Vector3(8.2f, 0.08f, 5.5f), AssemblyZone);
            Slab("활성화 구역", new Vector3(-0.6f, -0.04f, ActivationZ), new Vector3(15.6f, 0.08f, 5.5f), ActivationZone);
            ZoneLabels.Add(("양극 라인", L(-12f, 0.2f, CathodeZ + 2.5f), "zone-cathode"));
            ZoneLabels.Add(("음극 라인", L(-12f, 0.2f, AnodeZ - 2.6f), "zone-anode"));
            ZoneLabels.Add(("조립", L(8.5f, 0.2f, -2.9f), "zone-assembly"));
            ZoneLabels.Add(("조립 (주액·실링)", L(11.6f, 0.2f, ActivationZ - 2.9f), "zone-assembly"));
            ZoneLabels.Add(("활성화", L(-0.6f, 0.2f, ActivationZ - 2.9f), "zone-activation"));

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

            if (ProcessCatalog.IsCylinder(stackingMethod)) BuildCylinderLine(stackingMethod);
            else BuildPouchLine(stackingMethod);
            foreach (var n in Nodes) n.BuildCollider();
        }

        void BuildPouchLine(string stackingMethod)
        {
            // 조립 1: 노칭 → 적층 → 탭 용접 → 포밍·1차 실링
            Notcher("nd", "노칭기·진공건조", new Vector3(4.5f, 0, 0f));
            Stacker(stackingMethod, stackingMethod == "azs" ? "Z폴딩 스태커" : stackingMethod == "stack_fold" ? "라미·폴딩기" : "라미·스태커",
                new Vector3(8.0f, 0, 0f), stackingMethod == "azs", stackingMethod == "stack_fold");
            Welder("tab_weld", "탭 용접기", new Vector3(11.2f, 0, 0f));
            Sealer("pkg", "파우치 성형·실링기", new Vector3(14.2f, 0, 0f));
            Conveyor(new[] { new Vector3(5.6f, 0, 0), new Vector3(6.6f, 0, 0) }, Steel, 2, 1f, true);
            Conveyor(new[] { new Vector3(9.4f, 0, 0), new Vector3(10.2f, 0, 0) }, Steel, 1, 1f, false);
            Conveyor(new[] { new Vector3(12.2f, 0, 0), new Vector3(13.0f, 0, 0) }, Steel, 1, 1f, false);

            // 아래 줄은 오른쪽 → 왼쪽으로 (U자 배치, 화면을 넓게 씀)
            // 조립 2: 주액 → 진공 실링
            Filler("filling", "주액기", new Vector3(13.6f, 0, ActivationZ));
            VacuumSealer("vacuum_seal", "진공 실링기", new Vector3(9.8f, 0, ActivationZ));
            // 활성화: 에이징실(함침·고온·상온·디개싱) → 충방전기 → 등급·검사
            Aging("aging_degassing", "에이징실·디개싱", new Vector3(5.2f, 0, ActivationZ));
            Formation("formation", "충방전기 (포메이션)", new Vector3(0.6f, 0, ActivationZ));
            Tester("grading", "등급·품질검사기", new Vector3(-4.4f, 0, ActivationZ));
            Conveyor(new[] { new Vector3(15.4f, 0, 0), new Vector3(16.3f, 0, 0), new Vector3(16.3f, 0, ActivationZ), new Vector3(14.8f, 0, ActivationZ) }, PouchColor, 5, 1f, false);
            Conveyor(new[] { new Vector3(12.4f, 0, ActivationZ), new Vector3(11.1f, 0, ActivationZ) }, PouchColor, 2, 1f, false);
            Conveyor(new[] { new Vector3(8.5f, 0, ActivationZ), new Vector3(7.2f, 0, ActivationZ) }, PouchColor, 2, 1f, false);
            Conveyor(new[] { new Vector3(3.8f, 0, ActivationZ), new Vector3(1.9f, 0, ActivationZ) }, PouchColor, 2, 1f, false);
            Conveyor(new[] { new Vector3(-0.7f, 0, ActivationZ), new Vector3(-3.0f, 0, ActivationZ) }, PouchColor, 2, 1f, false);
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

        /// <summary>조건·결과를 설비 모양에 반영한다 (롤 간격, 코팅 두께, 히터 색 …).</summary>
        public void ApplyVisuals(System.Func<string, VisualParams> paramsOf)
        {
            foreach (var n in Nodes)
            {
                var v = paramsOf(ProcessCatalog.EngineOfNode(n.StepId));
                if (v == null) continue;
                var a = n.GetComponent<EquipmentAnimator>();
                if (a != null) a.Rate = v.Rate;
                if (hooks.TryGetValue(n.StepId, out var h)) h(v);
            }
        }

        void Pass(EquipmentNode n, System.Action<float> apply)
        {
            passes[n.StepId] = apply;
            apply(-1f);
        }

        /// <summary>제작 연출: 이 설비만 속을 열고 소재를 진행률만큼 통과시킨다 (R-39). null이면 모두 평소대로.</summary>
        public void SetPassing(string stepId, float progress)
        {
            if (passing != stepId)
            {
                if (passing != null && passes.TryGetValue(passing, out var old)) old(-1f);
                foreach (var n in Nodes) n.SetOpened(n.StepId == stepId);
                passing = stepId;
            }
            if (stepId != null && passes.TryGetValue(stepId, out var f)) f(Mathf.Clamp01(progress));
        }

        /// <summary>한 설비가 여러 공정을 할 때, 그 공정이 설비 속 소재 진행률(0~1)의 어느 구간인지.</summary>
        public static (float from, float to) PassRange(string key)
        {
            switch (DetailCatalog.KindOf(key))
            {
                case "cyl_wind": return (0f, 0.65f);
                case "cyl_move": return (0.65f, 1f);
                case "cyl_insert": return (0f, 0.6f);
                case "cyl_bottom":
                case "cyl_terminal": return (0.6f, 1f);
                case "cyl_bead":
                case "cyl_crimp": return (0f, 0.5f);
                case "cyl_crimp_hole":
                case "cyl_sleeve": return (0.5f, 1f);
                case "press": return (0f, 0.5f);
                case "slit": return (0.5f, 1f);
                case "notching": return (0f, 0.7f);
                case "vacuum_dry": return (0.7f, 1f);
                case "lami": return (0f, 0.1f);
                case "stack":
                case "fold":
                case "zfold": return (0.1f, 0.75f);
                case "hotpress": return (0.75f, 1f);
                case "forming": return (0f, 0.35f);
                case "insert_seal": return (0.35f, 1f);
                case "filling": return (0f, 0.66f);
                case "wetting": return (0f, 0.15f);
                case "hot_aging": return (0.15f, 0.25f);
                case "rt_aging": return (0.25f, 0.33f);
                case "degassing": return (0.33f, 0.66f);
                case "trimming": return (0.66f, 1f);
                case "formation": return (0f, 0.6f);
                case "cycling": return (0.6f, 1f);
                case "grading": return (0f, 0.5f);
                case "inspection": return (0.5f, 1f);
            }
            return (0f, 1f);
        }

        /// <summary>세부 단계 이름 → 설비 부품의 Stage 이름 (같은 부품이 여러 공정에 쓰일 때).</summary>
        public static string PartStage(string tag)
        {
            switch (tag)
            {
                case "hot": return "age";
                case "recharge": return "charge";
                case "trim":
                case "edge": return "reseal";
                case "lay": return "fold";
            }
            return tag;
        }

        public EquipmentAnimator AnimatorOf(string stepId)
        {
            var n = Find(stepId);
            return n == null ? null : n.GetComponent<EquipmentAnimator>();
        }

        /// <summary>모든 설비·소재 흐름 속도 (평소 IdleSpeed).</summary>
        public void SetAllSpeed(float speed)
        {
            foreach (var n in Nodes)
            {
                var a = n.GetComponent<EquipmentAnimator>();
                if (a != null) { a.Speed = speed; a.ActiveStage = null; }
            }
            foreach (var m in movers) if (m != null) m.SpeedScale = speed * 2f;
        }

        // ── 도형 도우미 ──────────────────────────────────

        Vector3 L(float x, float y, float z) => root.TransformPoint(new Vector3(x, y, z));

        void Slab(string name, Vector3 pos, Vector3 size, Color c)
        {
            var go = Primitive(PrimitiveType.Cube);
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
            var go = Primitive(type);
            go.transform.SetParent(n.transform, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            Kill(go.GetComponent<Collider>());
            n.Register(go.GetComponent<Renderer>(), c);
            return go.transform;
        }

        // ── 설비 (기본 도형 + 움직이는 부품) ───────────────
        // 부품의 Stage 태그는 DetailCatalog의 세부 단계 태그와 같아야 상세 보기에서 강조된다.

        static readonly Color LampOff = new Color(0.30f, 0.32f, 0.35f);
        static readonly Color Green = new Color(0.30f, 0.90f, 0.40f);
        static readonly Color Blue = new Color(0.35f, 0.65f, 1.00f);
        static readonly Color Red = new Color(1.00f, 0.25f, 0.20f);
        static readonly Color Slurry = new Color(0.18f, 0.18f, 0.20f);

        /// <summary>온도 0~1 → 히터 색 (주황 → 빨강).</summary>
        public static Color HeatColor(float heat) => Color.Lerp(new Color(1f, 0.72f, 0.30f), new Color(0.95f, 0.18f, 0.10f), heat);

        EquipmentAnimator Anim(EquipmentNode n)
        {
            var a = n.GetComponent<EquipmentAnimator>();
            return a != null ? a : n.gameObject.AddComponent<EquipmentAnimator>();
        }

        void Hook(EquipmentNode n, System.Action<VisualParams> apply) => hooks[n.StepId] = apply;

        void Mixer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(2.4f, 0.5f, 2.4f), Dark);
            n.AddCover(Part(n, PrimitiveType.Cylinder, new Vector3(0, 1.3f, 0), new Vector3(1.6f, 0.8f, 1.6f), Steel));
            var slurry = Part(n, PrimitiveType.Cylinder, new Vector3(0, 2.12f, 0), new Vector3(1.45f, 0.02f, 1.45f), Slurry);
            Part(n, PrimitiveType.Cylinder, new Vector3(0, 2.3f, 0), new Vector3(0.6f, 0.25f, 0.6f), Accent);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 2.7f, 0), new Vector3(1.4f, 0.08f, 0.12f), Dark), MotionKind.Spin, Vector3.up, 360f, 1f, "stir");
            // 분말 호퍼와 투입 게이트
            Part(n, PrimitiveType.Cube, new Vector3(0.75f, 2.75f, 0), new Vector3(0.5f, 0.5f, 0.5f), Steel);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.75f, 2.45f, 0), new Vector3(0.3f, 0.06f, 0.3f), Warm), MotionKind.Stroke, Vector3.down, 0.2f, 0.8f, "feed");
            // 용매 배관과 방울
            Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 2.6f, 0), new Vector3(0.12f, 0.35f, 0.12f), Steel);
            a.Add(Part(n, PrimitiveType.Sphere, new Vector3(-0.6f, 2.25f, 0), Vector3.one * 0.12f, Blue), MotionKind.Stroke, Vector3.down, 0.15f, 0.5f, "solvent");
            // 진공 게이지 (탈포)
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0, 2.45f, 0.35f), new Vector3(0.2f, 0.15f, 0.05f), LampOff), LampOff, Green, 0.5f, "degas");
            // 배출 밸브
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(1.05f, 0.65f, 0), new Vector3(0.3f, 0.3f, 0.3f), Accent), MotionKind.Stroke, Vector3.right, 0.15f, 0.8f, "discharge");
            var sr = slurry.GetComponent<Renderer>();
            var slurryColor = Slurry;
            // 속 보기: 가루가 차고 → 슬러리로 바뀌고 → 빠져나감
            var fill = Part(n, PrimitiveType.Cylinder, new Vector3(0, 0.8f, 0), new Vector3(1.45f, 0.3f, 1.45f), Slurry);
            var innerBlade = Part(n, PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(1.2f, 0.1f, 0.14f), Steel);
            a.Add(innerBlade, MotionKind.Spin, Vector3.up, 360f, 1f, "stir");
            var fr = fill.GetComponent<Renderer>();
            Pass(n, p =>
            {
                bool on = p >= 0f;
                fill.gameObject.SetActive(on);
                innerBlade.gameObject.SetActive(on);
                slurry.gameObject.SetActive(!on);
                if (!on) return;
                float level = Mathf.Lerp(0.05f, 0.6f, WorkpieceTimeline.Phase(p, 0f, 0.4f)) * (1f - 0.9f * WorkpieceTimeline.Phase(p, 0.8f, 1f));
                fill.localScale = new Vector3(1.45f, level, 1.45f);
                fill.localPosition = new Vector3(0, 0.55f + level, 0);
                n.SetPartColor(fr, Color.Lerp(new Color(0.55f, 0.56f, 0.6f), slurryColor, WorkpieceTimeline.Phase(p, 0.2f, 0.6f)));
            });
            Hook(n, v =>
            {
                slurryColor = Color.Lerp(new Color(0.42f, 0.42f, 0.45f), new Color(0.08f, 0.08f, 0.09f), v.Thickness);
                n.SetPartColor(sr, slurryColor);
            });
        }

        // 라인의 감긴 전극. 본체와 고리 모두 설비에 등록한다. 치수는 화면용 값.
        Transform ElectrodeDrum(EquipmentNode n, float x, float y, float z, float dia, float depth, Color foil)
        {
            var drum = Drum(n, x,y,z,dia,depth,FoilLook.Dry(foil == CathodeFoil));
            var edge = FoilLook.Rings(drum, WorkpieceView.Solid, true);
            edge.T.localScale = new Vector3(.5f, 2f + .008f/depth, .5f);
            drum.gameObject.AddComponent<FoilLook>().Own(edge.Mesh);
            n.Register(edge.R, foil);
            return drum;
        }

        void Coater(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            // 언와인더 롤 + 슬롯 다이
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-3.0f, 0.9f, 0), new Vector3(0.9f, 0.5f, 0.9f), foil, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, 120f, 1f, "unwind");
            Part(n, PrimitiveType.Cube, new Vector3(-2.1f, 0.7f, 0), new Vector3(0.6f, 1.4f, 1.6f), Accent);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(-1.75f, 1.05f, 0), new Vector3(0.12f, 0.12f, 1.4f), Steel), MotionKind.Stroke, Vector3.right, 0.06f, 0.4f, "die");
            // 호일 웹과 그 위 코팅층 (두께 = 목표 로딩)
            const float webTop = 1.035f, mid = webTop-FoilLook.Line*.5f;
            // 다이 앞에서만 금속 면을 보이고, 뒤에서는 양쪽 여백에만 호일 색을 남긴다.
            LineBox(n,-2.375f,mid,0,1.25f,FoilLook.Line,1.2f,foil);
            LineBox(n,.925f,mid,0,5.35f,FoilLook.Line,1.1f,FoilLook.Dry(foil == CathodeFoil));
            for (int side = -1; side <= 1; side += 2)
                LineBox(n,.925f,mid,side*.575f,5.35f,FoilLook.Line,.05f,foil);
            var coat = LineBox(n,.925f,webTop+.03f,0,5.35f,.06f,1.1f,Slurry);
            for (int i = 0; i < 4; i++)
            {
                var mark = Part(n, PrimitiveType.Cube, new Vector3(-1.6f, 1.2f, 0.62f), new Vector3(0.12f, 0.04f, 0.04f), Accent);
                var m = a.Add(mark, MotionKind.Slide, Vector3.right, 1.2f, 5.0f);
                m.Phase = i * 5.0f / 4f / 1.2f;
            }
            // 건조로 (구역 3개 히터)
            var oven = Part(n, PrimitiveType.Cube, new Vector3(0.6f, 0.75f, 0), new Vector3(4.0f, 1.5f, 1.8f), Warm);
            n.AddCover(oven);
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.6f, 0), new Vector3(4.0f, 0.2f, 1.2f), Dark));
            // 속 보기: 젖은 코팅이 오븐을 지나며 얇고 밝은 마른 코팅으로
            var wetCoat = Part(n, PrimitiveType.Cube, new Vector3(-1.2f, 1.1f, 0), new Vector3(1f, 0.1f, 1.1f), Slurry);
            var dryCoat = Part(n, PrimitiveType.Cube, new Vector3(1.5f, 1.08f, 0), new Vector3(1f, 0.06f, 1.1f), FoilLook.Dry(foil == CathodeFoil));
            float coatH = 0.06f, coatP = -1f;
            void LayCoat()
            {
                bool on = coatP >= 0f;
                coat.gameObject.SetActive(!on);
                float lead = Mathf.Lerp(-1.75f, 3.5f, WorkpieceTimeline.Phase(coatP, 0.15f, 0.9f));
                void Lay(Transform t, float x0, float x1, float h)
                {
                    bool show = on && x1 - x0 > 0.01f;
                    t.gameObject.SetActive(show);
                    if (!show) return;
                    t.localScale = new Vector3(x1 - x0, h, 1.1f);
                    t.localPosition = new Vector3((x0 + x1) * 0.5f, webTop + h * 0.5f, 0);
                }
                Lay(wetCoat, -1.75f, Mathf.Min(lead, 1.0f), coatH * 1.9f);
                Lay(dryCoat, 1.0f, lead, coatH);
            }
            LayCoat();
            Pass(n, p => { coatP = p; LayCoat(); });
            var heaters = new List<Motion>();
            for (int z = 0; z < 3; z++)
            {
                var h = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-0.7f + z * 1.3f, 1.75f, 0), new Vector3(0.9f, 0.08f, 0.5f), LampOff),
                    LampOff, HeatColor(0.5f), 0.6f + z * 0.1f, "dry");
                heaters.Add(h);
            }
            // 두께 센서 (폭 방향 왕복)
            Part(n, PrimitiveType.Cube, new Vector3(3.0f, 1.55f, 0), new Vector3(0.12f, 0.12f, 1.8f), Dark);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(3.0f, 1.4f, -0.6f), new Vector3(0.25f, 0.2f, 0.25f), Green), MotionKind.Stroke, Vector3.forward, 1.2f, 1.2f, "gauge");
            // 리와인더
            a.Add(ElectrodeDrum(n, 3.7f, 0.9f, 0, 0.9f, 1.0f, foil), MotionKind.Spin, Vector3.up, 120f, 1f, "rewind");
            var or = oven.GetComponent<Renderer>();
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                coat.localScale = new Vector3(5.35f, Mathf.Lerp(0.02f, 0.16f, v.Thickness), 1.1f);
                coat.localPosition = new Vector3(.925f, webTop + coat.localScale.y * 0.5f, 0);
                foreach (var h in heaters) h.On = HeatColor(v.Heat);
                coatH = coat.localScale.y;
                LayCoat();
                n.SetPartColor(or, Color.Lerp(new Color(0.95f, 0.70f, 0.40f), new Color(0.90f, 0.40f, 0.25f), v.Heat));
                // 갈라짐 리스크가 보통 이상이면 코팅층을 얼룩지게
                n.SetPartColor(coat.GetComponent<Renderer>(), v.ShowDefect && v.RiskId == "coating_crack" ? new Color(0.45f, 0.2f, 0.15f) : Slurry);
            });
        }

        void RollPress(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            a.Add(ElectrodeDrum(n, -2.2f, 1.5f, 0, 0.6f, 0.9f, foil), MotionKind.Spin, Vector3.up, 120f, 1f, "feed");
            Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 0.4f, 0), new Vector3(1.6f, 0.8f, 2.0f), Dark);
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 1.2f, 0), new Vector3(0.8f, 1.0f, 0.8f), Steel, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, 200f, 1f, "press");
            var upper = Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 2.0f, 0), new Vector3(0.8f, 1.0f, 0.8f), Steel, new Vector3(90, 0, 0));
            var um = a.Add(upper, MotionKind.Spin, Vector3.up, -200f, 1f, "press");
            var frame = Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 2.6f, 0), new Vector3(1.6f, 0.2f, 2.0f), Accent);
            // 압착 전(두꺼움)·후(얇음) 전극: 롤 틈(x = -0.6)에서 두께가 바뀌고 슬리터 칼(x = 1.3)까지 이어진다
            Part(n, PrimitiveType.Cube, new Vector3(-1.35f, 1.6f, 0), new Vector3(1.5f, 0.09f, 1.4f), Slurry);
            var after = Part(n, PrimitiveType.Cube, new Vector3(0.35f, 1.6f, 0), new Vector3(1.9f, 0.05f, 1.4f), Slurry);
            for (int side = -1; side <= 1; side += 2)
                LineBox(n, -.4f, 1.6f, side*.715f, 3.4f, FoilLook.Line, .03f, foil);
            // 웹이 흐르는 게 보이게 표시 무늬 3개
            for (int i = 0; i < 3; i++)
            {
                var mk = Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 1.64f, 0.55f), new Vector3(0.08f, 0.02f, 0.2f), Accent);
                var mm = a.Add(mk, MotionKind.Slide, Vector3.right, 0.8f, 1.9f, "press");
                mm.Phase = i * 1.9f / 3f / 0.8f;
            }
            // 속 보기: 두꺼운 조각이 롤을 지나며 얇아짐
            var patch = Part(n, PrimitiveType.Cube, new Vector3(-1.5f, 1.7f, 0), new Vector3(0.6f, 0.2f, 1.3f), Slurry);
            float pressed = 0.06f;
            Pass(n, p =>
            {
                patch.gameObject.SetActive(p >= 0f && p < 0.98f);
                if (p < 0f) return;
                float x = Mathf.Lerp(-2.0f, 2.1f, p);
                float h = MachineCycle.PressThickness(x, -0.6f, 0.24f, pressed, 0.3f);
                patch.localScale = new Vector3(Mathf.Lerp(0.6f, 0.85f, WorkpieceTimeline.Phase(x, -0.9f, -0.4f)), h, 1.3f);
                patch.localPosition = new Vector3(x, Mathf.Lerp(1.62f, 1.2f, WorkpieceTimeline.Phase(x, 0.4f, 1.6f)) + h * 0.5f, 0);
            });
            // 슬리터: 위 칼날 원판 줄. 칼 뒤에서 웹이 띠 여러 줄로 갈라지고, 띠는 위·아래 감김 축으로 번갈아, 가장자리 자투리는 통으로 (12.1)
            Part(n, PrimitiveType.Cube, new Vector3(1.3f, 0.4f, 0), new Vector3(1.2f, 0.8f, 1.6f), Dark);
            var bladeZ = new[] { -0.45f, 0f, 0.45f };
            var blades = new List<Renderer>();
            foreach (var z in bladeZ)
            {
                var b = Part(n, PrimitiveType.Cylinder, new Vector3(1.3f, 1.62f, z), new Vector3(0.6f, 0.03f, 0.6f), Steel, new Vector3(90, 0, 0));
                a.Add(b, MotionKind.Spin, Vector3.up, 360f, 1f, "slit");
                blades.Add(b.GetComponent<Renderer>());
            }
            Part(n, PrimitiveType.Cylinder, new Vector3(1.3f, 1.62f, 0), new Vector3(0.12f, 0.75f, 0.12f), Dark, new Vector3(90, 0, 0));
            // 감김 롤 2개 (위·아래) + 자투리 통
            a.Add(ElectrodeDrum(n, 2.4f, 0.8f, 0, 0.7f, 0.8f, foil), MotionKind.Spin, Vector3.up, 120f, 1f, "rewind");
            a.Add(ElectrodeDrum(n, 2.4f, 2.3f, 0, 0.6f, 0.8f, foil), MotionKind.Spin, Vector3.up, -120f, 1f, "rewind");
            Part(n, PrimitiveType.Cube, new Vector3(1.95f, 0.3f, 0), new Vector3(0.5f, 0.6f, 1.8f), Dark);
            const float slitX = 1.3f, webY = 1.6f;
            var targets = new[] { new Vector3(2.4f, 2.0f, 0), new Vector3(2.4f, 1.1f, 0) };
            int lane = 0;
            foreach (var (z0, z1, scrap) in MachineCycle.SlitLanes(bladeZ, -0.7f, 0.7f))
            {
                float zc = (z0 + z1) * 0.5f, w = z1 - z0 - 0.03f;
                // 띠 끝: 제품 띠는 감김 롤로, 자투리 띠는 바깥으로 벌어지며 통으로
                var to = scrap ? new Vector3(1.95f, 0.65f, zc + Mathf.Sign(zc) * 0.15f) : new Vector3(targets[lane % 2].x, targets[lane % 2].y, zc);
                if (!scrap) lane++;
                var from = new Vector3(slitX, webY, zc);
                var d = to - from;
                var strip = Part(n, PrimitiveType.Cube, (from + to) * 0.5f, new Vector3(d.magnitude, FoilLook.Line, w), scrap ? foil : Slurry);
                strip.localRotation = Quaternion.LookRotation(d.normalized, Vector3.up) * Quaternion.Euler(0, -90, 0);
                if (!scrap)
                {
                    strip.localScale = new Vector3(d.magnitude, .04f, w);
                    var edge = Part(n, PrimitiveType.Cube, strip.localPosition-strip.localRotation*Vector3.forward*((w+.022f)*.5f),
                        new Vector3(d.magnitude, FoilLook.Line, .022f), foil);
                    edge.localRotation = strip.localRotation;
                }
            }
            // 버 표시: 가운데 잘린 선을 따라 작은 톱니
            var burrs = new List<Transform>();
            for (int i = 0; i < 5; i++)
            {
                var t = Part(n, PrimitiveType.Cube, new Vector3(slitX + 0.12f + i * 0.13f, webY + 0.05f + i * 0.06f, 0), new Vector3(0.04f, 0.05f, 0.04f), new Color(0.9f, 0.45f, 0.2f));
                t.gameObject.SetActive(false);
                burrs.Add(t);
            }
            Hook(n, v =>
            {
                float gap = Mathf.Lerp(0.0f, 0.3f, v.Gap);
                upper.localPosition = new Vector3(-0.6f, 2.0f + gap, 0);
                um.BasePos = upper.localPosition;
                frame.localPosition = new Vector3(-0.6f, 2.6f + gap, 0);
                after.localScale = new Vector3(1.9f, Mathf.Lerp(0.035f, 0.08f, v.Gap), 1.4f);
                pressed = after.localScale.y + 0.03f;
                foreach (var r in blades) n.SetPartColor(r, Color.Lerp(Steel, new Color(0.55f, 0.35f, 0.2f), v.Wear));
                // 칼이 닳으면 잘린 가장자리에 버(작은 톱니)
                foreach (var b in burrs) b.gameObject.SetActive(v.Wear > 0.6f || v.ShowDefect && v.RiskId == "burr");
            });
        }

        /// <summary>한 사이클(한 장·한 셀)의 길이 (초, 재생 배율 1 기준). 화면용 과장 값이고 실제 택트 타임이 아니다.</summary>
        public const float NotchPeriod = 1.0f, LamiPeriod = 1.1f, StackPeriod = 1.2f, WeldPeriod = 1.4f, FormPeriod = 1.2f,
            SealPeriod = 1.1f, DegasPeriod = 2.0f, TrimPeriod = 1.4f;

        void Notcher(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            a.Add(ElectrodeDrum(n, -1.2f, 1.0f, 0, 0.5f, 0.7f, CathodeFoil), MotionKind.Spin, Vector3.up, 150f, 1f, "feed");
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.5f, 0), new Vector3(1.8f, 1.0f, 2.4f), Dark);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.9f, 0), new Vector3(1.2f, 0.6f, 1.2f), Accent);
            Part(n, PrimitiveType.Cube, new Vector3(0, 2.3f, 0), new Vector3(0.4f, 0.2f, 0.4f), Warm);
            // 금형 펀치 또는 레이저 빔 (노칭 방식에 따라 하나만 보임). 둘 다 노칭 사이클을 따른다 (12.5)
            var punch = Part(n, PrimitiveType.Cube, new Vector3(0, 1.45f, 0), new Vector3(0.5f, 0.3f, 0.75f), Steel);
            a.AddCycle(punch, "notching", Vector3.down, 0.33f, NotchPeriod, "notch");
            var beam = Part(n, PrimitiveType.Cylinder, new Vector3(0, 1.3f, 0), new Vector3(0.05f, 0.3f, 0.05f), Red);
            a.AddBlink(beam, Red, new Color(1f, 0.8f, 0.8f), 0.2f, "notch");
            // 이어진 전극 띠 (가운데 검은 코팅 + 한쪽 가장자리 호일 여백)
            const float cutX = -0.25f, pitch = 0.5f, coatZ = 0.6f, marginZ = 0.14f, stripY = 1.05f;
            float marginC = coatZ * 0.5f + marginZ * 0.5f;
            Part(n, PrimitiveType.Cube, new Vector3((-1.0f + cutX) * 0.5f, stripY, 0), new Vector3(cutX + 1.0f, 0.03f, coatZ), Slurry);
            Part(n, PrimitiveType.Cube, new Vector3((-1.0f + cutX) * 0.5f, stripY, marginC), new Vector3(cutX + 1.0f, FoilLook.Line, marginZ), CathodeFoil);
            // 이번 사이클에 금형 아래로 들어온 한 칸 → 잘리면 낱장 (탭만 남고 양옆 여백은 자투리)
            var lead = Part(n, PrimitiveType.Cube, new Vector3(0, stripY, 0), new Vector3(pitch, 0.03f, coatZ), Slurry);
            var leadMargin = Part(n, PrimitiveType.Cube, new Vector3(0, stripY, marginC), new Vector3(pitch, FoilLook.Line, marginZ), CathodeFoil);
            var row = MachineCycle.NotchRow(pitch, pitch * 0.3f);
            var tabPiece = Part(n, PrimitiveType.Cube, new Vector3(0, stripY, marginC), new Vector3(row.tab, FoilLook.Line, marginZ), CathodeFoil);
            // 낱장 이송 그리퍼 (잘린 낱장을 집어 오른쪽으로)
            var gripper = Part(n, PrimitiveType.Cube, new Vector3(0.5f, 1.35f, 0), new Vector3(0.3f, 0.15f, 0.5f), Warm);
            var scraps = ScrapPool.For(n);
            int lastCut = int.MinValue;
            bool laser = true;
            a.AddCycle(null, "notching", Vector3.zero, 0f, NotchPeriod, "notch", 0, (ph, idx) =>
            {
                float feed = MachineCycle.Segment01("notching", "보냄", ph);
                float cut = MachineCycle.Deform01("notching", ph);
                float away = WorkpieceTimeline.Phase(ph, 0.62f, 0.95f);
                // 자르기 전: 띠 끝이 한 칸만큼 나옴 · 자른 뒤: 낱장이 살짝 떨어졌다가 그리퍼에 실려 오른쪽으로
                float len = cut > 0f ? pitch : pitch * Mathf.Max(0.02f, feed);
                float x0 = cutX + 0.04f * cut + 0.9f * away;
                var c = new Vector3(x0 + len * 0.5f, stripY + 0.25f * Mathf.Sin(Mathf.PI * away), 0);
                bool show = ph < 0.95f;
                lead.gameObject.SetActive(show);
                lead.localPosition = c;
                lead.localScale = new Vector3(len, 0.03f, coatZ);
                leadMargin.gameObject.SetActive(show && cut <= 0f);
                leadMargin.localPosition = c + new Vector3(0, 0, marginC);
                leadMargin.localScale = new Vector3(len, FoilLook.Line, marginZ);
                tabPiece.gameObject.SetActive(show && cut > 0f);
                tabPiece.localPosition = c + new Vector3(row.left + row.tab * 0.5f - pitch * 0.5f, 0, marginC);
                gripper.localPosition = new Vector3(Mathf.Max(0.5f, c.x), 1.35f + 0.2f * (1f - WorkpieceTimeline.Phase(ph, 0.55f, 0.62f)), 0);
                // 레이저: 빔이 탭 윤곽을 따라 지나감
                if (laser)
                {
                    float trace = WorkpieceTimeline.Phase(ph, 0.35f, 0.6f);
                    beam.localPosition = new Vector3(cutX + pitch * trace, 1.3f, marginC - marginZ * 0.5f);
                }
                // 잘리는 순간 양옆 여백이 자투리로 떨어진다
                if (cut >= 1f && idx != lastCut)
                {
                    lastCut = idx;
                    var b = new Vector3(cutX, stripY, marginC);
                    scraps.Spawn(b + new Vector3(row.left * 0.5f, 0, 0), new Vector3(row.left, FoilLook.Line, marginZ), CathodeFoil, new Vector3(-0.3f, 0.4f, 0.8f), new Vector3(200f, 0, 90f));
                    scraps.Spawn(b + new Vector3(pitch - row.right * 0.5f, 0, 0), new Vector3(row.right, FoilLook.Line, marginZ), CathodeFoil, new Vector3(0.3f, 0.4f, 0.8f), new Vector3(-180f, 0, -70f));
                }
            });
            // 진공건조기
            n.AddCover(Part(n, PrimitiveType.Cylinder, new Vector3(0, 0.6f, -2.2f), new Vector3(1.0f, 0.6f, 1.0f), Steel));
            // 속 보기: 잘린 낱장이 오른쪽에 쌓여 묶음이 두꺼워짐 → 진공건조기로
            var sheet = Part(n, PrimitiveType.Cube, new Vector3(0.9f, 1.07f, 0), new Vector3(0.6f, 0.12f, 0.6f), Slurry);
            Pass(n, p =>
            {
                sheet.gameObject.SetActive(p >= 0f);
                if (p < 0f) return;
                float h = Mathf.Lerp(0.02f, 0.14f, WorkpieceTimeline.Phase(p, 0f, 0.7f));
                sheet.localScale = new Vector3(0.5f, h, 0.6f);
                sheet.localPosition = Vector3.Lerp(new Vector3(0.95f, 1.0f + h * 0.5f, 0), new Vector3(0, 0.75f, -2.2f), WorkpieceTimeline.Phase(p, 0.7f, 0.85f));
            });
            var lamp = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0, 1.25f, -2.2f), new Vector3(0.3f, 0.1f, 0.3f), LampOff), LampOff, HeatColor(0.5f), 0.7f, "dry");
            Hook(n, v =>
            {
                laser = v.Laser;
                punch.gameObject.SetActive(!v.Laser);
                beam.gameObject.SetActive(v.Laser);
                lamp.On = HeatColor(v.Heat);
            });
        }

        void Stacker(string id, string title, Vector3 p, bool azs, bool folding)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(2.4f, 0.8f, 2.4f), Dark);
            // 쌓이는 전극 (최대 12장 보임, 적층 수에 비례). 음극은 정렬 공차만큼 어긋나 보임 (과장)
            var sheets = new List<Transform>();
            for (int i = 0; i < VisualParams.MaxVisibleLayers; i++)
                sheets.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 0.86f + i * 0.07f, 0), new Vector3(1.2f, 0.04f, 1.4f),
                    i % 2 == 0 ? CathodeFoil : AnodeFoil));
            // 탭 (양방향 셀: 양극·음극이 서로 반대쪽 끝)
            var tabA = Part(n, PrimitiveType.Cube, new Vector3(0, 1.2f, -0.8f), new Vector3(0.5f, 0.04f, 0.3f), Steel);
            var tabB = Part(n, PrimitiveType.Cube, new Vector3(0, 1.2f, 0.8f), new Vector3(0.5f, 0.04f, 0.3f), AnodeFoil);
            Transform unit = null;
            Renderer heatPart;
            if (azs)
            {
                // 분리막 롤 + Z 접기 헤드 + 히트프레스
                a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(0, 2.6f, 0), new Vector3(0.6f, 0.6f, 0.6f), Color.white, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, 180f, 1f, "fold");
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.5f, 2.0f, 0), new Vector3(0.15f, 0.5f, 1.5f), Color.white), MotionKind.Stroke, Vector3.right, 1.0f, 0.8f, "fold");
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 2.25f, 0.9f), new Vector3(0.3f, 0.3f, 0.3f), Accent), MotionKind.Stroke, Vector3.down, 0.6f, 0.8f, "stack");
                var press = Part(n, PrimitiveType.Cube, new Vector3(1.6f, 1.6f, 0), new Vector3(0.8f, 0.3f, 1.6f), Warm);
                a.Add(press, MotionKind.Stroke, Vector3.down, 0.4f, 1.0f, "press");
                Part(n, PrimitiveType.Cube, new Vector3(1.6f, 0.5f, 0), new Vector3(0.8f, 1.0f, 1.6f), Dark);
                heatPart = press.GetComponent<Renderer>();
            }
            else
            {
                // 라미네이션 롤러 쌍 + 쌓기 팔
                var r1 = Part(n, PrimitiveType.Cylinder, new Vector3(-1.5f, 0.9f, 0), new Vector3(0.5f, 0.9f, 0.5f), Warm, new Vector3(90, 0, 0));
                a.Add(r1, MotionKind.Spin, Vector3.up, 200f, 1f, "lami");
                a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-1.5f, 1.4f, 0), new Vector3(0.5f, 0.9f, 0.5f), Warm, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, -200f, 1f, "lami");
                // 라미 롤러 사이를 지나 들어오는 단위 셀 (라미네이션 공정 중에만 보임)
                unit = Part(n, PrimitiveType.Cube, new Vector3(-1.5f, 1.15f, 0), new Vector3(1.0f, 0.06f, 1.4f), Color.white);
                unit.gameObject.SetActive(false);
                // 롤 앞의 이어진 네 겹 띠 + 롤 뒤 칼 (라미 사이클, 12.5)
                Part(n, PrimitiveType.Cube, new Vector3(-2.2f, 1.15f, 0), new Vector3(1.1f, 0.05f, 1.3f), Color.white);
                Part(n, PrimitiveType.Cube, new Vector3(-2.2f, 1.18f, 0), new Vector3(1.1f, 0.02f, 1.0f), Slurry);
                var knife = Part(n, PrimitiveType.Cube, new Vector3(-0.95f, 1.75f, 0), new Vector3(0.04f, 0.4f, 1.5f), Steel);
                a.AddCycle(knife, "lami", Vector3.down, 0.42f, LamiPeriod, "lami");
                var piece = Part(n, PrimitiveType.Cube, new Vector3(-0.9f, 1.15f, 0), new Vector3(0.5f, 0.05f, 1.3f), Color.white);
                var pieceCoat = Part(n, PrimitiveType.Cube, new Vector3(-0.9f, 1.18f, 0), new Vector3(0.4f, 0.02f, 1.0f), Slurry);
                a.AddCycle(null, "lami", Vector3.zero, 0f, LamiPeriod, "lami", 0, (ph, idx) =>
                {
                    float feed = MachineCycle.Segment01("lami", "롤 통과", ph), cut = MachineCycle.Deform01("lami", ph);
                    float go = WorkpieceTimeline.Phase(ph, 0.8f, 1f);
                    // 자르기 전엔 롤 뒤로 띠 끝이 나오고, 잘리면 단위 셀 하나가 떨어져 쌓는 곳으로
                    float len = cut > 0f ? 0.5f : 0.5f * Mathf.Max(0.05f, feed);
                    var c = new Vector3(-1.2f + len * 0.5f + 0.06f * cut + 0.9f * go, 1.15f + 0.3f * Mathf.Sin(Mathf.PI * go), 0);
                    piece.localPosition = c;
                    piece.localScale = new Vector3(len, 0.05f, 1.3f);
                    pieceCoat.localPosition = c + new Vector3(0, 0.03f, 0);
                    pieceCoat.localScale = new Vector3(len * 0.8f, 0.02f, 1.0f);
                });
                if (folding)
                {
                    // 긴 분리막 띠와 말아 접는 팔
                    Part(n, PrimitiveType.Cube, new Vector3(-0.3f, 0.83f, 0), new Vector3(2.6f, 0.03f, 1.6f), Color.white);
                    a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 1.9f, 0), new Vector3(1.5f, 0.08f, 1.5f), Color.white), MotionKind.Spin, Vector3.forward, -180f, 1f, "fold");
                    Part(n, PrimitiveType.Cylinder, new Vector3(0, 1.9f, 0), new Vector3(0.16f, 1.0f, 0.16f), Accent, new Vector3(90, 0, 0));
                }
                else
                {
                    // 쌓기 팔: 집기 → 옮김 → 내려놓기 → 복귀 (스택 사이클)
                    var arm = Part(n, PrimitiveType.Cube, new Vector3(-0.9f, 2.2f, 0), new Vector3(0.3f, 0.3f, 1.8f), Accent);
                    a.AddCycle(arm, "stack", Vector3.down, 0.7f, StackPeriod, "stack", 0, (ph, idx) =>
                    {
                        float x = Mathf.Lerp(-0.9f, 0f, MachineCycle.Segment01("stack", "옮김", ph)) - 0.9f * MachineCycle.Segment01("stack", "복귀", ph);
                        // 집을 때 한 번 내려갔다 오고, 내려놓을 때 다시 내려감
                        float down = Mathf.Max(MachineCycle.Tool01("stack", ph), Mathf.Sin(Mathf.PI * MachineCycle.Segment01("stack", "집기", ph)));
                        arm.localPosition = new Vector3(x, 2.2f - 0.7f * Mathf.Clamp01(down), 0);
                    });
                }
                heatPart = r1.GetComponent<Renderer>();
            }
            // 속 보기: 진행률만큼만 쌓여 있음
            int layers = VisualParams.MaxVisibleLayers;
            float stackP = -1f;
            var offsets = new float[sheets.Count];
            int Shown() => stackP < 0f ? layers : Mathf.Max(1, Mathf.CeilToInt(layers * WorkpieceTimeline.Phase(stackP, 0.1f, 0.75f)));
            // Z폴딩은 다 쌓은 뒤 옆의 열 프레스로 옮겨 누른다
            float Slide() => azs && stackP >= 0f ? 1.6f * WorkpieceTimeline.Phase(stackP, 0.75f, 0.92f) : 0f;
            Pass(n, p =>
            {
                stackP = p;
                for (int i = 0; i < sheets.Count; i++)
                {
                    sheets[i].gameObject.SetActive(i < Shown());
                    var at = sheets[i].localPosition;
                    sheets[i].localPosition = new Vector3(offsets[i] + Slide(), at.y, at.z);
                }
                float top = 0.86f + Shown() * 0.07f;
                tabA.localPosition = new Vector3(Slide(), top, -0.8f);
                tabB.localPosition = new Vector3(Slide(), top, 0.8f);
                if (unit == null) return;
                unit.gameObject.SetActive(p >= 0f && p < 0.1f);
                unit.localPosition = new Vector3(Mathf.Lerp(-2.6f, -0.4f, Mathf.Clamp01(p / 0.1f)), 1.15f, 0);
            });
            Hook(n, v =>
            {
                layers = v.Layers;
                for (int i = 0; i < sheets.Count; i++)
                {
                    sheets[i].gameObject.SetActive(i < Shown());
                    float off = i % 2 == 1 ? (i % 4 == 1 ? 1f : -1f) * v.Misalign * 0.18f : 0f;
                    offsets[i] = off;
                    sheets[i].localPosition = new Vector3(off + Slide(), 0.86f + i * 0.07f, 0);
                }
                float top = 0.86f + Shown() * 0.07f;
                tabA.localPosition = new Vector3(Slide(), top, -0.8f);
                tabB.localPosition = new Vector3(Slide(), top, 0.8f);
                n.SetPartColor(heatPart, HeatColor(v.Heat));
            });
        }

        void Welder(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(1.8f, 0.9f, 2.6f), Dark);
            var stack = Part(n, PrimitiveType.Cube, new Vector3(0, 1.05f, 0), new Vector3(0.95f, 0.3f, 1.2f), Slurry);
            var leads = new List<Transform>();
            var sparkR = new List<Renderer>();
            var sparkOn = HeatColor(0.5f);
            var scraps = ScrapPool.For(n);
            for (int i = 0; i < 2; i++)
            {
                float z = i == 0 ? -0.75f : 0.75f;
                var foil = i == 0 ? CathodeFoil : AnodeFoil;
                // 흩어진 탭 → 모은 탭
                a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0, 1.05f, z), new Vector3(0.45f, 0.06f, 0.3f), foil), foil, Green, 0.6f, "gather");
                var horn = Part(n, PrimitiveType.Cube, new Vector3(0, 1.75f, z), new Vector3(0.35f, 0.7f, 0.2f), Accent);
                a.AddCycle(horn, "tab_weld", Vector3.down, 0.55f, WeldPeriod, "lead");
                leads.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, z * 1.35f), new Vector3(0.45f, 0.04f, 0.4f), foil));
                var spark = Part(n, PrimitiveType.Cube, new Vector3(0.3f, 1.14f, z), new Vector3(0.1f, 0.1f, 0.1f), LampOff);
                sparkR.Add(spark.GetComponent<Renderer>());
                // 모은 탭 묶음 (눌리면 납작) · 탭 끝 (칼이 자름) · 칼
                var bundle = Part(n, PrimitiveType.Cube, new Vector3(0, 1.12f, z * 1.12f), new Vector3(0.4f, 0.1f, 0.18f), foil);
                var tip = Part(n, PrimitiveType.Cube, new Vector3(0, 1.12f, z * 1.45f), new Vector3(0.4f, 0.03f, 0.2f), foil);
                var cutter = Part(n, PrimitiveType.Cube, new Vector3(0, 1.75f, z * 1.32f), new Vector3(0.5f, 0.4f, 0.03f), Steel);
                a.AddCycle(cutter, "tab_weld", Vector3.down, 0.55f, WeldPeriod, "lead", 1);
                var tipFoil = foil;
                int lastCut = int.MinValue;
                a.AddCycle(null, "tab_weld", Vector3.zero, 0f, WeldPeriod, "lead", 0, (ph, idx) =>
                {
                    float press = MachineCycle.Deform01("tab_weld", ph);
                    bundle.localScale = new Vector3(0.4f, Mathf.Lerp(0.1f, 0.035f, press), 0.18f);
                    bool on = MachineCycle.InContact("tab_weld", ph) && Mathf.Repeat(ph * 40f, 1f) < 0.5f;
                    n.SetPartColor(spark.GetComponent<Renderer>(), on ? sparkOn : LampOff);
                    float cut = MachineCycle.Deform01("tab_weld", ph, 1);
                    tip.gameObject.SetActive(cut < 1f);
                    if (cut >= 1f && idx != lastCut)
                    {
                        lastCut = idx;
                        scraps.Spawn(tip.localPosition, tip.localScale, tipFoil, new Vector3(0.2f, 0.3f, Mathf.Sign(z) * 0.7f), new Vector3(160f, 0, 40f));
                    }
                });
            }
            Part(n, PrimitiveType.Cube, new Vector3(0.75f, 1.6f, 0), new Vector3(0.2f, 1.4f, 2.2f), Steel);
            // 속 보기: 스택이 들어오고 리드가 양쪽에서 다가와 붙는다
            Pass(n, t =>
            {
                float into = t < 0f ? 1f : WorkpieceTimeline.Phase(t, 0f, 0.3f), join = t < 0f ? 1f : WorkpieceTimeline.Phase(t, 0.5f, 0.8f);
                stack.localPosition = new Vector3(-0.9f * (1f - into), 1.05f, 0);
                for (int i = 0; i < leads.Count; i++)
                    leads[i].localPosition = new Vector3(0, 1.1f, (i == 0 ? -1f : 1f) * (1.0f + 0.35f * (1f - join)));
            });
            Hook(n, v => sparkOn = HeatColor(v.Heat));
        }

        void VacuumSealer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 2.2f), Dark);
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.45f, 0), new Vector3(1.8f, 1.1f, 2.0f), Steel));
            var pouch = Part(n, PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(1.2f, 0.12f, 1.5f), PouchColor);
            var bar = Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.5f, 0), new Vector3(0.16f, 0.2f, 1.6f), Warm);
            a.AddCycle(bar, "vacuum_seal", Vector3.down, 0.38f, SealPeriod, "close");
            var stripe = Part(n, PrimitiveType.Cube, new Vector3(0.55f, 1.05f, 0), new Vector3(0.12f, 0.012f, 1.5f), Color.white);
            a.AddCycle(null, "vacuum_seal", Vector3.zero, 0f, SealPeriod, "close", 0, (ph, idx) =>
            {
                float d = MachineCycle.Deform01("vacuum_seal", ph);
                stripe.gameObject.SetActive(d > 0f);
                stripe.localPosition = new Vector3(0.55f + pouch.localPosition.x, pouch.localPosition.y + pouch.localScale.y * 0.5f + 0.006f, 0);
                n.SetPartColor(stripe.GetComponent<Renderer>(), Color.Lerp(PouchColor, Color.white, d));
            });
            Part(n, PrimitiveType.Cylinder, new Vector3(-0.6f, 2.2f, 0.5f), new Vector3(0.5f, 0.3f, 0.5f), Accent);
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 2.55f, 0.5f), new Vector3(0.25f, 0.1f, 0.25f), LampOff), LampOff, Green, 0.4f, "evacuate");
            // 속 보기: 부푼 파우치가 납작하게 달라붙는다
            Pass(n, t =>
            {
                float h = t < 0f ? 0.12f : Mathf.Lerp(0.34f, 0.12f, WorkpieceTimeline.Phase(t, 0f, 0.5f));
                float x = t < 0f ? 0f : Mathf.Lerp(0f, -0.12f, WorkpieceTimeline.Phase(t, 0.5f, 1f));
                pouch.localScale = new Vector3(1.2f, h, 1.5f);
                pouch.localPosition = new Vector3(x, 0.92f + h * 0.5f, 0);
            });
            var br = bar.GetComponent<Renderer>();
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                n.SetPartColor(br, HeatColor(v.Heat));
            });
        }

        void Tester(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(3.0f, 0.9f, 1.8f), Dark);
            var cell = Part(n, PrimitiveType.Cube, new Vector3(0, 0.98f, 0), new Vector3(0.8f, 0.12f, 1.3f), PouchColor);
            var label = Part(n, PrimitiveType.Cube, new Vector3(0, 1.05f, 0), new Vector3(0.3f, 0.02f, 0.3f), Green);
            // 등급 스티커 붙이는 팔 (오른쪽) · 카메라와 검사등 (왼쪽)
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.7f, 1.7f, 0), new Vector3(0.3f, 0.6f, 0.3f), Accent), MotionKind.Stroke, Vector3.down, 0.35f, 0.9f, "grade");
            Part(n, PrimitiveType.Cube, new Vector3(0.7f, 2.2f, 0), new Vector3(0.2f, 0.2f, 1.8f), Steel);
            Part(n, PrimitiveType.Cube, new Vector3(-0.7f, 2.2f, 0), new Vector3(0.2f, 0.2f, 1.8f), Steel);
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.7f, 1.9f, -0.4f), new Vector3(0.25f, 0.2f, 0.25f), Steel), MotionKind.Stroke, Vector3.forward, 0.8f, 1.4f, "check");
            for (int i = 0; i < 5; i++)
            {
                var m = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-1.2f + i * 0.28f, 0.7f, -0.93f), new Vector3(0.2f, 0.14f, 0.05f), LampOff), LampOff, Green, 1.4f, "check");
                m.Phase = i * 0.28f;
            }
            Pass(n, t =>
            {
                float x = t < 0f ? 0f : Mathf.Lerp(1.3f, -1.2f, t);
                cell.localPosition = new Vector3(x, 0.98f, 0);
                label.localPosition = new Vector3(x, 1.05f, 0);
                label.gameObject.SetActive(t < 0f || t > 0.3f);
            });
        }

        void Sealer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            var sealGlow = Color.white;
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 2.2f), Dark);
            var pouch = Part(n, PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(1.2f, 0.1f, 1.5f), PouchColor);
            float pouchTop = 1.05f;
            // 속 보기: 얇은 필름 → 눌러 만든 컵 → 스택이 들어가 두꺼워짐
            Pass(n, p =>
            {
                float h = p < 0f ? 0.1f : 0.03f + 0.05f * WorkpieceTimeline.Phase(p, 0f, 0.3f) + 0.09f * WorkpieceTimeline.Phase(p, 0.35f, 0.65f);
                pouch.localScale = new Vector3(1.2f, h, 1.5f);
                pouch.localPosition = new Vector3(0, 0.95f + h * 0.5f, 0);
                pouchTop = 0.95f + h;
            });
            // 컵 성형 펀치, 스택 넣기, 실링 바
            var formPunch = Part(n, PrimitiveType.Cube, new Vector3(-0.3f, 1.45f, 0), new Vector3(0.5f, 0.2f, 0.7f), Steel);
            a.AddCycle(formPunch, "forming", Vector3.down, 0.4f, FormPeriod, "form");
            var cup = Part(n, PrimitiveType.Cube, new Vector3(-0.3f, 1.06f, 0), new Vector3(0.52f, 0.01f, 0.72f), new Color(0.55f, 0.53f, 0.46f));
            a.AddCycle(null, "forming", Vector3.zero, 0f, FormPeriod, "form", 0, (ph, idx) =>
            {
                // 눌린 깊이만큼 어두운 홈 (모서리가 늘어나 얇아지는 것을 색으로 과장)
                float depth = 0.12f * MachineCycle.Deform01("forming", ph);
                cup.gameObject.SetActive(depth > 0.002f);
                cup.localScale = new Vector3(0.52f, depth, 0.72f);
                cup.localPosition = new Vector3(-0.3f, pouchTop - depth * 0.5f + 0.006f, 0);
            });
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 1.12f, -1.2f), new Vector3(0.6f, 0.12f, 0.7f), Dark), MotionKind.Stroke, Vector3.forward, 1.1f, 1.2f, "insert");
            var bar = Part(n, PrimitiveType.Cube, new Vector3(0, 1.8f, 0.55f), new Vector3(1.8f, 0.3f, 0.3f), Warm);
            a.AddCycle(bar, "insert_seal", Vector3.down, 0.6f, SealPeriod, "seal");
            var stripe = Part(n, PrimitiveType.Cube, new Vector3(0, 1.06f, 0.6f), new Vector3(1.2f, 0.012f, 0.22f), Color.white);
            var stripeR = stripe.GetComponent<Renderer>();
            a.AddCycle(null, "insert_seal", Vector3.zero, 0f, SealPeriod, "seal", 0, (ph, idx) =>
            {
                // 바가 문 자리만 납작해지고 밝아짐. 실링 온도가 낮으면 덜 밝다
                float d = MachineCycle.Deform01("insert_seal", ph);
                stripe.gameObject.SetActive(d > 0f);
                stripe.localPosition = new Vector3(0, pouchTop + 0.006f, 0.6f);
                n.SetPartColor(stripeR, Color.Lerp(PouchColor, sealGlow, d));
            });
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.4f, 0.9f), new Vector3(0.2f, 1.0f, 0.2f), Steel);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.4f, -0.9f), new Vector3(0.2f, 1.0f, 0.2f), Steel);
            var br = bar.GetComponent<Renderer>();
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                n.SetPartColor(br, HeatColor(v.Heat));
                sealGlow = Color.Lerp(new Color(0.85f, 0.82f, 0.72f), Color.white, v.Heat);
            });
        }

        void Filler(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(2.0f, 0.9f, 2.0f), Dark);
            Part(n, PrimitiveType.Cylinder, new Vector3(0.5f, 1.7f, 0.5f), new Vector3(0.8f, 0.8f, 0.8f), Accent);
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0.5f, 2.6f, 0.5f), new Vector3(0.25f, 0.1f, 0.25f), LampOff), LampOff, Green, 0.4f, "vacuum");
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.2f, 1.4f, -0.2f), new Vector3(0.12f, 0.5f, 0.12f), Steel), MotionKind.Stroke, Vector3.down, 0.25f, 1.0f, "inject");
            Part(n, PrimitiveType.Cube, new Vector3(-0.2f, 1.0f, -0.2f), new Vector3(0.6f, 0.1f, 0.9f), PouchColor);
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-0.2f, 1.07f, -0.2f), new Vector3(0.4f, 0.03f, 0.6f), PouchColor), PouchColor, Blue, 0.9f, "wet");
            // 주액량 게이지
            Part(n, PrimitiveType.Cube, new Vector3(1.05f, 1.2f, -0.6f), new Vector3(0.1f, 0.8f, 0.2f), LampOff);
            var gauge = Part(n, PrimitiveType.Cube, new Vector3(1.08f, 0.85f, -0.6f), new Vector3(0.1f, 0.4f, 0.16f), Blue);
            // 속 보기: 넣는 만큼 게이지가 줄어듦
            float full = 0.4f, fillP = -1f;
            void LayGauge()
            {
                float h = Mathf.Max(0.02f, full * (1f - 0.9f * WorkpieceTimeline.Phase(fillP, 0.33f, 0.66f)));
                gauge.localScale = new Vector3(0.1f, h, 0.16f);
                gauge.localPosition = new Vector3(1.08f, 0.81f + h * 0.5f, -0.6f);
            }
            Pass(n, p => { fillP = p; LayGauge(); });
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                full = Mathf.Lerp(0.1f, 0.78f, v.Fill);
                LayGauge();
            });
        }

        void Formation(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            var cab = Part(n, PrimitiveType.Cube, new Vector3(0, 1.3f, 0), new Vector3(2.2f, 2.6f, 1.6f), Dark);
            n.AddCover(cab);
            // 속 보기: 선반에 꽂힌 셀이 충전되며 색이 바뀜
            var cells = new List<Transform>();
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
                cells.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.6f + c * 0.6f, 0.4f + r * 0.75f, 0), new Vector3(0.12f, 0.5f, 0.9f), PouchColor));
            Pass(n, p =>
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    cells[i].gameObject.SetActive(p >= 0f && p * 3.2f > (float)i / cells.Count);
                    // 첫 충전(~0.6) → 충방전: 방전(0.6~0.8) 뒤 다시 충전(0.8~1)
                    float charged = WorkpieceTimeline.Phase(p, 0.1f, 0.6f) - 0.8f * WorkpieceTimeline.Phase(p, 0.6f, 0.8f) + 0.8f * WorkpieceTimeline.Phase(p, 0.8f, 1f);
                    if (p >= 0f) n.SetPartColor(cells[i].GetComponent<Renderer>(), Color.Lerp(PouchColor, Green, 0.6f * charged));
                }
            });
            // 충전(초록) 두 줄 · 방전(파랑) 한 줄 표시등
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                var lamp = Part(n, PrimitiveType.Cube, new Vector3(-0.6f + c * 0.6f, 0.6f + r * 0.75f, -0.82f), new Vector3(0.4f, 0.12f, 0.05f), LampOff);
                var m = r < 2 ? a.AddBlink(lamp, LampOff, Green, 0.8f, "charge") : a.AddBlink(lamp, LampOff, Blue, 0.8f, "discharge");
                m.Phase = c * 0.15f;
            }
            // 트레이 넣기
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 0.15f, -1.3f), new Vector3(1.4f, 0.12f, 0.6f), PouchColor), MotionKind.Stroke, Vector3.forward, 0.5f, 1.2f, "load");
            // 전압 게이지 (충전 상한 전압)
            Part(n, PrimitiveType.Cube, new Vector3(1.15f, 1.3f, -0.4f), new Vector3(0.08f, 2.0f, 0.3f), LampOff);
            var volt = Part(n, PrimitiveType.Cube, new Vector3(1.18f, 0.8f, -0.4f), new Vector3(0.08f, 1.0f, 0.24f), Green);
            var cr = cab.GetComponent<Renderer>();
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                float h = Mathf.Lerp(0.6f, 1.9f, v.Fill);
                volt.localScale = new Vector3(0.08f, h, 0.24f);
                volt.localPosition = new Vector3(1.18f, 0.32f + h * 0.5f, -0.4f);
                n.SetPartColor(cr, Color.Lerp(Dark, new Color(0.45f, 0.22f, 0.18f), v.Heat * 0.8f));
            });
        }

        void Aging(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, 0), new Vector3(2.4f, 2.2f, 2.0f), new Color(0.55f, 0.50f, 0.70f)));
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, -1.02f), new Vector3(1.6f, 1.6f, 0.05f), new Color(0.75f, 0.85f, 0.95f)));
            // 속 보기: 선반의 셀들, 그중 하나가 나와 디개싱으로
            var rack = new List<Transform>();
            for (int r = 0; r < 3; r++)
            {
                rack.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f + r * 0.6f, 0), new Vector3(2.0f, 0.04f, 1.6f), Steel));
                for (int c = 0; c < 3; c++)
                    rack.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.65f + c * 0.65f, 0.49f + r * 0.6f, 0), new Vector3(0.5f, 0.12f, 0.8f), PouchColor));
            }
            var moving = rack[7];   // 가운데 선반 오른쪽 셀
            System.Action<float> setAging = null;
            var home = moving.localPosition;
            var homes = rack.ConvertAll(r => r.localPosition);
            float hotness = 0.5f;
            Pass(n, p =>
            {
                setAging?.Invoke(p);
                // 함침(~0.15): 셀이 선반에 들어옴 → 고온(0.15~0.25): 주황으로 데워짐 → 상온(0.25~0.33): 식음
                float slide = p < 0f ? 1f : WorkpieceTimeline.Phase(p, 0f, 0.12f);
                float warm = WorkpieceTimeline.Phase(p, 0.15f, 0.22f) - WorkpieceTimeline.Phase(p, 0.25f, 0.32f);
                for (int i = 0; i < rack.Count; i++)
                {
                    rack[i].gameObject.SetActive(p >= 0f);
                    if (i % 4 == 0) continue;   // 선반 판
                    rack[i].localPosition = homes[i] + new Vector3(0, 0, -1.2f * (1f - slide));
                    if (p >= 0f) n.SetPartColor(rack[i].GetComponent<Renderer>(), Color.Lerp(PouchColor, HeatColor(hotness), 0.6f * Mathf.Max(0f, warm)));
                }
                float q = WorkpieceTimeline.Phase(p, 0.33f, 0.5f);
                if (q > 0f) moving.localPosition = Vector3.Lerp(home, new Vector3(1.5f, 1.15f, 0.2f), q);
                float flat = WorkpieceTimeline.Phase(p, 0.45f, 0.66f);
                // 트리밍(0.66~): 가스 주머니를 잘라 폭이 줄어든다
                moving.localScale = new Vector3(0.5f - 0.16f * WorkpieceTimeline.Phase(p, 0.66f, 0.85f), p < 0f ? 0.12f : Mathf.Lerp(0.16f, 0.09f, flat), 0.8f);
            });
            var lamps = new List<Motion>();
            for (int i = 0; i < 4; i++)
            {
                var m = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-0.6f + i * 0.4f, 2.0f, -1.05f), new Vector3(0.2f, 0.08f, 0.04f), LampOff),
                    LampOff, HeatColor(0.5f), 1.6f, "age");
                m.Phase = i * 0.4f;
                lamps.Add(m);
            }
            // 보관 일수 막대
            var days = Part(n, PrimitiveType.Cube, new Vector3(0, 0.22f, -1.06f), new Vector3(1.2f, 0.1f, 0.04f), Green);
            // 디개싱 진공 펌프 + 피스톤, 재실링 바
            Part(n, PrimitiveType.Cylinder, new Vector3(1.6f, 0.5f, 0.4f), new Vector3(0.6f, 0.5f, 0.6f), Steel);
            // 가스 주머니 (셀 오른쪽): 디개싱 중 부풀었다 쪼그라들고, 트리밍에서 잘려 나간다
            var pocket = Part(n, PrimitiveType.Cube, new Vector3(1.9f, 1.22f, 0.2f), new Vector3(0.3f, 0.14f, 0.8f), PouchColor);
            var hole = Part(n, PrimitiveType.Cube, new Vector3(1.9f, 1.3f, 0.2f), new Vector3(0.06f, 0.01f, 0.06f), Dark);
            var needle = Part(n, PrimitiveType.Cylinder, new Vector3(1.9f, 1.75f, 0.2f), new Vector3(0.05f, 0.25f, 0.05f), Steel);
            a.AddCycle(needle, "degassing", Vector3.down, 0.38f, DegasPeriod, "degas");
            var resealBar = Part(n, PrimitiveType.Cube, new Vector3(1.72f, 1.7f, 0.2f), new Vector3(0.1f, 0.15f, 0.9f), Warm);
            a.AddCycle(resealBar, "degassing", Vector3.down, 0.42f, DegasPeriod, "reseal", 1);
            var trimKnife = Part(n, PrimitiveType.Cube, new Vector3(1.76f, 1.85f, 0.2f), new Vector3(0.03f, 0.4f, 1.0f), Steel);
            a.AddCycle(trimKnife, "trimming", Vector3.down, 0.55f, TrimPeriod, "trim");
            var scraps = ScrapPool.For(n);
            float agingP = -1f;
            setAging = v => agingP = v;
            int lastTrim = int.MinValue;
            bool Trimming() => agingP >= 0.66f;
            a.AddCycle(null, "degassing", Vector3.zero, 0f, DegasPeriod, "degas", 0, (ph, idx) =>
            {
                if (Trimming()) return;
                bool on = agingP >= 0.33f;
                pocket.gameObject.SetActive(on);
                float pierced = MachineCycle.Deform01("degassing", ph);
                hole.gameObject.SetActive(on && pierced > 0f && ph < 0.85f);
                // 바늘이 뚫은 뒤 가스가 빠지며 납작해짐
                float h = Mathf.Lerp(0.16f, 0.04f, WorkpieceTimeline.Phase(ph, 0.4f, 0.8f));
                pocket.localScale = new Vector3(0.3f, h, 0.8f);
                pocket.localPosition = new Vector3(1.9f, 1.15f + h * 0.5f, 0.2f);
                hole.localPosition = new Vector3(1.9f, 1.15f + h + 0.006f, 0.2f);
            });
            a.AddCycle(null, "trimming", Vector3.zero, 0f, TrimPeriod, "trim", 0, (ph, idx) =>
            {
                if (!Trimming()) return;
                hole.gameObject.SetActive(false);
                float cut = MachineCycle.Deform01("trimming", ph);
                pocket.gameObject.SetActive(cut < 1f);
                pocket.localScale = new Vector3(0.3f, 0.04f, 0.8f);
                pocket.localPosition = new Vector3(1.9f, 1.17f, 0.2f);
                // 칼이 지나가는 순간 주머니 조각이 잘려 떨어진다
                if (cut >= 1f && idx != lastTrim)
                {
                    lastTrim = idx;
                    scraps.Spawn(pocket.localPosition, pocket.localScale, PouchColor, new Vector3(0.6f, 0.4f, 0f), new Vector3(0, 0, -160f));
                }
            });
            Hook(n, v =>
            {
                foreach (var m in lamps) m.On = HeatColor(v.Heat);
                hotness = v.HotHeat;
                float w = Mathf.Lerp(0.2f, 1.5f, v.Fill);
                days.localScale = new Vector3(w, 0.1f, 0.04f);
                days.localPosition = new Vector3(-0.75f + w * 0.5f, 0.22f, -1.06f);
            });
        }

        /// <summary>바닥 컨베이어 + 그 위를 움직이는 시트(전극)나 셀.</summary>
        void Conveyor(Vector3[] localPath, Color itemColor, int count, float speed, bool sheet, bool round = false)
        {
            var path = new Vector3[localPath.Length];
            for (int i = 0; i < localPath.Length; i++) path[i] = localPath[i];
            for (int i = 0; i < path.Length - 1; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                var go = Primitive(PrimitiveType.Cube);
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
            mover.Init(path, sheet && (itemColor == CathodeFoil || itemColor == AnodeFoil) ? Slurry : itemColor, count, speed, sheet, round);
            movers.Add(mover);
        }
    }
}
