// 셀 스펙을 바꿨을 때의 이유 설명 (docs/design/21_cell_spec.md R-164). 화면과 상관없는 글 만들기만 한다.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BatteryFactory.Sim;

namespace BatteryFactory.App
{
    public struct Reason
    {
        /// <summary>up · down · flat</summary>
        public string Direction;
        /// <summary>쉬운 한 줄.</summary>
        public string Text;
        /// <summary>중급부터 보여주는 숫자 (없으면 null).</summary>
        public string Numbers;
    }

    public static class SpecExplain
    {
        /// <summary>셀 설계에서 오는 위험. 나머지는 장비 때문에 생기는 위험이라 화면에서 뺀다.</summary>
        public static readonly string[] DesignRisks = { "lithium_plating", "particle_crack" };

        public static bool IsDesignRisk(string id) => DesignRisks.Contains(id);

        static double D(DesignResponse r, string key) => r.Response.Design[key].Value;
        static string F(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);
        static bool Moved(double a, double b, double rel = 0.005) => Math.Abs(b - a) > Math.Abs(a) * rel;

        /// <summary>기준 설계(b)에서 지금 설계(d)로 바뀐 까닭을 원인 → 결과 순서로.</summary>
        public static List<Reason> Chain(DesignResponse b, DesignResponse d)
        {
            var o = new List<Reason>();
            void Add(string dir, string text, string numbers = null) => o.Add(new Reason { Direction = dir, Text = text, Numbers = numbers });
            var pb = b.Response.Performance;
            var pd = d.Response.Performance;
            var w = pd.VoltageWindow;
            if (w != null && w.FullCurve.X.Count > 0)
            {
                double full = w.FullCurve.X[w.FullCurve.X.Count - 1];
                if (d.Spec.UpperV < b.Spec.UpperV)
                    Add("down", "충전을 일찍 멈춰서 양극에서 꺼내는 리튬이 줄어요",
                        $"상한 {F(b.Spec.UpperV.Value, 2)} → {F(d.Spec.UpperV.Value, 2)} V, 전극이 같다면 용량의 {F(w.StartAh / full * 100, 1)} %를 못 써요");
                if (d.Spec.LowerV > b.Spec.LowerV)
                    Add("down", "방전을 일찍 멈춰서 끝에 남는 용량이 생겨요",
                        $"하한 {F(b.Spec.LowerV.Value, 1)} → {F(d.Spec.LowerV.Value, 1)} V, 전극이 같다면 용량의 {F((full - w.EndAh) / full * 100, 1)} %를 못 써요");
            }
            double tb = D(b, "pos_thickness_um"), td = D(d, "pos_thickness_um"), eb = D(b, "pos_porosity") * 100, ed = D(d, "pos_porosity") * 100;
            bool thicker = td > tb;
            if (Moved(tb, td))
            {
                Add(thicker ? "up" : "down", thicker
                        ? "같은 부피에 에너지를 더 담으려고 전극을 두껍고 촘촘하게 만들어요"
                        : "에너지를 덜 담아도 되니 전극을 얇고 성기게 만들어요",
                    $"양극 두께 {F(tb, 1)} → {F(td, 1)} µm, 공극률 {F(eb, 1)} → {F(ed, 1)} %");
                double rb = pb.Retention2CPct.Value, rd = pd.Retention2CPct.Value;
                Add(rd < rb ? "down" : "up", thicker
                        ? "이온이 지나갈 길이 길고 좁아져 빠른 방전에 약해져요"
                        : "이온이 지나갈 길이 짧고 넓어져 빠른 방전에 강해져요",
                    $"2C에서 남는 용량 {F(rb, 0)} → {F(rd, 0)} %");
            }
            if (b.Layers.HasValue && d.Layers.HasValue && b.Layers != d.Layers)
                Add(d.Layers > b.Layers ? "up" : "down", d.Layers > b.Layers ? "셀 에너지를 맞추려고 전극을 더 쌓아요" : "셀 에너지를 맞추려고 전극을 덜 쌓아요",
                    $"양극 {b.Layers} → {d.Layers}장, 셀 두께 {F(D(b, "cell_thickness_mm"), 1)} → {F(D(d, "cell_thickness_mm"), 1)} mm");
            double plateB = Risk(b, "lithium_plating"), plateD = Risk(d, "lithium_plating");
            if (Math.Abs(plateD - plateB) > 0.03)
                Add(plateD > plateB ? "up" : "down", plateD > plateB
                        ? "음극의 여유와 구멍이 줄어 리튬 석출 위험이 커져요"
                        : "음극의 여유와 구멍이 늘어 리튬 석출 위험이 작아져요",
                    $"음극 여유(N/P) {F(D(b, "np_ratio"), 2)} → {F(D(d, "np_ratio"), 2)}, 음극 공극률 {F(D(b, "neg_porosity") * 100, 1)} → {F(D(d, "neg_porosity") * 100, 1)} %");
            return o;
        }

        static double Risk(DesignResponse r, string id) => r.Response.Risks.FirstOrDefault(x => x.Id == id)?.Score ?? 0.0;

        /// <summary>수명의 방향. 충전 상한 효과는 숫자로 지어내지 않고 방향만 말한다.</summary>
        public static List<Reason> Life(DesignResponse b, DesignResponse d)
        {
            var o = new List<Reason>();
            if (d.Spec.UpperV < b.Spec.UpperV)
                o.Add(d.Spec.CathodeMaterial == "lfp"
                    ? new Reason { Direction = "flat", Text = "충전 상한을 낮춘 효과는 LFP에서는 확인 필요예요" }
                    : new Reason { Direction = "up", Text = "충전 상한이 낮으면 양극이 덜 상해서 오래 쓰는 쪽이에요" });
            double cb = b.Response.Performance.CycleLife80.Value, cd = d.Response.Performance.CycleLife80.Value;
            if (Moved(cb, cd, 0.03))
                o.Add(new Reason
                {
                    Direction = cd > cb ? "up" : "down",
                    Text = cd > cb ? "전극 설계만 보면 오래 쓰는 쪽이에요" : "전극 설계만 보면 빨리 닳는 쪽이에요",
                });
            if (o.Count == 0) o.Add(new Reason { Direction = "flat", Text = "기준 설계와 비슷해요" });
            return o;
        }

        /// <summary>충전 상한과 수명의 관계를 말하는 근거 (NMC811만).</summary>
        public static readonly string[] LifeSources = { "laszczynski2019", "dose2021" };

        /// <summary>목표에 닿지 못했을 때의 안내. 닿았으면 빈 목록.</summary>
        public static List<string> Limits(DesignResponse d)
        {
            var o = new List<string>();
            var p = d.Response.Performance;
            var lim = Consts.Spec.Voltage[d.Spec.CathodeMaterial];
            bool narrowed = d.Spec.UpperV < lim.UpperMax - 1e-9 || d.Spec.LowerV > lim.LowerMin + 1e-9;
            foreach (var x in d.Limits)
                switch (x)
                {
                    case "density_max":
                        o.Add($"목표 {F(d.Spec.TargetWhL.Value, 0)} Wh/L에는 닿지 못해요. 지금은 {F(p.WhPerL.Value, 0)} Wh/L가 가장 높아요. "
                              + (narrowed ? "전압 범위를 넓히면 더 올릴 수 있어요." : "전극을 더 두껍고 촘촘하게 하면 이온이 지나가기 어려워 여기서 멈췄어요."));
                        break;
                    case "density_min":
                        o.Add($"목표 {F(d.Spec.TargetWhL.Value, 0)} Wh/L보다 낮출 수 없어요. 전극을 가장 얇게 해도 {F(p.WhPerL.Value, 0)} Wh/L예요.");
                        break;
                    case "energy_max":
                        o.Add($"목표 {F(d.Spec.TargetWh.Value, 0)} Wh에는 닿지 못해요. 양극을 {Consts.Spec.LayersMax}장까지 쌓아 {F(p.EnergyWh.Value, 0)} Wh예요. 에너지밀도를 올리면 더 담을 수 있어요.");
                        break;
                    case "energy_min":
                        o.Add($"목표 {F(d.Spec.TargetWh.Value, 0)} Wh보다 작게는 못 만들어요. 양극을 {Consts.Spec.LayersMin}장만 쌓아도 {F(p.EnergyWh.Value, 0)} Wh예요.");
                        break;
                }
            return o;
        }

        /// <summary>계산식과 지금 값 (고급).</summary>
        public static List<(string formula, string value)> Formulas(DesignResponse d)
        {
            var p = d.Response.Performance;
            Metric Out(string step, string key) => d.Response.Steps.First(s => s.StepId == step).Outputs[key];
            double load = Out("cathode.coating", "loading_mg_cm2").Value, rho = Out("cathode.rs", "density_g_cc").Value;
            return new List<(string, string)>
            {
                ("에너지 = 평균 전압 × 용량", $"{F(p.MeanVoltageV.Value, 3)} V × {F(p.CapacityAh.Value, 2)} Ah = {F(p.EnergyWh.Value, 1)} Wh"),
                ("전극 두께 = 한 면 무게 ÷ 밀도", $"{F(load, 1)} mg/cm² ÷ {F(rho, 2)} g/cm³ = {F(load / rho * 10, 1)} µm"),
                ("공극률 = 1 − 전극 밀도 ÷ 고체 밀도", $"{F(D(d, "pos_porosity") * 100, 1)} %"),
                ("음극 여유(N/P) = 음극 용량 ÷ 양극 용량", F(D(d, "np_ratio"), 2)),
                ("쉬는 전압 = 양극 전위 − 음극 전위", "이 값이 충전 상한과 같아지는 곳까지만 채워요"),
            };
        }

        /// <summary>전압 전위식의 출처 (steps.json 출처 이름).</summary>
        public static string[] VoltageSources(string cathode) =>
            cathode == "lfp" ? new[] { "pybamm_chen2020", "afshar2017" } : new[] { "pybamm_chen2020" };
    }
}
