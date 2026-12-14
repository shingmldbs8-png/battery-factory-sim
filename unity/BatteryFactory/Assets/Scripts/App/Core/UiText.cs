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

        public static string Signed(double v, string suffix = "")
        {
            var s = Num(Math.Abs(v));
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
