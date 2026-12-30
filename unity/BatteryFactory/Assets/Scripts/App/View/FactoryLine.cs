// 공장 라인: 양극 라인(위)·음극 라인(아래) → 조립 → 활성화 순으로 설비를 기본 도형으로 배치한다.
// 이 파일은 설비와 벨트의 배치, 겉틀은 FactoryLine.Case.cs. 설비의 속은 창의 장면에서 온다 (설계 20).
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
        readonly List<ItemMover> movers = new List<ItemMover>();
        LineGoods goods;

        static readonly Color Floor = new Color(0.80f, 0.82f, 0.85f);
        static readonly Color CathodeZone = new Color(0.93f, 0.84f, 0.80f);
        static readonly Color AnodeZone = new Color(0.80f, 0.86f, 0.93f);
        static readonly Color AssemblyZone = new Color(0.84f, 0.90f, 0.82f);
        static readonly Color ActivationZone = new Color(0.90f, 0.86f, 0.94f);
        static readonly Color Steel = new Color(0.62f, 0.66f, 0.70f);
        static readonly Color Dark = new Color(0.25f, 0.27f, 0.30f);
        static readonly Color Belt = new Color(0.20f, 0.21f, 0.23f);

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
                    if (Mirror == null) Mirror = new LineMirror(transform);
                    Mirror.Show(group,node,LineMirror.Fit(node,stepId,spec));
                    return;
                }
            }
            StopMirror();
        }

        public void StopMirror() => Mirror?.Hide();

        /// <summary>쉬는 설비의 속.</summary>
        public LineSnapshot Resting { get; private set; }

        /// <summary>쉬는 설비와 벨트 위 제품을 이 규격으로 바꾼다. key가 같으면 아무것도 하지 않는다.</summary>
        public void SetProduct(string key, WorkpieceSpec spec)
        {
            if (spec.Method != builtStacking || !Resting.Request(key,spec)) return;
            FillBelts(spec);
        }

        /// <summary>매 프레임 부른다. 창이 꺼져 있을 때 설비를 한 대씩 채운다.</summary>
        public void PrepareRest(WorkpieceView view, System.Func<string,VisualParams> look) => Resting?.Step(view,look);

        void FillBelts(WorkpieceSpec spec)
        {
            var old = goods;
            goods = new LineGoods(spec);
            foreach (var m in movers) m.Fill(goods);
            if (loadKind != null)
            {
                loadKind = null;
                if (ByCart) Load(GoodsFor(moveKey.Split('>')[0]));
            }
            old?.Dispose();
        }

        void OnDestroy()
        {
            Resting?.Clear();
            goods?.Dispose();
        }

        /// <summary>적층 방식이 바뀌면 다시 짓는다.</summary>
        public void Build(string stackingMethod)
        {
            if (root != null && builtStacking == stackingMethod) return;
            StopMirror();
            if (Resting == null) Resting = new LineSnapshot(this);
            Resting.Clear();
            if (root != null)
            {
                root.gameObject.SetActive(false);
                Kill(root.gameObject);
            }
            Nodes.Clear();
            ZoneLabels.Clear();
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
            Slab("활성화 구역", new Vector3(-2.2f, -0.04f, ActivationZ), new Vector3(18.8f, 0.08f, 5.5f), ActivationZone);
            ZoneLabels.Add(("양극 라인", L(-12f, 0.2f, CathodeZ - 2.2f), "zone-cathode"));
            ZoneLabels.Add(("음극 라인", L(-12f, 0.2f, AnodeZ - 3f), "zone-anode"));
            ZoneLabels.Add(("조립", L(8.5f, 0.2f, -2.9f), "zone-assembly"));
            ZoneLabels.Add(("조립 (주액·실링)", L(11.6f, 0.2f, ActivationZ - 3.5f), "zone-assembly"));
            ZoneLabels.Add(("활성화", L(-2.2f, 0.2f, ActivationZ - 3.5f), "zone-activation"));

            // 전극 라인 (양극·음극 같은 설비, 집전체 색만 다름)
            foreach (var (pol, z) in new[] { ("cathode", CathodeZ), ("anode", AnodeZ) })
            {
                bool cat = pol == "cathode";
                string kor = cat ? "양극" : "음극";
                ElectrodeCase(Node(pol + ".mixing", kor + " 믹서", new Vector3(MixerX, 0, z)), "mc", -MixerHalf, MixerHalf, .40f, 2.90f, 1.20f);
                ElectrodeCase(Node(pol + ".coating", kor + " 코터·건조로", new Vector3(CoaterX, 0, z)), "cc", -CoaterHalf, CoaterHalf, .30f, 2.32f, 1.02f);
                ElectrodeCase(Node(pol + ".rs", kor + " 롤프레스·슬리터", new Vector3(PressX, 0, z)), "rc", -PressHalf, PressHalf, .34f, 2.53f, 1.10f);
                Conveyor(cat ? LineGoods.Kind.CathodeFoil : LineGoods.Kind.AnodeFoil, 2, 0.6f, new Vector3(MixerX+MixerHalf, 0, z), new Vector3(CoaterX-CoaterHalf, 0, z));
                Conveyor(LineGoods.Kind.Sheet, 2, 0.8f, new Vector3(CoaterX+CoaterHalf, 0, z), new Vector3(PressX-PressHalf, 0, z));
                Conveyor(LineGoods.Kind.Sheet, 4, 1.2f, new Vector3(PressX+PressHalf, 0, z), new Vector3(3.5f, 0, z), new Vector3(3.5f, 0, z * 0.25f));
            }

            if (ProcessCatalog.IsCylinder(stackingMethod)) BuildCylinderLine(stackingMethod);
            else BuildPouchLine(stackingMethod);
            foreach (var n in Nodes) n.BuildCollider();
            BuildCart();
            FillBelts(new WorkpieceSpec { Method = stackingMethod });
        }

        void BuildPouchLine(string method)
        {
            // 조립 1: 노칭 → 적층 → 탭 용접 → 포밍·1차 실링
            bool azs = method == "azs";
            PouchCase(Node("nd", "노칭기·진공건조", new Vector3(4.5f, 0, 0f)), "pnd", -1.36f, 1.18f);
            var stacker = Node(method, azs ? "Z폴딩 스태커" : method == "stack_fold" ? "라미·폴딩기" : "라미·스태커", new Vector3(8.0f, 0, 0f));
            if (azs) PouchCase(stacker, "pz", -1.22f, 1.92f);
            else PouchCase(stacker, "plami", -1.99f, 1.14f);
            PouchCase(Node("tab_weld", "탭 용접기", new Vector3(11.2f, 0, 0f)), "pweld", -1.01f, 1.01f, 1.32f);
            PouchCase(Node("pkg", "파우치 성형·실링기", new Vector3(14.2f, 0, 0f)), "ppkg", -1.24f, 1.15f, 1.18f);
            Conveyor(LineGoods.Kind.Electrode, 2, 1f, new Vector3(5.6f, 0, 0), new Vector3(6.6f, 0, 0));
            Conveyor(LineGoods.Kind.Stack, 1, 1f, new Vector3(9.4f, 0, 0), new Vector3(10.2f, 0, 0));
            Conveyor(LineGoods.Kind.TabStack, 1, 1f, new Vector3(12.2f, 0, 0), new Vector3(13.0f, 0, 0));

            // 아래 줄은 오른쪽 → 왼쪽으로 (U자 배치, 화면을 넓게 씀)
            // 조립 2: 주액 → 진공 실링, 활성화: 에이징실(함침·고온·상온) → 충방전기 → 디개싱 → 트리밍 → 등급·검사
            LineCabinet(Node("filling", "주액기", new Vector3(13.6f, 0, ActivationZ)));
            var vacuum = Node("vacuum_seal", "진공 실링기", new Vector3(9.8f, 0, ActivationZ));
            PouchCase(vacuum, "pvac", -1.08f, 1.08f, 1.04f);
            VacuumLid(vacuum);
            var aging = Node("aging_degassing", "에이징실", new Vector3(5.4f, 0, ActivationZ));
            PouchCase(aging, "pstore", -1.28f, 1.64f, .96f);
            StorageDoors(aging);
            LineCabinet(Node("formation", "충방전기 (포메이션)", new Vector3(1.6f, 0, ActivationZ)), "charge", 2.20f, .18f, 2.60f, 1.60f);
            var degas = Node("degas_seal", "디개싱·진공 실링기", new Vector3(-2.2f, 0, ActivationZ));
            PouchCase(degas, "pvac", -1.08f, 1.08f, 1.04f);
            VacuumLid(degas);
            PouchCase(Node("trimmer", "트리밍·접기", new Vector3(-6.0f, 0, ActivationZ)), "pz", -1.22f, 1.92f);
            PouchCase(Node("grading", "등급·품질검사기", new Vector3(-9.6f, 0, ActivationZ)), "ptest", -1.5f, 1.5f, .88f);
            Conveyor(LineGoods.Kind.GasPouch, 5, 1f, new Vector3(15.4f, 0, 0), new Vector3(16.3f, 0, 0), new Vector3(16.3f, 0, ActivationZ), new Vector3(14.8f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.GasPouch, 2, 1f, new Vector3(12.4f, 0, ActivationZ), new Vector3(11.1f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.GasPouch, 2, 1f, new Vector3(8.5f, 0, ActivationZ), new Vector3(7.4f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.GasPouch, 1, 1f, new Vector3(3.9f, 0, ActivationZ), new Vector3(2.9f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.GasPouch, 2, 1f, new Vector3(0.3f, 0, ActivationZ), new Vector3(-0.9f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.GasPouch, 1, 1f, new Vector3(-3.4f, 0, ActivationZ), new Vector3(-3.95f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.Cell, 1, 1f, new Vector3(-7.35f, 0, ActivationZ), new Vector3(-7.95f, 0, ActivationZ));
        }

        void BuildCylinderLine(string method)
        {
            bool tabless = method == "winding_tabless";
            // 조립 1 (위 줄): 탭·노칭 → 와인딩 → (집전판) → 캔 삽입·바닥 용접 → 비딩(·크림핑)
            float[] x = tabless ? new[] { 4.6f, 7.3f, 9.9f, 12.4f, 15.0f } : new[] { 4.8f, 8.2f, 0f, 11.6f, 14.8f };
            LineCabinet(Node("cyl_prep", tabless ? "레이저 노칭기" : "탭 용접기", new Vector3(x[0], 0, 0)));
            LineCabinet(Node(method, tabless ? "탭리스 와인더" : "와인더·젤리롤 검사", new Vector3(x[1], 0, 0)));
            if (tabless) LineCabinet(Node("cyl_disc", "집전판 용접기", new Vector3(x[2], 0, 0)));
            LineCabinet(Node("cyl_insert", tabless ? "캔 삽입·단자 용접기" : "캔 삽입·바닥 용접기", new Vector3(x[3], 0, 0)));
            LineCabinet(Node("cyl_bead", tabless ? "비딩·크림핑기" : "비딩기", new Vector3(x[4], 0, 0)));
            void Between(int a, int b, LineGoods.Kind kind) =>
                Conveyor(kind, 1, 1f, new Vector3(x[a] + 1.05f, 0, 0), new Vector3(x[b] - 1.05f, 0, 0));
            Between(0, 1, LineGoods.Kind.Sheet);
            Between(1, tabless ? 2 : 3, LineGoods.Kind.Roll);
            if (tabless) Between(2, 3, LineGoods.Kind.DiscRoll);
            Between(3, 4, LineGoods.Kind.OpenCan);

            // 조립 2 (아래 줄): 건조 → 주액 → 크림핑·튜브(구멍 막기), 이어서 활성화
            LineCabinet(Node("cell_drying", "진공 건조기", new Vector3(14.2f, 0, ActivationZ)), "dry", 2.10f, .22f, 2.22f, 1.9f);
            LineCabinet(Node("filling", tabless ? "주액기 (캡 구멍)" : "주액기", new Vector3(11.3f, 0, ActivationZ)));
            LineCabinet(Node("cyl_finish", tabless ? "구멍 막음 용접기" : "크림핑·튜브기", new Vector3(8.4f, 0, ActivationZ)));
            LineCabinet(Node("aging_degassing", "에이징실", new Vector3(5.0f, 0, ActivationZ)), "age", 2.40f, .28f, 2.36f, 2f);
            LineCabinet(Node("formation", "충방전기 (포메이션)", new Vector3(0.6f, 0, ActivationZ)), "charge", 2.20f, .18f, 2.60f, 1.60f);
            LineCabinet(Node("grading", "등급·품질검사기", new Vector3(-4.4f, 0, ActivationZ)), "test", 3f, .84f, 2.33f);
            Conveyor(LineGoods.Kind.BeadCan, 6, 1f, new Vector3(16.2f, 0, 0), new Vector3(16.8f, 0, 0), new Vector3(16.8f, 0, ActivationZ), new Vector3(15.5f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.BeadCan, 1, 1f, new Vector3(13.0f, 0, ActivationZ), new Vector3(12.5f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.BeadCan, 1, 1f, new Vector3(10.1f, 0, ActivationZ), new Vector3(9.6f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.DoneCan, 1, 1f, new Vector3(7.2f, 0, ActivationZ), new Vector3(6.4f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.DoneCan, 3, 1f, new Vector3(3.6f, 0, ActivationZ), new Vector3(1.9f, 0, ActivationZ));
            Conveyor(LineGoods.Kind.DoneCan, 3, 1f, new Vector3(-0.7f, 0, ActivationZ), new Vector3(-3.0f, 0, ActivationZ));
        }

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
                if (a != null) a.Speed = speed;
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

        // ── 설비 색 ──────────────────────────────────────

        static readonly Color Green = new Color(0.30f, 0.90f, 0.40f);
        static readonly Color Blue = new Color(0.35f, 0.65f, 1.00f);
        static readonly Color Red = new Color(1.00f, 0.25f, 0.20f);
        /// <summary>온도 0~1 → 히터 색 (주황 → 빨강).</summary>
        public static Color HeatColor(float heat) => Color.Lerp(new Color(1f, 0.72f, 0.30f), new Color(0.95f, 0.18f, 0.10f), heat);

        EquipmentAnimator Anim(EquipmentNode n)
        {
            var a = n.GetComponent<EquipmentAnimator>();
            return a != null ? a : n.gameObject.AddComponent<EquipmentAnimator>();
        }

        /// <summary>벨트 윗면의 높이. 제품의 바닥이 놓인다.</summary>
        internal const float BeltTop = .13f;

        /// <summary>바닥 컨베이어 + 그 위를 움직이는 그 구간의 제품.</summary>
        void Conveyor(LineGoods.Kind kind, int count, float speed, params Vector3[] path)
        {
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
            mover.Init(path, kind, count, speed);
            movers.Add(mover);
        }
    }
}
