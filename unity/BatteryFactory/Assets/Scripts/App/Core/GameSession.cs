// 게임 전체가 공유하는 상태: 계산 백엔드, 난이도, 셀 형식, 현재 조건 세트, 직전 결과.
// 이어하기용으로 조건 세트를 PlayerPrefs에 저장한다 (서버 없이 오프라인 동작).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BatteryFactory.Sim;
using Newtonsoft.Json;
using UnityEngine;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class GameSession
    {
        const string SaveKey = "bf.session.v1";

        static ISimBackend backend;
        static StepsResponse stepsCache;
        static string stepsCacheKey;

        /// <summary>기본은 오프라인 내장 엔진. 에디터에서 Python 대조가 필요할 때만 HttpSimBackend로 바꾼다.</summary>
        public static ISimBackend Backend
        {
            get => backend ?? (backend = new LocalSimBackend());
            set { backend = value; stepsCache = null; }
        }

        public static string Level = Levels.Beginner;
        public static string CellType = "pouch";
        public static SimulateRequest Request = NewRequest();

        public static SimulateResponse LastResult;
        public static SimulateRequest LastResultRequest;
        public static SimulateResponse PrevResult;
        public static SimulateRequest PrevResultRequest;

        /// <summary>비교 화면의 A (고정해 둔 조건 세트). 없으면 직전 결과를 쓴다.</summary>
        public static SimulateRequest PinnedA;

        public static event Action Changed;

        static SimulateRequest NewRequest() =>
            new SimulateRequest { CellType = CellType, Level = Level, StackingMethod = "lami_stack" };

        public static void NewGame(string level, string cellType)
        {
            Level = level;
            CellType = cellType;
            Request = NewRequest();
            LastResult = PrevResult = null;
            LastResultRequest = PrevResultRequest = PinnedA = null;
            Save();
        }

        public static void SetLevel(string level)
        {
            Level = level;
            Request.Level = level;
            PruneToLevel();
            Save();
            Changed?.Invoke();
        }

        public static void SetStacking(string method)
        {
            Request.StackingMethod = method;
            Save();
            Changed?.Invoke();
        }

        public static void SetValue(string step, string input, object value)
        {
            Request = Request.With(step, input, value);
            Save();
        }

        public static void ApplyPreset(Preset p)
        {
            var r = p.Request;
            Request = new SimulateRequest { CellType = CellType, Level = Level, StackingMethod = r.StackingMethod ?? "lami_stack" };
            foreach (var kv in r.Conditions)
                Request.Conditions[kv.Key] = new Dictionary<string, object>(kv.Value);
            PruneToLevel();
            Save();
            Changed?.Invoke();
        }

        /// <summary>현재 난이도에서 보이지 않는 조건은 지운다 (기본값으로 계산).</summary>
        static void PruneToLevel()
        {
            StepsResponse steps;
            try { steps = GetStepsSync(); }
            catch (Exception) { return; }
            foreach (var s in steps.Steps)
            {
                if (!Request.Conditions.TryGetValue(s.Id, out var d) || d == null) continue;
                var allowed = new HashSet<string>(s.Inputs.Select(i => i.Name));
                foreach (var k in d.Keys.ToList())
                    if (!allowed.Contains(k)) d.Remove(k);
            }
        }

        /// <summary>현재 조건에서 입력 하나의 값 (없으면 기본값).</summary>
        public static object ValueOf(string step, InputSpec spec)
        {
            if (Request.Conditions.TryGetValue(step, out var d) && d != null && d.TryGetValue(spec.Name, out var v) && v != null)
                return v;
            return spec.DefaultValue();
        }

        public static StepsResponse GetStepsSync()
        {
            var key = Level + "/" + CellType;
            if (stepsCache != null && stepsCacheKey == key) return stepsCache;
            var t = Backend.GetSteps(Level, CellType);
            stepsCache = t.IsCompleted ? t.Result : null;
            stepsCacheKey = key;
            return stepsCache;
        }

        public static async Task<StepsResponse> GetSteps()
        {
            var key = Level + "/" + CellType;
            if (stepsCache != null && stepsCacheKey == key) return stepsCache;
            stepsCache = await Backend.GetSteps(Level, CellType);
            stepsCacheKey = key;
            return stepsCache;
        }

        /// <summary>현재 적층 방식의 공정 순서 (steps.json chains).</summary>
        public static List<string> ChainIds()
        {
            var assembly = Request.StackingMethod == "azs" ? "azs" : "lami_stack";
            return new List<string>
            {
                "cathode.mixing", "cathode.coating", "cathode.rs", "anode.mixing", "anode.coating", "anode.rs",
                "nd", assembly, "pkg", "filling", "formation", "aging_degassing",
            };
        }

        public static async Task<SimulateResponse> Simulate()
        {
            var req = Clone(Request);
            var resp = await Backend.Simulate(req);
            PrevResult = LastResult;
            PrevResultRequest = LastResultRequest;
            LastResult = resp;
            LastResultRequest = req;
            Save();
            return resp;
        }

        public static SimulateRequest Clone(SimulateRequest r) =>
            JsonConvert.DeserializeObject<SimulateRequest>(JsonConvert.SerializeObject(r));

        // ── 이어하기 ─────────────────────────────────────

        sealed class SaveData
        {
            public string level;
            public string cell_type;
            public SimulateRequest request;
            public SimulateRequest pinned_a;
            public string saved_at;
        }

        public static bool HasSave => PlayerPrefs.HasKey(SaveKey);

        public static string SaveSummary()
        {
            if (!HasSave) return null;
            try
            {
                var s = JsonConvert.DeserializeObject<SaveData>(PlayerPrefs.GetString(SaveKey));
                return $"{UiText.LevelName(s.level)} · {UiText.CellTypeName(s.cell_type)} · {s.saved_at}";
            }
            catch (Exception) { return null; }
        }

        public static void Save()
        {
            var s = new SaveData
            {
                level = Level, cell_type = CellType, request = Request, pinned_a = PinnedA,
                saved_at = DateTime.Now.ToString("MM-dd HH:mm"),
            };
            PlayerPrefs.SetString(SaveKey, JsonConvert.SerializeObject(s));
        }

        public static bool Load()
        {
            if (!HasSave) return false;
            try
            {
                var s = JsonConvert.DeserializeObject<SaveData>(PlayerPrefs.GetString(SaveKey));
                Level = s.level ?? Levels.Beginner;
                CellType = s.cell_type ?? "pouch";
                Request = s.request ?? NewRequest();
                Request.Level = Level;
                Request.CellType = CellType;
                PinnedA = s.pinned_a;
                LastResult = PrevResult = null;
                LastResultRequest = PrevResultRequest = null;
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("저장 데이터를 읽지 못했습니다: " + e.Message);
                return false;
            }
        }
    }
}
