// 게임 전체가 공유하는 상태: 계산 백엔드, 난이도, 셀 형식, 셀 스펙과 그에 맞춘 조건 세트, 직전 결과.
// 사용자는 셀 스펙(전압·에너지)만 정하고, 조건 세트(Request)는 엔진이 스펙에 맞춰 채운다 (21_cell_spec).
// 이어하기용으로 스펙과 조건 세트를 PlayerPrefs에 저장한다 (서버 없이 오프라인 동작).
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
        /// <summary>전압·에너지 값 하나가 바뀔 때 (슬라이더). 화면 전체를 다시 만들지 않는 구독자용.</summary>
        public static event Action ValueChanged;

        /// <summary>지금 고른 양극재 id.</summary>
        public static string Cathode => Request.CathodeMaterial ?? Consts.DefaultCathode;

        static SimulateRequest NewRequest() =>
            new SimulateRequest { CellType = CellType, Level = Level, StackingMethod = ProcessCatalog.MethodsOf(CellType)[0] };

        public static void NewGame(string level, string cellType)
        {
            Level = level;
            CellType = cellType;
            Request = NewRequest();
            LastResult = PrevResult = null;
            LastResultRequest = PrevResultRequest = null;   // 고정한 A는 남겨 두어 파우치와 원통형을 비교할 수 있다 (ST-91)
            Apply(new CellSpec { CellType = cellType, Level = level, StackingMethod = Request.StackingMethod });
            Save();
        }

        public static void SetLevel(string level)
        {
            Level = level;
            Spec.Level = level;
            Request.Level = level;
            Save();
            Changed?.Invoke();
        }

        // ── 셀 스펙 (21_cell_spec) ─────────────────────────

        static DesignResponse design;
        static SimulateRequest designOf;
        static readonly Dictionary<string, DesignResponse> references = new Dictionary<string, DesignResponse>();

        /// <summary>지금 스펙에 맞춘 설계. 조건 세트가 밖에서 바뀌었으면 거기서 스펙을 다시 읽는다.</summary>
        public static DesignResponse Design
        {
            get
            {
                if (design == null || !ReferenceEquals(designOf, Request))
                {
                    design = Solve(SpecFrom(Request));
                    designOf = Request;
                }
                return design;
            }
        }

        public static CellSpec Spec => Design.Spec;

        static LocalSimBackend localEngine;

        /// <summary>스펙 풀이는 막대를 끄는 동안 바로 끝나야 하므로 언제나 내장 엔진으로 한다.</summary>
        static LocalSimBackend Engine => Backend as LocalSimBackend ?? localEngine ?? (localEngine = new LocalSimBackend());

        static DesignResponse Solve(CellSpec s) => Engine.Design(s).Result;

        static void Apply(CellSpec s)
        {
            design = Solve(s);
            Request = designOf = design.Request;
        }

        /// <summary>비교 기준: 같은 셀(형식·방식·재료·규격)의 기본 전압, 균형형 설계.</summary>
        public static DesignResponse Reference => ReferenceFor(Cathode);

        public static DesignResponse ReferenceFor(string cathode)
        {
            var s = Spec;
            string key = $"{s.StackingMethod}/{cathode}/{s.CanSize}";
            if (references.TryGetValue(key, out var r)) return r;
            return references[key] = Solve(new CellSpec
            {
                CellType = s.CellType, StackingMethod = s.StackingMethod, CathodeMaterial = cathode, CanSize = s.CanSize,
            });
        }

        /// <summary>
        /// 전압이나 목표를 바꾼다. 처음 건드릴 때 나머지 목표를 지금 값으로 붙잡아 둔다
        /// (예: 충전 상한만 낮춰도 에너지 목표는 그대로라 전극이 두꺼워진다).
        /// </summary>
        public static void EditSpec(Action<CellSpec> edit)
        {
            var s = Spec.Copy();
            var p = Design.Response.Performance;
            s.TargetWhL = s.TargetWhL ?? Math.Round(p.WhPerL.Value);
            if (s.CellType == "pouch") s.TargetWh = s.TargetWh ?? Math.Round(p.EnergyWh.Value);
            edit(s);
            Apply(s);
            Save();
            ValueChanged?.Invoke();
        }

        /// <summary>전압과 에너지를 기본값으로. 형식·방식·재료·규격은 그대로.</summary>
        public static void ResetSpec()
        {
            var s = Spec;
            Rebuild(new CellSpec { CellType = s.CellType, Level = s.Level, StackingMethod = s.StackingMethod, CathodeMaterial = s.CathodeMaterial, CanSize = s.CanSize });
        }

        static void Rebuild(CellSpec s)
        {
            Apply(s);
            Save();
            Changed?.Invoke();
        }

        /// <summary>
        /// 재료나 규격이 바뀌면 닿을 수 있는 에너지 범위도 달라진다. 출력형과 에너지형 사이의 자리와 층 수를 지켜 목표를 옮긴다.
        /// </summary>
        static CellSpec Retarget(CellSpec next)
        {
            var old = Design;
            if (old.Spec.TargetWhL == null) return next; // 아직 건드리지 않음 = 균형형
            double lo = old.Ranges.WhL[0], hi = old.Ranges.WhL[1];
            double at = Math.Max(0, Math.Min(1, (old.Response.Performance.WhPerL.Value - lo) / Math.Max(1e-9, hi - lo)));
            next.TargetWhL = next.TargetWh = null;
            var r = Solve(next).Ranges.WhL;
            next.TargetWhL = Math.Round(r[0] + at * (r[1] - r[0]));
            if (next.CellType == "pouch")
            {
                var d = Solve(next);
                next.TargetWh = Math.Round(d.Response.Performance.EnergyWh.Value / d.Layers.Value * (old.Layers ?? d.Layers.Value));
            }
            return next;
        }

        /// <summary>적층·와인딩 방식을 바꾼다. 스펙은 그대로, 원통형 규격은 그 방식의 기본값으로 (14_cylindrical 14.2).</summary>
        public static void SetStacking(string method)
        {
            var s = Spec.Copy();
            bool changed = s.StackingMethod != method;
            s.StackingMethod = method;
            if (changed && ProcessCatalog.IsCylinder(method))
            {
                s.CanSize = null;
                s = Retarget(s);
            }
            Rebuild(s);
        }

        /// <summary>양극재를 바꾼다. 전압은 새 재료의 기본값으로 돌아간다.</summary>
        public static void SetCathodeMaterial(string cathode)
        {
            if (cathode == Cathode) return;
            var s = Spec.Copy();
            s.CathodeMaterial = cathode;
            s.UpperV = s.LowerV = null;
            Rebuild(Retarget(s));
        }

        /// <summary>원통형 규격 (18650 …). 파우치면 null.</summary>
        public static string CanSize => SizeOf(Request);

        static string SizeOf(SimulateRequest r)
        {
            if (!ProcessCatalog.IsCylinder(r.StackingMethod)) return null;
            if (r.Conditions.TryGetValue(r.StackingMethod, out var d) && d != null && d.TryGetValue("can_size", out var v) && v != null)
                return Convert.ToString(v, System.Globalization.CultureInfo.InvariantCulture);
            return VisualParams.SpecsOf(r.StackingMethod).TryGetValue("can_size", out var spec) ? Convert.ToString(spec.DefaultValue()) : null;
        }

        /// <summary>규격을 바꾼다. 전압은 그대로.</summary>
        public static void SetCanSize(string size)
        {
            if (size == CanSize) return;
            var s = Spec.Copy();
            s.CanSize = size;
            Rebuild(Retarget(s));
        }

        /// <summary>
        /// 조건 세트에서 스펙 읽기. 장비 조건을 직접 고르던 예전 저장 데이터는 재료·규격·층 수만 살린다 (IT-163).
        /// </summary>
        public static CellSpec SpecFrom(SimulateRequest r)
        {
            bool cylinder = ProcessCatalog.IsCylinder(r.StackingMethod);
            string cathode = r.CathodeMaterial ?? Consts.DefaultCathode;
            var s = new CellSpec
            {
                CellType = cylinder ? "cylindrical" : r.CellType ?? "pouch", Level = r.Level, StackingMethod = r.StackingMethod, CathodeMaterial = cathode,
                CanSize = SizeOf(r), UpperV = r.VoltageWindow?.UpperV, LowerV = r.VoltageWindow?.LowerV,
            };
            if (cylinder) return s;
            string method = r.StackingMethod ?? ProcessCatalog.MethodsOf("pouch")[0];
            if (r.Conditions != null && r.Conditions.TryGetValue(method, out var d) && d != null && d.TryGetValue("n_layers", out var v) && v != null)
            {
                int n = Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture);
                if (n == Consts.Spec.LayersDefault) return s;
                // 균형형 전극을 그 층 수로 쌓았을 때의 값이 목표
                n = Math.Max(Consts.Spec.LayersMin, Math.Min(Consts.Spec.LayersMax, n));
                var p = Engine.Simulate(Clone(Solve(s).Request).With(method, "n_layers", n)).Result.Performance;
                s.TargetWhL = p.WhPerL.Value;
                s.TargetWh = p.EnergyWh.Value;
            }
            return s;
        }

        /// <summary>제작 연출 중: 결과는 계산됐지만 아직 보여주지 않음 (IT-16).</summary>
        public static bool RevealPending;

        /// <summary>제작 보기 방식 (전체 흐름·따라가기·상세).</summary>
        public static ViewMode ViewMode
        {
            get => viewMode ?? (ViewMode)PlayerPrefs.GetInt("bf.viewmode", (int)BatteryFactory.App.ViewMode.Follow);
            set
            {
                if (!Persist) { viewMode = value; return; }   // 점검 중에는 사용자의 선택을 덮어쓰지 않는다
                viewMode = null;
                PlayerPrefs.SetInt("bf.viewmode", (int)value);
                PlayerPrefs.Save();
            }
        }
        static ViewMode? viewMode;

        /// <summary>공정 상세 보기에서 짧게 지나갈 공정 (공정 탭의 체크를 끈 것). 기본은 비어 있음 = 모든 공정을 자세히.</summary>
        public static readonly HashSet<string> BriefSteps = new HashSet<string>();

        /// <summary>현재 조건에서 입력 하나의 값 (없으면 기본값). 장면이 조건에 맞춰 모양을 바꿀 때 쓴다.</summary>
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

        /// <summary>현재 적층 방식의 엔진 공정 순서 (화면 공정은 ProcessCatalog).</summary>
        public static List<string> ChainIds() => ProcessCatalog.Steps().Select(x => x.EngineId).Distinct().ToList();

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
            public CellSpec spec;   // 21_cell_spec 전의 저장 데이터에는 없다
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
                level = Level, cell_type = CellType, spec = Spec, request = Request, pinned_a = PinnedA,
                saved_at = DateTime.Now.ToString("MM-dd HH:mm"),
            };
            PlayerPrefs.SetString(SaveKey, JsonConvert.SerializeObject(s));
        }

        /// <summary>저장된 스펙으로 되돌린다. 스펙이 없던 때의 데이터는 조건 세트에서 읽는다.</summary>
        public static void Restore(CellSpec spec, SimulateRequest old)
        {
            old = old ?? NewRequest();
            old.Level = Level;
            old.CellType = CellType;
            old.StackingMethod = ProcessCatalog.MethodFor(CellType, old.StackingMethod);
            // 양극재가 없던 때의 저장 데이터는 NMC811 (UT-31)
            old.CathodeMaterial = old.CathodeMaterial ?? Consts.DefaultCathode;
            var s = spec ?? SpecFrom(old);
            s.Level = Level;
            try { Apply(s); }
            catch (SimError e)
            {
                Debug.LogWarning("저장된 스펙을 쓸 수 없어 기본값으로 엽니다: " + e.Message);
                Apply(new CellSpec { CellType = CellType, Level = Level, StackingMethod = old.StackingMethod, CathodeMaterial = old.CathodeMaterial });
            }
        }

        /// <summary>장비 조건이 들어 있던 예전 조건 세트를 지금 방식으로.</summary>
        public static SimulateRequest Modern(SimulateRequest old)
        {
            var d = Solve(SpecFrom(old));
            return d.Request;
        }

        public static bool Load()
        {
            if (!HasSave) return false;
            try
            {
                var s = JsonConvert.DeserializeObject<SaveData>(PlayerPrefs.GetString(SaveKey));
                Level = s.level ?? Levels.Beginner;
                CellType = s.cell_type ?? "pouch";
                Restore(s.spec, s.request);
                PinnedA = s.pinned_a == null || s.pinned_a.VoltageWindow != null ? s.pinned_a : Modern(s.pinned_a);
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
