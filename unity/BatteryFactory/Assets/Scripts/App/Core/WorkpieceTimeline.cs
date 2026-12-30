// 만들어지는 셀(작업물)의 상태: (공정, 세부 단계, 진행률) → 0~1 값 묶음 (docs/design/08_cell_build_view.md, UT-23·24).
// 화면과 무관한 순수 로직. 앞 공정의 값이 그대로 쌓이므로 장면이 바뀌어도 모습이 이어진다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>전극 하나(양극 또는 음극)의 변화.</summary>
    public enum El { Powder, Solvent, Mix, Bubbles, Drain, Foil, Coat, Dry, Gauge, Roll, Feed, Press, Slit, Rewind, Count }

    /// <summary>두 전극이 합쳐진 뒤(노칭 ~ 에이징)의 변화.</summary>
    public enum Ce
    {
        Strip, Notch, Sheets, Dried, Lami, Lay, Stack, Compress, Tabs, Weld, Cup, Insert, Lid, Seal,
        Vacuum, Fill, Evac, Close, Wet, Tray, Charge, Sei, Gas, Hot, Days, Pierce, Reseal, Trim, Edge,
        Measure, Grade, Check,
        /// <summary>낱장으로 자름 · 선반에 들어감 · 상온 선반으로 옮김 · 챔버 닫힘 · 챔버 진공 · 벨트로 나감 (22_flow_match).</summary>
        Slice, Shelf, Room, Chamber, Draw, Exit, Count,
    }

    public sealed class WorkpieceState
    {
        public readonly float[] Cathode = new float[(int)El.Count];
        public readonly float[] Anode = new float[(int)El.Count];
        public readonly float[] Cell = new float[(int)Ce.Count];

        /// <summary>원통형 조립의 변화 (CylinderTimeline).</summary>
        public readonly float[] Cylinder = new float[(int)Cy.Count];

        public float[] Electrode(bool cathode) => cathode ? Cathode : Anode;
        public float this[Ce k] => Cell[(int)k];
        public float this[Cy k] => Cylinder[(int)k];

        /// <summary>모든 값을 한 줄로 (테스트·비교용).</summary>
        public IEnumerable<float> All() => Cathode.Concat(Anode).Concat(Cell).Concat(Cylinder);
    }

    public static class WorkpieceTimeline
    {
        /// <summary>from ~ to 구간만 0 → 1로 펼친 진행률.</summary>
        public static float Phase(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(1e-5f, to - from));

        /// <summary>장면 하나의 변화를 더한다. t = 0이면 아무것도 바뀌지 않고, t = 1이면 그 단계가 끝난 모습.</summary>
        public static void Apply(WorkpieceState s, string stepId, string tag, float t)
        {
            t = Mathf.Clamp01(t);
            if (CylinderTimeline.Owns(stepId)) { CylinderTimeline.Apply(s, stepId, tag, t); return; }
            var e = s.Electrode(stepId == null || !stepId.StartsWith("anode"));
            var c = s.Cell;
            void E(El k, float to, float p) => e[(int)k] = Mathf.Lerp(e[(int)k], to, p);
            void C(Ce k, float to, float p) => c[(int)k] = Mathf.Lerp(c[(int)k], to, p);

            switch (DetailCatalog.KindOf(stepId) + "/" + tag)
            {
                case "mixing/feed": E(El.Powder, 1, t); break;
                case "mixing/solvent": E(El.Solvent, 1, t); break;
                case "mixing/stir": E(El.Mix, 1, t); E(El.Bubbles, 1, Phase(t, 0.2f, 1f)); break;
                case "mixing/degas": E(El.Bubbles, 0, t); break;
                case "mixing/discharge": E(El.Drain, 1, t); break;

                case "coating/unwind": E(El.Foil, 1, t); break;
                case "coating/die": E(El.Coat, 1, t); break;
                case "coating/dry": E(El.Dry, 1, t); break;
                case "coating/gauge": E(El.Gauge, 1, t); break;
                case "coating/rewind": E(El.Roll, 1, t); break;

                case "press/feed": E(El.Feed, 1, t); break;
                case "press/press": E(El.Press, 1, t); break;
                case "slit/slit": E(El.Slit, 1, t); break;
                case "slit/rewind": E(El.Rewind, 1, t); break;

                case "notching/feed": C(Ce.Strip, 1, t); break;
                case "notching/notch": C(Ce.Notch, 1, t); break;
                case "notching/cut": C(Ce.Slice, 1, MachineCycle.DeformOnce("notching", t)); break;   // 칼날이 지나간 만큼만 벌어진다
                case "notching/transfer": C(Ce.Sheets, 1, t); break;
                case "vacuum_dry/dry": C(Ce.Dried, 1, t); break;

                case "lami/lami": C(Ce.Lami, 1, t); break;
                case "stack/stack": C(Ce.Stack, 1, t); break;
                case "fold/lay": C(Ce.Lay, 1, t); break;
                case "fold/fold": C(Ce.Stack, 1, t); break;
                case "zfold/fold": C(Ce.Stack, 0.35f, t); break;
                case "zfold/stack": C(Ce.Stack, 1, t); break;
                case "hotpress/press": C(Ce.Compress, 1, t); break;
                case "tab_weld/gather": C(Ce.Tabs, 1, t); break;
                case "tab_weld/lead": C(Ce.Weld, 1, t); break;

                // 칼·금형·바가 닿는 순간 변하도록 사이클 시간표를 따른다 (docs/design/12_machine_motion.md)
                case "forming/form": C(Ce.Cup, 1, MachineCycle.DeformOnce("forming", t)); break;
                case "insert_seal/insert": C(Ce.Insert, 1, Phase(t, 0f, 0.6f)); C(Ce.Lid, 1, Phase(t, 0.6f, 1f)); break;
                case "insert_seal/seal": C(Ce.Seal, 1, t); break;

                case "filling/vacuum": C(Ce.Vacuum, 1, t); break;
                case "filling/inject": C(Ce.Fill, 1, t); break;
                case "vacuum_seal/evacuate": C(Ce.Evac, 1, t); break;
                case "vacuum_seal/close": C(Ce.Close, 1, MachineCycle.DeformOnce("vacuum_seal", t)); break;
                case "wetting/shelve":
                case "hot_aging/shelve": C(Ce.Shelf, 1, t); break;
                case "wetting/wet": C(Ce.Wet, 1, t); break;

                case "formation/load": C(Ce.Tray, 1, t); C(Ce.Shelf, 0, t); break;
                case "formation/charge": C(Ce.Charge, 1, t); C(Ce.Sei, 1, t); C(Ce.Gas, 0.7f, t); break;

                case "hot_aging/hot": C(Ce.Hot, 1, t); C(Ce.Gas, 1, t); break;
                case "rt_aging/move": C(Ce.Room, 1, t); break;
                case "rt_aging/age": C(Ce.Days, 1, t); break;
                case "rt_aging/leave": C(Ce.Shelf, 0, t); break;
                case "degassing/shut": C(Ce.Chamber, 1, t); break;
                case "degassing/pump": C(Ce.Draw, 1, t); break;
                case "degassing/degas":
                {
                    float ph = MachineCycle.StagePhase("degassing", "degas", t);
                    C(Ce.Pierce, 1, t >= 1f ? 1f : MachineCycle.Deform01("degassing", ph));
                    C(Ce.Gas, 0, t >= 1f ? 1f : Phase(ph, 0.4f, 0.8f));
                    break;
                }
                case "degassing/reseal": C(Ce.Reseal, 1, t); break;
                // 공기를 채운 뒤에 창이 올라간다
                case "degassing/open": C(Ce.Draw, 0, Phase(t, 0f, 0.4f)); C(Ce.Chamber, 0, Phase(t, 0.4f, 1f)); break;
                case "trimming/trim": C(Ce.Trim, 1, t >= 1f ? 1f : Phase(MachineCycle.StagePhase("trimming", "trim", t), 0.38f, 0.7f)); break;
                case "trimming/edge": C(Ce.Edge, 1, t); break;
                case "trimming/exit": C(Ce.Exit, 1, t); break;

                case "cycling/discharge": C(Ce.Charge, 0.05f, t); C(Ce.Measure, 1, t); break;
                case "cycling/recharge": C(Ce.Charge, 1, t); break;
                case "grading/grade": C(Ce.Grade, 1, t); break;
                case "inspection/check": C(Ce.Check, 1, t); break;
            }
        }

        /// <summary>공정 순서 chain에서 stepIndex번째 공정 · stageIndex번째 단계를 t만큼 진행한 모습.</summary>
        public static WorkpieceState At(IList<string> chain, int stepIndex, int stageIndex, float t)
        {
            var s = new WorkpieceState();
            for (int i = 0; i < chain.Count && i <= stepIndex; i++)
            {
                var stages = DetailCatalog.For(chain[i]);
                for (int k = 0; k < stages.Length; k++)
                {
                    if (i == stepIndex && k > stageIndex) break;
                    Apply(s, chain[i], stages[k].Tag, i == stepIndex && k == stageIndex ? t : 1f);
                }
            }
            return s;
        }

        /// <summary>장면의 지금 동작과 그 진행률. 옮기는 동안에는 방금 끝난 동작의 끝에 머문다.</summary>
        public static (int stage, float t) Locate(Segment seg, float progress) =>
            seg.IsMove ? (Mathf.Max(0, DetailCatalog.For(seg.StepId).Length - 1), 1f) : Locate(seg.StepId, seg.StageIndex, progress, seg.Parts);

        /// <summary>세부 단계가 없는 장면(전체 흐름·따라가기)은 공정 진행률을 단계들로 나눠 압축해 보여준다.</summary>
        /// <param name="parts">동작마다의 초. 없으면 똑같이 나눈다.</param>
        public static (int stage, float t) Locate(string stepId, int stageIndex, float progress, float[] parts = null)
        {
            int n = DetailCatalog.For(stepId).Length;
            if (stageIndex >= 0 || n == 0) return (Mathf.Max(0, stageIndex), Mathf.Clamp01(progress));
            if (parts != null && parts.Length == n)
            {
                float left = 0f;
                foreach (var p in parts) left += p;
                left *= Mathf.Clamp01(progress);
                for (int i = 0; i < n; i++)
                {
                    if (left < parts[i] || i == n - 1) return (i, Mathf.Clamp01(left / Mathf.Max(0.001f, parts[i])));
                    left -= parts[i];
                }
            }
            float x = Mathf.Clamp01(progress) * n;
            int k = Mathf.Min(n - 1, (int)x);
            return (k, Mathf.Clamp01(x - k));
        }

        // ── 작업물 이름과 실시간 숫자 ──────────────────────

        public static string NameOf(string stepId, string tag)
        {
            if (CylinderTimeline.Owns(stepId)) return CylinderTimeline.NameOf(stepId, tag);
            string p = stepId != null && stepId.StartsWith("anode") ? "음극" : "양극";
            switch (DetailCatalog.KindOf(stepId) + "/" + tag)
            {
                case "mixing/feed": return p == "양극" ? $"{UiText.CathodeName(GameSession.Cathode)} 양극 가루" : "음극 가루";
                case "mixing/solvent": return p + " 가루 + 용매";
                case "mixing/stir": return "섞이는 중인 " + p + " 슬러리";
                case "mixing/degas":
                case "mixing/discharge": return p + " 슬러리";
                case "coating/unwind": return p == "양극" ? "알루미늄 호일" : "구리 호일";
                case "coating/die": return "젖은 " + p + " 시트";
                case "coating/dry": return "마르는 중인 " + p + " 시트";
                case "coating/gauge": return "마른 " + p + " 시트";
                case "coating/rewind": return p + " 전극 롤";
                case "press/feed": return p + " 시트 (압착 전)";
                case "press/press": return "눌리는 중인 " + p + " 시트";
                case "slit/slit": return "폭대로 자른 " + p + " 시트";
                case "slit/rewind": return p + " 전극 롤 2개";
                case "notching/feed": return "양극·음극 시트";
                case "notching/notch": return "탭 모양을 따는 전극";
                case "notching/cut": return "한 장씩 잘리는 전극";
                case "notching/transfer": return "낱장 전극";
                case "vacuum_dry/dry": return "마르는 중인 낱장 전극";
                case "lami/lami": return "붙인 전극 묶음 (단위 셀)";
                case "fold/lay": return "분리막 띠에 올린 단위 셀";
                case "fold/fold": return "말아 접는 전극 묶음";
                case "zfold/fold": return "Z자로 접는 분리막과 전극";
                case "stack/stack":
                case "zfold/stack": return "쌓이는 전극 스택";
                case "hotpress/press": return "눌러 붙인 스택";
                case "tab_weld/gather": return "탭을 모은 전극 스택";
                case "tab_weld/lead": return "리드를 붙인 전극 스택";
                case "forming/form": return "파우치 필름";
                case "insert_seal/insert": return "스택을 담은 파우치";
                case "insert_seal/seal": return "세 변을 붙인 파우치";
                case "filling/vacuum": return "공기를 뺀 파우치";
                case "filling/inject": return "전해액을 넣는 셀";
                case "vacuum_seal/evacuate": return "달라붙는 파우치";
                case "vacuum_seal/close": return "완전히 닫힌 셀";
                case "wetting/shelve": return "선반에 올리는 셀";
                case "wetting/wet": return "전해액이 스며드는 셀";
                case "formation/load": return "충방전기에 꽂은 셀";
                case "formation/charge": return "처음 충전되는 셀";
                case "hot_aging/shelve": return "따뜻한 방에 넣는 셀";
                case "hot_aging/hot": return "따뜻한 방의 셀";
                case "rt_aging/move": return "상온 선반으로 옮기는 셀";
                case "rt_aging/age": return "상온에서 쉬는 셀";
                case "rt_aging/leave": return "선반에서 꺼내는 셀";
                case "degassing/shut": return "챔버에 넣은 셀";
                case "degassing/pump": return "진공 속에서 부푸는 셀";
                case "degassing/open": return "가스를 다 뺀 셀";
                case "degassing/degas": return "가스를 빼는 셀";
                case "degassing/reseal": return "다시 붙인 셀";
                case "trimming/trim": return "주머니를 자르는 셀";
                case "trimming/edge": return "가장자리를 접는 셀";
                case "trimming/exit": return "크기가 정해진 셀";
                case "cycling/discharge": return "방전하며 용량을 재는 셀";
                case "cycling/recharge": return "다시 충전하는 셀";
                case "grading/grade": return "등급을 받는 셀";
                case "inspection/check": return "마지막 검사 중인 셀";
            }
            return "작업물";
        }

        /// <summary>작업물 화면에 크게 보여줄 숫자 한 줄. 계산값과 사용자가 정한 조건만 쓴다 (없으면 진행 정도).</summary>
        public static string Readout(WorkpieceState s, WorkpieceSpec w, string stepId, string tag)
        {
            if (CylinderTimeline.Owns(stepId)) return CylinderTimeline.Readout(s, w, stepId, tag);
            bool cat = stepId == null || !stepId.StartsWith("anode");
            var e = s.Electrode(cat);
            string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
            switch (DetailCatalog.KindOf(stepId) + "/" + tag)
            {
                case "mixing/stir": return "섞는 중 " + Pct(e[(int)El.Mix]);
                case "coating/die": return $"젖은 두께 {w.WetUm(cat):0} µm";
                case "coating/dry": return $"마르며 얇아짐 {w.WetUm(cat):0} → {w.DryUm(cat):0} µm";
                case "coating/gauge": return $"마른 두께 {w.DryUm(cat):0} µm";
                case "press/press": return $"눌러서 {w.DryUm(cat):0} → {w.PressedUm(cat):0} µm";
                case "stack/stack":
                case "fold/fold":
                case "zfold/fold":
                case "zfold/stack": return $"양극 {Mathf.RoundToInt(s[Ce.Stack] * w.Layers)} / {w.Layers}장";
                case "tab_weld/lead": return $"접합 저항 {w.WeldRel:0.00}배 (추천 용접 = 1)";
                case "insert_seal/seal": return $"붙인 변 {Mathf.Min(3, Mathf.FloorToInt(s[Ce.Seal] * 3f + 0.001f))} / 4";
                case "filling/inject": return $"전해액 {s[Ce.Fill] * w.ElectrolyteG:0.0} / {w.ElectrolyteG:0.0} g";
                case "vacuum_seal/close": return $"붙인 변 {(s[Ce.Close] > 0.8f ? 4 : 3)} / 4";
                case "wetting/wet": return "함침 진행 " + Pct(s[Ce.Wet]);
                case "formation/charge":
                case "cycling/recharge": return "충전 " + Pct(s[Ce.Charge]);
                case "hot_aging/hot": return w.HotDays <= 0f ? "0일 (건너뜀)" : $"{s[Ce.Hot] * w.HotDays:0.0} / {w.HotDays:0.#}일 · {w.HotTemp:0} °C";
                case "rt_aging/age": return $"{s[Ce.Days] * w.AgingDays:0.0} / {w.AgingDays:0.#}일 · {w.AgingTemp:0} °C";
                case "degassing/pump": return "공기 빼는 중 " + Pct(s[Ce.Draw]);
                case "trimming/trim": return s[Ce.Trim] > 0.9f ? $"셀 폭 {w.CellW:0} mm" : "";
                case "cycling/discharge": return w.CapacityAh > 0f ? $"나온 용량 {s[Ce.Measure] * w.CapacityAh:0.0} / {w.CapacityAh:0.0} Ah" : "";
                case "grading/grade": return s[Ce.Grade] > 0.6f ? $"등급 {w.GradeName} (학습용 기준)" : "";
                case "inspection/check":
                    return $"확인 {WorkpieceSpec.CheckedCount(s[Ce.Check])} / 5 · 통과 {w.PassedUpTo(s[Ce.Check])}";
            }
            return "";
        }
    }

    /// <summary>작업물 크기·장 수·결함. 모두 계산 결과(StepResult.outputs)와 사용자 조건에서 온다 (IT-20·21).</summary>
    public sealed class WorkpieceSpec
    {
        public float SheetW = 100f, SheetH = 200f;               // 양극 낱장 (mm)
        public float CellW = 114f, CellL = 224f, CellT = 8f;     // 완성 셀 (mm)
        public float WetC = 180f, DryC = 92f, PressC = 63f, WetA = 200f, DryA = 100f, PressA = 80f; // 한 면 두께 (µm)
        public float SeparatorUm = 16f, SealMm = 5f, TabSpaceMm = 10f, OverhangMm = 1f;
        public float ElectrolyteG = 10f, AgingDays = 7f;
        /// <summary>정렬 공차 (mm).</summary>
        public float TolMm = 0.3f;
        public int Layers = 20;
        // ── 원통형 (mm). 와인딩·캔 조립 결과와 조건에서 온다 ──
        public bool IsCylinder => ProcessCatalog.IsCylinder(Method);
        public bool Tabless => Method == "winding_tabless";
        public string CanSize = "21700";
        public float DiaMm = 21f, HeightMm = 70f, WallMm = 0.22f, BaseMm = 0.3f;
        /// <summary>젤리롤 바깥지름 · 가운데 빈 곳 지름 · 네 겹 한 바퀴의 두께.</summary>
        public float RollMm = 20.16f, CoreMm = 4f, LayerMm = 0.33f;
        /// <summary>계산한 감은 수 (화면에는 최대 ShownTurns바퀴만 그린다).</summary>
        public float Turns = 24f;
        public float CathodeLenMm = 900f, AnodeLenMm = 960f, CathodeHighMm = 65f, FoilMohm;
        /// <summary>조건 (추천 대비 %). 노칭 구간 비율은 0~1.</summary>
        public float TensionPct = 100f, SpeedPct = 100f, BeadPct = 100f, CrimpPct = 100f, WeldPct = 100f, NotchShare = 0.75f;
        public float DryTempC = 90f, DryHours = 24f;
        /// <summary>크림핑 밀봉 정도 (0~1).</summary>
        public float CrimpSeal = 1f;
        public const int MaxShownTurns = 14;
        public int ShownTurns => Mathf.Clamp(Mathf.RoundToInt(Turns), 1, MaxShownTurns);

        /// <summary>합치는 방식 (적층 lami_stack · stack_fold · azs / 와인딩 winding · winding_tabless).</summary>
        public string Method = "lami_stack";
        public bool Azs => Method == "azs";
        public float HotDays = 1f, HotTemp = 45f, AgingTemp = 25f, WeldRel = 1f, WeldArea = 0.9f, CapacityAh;
        public int Grade = 3;
        public string GradeName => Grade >= 3 ? "A" : Grade == 2 ? "B" : "C";
        public static readonly string[] QcNames = { "전압", "저항", "두께", "외관", "누액" };
        static readonly string[] qcKeys = { "qc_voltage", "qc_resistance", "qc_thickness", "qc_visual", "qc_leak" };
        /// <summary>QcNames 순서의 통과 여부.</summary>
        public readonly bool[] Qc = { true, true, true, true, true };
        /// <summary>0.2C 방전 곡선(계산값)을 0~1 상자에 맞춘 점. 없으면 비어 있음.</summary>
        public readonly List<Vector2> Discharge = new List<Vector2>();

        public static int CheckedCount(float check) => Mathf.Clamp(Mathf.FloorToInt(check * 5f + 0.001f), 0, 5);

        /// <summary>검사를 check(0~1)만큼 했을 때 통과한 항목 수.</summary>
        public int PassedUpTo(float check)
        {
            int n = CheckedCount(check), ok = 0;
            for (int i = 0; i < n; i++) if (Qc[i]) ok++;
            return ok;
        }

        public readonly Dictionary<string, (string id, double score)> Risks = new Dictionary<string, (string, double)>();

        public float WetUm(bool cathode) => cathode ? WetC : WetA;
        public float DryUm(bool cathode) => cathode ? DryC : DryA;
        public float PressedUm(bool cathode) => cathode ? PressC : PressA;

        /// <summary>화면에 쌓아 보여줄 양극 장 수 (실제 장 수를 줄여서).</summary>
        public int ShownCathodes => Mathf.Clamp(Mathf.RoundToInt(Layers / 7f) + 1, 1, 9);

        /// <summary>그 공정의 가장 큰 리스크가 보통 이상일 때만 id (IT-19와 같은 기준).</summary>
        public string Defect(string stepId) =>
            stepId != null && Risks.TryGetValue(stepId, out var r) && r.score >= 0.33 ? r.id : null;

        public static WorkpieceSpec From(SimulateResponse r, SimulateRequest req)
        {
            var w = new WorkpieceSpec { Method = ProcessCatalog.IsMethod(req?.StackingMethod) ? req.StackingMethod : ProcessCatalog.MethodsOf(req?.CellType)[0] };
            if (Consts.Loaded)
            {
                w.SeparatorUm = (float)Consts.Cell["separator_um"];
                w.SealMm = (float)Consts.Cell["seal_width_mm"];
                w.TabSpaceMm = (float)Consts.Cell["tab_space_mm"];
                w.OverhangMm = (float)Consts.Cell["design_overhang_mm"];
            }
            if (r == null) return w;
            float Out(string step, string key, float fallback)
            {
                var sr = r.Steps.FirstOrDefault(x => x.StepId == step);
                return sr != null && sr.Outputs.TryGetValue(key, out var m) ? (float)m.Value : fallback;
            }
            string stack = w.Method;
            if (w.IsCylinder) w.OverhangMm = (float)Consts.Cylinder["overhang_mm"];
            w.WetC = Out("cathode.coating", "wet_thickness_um", w.WetC);
            w.DryC = Out("cathode.coating", "dry_thickness_um", w.DryC);
            w.PressC = Out("cathode.rs", "thickness_um", w.PressC);
            w.WetA = Out("anode.coating", "wet_thickness_um", w.WetA);
            w.DryA = Out("anode.coating", "dry_thickness_um", w.DryA);
            w.PressA = Out("anode.rs", "thickness_um", w.PressA);
            if (w.IsCylinder) w.ReadCylinder(Out, req);
            w.SheetW = Out("nd", "sheet_width_mm", w.SheetW);
            w.SheetH = Out("nd", "sheet_height_mm", w.SheetH);
            w.Layers = Mathf.Max(1, Mathf.RoundToInt(Out(stack, "n_layers", w.Layers)));
            w.TolMm = Mathf.Max(0f, w.OverhangMm - Out(stack, "overhang_margin_mm", w.OverhangMm - w.TolMm));
            w.CellW = Out("pkg", "cell_width_mm", w.CellW);
            w.CellL = Out("pkg", "cell_length_mm", w.CellL);
            w.CellT = Out("pkg", "cell_thickness_mm", w.CellT);
            w.ElectrolyteG = Out("filling", "electrolyte_g", w.ElectrolyteG);
            w.WeldRel = Out("tab_weld", "weld_resistance_rel", w.WeldRel);
            w.WeldArea = Out("tab_weld", "weld_area_idx", w.WeldArea);
            w.CapacityAh = Out("grading", "measured_capacity_ah", 0f);
            w.Grade = Mathf.RoundToInt(Out("grading", "grade", 3f));
            for (int i = 0; i < qcKeys.Length; i++) w.Qc[i] = Out("grading", qcKeys[i], 1f) > 0.5f;
            var curve = r.Performance?.Curves?.FirstOrDefault();
            if (curve != null && curve.X.Count > 1)
            {
                double x1 = curve.X.Max(), y0 = curve.Y.Min(), y1 = curve.Y.Max();
                for (int i = 0; i < curve.X.Count; i++)
                    w.Discharge.Add(new Vector2((float)(curve.X[i] / Math.Max(1e-9, x1)), (float)((curve.Y[i] - y0) / Math.Max(1e-9, y1 - y0))));
            }
            foreach (var sr in r.Steps)
            {
                var top = sr.Risks.OrderByDescending(x => x.Score).FirstOrDefault();
                if (top != null) w.Risks[sr.StepId] = (top.Id, top.Score);
            }
            w.AgingDays = In(req, "aging_degassing", "aging_days", 7f);
            w.AgingTemp = In(req, "aging_degassing", "aging_temp_c", 25f);
            w.HotDays = In(req, "aging_degassing", "hot_days", 1f);
            w.HotTemp = In(req, "aging_degassing", "hot_temp_c", 45f);
            return w;
        }

        /// <summary>요청에 적힌 조건 값, 없으면 사양의 기본값.</summary>
        static object InRaw(SimulateRequest req, string step, string key)
        {
            if (req != null && req.Conditions.TryGetValue(step, out var d) && d != null && d.TryGetValue(key, out var v) && v != null) return v;
            return VisualParams.SpecsOf(step).TryGetValue(key, out var spec) ? spec.DefaultValue() : null;
        }

        static float In(SimulateRequest req, string step, string key, float fallback)
        {
            var v = InRaw(req, step, key);
            if (v == null) return fallback;
            try { return Convert.ToSingle(v, CultureInfo.InvariantCulture); }
            catch (Exception) { return fallback; }
        }

        void ReadCylinder(Func<string, string, float, float> Out, SimulateRequest req)
        {
            CanSize = Convert.ToString(InRaw(req, Method, "can_size"), CultureInfo.InvariantCulture);
            if (string.IsNullOrEmpty(CanSize)) CanSize = Tabless ? "4680" : "21700";
            var can = Consts.Can(CanSize);
            DiaMm = (float)can.DiameterMm;
            HeightMm = (float)can.HeightMm;
            WallMm = (float)can.WallMm;
            BaseMm = (float)can.BaseMm;
            CoreMm = In(req, Method, "core_mm", Tabless ? 5f : 4f);
            RollMm = Out(Method, "roll_diameter_mm", (float)can.RollDiameterMm);
            Turns = Out(Method, "n_turns", Turns);
            LayerMm = (RollMm - CoreMm) / Mathf.Max(0.1f, 2f * Turns);
            CathodeLenMm = Out(Method, "cathode_length_mm", CathodeLenMm);
            AnodeLenMm = Out(Method, "anode_length_mm", AnodeLenMm);
            CathodeHighMm = Out(Method, "cathode_height_mm", CathodeHighMm);
            FoilMohm = Out(Method, "foil_resistance_mohm", 0f);
            TensionPct = In(req, Method, "tension_pct", 100f);
            SpeedPct = In(req, Method, "speed_pct", 100f);
            NotchShare = In(req, Method, "notch_share_pct", 75f) / 100f;
            WeldPct = In(req, "tab_weld", "weld_energy_pct", 100f);
            BeadPct = In(req, "can_assembly", "bead_depth_pct", 100f);
            CrimpPct = In(req, "can_assembly", "crimp_pressure_pct", 100f);
            CrimpSeal = Out("can_assembly", "seal_strength_idx", 1f);
            DryTempC = In(req, "cell_drying", "dry_temp_c", 90f);
            DryHours = In(req, "cell_drying", "dry_time_h", 24f);
        }
    }

    /// <summary>완성 셀의 층 순서와 분해 보기 배치 (UT-26).</summary>
    public static class CellLayers
    {
        public enum Kind { Anode, Separator, Cathode }

        /// <summary>아래 → 위: 음극으로 시작해 음극으로 끝나고 전극 사이마다 분리막.</summary>
        public static List<Kind> Order(int cathodes)
        {
            var list = new List<Kind> { Kind.Anode };
            for (int i = 0; i < Mathf.Max(1, cathodes); i++)
            {
                list.Add(Kind.Separator);
                list.Add(Kind.Cathode);
                list.Add(Kind.Separator);
                list.Add(Kind.Anode);
            }
            return list;
        }

        /// <summary>층 가운데 높이 (0을 중심으로 대칭). explode 0 = 붙음, 1 = 벌어짐.</summary>
        public static float[] Heights(int count, float thickness, float gap, float explode)
        {
            float pitch = thickness + gap * Mathf.Clamp01(explode);
            var h = new float[count];
            for (int i = 0; i < count; i++) h[i] = (i - (count - 1) * 0.5f) * pitch;
            return h;
        }
    }
}
