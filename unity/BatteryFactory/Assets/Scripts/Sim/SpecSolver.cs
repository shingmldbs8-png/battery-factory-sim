// SpecSolver: 셀 스펙(전압·에너지) → 셀 설계 (docs/design/21_cell_spec.md). Python sim/spec_solver.py 이식.
// 사용자는 전압 범위, 에너지밀도, 셀 에너지(원통형은 규격)만 정하고 전극 두께·공극률·층 수는 여기서 찾는다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;

namespace BatteryFactory.Sim
{
    public sealed class SpecSolution
    {
        public CellSpec Spec;
        public SimulateRequest Request;
        public RunResult Result;
        /// <summary>성향: −1 고출력형 세트 · 0 기본값 · 1 고에너지형 세트.</summary>
        public double Style;
        /// <summary>양극 층 수 (원통형은 0).</summary>
        public int Layers;
        public DesignRanges Ranges;
        public List<string> Limits = new List<string>();
    }

    public sealed class SpecSolver
    {
        const int BisectSteps = 24, MaxLayerRounds = 6;
        /// <summary>성향이 아니라 셀 에너지·규격으로 정하는 입력.</summary>
        static readonly HashSet<string> SkipInputs = new HashSet<string> { "n_layers", "can_size" };

        readonly SimEngine engine;
        readonly Dictionary<string, List<StyleRow>> rowCache = new Dictionary<string, List<StyleRow>>();

        public SpecSolver(SimEngine engine) => this.engine = engine;

        public struct StyleRow
        {
            public string Step, Input;
            public double Power, Base, Energy;
            public double At(double s) => s < 0 ? Base + (Base - Power) * s : Base + (Energy - Base) * s;
        }

        /// <summary>성향에 따라 바뀌는 설계값 (고출력형·고에너지형 세트에 적힌 입력만).</summary>
        public List<StyleRow> StyleRows(string cellType, string method, string cathode)
        {
            string key = $"{cellType}/{method}/{cathode}";
            if (rowCache.TryGetValue(key, out var rows)) return rows;
            string prefix = cellType == "cylindrical" ? "cyl_" : "";
            var power = PresetConditions(prefix + "high_power", cathode);
            var energy = PresetConditions(prefix + "high_energy", cathode);
            rows = new List<StyleRow>();
            foreach (var id in engine.Data.Chains[cellType][method])
            foreach (var spec in engine.Data.FindStep(cellType, id, cathode).Inputs)
            {
                if (SkipInputs.Contains(spec.Name)) continue;
                double? a = Value(power, id, spec.Name), b = Value(energy, id, spec.Name);
                if (a == null && b == null) continue;
                double d = Convert.ToDouble(spec.DefaultValue(), CultureInfo.InvariantCulture);
                rows.Add(new StyleRow { Step = id, Input = spec.Name, Power = a ?? d, Base = d, Energy = b ?? d });
            }
            return rowCache[key] = rows;
        }

        Dictionary<string, Dictionary<string, object>> PresetConditions(string id, string cathode)
        {
            var p = engine.Data.Presets.FirstOrDefault(x => x.Id == id);
            if (p == null) throw new SimError("data_load_failed", $"추천 세트 '{id}'이(가) 없습니다");
            return p.RequestFor(cathode).Conditions;
        }

        static double? Value(Dictionary<string, Dictionary<string, object>> c, string step, string input) =>
            c.TryGetValue(step, out var d) && d != null && d.TryGetValue(input, out var v) && v != null
                ? Convert.ToDouble(v is Newtonsoft.Json.Linq.JValue j ? j.Value : v, CultureInfo.InvariantCulture)
                : (double?)null;

        /// <summary>빈 값을 그 재료의 기본값으로 채우고 이름을 검사한다.</summary>
        public CellSpec Fill(CellSpec s)
        {
            string type = s.CellType ?? "pouch";
            if (!engine.Data.Chains.TryGetValue(type, out var methods))
                throw new SimError("not_implemented", $"'{type}' 형식은 아직 준비 중입니다", "cell_type", engine.Data.Chains.Keys.ToList());
            string method = s.StackingMethod ?? methods.Keys.First();
            if (!methods.ContainsKey(method))
                throw new SimError("unknown_step", $"적층 방식 '{method}'을(를) 모릅니다", "stacking_method", methods.Keys.ToList());
            string cathode = s.CathodeMaterial ?? Consts.DefaultCathode;
            Consts.Cathode(cathode);
            var lim = Consts.Spec.Voltage[cathode];
            return new CellSpec
            {
                CellType = type, Level = s.Level ?? Levels.Beginner, StackingMethod = method, CathodeMaterial = cathode,
                CanSize = type == "cylindrical" ? s.CanSize : null,
                UpperV = s.UpperV ?? lim.UpperMax, LowerV = s.LowerV ?? lim.LowerMin, TargetWhL = s.TargetWhL, TargetWh = s.TargetWh,
            };
        }

        /// <summary>성향과 층 수 → 공정 조건이 채워진 요청.</summary>
        public SimulateRequest BuildRequest(CellSpec sp, double style, int layers)
        {
            var req = new SimulateRequest
            {
                CellType = sp.CellType, Level = sp.Level, StackingMethod = sp.StackingMethod, CathodeMaterial = sp.CathodeMaterial,
                VoltageWindow = new VoltageWindowIn { UpperV = sp.UpperV, LowerV = sp.LowerV },
            };
            void Set(string step, string input, object v)
            {
                if (!req.Conditions.TryGetValue(step, out var d)) req.Conditions[step] = d = new Dictionary<string, object>();
                d[input] = v;
            }
            foreach (var r in StyleRows(sp.CellType, sp.StackingMethod, sp.CathodeMaterial)) Set(r.Step, r.Input, SimMath.Round(r.At(style), 6));
            if (sp.CellType == "pouch") Set(sp.StackingMethod, "n_layers", layers);
            else if (sp.CanSize != null) Set(sp.StackingMethod, "can_size", sp.CanSize);
            return req;
        }

        public SpecSolution Solve(CellSpec spec)
        {
            var sp = Fill(spec);
            bool pouch = sp.CellType == "pouch";
            (double whl, double wh) Run(double style, int n)
            {
                var p = engine.RunFull(BuildRequest(sp, style, n)).Perf.Performance;
                return (p.WhPerL.Value, p.EnergyWh.Value);
            }
            double FindStyle(int n)
            {
                if (sp.TargetWhL == null) return 0.0;
                double target = sp.TargetWhL.Value;
                if (Run(-1.0, n).whl >= target) return -1.0;
                if (Run(1.0, n).whl <= target) return 1.0;
                double lo = -1.0, hi = 1.0;
                for (int i = 0; i < BisectSteps; i++)
                {
                    double mid = (lo + hi) / 2.0;
                    if (Run(mid, n).whl < target) lo = mid;
                    else hi = mid;
                }
                return (lo + hi) / 2.0;
            }

            int min = Consts.Spec.LayersMin, max = Consts.Spec.LayersMax, layers = Consts.Spec.LayersDefault;
            double s = FindStyle(layers);
            if (pouch && sp.TargetWh != null)
                for (int i = 0; i < MaxLayerRounds; i++)
                {
                    double per = Run(s, layers).wh / layers;
                    int want = (int)Math.Max(min, Math.Min(max, Math.Round(sp.TargetWh.Value / per, MidpointRounding.ToEven)));
                    if (want == layers) break;
                    layers = want;
                    s = FindStyle(layers);
                }

            var req = BuildRequest(sp, s, layers);
            var r = engine.RunFull(req);
            double whl = r.Perf.Performance.WhPerL.Value, wh = r.Perf.Performance.EnergyWh.Value;
            var dLo = Run(-1.0, layers);
            var dHi = Run(1.0, layers);
            var o = new SpecSolution
            {
                Spec = sp, Request = req, Result = r, Style = s, Layers = pouch ? layers : 0,
                Ranges = new DesignRanges
                {
                    WhL = new[] { dLo.whl, dHi.whl },
                    Wh = pouch ? new[] { wh / layers * min, wh / layers * max } : new[] { dLo.wh, dHi.wh },
                },
            };
            if (sp.TargetWhL != null)
            {
                if (sp.TargetWhL > dHi.whl * 1.005) o.Limits.Add("density_max");
                else if (sp.TargetWhL < dLo.whl * 0.995) o.Limits.Add("density_min");
            }
            if (pouch && sp.TargetWh != null)
            {
                double half = 0.5 * wh / layers;
                if (sp.TargetWh > wh + half && layers == max) o.Limits.Add("energy_max");
                else if (sp.TargetWh < wh - half && layers == min) o.Limits.Add("energy_min");
            }
            return o;
        }

        public DesignResponse Design(CellSpec spec)
        {
            var sw = Stopwatch.StartNew();
            var o = Solve(spec);
            return new DesignResponse
            {
                Spec = o.Spec, Request = o.Request, Style = SimMath.Round(o.Style, 6), Layers = o.Layers > 0 ? o.Layers : (int?)null,
                Ranges = o.Ranges, Limits = o.Limits,
                Breakdown = new Breakdown { MassG = CellParts.Mass(o.Result.State), VolumeCm3 = CellParts.Volume(o.Result.State) },
                Response = engine.ToResponse(o.Result, sw),
            };
        }
    }

    /// <summary>셀 무게와 부피의 구성 (Python chain.py mass_breakdown · volume_breakdown).</summary>
    public static class CellParts
    {
        public static readonly string[] Keys = { "cathode_coat", "anode_coat", "foils", "separator", "electrolyte", "case" };
        const double Um = 1e-4; // cm

        struct Geometry
        {
            public double AreaC, AreaA, AreaS;
            public double Nc, Na, Ns;
        }

        static Geometry Of(CellState state)
        {
            var s = state.Assembly;
            var g = new Geometry
            {
                AreaC = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0,
                AreaA = s["anode_width_mm"] * s["anode_height_mm"] / 100.0,
            };
            if (state.IsCylinder)
            {
                g.Nc = g.Na = 1; // 전극은 양면 띠 한 장씩
                g.AreaS = s["anode_width_mm"] * s["separator_height_mm"] / 100.0;
                g.Ns = 2;
            }
            else
            {
                g.Nc = s["n_layers"];
                g.Na = g.Nc + 1;
                g.AreaS = g.AreaA;
                g.Ns = 2 * g.Nc + 2;
            }
            return g;
        }

        /// <summary>무게 [g]. 합이 셀 무게다. case는 외장(파우치·탭, 원통형은 캔·캡·집전판).</summary>
        public static Dictionary<string, double> Mass(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var s = state.Assembly;
            var cell = Consts.Cell;
            var g = Of(state);
            double shell;
            if (state.IsCylinder)
            {
                var can = Consts.Can(state.CanSize);
                double ro = can.DiameterMm / 2.0, ri = ro - can.WallMm;
                double metal = Math.PI * (ro * ro - ri * ri) * can.HeightMm + Math.PI * ro * ro * can.BaseMm; // mm³
                double discs = Math.PI * Math.Pow(s["roll_diameter_mm"] / 2.0, 2) * can.DiscMm * (cell["al_density"] + cell["cu_density"]) / 1000.0;
                shell = metal * Consts.Cylinder["can_density"] / 1000.0 + can.CapG + discs;
            }
            else
                shell = cell["tab_mass_g_per_cm2_sheet"] * g.AreaC
                        + 2 * (s["cell_width_mm"] * s["cell_length_mm"] / 100.0) * cell["pouch_foil_mm"] / 10.0 * cell["pouch_density"];
            return new Dictionary<string, double>
            {
                ["cathode_coat"] = c["loading_mg_cm2"] * g.AreaC * 2 * g.Nc / 1000.0,
                ["anode_coat"] = a["loading_mg_cm2"] * g.AreaA * 2 * g.Na / 1000.0,
                ["foils"] = cell["al_foil_um"] * Um * cell["al_density"] * g.AreaC * g.Nc + cell["cu_foil_um"] * Um * cell["cu_density"] * g.AreaA * g.Na,
                ["separator"] = cell["separator_um"] * Um * (1 - cell["separator_porosity"]) * cell["separator_density"] * g.AreaS * g.Ns,
                ["electrolyte"] = state.Activation["electrolyte_g"],
                ["case"] = shell,
            };
        }

        /// <summary>외형 부피 [cm³]. case는 외장과 빈 공간. 전해액은 구멍 안에 있어 따로 세지 않는다.</summary>
        public static Dictionary<string, double> Volume(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var cell = Consts.Cell;
            var g = Of(state);
            var o = new Dictionary<string, double>
            {
                ["cathode_coat"] = c["thickness_um"] * Um * g.AreaC * 2 * g.Nc,
                ["anode_coat"] = a["thickness_um"] * Um * g.AreaA * 2 * g.Na,
                ["foils"] = cell["al_foil_um"] * Um * g.AreaC * g.Nc + cell["cu_foil_um"] * Um * g.AreaA * g.Na,
                ["separator"] = cell["separator_um"] * Um * g.AreaS * g.Ns,
            };
            o["case"] = state.Assembly["cell_volume_cm3"] - o.Values.Sum();
            return o;
        }
    }
}
