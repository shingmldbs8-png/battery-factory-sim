// 공통 데이터 타입: 입력 사양, 방향표 행, 결과 값(Metric), 리스크, 오류.
// Python sim/core/types.py와 같은 구조. JSON 필드 이름은 docs/api.md(snake_case)를 따른다.
using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace BatteryFactory.Sim
{
    public static class Levels
    {
        public const string Beginner = "beginner";
        public const string Intermediate = "intermediate";
        public const string Advanced = "advanced";
    }

    /// <summary>조건 하나의 사양. Kind가 choice면 Choices 중 하나를 고른다.</summary>
    public sealed class InputSpec
    {
        [JsonProperty("name")] public string Name;
        [JsonProperty("label")] public string Label;
        [JsonProperty("unit")] public string Unit;
        [JsonProperty("default")] public JToken Default;
        [JsonProperty("min")] public double? Min;
        [JsonProperty("max")] public double? Max;
        [JsonProperty("rec_min")] public double? RecMin;
        [JsonProperty("rec_max")] public double? RecMax;
        [JsonProperty("levels")] public List<string> Levels = new List<string>();
        [JsonProperty("kind")] public string Kind = "float";
        [JsonProperty("choices")] public List<string> Choices;
        [JsonProperty("description")] public string Description = "";

        /// <summary>기본값을 엔진 값(double 또는 string)으로.</summary>
        public object DefaultValue()
        {
            if (Default == null || Default.Type == JTokenType.Null) return null;
            if (Kind == "choice") return Default.Value<string>();
            return Default.Value<double>();
        }

        /// <summary>일부 항목(범위·기본값·설명)만 바꾼 복사본.</summary>
        public InputSpec Overridden(JObject changes)
        {
            var o = JObject.FromObject(this);
            o.Merge(changes);
            return o.ToObject<InputSpec>();
        }
    }

    /// <summary>방향표 한 줄: 입력을 올리면 지표가 어느 방향으로 가는가.</summary>
    public sealed class TrendRow
    {
        [JsonProperty("input")] public string Input;
        [JsonProperty("metric")] public string Metric;
        [JsonProperty("direction")] public string Direction;
        [JsonProperty("reason")] public string Reason;
        [JsonProperty("sources")] public List<string> Sources = new List<string>();
        [JsonProperty("strength")] public double Strength = 0.5;
    }

    /// <summary>공정 하나의 사양 (steps.json 한 항목).</summary>
    public sealed class StepSpec
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("module")] public string Module;
        [JsonProperty("polarity")] public string Polarity;
        [JsonProperty("name")] public string Name;
        [JsonProperty("stage")] public string Stage;
        [JsonProperty("inputs")] public List<InputSpec> Inputs = new List<InputSpec>();
        [JsonProperty("trends")] public List<TrendRow> Trends = new List<TrendRow>();
        [JsonProperty("explain")] public Dictionary<string, string> Explain = new Dictionary<string, string>();

        public StepSpec WithInputs(List<InputSpec> inputs) => new StepSpec
        {
            Id = Id, Module = Module, Polarity = Polarity, Name = Name, Stage = Stage, Inputs = inputs, Trends = Trends,
            Explain = Explain,
        };
    }

    public sealed class Metric
    {
        [JsonProperty("value")] public double Value;
        [JsonProperty("unit")] public string Unit;
        [JsonProperty("confidence")] public string Confidence;
        [JsonProperty("sources")] public List<string> Sources = new List<string>();
        [JsonProperty("note")] public string Note = "";

        public Metric() { }

        public Metric(double value, string unit, string confidence, IEnumerable<string> sources, string note = "")
        {
            Value = value;
            Unit = unit;
            Confidence = confidence;
            Sources = new List<string>(sources);
            Note = note ?? "";
        }
    }

    public sealed class Risk
    {
        [JsonProperty("id")] public string Id;
        [JsonIgnore] public double Score;
        [JsonProperty("cause")] public string Cause;
        [JsonProperty("confidence")] public string Confidence = "trend";
        [JsonProperty("sources")] public List<string> Sources = new List<string>();

        public Risk() { }

        public Risk(string id, double score, string cause, IEnumerable<string> sources)
        {
            Id = id;
            Score = score;
            Cause = cause;
            Sources = new List<string>(sources);
        }

        /// <summary>응답에는 소수 넷째 자리로 반올림해 내보낸다.</summary>
        [JsonProperty("score")]
        public double ScoreRounded
        {
            get => Math.Round(Score, 4);
            set => Score = value;
        }

        [JsonProperty("label")]
        public string Label
        {
            get => SimLabels.Risk(Id);
            set { }
        }

        [JsonProperty("level")]
        public string Level
        {
            get => LevelOf(Score);
            set { }
        }

        public static string LevelOf(double score)
        {
            if (score < 0.33) return "low";
            if (score < 0.66) return "medium";
            return "high";
        }

        public Risk Clone() => new Risk(Id, Score, Cause, Sources) { Confidence = Confidence };
    }

    /// <summary>docs/api.md Error 형식으로 바로 바꿀 수 있는 예외.</summary>
    public sealed class SimError : Exception
    {
        public readonly string Code;
        public readonly string Field;
        public readonly object Allowed;

        public SimError(string code, string message, string field = null, object allowed = null) : base(message)
        {
            Code = code;
            Field = field;
            Allowed = allowed;
        }
    }

    /// <summary>지표·리스크 라벨 (steps.json labels).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SimLabels
    {
        internal static Dictionary<string, string> Outputs = new Dictionary<string, string>();
        internal static Dictionary<string, string> Design = new Dictionary<string, string>();
        internal static Dictionary<string, string> Perf = new Dictionary<string, string>();
        internal static Dictionary<string, string> Risks = new Dictionary<string, string>();

        public static string Risk(string id) => id != null && Risks.TryGetValue(id, out var v) ? v : id;

        /// <summary>평탄화된 지표 키(cathode.rs.porosity, perf.wh_per_l, risk.short_circuit)의 라벨.</summary>
        public static string Metric(string key)
        {
            var parts = key.Split('.');
            var name = parts[parts.Length - 1];
            switch (parts[0])
            {
                case "perf": return Perf.TryGetValue(name, out var p) ? p : name;
                case "risk": return Risk(name) + " 리스크";
                case "design": return Design.TryGetValue(name, out var d) ? d : name;
            }
            var prefix = parts[0] == "cathode" ? "양극 " : parts[0] == "anode" ? "음극 " : "";
            return prefix + (Outputs.TryGetValue(name, out var o) ? o : name);
        }
    }
}
