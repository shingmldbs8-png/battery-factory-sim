// ProcessChainCs: 공정 조건 → 공정별 결과 + CellDesign. Python sim/core/chain.py 이식.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace BatteryFactory.Sim
{
    public sealed class ProcessChainCs
    {
        public readonly string CellType;
        public readonly string StackingMethod;
        public readonly string CathodeMaterial;
        public readonly List<ProcessStepCs> Steps = new List<ProcessStepCs>();
        readonly HashSet<string> knownIds = new HashSet<string>();

        public ProcessChainCs(SimDataSet data, string cellType = "pouch", string stackingMethod = null,
            string cathodeMaterial = Consts.DefaultCathode)
        {
            CathodeMaterial = cathodeMaterial ?? Consts.DefaultCathode;
            Consts.Cathode(CathodeMaterial); // 모르는 재료면 여기서 오류
            cellType = cellType ?? "pouch";
            if (!data.Chains.TryGetValue(cellType, out var methods))
                throw new SimError("not_implemented", $"'{cellType}' 형식은 아직 준비 중입니다", "cell_type",
                    data.Chains.Keys.ToList());
            stackingMethod = stackingMethod ?? methods.Keys.First(); // 형식의 첫 방식이 기본값
            if (!methods.TryGetValue(stackingMethod, out var ids))
                throw new SimError("unknown_step", $"적층 방식 '{stackingMethod}'을(를) 모릅니다", "stacking_method",
                    methods.Keys.ToList());
            CellType = cellType;
            StackingMethod = stackingMethod;
            foreach (var id in ids)
            {
                var spec = data.FindStep(cellType, id, CathodeMaterial);
                var step = ProcessStepCs.Create(spec.Module, spec.Id, spec.Polarity);
                step.Spec = spec;
                Steps.Add(step);
            }
            foreach (var chain in methods.Values)
            foreach (var id in chain)
                knownIds.Add(id);
        }

        // ---------- 검증 ----------

        /// <summary>기본값을 채우고 하드 한계를 검사한다. 추천 범위 밖은 경고로 돌려준다.</summary>
        public Dictionary<string, Dictionary<string, object>> Resolve(
            Dictionary<string, Dictionary<string, object>> conditions, List<string> warnings)
        {
            conditions = conditions ?? new Dictionary<string, Dictionary<string, object>>();
            foreach (var sid in conditions.Keys)
                if (!knownIds.Contains(sid))
                    throw new SimError("unknown_step", $"공정 '{sid}'을(를) 모릅니다", sid, knownIds.OrderBy(x => x, StringComparer.Ordinal).ToList());

            var resolved = new Dictionary<string, Dictionary<string, object>>();
            foreach (var step in Steps)
            {
                conditions.TryGetValue(step.Id, out var given);
                given = given ?? new Dictionary<string, object>();
                var specs = step.Spec.Inputs.ToDictionary(s => s.Name);
                foreach (var key in given.Keys)
                    if (!specs.ContainsKey(key))
                        throw new SimError("unknown_input", $"{step.Name}에 '{key}' 조건이 없습니다", $"{step.Id}.{key}",
                            specs.Keys.OrderBy(x => x, StringComparer.Ordinal).ToList());

                var p = new Dictionary<string, object>();
                foreach (var spec in step.Spec.Inputs)
                {
                    given.TryGetValue(spec.Name, out var v);
                    v = Unwrap(v);
                    if (v == null)
                    {
                        p[spec.Name] = spec.DefaultValue();
                        continue;
                    }
                    string field = $"{step.Id}.{spec.Name}";
                    if (spec.Kind == "choice")
                    {
                        var sv = Convert.ToString(v, CultureInfo.InvariantCulture);
                        if (!spec.Choices.Contains(sv))
                            throw new SimError("out_of_range", $"{spec.Label}은(는) [{string.Join(", ", spec.Choices)}] 중 하나여야 합니다",
                                field, spec.Choices);
                        p[spec.Name] = sv;
                        continue;
                    }
                    double num;
                    try
                    {
                        num = Convert.ToDouble(v, CultureInfo.InvariantCulture);
                    }
                    catch (Exception)
                    {
                        throw new SimError("out_of_range", $"{spec.Label}은(는) 숫자여야 합니다", field, new[] { spec.Min, spec.Max });
                    }
                    if (num < spec.Min || num > spec.Max)
                        throw new SimError("out_of_range", $"{spec.Label}이(가) 허용 범위 밖입니다", field, new[] { spec.Min, spec.Max });
                    if (spec.Kind == "int") num = Math.Round(num, MidpointRounding.ToEven);
                    p[spec.Name] = num;
                    if (spec.RecMin.HasValue && !(spec.RecMin.Value <= num && num <= spec.RecMax.Value))
                        warnings.Add($"{step.Name} {spec.Label}이(가) 추천 범위({Fmt(spec.RecMin.Value)}~{Fmt(spec.RecMax.Value)} {spec.Unit}) 밖입니다");
                }
                resolved[step.Id] = p;
            }
            return resolved;
        }

        static string Fmt(double x) => x.ToString("0.0###", CultureInfo.InvariantCulture);

        /// <summary>JSON 파서가 넘긴 JValue 등을 기본 값으로 푼다.</summary>
        static object Unwrap(object v)
        {
            if (v is Newtonsoft.Json.Linq.JValue jv) return jv.Value;
            return v;
        }

        // ---------- 실행 ----------

        public CellState Run(Dictionary<string, Dictionary<string, object>> conditions)
        {
            var state = new CellState { CellType = CellType, StackingMethod = StackingMethod, CathodeMaterial = CathodeMaterial };
            var resolved = Resolve(conditions, state.Warnings);
            foreach (var step in Steps) step.Run(state, resolved[step.Id]);
            state.StepRisks["cell"] = CellRisks(state, ToDesign(state));
            return state;
        }

        public static CellDesign ToDesign(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var s = state.Assembly;
            var act = state.Activation;
            double posEpsAct = (1 - c["porosity"]) * c["active_share"];
            double negEpsAct = (1 - a["porosity"]) * a["active_share"];
            double np = Electrochem.QNegTotalAhM2(a["thickness_um"], negEpsAct) /
                        Electrochem.QPosWindowAhM2(c["thickness_um"], posEpsAct, state.CathodeMaterial);
            return new CellDesign
            {
                PosThicknessUm = c["thickness_um"], PosPorosity = c["porosity"], PosActiveShare = c["active_share"],
                PosRadiusUm = c["radius_um"], NegThicknessUm = a["thickness_um"], NegPorosity = a["porosity"],
                NegActiveShare = a["active_share"], NegRadiusUm = a["radius_um"], NpRatio = np,
                SheetWidthMm = s["sheet_width_mm"], SheetHeightMm = s["sheet_height_mm"], NLayers = (int)s["n_layers"],
                IceScale = act["ice_scale"], CellMassG = CellMassG(state), CellVolumeCm3 = s["cell_volume_cm3"],
                CellThicknessMm = s["cell_thickness_mm"], ElectrolyteG = act["electrolyte_g"],
                CathodeMaterial = state.CathodeMaterial,
            };
        }

        /// <summary>셀 무게 [g] = 코팅 + 집전체 + 분리막 + 전해액 + 탭 + 파우치.</summary>
        public static double CellMassG(CellState state)
        {
            if (state.IsCylinder) return CylinderMass.Grams(state);
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var s = state.Assembly;
            var cell = Consts.Cell;
            double n = s["n_layers"];
            double areaC = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0;
            double areaA = s["anode_width_mm"] * s["anode_height_mm"] / 100.0;
            const double um = 1e-4;
            double coat = (c["loading_mg_cm2"] * areaC * 2 * n + a["loading_mg_cm2"] * areaA * 2 * (n + 1)) / 1000.0;
            double foils = cell["al_foil_um"] * um * cell["al_density"] * areaC * n
                           + cell["cu_foil_um"] * um * cell["cu_density"] * areaA * (n + 1);
            double sep = cell["separator_um"] * um * (1 - cell["separator_porosity"]) * cell["separator_density"] * areaA * (2 * n + 2);
            double tabs = cell["tab_mass_g_per_cm2_sheet"] * areaC;
            double pouchArea = s["cell_width_mm"] * s["cell_length_mm"] / 100.0;
            double pouch = 2 * pouchArea * cell["pouch_foil_mm"] / 10.0 * cell["pouch_density"];
            return coat + foils + sep + state.Activation["electrolyte_g"] + tabs + pouch;
        }

        /// <summary>셀 전체 설계로 판단하는 리스크: 리튬 석출 (N/P, 음극 공극률, 오버행).</summary>
        public static List<Risk> CellRisks(CellState state, CellDesign d)
        {
            double pNp = SimMath.Sigmoid((1.02 - d.NpRatio) / 0.025);
            double pPor = SimMath.Sigmoid((0.24 - d.NegPorosity) / 0.02);
            double pOh = CellState.Get(state.Assembly, "plating_overhang", 0.0);
            double score = 1.0 - (1.0 - pNp) * (1.0 - pPor) * (1.0 - pOh);
            var causes = new List<string>();
            if (pNp > 0.2) causes.Add("N/P 비 부족");
            if (pPor > 0.2) causes.Add("음극 공극률 낮음");
            if (pOh > 0.2) causes.Add("오버행 마진 부족");
            var cause = causes.Count > 0 ? string.Join(", ", causes) : "N/P·음극 공극률·오버행 종합";
            return new List<Risk> { new Risk("lithium_plating", score, cause, new[] { "korthauer2018", "singh2015" }) };
        }

        /// <summary>공정 출력과 리스크를 평탄화: 'cathode.rs.porosity', 'risk.short_circuit'.</summary>
        public static Dictionary<string, double> FlattenState(CellState state)
        {
            var flat = new Dictionary<string, double>();
            foreach (var kv in state.Outputs)
            foreach (var m in kv.Value)
                flat[$"{kv.Key}.{m.Key}"] = m.Value.Value;
            foreach (var r in state.MergedRisks()) flat[$"risk.{r.Id}"] = r.Score;
            return flat;
        }
    }
}
