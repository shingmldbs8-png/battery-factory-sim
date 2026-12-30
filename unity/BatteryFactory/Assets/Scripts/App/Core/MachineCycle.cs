// 설비 한 사이클의 시간표: 칼·금형·바가 언제 내려오고, 언제 제품에 닿고, 언제 제품이 변하는지 (docs/design/12_machine_motion.md 12.5).
// 설비 부품과 제품 모양이 같은 함수를 읽어서 "닿는 순간 잘린다"가 어긋나지 않게 한다. 화면과 무관한 순수 로직 (UT-70~75).
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>제품이 어떻게 변하는지.</summary>
    public enum DeformKind { None, Cut, Split, Press, Form, Seal, Pierce, Place }

    /// <summary>도구 하나의 움직임. 위상은 한 사이클을 0~1로 본 값.</summary>
    public readonly struct ToolStroke
    {
        /// <summary>내려오기 시작 · 제품에 닿음 · 변형 끝(가장 낮은 곳) · 떨어지기 시작 · 다 올라감.</summary>
        public readonly float Down, Touch, DeformEnd, Hold, Up;
        /// <summary>닿는 순간의 도구 높이 (0 = 맨 위, 1 = 맨 아래). 성형처럼 닿은 뒤에도 더 누르는 도구는 작다.</summary>
        public readonly float TouchLevel;
        public readonly DeformKind Kind;

        public ToolStroke(DeformKind kind, float down, float touch, float deformEnd, float hold, float up, float touchLevel = 0.85f)
        {
            Kind = kind; Down = down; Touch = touch; DeformEnd = deformEnd; Hold = hold; Up = up; TouchLevel = touchLevel;
        }
    }

    public sealed class CycleSpec
    {
        public string Key;
        /// <summary>구간 이름과 시작·끝 (화면 설명용).</summary>
        public (string name, float from, float to)[] Segments;
        public ToolStroke[] Tools;
    }

    public static class MachineCycle
    {
        static float Phase(float t, float a, float b) => WorkpieceTimeline.Phase(t, a, b);
        static float Ease(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }

        /// <summary>공정 종류(DetailCatalog.KindOf) → 사이클. 연속 공정(롤프레스·슬리팅·코팅)은 없고 공간 기준 함수를 쓴다.</summary>
        public static readonly Dictionary<string, CycleSpec> Specs = new Dictionary<string, CycleSpec>
        {
            ["notching"] = new CycleSpec
            {
                Key = "notching",
                Segments = new[] { ("보냄", 0f, 0.35f), ("내려옴", 0.35f, 0.5f), ("자름", 0.5f, 0.6f), ("올라감", 0.6f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Cut, 0.35f, 0.5f, 0.58f, 0.6f, 0.85f) },
            },
            ["lami"] = new CycleSpec
            {
                Key = "lami",
                Segments = new[] { ("롤 통과", 0f, 0.7f), ("분리막 자름", 0.7f, 0.8f), ("내보냄", 0.8f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Cut, 0.65f, 0.75f, 0.79f, 0.8f, 0.92f) },
            },
            ["stack"] = new CycleSpec
            {
                Key = "stack",
                Segments = new[] { ("집기", 0f, 0.25f), ("옮김", 0.25f, 0.6f), ("내려놓기", 0.6f, 0.75f), ("복귀", 0.75f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Place, 0.45f, 0.6f, 0.7f, 0.75f, 0.9f, 0.9f) },
            },
            ["tab_weld"] = new CycleSpec
            {
                Key = "tab_weld",
                Segments = new[] { ("혼 내려옴", 0f, 0.3f), ("떨며 붙임", 0.3f, 0.6f), ("올라감", 0.6f, 0.7f), ("탭 끝 자름", 0.7f, 1f) },
                Tools = new[]
                {
                    new ToolStroke(DeformKind.Press, 0f, 0.3f, 0.55f, 0.6f, 0.7f, 0.8f),
                    new ToolStroke(DeformKind.Cut, 0.7f, 0.8f, 0.84f, 0.85f, 0.95f),
                },
            },
            ["forming"] = new CycleSpec
            {
                Key = "forming",
                Segments = new[] { ("펀치 내려옴", 0f, 0.5f), ("머묾", 0.5f, 0.6f), ("올라감", 0.6f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Form, 0f, 0.2f, 0.5f, 0.6f, 1f, 0.35f) },
            },
            ["insert_seal"] = new CycleSpec
            {
                Key = "insert_seal",
                Segments = new[] { ("바 내려옴", 0f, 0.3f), ("물기", 0.3f, 0.7f), ("올라감", 0.7f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Seal, 0f, 0.3f, 0.45f, 0.7f, 1f, 0.9f) },
            },
            ["vacuum_seal"] = new CycleSpec
            {
                Key = "vacuum_seal",
                Segments = new[] { ("바 내려옴", 0f, 0.3f), ("물기", 0.3f, 0.7f), ("올라감", 0.7f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Seal, 0f, 0.3f, 0.45f, 0.7f, 1f, 0.9f) },
            },
            ["degassing"] = new CycleSpec
            {
                Key = "degassing",
                Segments = new[] { ("챔버 닫힘", 0f, 0.2f), ("바늘", 0.2f, 0.4f), ("가스 빠짐", 0.4f, 0.8f), ("다시 붙임", 0.8f, 1f) },
                Tools = new[]
                {
                    new ToolStroke(DeformKind.Pierce, 0.2f, 0.3f, 0.38f, 0.4f, 0.5f, 0.8f),
                    new ToolStroke(DeformKind.Seal, 0.8f, 0.85f, 0.9f, 0.95f, 1f, 0.9f),
                },
            },
            ["trimming"] = new CycleSpec
            {
                Key = "trimming",
                Segments = new[] { ("칼 내려옴", 0f, 0.3f), ("자름", 0.3f, 0.4f), ("조각 빠짐", 0.4f, 0.7f), ("날개 접기", 0.7f, 1f) },
                Tools = new[] { new ToolStroke(DeformKind.Cut, 0f, 0.3f, 0.38f, 0.4f, 0.55f) },
            },
        };

        /// <summary>절단이 있는 공정 (UT-70).</summary>
        public static readonly string[] CuttingKeys = { "notching", "lami", "tab_weld", "trimming", "degassing" };

        public static CycleSpec Of(string key) => key != null && Specs.TryGetValue(key, out var s) ? s : null;

        static bool TryTool(string key, int tool, out ToolStroke s)
        {
            var spec = Of(key);
            if (spec == null || tool < 0 || tool >= spec.Tools.Length) { s = default; return false; }
            s = spec.Tools[tool];
            return true;
        }

        /// <summary>도구 높이 0(맨 위) ~ 1(맨 아래). 같은 위상이면 같은 값 (UT-75).</summary>
        public static float Tool01(string key, float phase, int tool = 0)
        {
            if (!TryTool(key, tool, out var s)) return 0f;
            float p = Mathf.Repeat(phase, 1f);
            if (p < s.Down) return 0f;
            if (p < s.Touch) return s.TouchLevel * Ease(Phase(p, s.Down, s.Touch));
            if (p < s.DeformEnd) return Mathf.Lerp(s.TouchLevel, 1f, Phase(p, s.Touch, s.DeformEnd));
            if (p < s.Hold) return 1f;
            if (p < s.Up) return 1f - Ease(Phase(p, s.Hold, s.Up));
            return 0f;
        }

        /// <summary>이 사이클 안에서 제품 변형 진행률. 닿는 순간 0에서 시작해 변형 끝에서 1 (UT-70·74).</summary>
        public static float Deform01(string key, float phase, int tool = 0)
        {
            if (!TryTool(key, tool, out var s)) return 0f;
            return Phase(Mathf.Repeat(phase, 1f), s.Touch, s.DeformEnd);
        }

        /// <summary>한 번만 도는 사이클(상세 보기 한 단계)의 변형: 1 이상이면 끝난 모습 1.</summary>
        public static float DeformOnce(string key, float phase, int tool = 0) =>
            phase >= 1f ? 1f : phase <= 0f ? 0f : Deform01(key, phase, tool);

        /// <summary>도구가 제품에 닿아 있는지.</summary>
        public static bool InContact(string key, float phase, int tool = 0)
        {
            if (!TryTool(key, tool, out var s)) return false;
            float p = Mathf.Repeat(phase, 1f);
            return p >= s.Touch && p <= s.Hold;
        }

        /// <summary>구간 하나의 진행률 (예: 노칭 "보냄" = 전극을 한 칸 보낸 정도).</summary>
        public static float Segment01(string key, string name, float phase)
        {
            var spec = Of(key);
            if (spec == null) return 0f;
            foreach (var (n, a, b) in spec.Segments)
                if (n == name) return Phase(Mathf.Repeat(phase, 1f), a, b);
            return 0f;
        }

        /// <summary>
        /// 공정 상세 보기의 세부 단계 진행률 t → 사이클 위상. 한 단계가 사이클 일부만 맡는 공정은 그 구간으로 옮긴다.
        /// 노칭처럼 한 단계에 여러 장을 자르면 pieces 사이클을 돈다.
        /// </summary>
        public static float StagePhase(string kind, string tag, float t, int pieces = 1)
        {
            t = Mathf.Clamp01(t);
            const float end = 0.9999f;   // 1이면 다음 사이클 처음(0)이 되므로 바로 앞에서 멈춘다
            switch (kind + "/" + tag)
            {
                case "trimming/trim": return Mathf.Min(t * 0.7f, end);
                case "trimming/edge": return Mathf.Min(0.7f + 0.3f * t, end);
                case "degassing/degas": return Mathf.Min(0.2f + 0.6f * t, end);   // 챔버를 닫는 일은 앞 단계가 맡는다
                case "degassing/reseal": return Mathf.Min(0.8f + 0.2f * t, end);
            }
            if (pieces > 1) return t >= 1f ? end : Mathf.Repeat(t * pieces, 1f);
            return Mathf.Min(t, end);
        }

        // ── 연속 공정: 공간 기준 ──────────────────────────

        /// <summary>롤프레스: 롤 틈(nipX)보다 앞은 압착 전 두께, 틈을 지나며 압착 뒤 두께 (UT-73).</summary>
        public static float PressThickness(float x, float nipX, float before, float after, float bite = 0.25f) =>
            Mathf.Lerp(before, after, Ease(Phase(x, nipX - bite, nipX)));

        /// <summary>선압 0~1 → 압착 뒤 두께 비율. 세게 누를수록 얇다.</summary>
        public static float PressedRatio(float lineLoad01) => Mathf.Lerp(0.85f, 0.62f, Mathf.Clamp01(lineLoad01));

        /// <summary>슬리팅: 칼 위치(폭 방향) → 띠 (z0, z1, 자투리 여부). 칼 n개 → 띠 n−1줄 + 가장자리 자투리 2줄 (UT-72).</summary>
        public static List<(float z0, float z1, bool scrap)> SlitLanes(float[] bladeZ, float webMin, float webMax)
        {
            var z = new List<float>(bladeZ);
            z.Sort();
            var lanes = new List<(float, float, bool)>();
            if (z.Count == 0) { lanes.Add((webMin, webMax, false)); return lanes; }
            if (z[0] > webMin) lanes.Add((webMin, z[0], true));
            for (int i = 0; i + 1 < z.Count; i++) lanes.Add((z[i], z[i + 1], false));
            if (z[z.Count - 1] < webMax) lanes.Add((z[z.Count - 1], webMax, true));
            return lanes;
        }

        /// <summary>판 하나를 칼 선에서 둘로 (길이 합 보존, UT-71).</summary>
        public static (float a, float b) Split(float length, float cut)
        {
            float c = Mathf.Clamp(cut, 0f, length);
            return (c, length - c);
        }

        /// <summary>노칭 한 칸(폭 pitch)의 탭 줄: 왼쪽 자투리 · 탭 · 오른쪽 자투리 폭. 셋의 합 = pitch (UT-71).</summary>
        public static (float left, float tab, float right) NotchRow(float pitch, float tabW, float tabX = 0f)
        {
            float tab = Mathf.Clamp(tabW, 0f, pitch);
            float left = Mathf.Clamp(pitch * 0.5f + tabX - tab * 0.5f, 0f, pitch - tab);
            return (left, tab, pitch - tab - left);
        }
    }
}
