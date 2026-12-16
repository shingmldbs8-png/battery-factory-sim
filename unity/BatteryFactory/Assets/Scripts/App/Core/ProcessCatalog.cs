// 화면에 보여주는 22공정 (docs/design/10_process_map.md 10.3). 엔진의 계산 공정 14개와 따로 둔다.
// 데이터: Resources/SimData/process_map.json (원본은 sim/data/process_map.json).
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using Newtonsoft.Json;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class ZoneDef
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("summary")] public string Summary;
        [JsonProperty("note")] public string Note;
    }

    public sealed class ProcessDef
    {
        [JsonProperty("no")] public int No;
        [JsonProperty("id")] public string Id;
        [JsonProperty("name")] public string Name;
        [JsonProperty("zone")] public string Zone;
        /// <summary>계산하는 엔진 공정. "stack"은 고른 적층 방식, 전극 공정은 극 이름이 앞에 붙는다.</summary>
        [JsonProperty("engine")] public string Engine;
        [JsonProperty("polar")] public bool Polar;
        [JsonProperty("methods")] public List<string> Methods;
        /// <summary>번호와 다른 자리에 올 때만 (Z폴딩의 열 압착).</summary>
        [JsonProperty("order")] public double? Order;
        [JsonProperty("inputs")] public List<string> Inputs = new List<string>();
        [JsonProperty("what")] public List<string> What = new List<string>();
        [JsonProperty("why")] public List<string> Why = new List<string>();
        [JsonProperty("change")] public List<string> Change = new List<string>();
        [JsonProperty("wrong")] public List<string> Wrong = new List<string>();
    }

    /// <summary>순서대로 늘어놓은 공정 하나 (전극 공정은 양극·음극 따로).</summary>
    public sealed class ProcessStep
    {
        public ProcessDef Def;
        /// <summary>화면 공정 이름표: "cathode.press", "tab_weld" …</summary>
        public string Key;
        /// <summary>계산하는 엔진 공정 id: "cathode.rs", "lami_stack" …</summary>
        public string EngineId;
        /// <summary>라인에서 이 공정을 하는 설비 id.</summary>
        public string NodeId;

        public bool IsAnode => Key.StartsWith("anode");
        public string Name => Def.Polar ? (IsAnode ? "음극 " : "양극 ") + Def.Name : Def.Name;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProcessCatalog
    {
        public static readonly string[] Methods = { "lami_stack", "stack_fold", "azs" };

        sealed class Root
        {
            [JsonProperty("zones")] public List<ZoneDef> Zones = new List<ZoneDef>();
            [JsonProperty("processes")] public List<ProcessDef> Processes = new List<ProcessDef>();
        }

        static Root data;
        static readonly Dictionary<string, List<ProcessStep>> steps = new Dictionary<string, List<ProcessStep>>();
        static readonly Dictionary<string, List<string>> keys = new Dictionary<string, List<string>>();

        static Root Data
        {
            get
            {
                if (data != null) return data;
                var asset = Resources.Load<TextAsset>("SimData/process_map");
                if (asset == null) throw new SimError("data_load_failed", "공정표(process_map.json)가 없습니다. sync_unity_data를 실행하세요");
                return data = JsonConvert.DeserializeObject<Root>(asset.text);
            }
        }

        public static IReadOnlyList<ZoneDef> Zones => Data.Zones;
        public static IReadOnlyList<ProcessDef> All => Data.Processes;

        static string Method => Array.IndexOf(Methods, GameSession.Request?.StackingMethod) >= 0 ? GameSession.Request.StackingMethod : Methods[0];

        /// <summary>지금 적층 방식의 공정 순서: 양극 4 → 음극 4 → 조립 9 → 활성화 9.</summary>
        public static List<ProcessStep> Steps(string method = null)
        {
            method = method ?? Method;
            if (steps.TryGetValue(method, out var list)) return list;
            var defs = All.Where(d => d.Methods == null || d.Methods.Contains(method)).OrderBy(d => d.Order ?? d.No).ToList();
            list = new List<ProcessStep>();
            foreach (var pol in new[] { "cathode", "anode" })
                foreach (var d in defs.Where(x => x.Polar))
                    list.Add(Make(d, pol + "." + d.Id, pol + "." + d.Engine));
            foreach (var d in defs.Where(x => !x.Polar))
                list.Add(Make(d, d.Id, d.Engine == "stack" ? method : d.Engine));
            return steps[method] = list;
        }

        static ProcessStep Make(ProcessDef d, string key, string engine)
        {
            // 진공 실링기는 따로 있고, 함침은 에이징실에서, 충방전은 포메이션과 같은 충방전기에서 한다
            string node = d.Id == "vacuum_seal" ? "vacuum_seal" : d.Id == "wetting" ? "aging_degassing" : d.Id == "cycling" ? "formation" : engine;
            return new ProcessStep { Def = d, Key = key, EngineId = engine, NodeId = node };
        }

        /// <summary>공정 이름표만 순서대로 (시간표·작업물 상태용).</summary>
        public static List<string> Keys(string method = null)
        {
            method = method ?? Method;
            if (keys.TryGetValue(method, out var list)) return list;
            return keys[method] = Steps(method).Select(s => s.Key).ToList();
        }

        public static ProcessStep Find(string key) => key == null ? null : Steps().Find(s => s.Key == key);

        /// <summary>그 설비가 하는 첫 공정.</summary>
        public static ProcessStep FirstOfNode(string nodeId) => Steps().Find(s => s.NodeId == nodeId);

        public static List<ProcessStep> OfZone(string zone) => Steps().FindAll(s => s.Def.Zone == zone);

        public static ZoneDef Zone(string id) => Data.Zones.Find(z => z.Id == id);

        /// <summary>구간 탭에 쓰는 공정 수 (전극은 양극·음극을 한 번만 센다).</summary>
        public static int CountOf(string zone) => OfZone(zone).Select(s => s.Def.No).Distinct().Count();

        /// <summary>설비가 쓰는 조건·결과의 엔진 공정 id (진공 실링기는 파우치 실링과 같은 조건).</summary>
        public static string EngineOfNode(string nodeId) => nodeId == "vacuum_seal" ? "pkg" : nodeId;

        /// <summary>엔진 공정의 조건이 나오는 화면 공정 이름.</summary>
        public static string NameOf(string engineId, string input = null)
        {
            foreach (var m in new[] { Method }.Concat(Methods))
            {
                var list = Steps(m).FindAll(x => x.EngineId == engineId);
                if (list.Count == 0) continue;
                return (list.Find(x => input != null && x.Def.Inputs.Contains(input)) ?? list[0]).Name;
            }
            return engineId;
        }

        /// <summary>난이도에 맞는 설명. 짧은 목록은 마지막 항목을 이어 쓴다.</summary>
        public static string Text(List<string> lines, string level)
        {
            if (lines == null || lines.Count == 0) return "";
            int i = level == Levels.Advanced ? 2 : level == Levels.Intermediate ? 1 : 0;
            return lines[Math.Min(i, lines.Count - 1)];
        }

        /// <summary>설명 네 줄 (제목, 내용).</summary>
        public static List<(string title, string text)> Lines(ProcessDef d, string level) => new List<(string, string)>
        {
            ("무엇을", Text(d.What, level)), ("왜", Text(d.Why, level)),
            ("셀 변화", Text(d.Change, level)), ("잘못되면", Text(d.Wrong, level)),
        };
    }
}
