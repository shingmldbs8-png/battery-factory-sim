// 원통형 조립 장면의 계산, 접촉 순서와 무대 검사 (14.6).
using System;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace BatteryFactory.App.Tests
{
    public class CylinderSceneTests
    {
        [TestCase(4f, 19.9f, 0.326f)]
        [TestCase(5f, 44.5f, 0.452f)]
        [TestCase(2f, 17.16f, 0.33f)]
        public void UT90_LengthMatchesSpiralIntegral(float core, float roll, float pitch)
        {
            var path = new CylinderPath(core, roll, pitch);
            double slope = pitch / (2 * Math.PI);
            const int samples = 20000;
            double step = (roll - core) * 0.5 / slope / samples, sum = 0;
            for (int i = 0; i < samples; i++)
            {
                double r = core * 0.5 + (i + 0.5) * step * slope;
                sum += Math.Sqrt(r * r + slope * slope) * step;
            }
            Assert.AreEqual(sum, path.Length, sum * 0.005);
        }

        [TestCase(50f)]
        [TestCase(100f)]
        [TestCase(200f)]
        public void UT96_WebAndSurfaceMoveTogether(float speed)
        {
            var w = new WorkpieceSpec { CoreMm = 5f, RollMm = 44.5f, Turns = 44f };
            foreach (var path in new[] { new CylinderPath(w.CoreMm, w.RollMm, 0.452f), CylinderPath.Shown(w, 1f) })
            {
                float last = 0f;
                for (int i = 1; i <= 400; i++)
                {
                    float u = CylinderPath.Feed(i / 400f, speed);
                    float r = path.Radius(u), prev = path.Radius(last);
                    Assert.Greater(r, prev);
                    float web = (u - last) * path.Length;
                    float arc = (path.Angle(u) - path.Angle(last)) * (r + prev) * 0.5f;
                    Assert.AreEqual(web, arc, 0.01f * web);
                    last = u;
                }
                Assert.AreEqual(w.RollMm * 0.5f, path.Radius(last), w.RollMm * 0.005f);
            }
            Assert.AreEqual(w.ShownTurns, CylinderPath.Shown(w, 1f).TurnsAt(1f), 0.001f);
        }

        [TestCase("winding")]
        [TestCase("winding_tabless")]
        public void UT97_OnlyContactChangesProduct(string method)
        {
            Use(method, method == "winding" ? "21700" : "4680");
            var chain = ProcessCatalog.Keys();
            WorkpieceState previous = null;
            for (int i = 0; i < chain.Count; i++)
            {
                string id = chain[i];
                if (!CylinderTimeline.Owns(id)) continue;
                var stages = DetailCatalog.For(id);
                for (int j = 0; j < stages.Length; j++)
                {
                    string tag = stages[j].Tag;
                    Cy k = CylinderTimeline.Channel(id, tag);
                    Assert.AreNotEqual(Cy.Count, k, id + tag);
                    var start = WorkpieceTimeline.At(chain, i, j, 0f);
                    if (previous != null) CollectionAssert.AreEqual(previous.Cylinder, start.Cylinder);
                    var cycle = CylinderCycle.At(k, 0f);
                    float last = 0f;
                    foreach (float u in new[] { 0f, cycle.Touch, (cycle.Touch + cycle.End) / 2f, cycle.End, cycle.Release, 1f })
                    {
                        var frame = CylinderCycle.At(k, u);
                        var s = WorkpieceTimeline.At(chain, i, j, u);
                        Assert.AreEqual(frame.Change, s[k], 1e-5f);
                        Assert.GreaterOrEqual(s[k], last);
                        if (u <= cycle.Touch) Assert.AreEqual(0f, s[k]);
                        else if (u >= cycle.End) Assert.AreEqual(1f, s[k]);
                        else
                        {
                            Assert.AreEqual(1f, frame.Reach);
                            Assert.Greater(s[k], 0f);
                            Assert.Less(s[k], 1f);
                        }
                        last = s[k];
                        previous = s;
                    }
                    Assert.GreaterOrEqual(last - start[k], 0.2f);
                }
            }
        }

        SimulateRequest saved;
        bool persist, primitives;

        [SetUp]
        public void SaveSession()
        {
            saved = GameSession.Request;
            persist = GameSession.Persist;
            primitives = WorkModels.ForcePrimitives;
            GameSession.Persist = false;
        }

        [TearDown]
        public void RestoreSession()
        {
            GameSession.Request = saved;
            GameSession.Persist = persist;
            WorkModels.ForcePrimitives = primitives;
        }

        static void Use(string method, string size)
        {
            GameSession.Request = new SimulateRequest { CellType = "cylindrical", StackingMethod = method }
                .With(method, "can_size", size);
        }

        static WorkpieceSpec Spec(string size)
        {
            Use(size.StartsWith("46") ? "winding_tabless" : "winding", size);
            return WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result, GameSession.Request);
        }

        static void Draw(WorkpieceView view, WorkpieceSpec w, string id, string tag, float t)
        {
            var chain = ProcessCatalog.Keys();
            int i = chain.IndexOf(id), j = Array.FindIndex(DetailCatalog.For(id), stage => stage.Tag == tag);
            Assert.GreaterOrEqual(i, 0, id);
            Assert.GreaterOrEqual(j, 0, tag);
            view.Show(WorkpieceTimeline.At(chain, i, j, t), w, id, tag, t, new VisualParams(), 0f);
        }

        [Test]
        public void UT97_CompoundOperationsFollowContact()
        {
            for (int i = 0; i <= 100; i++)
            {
                float t = i / 100f;
                var pick = CylinderCycle.At(Cy.Pick, t);
                if (pick.Lift > 0f) Assert.AreEqual(1f, pick.Reach, "집게를 닫은 뒤 들어야 한다");
                if (pick.Carry > 0f && pick.Carry < 1f) Assert.AreEqual(1f, pick.Lift, "든 채로 옮겨야 한다");
                var cap = CylinderCycle.At(Cy.Cap, t);
                if (cap.CapDrop > 0f) Assert.AreEqual(1f, cap.CapWeld, "탭을 붙인 뒤 덮어야 한다");
                var finish = CylinderCycle.At(Cy.Finish, t);
                if (finish.Fasten > 0f) Assert.AreEqual(1f, finish.Tail, "남은 띠를 다 감은 뒤 고정해야 한다");
                if (finish.Fasten > 0f && finish.Fasten < 1f) Assert.AreEqual(1f, finish.TapePress);
                var tab = CylinderCycle.At(Cy.Tab, t);
                if (tab.Change > 0f) Assert.AreEqual(1f, tab.TabDrop);
            }
        }

        [Test]
        public void IT94_ModelsAndPrimitivesSharePivots()
        {
            WorkModels.ForcePrimitives = false;
            foreach (string name in new[] { "cyl_roller", "cyl_bed", "cyl_pin", "cyl_head", "cyl_slide", "cyl_blade", "cyl_spool" })
            {
                var mesh = WorkModels.Find(name);
                Assert.IsNotNull(mesh, name);
                Assert.Less(mesh.bounds.center.magnitude, 0.01f, name);
                Assert.Less((mesh.bounds.size - Vector3.one).magnitude, 0.01f, name);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void IT94_IT96_AllSizesAndTriangleBudget(bool fallback)
        {
            WorkModels.ForcePrimitives = fallback;
            var go = new GameObject("cylinder");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                foreach (string size in new[] { "18650", "21700", "4680", "4695", "46120" })
                {
                    var w = Spec(size);
                    foreach (string id in ProcessCatalog.Keys().Where(CylinderTimeline.Owns))
                        foreach (var stage in DetailCatalog.For(id))
                            foreach (float t in new[] { 0f, 0.35f, 0.5f, 0.74f, 1f })
                            {
                                Draw(view, w, id, stage.Tag, t);
                                string at = $"{size} {id} {stage.Tag} {t}";
                                var filters = go.GetComponentsInChildren<MeshFilter>();
                                Assert.Greater(filters.Length, 3, at);
                                Assert.That(view.Labels.Count, NUnit.Framework.Is.InRange(2, 4), at);
                                long total = 0, ribbons = 0;
                                foreach (var f in filters)
                                {
                                    var m = f.sharedMesh;
                                    long triangles = m.GetIndexCount(0) / 3;
                                    total += triangles;
                                    if (f.name.StartsWith("cyl_spiral_") || f.name.StartsWith("cyl_feed_")) ribbons += triangles;
                                    Assert.IsFalse(float.IsNaN(m.bounds.size.sqrMagnitude), at);
                                    Assert.IsNotNull(f.GetComponent<Renderer>().sharedMaterial, at);
                                }
                                Assert.LessOrEqual(ribbons, 16000, at);
                                Assert.LessOrEqual(total, 120000, at);
                                if (id != "cyl_wind") Assert.AreEqual(0, ribbons, at);
                            }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // 시간표끼리만 비교하지 않고 실제로 배치된 공구 끝과 제품 단면 사이의 간격도 확인한다.
        [TestCase("21700")]
        [TestCase("4680")]
        public void IT95_RollerAndDieFollowTheContactSurface(string size)
        {
            var go = new GameObject("contact");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                var w = Spec(size);
                float k = 1.5f / w.HeightMm;
                var c = CanProfile.Of(w);
                var enter = CylinderCycle.At(Cy.Bead, 0f);
                foreach (float t in new[] { 0f, enter.Touch, 0.5f, enter.End, 1f })
                {
                    Draw(view, w, "cyl_bead", "bead", t);
                    var roller = go.GetComponentsInChildren<Transform>().Single(p => p.name == "cyl_roller" && p.localPosition.x > 0f);
                    float surface = (c.R - CanProfile.GrooveAt(c, c.GrooveY, view.State[Cy.Bead] * w.BeadPct / 100f)) * k;
                    float distance = roller.localPosition.x - roller.localScale.x * 0.5f - surface;
                    if (t == 0f || t == 1f) Assert.Greater(distance, 0.01f);
                    else Assert.AreEqual(0f, distance, 0.0001f);
                }
                enter = CylinderCycle.At(Cy.Crimp, 0f);
                foreach (float t in new[] { 0f, enter.Touch, 0.5f, enter.End, 1f })
                {
                    Draw(view, w, w.Tabless ? "cyl_crimp_hole" : "cyl_crimp", "crimp", t);
                    var shapes = go.GetComponentsInChildren<MeshFilter>();
                    float top = shapes.Single(f => f.name == "캔").sharedMesh.bounds.max.y;
                    float tool = shapes.Single(f => f.name == "cyl_die").sharedMesh.bounds.min.y;
                    if (t == 0f || t == 1f) Assert.Greater(tool - top, 0.01f);
                    else Assert.AreEqual(top, tool, 0.0001f);
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void IT96_SpiralAndFeedReuseBuffers()
        {
            var go = new GameObject("spiral");
            var roll = new SpiralMesh(go.transform, "roll", WorkpieceView.Solid, Color.white);
            var strip = new SpiralMesh(go.transform, "strip", WorkpieceView.Solid, Color.white, true);
            try
            {
                var path = CylinderPath.Shown(new WorkpieceSpec(), 0.02f);
                var web = new WebPath().BeginOnRoll(new Vector2(-1f, 0.4f), 0.19f, -1, Mathf.PI * 0.5f)
                    .ToRoll(new Vector2(-0.52f, 0.2f), 0.07f, 1).Wrap(0.8f).Line(1f);
                void Frame(int i)
                {
                    float u = (i + 1) / 100f;
                    roll.Wind(Vector3.zero, path, u, 0.18f, 0.36f, 1.3f, 0.02f);
                    strip.Feed(web, web.Length, -0.4f, 0.4f, -0.3f, 0.08f, 0.1f, 1.3f, 0.01f, 0.02f, u * path.Length);
                }
                for (int i = 0; i < 5; i++) Frame(i);
                Assert.That(() => { for (int i = 0; i < 100; i++) Frame(i); }, Is.Not.AllocatingGCMemory());
                Assert.Greater(roll.Mesh.GetIndexCount(0), 1000);
                Assert.LessOrEqual((roll.Mesh.GetIndexCount(0) + strip.Mesh.GetIndexCount(0)) * 4 / 3, 12000);
            }
            finally
            {
                roll.Dispose();
                strip.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void IT95_ConditionsChangeTheRenderedProduct()
        {
            var go = new GameObject("conditions");
            try
            {
                var view = go.AddComponent<WorkpieceView>();
                view.Visible = true;
                var w = Spec("4680");
                Mesh Shape(string name) => go.GetComponentsInChildren<MeshFilter>().First(f => f.name == name).sharedMesh;
                void Show(string id, string tag, float t = 1f) => Draw(view, w, id, tag, t);
                float NotchSpan()
                {
                    Show("cyl_notch", "notch");
                    var teeth = go.GetComponentsInChildren<Renderer>().Where(r => Mathf.Abs(r.transform.localScale.z - 0.13f) < 0.001f &&
                        r.transform.localScale.x < 0.12f).ToArray();
                    return teeth.Max(r => r.transform.localPosition.x) - teeth.Min(r => r.transform.localPosition.x);
                }
                w.NotchShare = 0.4f;
                float shortRun = NotchSpan();
                w.NotchShare = 1f;
                Assert.Greater(NotchSpan(), shortRun);
                w.TensionPct = 40f;
                w.TolMm = 0.05f;
                Show("cyl_wind", "wind", 0.5f);
                float low = -Shape("cyl_feed_0").bounds.max.z;
                var looseMesh = Shape("cyl_spiral_0");
                float looseWidth = Vector3.Distance(looseMesh.vertices[0], looseMesh.vertices[3]);
                w.TensionPct = 100f;
                Show("cyl_wind", "wind", 0.5f);
                var tightMesh = Shape("cyl_spiral_0");
                Assert.Greater(Vector3.Distance(tightMesh.vertices[0], tightMesh.vertices[3]), looseWidth);
                Assert.Greater(-Shape("cyl_feed_0").bounds.max.z, low);
                float end = Shape("cyl_spiral_0").bounds.max.y;
                float radius = Shape("cyl_spiral_0").bounds.size.x;
                w.TolMm = 0.8f;
                Show("cyl_wind", "wind", 0.5f);
                Assert.Greater(Shape("cyl_spiral_0").bounds.max.y, end);
                w.SpeedPct = 200f;
                Show("cyl_wind", "wind", 0.5f);
                Assert.Greater(Shape("cyl_spiral_0").bounds.size.x, radius);
                w.BeadPct = 60f;
                Show("cyl_bead", "bead");
                float Groove() => Shape("캔").vertices.Where(p => Mathf.Abs(p.y - CanProfile.Of(w).GrooveY * 1.5f / w.HeightMm) < 0.0001f)
                    .Max(p => new Vector2(p.x, p.z).magnitude);
                float shallow = Groove();
                w.BeadPct = 155f;
                w.Risks["can_assembly"] = ("can_crack", 0.33);
                Show("cyl_bead", "bead");
                Assert.Less(Groove(), shallow);
                Assert.IsTrue(view.Labels.Any(l => l.text.Contains("금")));
                w.CrimpSeal = 0.1f;
                w.Risks["can_assembly"] = ("leak", 0.33);
                Show("cyl_crimp_hole", "crimp");
                float weak = Shape("캔").bounds.max.y;
                Assert.IsTrue(view.Labels.Any(l => l.text.Contains("샐")));
                w.CrimpSeal = 1f;
                w.Risks["can_assembly"] = ("leak", 0.32);
                Show("cyl_crimp_hole", "crimp");
                Assert.Less(Shape("캔").bounds.max.y, weak);
                Assert.IsFalse(view.Labels.Any(l => l.text.Contains("샐")));
                w.ElectrolyteG *= 0.5f;
                Show("cyl_fill_hole", "inject");
                float level = Shape("전해액").bounds.max.y;
                w.ElectrolyteG *= 2f;
                Show("cyl_fill_hole", "inject");
                Assert.Greater(Shape("전해액").bounds.max.y, level);
                w = Spec("21700");
                w.WeldPct = 50f;
                Show("cyl_tab", "weld");
                float Spot() => go.GetComponentsInChildren<Transform>().First(p => p.name == "cyl_pin" && p.localScale.z < 0.01f).localScale.x;
                float small = Spot();
                w.WeldPct = 150f;
                w.Risks["tab_weld"] = ("weld_damage", 0.8);
                Show("cyl_tab", "weld");
                Assert.Greater(Spot(), small);
                Show("cyl_insert", "insert");
                Assert.AreEqual(w.DiaMm / w.HeightMm * 1.5f, Shape("캔").bounds.size.x, 0.01f);
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
