// 화면에 보여주는 공정: 파우치 22공정 (docs/design/10_process_map.md 10.3), 원통형 21공정 (14_cylindrical.md 14.4).
// 엔진의 계산 공정과 따로 둔다.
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
        /// <summary>캔형(원통형)에서 바꿔 쓰는 설명 (what·why·change·wrong 중 다른 것만).</summary>
        [JsonProperty("can")] public Dictionary<string, List<string>> Can;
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
        /// <summary>화면에 쓰는 번호. 이 방식에서 나오는 순서대로 1부터 (양극·음극은 같은 번호).</summary>
        public int No;

        public bool IsAnode => Key.StartsWith("anode");
        public string Name => Def.Polar ? (IsAnode ? "음극 " : "양극 ") + Def.Name : Def.Name;
    }

    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ProcessCatalog
    {
        /// <summary>파우치의 적층 방식.</summary>
        public static readonly string[] Methods = { "lami_stack", "stack_fold", "azs" };
        /// <summary>원통형의 와인딩 방식 (탭 · 탭리스).</summary>
        public static readonly string[] CylinderMethods = { "winding", "winding_tabless" };

        public static bool IsCylinder(string method) => Array.IndexOf(CylinderMethods, method) >= 0;
        /// <summary>전극을 합치는 공정(적층·와인딩)인지.</summary>
        public static bool IsMethod(string id) => IsCylinder(id) || Array.IndexOf(Methods, id) >= 0;
        public static string[] MethodsOf(string cellType) => cellType == "cylindrical" ? CylinderMethods : Methods;
        /// <summary>형식에 맞는 방식이면 그대로, 아니면 그 형식의 첫 방식.</summary>
        public static string MethodFor(string cellType, string method)
        {
            var list = MethodsOf(cellType);
            return Array.IndexOf(list, method) >= 0 ? method : list[0];
        }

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

        static string Method => IsMethod(GameSession.Request?.StackingMethod)
            ? GameSession.Request.StackingMethod : MethodsOf(GameSession.Request?.CellType)[0];

        /// <summary>지금 방식의 공정 순서. 파우치: 양극 4 → 음극 4 → 조립 9 → 활성화 9, 원통형: 양극 4 → 음극 4 → 조립 10 → 활성화 7.</summary>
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
            foreach (var s in list) s.No = defs.IndexOf(s.Def) + 1;
            return steps[method] = list;
        }

        static ProcessStep Make(ProcessDef d, string key, string engine) =>
            new ProcessStep { Def = d, Key = key, EngineId = engine, NodeId = NodeOf(d.Id, engine) };

        /// <summary>공정 → 설비. 한 설비가 여러 공정을 하거나, 엔진 공정 하나가 여러 설비에 나뉜다.</summary>
        static string NodeOf(string id, string engine)
        {
            switch (id)
            {
                // 진공 실링기는 따로 있고, 함침은 에이징실에서, 충방전은 포메이션과 같은 충방전기에서 한다
                case "vacuum_seal": return "vacuum_seal";
                case "wetting": return "aging_degassing";
                case "cycling": return "formation";
                // 가스 빼기와 자르기는 에이징실과 다른 설비에서 한다 (22_flow_match)
                case "degassing": return "degas_seal";
                case "trimming": return "trimmer";
                // 원통형 조립 설비 (FactoryLine.Cylinder.cs)
                case "cyl_tab":
                case "cyl_notch": return "cyl_prep";
                case "cyl_disc": return "cyl_disc";
                case "cyl_insert":
                case "cyl_bottom":
                case "cyl_terminal": return "cyl_insert";
                case "cyl_bead":
                case "cyl_crimp_hole": return "cyl_bead";
                case "cyl_crimp":
                case "cyl_sleeve":
                case "cyl_plug": return "cyl_finish";
            }
            return engine;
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

        /// <summary>구간의 공정 수. 전극은 양극과 음극을 따로 센다 (제작 화면과 같은 수).</summary>
        public static int CountOf(string zone) => OfZone(zone).Count;

        /// <summary>설비가 쓰는 조건·결과의 엔진 공정 id (진공 실링기는 파우치 실링과 같은 조건).</summary>
        public static string EngineOfNode(string nodeId)
        {
            switch (nodeId)
            {
                case "vacuum_seal": return "pkg";
                // 에이징의 위험은 "덜 스며듦"뿐이라 에이징실에만 표시한다
                case "degas_seal":
                case "trimmer": return null;
                case "cyl_prep": return FirstOfNode(nodeId)?.EngineId ?? "tab_weld";
                case "cyl_disc": return "tab_weld";
                case "cyl_insert":
                case "cyl_bead":
                case "cyl_finish": return "can_assembly";
            }
            return nodeId;
        }

        /// <summary>엔진 공정의 조건이 나오는 화면 공정 이름.</summary>
        public static string NameOf(string engineId, string input = null)
        {
            foreach (var m in new[] { Method }.Concat(Methods).Concat(CylinderMethods))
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

        /// <summary>설명 네 줄 (제목, 내용). 원통형이면 캔용 설명이 있을 때 그것을 쓴다.</summary>
        public static List<(string title, string text)> Lines(ProcessDef d, string level)
        {
            List<string> Pick(string key, List<string> basic) =>
                d.Can != null && IsCylinder(Method) && d.Can.TryGetValue(key, out var can) ? can : basic;
            return new List<(string, string)>
            {
                ("무엇을", Text(Pick("what", d.What), level)), ("왜", Text(Pick("why", d.Why), level)),
                ("셀 변화", Text(Pick("change", d.Change), level)), ("잘못되면", Text(Pick("wrong", d.Wrong), level)),
            };
        }
    }
}
