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
            Assert.AreEqual(12, resp.Steps.Count);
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
            Assert.AreEqual(13, advanced.Steps.Count);
            Assert.Less(beginner.Steps.Sum(s => s.Inputs.Count), advanced.Steps.Sum(s => s.Inputs.Count));
        }

        [Test]
        public void Presets_AllRun()
        {
            Assert.IsNotEmpty(data.Presets);
            foreach (var p in data.Presets)
                Assert.Greater(engine.Simulate(p.Request).Performance.CapacityAh.Value, 0, p.Id);
        }
    }
}
