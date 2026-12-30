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
