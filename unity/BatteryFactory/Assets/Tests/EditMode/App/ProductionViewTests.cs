// 제작 과정 보기 EditMode 테스트 (docs/design/07_production_view.md 7.5·7.6).
// UT-19 재생기 · UT-20 부품 동작 · UT-21 카메라 보간 · UT-22 시간표
// IT-15 공정 확대 · IT-16 결과 숨김 · IT-17 값 카드 · IT-18 조건 → 동작 · IT-19 결함 표시
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App.Tests
{
    public class ProductionViewTests
    {
        static List<Segment> Segs(params float[] durations) =>
            durations.Select((d, i) => new Segment { StepId = "s" + i, StepIndex = i, Duration = d }).ToList();

        // ── UT-19 재생기 ──
        [Test]
        public void UT19_Director_SpeedPauseSkip()
        {
            var d = new ProductionDirector(Segs(1f, 1f, 1f));
            var changes = new List<int>();
            int finished = 0;
            d.SegmentChanged += i => changes.Add(i);
            d.Finished += () => finished++;
            d.Start();
            CollectionAssert.AreEqual(new[] { 0 }, changes);

            d.SetSpeed(2f);
            d.Tick(0.5f);                       // 1배속 1초 = 첫 장면 끝
            Assert.AreEqual(1, d.Index);
            d.SetSpeed(4f);
            d.Tick(0.125f);                     // 0.5초 진행
            Assert.AreEqual(1, d.Index);
            Assert.AreEqual(0.5f, d.Elapsed, 1e-4);

            d.Paused = true;
            d.Tick(10f);
            Assert.AreEqual(1, d.Index, "일시정지 중엔 멈춤");
            d.Paused = false;

            d.SetSpeed(3f);                     // 목록에 없는 값은 1배속
            Assert.AreEqual(1f, d.Speed);
            float left = d.Remaining;
            d.SetSpeed(0.25f);                  // 천천히 보기
            Assert.AreEqual(left * 4f, d.Remaining, 1e-3, "0.25배속이면 4배 오래");
            float before = d.Elapsed;
            d.Tick(0.4f);
            Assert.AreEqual(before + 0.1f, d.Elapsed, 1e-4);
            d.SetSpeed(1f);
            d.Skip();
            Assert.IsTrue(d.Done);
            Assert.AreEqual(1, finished);
            d.Skip();
            Assert.AreEqual(1, finished, "두 번 끝나지 않음");
        }

        [Test]
        public void UT19_Director_FinishesInOrder_AndLoopWraps()
        {
            var d = new ProductionDirector(Segs(1f, 2f));
            var changes = new List<int>();
            int finished = 0;
            d.SegmentChanged += i => changes.Add(i);
            d.Finished += () => finished++;
            d.Start();
            d.Tick(2.9f);
            Assert.AreEqual(1, d.Index);
            Assert.AreEqual(0, finished);
            d.Tick(0.2f);
            Assert.IsTrue(d.Done);
            Assert.AreEqual(1, finished);
            CollectionAssert.AreEqual(new[] { 0, 1 }, changes);
            Assert.AreEqual(1f, d.Progress);

            var loop = new ProductionDirector(Segs(1f, 1f), loop: true);
            int loopFinished = 0;
            loop.Finished += () => loopFinished++;
            loop.Start();
            loop.Tick(2.5f);
            Assert.IsFalse(loop.Done, "반복 재생은 끝나지 않음");
            Assert.AreEqual(0, loop.Index);
            Assert.AreEqual(0, loopFinished);
        }

        // ── UT-20 부품 동작 ──
        [Test]
        public void UT20_MotionMath_DeterministicAndPeriodic()
        {
            Assert.AreEqual(MotionMath.Stroke01(0.3f, 1f), MotionMath.Stroke01(1.3f, 1f), 1e-4);
            Assert.AreEqual(0f, MotionMath.Stroke01(0f, 1f), 1e-5);
            Assert.AreEqual(1f, MotionMath.Stroke01(0.5f, 1f), 1e-5);
            Assert.AreEqual(90f, MotionMath.SpinAngle(0.5f, 180f), 1e-3);
            Assert.AreEqual(1f, MotionMath.Blink01(0.1f, 1f));
            Assert.AreEqual(0f, MotionMath.Blink01(0.6f, 1f));
            Assert.AreEqual(0.5f, MotionMath.Slide(2.5f, 1f, 2f), 1e-4);
        }

        [Test]
        public void UT20_Animator_SpeedZeroStops_StageBoost()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                var a = go.AddComponent<EquipmentAnimator>();
                var m = a.Add(go.transform, MotionKind.Stroke, Vector3.up, 1f, 1f, "press");
                a.Speed = 0f;
                a.Advance(0.25f);
                Assert.AreEqual(0f, go.transform.localPosition.y, 1e-5, "속도 0이면 정지");
                a.Speed = 1f;
                a.Advance(0.25f);
                float y1 = go.transform.localPosition.y;
                a.Advance(1f);                   // 한 주기 뒤 같은 자세
                Assert.AreEqual(y1, go.transform.localPosition.y, 1e-4);
                Assert.Greater(EquipmentAnimator.StageBoost("press", "press"), 1f);
                Assert.Less(EquipmentAnimator.StageBoost("press", "slit"), 1f);
                Assert.AreEqual(1f, EquipmentAnimator.StageBoost(null, "press"));
                Assert.AreEqual(1.25f, m.Phase, 1e-4);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── UT-21 카메라 보간 ──
        [Test]
        public void UT21_CameraFocus_ReachesTargetAfterDuration()
        {
            var go = new GameObject("cam", typeof(Camera));
            try
            {
                var cc = go.AddComponent<CameraController>();
                go.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
                go.GetComponent<Camera>().orthographic = true;
                cc.Bounds = new Rect(-20, -20, 40, 40);
                cc.DefaultFocus = Vector3.zero;
                cc.DefaultSize = 10f;
                cc.ResetView();
                cc.FocusOn(new Vector3(5f, 0f, 3f), 3f, 0.6f);
                cc.StepTween(0.3f);
                Assert.IsTrue(cc.IsTweening);
                Assert.That(cc.Size, Is.InRange(3f, 10f), "중간 크기는 처음과 목표 사이");
                Assert.That(cc.Focus.x, Is.InRange(0f, 5f));
                cc.StepTween(0.3f);
                Assert.IsFalse(cc.IsTweening);
                Assert.AreEqual(3f, cc.Size, 1e-3);
                Assert.AreEqual(5f, cc.Focus.x, 1e-3);
                Assert.AreEqual(3f, cc.Focus.z, 1e-3);
                Assert.AreEqual(0f, CameraController.Ease(0f));
                Assert.AreEqual(1f, CameraController.Ease(1f));
                cc.Pan(new Vector2(10, 0));
                Assert.IsFalse(cc.IsTweening, "직접 움직이면 자동 이동 취소");
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── UT-22 시간표 ──
        [Test]
        public void UT22_Timeline_ModesAndStageOrder()
        {
            GameSession.Request = new SimulateRequest();
            var chain = ProcessCatalog.Keys();
            var follow = ProductionTimeline.Build(chain, ViewMode.Follow, null);
            Assert.AreEqual(26, follow.Count, "양극 4 + 음극 4 + 조립 9 + 활성화 9");
            Assert.AreEqual(78f, ProductionTimeline.TotalSeconds(follow), 1e-3);
            CollectionAssert.AreEqual(chain, follow.Select(x => x.StepId).ToList(), "공정 순서대로");

            var overview = ProductionTimeline.Build(chain, ViewMode.Overview, null);
            Assert.AreEqual(ProductionTimeline.OverviewSeconds, ProductionTimeline.TotalSeconds(overview), 1e-3);

            var detail = ProductionTimeline.Build(chain, ViewMode.Detail, new HashSet<string> { "cathode.coating" });
            var stages = DetailCatalog.For("cathode.coating");
            Assert.AreEqual(25 + stages.Length, detail.Count);
            var coat = detail.Where(x => x.StepId == "cathode.coating").ToList();
            CollectionAssert.AreEqual(stages.Select(x => x.Tag).ToList(), coat.Select(x => x.Stage.Tag).ToList());
            Assert.IsTrue(coat.All(x => x.StageCount == stages.Length && Mathf.Approximately(x.Duration, DetailCatalog.SecondsOf(x.StepId, x.Stage.Tag))));

            foreach (var id in ProcessCatalog.Methods.SelectMany(m => ProcessCatalog.Keys(m)).Distinct())
            {
                Assert.Greater(DetailCatalog.For(id).Length, 0, id + " 세부 단계 없음");
                Assert.Greater(DetailCatalog.KeyOutputs(id).Length, 0, id + " 값 카드 키 없음");
                Assert.AreEqual(DetailCatalog.For(id).Length, ProductionTimeline.SingleStep(id, 0).Count);
            }
        }

        // ── IT-15 공정 확대: 모든 설비가 화면 가운데, 잘리지 않음 ──
        [Test]
        public void IT15_FocusOnEveryEquipment_CentersAndFits()
        {
            var lineGo = new GameObject("line");
            var camGo = new GameObject("cam", typeof(Camera));
            try
            {
                var line = lineGo.AddComponent<FactoryLine>();
                var cam = camGo.GetComponent<Camera>();
                cam.orthographic = true;
                cam.aspect = 16f / 9f;
                camGo.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
                var cc = camGo.AddComponent<CameraController>();
                foreach (var method in ProcessCatalog.Methods)
                {
                    line.Build(method);
                    cc.Bounds = line.WorldBounds();
                    foreach (var n in line.Nodes)
                    {
                        var box = n.LocalBox;
                        float radius = Mathf.Max(1.2f, box.extents.magnitude);
                        cc.FocusOn(n.transform.TransformPoint(box.center), CameraController.SizeForRadius(radius, cam.aspect, 0f), 0.6f);
                        cc.StepTween(1f);
                        var c = cam.WorldToViewportPoint(n.transform.TransformPoint(box.center));
                        Assert.Less(Mathf.Abs(c.x - 0.5f), 0.15f, n.StepId + " 가로 가운데 30% 밖");
                        Assert.Less(Mathf.Abs(c.y - 0.5f), 0.15f, n.StepId + " 세로 가운데 30% 밖");
                        for (int i = 0; i < 8; i++)
                        {
                            var corner = box.center + Vector3.Scale(box.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                            var v = cam.WorldToViewportPoint(n.transform.TransformPoint(corner));
                            Assert.That(v.x, Is.InRange(-0.01f, 1.01f), n.StepId + " 가로로 잘림");
                            Assert.That(v.y, Is.InRange(-0.01f, 1.01f), n.StepId + " 세로로 잘림");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(lineGo);
                Object.DestroyImmediate(camGo);
            }
        }

        // ── IT-16 결과 숨김 ──
        [Test]
        public void IT16_ResultHiddenWhileProducing()
        {
            var keep = GameSession.LastResult;
            try
            {
                GameSession.LastResult = GameSession.Backend.Simulate(new SimulateRequest()).Result;
                GameSession.RevealPending = true;
                var panel = new ResultDashboard();
                panel.Refresh();
                var texts = panel.Root.Query<Label>().ToList().Select(l => l.text).ToList();
                Assert.IsTrue(texts.Any(t => t.Contains("만드는 중")), "연출 중 안내");
                Assert.IsFalse(texts.Any(t => t.Contains("방전 곡선")), "결과가 보이면 안 됨");
                GameSession.RevealPending = false;
                panel.Refresh();
                texts = panel.Root.Query<Label>().ToList().Select(l => l.text).ToList();
                Assert.IsTrue(texts.Any(t => t.Contains("방전 곡선")), "끝나면 결과 표시");
            }
            finally
            {
                GameSession.RevealPending = false;
                GameSession.LastResult = keep;
            }
        }

        // ── IT-17 값 카드 = 공정 결과 ──
        [Test]
        public void IT17_SceneCards_MatchStepOutputs()
        {
            var r = GameSession.Backend.Simulate(new SimulateRequest()).Result;
            foreach (var p in ProcessCatalog.Steps())
            {
                var sr = r.Steps.First(x => x.StepId == p.EngineId);
                var cards = ProductionHud.CardsFor(sr, p.Key);
                Assert.AreEqual(DetailCatalog.KeyOutputs(p.Key).Length, cards.Count, p.Key + " 결과에 없는 대표값");
                var keys = DetailCatalog.KeyOutputs(p.Key).Where(k => sr.Outputs.ContainsKey(k)).ToList();
                Assert.Greater(cards.Count, 0, p.Key + " 대표값이 결과에 없음");
                for (int i = 0; i < keys.Count; i++)
                {
                    var m = sr.Outputs[keys[i]];
                    Assert.AreEqual(UiText.Value(m, keys[i]), cards[i].value, sr.StepId + "." + keys[i]);
                    Assert.AreEqual(m.Confidence, cards[i].confidence);
                }
            }
            Assert.AreEqual(1, ProductionHud.CardsFor(null, "cathode.press").Count, "결과 없으면 안내 한 장");
        }

        // ── IT-18 조건 → 동작 방향 ──
        static VisualParams With(string step, string input, object v) =>
            VisualParams.For(step, name => name == input ? v : null, name => VisualParams.SpecsOf(step).TryGetValue(name, out var s) ? s : null);

        static void Up(string step, string input, System.Func<VisualParams, float> field, bool increases = true)
        {
            var spec = VisualParams.SpecsOf(step)[input];
            float lo = field(With(step, input, spec.Min.Value));
            float hi = field(With(step, input, spec.Max.Value));
            if (increases) Assert.Greater(hi, lo, $"{step}.{input} ↑ → 화면 값 ↑");
            else Assert.Less(hi, lo, $"{step}.{input} ↑ → 화면 값 ↓");
        }

        [Test]
        public void IT18_ConditionsDriveEquipmentVisuals()
        {
            GameSession.Request = new SimulateRequest();
            Up("cathode.mixing", "mix_speed_rpm", v => v.Rate);
            Up("cathode.mixing", "solid_content_pct", v => v.Thickness);
            Up("cathode.coating", "coating_speed_m_min", v => v.Rate);
            Up("cathode.coating", "target_loading_mg_cm2", v => v.Thickness);
            Up("cathode.coating", "drying_temp_c", v => v.Heat);
            Up("anode.coating", "target_np_ratio", v => v.Thickness);
            Up("cathode.rs", "line_load_n_mm", v => v.Gap, increases: false);
            Up("cathode.rs", "slit_blade_wear_pct", v => v.Wear);
            Up("nd", "vacuum_dry_temp_c", v => v.Heat);
            Up("lami_stack", "n_layers", v => v.Layers);
            Up("lami_stack", "align_tol_mm", v => v.Misalign);
            Up("lami_stack", "lami_temp_c", v => v.Heat);
            Up("azs", "heat_press_pressure_mpa", v => v.Pressure);
            Up("azs", "separator_tension_n", v => v.Gap);
            Up("pkg", "seal_temp_c", v => v.Heat);
            Up("pkg", "seal_time_s", v => v.Rate, increases: false);
            Up("filling", "electrolyte_g_ah", v => v.Fill);
            Up("formation", "c_rate", v => v.Rate);
            Up("formation", "cutoff_v", v => v.Fill);
            Up("aging_degassing", "aging_days", v => v.Fill);
            Up("aging_degassing", "hot_temp_c", v => v.HotHeat);
            Up("aging_degassing", "hot_days", v => v.HotFill);
            Up("tab_weld", "weld_energy_pct", v => v.Heat);
            Up("stack_fold", "n_layers", v => v.Layers);
            Assert.IsFalse(With("nd", "notching_method", "die").Laser);
            Assert.IsTrue(With("nd", "notching_method", "laser").Laser);

            // 설비에 반영: 적층 수만큼 전극이 보이고, 모든 설비 갱신이 오류 없이 돈다
            var go = new GameObject("line");
            try
            {
                var line = go.AddComponent<FactoryLine>();
                line.Build("lami_stack");
                var spec = VisualParams.SpecsOf("lami_stack")["n_layers"];
                foreach (var n in new[] { spec.Min.Value, spec.Max.Value })
                {
                    var vp = With("lami_stack", "n_layers", n);
                    line.ApplyVisuals(id => id == "lami_stack" ? vp : VisualParams.Current(id));
                    var node = line.Find("lami_stack");
                    int sheets = node.GetComponentsInChildren<Transform>(true)
                        .Count(t => t.gameObject.activeSelf && Mathf.Approximately(t.localScale.y, 0.04f) && Mathf.Approximately(t.localScale.x, 1.2f));
                    Assert.AreEqual(vp.Layers, sheets, $"적층 {n}장");
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── IT-19 결함 표시는 리스크 보통 이상일 때만 ──
        [Test]
        public void IT19_DefectOnlyWhenRiskMediumOrHigher()
        {
            StepResult Sr(double score) => new StepResult { StepId = "cathode.coating", Risks = { new Risk("coating_crack", score, "", new string[0]) } };
            var low = VisualParams.For("cathode.coating", _ => null, _ => null, Sr(0.2));
            var mid = VisualParams.For("cathode.coating", _ => null, _ => null, Sr(0.4));
            var none = VisualParams.For("cathode.coating", _ => null, _ => null, null);
            Assert.IsFalse(low.ShowDefect);
            Assert.IsTrue(mid.ShowDefect);
            Assert.AreEqual("coating_crack", mid.RiskId);
            Assert.IsFalse(none.ShowDefect, "결과가 없으면 결함 표시 없음");
        }
    }
}
