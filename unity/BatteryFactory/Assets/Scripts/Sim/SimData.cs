// 내장 데이터 묶음: steps.json(입력 사양·방향표·상수·라벨), presets.json, 성능 계산표.
// 파일은 Python이 만들고 sync_unity_data가 Resources/SimData로 복사한다 (직접 수정 금지).
using System.Collections.Generic;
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

    /// <summary>재료·셀 상수 (steps.json constants). 엔진 전체가 같은 값을 쓴다.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Consts
    {
        public const double F = 96485.33212;
        public static ChenConst Chen;
        public static Dictionary<string, MaterialConst> Materials;
        public static Dictionary<string, double> Cell;
        public static Dictionary<string, double[]> SheetSizes;
        public static bool Loaded => Chen != null;

        public static void Load(JObject constants)
        {
            Chen = constants["chen"].ToObject<ChenConst>();
            Materials = constants["materials"].ToObject<Dictionary<string, MaterialConst>>();
            Cell = constants["cell"].ToObject<Dictionary<string, double>>();
            SheetSizes = constants["sheet_sizes"].ToObject<Dictionary<string, double[]>>();
        }
    }

    public sealed class Preset
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("description")] public string Description;
        [JsonProperty("request")] public SimulateRequest Request;
    }

    public sealed class SimDataSet
    {
        public string Version;
        public Dictionary<string, Dictionary<string, List<string>>> Chains;
        public Dictionary<string, List<StepSpec>> Steps;
        public List<Preset> Presets = new List<Preset>();
        public PerfTable Table;

        /// <summary>JSON 문자열과 계산표 바이트로 데이터 묶음을 만든다. 상수·라벨 전역 값도 채운다.</summary>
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
                data.Table = PerfTable.Load(tableMetaJson, tableBytes);
            return data;
        }

        public StepSpec FindStep(string cellType, string id)
        {
            if (!Steps.TryGetValue(cellType, out var list)) return null;
            foreach (var s in list)
                if (s.Id == id) return s;
            return null;
        }
    }
}
