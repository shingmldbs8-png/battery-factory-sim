// 설비에서 설비로 옮기는 장면 (docs/design/22_flow_match.md 22.3).
// 활성화 구역은 설비 앞 레일 위의 운반 대차 한 대가, 나머지는 벨트가 나른다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        // 화면용 값. 레일은 설비 앞이고, 셀은 설비 앞쪽 작업대에서 대차로 건너온다.
        public const float RailZ = -11.3f;
        const float CartTop = .46f, DoorZ = -10.5f, BenchTop = .62f;
        static readonly Color CartBody = new Color(.90f, .92f, .94f), CartBlue = new Color(.15f, .47f, .78f), RailSteel = new Color(.55f, .58f, .62f);

        Transform cart, load;
        readonly Transform[] pads = new Transform[2];
        string loadKind, moveKey;
        float moveFrom, moveTo, homeX;
        readonly List<ItemMover> belts = new List<ItemMover>();

        /// <summary>옮기는 장면을 보여 주는 중인지.</summary>
        public bool Moving => moveKey != null;
        public bool ByCart => Moving && belts.Count == 0;
        /// <summary>지금 만드는 제품이 있는 자리와 대차 자리 (라인 좌표).</summary>
        public Vector3 Carried => ByCart ? load.localPosition : belts.Count > 0 ? belts[0].Carried : Vector3.zero;
        public Vector3 CartPosition => cart.localPosition;
        public IReadOnlyList<ItemMover> CarryBelts => belts;

        Transform Piece(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Color c)
        {
            var go = Primitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            Kill(go.GetComponent<Collider>());
            Tint(go.GetComponent<Renderer>(), c);
            return go.transform;
        }

        /// <summary>레일과 대차. 레일은 활성화 구역에 셀을 넘겨주는 설비 앞에서 시작한다.</summary>
        void BuildCart()
        {
            float x0 = float.MaxValue, x1 = float.MinValue;
            string first = null;
            var steps = ProcessCatalog.Steps(builtStacking);
            for (int i = 1; i < steps.Count; i++)
            {
                if (steps[i].Def.Zone != "activation") continue;
                foreach (var s in new[] { steps[i - 1], steps[i] })
                {
                    if (first == null) first = s.NodeId;
                    float x = Find(s.NodeId).transform.localPosition.x;
                    x0 = Mathf.Min(x0, x);
                    x1 = Mathf.Max(x1, x);
                }
            }
            for (int i = 0; i < 2; i++)
                Piece(PrimitiveType.Cube, root, new Vector3((x0 + x1) * .5f, .03f, RailZ + (i * 2 - 1) * .2f), new Vector3(x1 - x0 + 1.6f, .05f, .05f), RailSteel).name = "대차 레일";
            cart = new GameObject("운반 대차").transform;
            cart.SetParent(root, false);
            Piece(PrimitiveType.Cube, cart, new Vector3(0, .24f, 0), new Vector3(.78f, .20f, .50f), CartBody);
            Piece(PrimitiveType.Cube, cart, new Vector3(0, .40f, 0), new Vector3(.92f, .07f, .74f), CartBlue);
            for (int i = 0; i < 4; i++)
            {
                var wheel = Piece(PrimitiveType.Cylinder, cart, new Vector3((i % 2 * 2 - 1) * .28f, .115f, (i / 2 * 2 - 1) * .2f), new Vector3(.14f, .03f, .14f), Belt);
                wheel.localRotation = Quaternion.Euler(90, 0, 0);
            }
            load = new GameObject("옮기는 셀").transform;
            load.SetParent(root, false);
            load.gameObject.SetActive(false);
            // 벨트 위 제품 밑에 까는 밝은 받침. 어느 것이 지금 만드는 제품인지 알려 준다.
            for (int i = 0; i < pads.Length; i++)
            {
                pads[i] = Piece(PrimitiveType.Cube, root, Vector3.zero, new Vector3(.86f, .03f, .86f), CartBlue);
                pads[i].name = "옮기는 제품 받침";
                pads[i].gameObject.SetActive(false);
            }
            homeX = Find(first).transform.localPosition.x;
            moveKey = loadKind = null;
            belts.Clear();
            ParkCart();
        }

        /// <summary>제작을 시작하기 전에 대차를 첫 자리로 보낸다.</summary>
        public void ParkCart()
        {
            if (cart != null) cart.localPosition = new Vector3(homeX, 0, RailZ);
        }

        float StopX(ProcessStep s, WorkpieceSpec spec)
        {
            var n = Find(s.NodeId);
            // 화면용 값. 에이징실은 트레이가 나오는 칸 앞에 선다 (상온 보관에서 나올 때는 가운데 칸)
            if (s.NodeId == "aging_degassing")
                return n.transform.localPosition.x + (s.Key == "rt_aging" ? -.08f : !ProcessCatalog.IsCylinder(builtStacking) ? .5f : s.Key == "hot_aging" ? .15f : 0f);
            return n.transform.localPosition.x + LineMirror.Fit(n, s.Key, spec).Focus.x;
        }

        /// <summary>from 공정의 설비에서 to 공정의 설비로 옮기는 장면 (t = 0 ~ 1).</summary>
        public void ShowMove(string from, string to, float t, WorkpieceSpec spec)
        {
            string key = from + ">" + to;
            if (moveKey != key) BeginMove(key, from, to, spec);
            t = Mathf.Clamp01(t);
            if (belts.Count > 0)
            {
                for (int i = 0; i < belts.Count; i++)
                {
                    belts[i].Carry(Smooth(t));
                    pads[i].localPosition = belts[i].Carried + Vector3.down * .012f;
                }
                return;
            }
            // 꺼내기 → 달리기 → 넣기
            float ride = Smooth(Mathf.InverseLerp(.18f, .82f, t)), x = Mathf.Lerp(moveFrom, moveTo, ride);
            float inside = t < .5f ? 1 - Smooth(t / .18f) : Smooth(Mathf.InverseLerp(.82f, 1, t));
            cart.localPosition = new Vector3(x, 0, RailZ);
            load.localPosition = new Vector3(x, Mathf.Lerp(CartTop, BenchTop, inside), Mathf.Lerp(RailZ, DoorZ, inside));
        }

        static float Smooth(float t) => Mathf.SmoothStep(0, 1, Mathf.Clamp01(t));

        void BeginMove(string key, string from, string to, WorkpieceSpec spec)
        {
            EndMove();
            moveKey = key;
            var a = ProcessCatalog.Find(from);
            var b = ProcessCatalog.Find(to);
            if (SceneGuide.ByCart(to))
            {
                moveFrom = StopX(a, spec);
                moveTo = StopX(b, spec);
                Load(GoodsFor(from));
                load.gameObject.SetActive(true);
                return;
            }
            var end = Find(b.NodeId).transform.localPosition;
            Pick(Find(a.NodeId).transform.localPosition, end);
            // 조립 라인으로 갈 때는 양극 롤과 음극 롤이 함께 간다
            if (from.StartsWith("anode.") && !to.StartsWith("anode."))
            {
                var mate = Find("cathode." + a.NodeId.Substring("anode.".Length));
                if (mate != null) Pick(mate.transform.localPosition, end);
            }
            for (int i = 0; i < pads.Length; i++) pads[i].gameObject.SetActive(i < belts.Count);
        }

        /// <summary>두 설비를 잇는 벨트.</summary>
        void Pick(Vector3 from, Vector3 to)
        {
            ItemMover best = null;
            float least = float.MaxValue;
            foreach (var m in movers)
            {
                float d = Vector3.Distance(m.From, from) + Vector3.Distance(m.To, to);
                if (d < least) { least = d; best = m; }
            }
            if (best != null) belts.Add(best);
        }

        LineGoods.Kind GoodsFor(string from)
        {
            if (ProcessCatalog.IsCylinder(builtStacking)) return LineGoods.Kind.DoneCan;
            var keys = ProcessCatalog.Keys(builtStacking);
            return keys.IndexOf(from) >= keys.IndexOf("trimming") ? LineGoods.Kind.Cell : LineGoods.Kind.GasPouch;
        }

        void Load(LineGoods.Kind kind)
        {
            if (loadKind == kind.ToString()) return;
            loadKind = kind.ToString();
            for (int i = load.childCount - 1; i >= 0; i--) Kill(load.GetChild(i).gameObject);
            goods.Put(kind, load);
        }

        /// <summary>옮기는 장면이 끝나면 벨트를 되돌리고, 대차는 빈 채로 그 자리에 선다.</summary>
        public void EndMove()
        {
            if (moveKey == null) return;
            // 중간에 건너뛰어도 대차는 다음 설비 앞에 선다
            if (ByCart) cart.localPosition = new Vector3(moveTo, 0, RailZ);
            moveKey = null;
            foreach (var m in belts) m.Release();
            belts.Clear();
            load.gameObject.SetActive(false);
            foreach (var p in pads) p.gameObject.SetActive(false);
        }
    }
}
