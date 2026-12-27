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

        // 화면용 값. 새 외함의 양 끝에서 벨트를 잇는다.
        const float MixerHalf = 1.47f, CoaterHalf = 2.24f, PressHalf = 2.08f;
        const float MixerX = -15f, CoaterX = -8.5f, PressX = -1.5f;

        public EquipmentNode Find(string stepId)
        {
            foreach (var node in Nodes) if (node.StepId == stepId) return node;
            return null;
        }

        public LineMirror Mirror { get; private set; }

        /// <summary>창을 그린 직후 같은 공정과 규격으로 한 번 부른다.</summary>
        public void MirrorWorkpiece(WorkpieceView view, WorkpieceSpec spec, string stepId)
        {
            var group = view != null ? view.ActiveGroup : null;
            if (group != null && spec != null)
            {
                var steps = ProcessCatalog.Steps(spec.Method);
                for (int i=0;i<steps.Count;i++)
                {
                    if (steps[i].Key != stepId) continue;
                    var node = Find(steps[i].NodeId);
                    if (node == null) break;
                    if (passing != null) SetPassing(null,0);
                    if (Mirror == null) Mirror = new LineMirror(transform);
                    Mirror.Show(group,node,LineMirror.Fit(node,stepId,spec));
                    return;
                }
            }
            StopMirror();
        }

        public void StopMirror() => Mirror?.Hide();

        /// <summary>적층 방식이 바뀌면 다시 짓는다.</summary>
        public void Build(string stackingMethod)
        {
            if (root != null && builtStacking == stackingMethod) return;
            StopMirror();
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Kill(root.gameObject);
            }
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
            ZoneLabels.Add(("양극 라인", L(-12f, 0.2f, CathodeZ - 2.2f), "zone-cathode"));
            ZoneLabels.Add(("음극 라인", L(-12f, 0.2f, AnodeZ - 3f), "zone-anode"));
            ZoneLabels.Add(("조립", L(8.5f, 0.2f, -2.9f), "zone-assembly"));
            ZoneLabels.Add(("조립 (주액·실링)", L(11.6f, 0.2f, ActivationZ - 2.9f), "zone-assembly"));
            ZoneLabels.Add(("활성화", L(-0.6f, 0.2f, ActivationZ - 2.9f), "zone-activation"));

            // 전극 라인 (양극·음극 같은 설비, 집전체 색만 다름)
            foreach (var (pol, z, foil) in new[] { ("cathode", CathodeZ, CathodeFoil), ("anode", AnodeZ, AnodeFoil) })
            {
                string kor = pol == "cathode" ? "양극" : "음극";
                Mixer(pol + ".mixing", kor + " 믹서", new Vector3(MixerX, 0, z));
                Coater(pol + ".coating", kor + " 코터·건조로", new Vector3(CoaterX, 0, z), foil);
                RollPress(pol + ".rs", kor + " 롤프레스·슬리터", new Vector3(PressX, 0, z), foil);
                Conveyor(new[] { new Vector3(MixerX+MixerHalf, 0, z), new Vector3(CoaterX-CoaterHalf, 0, z) }, foil, 2, 0.6f, false);
                Conveyor(new[] { new Vector3(CoaterX+CoaterHalf, 0, z), new Vector3(PressX-PressHalf, 0, z) }, foil, 2, 0.8f, true);
                Conveyor(new[] { new Vector3(PressX+PressHalf, 0, z), new Vector3(3.5f, 0, z), new Vector3(3.5f, 0, z * 0.25f) },
                    foil, 4, 1.2f, true);
            }

            if (ProcessCatalog.IsCylinder(stackingMethod)) BuildCylinderLine(stackingMethod);
            else BuildPouchLine(stackingMethod);
            foreach (var n in Nodes)
            {
                // 화면용 값. 기존 도구를 작업대 위에 같은 비율로 넣는다.
                switch (DetailCatalog.KindOf(n.StepId))
                {
                    case "mixing": n.FitTools(-1.23f,1.23f,.40f,2.90f); break;
                    case "coating": n.FitTools(-3.36f,3.88f,.30f,2.26f); break;
                    case "rs": n.FitTools(-2.51f,2.76f,.30f,2.88f); break;
                }
                Anim(n).HoldTools = true;
                n.BuildCollider();
            }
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

        static readonly Color PouchColor = new Color(.76f, .80f, .85f);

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

        /// <summary>한 사이클(한 장·한 셀)의 길이 (초, 재생 배율 1 기준). 화면용 과장 값이고 실제 택트 타임이 아니다.</summary>
        public const float NotchPeriod = 1.0f, LamiPeriod = 1.1f, StackPeriod = 1.2f, WeldPeriod = 1.4f, FormPeriod = 1.2f,
            SealPeriod = 1.1f, DegasPeriod = 2.0f, TrimPeriod = 1.4f;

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
