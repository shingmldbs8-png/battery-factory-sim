// 설명과 구동 영상 맞추기 (docs/design/22_flow_match.md 22.5)
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    public class FlowMatchTests
    {
        static readonly string[] Pouch = { "lami_stack", "stack_fold", "azs" };
        static readonly string[] Methods = { "lami_stack", "stack_fold", "azs", "winding", "winding_tabless" };

        [SetUp]
        public void SetUp()
        {
            GameSession.Persist = false;
            GameSession.Backend.Initialize();
        }

        [TearDown]
        public void TearDown()
        {
            GameSession.CellType = "pouch";
            GameSession.Request = new SimulateRequest();
            GameSession.Persist = true;
        }

        static IList<string> Use(string method)
        {
            GameSession.CellType = Pouch.Contains(method) ? "pouch" : "cylindrical";
            GameSession.Request = new SimulateRequest { CellType = GameSession.CellType, StackingMethod = method };
            return ProcessCatalog.Keys(method);
        }

        // ── UT-166 화면 번호는 순서대로, 구간의 공정 수는 제작 화면과 같다 ──
        [Test]
        public void UT166_NumbersFollowTheOrder()
        {
            foreach (var method in Methods)
            {
                Use(method);
                var steps = ProcessCatalog.Steps();
                foreach (var pol in new[] { "cathode", "anode" })
                {
                    // 한 극만 따라가면 번호가 하나씩 커진다
                    string other = pol == "cathode" ? "anode." : "cathode.";
                    var numbers = steps.Where(s => !s.Key.StartsWith(other)).Select(s => s.No).ToList();
                    CollectionAssert.AreEqual(Enumerable.Range(1, numbers.Count).ToList(), numbers, method + " " + pol);
                }
                CollectionAssert.AreEqual(Pouch.Contains(method) ? new[] { 8, 9, 9 } : new[] { 8, 10, 7 },
                    ProcessCatalog.Zones.Select(z => ProcessCatalog.CountOf(z.Id)).ToList(), method);
            }
        }

        // ── UT-167 동작마다 맡은 설비가 라인에 있고, 하는 일이 다르면 설비도 다르다 ──
        [Test]
        public void UT167_EveryActionHasItsMachine()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    var chain = Use(method);
                    line.Build(method);
                    foreach (var key in chain)
                    {
                        Assert.Greater(DetailCatalog.For(key).Length, 0, key);
                        Assert.IsNotNull(line.Find(ProcessCatalog.Find(key).NodeId), method + "/" + key);
                    }
                    if (!Pouch.Contains(method)) continue;
                    string Node(string key) => ProcessCatalog.Find(key).NodeId;
                    Assert.AreEqual(Node("wetting"), Node("hot_aging"));
                    Assert.AreEqual(Node("wetting"), Node("rt_aging"));
                    CollectionAssert.AllItemsAreUnique(new[] { Node("wetting"), Node("formation"), Node("degassing"), Node("trimming"), Node("grading") });
                }
                // 경고는 에이징실에만 붙는다
                Assert.AreEqual("aging_degassing", ProcessCatalog.EngineOfNode("aging_degassing"));
                Assert.IsNull(ProcessCatalog.EngineOfNode("degas_seal"));
                Assert.IsNull(ProcessCatalog.EngineOfNode("trimmer"));
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── UT-169 디개싱 순서: 닫고 → 빼고 → 뚫고 → 진공에서 붙이고 → 연다 ──
        [Test]
        public void UT169_DegassingOrder()
        {
            foreach (var method in Pouch)
            {
                var chain = Use(method);
                int step = chain.IndexOf("degassing");
                var stages = DetailCatalog.For("degassing").Select(x => x.Tag).ToArray();
                CollectionAssert.AreEqual(new[] { "shut", "pump", "degas", "reseal", "open" }, stages);
                for (int k = 0; k < stages.Length; k++)
                for (int i = 0; i <= 200; i++)
                {
                    float t = i / 200f;
                    var s = WorkpieceTimeline.At(chain, step, k, t);
                    string at = stages[k] + " " + t;
                    float closed = s[Ce.Chamber], vacuum = s[Ce.Draw];
                    if (closed < 0.999f) Assert.AreEqual(0f, vacuum, 1e-4f, at + " 열린 채로 진공");
                    bool needle = stages[k] == "degas" && MachineCycle.Tool01("degassing", MachineCycle.StagePhase("degassing", "degas", t)) > 0.5f;
                    if (needle || (s[Ce.Pierce] > 0f && stages[k] == "degas")) Assert.GreaterOrEqual(vacuum, 0.9f, at + " 진공 전에 뚫음");
                    if (stages[k] == "reseal")
                    {
                        Assert.AreEqual(1f, vacuum, 1e-4f, at);
                        Assert.AreEqual(1f, closed, 1e-4f, at);
                    }
                    if (s[Ce.Reseal] < 0.999f && k >= 2) Assert.AreEqual(1f, closed, 1e-4f, at + " 붙이기 전에 열림");
                }
                var end = WorkpieceTimeline.At(chain, step, stages.Length - 1, 1f);
                Assert.AreEqual(0f, end[Ce.Chamber], 1e-4f);
                Assert.AreEqual(1f, end[Ce.Reseal], 1e-4f);
                Assert.AreEqual(0f, end[Ce.Gas], 0.05f);
            }
        }

        // ── UT-170 앞 동작의 끝 = 다음 동작의 시작, 새 동작의 순서 ──
        [Test]
        public void UT170_ActionsJoinAndChange()
        {
            foreach (var method in Methods)
            {
                var chain = Use(method);
                float[] last = null;
                for (int i = 0; i < chain.Count; i++)
                {
                    var stages = DetailCatalog.For(chain[i]);
                    for (int k = 0; k < stages.Length; k++)
                    {
                        string at = $"{method}: {chain[i]}/{stages[k].Tag}";
                        var a = WorkpieceTimeline.At(chain, i, k, 0f).All().ToArray();
                        var b = WorkpieceTimeline.At(chain, i, k, 1f).All().ToArray();
                        if (last != null) for (int j = 0; j < a.Length; j++) Assert.AreEqual(last[j], a[j], 1e-4f, at + " 값 " + j);
                        Assert.GreaterOrEqual(a.Select((x, j) => Mathf.Abs(x - b[j])).Max(), 0.2f, at + " 변화 없음");
                        Assert.AreNotEqual("작업물", WorkpieceTimeline.NameOf(chain[i], stages[k].Tag), at);
                        last = b;
                    }
                }
                CollectionAssert.AreEqual(new[] { "shelve", "wet" }, DetailCatalog.For("wetting").Select(x => x.Tag).ToArray());
                CollectionAssert.AreEqual(new[] { "shelve", "hot" }, DetailCatalog.For("hot_aging").Select(x => x.Tag).ToArray());
                CollectionAssert.AreEqual(new[] { "move", "age", "leave" }, DetailCatalog.For("rt_aging").Select(x => x.Tag).ToArray());
            }
        }

        // ── UT-168 재생 시간: 동작 1.2초 이상, 합계 상한 ──
        [Test]
        public void UT168_Durations()
        {
            foreach (var method in Methods)
            {
                var chain = Use(method);
                foreach (var (mode, most) in new[] { (ViewMode.Overview, 110f), (ViewMode.Follow, 140f), (ViewMode.Detail, 215f) })
                {
                    var segs = ProductionTimeline.Build(chain, mode);
                    foreach (var s in segs.Where(x => !x.IsMove))
                    {
                        if (s.Stage != null) { Assert.GreaterOrEqual(s.Duration, 1.2f, s.StepId); continue; }
                        Assert.AreEqual(DetailCatalog.For(s.StepId).Length, s.Parts.Length, s.StepId);
                        Assert.GreaterOrEqual(s.Parts.Min(), 1.2f, s.StepId);
                        Assert.AreEqual(s.Duration, s.Parts.Sum(), 1e-3f, s.StepId);
                        // 진행률이 동작마다의 초대로 나뉜다
                        float before = 0f;
                        for (int k = 0; k < s.Parts.Length; k++)
                        {
                            var (stage, t) = WorkpieceTimeline.Locate(s, (before + s.Parts[k] * 0.5f) / s.Duration);
                            Assert.AreEqual(k, stage, s.StepId);
                            Assert.AreEqual(0.5f, t, 1e-3f, s.StepId);
                            before += s.Parts[k];
                        }
                    }
                    float total = ProductionTimeline.TotalSeconds(segs);
                    TestContext.WriteLine($"{method} {mode} {total:0.0}초, 옮기기 {segs.Count(x => x.IsMove)}번");
                    Assert.LessOrEqual(total, most, method + " " + mode);
                }
            }
        }

        // ── IT-164 동작 이름, 창의 장면, 불 켜진 설비, 이름표가 서로 맞음 ──
        [Test]
        public void IT164_WordsMatchTheScene()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    var chain = Use(method);
                    line.Build(method);
                    foreach (ViewMode mode in System.Enum.GetValues(typeof(ViewMode)))
                    {
                        var names = new List<string>();
                        foreach (var seg in ProductionTimeline.Build(chain, mode))
                        {
                            var info = SceneGuide.For(seg, "beginner", id => line.Find(id).Title);
                            Assert.IsNotEmpty(info.Title);
                            Assert.IsNotEmpty(info.Caption);
                            foreach (float t in new[] { 0f, 0.3f, 0.7f, 0.999f })
                            {
                                int k = SceneGuide.ActionAt(seg, t);
                                if (seg.IsMove) { Assert.AreEqual(SceneGuide.MoveName, info.Actions[k]); continue; }
                                var stage = DetailCatalog.For(seg.StepId)[WorkpieceTimeline.Locate(seg, t).stage];
                                Assert.AreEqual(stage.Title, info.Actions[k], seg.StepId);
                                if (names.Count == 0 || names.Last() != seg.StepId + "/" + stage.Tag) names.Add(seg.StepId + "/" + stage.Tag);
                            }
                            if (seg.IsMove) continue;
                            var step = ProcessCatalog.Find(seg.StepId);
                            string label = SceneGuide.NodeLabel(line.Find(step.NodeId).Title, step);
                            StringAssert.EndsWith(" · " + step.Def.Name, label);
                        }
                        // 상세에서는 모든 동작이 순서대로 하나도 빠지지 않는다
                        if (mode == ViewMode.Detail)
                            CollectionAssert.AreEqual(chain.SelectMany(c => DetailCatalog.For(c).Select(x => c + "/" + x.Tag)).ToList(), names, method);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── IT-165 설비가 바뀌는 곳마다 옮기기 하나, 앞 설비에서 출발해 다음 설비에 닿음 ──
        [Test]
        public void IT165_OneMoveWhereTheMachineChanges()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    var chain = Use(method);
                    var request = GameSession.Request;
                    var spec = WorkpieceSpec.From(GameSession.Backend.Simulate(request).Result, request);
                    line.Build(method);
                    var segs = ProductionTimeline.Build(chain, ViewMode.Overview);
                    for (int i = 1; i < chain.Count; i++)
                    {
                        string a = ProcessCatalog.Find(chain[i - 1]).NodeId, b = ProcessCatalog.Find(chain[i]).NodeId;
                        bool turn = chain[i - 1].StartsWith("cathode.") && chain[i].StartsWith("anode.");
                        var between = segs.Where(s => s.IsMove && s.StepId == chain[i - 1] && s.MoveTo == chain[i]).ToList();
                        Assert.AreEqual(a != b && !turn ? 1 : 0, between.Count, method + " " + chain[i]);
                        if (between.Count == 0) continue;
                        int at = segs.IndexOf(between[0]);
                        Assert.AreEqual(chain[i - 1], segs[at - 1].StepId);
                        Assert.AreEqual(chain[i], segs[at + 1].StepId);

                        var from = line.Find(a).transform.localPosition;
                        var to = line.Find(b).transform.localPosition;
                        string where = $"{method} {chain[i - 1]} > {chain[i]}";
                        line.ShowMove(chain[i - 1], chain[i], 0f, spec);
                        Assert.IsTrue(line.Moving, where);
                        Assert.AreEqual(SceneGuide.ByCart(chain[i]), line.ByCart, where);
                        var start = line.Carried;
                        float reach = line.ByCart ? 1.7f : 2.6f;
                        Assert.Less(Flat(start, from), reach, where + " 출발");
                        // 튀지 않고 이어서 간다
                        var last = start;
                        float way = Flat(from, to);
                        for (int k = 1; k <= 100; k++)
                        {
                            line.ShowMove(chain[i - 1], chain[i], k / 100f, spec);
                            Assert.Less(Vector3.Distance(last, line.Carried), 0.1f + way * 0.05f, where + " 튐");
                            last = line.Carried;
                            if (line.ByCart && k > 20 && k < 80) Assert.AreEqual(line.CartPosition.x, last.x, 1e-3f, where + " 대차 위");
                        }
                        Assert.Less(Flat(last, to), reach, where + " 도착");
                        Assert.Greater(Flat(start, last), 1f, where + " 움직임");
                        line.EndMove();
                        Assert.IsFalse(line.Moving);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

        // ── IT-166 옮기는 중에 멈추고, 빠르게 하고, 건너뛰어도 순서가 맞고 제품은 하나 ──
        [Test]
        public void IT166_ControlsDuringAMove()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in new[] { "lami_stack", "winding" })
                {
                    var chain = Use(method);
                    var request = GameSession.Request;
                    var spec = WorkpieceSpec.From(GameSession.Backend.Simulate(request).Result, request);
                    line.Build(method);
                    var segs = ProductionTimeline.Build(chain, ViewMode.Follow);
                    var d = new ProductionDirector(segs);
                    d.Start();
                    int shown = 0;
                    void Draw()
                    {
                        var s = d.Current;
                        if (s.IsMove) line.ShowMove(s.StepId, s.MoveTo, d.SegmentProgress, spec); else line.EndMove();
                        Assert.AreEqual(s.IsMove, line.Moving);
                        var loads = go.GetComponentsInChildren<Transform>(true).Where(x => x.name == "옮기는 셀" && x.gameObject.activeInHierarchy).ToList();
                        Assert.AreEqual(s.IsMove && line.ByCart ? 1 : 0, loads.Count);
                        foreach (var m in go.GetComponentsInChildren<ItemMover>())
                        {
                            Assert.AreEqual(line.CarryBelts.Contains(m), m.Carrying);
                            if (m.Carrying) Assert.AreEqual(1, m.transform.Cast<Transform>().Count(x => x.gameObject.activeSelf));
                            else Assert.IsTrue(m.transform.Cast<Transform>().All(x => x.gameObject.activeSelf));
                        }
                        shown++;
                    }
                    foreach (int k in Enumerable.Range(0, segs.Count).Where(x => segs[x].IsMove))
                    {
                        d.Jump(k);
                        d.SetSpeed(1f);
                        d.Tick(0.3f);
                        Draw();
                        var at = line.Carried;
                        d.Paused = true;
                        d.Tick(5f);
                        Draw();
                        Assert.AreEqual(at, line.Carried, "멈춤");
                        d.Paused = false;
                        d.SetSpeed(4f);
                        d.Tick(0.05f);
                        Draw();
                        Assert.AreNotEqual(at, line.Carried, "빠르게");
                        d.Tick(0.2f);
                        Assert.AreEqual(k + 1, d.Index, "다음 공정으로");
                        Draw();
                        // 다른 옮기기로 바로 건너뛰기
                        d.Jump(k);
                        Draw();
                        d.Jump(segs.FindIndex(x => x.IsMove));
                        Draw();
                    }
                    Assert.Greater(shown, 40);
                    line.EndMove();
                    // 옮기다 말고 건너뛰어도 대차가 길 위에 남지 않는다
                    line.ShowMove("wetting", "formation", 1f, spec);
                    var stop = line.CartPosition;
                    line.ShowMove("wetting", "formation", 0.4f, spec);
                    line.EndMove();
                    Assert.AreEqual(stop, line.CartPosition);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── ST-166의 계산 부분: 이름표는 보이는 칸 안에 머문다 ──
        [Test]
        public void ST166_LabelStaysInside()
        {
            var area = new Rect(0, 56, 490, 520);
            foreach (var p in new[] { new Vector2(-50, 40), new Vector2(480, 60), new Vector2(250, 300) })
            {
                var q = FactoryController.ClampLabel(p, 230, 28, area, 4f);
                Assert.GreaterOrEqual(q.x - 115, area.xMin);
                Assert.LessOrEqual(q.x + 115, area.xMax);
                Assert.GreaterOrEqual(q.y - 28, area.yMin);
            }
            Assert.AreEqual(new Vector2(250, 300), FactoryController.ClampLabel(new Vector2(250, 300), 230, 28, area, 4f), "안에 있으면 그대로");
        }

        // ── IT-167 아랫줄 설비 사이가 0.5 이상 ──
        [Test]
        public void IT167_MachinesKeepTheirDistance()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Pouch)
                {
                    Use(method);
                    line.Build(method);
                    Assert.AreEqual(17, line.Nodes.Count);
                    var row = line.Nodes.Where(n => Mathf.Abs(n.transform.localPosition.z - FactoryLine.ActivationZ) < 0.1f)
                        .OrderBy(n => n.transform.localPosition.x).ToList();
                    Assert.AreEqual(7, row.Count, method);
                    for (int i = 1; i < row.Count; i++)
                    {
                        // 외함끼리. 조작반 팔과 신호등은 빼고 잰다
                        float Edge(EquipmentNode n, bool right)
                        {
                            var parts = n.GetComponentsInChildren<Renderer>(true)
                                .Where(r => r.name.EndsWith("_white") || r.name.EndsWith("_panel"));
                            var to = n.transform.parent.worldToLocalMatrix;
                            var x = parts.SelectMany(r =>
                            {
                                var b = r.GetComponent<MeshFilter>().sharedMesh.bounds;
                                return new[] { b.min, b.max }.Select(p => to.MultiplyPoint3x4(r.transform.TransformPoint(p)).x);
                            }).ToList();
                            return right ? x.Max() : x.Min();
                        }
                        float gap = Edge(row[i], false) - Edge(row[i - 1], true);
                        TestContext.WriteLine($"{row[i - 1].StepId} - {row[i].StepId} {gap:0.00}");
                        Assert.GreaterOrEqual(gap, 0.5f, row[i - 1].StepId + " - " + row[i].StepId);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
