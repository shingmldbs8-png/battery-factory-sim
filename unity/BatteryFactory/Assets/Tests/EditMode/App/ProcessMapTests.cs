// 22공정 구분·설명 EditMode 테스트 (docs/design/10_process_map.md).
// UT-32 공정 순서 · UT-33 설명 · UT-34 구간 재생 · UT-35 전 → 후 · IT-29 조건 나눔
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    public class ProcessMapTests
    {
        [TearDown]
        public void Reset() => GameSession.Request = new SimulateRequest();

        static void Use(string method) => GameSession.Request = new SimulateRequest { StackingMethod = method };

        [Test]
        public void UT32_OrderAndZonesForEveryMethod()
        {
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                var steps = ProcessCatalog.Steps();
                Assert.AreEqual(26, steps.Count, method);
                Assert.AreEqual(steps.Count, steps.Select(s => s.Key).Distinct().Count(), "이름표 중복");
                CollectionAssert.AreEqual(new[] { "electrode", "assembly", "activation" }, steps.Select(s => s.Def.Zone).Distinct().ToList());
                CollectionAssert.AreEqual(new[] { 4, 9, 9 }, ProcessCatalog.Zones.Select(z => ProcessCatalog.CountOf(z.Id)).ToList());
                // 엔진이 실제로 계산하는 공정과 정확히 같다
                var engine = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result.Steps.Select(s => s.StepId).ToList();
                CollectionAssert.AreEquivalent(engine, GameSession.ChainIds(), method);
            }
            Use("azs");
            var keys = ProcessCatalog.Keys();
            Assert.AreEqual(keys.IndexOf("zfold") + 1, keys.IndexOf("hotpress"), "Z폴딩은 쌓은 뒤 열 압착");
            Assert.Less(keys.IndexOf("hotpress"), keys.IndexOf("tab_weld"));
        }

        [Test]
        public void UT33_EveryProcessIsExplainedAtEveryLevel()
        {
            foreach (var d in ProcessCatalog.All)
                foreach (var level in new[] { Levels.Beginner, Levels.Intermediate, Levels.Advanced })
                {
                    var lines = ProcessCatalog.Lines(d, level);
                    Assert.AreEqual(4, lines.Count);
                    foreach (var (title, text) in lines) Assert.IsNotEmpty(text, $"{d.Id} {level} {title}");
                }
        }

        [Test]
        public void UT34_ZonePlaybackCoversOnlyThatZone()
        {
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                var steps = ProcessCatalog.Steps();
                float sum = 0f;
                foreach (var z in ProcessCatalog.Zones)
                {
                    var only = new HashSet<int>(Enumerable.Range(0, steps.Count).Where(i => steps[i].Def.Zone == z.Id));
                    var segs = ProductionTimeline.Build(ProcessCatalog.Keys(), ViewMode.Detail, null, only);
                    CollectionAssert.AreEqual(ProcessCatalog.OfZone(z.Id).Select(x => x.Key).ToList(), segs.Select(x => x.StepId).Distinct().ToList());
                    Assert.IsTrue(segs.All(x => steps[x.StepIndex].Key == x.StepId), "번호는 전체 순서 그대로");
                    sum += ProductionTimeline.TotalSeconds(segs);
                }
                Assert.AreEqual(ProductionTimeline.TotalSeconds(ProductionTimeline.Build(ProcessCatalog.Keys(), ViewMode.Detail)), sum, 1e-2f);
            }
        }

        [Test]
        public void UT35_BeforeAfterShowsRealChange()
        {
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                var chain = ProcessCatalog.Keys();
                var r = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                foreach (var p in ProcessCatalog.Steps())
                {
                    var (a, b) = DetailCatalog.Moments(p.Key);
                    Assert.That(b.stage, Is.InRange(0, DetailCatalog.For(p.Key).Length - 1), p.Key);
                    int i = chain.IndexOf(p.Key);
                    var x = WorkpieceTimeline.At(chain, i, a.stage, a.t).All().ToArray();
                    var y = WorkpieceTimeline.At(chain, i, b.stage, b.t).All().ToArray();
                    Assert.Greater(x.Select((v, j) => Mathf.Abs(v - y[j])).Max(), 0.2f, p.Key + " 전후가 같음");
                    foreach (var (label, _, m) in BeforeAfterCard.Changes(r, p))
                    {
                        Assert.IsNotEmpty(label);
                        Assert.IsNotEmpty(m.Confidence, p.Key + " 신뢰도 없음");
                    }
                }
            }
        }

        /// <summary>공극률은 어디서나 퍼센트로 보인다. 엔진 값(0~1)은 그대로 둔다.</summary>
        [Test]
        public void Porosity_IsShownAsPercent()
        {
            Assert.AreEqual("29.8", UiText.NumOf("cathode.rs.porosity", 0.2977));
            Assert.AreEqual("%", UiText.UnitOf("design.pos_porosity", ""));
            Assert.AreEqual("-5.8", UiText.Signed(-0.058, "", "design.neg_porosity"));
            Assert.AreEqual(UiText.Num(83.3), UiText.NumOf("anode.rs.thickness_um", 83.3));
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                var r = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                foreach (var pol in new[] { "cathode", "anode" })
                {
                    var o = r.Steps.First(s => s.StepId == pol + ".rs").Outputs;
                    Assert.That(o["porosity"].Value, Is.InRange(0.15, 0.6));
                    var row = BeforeAfterCard.Changes(r, ProcessCatalog.Find(pol + ".press")).First(c => c.label == "공극률");
                    Assert.AreEqual("50.0 %", row.before);
                    StringAssert.IsMatch(@"^\d\d\.\d %$", UiText.Value(row.after, "porosity"));
                }
            }
        }

        /// <summary>전극 두께 = 한 면 무게 ÷ 밀도, 밀도 = 고체 밀도 × (1 − 공극률). 무게로 따로 셈한 값과 같아야 한다.</summary>
        [Test]
        public void Electrode_ThicknessMatchesWeightAndPorosity()
        {
            foreach (var method in ProcessCatalog.Methods)
                foreach (var cathode in Consts.Cathodes.Keys)
                {
                    var r = GameSession.Backend.Simulate(new SimulateRequest
                    {
                        CellType = ProcessCatalog.IsCylinder(method) ? "cylindrical" : "pouch", StackingMethod = method, CathodeMaterial = cathode,
                    }).Result;
                    foreach (var pol in new[] { "cathode", "anode" })
                    {
                        double loading = r.Steps.First(s => s.StepId == pol + ".coating").Outputs["loading_mg_cm2"].Value;
                        var o = r.Steps.First(s => s.StepId == pol + ".rs").Outputs;
                        double dry = r.Steps.First(s => s.StepId == pol + ".coating").Outputs["dry_thickness_um"].Value;
                        double um = o["thickness_um"].Value;
                        Assert.AreEqual(loading / o["density_g_cc"].Value * 10.0, um, um * 0.005, $"{method} {cathode} {pol}");
                        // 눌러도 고체 부피는 그대로: 건조 두께 × 0.5 = 압연 두께 × (1 − 공극률)
                        Assert.AreEqual(dry * (1 - Consts.Materials[pol].CoatPorosityDry), um * (1 - o["porosity"].Value), um * 0.005, $"{method} {cathode} {pol}");
                    }
                }
        }

        /// <summary>전 → 후 그림 두 장이 실제로 그려지고 서로 다르다.</summary>
        [Test]
        public void UT35_BeforeAfterPicturesDiffer()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) Assert.Ignore("그래픽 장치 없음");
            string shots = System.Environment.GetEnvironmentVariable("BF_SHOT_DIR");
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                var r = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                var card = new BeforeAfterCard();
                try
                {
                    foreach (var p in ProcessCatalog.Steps())
                    {
                        card.Draw(p, r, GameSession.Request);
                        var (a, b) = card.ReadPictures();
                        if (!string.IsNullOrEmpty(shots)) Save(shots, method, p, a, b);
                        int diff = 0, blank = 0;
                        for (int i = 0; i < a.Length; i += 7)
                        {
                            if (Mathf.Abs(a[i].r - b[i].r) + Mathf.Abs(a[i].g - b[i].g) + Mathf.Abs(a[i].b - b[i].b) > 24) diff++;
                            if (b[i].r != b[0].r || b[i].g != b[0].g || b[i].b != b[0].b) blank++;
                        }
                        float n = a.Length / 7f;
                        Assert.Greater(blank / n, 0.03f, $"{method} {p.Key}: 빈 그림");
                        Assert.Greater(diff / n, 0.002f, $"{method} {p.Key}: 전후 그림이 같음");
                    }
                }
                finally { card.Dispose(); }
            }
        }

        static void Save(string dir, string method, ProcessStep p, Color32[] a, Color32[] b)
        {
            int w = BeforeAfterCard.ImageW, h = BeforeAfterCard.ImageH;
            var tex = new Texture2D(w * 2, h, TextureFormat.RGBA32, false);
            tex.SetPixels32(0, 0, w, h, a);
            tex.SetPixels32(w, 0, w, h, b);
            System.IO.File.WriteAllBytes(System.IO.Path.Combine(dir, $"{method}_{ProcessCatalog.Keys().IndexOf(p.Key):00}_{p.Key}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }

        [Test]
        public void IT29_EveryConditionBelongsToExactlyOneProcess()
        {
            foreach (var method in ProcessCatalog.Methods)
            {
                Use(method);
                foreach (var id in GameSession.ChainIds())
                {
                    var screens = ProcessCatalog.Steps().FindAll(p => p.EngineId == id);
                    foreach (var input in VisualParams.SpecsOf(id).Keys)
                        Assert.AreEqual(1, screens.Count(p => p.Def.Inputs.Contains(input)), $"{id}.{input}");
                }
            }
        }

        [Test]
        public void IT29_ProcessPanelShowsItsOwnConditionsOnly()
        {
            var level = GameSession.Level;
            GameSession.Persist = false;
            try
            {
                GameSession.Level = Levels.Advanced;
                var panel = new ConditionPanel();
                foreach (var key in new[] { "cathode.press", "cathode.slit", "hot_aging", "rt_aging", "inspection" })
                {
                    var p = ProcessCatalog.Find(key);
                    panel.ShowProcess(p);
                    Assert.AreEqual(p.EngineId, panel.StepId);
                    var step = GameSession.GetStepsSync().Steps.First(s => s.Id == p.EngineId);
                    foreach (var i in ConditionPanel.InputsOf(p, step)) CollectionAssert.Contains(p.Def.Inputs, i.Name);
                    Assert.IsTrue(ConditionPanel.InputsOf(p, step).Count == p.Def.Inputs.Count, key);
                }
                panel.Change.Dispose();
            }
            finally
            {
                GameSession.Level = level;
                GameSession.Persist = true;
            }
        }
    }
}
