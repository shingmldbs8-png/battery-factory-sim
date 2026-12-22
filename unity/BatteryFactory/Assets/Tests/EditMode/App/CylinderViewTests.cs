// 원통형 화면 연결부 EditMode 테스트 (docs/design/14_cylindrical.md 14.6).
// UT-97 상태 이어짐 · 공정표 · 조건 배치 · 공장 라인 · 활성화 장면 · 완성품 · 파우치 회귀. 조립 아홉 장면의 도구는 CylinderSceneTests.cs
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    public class CylinderViewTests
    {
        static string[] Methods => ProcessCatalog.CylinderMethods;

        static List<string> Use(string method, string size = null)
        {
            GameSession.Request = new SimulateRequest { CellType = "cylindrical", StackingMethod = method };
            if (size != null) GameSession.Request = GameSession.Request.With(method, "can_size", size);
            return ProcessCatalog.Keys();
        }

        static WorkpieceSpec Spec() => WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result, GameSession.Request);

        static readonly (string method, string size)[] Sizes =
        {
            ("winding", "18650"), ("winding", "21700"), ("winding_tabless", "4680"), ("winding_tabless", "4695"), ("winding_tabless", "46120"),
        };

        [SetUp]
        public void Quiet() => GameSession.Persist = false;

        [TearDown]
        public void Reset()
        {
            GameSession.CellType = "pouch";
            GameSession.Level = Levels.Beginner;
            GameSession.PresetId = null;
            GameSession.Request = new SimulateRequest();
            GameSession.Persist = true;
        }

        [Test]
        public void Catalog_OrderZonesAndNumbers()
        {
            foreach (var method in Methods)
            {
                Use(method);
                var steps = ProcessCatalog.Steps();
                Assert.AreEqual(25, steps.Count, method);
                CollectionAssert.AreEqual(new[] { "electrode", "assembly", "activation" }, steps.Select(s => s.Def.Zone).Distinct().ToList());
                CollectionAssert.AreEqual(new[] { 4, 10, 7 }, ProcessCatalog.Zones.Select(z => ProcessCatalog.CountOf(z.Id)).ToList());
                CollectionAssert.AreEqual(Enumerable.Range(1, 21).ToList(), steps.Select(s => s.No).Distinct().OrderBy(x => x).ToList(), "번호는 1부터 빠짐없이");
                var engine = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result.Steps.Select(s => s.StepId).ToList();
                CollectionAssert.AreEquivalent(engine, GameSession.ChainIds(), method);
                foreach (var s in steps)
                {
                    Assert.IsNotEmpty(DetailCatalog.For(s.Key), s.Key + " 세부 단계 없음");
                    foreach (var d in DetailCatalog.For(s.Key)) Assert.AreNotEqual("작업물", WorkpieceTimeline.NameOf(s.Key, d.Tag), s.Key + "/" + d.Tag);
                }
            }
            // 탭 방식은 전해액을 넣고 닫고, 탭리스는 닫은 뒤 구멍으로 넣는다
            var tab = Use("winding");
            Assert.Less(tab.IndexOf("cyl_fill"), tab.IndexOf("cyl_crimp"));
            var tabless = Use("winding_tabless");
            Assert.Less(tabless.IndexOf("cyl_crimp_hole"), tabless.IndexOf("cyl_fill_hole"));
        }

        [Test]
        public void Conditions_BelongToExactlyOneProcess()
        {
            foreach (var method in Methods)
            {
                Use(method);
                foreach (var id in GameSession.ChainIds())
                {
                    var screens = ProcessCatalog.Steps().FindAll(p => p.EngineId == id);
                    foreach (var input in VisualParams.SpecsOf(id).Keys)
                        Assert.AreEqual(1, screens.Count(p => p.Def.Inputs.Contains(input)), $"{method}: {id}.{input}");
                }
            }
        }

        // ── UT-97: 앞 장면의 끝 = 뒤 장면의 시작, 모든 단계에서 변함 ──
        [Test]
        public void UT97_StateIsContinuousAndEveryStageChanges()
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
                        Assert.GreaterOrEqual(a.Select((x, j) => Mathf.Abs(x - b[j])).Max(), 0.2f, at + " 에서 변화가 없음");
                        last = b;
                    }
                }
            }
        }

        [Test]
        public void Spec_FollowsSizeAndConditions()
        {
            foreach (var (method, size) in Sizes)
            {
                Use(method, size);
                var w = Spec();
                Assert.IsTrue(w.IsCylinder);
                Assert.AreEqual(size, w.CanSize);
                Assert.AreEqual(float.Parse(size.Substring(0, 2)), w.DiaMm, 0.6f, size);
                Assert.Less(w.RollMm, w.DiaMm);
                Assert.AreEqual(w.Turns, CylinderTimeline.TurnsAt(w, 1f), 0.01f);
                Assert.AreEqual(0f, CylinderTimeline.TurnsAt(w, 0f), 1e-4f);
                Assert.LessOrEqual(w.ShownTurns, WorkpieceSpec.MaxShownTurns);
                Assert.IsNotEmpty(FinishedCellPanel.SpecRows(GameSession.Backend.Simulate(GameSession.Request).Result).Where(r => r.m.Unit == "mm"));
            }
        }

        [Test]
        public void CanProfile_ClosesInsideAndKeepsHeight()
        {
            var outer = new Vector2[CanProfile.Points];
            var inner = new Vector2[CanProfile.Points];
            foreach (var (method, size) in Sizes)
            {
                Use(method, size);
                var c = CanProfile.Of(Spec());
                Assert.Greater(c.RollTop, c.RollBottom + c.Height * 0.6f, size);
                foreach (float bead in new[] { 0f, 1f, 1.6f })
                    foreach (float crimp in new[] { 0f, 0.5f, 1f })
                    {
                        int n = CanProfile.Fill(c, bead, crimp, outer, inner);
                        Assert.AreEqual(CanProfile.Points, n);
                        for (int i = 0; i < n; i++)
                        {
                            Assert.IsFalse(float.IsNaN(outer[i].x + inner[i].x + outer[i].y + inner[i].y));
                            Assert.LessOrEqual(outer[i].x, c.R + 1e-3f);
                            Assert.GreaterOrEqual(inner[i].x, -1e-3f, $"{size} 안쪽 면이 축을 넘음");
                        }
                    }
                CanProfile.Fill(c, 1f, 1f, outer, inner);
                Assert.AreEqual(c.Height, outer.Max(p => p.y), 0.05f, "다 말면 규격 높이");
                Assert.Less(outer[CanProfile.Points - 1].x, c.R - c.Lip, "끝이 안쪽으로");
                Assert.AreEqual(c.GrooveDepth, CanProfile.GrooveAt(c, c.GrooveY, 1f), 1e-3f);
            }
        }

        /// <summary>면이 바깥을 보는지: 삼각형의 앞면 방향과 법선이 같은 쪽이어야 한다 (뒤집히면 안 보인다).</summary>
        [Test]
        public void Meshes_FaceOutward()
        {
            var go = new GameObject("mesh");
            try
            {
                Use("winding");
                var c = CanProfile.Of(Spec());
                Vector2[] outer = new Vector2[CanProfile.Points], inner = new Vector2[CanProfile.Points];
                int n = CanProfile.Fill(c, 1f, 1f, outer, inner);
                var can = new LatheMesh(go.transform, "can", WorkpieceView.Solid, CanProfile.Points);
                can.Shape(1, outer, inner, n, 110f, 0.02f);
                Check(can.Mesh, "캔");
                var band = new BandMesh(go.transform, "band", WorkpieceView.Solid, 6, true);
                band.Shape(1, 5, 0.1f, 0.05f, 0.02f, 0f, 1f, 0.02f, 110f);
                Check(band.Mesh, "젤리롤");
                can.Dispose();
                band.Dispose();
            }
            finally { Object.DestroyImmediate(go); }
        }

        static void Check(Mesh m, string name)
        {
            var v = m.vertices;
            var nor = m.normals;
            var t = m.triangles;
            int good = 0, bad = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                var f = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (f.magnitude < 1e-9f) continue;
                if (Vector3.Dot(f / f.magnitude, (nor[t[i]] + nor[t[i + 1]] + nor[t[i + 2]]).normalized) > 0.2f) good++; else bad++;
            }
            Assert.Greater(good, 100, name);
            Assert.AreEqual(0, bad, $"{name}: 뒤집힌 삼각형 {bad} / {good + bad}");
        }

        static string Snapshot(GameObject go)
        {
            var b = new MaterialPropertyBlock();
            return string.Join(";", go.GetComponentsInChildren<Renderer>().Select(r =>
            {
                r.GetPropertyBlock(b);
                return $"{r.transform.position:F3}{r.transform.lossyScale:F3}{r.bounds.size:F3}{b.GetColor("_BaseColor")}";
            }));
        }

        [Test]
        public void Stage_DrawsActivationAndFinishedForEverySize()
        {
            var go = new GameObject("workpiece");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                foreach (var (method, size) in Sizes)
                {
                    var chain = Use(method, size);
                    var spec = Spec();
                    for (int i = 0; i < chain.Count; i++)
                    {
                        var stages = DetailCatalog.For(chain[i]);
                        for (int k = 0; k < stages.Length; k++)
                        {
                            string before = null;
                            foreach (float t in new[] { 0f, 0.5f, 1f })
                            {
                                view.Show(WorkpieceTimeline.At(chain, i, k, t), spec, chain[i], stages[k].Tag, t, VisualParams.Current(ProcessCatalog.Find(chain[i]).EngineId), 0f);
                                var snap = Snapshot(go) + string.Join("|", view.Labels.Select(l => l.text));
                                if (t == 0f) before = snap;
                                else if (t == 1f && ProcessCatalog.Find(chain[i]).Def.Zone == "activation")
                                    Assert.AreNotEqual(before, snap, $"{size} {chain[i]}/{stages[k].Tag}: 시작과 끝 모습이 같음");
                            }
                        }
                    }
                    view.ShowFinished(spec, 0f, 0f, 30f, 1f);
                    var closed = Snapshot(go);
                    view.ShowFinished(spec, 1f, 0f, 30f, 1f);
                    Assert.AreNotEqual(closed, Snapshot(go), "분해하면 달라짐");
                    Assert.Greater(view.Labels.Count, 3, "층 이름표");
                }
                // 원통형을 본 뒤 파우치로 돌아와도 이온 확대 그림과 검사등이 제자리로 온다
                GameSession.Request = new SimulateRequest();
                var pouch = ProcessCatalog.Keys();
                int at = pouch.IndexOf("inspection");
                view.Show(WorkpieceTimeline.At(pouch, at, 0, 1f), Spec(), "inspection", "check", 1f, VisualParams.Current("grading"), 0f);
                Assert.IsTrue(view.Labels.Any(l => l.text.StartsWith("누액")));
                Assert.Greater(Snapshot(go).Length, 50);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Line_NodesStagesAndPasses()
        {
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                foreach (var method in Methods)
                {
                    var chain = Use(method);
                    line.Build(method);
                    CollectionAssert.AreEquivalent(ProcessCatalog.Steps().Select(s => s.NodeId).Distinct().ToList(), line.Nodes.Select(n => n.StepId).ToList(), method);
                    Assert.AreEqual(method == "winding" ? 16 : 17, line.Nodes.Count);
                    foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        Assert.IsTrue(r.sharedMaterial == WorkpieceView.Solid || r.sharedMaterial == WorkpieceView.Glass, r.name);
                    foreach (var key in chain)
                    {
                        var p = ProcessCatalog.Find(key);
                        Assert.IsNotNull(VisualParams.Current(ProcessCatalog.EngineOfNode(p.NodeId)), p.NodeId);
                        var tags = line.AnimatorOf(p.NodeId).Motions.Select(m => m.Stage).ToList();
                        if (p.Def.Zone != "electrode")
                            foreach (var d in DetailCatalog.For(key)) CollectionAssert.Contains(tags, FactoryLine.PartStage(d.Tag), $"{key}/{d.Tag} 에 움직이는 부품 없음");
                        var (from, to) = FactoryLine.PassRange(key);
                        var node = line.Find(p.NodeId);
                        line.SetPassing(p.NodeId, Mathf.Lerp(from, to, 0.15f));
                        var a = Snapshot(node.gameObject);
                        line.SetPassing(p.NodeId, Mathf.Lerp(from, to, 0.6f));
                        Assert.AreNotEqual(a, Snapshot(node.gameObject), key + ": 소재가 움직이지 않음");
                    }
                    line.ApplyVisuals(id => VisualParams.Current(id));
                    line.SetPassing(null, 0f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Session_SwitchKeepsElectrodeAndResetsSize()
        {
            GameSession.NewGame(Levels.Advanced, "cylindrical");
            Assert.AreEqual("winding", GameSession.Request.StackingMethod);
            Assert.AreEqual("21700", GameSession.CanSize);
            GameSession.SetValue("cathode.rs", VisualParams.SpecsOf("cathode.rs").Keys.First(), VisualParams.SpecsOf("cathode.rs").Values.First().DefaultValue());
            GameSession.SetValue("winding", "tension_pct", 120.0);
            GameSession.SetCanSize("18650");
            Assert.AreEqual("18650", GameSession.CanSize);
            GameSession.SetStacking("winding_tabless");
            Assert.AreEqual("4680", GameSession.CanSize, "방식을 바꾸면 그 방식의 기본 규격");
            Assert.IsTrue(GameSession.Request.Conditions.ContainsKey("cathode.rs"), "전극 조건 유지");
            Assert.AreEqual(120.0, System.Convert.ToDouble(GameSession.Request.Conditions["winding_tabless"]["tension_pct"]), "장력 유지");
            GameSession.SetCanSize("46120");
            GameSession.ApplyPreset(GameSession.Backend.GetPresets("cylindrical").Result.Presets[0]);
            Assert.AreEqual("winding_tabless", GameSession.Request.StackingMethod, "추천 세트가 방식을 바꾸지 않음");
            Assert.AreEqual("46120", GameSession.CanSize, "추천 세트가 규격을 바꾸지 않음");
        }
    }
}
