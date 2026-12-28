// C# 내장 엔진 EditMode 테스트.
// IT-9: 골든 벡터(Python 엔진 출력)와 모든 지표 상대 1% 이내 (0 근처는 절대 0.01)
// UT-11: 계산표 보간 — 격자점 정확 일치, 두께↑ → 용량↑ 단조, 범위 밖 클램프 + 경고
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BatteryFactory.Sim;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.Sim.Tests
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class SimEngineTests
    {
        static SimDataSet data;
        static SimEngine engine;

        static string SimDataDir => Path.Combine(Application.dataPath, "Resources", "SimData");

        [OneTimeSetUp]
        public void LoadData()
        {
            if (data != null) return;
            data = SimDataSet.Load(
                File.ReadAllText(Path.Combine(SimDataDir, "steps.json")),
                File.ReadAllText(Path.Combine(SimDataDir, "presets.json")),
                File.ReadAllText(Path.Combine(SimDataDir, "perf_table_v1.meta.json")),
                File.ReadAllBytes(Path.Combine(SimDataDir, "perf_table_v1.bytes")));
            data.AddTable("lfp", File.ReadAllText(Path.Combine(SimDataDir, "perf_table_lfp_v1.meta.json")),
                File.ReadAllBytes(Path.Combine(SimDataDir, "perf_table_lfp_v1.bytes")));
            engine = new SimEngine(data);
        }

        static JObject Golden() =>
            JObject.Parse(File.ReadAllText(Path.Combine(Application.dataPath, "Tests", "Data", "golden_vectors.json")));

        static bool Close(double expected, double actual, double rel, out double err)
        {
            // 상대 1% 이내, 0 근처 값(리스크 점수 등)은 절대 0.001까지 허용
            double abs = Math.Abs(actual - expected);
            err = Math.Abs(expected) > 1e-12 ? abs / Math.Abs(expected) : abs;
            return err <= rel || abs <= 1e-3;
        }

        // ---------------- IT-9 골든 벡터 ----------------

        [Test]
        public void IT9_GoldenVectors_AllMetricsWithin1Percent()
        {
            var golden = Golden();
            double tol = golden["tolerance_rel"].Value<double>();
            var cases = (JArray)golden["cases"];
            Assert.GreaterOrEqual(cases.Count, 50, "골든 벡터는 50세트 이상");
            var failures = new List<string>();
            int checkedCount = 0;
            foreach (var c in cases)
            {
                var req = c["request"].ToObject<SimulateRequest>();
                var r = engine.RunFull(req);
                foreach (var kv in (JObject)c["expected"])
                {
                    double exp = kv.Value.Value<double>();
                    if (!r.Flat.TryGetValue(kv.Key, out var act))
                    {
                        failures.Add($"{c["name"]}: {kv.Key} 없음");
                        continue;
                    }
                    checkedCount++;
                    if (!Close(exp, act, tol, out var err))
                        failures.Add($"{c["name"]}: {kv.Key} 기대 {exp} / C# {act} (오차 {err:0.####})");
                }
                var curves = (JArray)c["expected_curves"];
                for (int k = 0; k < curves.Count; k++)
                {
                    var ys = curves[k]["y"].ToObject<double[]>();
                    var cy = r.Perf.Performance.Curves[k].Y;
                    for (int i = 0; i < ys.Length; i++)
                    {
                        checkedCount++;
                        if (!Close(ys[i], cy[i], tol, out var err))
                            failures.Add($"{c["name"]}: 곡선 {curves[k]["c_rate"]}C [{i}] 기대 {ys[i]} / C# {cy[i]}");
                    }
                }
            }
            Debug.Log($"IT-9: {cases.Count}세트, 비교 {checkedCount}개, 불일치 {failures.Count}개");
            Assert.IsEmpty(failures, string.Join("\n", failures.Take(30)));
        }

        [Test]
        public void IT9_GoldenVectors_SameMetricKeys()
        {
            var c = Golden()["cases"][0];
            var expectedKeys = ((JObject)c["expected"]).Properties().Select(p => p.Name).OrderBy(x => x).ToList();
            var r = engine.RunFull(c["request"].ToObject<SimulateRequest>());
            CollectionAssert.AreEquivalent(expectedKeys, r.Flat.Keys.ToList());
        }

        // ---------------- UT-11 계산표 보간 ----------------

        static Dictionary<string, double> GridPoint(PerfTable t, int[] idx)
        {
            var p = new Dictionary<string, double>();
            for (int d = 0; d < idx.Length; d++) p[t.AxisNames[d]] = t.Axes[d][idx[d]];
            return p;
        }

        [Test]
        public void UT11_GridPoints_MatchTableExactly()
        {
            var t = data.Table;
            var rng = new System.Random(11);
            for (int n = 0; n < 50; n++)
            {
                var idx = t.Axes.Select(a => rng.Next(a.Length)).ToArray();
                var outArr = t.Interpolate(GridPoint(t, idx), out bool clamped);
                Assert.IsFalse(clamped);
                for (int r = 0; r < t.CRates.Length; r++)
                for (int k = 0; k <= t.Points; k++)
                    Assert.AreEqual(t.Raw(idx, r, k), outArr[r, k], 1e-6);
            }
        }

        [Test]
        public void UT11_ThickerCathode_MoreCapacity()
        {
            double prev = 0;
            foreach (var loading in new[] { 10.0, 14.0, 18.0, 22.0, 26.0, 30.0 })
            {
                var req = new SimulateRequest().With("cathode.coating", "target_loading_mg_cm2", loading);
                double cap = engine.RunFull(req).Perf.Performance.CapacityAh.Value;
                Assert.Greater(cap, prev, $"로딩 {loading}에서 용량이 늘지 않음");
                prev = cap;
            }
        }

        [Test]
        public void UT11_OutOfRange_ClampsAndFlags()
        {
            var t = data.Table;
            var idx = t.Axes.Select(a => 0).ToArray();
            var p = GridPoint(t, idx);
            p["transport_index"] = t.Axes[0][t.Axes[0].Length - 1] * 3.0;
            var outArr = t.Interpolate(p, out bool clamped);
            Assert.IsTrue(clamped);
            var edge = idx.ToArray();
            edge[0] = t.Axes[0].Length - 1;
            Assert.AreEqual(t.Raw(edge, 0, 0), outArr[0, 0], 1e-6);
        }

        // ---------------- 계약·오류 ----------------

        [Test]
        public void Defaults_SimulateResponse_HasAllParts()
        {
            var resp = engine.Simulate(new SimulateRequest());
            Assert.AreEqual(14, resp.Steps.Count);
            Assert.Greater(resp.Performance.CapacityAh.Value, 0);
            Assert.AreEqual(3, resp.Performance.Curves.Count);
            Assert.AreEqual(40, resp.Performance.Curves[0].Y.Count);
            Assert.IsNotEmpty(resp.Risks);
            Assert.Less(resp.ElapsedMs, 500.0, "UT-9: C# Simulate ≤ 0.5초");
            var json = JsonConvert.SerializeObject(resp);
            StringAssert.Contains("\"retention_2c_pct\"", json);
            StringAssert.Contains("\"level\"", json);
        }

        [Test]
        public void Preview_LineLoadUp_PorosityDown()
        {
            var resp = engine.Preview(new PreviewRequest
            {
                Base = new SimulateRequest(),
                Change = new PreviewChange { Step = "cathode.rs", Input = "line_load_n_mm", Value = 1500.0 },
            });
            var e = resp.Effects.First(x => x.Metric == "cathode.rs.porosity");
            Assert.AreEqual("down", e.Direction);
            Assert.AreEqual(1, resp.Effects[0].Rank);
        }

        [Test]
        public void Compare_ListsChangedInputs()
        {
            var a = new SimulateRequest();
            var b = a.With("cathode.rs", "line_load_n_mm", 1500.0);
            var resp = engine.Compare(a, b);
            Assert.AreEqual(1, resp.ChangedInputs.Count);
            Assert.IsTrue(resp.Diff.Any(d => d.Metric == "perf.wh_per_l"));
        }

        [Test]
        public void Errors_FollowApiCodes()
        {
            var ex = Assert.Throws<SimError>(() => engine.RunFull(new SimulateRequest().With("cathode.rs", "line_load_n_mm", 99999.0)));
            Assert.AreEqual("out_of_range", ex.Code);
            Assert.AreEqual("cathode.rs.line_load_n_mm", ex.Field);
            ex = Assert.Throws<SimError>(() => engine.RunFull(new SimulateRequest().With("cathode.rs", "nope", 1.0)));
            Assert.AreEqual("unknown_input", ex.Code);
            ex = Assert.Throws<SimError>(() => engine.RunFull(new SimulateRequest { CellType = "prismatic" }));
            Assert.AreEqual("not_implemented", ex.Code);
        }

        [Test]
        public void Steps_FilterByLevel()
        {
            var beginner = engine.Steps(Levels.Beginner, "pouch");
            var advanced = engine.Steps(Levels.Advanced, "pouch");
            Assert.AreEqual(16, advanced.Steps.Count);
            Assert.Less(beginner.Steps.Sum(s => s.Inputs.Count), advanced.Steps.Sum(s => s.Inputs.Count));
        }

        // ---------------- 공정 구분 (10_process_map 10.5) ----------------

        /// <summary>IT-30: 새 조건이 없는 예전 저장 데이터도 열리고, 빠진 값은 기본값으로 채워진다.</summary>
        [Test]
        public void IT30_OldSaveWithoutNewInputs_StillRuns()
        {
            var old = JsonConvert.DeserializeObject<SimulateRequest>(
                "{\"cell_type\":\"pouch\",\"level\":\"beginner\",\"stacking_method\":\"azs\",\"conditions\":{\"aging_degassing\":{\"aging_days\":7}}}");
            var run = engine.RunFull(old);
            Assert.AreEqual(1.0, Convert.ToDouble(run.State.Params["aging_degassing"]["hot_days"]));
            Assert.AreEqual(1.0, run.State.Assembly["weld_factor"]);
            Assert.AreEqual(run.Flat["perf.capacity_ah"], run.Flat["grading.measured_capacity_ah"]);
        }

        /// <summary>UT-36: 새 조건을 추천 범위에서 올리면 방향표대로 움직인다.</summary>
        [Test]
        public void UT36_NewInputs_FollowTrendTable()
        {
            int checkedRows = 0;
            foreach (var (step, input) in new[] { ("tab_weld", "weld_energy_pct"), ("aging_degassing", "hot_days"), ("aging_degassing", "hot_temp_c") })
            {
                var spec = data.FindStep("pouch", step);
                var i = spec.Inputs.First(x => x.Name == input);
                var lo = engine.RunFull(new SimulateRequest().With(step, input, i.RecMin.Value)).Flat;
                var hi = engine.RunFull(new SimulateRequest().With(step, input, i.RecMax.Value)).Flat;
                foreach (var t in spec.Trends.Where(x => x.Input == input))
                {
                    Assert.AreEqual(t.Direction, hi[t.Metric] > lo[t.Metric] ? "up" : hi[t.Metric] < lo[t.Metric] ? "down" : "flat", $"{step}.{input} → {t.Metric}");
                    checkedRows++;
                }
            }
            Assert.AreEqual(7, checkedRows);
        }

        // ---------------- 양극재 선택 (09_cathode_material 9.5) ----------------

        static SimulateRequest Lfp(string stacking = "lami_stack") =>
            new SimulateRequest { CathodeMaterial = "lfp", StackingMethod = stacking };

        [Test]
        public void IT24_Golden_HasEnoughLfpCases()
        {
            int n = Golden()["cases"].Count(c => (string)c["request"]["cathode_material"] == "lfp");
            Assert.GreaterOrEqual(n, 40);
        }

        [Test]
        public void IT26_AlternatingMaterials_DoNotMix()
        {
            var nmc = engine.RunFull(new SimulateRequest()).Flat;
            var lfp = engine.RunFull(Lfp()).Flat;
            for (int i = 0; i < 3; i++)
            {
                CollectionAssert.AreEqual(nmc, engine.RunFull(new SimulateRequest()).Flat);
                CollectionAssert.AreEqual(lfp, engine.RunFull(Lfp()).Flat);
            }
            var cmp = engine.Compare(new SimulateRequest(), Lfp());
            var cap = cmp.Diff.First(d => d.Metric == "perf.capacity_ah");
            Assert.AreEqual(nmc["perf.capacity_ah"], cap.A, 1e-5);
            Assert.AreEqual(lfp["perf.capacity_ah"], cap.B, 1e-5);
            Assert.AreEqual("cathode_material", cmp.ChangedInputs[0].Input);
        }

        [Test]
        public void UT28_SwitchToLfp_FollowsTrendTable()
        {
            var resp = engine.Preview(new PreviewRequest
            {
                Base = new SimulateRequest(),
                Change = new PreviewChange { Step = "cell", Input = "cathode_material", Value = "lfp" },
            });
            foreach (var t in Consts.Cathode("lfp").SwitchTrends)
            {
                var e = resp.Effects.FirstOrDefault(x => x.Metric == t.Metric);
                Assert.IsNotNull(e, t.Metric);
                Assert.AreEqual(t.Direction, e.Direction, t.Metric);
                Assert.AreEqual(t.Reason, e.Reason);
            }
        }

        [Test]
        public void UT29_WithMaterial_ResetsOnlyMaterialInputs()
        {
            var r = new SimulateRequest().With("cathode.mixing", "particle_d50_um", 8.0).With("cathode.mixing", "binder_pct", 2.5)
                .With("formation", "cutoff_v", 4.15).With("cathode.coating", "target_loading_mg_cm2", 24.0);
            var n = r.WithMaterial("lfp");
            Assert.AreEqual("lfp", n.CathodeMaterial);
            CollectionAssert.AreEquivalent(new[] { "cathode.mixing", "cathode.coating" }, n.Conditions.Keys);
            CollectionAssert.AreEquivalent(new[] { "binder_pct" }, n.Conditions["cathode.mixing"].Keys);
            Assert.AreEqual(4.15, r.Conditions["formation"]["cutoff_v"], "원본은 그대로");
            var ex = Assert.Throws<SimError>(() => engine.RunFull(Lfp().With("formation", "cutoff_v", 4.2)));
            Assert.AreEqual("out_of_range", ex.Code);
            ex = Assert.Throws<SimError>(() => engine.RunFull(new SimulateRequest { CathodeMaterial = "lco" }));
            Assert.AreEqual("unknown_input", ex.Code);
            var cut = engine.Steps(Levels.Advanced, "pouch", "lfp").Steps.First(s => s.Id == "formation").Inputs.First(i => i.Name == "cutoff_v");
            Assert.AreEqual(3.6, cut.DefaultValue());
        }

        [Test]
        public void UT30_Lfp_NeverHighConfidence()
        {
            var p = engine.Simulate(Lfp()).Performance;
            foreach (var k in Performance.Keys) Assert.AreNotEqual("high", p.Get(k).Confidence, k);
            Assert.IsTrue(p.Curves.All(c => c.Confidence != "high"));
            Assert.AreEqual(Consts.Cathode("lfp").PerfNote, p.CapacityAh.Note);
        }

        [Test]
        public void UT31_OldRequestWithoutMaterial_IsNmc811()
        {
            var old = JsonConvert.DeserializeObject<SimulateRequest>("{\"cell_type\":\"pouch\",\"conditions\":{}}");
            Assert.AreEqual("nmc811", old.CathodeMaterial);
            CollectionAssert.AreEqual(engine.RunFull(new SimulateRequest()).Flat, engine.RunFull(old).Flat);
        }

        [Test]
        public void ST18_PresetsByMaterialAndStacking()
        {
            foreach (var p in data.Presets)
            foreach (var cathode in Consts.Cathodes.Keys)
            foreach (var method in p.Request.CellType == "cylindrical" ? new[] { "winding", "winding_tabless" } : new[] { "lami_stack", "stack_fold", "azs" })
            {
                var r = p.RequestFor(cathode);
                r.StackingMethod = method;
                r.Conditions.Remove("lami_stack");
                r.Conditions.Remove("azs");
                r.Conditions.Remove("winding");
                var run = engine.RunFull(r);
                Assert.Greater(run.Perf.Performance.CapacityAh.Value, method == "winding" ? 2 : 5, $"{p.Id}/{cathode}/{method}");
                Assert.AreEqual(cathode, run.State.CathodeMaterial);
            }
        }

        [Test]
        public void Presets_AllRun()
        {
            Assert.IsNotEmpty(data.Presets);
            foreach (var p in data.Presets)
                Assert.Greater(engine.Simulate(p.Request).Performance.CapacityAh.Value, 0, p.Id);
        }

        // ── 21_cell_spec: 셀 스펙 → 설계 ──

        /// <summary>IT-162: 스펙 사례가 Python과 1% 이내로 같다 (용량·에너지·두께·층 수·범위·구성).</summary>
        [Test]
        public void SpecCases_MatchPython()
        {
            var golden = Golden();
            double tol = golden["tolerance_rel"].Value<double>();
            var cases = (JArray)golden["spec_cases"];
            Assert.GreaterOrEqual(cases.Count, 20);
            foreach (var c in cases)
            {
                var o = engine.Solver.Solve(c["spec"].ToObject<CellSpec>());
                var got = new Dictionary<string, double>(o.Result.Flat)
                {
                    ["solver.style"] = o.Style, ["solver.layers"] = o.Layers,
                    ["range.wh_l_min"] = o.Ranges.WhL[0], ["range.wh_l_max"] = o.Ranges.WhL[1],
                    ["range.wh_min"] = o.Ranges.Wh[0], ["range.wh_max"] = o.Ranges.Wh[1],
                };
                foreach (var kv in CellParts.Mass(o.Result.State)) got["mass." + kv.Key] = kv.Value;
                foreach (var kv in CellParts.Volume(o.Result.State)) got["volume." + kv.Key] = kv.Value;
                CollectionAssert.AreEqual(c["limits"].ToObject<List<string>>(), o.Limits, (string)c["name"]);
                foreach (var p in ((JObject)c["expected"]).Properties())
                {
                    double want = p.Value.Value<double>();
                    Assert.AreEqual(want, got[p.Name], Math.Max(Math.Abs(want) * tol, 0.01 * tol), $"{c["name"]} {p.Name}");
                }
            }
        }

        /// <summary>UT-160: 전압 범위를 좁히면 용량과 에너지가 늘지 않고, 기본 범위면 지금 결과와 같다.</summary>
        [Test]
        public void VoltageWindow_NeverGains([Values("nmc811", "lfp")] string cathode)
        {
            var lim = Consts.Spec.Voltage[cathode];
            Performance P(double up, double lo) => engine.RunFull(new SimulateRequest
            {
                CathodeMaterial = cathode, VoltageWindow = new VoltageWindowIn { UpperV = up, LowerV = lo },
            }).Perf.Performance;
            var plain = engine.RunFull(new SimulateRequest { CathodeMaterial = cathode }).Perf.Performance;
            var full = P(lim.UpperMax, lim.LowerMin);
            Assert.AreEqual(plain.EnergyWh.Value, full.EnergyWh.Value);
            Assert.IsNull(full.VoltageWindow);
            double lastUp = full.EnergyWh.Value, lastLo = lastUp;
            for (int i = 1; i <= 12; i++)
            {
                double u = P(lim.UpperMax + (lim.UpperMin - lim.UpperMax) * i / 12, lim.LowerMin).EnergyWh.Value;
                double l = P(lim.UpperMax, lim.LowerMin + (lim.LowerMax - lim.LowerMin) * i / 12).EnergyWh.Value;
                Assert.LessOrEqual(u, lastUp + 2e-3);
                Assert.LessOrEqual(l, lastLo + 2e-3);
                lastUp = u;
                lastLo = l;
            }
            Assert.Less(lastUp, full.EnergyWh.Value);
            Assert.Less(lastLo, full.EnergyWh.Value);
            Assert.Throws<SimError>(() => P(lim.UpperMax + 0.1, lim.LowerMin));
        }
    }
}
