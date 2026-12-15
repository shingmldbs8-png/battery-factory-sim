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
        Strip, Notch, Sheets, Dried, Lami, Stack, Compress, Tabs, Cup, Insert, Lid, Seal,
        Vacuum, Fill, Wet, Tray, Charge, Sei, Gas, Days, Pierce, Reseal, Trim, Count,
    }

    public sealed class WorkpieceState
    {
        public readonly float[] Cathode = new float[(int)El.Count];
        public readonly float[] Anode = new float[(int)El.Count];
        public readonly float[] Cell = new float[(int)Ce.Count];

        public float[] Electrode(bool cathode) => cathode ? Cathode : Anode;
        public float this[Ce k] => Cell[(int)k];

        /// <summary>모든 값을 한 줄로 (테스트·비교용).</summary>
        public IEnumerable<float> All() => Cathode.Concat(Anode).Concat(Cell);
    }

    public static class WorkpieceTimeline
    {
        /// <summary>from ~ to 구간만 0 → 1로 펼친 진행률.</summary>
        public static float Phase(float t, float from, float to) => Mathf.Clamp01((t - from) / Mathf.Max(1e-5f, to - from));

        /// <summary>장면 하나의 변화를 더한다. t = 0이면 아무것도 바뀌지 않고, t = 1이면 그 단계가 끝난 모습.</summary>
        public static void Apply(WorkpieceState s, string stepId, string tag, float t)
        {
            t = Mathf.Clamp01(t);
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

                case "rs/feed": E(El.Feed, 1, t); break;
                case "rs/press": E(El.Press, 1, t); break;
                case "rs/slit": E(El.Slit, 1, t); break;
                case "rs/rewind": E(El.Rewind, 1, t); break;

                case "nd/feed": C(Ce.Strip, 1, t); break;
                case "nd/notch": C(Ce.Notch, 1, t); break;
                case "nd/transfer": C(Ce.Sheets, 1, t); break;
                case "nd/dry": C(Ce.Dried, 1, t); break;

                case "lami_stack/lami": C(Ce.Lami, 1, t); break;
                case "lami_stack/stack": C(Ce.Stack, 1, t); break;
                case "azs/fold": C(Ce.Stack, 0.35f, t); break;
                case "azs/stack": C(Ce.Stack, 1, t); break;
                case "azs/press": C(Ce.Compress, 1, t); break;
                case "lami_stack/tab":
                case "azs/tab": C(Ce.Tabs, 1, t); break;

                case "pkg/form": C(Ce.Cup, 1, t); break;
                case "pkg/insert": C(Ce.Insert, 1, Phase(t, 0f, 0.6f)); C(Ce.Lid, 1, Phase(t, 0.6f, 1f)); break;
                case "pkg/seal": C(Ce.Seal, 1, t); break;

                case "filling/vacuum": C(Ce.Vacuum, 1, t); break;
                case "filling/inject": C(Ce.Fill, 1, t); break;
                case "filling/wet": C(Ce.Wet, 1, t); break;

                case "formation/load": C(Ce.Tray, 1, t); break;
                case "formation/charge": C(Ce.Charge, 1, t); C(Ce.Sei, 1, t); C(Ce.Gas, 0.7f, t); break;
                case "formation/discharge": C(Ce.Charge, 0.1f, t); break;

                case "aging_degassing/age": C(Ce.Days, 1, t); C(Ce.Gas, 1, t); break;
                case "aging_degassing/degas": C(Ce.Pierce, 1, Phase(t, 0f, 0.25f)); C(Ce.Gas, 0, Phase(t, 0.25f, 1f)); break;
                case "aging_degassing/reseal": C(Ce.Reseal, 1, Phase(t, 0f, 0.45f)); C(Ce.Trim, 1, Phase(t, 0.5f, 1f)); break;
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

        /// <summary>세부 단계가 없는 장면(전체 흐름·따라가기)은 공정 진행률을 단계들로 나눠 압축해 보여준다.</summary>
        public static (int stage, float t) Locate(string stepId, int stageIndex, float progress)
        {
            int n = DetailCatalog.For(stepId).Length;
            if (stageIndex >= 0 || n == 0) return (Mathf.Max(0, stageIndex), Mathf.Clamp01(progress));
            float x = Mathf.Clamp01(progress) * n;
            int k = Mathf.Min(n - 1, (int)x);
            return (k, Mathf.Clamp01(x - k));
        }

        // ── 작업물 이름과 실시간 숫자 ──────────────────────

        public static string NameOf(string stepId, string tag)
        {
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
                case "rs/feed": return p + " 시트 (압착 전)";
                case "rs/press": return "눌리는 중인 " + p + " 시트";
                case "rs/slit": return "폭대로 자른 " + p + " 시트";
                case "rs/rewind": return p + " 전극 롤 2개";
                case "nd/feed": return "양극·음극 시트";
                case "nd/notch": return "탭 모양을 따는 전극";
                case "nd/transfer": return "낱장 전극";
                case "nd/dry": return "마른 낱장 전극";
                case "lami_stack/lami": return "붙인 전극 묶음 (단위 셀)";
                case "azs/fold": return "Z자로 접는 분리막과 전극";
                case "lami_stack/stack":
                case "azs/stack": return "쌓이는 전극 스택";
                case "azs/press": return "눌러 붙인 스택";
                case "lami_stack/tab":
                case "azs/tab": return "전극 스택";
                case "pkg/form": return "파우치 필름";
                case "pkg/insert": return "스택을 담은 파우치";
                case "pkg/seal": return "세 변을 붙인 파우치";
                case "filling/vacuum": return "공기를 뺀 파우치";
                case "filling/inject": return "전해액을 넣는 셀";
                case "filling/wet": return "전해액이 스며드는 셀";
                case "formation/load": return "충방전기에 꽂은 셀";
                case "formation/charge": return "처음 충전되는 셀";
                case "formation/discharge": return "방전하며 용량을 재는 셀";
                case "aging_degassing/age": return "숙성 중인 셀";
                case "aging_degassing/degas": return "가스를 빼는 셀";
                case "aging_degassing/reseal": return "완성 직전의 셀";
            }
            return "작업물";
        }

        /// <summary>작업물 화면에 크게 보여줄 숫자 한 줄. 계산값과 사용자가 정한 조건만 쓴다 (없으면 진행 정도).</summary>
        public static string Readout(WorkpieceState s, WorkpieceSpec w, string stepId, string tag)
        {
            bool cat = stepId == null || !stepId.StartsWith("anode");
            var e = s.Electrode(cat);
            string Pct(float v) => Mathf.RoundToInt(v * 100f) + "%";
            switch (DetailCatalog.KindOf(stepId) + "/" + tag)
            {
                case "mixing/stir": return "섞는 중 " + Pct(e[(int)El.Mix]);
                case "coating/die": return $"젖은 두께 {w.WetUm(cat):0} µm";
                case "coating/dry": return $"마르며 얇아짐 {w.WetUm(cat):0} → {w.DryUm(cat):0} µm";
                case "coating/gauge": return $"마른 두께 {w.DryUm(cat):0} µm";
                case "rs/press": return $"눌러서 {w.DryUm(cat):0} → {w.PressedUm(cat):0} µm";
                case "lami_stack/stack":
                case "azs/fold":
                case "azs/stack": return $"양극 {Mathf.RoundToInt(s[Ce.Stack] * w.Layers)} / {w.Layers}장";
                case "pkg/seal": return $"붙인 변 {Mathf.Min(3, Mathf.FloorToInt(s[Ce.Seal] * 3f + 0.001f))} / 3";
                case "filling/inject": return $"전해액 {s[Ce.Fill] * w.ElectrolyteG:0.0} / {w.ElectrolyteG:0.0} g";
                case "filling/wet": return "함침 진행 " + Pct(s[Ce.Wet]);
                case "formation/charge": return "충전 " + Pct(s[Ce.Charge]);
                case "formation/discharge": return "남은 충전량 " + Pct(s[Ce.Charge]);
                case "aging_degassing/age": return $"{s[Ce.Days] * w.AgingDays:0.0} / {w.AgingDays:0.#}일";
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
        public bool Azs;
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
            var w = new WorkpieceSpec { Azs = req?.StackingMethod == "azs" };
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
            string stack = w.Azs ? "azs" : "lami_stack";
            w.WetC = Out("cathode.coating", "wet_thickness_um", w.WetC);
            w.DryC = Out("cathode.coating", "dry_thickness_um", w.DryC);
            w.PressC = Out("cathode.rs", "thickness_um", w.PressC);
            w.WetA = Out("anode.coating", "wet_thickness_um", w.WetA);
            w.DryA = Out("anode.coating", "dry_thickness_um", w.DryA);
            w.PressA = Out("anode.rs", "thickness_um", w.PressA);
            w.SheetW = Out("nd", "sheet_width_mm", w.SheetW);
            w.SheetH = Out("nd", "sheet_height_mm", w.SheetH);
            w.Layers = Mathf.Max(1, Mathf.RoundToInt(Out(stack, "n_layers", w.Layers)));
            w.TolMm = Mathf.Max(0f, w.OverhangMm - Out(stack, "overhang_margin_mm", w.OverhangMm - w.TolMm));
            w.CellW = Out("pkg", "cell_width_mm", w.CellW);
            w.CellL = Out("pkg", "cell_length_mm", w.CellL);
            w.CellT = Out("pkg", "cell_thickness_mm", w.CellT);
            w.ElectrolyteG = Out("filling", "electrolyte_g", w.ElectrolyteG);
            foreach (var sr in r.Steps)
            {
                var top = sr.Risks.OrderByDescending(x => x.Score).FirstOrDefault();
                if (top != null) w.Risks[sr.StepId] = (top.Id, top.Score);
            }
            w.AgingDays = 7f;
            if (VisualParams.SpecsOf("aging_degassing").TryGetValue("aging_days", out var spec))
            {
                object v = null;
                if (req != null && req.Conditions.TryGetValue("aging_degassing", out var d) && d != null) d.TryGetValue("aging_days", out v);
                try { w.AgingDays = Convert.ToSingle(v ?? spec.DefaultValue(), CultureInfo.InvariantCulture); }
                catch (Exception) { w.AgingDays = 7f; }
            }
            return w;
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
