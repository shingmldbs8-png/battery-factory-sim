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

        /// <summary>지금 고른 양극재 id.</summary>
        public static string Cathode => Request.CathodeMaterial ?? Consts.DefaultCathode;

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
            Save();
            Changed?.Invoke();
        }

        public static void SetStacking(string method)
        {
            Request.StackingMethod = method;
            Save();
            Changed?.Invoke();
        }

        /// <summary>양극재를 바꾼다. 재료마다 범위가 다른 입력만 새 재료 값으로 바뀌고 나머지 조건은 유지한다.</summary>
        public static void SetCathodeMaterial(string cathode)
        {
            if (cathode == Cathode) return;
            Request = Request.WithMaterial(cathode);
            if (PresetId != null)
            {
                // 추천 세트를 쓰는 중이면 같은 세트를 새 재료에 맞춰 다시 적용한다
                var t = Backend.GetPresets(CellType);
                var preset = t.IsCompleted ? t.Result.Presets.FirstOrDefault(p => p.Id == PresetId) : null;
                if (preset != null)
                {
                    ApplyPreset(preset);
                    return;
                }
                PresetId = null;
            }
            Save();
            Changed?.Invoke();
        }

        public static void SetValue(string step, string input, object value)
        {
            Request = Request.With(step, input, value);
            PresetId = null;
            Save();
        }

        /// <summary>라미·스택과 AZS가 같이 가진 입력 (sim/process/stacking.py StackBase.common_specs).</summary>
        static readonly HashSet<string> SharedStackInputs = new HashSet<string> { "n_layers", "align_tol_mm" };

        static bool IsStackStep(string id) => id == "lami_stack" || id == "azs";

        /// <summary>제작 연출 중: 결과는 계산됐지만 아직 보여주지 않음 (IT-16).</summary>
        public static bool RevealPending;

        /// <summary>제작 보기 방식 (전체 흐름·따라가기·상세).</summary>
        public static ViewMode ViewMode
        {
            get => (ViewMode)PlayerPrefs.GetInt("bf.viewmode", (int)BatteryFactory.App.ViewMode.Follow);
            set { PlayerPrefs.SetInt("bf.viewmode", (int)value); PlayerPrefs.Save(); }
        }

        /// <summary>공정 상세 보기에서 짧게 지나갈 공정 (조건 패널의 체크를 끈 것). 기본은 비어 있음 = 모든 공정을 자세히.</summary>
        public static readonly HashSet<string> BriefSteps = new HashSet<string>();

        /// <summary>마지막으로 적용한 추천 세트 (값을 직접 바꾸면 비움).</summary>
        public static string PresetId;

        public static void ApplyPreset(Preset p)
        {
            // 적층 방식과 양극재는 사용자가 고른 것을 유지한다 (세트가 되돌리지 않게)
            var cathode = Cathode;
            var r = p.RequestFor(cathode);
            var method = Request.StackingMethod ?? "lami_stack";
            Request = new SimulateRequest { CellType = CellType, Level = Level, StackingMethod = method, CathodeMaterial = cathode };
            foreach (var kv in r.Conditions)
            {
                var step = kv.Key;
                var values = new Dictionary<string, object>(kv.Value);
                if (IsStackStep(step) && step != method)
                {
                    // 다른 적층 방식의 조건은 두 방식에 공통인 입력만 옮긴다
                    foreach (var k in values.Keys.ToList())
                        if (!SharedStackInputs.Contains(k)) values.Remove(k);
                    step = method;
                }
                if (values.Count > 0) Request.Conditions[step] = values;
            }
            PresetId = p.Id;
            Save();
            Changed?.Invoke();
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
            var key = Level + "/" + CellType + "/" + Cathode;
            if (stepsCache != null && stepsCacheKey == key) return stepsCache;
            var t = Backend.GetSteps(Level, CellType, Cathode);
            stepsCache = t.IsCompleted ? t.Result : null;
            stepsCacheKey = key;
            return stepsCache;
        }

        public static async Task<StepsResponse> GetSteps()
        {
            var key = Level + "/" + CellType + "/" + Cathode;
            if (stepsCache != null && stepsCacheKey == key) return stepsCache;
            stepsCache = await Backend.GetSteps(Level, CellType, Cathode);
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

        /// <summary>테스트에서 사용자 저장 데이터를 덮어쓰지 않도록 끌 수 있다.</summary>
        public static bool Persist = true;

        public static void Save()
        {
            if (!Persist) return;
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
                // 양극재가 없던 때의 저장 데이터는 NMC811 (UT-31)
                Request.CathodeMaterial = Request.CathodeMaterial ?? Consts.DefaultCathode;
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
