// 엔진 진입점: Simulate / Preview / Compare / Steps. Python sim/engine.py 이식 (계산표 모드).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace BatteryFactory.Sim
{
    /// <summary>요청 하나를 돌린 내부 결과 묶음.</summary>
    public sealed class RunResult
    {
        public ProcessChainCs Chain;
        public CellState State;
        public CellDesign Design;
        public PerfResult Perf;
        public Dictionary<string, double> Flat;
    }

    public sealed class SimEngine
    {
        public const string ApiVersion = "0.4";
        const double FlatEpsRel = 0.002; // 0.2% 미만 변화는 → (변화 없음)
        const double RiskEps = 0.002;
        static readonly string[] SDesign = { "korthauer2018", "lain2019" };

        public static readonly string[] CompareKeys =
        {
            "perf.capacity_ah", "perf.energy_wh", "perf.mean_voltage_v", "perf.wh_per_kg", "perf.wh_per_l", "perf.ice_pct",
            "perf.retention_2c_pct", "perf.dcir_mohm", "perf.cycle_life_80", "design.cell_mass_g",
            "design.cell_volume_cm3", "design.cell_thickness_mm", "design.np_ratio", "design.pos_porosity",
            "design.neg_porosity",
        };

        public readonly SimDataSet Data;
        readonly Dictionary<string, PerfTableInterpolator> interps = new Dictionary<string, PerfTableInterpolator>();
        readonly SpecSolver solver;
        int runCounter;

        public SimEngine(SimDataSet data)
        {
            Data = data;
            if (data.Table == null) throw new SimError("data_load_failed", "계산표가 없습니다");
            foreach (var kv in data.Tables) interps[kv.Key] = new PerfTableInterpolator(kv.Value);
            solver = new SpecSolver(this);
        }

        public SpecSolver Solver => solver;

        /// <summary>셀 스펙(전압·에너지)에 맞는 설계를 찾는다 (21_cell_spec).</summary>
        public DesignResponse Design(CellSpec spec) => solver.Design(spec);

        PerfTableInterpolator InterpFor(string cathode) => interps.TryGetValue(cathode, out var i)
            ? i
            : throw new SimError("data_load_failed", $"{Consts.Cathode(cathode).Label} 계산표가 없습니다", "cathode_material");

        public static Dictionary<string, Metric> DesignMetrics(CellDesign d)
        {
            var o = new Dictionary<string, Metric>();
            foreach (var (key, unit) in CellDesign.Keys)
                o[key] = new Metric(SimMath.Round(d.ValueOf(key), 4), unit, "medium", SDesign);
            return o;
        }

        public RunResult RunFull(SimulateRequest req)
        {
            var chain = new ProcessChainCs(Data, req.CellType, req.StackingMethod, req.CathodeMaterial);
            var state = chain.Run(req.Conditions);
            var design = ProcessChainCs.ToDesign(state);
            var perf = PerformanceModel.Evaluate(design, state, InterpFor(design.CathodeMaterial), req.VoltageWindow);
            foreach (var step in chain.Steps)
                if (step is GradingStep g) g.Finish(state, design, perf.Performance.CapacityAh);
            var flat = ProcessChainCs.FlattenState(state);
            foreach (var k in Performance.Keys) flat[$"perf.{k}"] = perf.Performance.Get(k).Value;
            foreach (var kv in DesignMetrics(design)) flat[$"design.{kv.Key}"] = kv.Value.Value;
            return new RunResult { Chain = chain, State = state, Design = design, Perf = perf, Flat = flat };
        }

        public SimulateResponse Simulate(SimulateRequest req)
        {
            var sw = Stopwatch.StartNew();
            return ToResponse(RunFull(req), sw);
        }

        internal SimulateResponse ToResponse(RunResult r, Stopwatch sw)
        {
            var resp = new SimulateResponse
            {
                RunId = $"r_{DateTime.Now:yyyyMMdd}_{++runCounter:0000}",
                Mode = "table",
                Performance = r.Perf.Performance,
                Design = DesignMetrics(r.Design),
                Risks = r.State.MergedRisks(),
            };
            foreach (var step in r.Chain.Steps)
            {
                r.State.StepRisks.TryGetValue(step.Id, out var risks);
                resp.Steps.Add(new StepResult
                {
                    StepId = step.Id, Name = step.Name, Outputs = r.State.Outputs[step.Id],
                    Risks = risks ?? new List<Risk>(),
                });
            }
            resp.Warnings.AddRange(r.State.Warnings);
            resp.Warnings.AddRange(r.Perf.Warnings);
            resp.ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2);
            return resp;
        }

        static Dictionary<string, string> MetricConfidences(RunResult r)
        {
            var conf = new Dictionary<string, string>();
            foreach (var kv in r.State.Outputs)
            foreach (var m in kv.Value)
                conf[$"{kv.Key}.{m.Key}"] = m.Value.Confidence;
            foreach (var k in Performance.Keys) conf[$"perf.{k}"] = r.Perf.Performance.Get(k).Confidence;
            foreach (var (key, _) in CellDesign.Keys) conf[$"design.{key}"] = "medium";
            return conf;
        }

        public static (string dir, double mag) DirectionOf(double b, double n, string key)
        {
            double delta = n - b;
            if (key.StartsWith("risk."))
            {
                double mag = Math.Abs(delta);
                return (mag < RiskEps ? "flat" : delta > 0 ? "up" : "down", mag);
            }
            double rel = Math.Abs(delta) / Math.Max(Math.Abs(b), 1e-9);
            return (rel < FlatEpsRel ? "flat" : delta > 0 ? "up" : "down", rel);
        }

        /// <summary>조건 하나를 바꿨을 때 영향받는 지표의 방향과 크기 순위.</summary>
        public PreviewResponse Preview(PreviewRequest req, int top = 12)
        {
            var sw = Stopwatch.StartNew();
            var change = req.Change;
            var a = RunFull(req.Base);
            bool materialChange = change.Step == "cell" && change.Input == "cathode_material";
            var b = RunFull(materialChange
                ? req.Base.WithMaterial(Convert.ToString(change.Value))
                : req.Base.With(change.Step, change.Input, change.Value));
            var conf = MetricConfidences(b);
            var reasons = new Dictionary<string, string>();
            if (materialChange)
                foreach (var t in Consts.Cathode(b.State.CathodeMaterial).SwitchTrends)
                    reasons[t.Metric] = t.Reason;
            foreach (var step in b.Chain.Steps)
                if (step.Id == change.Step)
                    foreach (var t in step.Spec.Trends)
                        if (t.Input == change.Input)
                            reasons[t.Metric] = t.Reason;

            var effects = new List<PreviewEffect>();
            foreach (var kv in a.Flat)
            {
                if (kv.Key.StartsWith("grading.")) continue; // 용량·저항·리스크를 다시 정리한 값이라 중복
                double v1 = b.Flat.TryGetValue(kv.Key, out var x) ? x : kv.Value;
                var (d, mag) = DirectionOf(kv.Value, v1, kv.Key);
                if (d == "flat") continue;
                effects.Add(new PreviewEffect
                {
                    Metric = kv.Key, Label = SimLabels.Metric(kv.Key), Direction = d, Magnitude = mag,
                    Base = SimMath.Round(kv.Value, 6), Value = SimMath.Round(v1, 6),
                    Reason = reasons.TryGetValue(kv.Key, out var rs) ? rs : "앞 공정 변화가 이어져 생긴 연쇄 영향",
                    Confidence = conf.TryGetValue(kv.Key, out var c) ? c : "trend",
                });
            }
            // 방향표에 있는 지표를 먼저, 그다음 변화 크기 순
            effects = effects.OrderBy(e => reasons.ContainsKey(e.Metric) ? 0 : 1).ThenBy(e => -e.Magnitude).Take(top).ToList();
            double maxMag = effects.Count > 0 ? effects.Max(e => e.Magnitude) : 1.0;
            if (maxMag == 0) maxMag = 1.0;
            for (int i = 0; i < effects.Count; i++)
            {
                effects[i].Rank = i + 1;
                effects[i].Magnitude = SimMath.Round(Math.Min(1.0, effects[i].Magnitude / maxMag), 4);
            }
            return new PreviewResponse { Effects = effects, ElapsedMs = Math.Round(sw.Elapsed.TotalMilliseconds, 2) };
        }

        public CompareResponse Compare(SimulateRequest aReq, SimulateRequest bReq, List<string> labels = null)
        {
            var sw = Stopwatch.StartNew();
            var ra = RunFull(aReq);
            var rb = RunFull(bReq);
            var resp = new CompareResponse
            {
                Labels = labels ?? new List<string> { "A", "B" }, A = ToResponse(ra, sw), B = ToResponse(rb, sw),
            };
            var conf = MetricConfidences(rb);
            var riskKeys = ra.Flat.Keys.Concat(rb.Flat.Keys).Where(k => k.StartsWith("risk.")).Distinct()
                .OrderBy(k => k, StringComparer.Ordinal);
            var units = new Dictionary<string, string>();
            foreach (var k in Performance.Keys) units[$"perf.{k}"] = resp.A.Performance.Get(k).Unit;
            foreach (var kv in resp.A.Design) units[$"design.{kv.Key}"] = kv.Value.Unit;
            foreach (var key in CompareKeys.Concat(riskKeys))
            {
                double va = ra.Flat.TryGetValue(key, out var x) ? x : 0.0;
                double vb = rb.Flat.TryGetValue(key, out var y) ? y : 0.0;
                resp.Diff.Add(new DiffRow
                {
                    Metric = key, Label = SimLabels.Metric(key), Unit = units.TryGetValue(key, out var u) ? u : "",
                    A = SimMath.Round(va, 6), B = SimMath.Round(vb, 6), Delta = SimMath.Round(vb - va, 6),
                    DeltaPct = Math.Abs(va) > 1e-12 ? SimMath.Round((vb - va) / Math.Abs(va) * 100.0, 3) : (double?)null,
                    Direction = DirectionOf(va, vb, key).dir, Confidence = conf.TryGetValue(key, out var c) ? c : "trend",
                });
            }
            if (ra.State.CathodeMaterial != rb.State.CathodeMaterial)
                resp.ChangedInputs.Add(new ChangedInput
                {
                    Step = "cell", Input = "cathode_material", A = ra.State.CathodeMaterial, B = rb.State.CathodeMaterial,
                });
            var pa = ra.State.Params;
            var pb = rb.State.Params;
            foreach (var sid in pa.Keys.Union(pb.Keys).OrderBy(k => k, StringComparer.Ordinal))
            {
                pa.TryGetValue(sid, out var da);
                pb.TryGetValue(sid, out var db);
                da = da ?? new Dictionary<string, object>();
                db = db ?? new Dictionary<string, object>();
                foreach (var name in da.Keys.Union(db.Keys).OrderBy(k => k, StringComparer.Ordinal))
                {
                    da.TryGetValue(name, out var xa);
                    db.TryGetValue(name, out var xb);
                    if (!Equals(xa, xb)) resp.ChangedInputs.Add(new ChangedInput { Step = sid, Input = name, A = xa, B = xb });
                }
            }
            return resp;
        }

        /// <summary>난이도에 노출되는 입력만 남긴 공정 목록 (적층 방식 둘 다 포함).</summary>
        public StepsResponse Steps(string level, string cellType, string cathode = Consts.DefaultCathode)
        {
            var specs = Data.StepsFor(cellType ?? "pouch", cathode ?? Consts.DefaultCathode);
            if (specs == null)
                throw new SimError("not_implemented", $"'{cellType}' 형식은 아직 준비 중입니다", "cell_type", Data.Steps.Keys.ToList());
            var resp = new StepsResponse();
            foreach (var s in specs)
                resp.Steps.Add(new StepInfo
                {
                    Id = s.Id, Module = s.Module, Polarity = s.Polarity, Name = s.Name, Stage = s.Stage,
                    Inputs = s.Inputs.Where(i => i.Levels.Contains(level)).ToList(), Trends = s.Trends,
                    Explain = s.Explain.TryGetValue(level, out var e) ? e : "",
                });
            return resp;
        }
    }
}
