// docs/api.md 요청·응답 DTO. 필드 이름은 snake_case 그대로 (Python Pydantic 모델과 같은 계약).
using System.Collections.Generic;
using Newtonsoft.Json;

namespace BatteryFactory.Sim
{
    public sealed class SimulateRequest
    {
        [JsonProperty("cell_type")] public string CellType = "pouch";
        [JsonProperty("level")] public string Level = Levels.Beginner;
        [JsonProperty("stacking_method")] public string StackingMethod; // 없으면 형식의 첫 방식
        [JsonProperty("cathode_material")] public string CathodeMaterial = Consts.DefaultCathode;
        [JsonProperty("conditions")] public Dictionary<string, Dictionary<string, object>> Conditions =
            new Dictionary<string, Dictionary<string, object>>();

        SimulateRequest Copy()
        {
            var copy = new SimulateRequest
            {
                CellType = CellType, Level = Level, StackingMethod = StackingMethod, CathodeMaterial = CathodeMaterial,
            };
            foreach (var kv in Conditions)
                copy.Conditions[kv.Key] = kv.Value == null ? new Dictionary<string, object>() : new Dictionary<string, object>(kv.Value);
            return copy;
        }

        /// <summary>양극재를 바꾼 복사본. 재료마다 범위가 다른 입력만 지워 새 재료의 기본값을 쓴다 (Python with_material).</summary>
        public SimulateRequest WithMaterial(string cathode)
        {
            cathode = cathode ?? Consts.DefaultCathode;
            var old = CathodeMaterial ?? Consts.DefaultCathode;
            var copy = Copy();
            copy.CathodeMaterial = cathode;
            if (cathode == old) return copy;
            foreach (var mat in new[] { Consts.Cathode(old), Consts.Cathode(cathode) })
            foreach (var kv in mat.InputOverrides)
            {
                if (!copy.Conditions.TryGetValue(kv.Key, out var d)) continue;
                foreach (var name in kv.Value.Keys) d.Remove(name);
                if (d.Count == 0) copy.Conditions.Remove(kv.Key);
            }
            return copy;
        }

        /// <summary>조건 하나를 바꾼 복사본.</summary>
        public SimulateRequest With(string step, string input, object value)
        {
            var copy = Copy();
            if (!copy.Conditions.TryGetValue(step, out var d) || d == null)
                copy.Conditions[step] = d = new Dictionary<string, object>();
            d[input] = value;
            return copy;
        }
    }

    public sealed class HealthResponse
    {
        [JsonProperty("status")] public string Status;
        [JsonProperty("api_version")] public string ApiVersion;
        [JsonProperty("engine")] public string Engine;
        [JsonProperty("table_version")] public string TableVersion;
        [JsonProperty("table_validated")] public bool TableValidated;
    }

    public sealed class StepsResponse
    {
        [JsonProperty("steps")] public List<StepInfo> Steps = new List<StepInfo>();
    }

    /// <summary>난이도에 맞게 걸러진 공정 사양. explain은 한 단락 문자열.</summary>
    public sealed class StepInfo
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("module")] public string Module;
        [JsonProperty("polarity")] public string Polarity;
        [JsonProperty("name")] public string Name;
        [JsonProperty("stage")] public string Stage;
        [JsonProperty("inputs")] public List<InputSpec> Inputs = new List<InputSpec>();
        [JsonProperty("trends")] public List<TrendRow> Trends = new List<TrendRow>();
        [JsonProperty("explain")] public string Explain = "";
    }

    public sealed class PresetsResponse
    {
        [JsonProperty("presets")] public List<Preset> Presets = new List<Preset>();
    }

    public sealed class StepResult
    {
        [JsonProperty("step_id")] public string StepId;
        [JsonProperty("name")] public string Name;
        [JsonProperty("outputs")] public Dictionary<string, Metric> Outputs = new Dictionary<string, Metric>();
        [JsonProperty("risks")] public List<Risk> Risks = new List<Risk>();
    }

    public sealed class Curve
    {
        [JsonProperty("c_rate")] public double CRate;
        [JsonProperty("x_label")] public string XLabel;
        [JsonProperty("y_label")] public string YLabel;
        [JsonProperty("x")] public List<double> X = new List<double>();
        [JsonProperty("y")] public List<double> Y = new List<double>();
        [JsonProperty("confidence")] public string Confidence;
        [JsonProperty("sources")] public List<string> Sources = new List<string>();
    }

    public sealed class RateRow
    {
        [JsonProperty("c_rate")] public double CRate;
        [JsonProperty("capacity_ah")] public Metric CapacityAh;
    }

    public sealed class Performance
    {
        [JsonProperty("capacity_ah")] public Metric CapacityAh;
        [JsonProperty("energy_wh")] public Metric EnergyWh;
        [JsonProperty("mean_voltage_v")] public Metric MeanVoltageV;
        [JsonProperty("wh_per_kg")] public Metric WhPerKg;
        [JsonProperty("wh_per_l")] public Metric WhPerL;
        [JsonProperty("ice_pct")] public Metric IcePct;
        [JsonProperty("retention_2c_pct")] public Metric Retention2CPct;
        [JsonProperty("dcir_mohm")] public Metric DcirMohm;
        [JsonProperty("cycle_life_80")] public Metric CycleLife80;
        [JsonProperty("rate_table")] public List<RateRow> RateTable = new List<RateRow>();
        [JsonProperty("curves")] public List<Curve> Curves = new List<Curve>();
        [JsonProperty("cycle_trend")] public Curve CycleTrend;

        /// <summary>perf.* 지표 키 순서 (Python PERF_KEYS).</summary>
        public static readonly string[] Keys =
            { "capacity_ah", "energy_wh", "mean_voltage_v", "wh_per_kg", "wh_per_l", "ice_pct", "retention_2c_pct", "dcir_mohm", "cycle_life_80" };

        public Metric Get(string key)
        {
            switch (key)
            {
                case "capacity_ah": return CapacityAh;
                case "energy_wh": return EnergyWh;
                case "mean_voltage_v": return MeanVoltageV;
                case "wh_per_kg": return WhPerKg;
                case "wh_per_l": return WhPerL;
                case "ice_pct": return IcePct;
                case "retention_2c_pct": return Retention2CPct;
                case "dcir_mohm": return DcirMohm;
                case "cycle_life_80": return CycleLife80;
            }
            return null;
        }
    }

    public sealed class SimulateResponse
    {
        [JsonProperty("run_id")] public string RunId;
        [JsonProperty("elapsed_ms")] public double ElapsedMs;
        [JsonProperty("cached")] public bool Cached;
        [JsonProperty("mode")] public string Mode = "table";
        [JsonProperty("steps")] public List<StepResult> Steps = new List<StepResult>();
        [JsonProperty("design")] public Dictionary<string, Metric> Design = new Dictionary<string, Metric>();
        [JsonProperty("performance")] public Performance Performance;
        [JsonProperty("risks")] public List<Risk> Risks = new List<Risk>();
        [JsonProperty("warnings")] public List<string> Warnings = new List<string>();
    }

    public sealed class PreviewChange
    {
        [JsonProperty("step")] public string Step;
        [JsonProperty("input")] public string Input;
        [JsonProperty("value")] public object Value;
    }

    public sealed class PreviewRequest
    {
        [JsonProperty("base")] public SimulateRequest Base;
        [JsonProperty("change")] public PreviewChange Change;
    }

    public sealed class PreviewEffect
    {
        [JsonProperty("rank")] public int Rank;
        [JsonProperty("metric")] public string Metric;
        [JsonProperty("label")] public string Label;
        [JsonProperty("direction")] public string Direction;
        [JsonProperty("magnitude")] public double Magnitude;
        [JsonProperty("base")] public double Base;
        [JsonProperty("value")] public double Value;
        [JsonProperty("reason")] public string Reason;
        [JsonProperty("confidence")] public string Confidence;
    }

    public sealed class PreviewResponse
    {
        [JsonProperty("elapsed_ms")] public double ElapsedMs;
        [JsonProperty("effects")] public List<PreviewEffect> Effects = new List<PreviewEffect>();
    }

    public sealed class DiffRow
    {
        [JsonProperty("metric")] public string Metric;
        [JsonProperty("label")] public string Label;
        [JsonProperty("unit")] public string Unit;
        [JsonProperty("a")] public double A;
        [JsonProperty("b")] public double B;
        [JsonProperty("delta")] public double Delta;
        [JsonProperty("delta_pct")] public double? DeltaPct;
        [JsonProperty("direction")] public string Direction;
        [JsonProperty("confidence")] public string Confidence;
    }

    public sealed class ChangedInput
    {
        [JsonProperty("step")] public string Step;
        [JsonProperty("input")] public string Input;
        [JsonProperty("a")] public object A;
        [JsonProperty("b")] public object B;
    }

    public sealed class CompareResponse
    {
        [JsonProperty("labels")] public List<string> Labels = new List<string>();
        [JsonProperty("a")] public SimulateResponse A;
        [JsonProperty("b")] public SimulateResponse B;
        [JsonProperty("diff")] public List<DiffRow> Diff = new List<DiffRow>();
        [JsonProperty("changed_inputs")] public List<ChangedInput> ChangedInputs = new List<ChangedInput>();
    }

    public sealed class ContentCard
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("type")] public string Type;
        [JsonProperty("title")] public string Title;
        [JsonProperty("body")] public string Body;
        [JsonProperty("sources")] public List<string> Sources = new List<string>();
    }

    public sealed class ContentQuiz
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("question")] public string Question;
        [JsonProperty("choices")] public List<string> Choices = new List<string>();
        [JsonProperty("answer_index")] public int AnswerIndex;
        [JsonProperty("explanation")] public string Explanation;
    }

    public sealed class ContentResponse
    {
        [JsonProperty("process")] public string Process;
        [JsonProperty("level")] public string Level;
        [JsonProperty("cards")] public List<ContentCard> Cards = new List<ContentCard>();
        [JsonProperty("quizzes")] public List<ContentQuiz> Quizzes = new List<ContentQuiz>();
    }
}
