// 셀 스펙 화면 테스트 (docs/design/21_cell_spec.md)
// UT-161 목표 → 설계 · UT-163 구성 합 · IT-160 막대가 엔진·예측까지 이어짐 · IT-161 재료·규격·방식 전환 · IT-163 저장
// ST-160 어느 공정 화면에도 장비 조절이 없음 · ST-162 다섯 방식 완주
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using BatteryFactory.App;
using BatteryFactory.Sim;
using Newtonsoft.Json;
using NUnit.Framework;
using UnityEngine.UIElements;

namespace BatteryFactory.App.Tests
{
    public class CellSpecTests
    {
        static readonly string[] AllLevels = { Levels.Beginner, Levels.Intermediate, Levels.Advanced };
        /// <summary>파우치 세 방식 + 원통형 두 방식.</summary>
        static readonly string[] Methods = ProcessCatalog.MethodsOf("pouch").Concat(ProcessCatalog.MethodsOf("cylindrical")).ToArray();
        string level;

        [SetUp]
        public void Begin()
        {
            level = GameSession.Level;
            GameSession.Persist = false;
        }

        [TearDown]
        public void End()
        {
            GameSession.NewGame(level, "pouch");
            GameSession.LastResult = GameSession.PrevResult = null;
            GameSession.PinnedA = null;
            GameSession.Persist = true;
        }

        static void Start(string method, string lv = Levels.Intermediate)
        {
            GameSession.NewGame(lv, ProcessCatalog.IsCylinder(method) ? "cylindrical" : "pouch");
            GameSession.SetStacking(method);
        }

        static Performance Perf => GameSession.Design.Response.Performance;

        /// <summary>ST-160: 세 난이도, 모든 방식, 모든 공정 화면에 막대·입력칸·선택 단추가 없다.</summary>
        [Test]
        public void NoEquipmentControlsAnywhere()
        {
            var panel = new StepPanel();
            foreach (var method in Methods)
                foreach (var lv in AllLevels)
                {
                    Start(method, lv);
                    foreach (var p in ProcessCatalog.Steps())
                    {
                        panel.ShowProcess(p);
                        Assert.IsNull(panel.Root.Q<Slider>(), p.Key);
                        Assert.IsNull(panel.Root.Q<TextField>(), p.Key);
                        Assert.IsNull(panel.Root.Q(className: "seg"), p.Key);
                    }
                }
            panel.Change.Dispose();
        }

        /// <summary>UT-161: 닿을 수 있는 목표는 1% 이내로 맞고, 닿을 수 없으면 가장 가까운 값과 이유가 나온다.</summary>
        [Test]
        public void Targets_AreMetOrExplained([ValueSource(nameof(Methods))] string method)
        {
            Start(method);
            var r = GameSession.Design.Ranges.WhL.ToArray();
            foreach (double at in new[] { 0.1, 0.5, 0.9 })
            {
                double want = r[0] + at * (r[1] - r[0]);
                GameSession.EditSpec(s => s.TargetWhL = want);
                Assert.AreEqual(want, Perf.WhPerL.Value, want * 0.01, method);
                Assert.IsFalse(GameSession.Design.Limits.Any(x => x.StartsWith("density")));
            }
            GameSession.EditSpec(s => s.TargetWhL = r[1] * 1.3);
            CollectionAssert.Contains(GameSession.Design.Limits, "density_max");
            Assert.IsNotEmpty(SpecExplain.Limits(GameSession.Design));
            var panel = new SpecPanel();
            panel.Refresh();
            Assert.IsNotNull(panel.Pinned.Q(className: "spec-limit"), "이유가 화면에 보임");
        }

        /// <summary>IT-160: 막대를 움직이면 설계·예측·이유가 함께 바뀐다. 충전 상한만 낮춰도 에너지 목표는 지킨다.</summary>
        [Test]
        public void Knobs_DriveDesignAndPrediction()
        {
            Start("lami_stack");
            var panel = new SpecPanel();
            panel.OpenAll(true);
            CollectionAssert.AreEqual(new[] { "upper_v", "wh_l", "wh", "lower_v" }, panel.KnobIds.ToList());
            var before = GameSession.Design;
            double whL = Perf.WhPerL.Value, wh = Perf.EnergyWh.Value, thick = before.Response.Design["pos_thickness_um"].Value;
            panel.Set("upper_v", 4.1);
            Assert.AreEqual(4.1, GameSession.Spec.UpperV);
            Assert.AreEqual(whL, Perf.WhPerL.Value, whL * 0.01, "에너지밀도 목표 유지");
            Assert.AreEqual(wh, Perf.EnergyWh.Value, wh * 0.03, "셀 에너지는 장 수 단위로 가깝게");
            Assert.Greater(GameSession.Design.Response.Design["pos_thickness_um"].Value, thick, "전극이 두꺼워짐");
            Assert.Greater(panel.Root.Query(className: "reason-row").ToList().Count, 3, "이유가 차례로 나옴");
            Assert.IsNotNull(panel.Root.Q("spec-curve"));
            Assert.AreSame(GameSession.Request, GameSession.Design.Request, "제작에 쓰는 조건 = 설계");

            panel.Set("wh", 140);
            Assert.AreEqual(140, Perf.EnergyWh.Value, 140 * 0.03);
            GameSession.ResetSpec();
            Assert.AreEqual(whL, Perf.WhPerL.Value, 1e-9, "처음 값으로");

            Start("winding");
            panel.Refresh();
            CollectionAssert.AreEqual(new[] { "upper_v", "wh_l", "lower_v" }, panel.KnobIds.ToList(), "원통형 에너지는 규격이 정한다");
            Assert.IsNotNull(panel.Root.Q("spec-size"));
        }

        /// <summary>모든 예측에 신뢰도가 붙고, 초급에는 숫자 설명과 계산식이 나오지 않는다.</summary>
        [Test]
        public void Panel_DepthFollowsLevel()
        {
            var count = new Dictionary<string, int>();
            foreach (var lv in AllLevels)
            {
                Start("azs", lv);
                GameSession.EditSpec(s => s.UpperV = 4.0);
                var panel = new SpecPanel();
                panel.OpenAll(true);
                count[lv] = panel.Root.Query<Label>().ToList().Count;
                Assert.AreEqual(lv == Levels.Advanced, panel.Root.Query(className: "trend-row").ToList().Count > 0, lv + " 계산식");
                foreach (var card in panel.Root.Query(className: "metric-card").ToList()) Assert.IsNotNull(card.Q(className: "badge"), lv);
                foreach (var tr in panel.Root.Query(className: "spec-tr").ToList()) Assert.IsNotNull(tr.Q(className: "badge"), lv);
            }
            Assert.Less(count[Levels.Beginner], count[Levels.Intermediate]);
            Assert.Less(count[Levels.Intermediate], count[Levels.Advanced]);
        }

        /// <summary>UT-165: 처음에는 막대와 이유 세 줄만. 펼친 칸은 값이 바뀌어도 펼쳐진 채로 남는다.</summary>
        [Test]
        public void Panel_StartsSimple()
        {
            foreach (var method in Methods)
            {
                Start(method, Levels.Advanced);
                GameSession.EditSpec(s => s.UpperV = 4.05);
                var panel = new SpecPanel();
                panel.Refresh();
                Assert.AreEqual(ProcessCatalog.IsCylinder(method) ? 2 : 3, panel.KnobIds.Count(), method);
                Assert.LessOrEqual(panel.Root.Query(className: "why-line").ToList().Count, 3);
                Assert.IsNull(panel.Root.Q(className: "metric-card"), "예측은 접혀 있음");
                Assert.IsNull(panel.Root.Q("spec-curve"));
                Assert.AreEqual(5, panel.Pinned.Query(className: "sum-cell").ToList().Count, "핵심 값은 늘 보임");
            }
            var p = new SpecPanel();
            p.OpenAll(true);
            p.Set("upper_v", 4.0);
            Assert.IsNotNull(p.Root.Q("spec-curve"), "값을 바꿔도 펼친 채로");
            p.OpenAll(false);
            Assert.IsNull(p.Root.Q("spec-curve"));
        }

        /// <summary>UT-163: 무게 구성의 합 = 셀 무게.</summary>
        [Test]
        public void Breakdown_AddsUp()
        {
            foreach (var method in Methods)
            {
                Start(method);
                var d = GameSession.Design;
                double mass = d.Response.Design["cell_mass_g"].Value;
                Assert.AreEqual(mass, d.Breakdown.MassG.Values.Sum(), mass * 1e-6, method);
                Assert.IsTrue(d.Breakdown.VolumeCm3.Values.All(v => v >= 0), method);
            }
        }

        /// <summary>IT-161: 재료를 바꾸면 전압은 새 재료의 기본값, 목표는 같은 자리로. 방식을 바꾸면 스펙은 그대로.</summary>
        [Test]
        public void Switching_KeepsIntent()
        {
            Start("lami_stack");
            GameSession.EditSpec(s => { s.UpperV = 4.0; s.TargetWhL = 440; });
            Assert.Greater(GameSession.Design.Style, 0.4, "에너지형 쪽");
            GameSession.SetCathodeMaterial("lfp");
            Assert.AreEqual(3.6, GameSession.Spec.UpperV);
            Assert.AreEqual(2.5, GameSession.Spec.LowerV);
            Assert.Greater(GameSession.Design.Style, 0.3, "여전히 에너지형 쪽");
            Assert.IsEmpty(GameSession.Design.Limits);
            var panel = new SpecPanel();
            panel.OpenAll(true);
            Assert.AreEqual(4, panel.KnobIds.Count());

            double wh = Perf.EnergyWh.Value;
            GameSession.SetStacking("azs");
            Assert.AreEqual("lfp", GameSession.Cathode);
            Assert.AreEqual(wh, Perf.EnergyWh.Value, wh * 0.05);
        }

        /// <summary>IT-163: 저장 왕복. 장비 조건이 들어 있던 예전 저장은 재료·규격·층 수만 살린다.</summary>
        [Test]
        public void Save_RoundTripAndOldData()
        {
            Start("azs");
            GameSession.EditSpec(s => { s.UpperV = 4.05; s.TargetWhL = 500; });
            double want = Perf.EnergyWh.Value;
            var copy = JsonConvert.DeserializeObject<CellSpec>(JsonConvert.SerializeObject(GameSession.Spec));
            var req = GameSession.Clone(GameSession.Request);
            GameSession.NewGame(Levels.Intermediate, "pouch");
            GameSession.Restore(copy, req);
            Assert.AreEqual(4.05, GameSession.Spec.UpperV);
            Assert.AreEqual("azs", GameSession.Request.StackingMethod);
            Assert.AreEqual(want, Perf.EnergyWh.Value, 1e-9);

            var old = new SimulateRequest { StackingMethod = "stack_fold", CathodeMaterial = "lfp" }
                .With("stack_fold", "n_layers", 26).With("cathode.coating", "target_loading_mg_cm2", 27.0).With("formation", "c_rate", 1.0);
            GameSession.NewGame(Levels.Intermediate, "pouch");
            GameSession.Restore(null, old);
            Assert.AreEqual("lfp", GameSession.Cathode);
            Assert.AreEqual("stack_fold", GameSession.Request.StackingMethod);
            Assert.AreEqual(26, GameSession.Design.Layers, "층 수는 살린다");
            Assert.AreEqual(0.0, GameSession.Design.Style, 0.02, "전극은 균형형으로");
            Assert.IsFalse(GameSession.Request.Conditions.ContainsKey("formation"), "장비 조건은 기본값으로");

            GameSession.NewGame(Levels.Intermediate, "cylindrical");
            GameSession.Restore(null, new SimulateRequest { CellType = "cylindrical", StackingMethod = "winding" }.With("winding", "can_size", "18650").With("winding", "tension_pct", 130.0));
            Assert.AreEqual("18650", GameSession.CanSize);
            Assert.IsFalse(GameSession.Request.Conditions["winding"].ContainsKey("tension_pct"));
        }

        /// <summary>ST-162: 다섯 방식 모두 스펙 → 제작 → 결과 → 비교까지 이어지고, 장비 위험은 결과에 나오지 않는다.</summary>
        [Test]
        public void AllMethods_SpecToCompare()
        {
            foreach (var method in Methods)
            {
                Start(method);
                GameSession.PinnedA = GameSession.Clone(GameSession.Request);
                GameSession.EditSpec(s => s.UpperV = 4.05);
                var res = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                Assert.AreEqual(Perf.EnergyWh.Value, res.Performance.EnergyWh.Value, 1e-9, method + " 예측 = 제작 결과");
                GameSession.LastResult = res;
                var dash = new ResultDashboard();
                dash.Refresh();
                Assert.AreEqual(2, dash.Root.Query(className: "risk-row").ToList().Count, method);
                var rows = UiText.SpecChanges(GameSession.PinnedA, GameSession.Request);
                CollectionAssert.AreEqual(new[] { "충전 상한: 4.20 V → 4.05 V" }, rows, method);
            }
        }

        /// <summary>ST-161: 막대 하나에 예측이 0.2초 안에 나온다 (편집기, 화면 그리기 제외).</summary>
        [Test]
        public void Knob_RespondsFast()
        {
            foreach (var method in Methods)
            {
                Start(method);
                var panel = new SpecPanel();
                panel.Refresh();
                panel.Set("upper_v", 4.15);
                var sw = Stopwatch.StartNew();
                for (int i = 0; i < 10; i++) panel.Set("upper_v", 3.9 + 0.03 * i);
                double ms = sw.Elapsed.TotalMilliseconds / 10;
                UnityEngine.Debug.Log($"ST-161 {method}: 막대 한 번 {ms:F1} ms");
                Assert.Less(ms, 200, method);
            }
        }

        /// <summary>UT-164: 이유 설명의 방향이 실제 값의 방향과 같다.</summary>
        [Test]
        public void Reasons_MatchNumbers()
        {
            Start("lami_stack");
            var b = GameSession.Reference;
            Assert.IsEmpty(SpecExplain.Chain(b, GameSession.Design), "기본 설계에는 바뀐 이유가 없음");
            GameSession.EditSpec(s => s.TargetWhL = 600);
            var up = SpecExplain.Chain(b, GameSession.Design);
            Assert.AreEqual("up", up[0].Direction);
            Assert.Less(Perf.Retention2CPct.Value, b.Response.Performance.Retention2CPct.Value);
            Assert.IsTrue(up.Any(x => x.Text.Contains("빠른 방전에 약해져요")));
            GameSession.EditSpec(s => s.TargetWhL = 495);
            Assert.IsTrue(SpecExplain.Chain(b, GameSession.Design).Any(x => x.Text.Contains("빠른 방전에 강해져요")));
        }
    }
}
