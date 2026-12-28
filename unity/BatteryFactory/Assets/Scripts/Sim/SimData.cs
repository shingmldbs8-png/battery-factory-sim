// 내장 데이터 묶음: steps.json(입력 사양·방향표·상수·라벨), presets.json, 성능 계산표.
// 파일은 Python이 만들고 sync_unity_data가 Resources/SimData로 복사한다 (직접 수정 금지).
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BatteryFactory.Sim
{
    public sealed class ChenConst
    {
        [JsonProperty("cmax_p")] public double CmaxP;
        [JsonProperty("cmax_n")] public double CmaxN;
        [JsonProperty("x100")] public double X100;
        [JsonProperty("x0")] public double X0;
        [JsonProperty("y100")] public double Y100;
        [JsonProperty("y0")] public double Y0;
        [JsonProperty("pos_thickness_m")] public double PosThicknessM;
        [JsonProperty("neg_thickness_m")] public double NegThicknessM;
        [JsonProperty("pos_eps_act")] public double PosEpsAct;
        [JsonProperty("neg_eps_act")] public double NegEpsAct;
        [JsonProperty("pos_radius_m")] public double PosRadiusM;
        [JsonProperty("neg_radius_m")] public double NegRadiusM;
    }

    public sealed class MaterialConst
    {
        [JsonProperty("active_density")] public double ActiveDensity;
        [JsonProperty("conductive_density")] public double ConductiveDensity;
        [JsonProperty("binder_density")] public double BinderDensity;
        [JsonProperty("coat_porosity_dry")] public double CoatPorosityDry;
        [JsonProperty("min_porosity")] public double MinPorosity;
        [JsonProperty("press_gamma_n_mm")] public double PressGammaNmm;
    }

    /// <summary>양극재 묶음 (steps.json constants.cathodes, docs/design/09_cathode_material.md).</summary>
    public sealed class CathodeConst
    {
        [JsonProperty("label")] public string Label;
        [JsonProperty("summary")] public string Summary;
        [JsonProperty("active_density")] public double ActiveDensity;
        [JsonProperty("min_porosity")] public double MinPorosity;
        [JsonProperty("cmax_p")] public double CmaxP;
        [JsonProperty("x100")] public double X100;
        [JsonProperty("x0")] public double X0;
        [JsonProperty("upper_cutoff_v")] public double UpperCutoffV;
        [JsonProperty("life_k_factor")] public double LifeKFactor;
        [JsonProperty("table")] public string Table;
        [JsonProperty("confidence_cap")] public string ConfidenceCap;
        [JsonProperty("perf_note")] public string PerfNote;
        [JsonProperty("perf_sources")] public string[] PerfSources;
        [JsonProperty("life_sources")] public string[] LifeSources;
        /// <summary>재료마다 범위·기본값이 다른 입력: 공정 id → 입력 이름 → 바꿀 항목.</summary>
        [JsonProperty("input_overrides")] public Dictionary<string, Dictionary<string, JObject>> InputOverrides;
        /// <summary>다른 재료에서 이 재료로 바꿨을 때의 방향표.</summary>
        [JsonProperty("switch_trends")] public List<TrendRow> SwitchTrends;
    }

    /// <summary>원통형 캔 규격 하나 (steps.json constants.can_sizes).</summary>
    public sealed class CanConst
    {
        [JsonProperty("diameter_mm")] public double DiameterMm;
        [JsonProperty("height_mm")] public double HeightMm;
        [JsonProperty("wall_mm")] public double WallMm;
        [JsonProperty("base_mm")] public double BaseMm;
        [JsonProperty("height_loss_mm")] public double HeightLossMm;
        [JsonProperty("gap_mm")] public double GapMm;
        [JsonProperty("cap_g")] public double CapG;
        [JsonProperty("disc_mm")] public double DiscMm;
        [JsonProperty("tabless")] public bool Tabless;

        /// <summary>젤리롤 평균 바깥지름.</summary>
        public double RollDiameterMm => DiameterMm - 2 * WallMm - 2 * GapMm;
    }

    /// <summary>셀 스펙 조절 범위 (steps.json constants.spec, 21_cell_spec).</summary>
    public sealed class SpecConst
    {
        public sealed class VoltageLimit
        {
            [JsonProperty("upper_min")] public double UpperMin;
            [JsonProperty("upper_max")] public double UpperMax;
            [JsonProperty("lower_min")] public double LowerMin;
            [JsonProperty("lower_max")] public double LowerMax;
        }

        [JsonProperty("voltage")] public Dictionary<string, VoltageLimit> Voltage;
        [JsonProperty("layers_min")] public int LayersMin;
        [JsonProperty("layers_max")] public int LayersMax;
        [JsonProperty("layers_default")] public int LayersDefault;
    }

    /// <summary>재료·셀 상수 (steps.json constants). 엔진 전체가 같은 값을 쓴다.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Consts
    {
        public const double F = 96485.33212;
        public static ChenConst Chen;
        public static Dictionary<string, MaterialConst> Materials;
        public static Dictionary<string, double> Cell;
        public static Dictionary<string, double[]> SheetSizes;
        public static Dictionary<string, CanConst> CanSizes;
        public static Dictionary<string, double> Cylinder;
        public static SpecConst Spec;
        public static bool Loaded => Chen != null;
        public const string DefaultCathode = "nmc811";
        public static Dictionary<string, CathodeConst> Cathodes;

        /// <summary>양극재 묶음. 모르는 재료는 unknown_input.</summary>
        public static CathodeConst Cathode(string id)
        {
            if (Cathodes.TryGetValue(id ?? DefaultCathode, out var c)) return c;
            throw new SimError("unknown_input", $"양극재 '{id}'을(를) 모릅니다", "cathode_material", Cathodes.Keys.ToList());
        }

        public static CanConst Can(string size)
        {
            if (size != null && CanSizes.TryGetValue(size, out var c)) return c;
            throw new SimError("unknown_input", $"셀 규격 '{size}'을(를) 모릅니다", "can_size", CanSizes.Keys.ToList());
        }

        public static void Load(JObject constants)
        {
            Chen = constants["chen"].ToObject<ChenConst>();
            Materials = constants["materials"].ToObject<Dictionary<string, MaterialConst>>();
            Cell = constants["cell"].ToObject<Dictionary<string, double>>();
            Cathodes = constants["cathodes"].ToObject<Dictionary<string, CathodeConst>>();
            CanSizes = constants["can_sizes"].ToObject<Dictionary<string, CanConst>>();
            Spec = constants["spec"].ToObject<SpecConst>();
            Cylinder = constants["cylinder"].ToObject<Dictionary<string, double>>();
            SheetSizes = constants["sheet_sizes"].ToObject<Dictionary<string, double[]>>();
        }
    }

    public sealed class Preset
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("description")] public string Description;
        [JsonProperty("request")] public SimulateRequest Request;
        /// <summary>양극재마다 다른 입력의 값: 재료 → 공정 → 입력.</summary>
        [JsonProperty("material_conditions")] public Dictionary<string, Dictionary<string, Dictionary<string, object>>> MaterialConditions;

        /// <summary>추천 세트를 양극재에 맞춘 요청 (Python preset_request).</summary>
        public SimulateRequest RequestFor(string cathode)
        {
            var r = Request.WithMaterial(cathode);
            if (MaterialConditions != null && MaterialConditions.TryGetValue(cathode ?? Consts.DefaultCathode, out var steps))
                foreach (var kv in steps)
                foreach (var input in kv.Value)
                    r = r.With(kv.Key, input.Key, input.Value);
            return r;
        }
    }

    public sealed class SimDataSet
    {
        public string Version;
        public Dictionary<string, Dictionary<string, List<string>>> Chains;
        public Dictionary<string, List<StepSpec>> Steps;
        public List<Preset> Presets = new List<Preset>();
        /// <summary>양극재별 성능 계산표.</summary>
        public readonly Dictionary<string, PerfTable> Tables = new Dictionary<string, PerfTable>();
        readonly Dictionary<string, List<StepSpec>> specCache = new Dictionary<string, List<StepSpec>>();

        /// <summary>기본 양극재(NMC811) 계산표.</summary>
        public PerfTable Table => Tables.TryGetValue(Consts.DefaultCathode, out var t) ? t : null;

        /// <summary>JSON 문자열과 기본 양극재 계산표로 데이터 묶음을 만든다. 상수·라벨 전역 값도 채운다. 다른 재료는 AddTable로 더한다.</summary>
        public static SimDataSet Load(string stepsJson, string presetsJson, string tableMetaJson, byte[] tableBytes)
        {
            var root = JObject.Parse(stepsJson);
            Consts.Load((JObject)root["constants"]);
            var labels = root["labels"];
            SimLabels.Outputs = labels["outputs"].ToObject<Dictionary<string, string>>();
            SimLabels.Design = labels["design"].ToObject<Dictionary<string, string>>();
            SimLabels.Perf = labels["perf"].ToObject<Dictionary<string, string>>();
            SimLabels.Risks = labels["risks"].ToObject<Dictionary<string, string>>();

            var data = new SimDataSet
            {
                Version = (string)root["version"],
                Chains = root["chains"].ToObject<Dictionary<string, Dictionary<string, List<string>>>>(),
                Steps = root["steps"].ToObject<Dictionary<string, List<StepSpec>>>(),
            };
            if (!string.IsNullOrEmpty(presetsJson))
                data.Presets = JObject.Parse(presetsJson)["presets"].ToObject<List<Preset>>();
            if (tableMetaJson != null && tableBytes != null)
                data.AddTable(Consts.DefaultCathode, tableMetaJson, tableBytes);
            return data;
        }

        public void AddTable(string cathode, string metaJson, byte[] bytes) => Tables[cathode] = PerfTable.Load(metaJson, bytes);

        /// <summary>양극재의 범위·기본값을 반영한 공정 사양 목록 (Python ProcessStep.for_material).</summary>
        public List<StepSpec> StepsFor(string cellType, string cathode)
        {
            if (!Steps.TryGetValue(cellType, out var list)) return null;
            var overrides = Consts.Cathode(cathode).InputOverrides;
            if (overrides == null || overrides.Count == 0) return list;
            string key = cellType + "/" + cathode;
            if (specCache.TryGetValue(key, out var cached)) return cached;
            var result = list.Select(s => overrides.TryGetValue(s.Id, out var o) ? s.WithInputs(s.Inputs.Select(i =>
                o.TryGetValue(i.Name, out var changes) ? i.Overridden(changes) : i).ToList()) : s).ToList();
            specCache[key] = result;
            return result;
        }

        public StepSpec FindStep(string cellType, string id, string cathode = Consts.DefaultCathode)
        {
            var list = StepsFor(cellType, cathode);
            if (list == null) return null;
            foreach (var s in list)
                if (s.Id == id) return s;
            return null;
        }
    }
}
