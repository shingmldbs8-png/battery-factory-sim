// 화면 표시용 한국어 문구와 숫자 형식.
using System;
using System.Globalization;
using BatteryFactory.Sim;

namespace BatteryFactory.App
{
    public static class UiText
    {
        public static string LevelName(string level)
        {
            switch (level)
            {
                case Levels.Intermediate: return "중급";
                case Levels.Advanced: return "고급";
                default: return "초급";
            }
        }

        public static string CellTypeName(string t)
        {
            switch (t)
            {
                case "prismatic": return "각형";
                case "cylindrical": return "원통형";
                default: return "파우치";
            }
        }

        /// <summary>양극재 이름 (steps.json constants.cathodes).</summary>
        public static string CathodeName(string id)
        {
            id = id ?? Consts.DefaultCathode;
            return Consts.Cathodes != null && Consts.Cathodes.TryGetValue(id, out var c) ? c.Label : id.ToUpperInvariant();
        }

        /// <summary>선택 입력값의 화면 이름.</summary>
        public static string ChoiceName(string c)
        {
            switch (c)
            {
                case "line_load": return "선압 지정";
                case "density": return "목표 밀도";
                case "laser": return "레이저";
                case "die": return "금형";
                case "S": return "소형";
                case "M": return "중형";
                case "L": return "대형";
                case "winding": return "탭";
                case "winding_tabless": return "탭리스";
                default: return c;
            }
        }

        /// <summary>비교 결과의 바뀐 조건 한 줄: "양극 믹싱 · 입자 크기: 10.4 → 0.1 µm".</summary>
        public static string ChangedInput(ChangedInput c)
        {
            if (c.Step == "cell" && c.Input == "cathode_material")
                return $"양극재: {CathodeName(c.A as string)} → {CathodeName(c.B as string)}";
            var spec = VisualParams.SpecsOf(c.Step).TryGetValue(c.Input, out var s) ? s : null;
            string V(object v) => v == null ? "없음"
                : v is string t ? ChoiceName(t)
                : Convert.ToDouble(v, CultureInfo.InvariantCulture).ToString("0.###", CultureInfo.InvariantCulture);
            string unit = string.IsNullOrEmpty(spec?.Unit) ? "" : " " + spec.Unit;
            return $"{ProcessCatalog.NameOf(c.Step, c.Input)} · {spec?.Label ?? c.Input}: {V(c.A)} → {V(c.B)}{unit}";
        }

        public static string Arrow(string direction)
        {
            switch (direction)
            {
                case "up": return "↑";
                case "down": return "↓";
                default: return "→";
            }
        }

        public static string ConfidenceName(string c)
        {
            switch (c)
            {
                case "high": return "높음";
                case "medium": return "보통";
                default: return "경향";
            }
        }

        public static string RiskLevelName(string level)
        {
            switch (level)
            {
                case "high": return "높음";
                case "medium": return "보통";
                default: return "낮음";
            }
        }

        /// <summary>값 크기에 맞춰 유효숫자 3~4자리로.</summary>
        public static string Num(double v)
        {
            double a = Math.Abs(v);
            string fmt = a >= 1000 ? "N0" : a >= 100 ? "F1" : a >= 10 ? "F2" : a >= 1 ? "F2" : "F3";
            return v.ToString(fmt, CultureInfo.InvariantCulture);
        }

        /// <summary>엔진은 0~1 비율로 두고 화면에서만 퍼센트로 보여주는 지표 (공극률).</summary>
        public static bool IsPercentShown(string key) => key != null && key.EndsWith("porosity");

        /// <summary>지표에 맞춘 숫자 글: 공극률은 0.298 → 29.8, 나머지는 유효숫자에 맞춰.</summary>
        public static string NumOf(string key, double v) =>
            IsPercentShown(key) ? (v * 100.0).ToString("F1", CultureInfo.InvariantCulture) : Num(v);

        /// <summary>지표에 맞춘 단위: 공극률은 %.</summary>
        public static string UnitOf(string key, string unit) => IsPercentShown(key) ? "%" : unit ?? "";

        /// <summary>결과값 하나를 화면 글로: 등급은 A·B·C, 세는 단위(장·개·바퀴)는 정수로, 나머지는 유효숫자에 맞춰.</summary>
        public static string Value(BatteryFactory.Sim.Metric m, string output = null)
        {
            if (output == "grade") return m.Value >= 2.5 ? "A" : m.Value >= 1.5 ? "B" : "C";
            string n = m.Unit == "장" || m.Unit == "개" || m.Unit == "바퀴" ? m.Value.ToString("F0", CultureInfo.InvariantCulture) : NumOf(output, m.Value);
            return $"{n} {UnitOf(output, m.Unit)}".Trim();
        }

        /// <summary>결과 이름. 등급은 글자로 보여주므로 숫자 풀이를 뺀다.</summary>
        public static string OutputLabel(string engineId, string output) =>
            output == "grade" ? "등급" : BatteryFactory.Sim.SimLabels.Metric(engineId + "." + output);

        /// <param name="key">지표 이름. 공극률이면 차이도 퍼센트포인트로 보여준다.</param>
        public static string Signed(double v, string suffix = "", string key = null)
        {
            var s = NumOf(key, Math.Abs(v));
            return (v > 0 ? "+" : v < 0 ? "-" : "±") + s + suffix;
        }

        /// <summary>학습 콘텐츠 주제 (docs/api.md /content/{process}).</summary>
        public static string ContentTopic(string stepId)
        {
            if (stepId == null) return "materials";
            if (stepId.EndsWith(".mixing")) return "mixing";
            if (stepId.EndsWith(".coating")) return "coating";
            if (stepId.EndsWith(".rs")) return "rs";
            if (stepId == "formation" || stepId == "aging_degassing") return "formation_aging";
            return stepId;
        }
    }
}
