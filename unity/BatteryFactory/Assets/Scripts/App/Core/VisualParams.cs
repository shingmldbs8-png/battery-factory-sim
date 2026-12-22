// 공정 조건 → 설비 화면 변수 (회전 속도·두께·색·간격 등). 07_production_view.md 7.6 표 (IT-18).
// 방향만 맞추고 실제 크기를 재현하지 않는다. 모든 값은 입력 범위 안 위치(0~1)로 정규화한다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BatteryFactory.Sim;

namespace BatteryFactory.App
{
    public sealed class VisualParams
    {
        /// <summary>설비 속도 배율 (0.5 ~ 2).</summary>
        public float Rate = 1f;
        /// <summary>코팅층·슬러리 농도·낱장 크기 (0 ~ 1).</summary>
        public float Thickness = 0.5f;
        /// <summary>히터·챔버 온도 (0 ~ 1, 색으로 표시).</summary>
        public float Heat = 0.5f;
        /// <summary>롤 간격·분리막 팽팽함 (0 ~ 1).</summary>
        public float Gap = 0.5f;
        /// <summary>누르는 힘 (0 ~ 1).</summary>
        public float Pressure = 0.5f;
        /// <summary>쌓이는 장 수 (화면엔 최대 12장).</summary>
        public int Layers = 6;
        /// <summary>층 어긋남 (0 ~ 1, 과장해서 보임).</summary>
        public float Misalign;
        /// <summary>칼날 마모 (0 ~ 1).</summary>
        public float Wear;
        /// <summary>주액량·전압 상한·일수 게이지 (0 ~ 1).</summary>
        public float Fill = 0.5f;
        /// <summary>고온 에이징 온도·기간 (0 ~ 1).</summary>
        public float HotHeat = 0.5f, HotFill = 0.33f;
        /// <summary>노칭 방식이 레이저인지.</summary>
        public bool Laser = true;
        /// <summary>이 공정 리스크 중 가장 큰 것 (결과가 있을 때만).</summary>
        public string RiskId;
        public double RiskScore;
        public bool ShowDefect => RiskScore >= 0.33;
        /// <summary>포메이션 SEI 그림 변수 (포메이션일 때만, 11_sei_animation).</summary>
        public SeiParams Sei;

        public const int MaxVisibleLayers = 12;

        /// <summary>입력 범위 안의 위치 (0 ~ 1). 범위를 모르면 0.5.</summary>
        public static float Norm(double v, double? min, double? max)
        {
            if (!min.HasValue || !max.HasValue || max.Value <= min.Value) return 0.5f;
            return (float)Math.Max(0, Math.Min(1, (v - min.Value) / (max.Value - min.Value)));
        }

        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>
        /// 공정 하나의 화면 변수. value(입력 이름) → 현재 값, spec(입력 이름) → 사양 (범위),
        /// result → 그 공정 결과 (리스크 표시용, 없으면 null).
        /// </summary>
        public static VisualParams For(string stepId, Func<string, object> value, Func<string, InputSpec> spec, StepResult result = null)
        {
            var p = new VisualParams();
            float N(string name)
            {
                var s = spec(name);
                if (s == null) return 0.5f;
                var v = value(name);
                if (v == null) return 0.5f;
                try { return Norm(Convert.ToDouble(v, CultureInfo.InvariantCulture), s.Min, s.Max); }
                catch (Exception) { return 0.5f; }
            }
            string S(string name) => Convert.ToString(value(name), CultureInfo.InvariantCulture);

            string kind = stepId.Contains(".") ? stepId.Substring(stepId.IndexOf('.') + 1) : stepId;
            switch (kind)
            {
                case "mixing":
                    p.Rate = Lerp(0.5f, 2f, N("mix_speed_rpm"));
                    p.Thickness = N("solid_content_pct");
                    break;
                case "coating":
                    p.Rate = Lerp(0.5f, 2f, N("coating_speed_m_min"));
                    p.Thickness = stepId.StartsWith("anode") ? N("target_np_ratio") : N("target_loading_mg_cm2");
                    p.Heat = N("drying_temp_c");
                    break;
                case "rs":
                    p.Gap = S("press_mode") == "density" ? 1f - N("target_density_g_cc") : 1f - N("line_load_n_mm");
                    p.Pressure = 1f - p.Gap;
                    p.Wear = N("slit_blade_wear_pct");
                    break;
                case "nd":
                    p.Laser = S("notching_method") != "die";
                    var size = S("sheet_size");
                    p.Thickness = size == "S" ? 0.3f : size == "L" ? 1f : 0.6f;
                    p.Heat = N("vacuum_dry_temp_c");
                    p.Fill = N("vacuum_dry_time_h");
                    break;
                case "lami_stack":
                case "stack_fold":
                case "azs":
                    var n = value("n_layers");
                    int layers = n == null ? 20 : (int)Math.Round(Convert.ToDouble(n, CultureInfo.InvariantCulture));
                    p.Layers = Math.Max(1, Math.Min(MaxVisibleLayers, (int)Math.Round(layers * MaxVisibleLayers / 60.0 + 2)));
                    p.Misalign = N("align_tol_mm");
                    p.Heat = kind == "azs" ? N("heat_press_temp_c") : N("lami_temp_c");
                    p.Pressure = kind == "azs" ? N("heat_press_pressure_mpa") : N("lami_pressure_mpa");
                    if (kind == "azs") p.Gap = N("separator_tension_n");
                    break;
                case "winding":
                case "winding_tabless":
                    p.Rate = Lerp(0.5f, 2f, N("speed_pct"));
                    p.Gap = N("tension_pct");
                    p.Pressure = N("tension_pct");
                    p.Misalign = N("align_tol_mm");
                    p.Fill = N("notch_share_pct");
                    break;
                case "can_assembly":
                    p.Pressure = N("crimp_pressure_pct");
                    p.Gap = 1f - N("bead_depth_pct");
                    break;
                case "cell_drying":
                    p.Heat = N("dry_temp_c");
                    p.Fill = N("dry_time_h");
                    break;
                case "tab_weld":
                    p.Heat = N("weld_energy_pct");
                    break;
                case "pkg":
                    p.Heat = N("seal_temp_c");
                    p.Rate = Lerp(1.6f, 0.6f, N("seal_time_s"));
                    break;
                case "filling":
                    p.Fill = N("electrolyte_g_ah");
                    p.Rate = Lerp(1.5f, 0.6f, N("wetting_time_h"));
                    break;
                case "formation":
                    p.Rate = Lerp(0.5f, 2f, N("c_rate"));
                    p.Fill = N("cutoff_v");
                    p.Heat = N("temp_c");
                    p.Sei = SeiParams.From(result, p.Rate);
                    break;
                case "aging_degassing":
                    p.Heat = N("aging_temp_c");
                    p.Fill = N("aging_days");
                    p.HotHeat = N("hot_temp_c");
                    p.HotFill = N("hot_days");
                    break;
            }

            if (result != null && result.Risks.Count > 0)
            {
                var top = result.Risks.OrderByDescending(r => r.Score).First();
                p.RiskId = top.Id;
                p.RiskScore = top.Score;
            }
            return p;
        }

        // ── 현재 세션 값으로 계산 ──

        static Dictionary<string, Dictionary<string, InputSpec>> specCache;
        static string specCacheKey;

        /// <summary>난이도와 무관한 전체 입력 사양 (고급 기준).</summary>
        public static Dictionary<string, InputSpec> SpecsOf(string stepId)
        {
            var key = GameSession.CellType + "/" + GameSession.Cathode;
            if (specCache == null || specCacheKey != key)
            {
                specCache = new Dictionary<string, Dictionary<string, InputSpec>>();
                specCacheKey = key;
                try
                {
                    var t = GameSession.Backend.GetSteps(Levels.Advanced, GameSession.CellType, GameSession.Cathode);
                    if (t.IsCompleted && t.Result != null)
                        foreach (var s in t.Result.Steps)
                            specCache[s.Id] = s.Inputs.ToDictionary(i => i.Name);
                }
                catch (Exception) { }
            }
            return specCache.TryGetValue(stepId, out var d) ? d : new Dictionary<string, InputSpec>();
        }

        public static VisualParams Current(string stepId, StepResult result = null)
        {
            var specs = SpecsOf(stepId);
            return For(stepId,
                name => specs.TryGetValue(name, out var s) ? GameSession.ValueOf(stepId, s) : null,
                name => specs.TryGetValue(name, out var s) ? s : null,
                result);
        }
    }
}
