// 원통형 공정 모듈: 와인딩(탭·탭리스), 캔 조립(비딩·크림핑), 셀 건조와 셀 무게.
// Python sim/process/winding.py · can_assembly.py · cell_drying.py 이식. 설계: docs/design/14_cylindrical.md 14.4.
using System;
using System.Collections.Generic;

namespace BatteryFactory.Sim
{
    public sealed class WindingStep : ProcessStepCs
    {
        readonly bool tabless;

        public WindingStep(string id, string pol, bool tabless) : base(id, pol) { this.tabless = tabless; }

        /// <summary>평균 바깥지름 outer, 빈 곳 core를 두께 layer로 채우는 띠 길이 [mm].</summary>
        public static double SpiralLength(double outer, double core, double layer) =>
            Math.PI * (outer * outer - core * core) / (4.0 * layer);

        /// <summary>감긴 한 겹 = 양극(양면) + 음극(양면) + 분리막 2장 [mm].</summary>
        public static double LayerThicknessMm(CellState state)
        {
            var cell = Consts.Cell;
            return (2 * state.Electrodes["cathode"]["thickness_um"] + cell["al_foil_um"]
                    + 2 * state.Electrodes["anode"]["thickness_um"] + cell["cu_foil_um"] + 2 * cell["separator_um"]) / 1000.0;
        }

        /// <summary>호일 띠를 길이 방향으로 끝까지 지나는 저항 [mΩ].</summary>
        static double Strip(double resistivity, double length, double height, double foilUm) =>
            resistivity * length / (height * foilUm * 1e-6) * 1000.0;

        /// <summary>탭 방식: 양극 탭은 띠 가운데(1/12), 음극 탭은 띠 끝(1/3).</summary>
        public static double TabResistance(double lenC, double hC, double lenA, double hA) =>
            Strip(Consts.Cylinder["al_resistivity"], lenC, hC, Consts.Cell["al_foil_um"]) / 12.0
            + Strip(Consts.Cylinder["cu_resistivity"], lenA, hA, Consts.Cell["cu_foil_um"]) / 3.0;

        /// <summary>탭리스: 노칭한 구간은 높이 방향으로, 노칭하지 않은 양 끝은 호일을 따라 돌아 나간다.</summary>
        public static double TablessResistance(double lenC, double hC, double lenA, double hA, double share)
        {
            double One(double rho, double length, double h, double foil) =>
                Strip(rho, length, h, foil) * Math.Pow(1.0 - share, 3) / 12.0 + Strip(rho, h, length * share, foil) / 3.0;
            return One(Consts.Cylinder["al_resistivity"], lenC, hC, Consts.Cell["al_foil_um"])
                   + One(Consts.Cylinder["cu_resistivity"], lenA, hA, Consts.Cell["cu_foil_um"]);
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o, List<Risk> r)
        {
            var s = state.Assembly;
            double share = 0.0;
            if (tabless)
            {
                share = Num(p, "notch_share_pct") / 100.0;
                s["notch_burr"] = 0.12; // 레이저 노칭과 같은 값
                s["notch_dust"] = 0.30;
                s["notch_share"] = share;
            }
            var can = Consts.Can(Str(p, "can_size"));
            state.CanSize = Str(p, "can_size");
            double t = LayerThicknessMm(state), core = Num(p, "core_mm"), roll = can.RollDiameterMm;
            double lenA = SpiralLength(roll, core, t);
            double lenC = lenA - Math.PI * roll; // 음극이 바깥에서 한 바퀴 더 덮는다
            double turns = (roll - core) / (2.0 * t);
            double oh = Consts.Cylinder["overhang_mm"];
            double hC = can.HeightMm - can.HeightLossMm, hA = hC + 2 * oh, hS = hA + 2 * oh;
            double tension = Num(p, "tension_pct"), speed = Num(p, "speed_pct");
            double tol = Num(p, "align_tol_mm") * (1.0 + 0.3 * (speed / 100.0 - 1.0));
            double margin = oh - tol;
            double res = tabless ? TablessResistance(lenC, hC, lenA, hA, share) : TabResistance(lenC, hC, lenA, hA);
            s["sheet_width_mm"] = lenC;
            s["sheet_height_mm"] = hC;
            s["anode_width_mm"] = lenA;
            s["anode_height_mm"] = hA;
            s["separator_height_mm"] = hS;
            s["n_layers"] = 1;
            s["n_turns"] = turns;
            s["roll_diameter_mm"] = roll;
            s["core_mm"] = core;
            s["layer_mm"] = t;
            s["align_tol_mm"] = tol;
            s["overhang_margin_mm"] = margin;
            s["foil_resistance_mohm"] = res;
            s["plating_overhang"] = SimMath.Sigmoid((0.15 - margin) / 0.05);
            double pAlign = SimMath.Sigmoid((tol - 0.55) / 0.07);
            double keep = 1.0 - pAlign;
            foreach (var b in new[] { CellState.Get(state.Electrodes["cathode"], "burr", 0.0),
                         CellState.Get(state.Electrodes["anode"], "burr", 0.0), CellState.Get(s, "notch_burr", 0.0) })
                keep *= 1.0 - 0.3 * b;
            keep *= 1.0 - 0.2 * CellState.Get(s, "notch_dust", 0.0);

            o["cathode_length_mm"] = M(lenC, "mm", "medium", Src.CylGeom);
            o["anode_length_mm"] = M(lenA, "mm", "medium", Src.CylGeom);
            o["cathode_height_mm"] = M(hC, "mm", "medium", Src.CylGeom);
            o["n_turns"] = M(turns, "바퀴", "medium", Src.CylGeom);
            o["roll_diameter_mm"] = M(roll, "mm", "medium", Src.CylGeom);
            o["overhang_margin_mm"] = M(margin, "mm", "medium", Src.Text);
            o["foil_resistance_mohm"] = M(res, "mΩ", "trend", Src.CylGeom, "전류가 전극에서 고르게 나온다고 본 근사");
            r.Add(R("electrode_break", SimMath.Sigmoid((tension - 150.0) / 10.0), "권취 장력이 지나쳐 전극이 끊어지거나 갈라짐", Src.Cyl));
            r.Add(R("separator_wrinkle", SimMath.Sigmoid((62.0 - tension) / 7.0), "권취 장력이 낮아 띠가 흔들리고 주름짐", Src.Cyl));
            r.Add(R("misalignment", SimMath.Sigmoid((tol - 0.4) / 0.06), "감는 동안 띠가 옆으로 밀려 끝면이 튀어나옴", Src.Cyl));
            r.Add(R("short_circuit", 1.0 - keep, "정렬 불량·버·분진이 겹침", Src.Overview));
            r.Add(R("lithium_plating", s["plating_overhang"], "오버행 마진 부족 (가장자리 리튬 석출)", Src.Text));
            if (tabless) r.Add(R("dust", 0.30, "레이저 절단 스패터", Src.Laser));
        }
    }

    public sealed class CanAssemblyStep : ProcessStepCs
    {
        public CanAssemblyStep(string id, string pol) : base(id, pol) { }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o, List<Risk> r)
        {
            double bead = Num(p, "bead_depth_pct"), crimp = Num(p, "crimp_pressure_pct");
            var can = Consts.Can(state.CanSize);
            double d = can.DiameterMm, h = can.HeightMm;
            double volume = Math.PI * d * d / 4.0 * h / 1000.0;
            double hold = SimMath.Sigmoid((bead - 70.0) / 12.0);
            double seal = SimMath.Sigmoid((crimp - 72.0) / 7.0);
            var s = state.Assembly;
            s["cell_thickness_mm"] = d;
            s["cell_width_mm"] = d;
            s["cell_length_mm"] = h;
            s["cell_volume_cm3"] = volume;
            s["seal_strength"] = seal;
            s["bead_depth"] = bead / 100.0;
            o["cell_diameter_mm"] = M(d, "mm", "medium", Src.CylGeom);
            o["cell_height_mm"] = M(h, "mm", "medium", Src.CylGeom);
            o["cell_volume_cm3"] = M(volume, "cm³", "medium", Src.CylGeom);
            o["bead_hold_idx"] = M(hold, "", "trend", Src.Cyl);
            o["seal_strength_idx"] = M(seal, "", "trend", Src.Cyl);
            r.Add(R("can_crack", SimMath.Sigmoid((bead - 135.0) / 7.0), "비딩 홈이 깊어 캔이 갈라짐", Src.Cyl));
            r.Add(R("leak", SimMath.Sigmoid(8.0 * (0.7 - seal)), "크림핑이 약해 캡과 캔 사이에 틈이 남음", Src.Cyl));
        }
    }

    public sealed class CellDryingStep : ProcessStepCs
    {
        public CellDryingStep(string id, string pol) : base(id, pol) { }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o, List<Risk> r)
        {
            double temp = Num(p, "dry_temp_c");
            double moisture = NotchingDryingStep.ResidualMoisturePpm(temp, Num(p, "dry_time_h"));
            state.Activation["moisture_ppm"] = moisture;
            o["residual_moisture_ppm"] = M(moisture, "ppm", "trend", Src.Moist);
            r.Add(R("moisture", SimMath.Sigmoid((moisture - 300.0) / 60.0), "셀 건조 부족으로 수분 잔류", Src.Moist));
            r.Add(R("separator_damage", SimMath.Sigmoid((temp - 105.0) / 3.0), "건조 온도가 높아 분리막이 수축", Src.Text));
        }
    }

    public static class CylinderMass
    {
        /// <summary>원통형 셀 무게 [g] = 코팅 + 집전체 + 분리막 + 전해액 + 캔 + 캡 + 집전판(탭리스).</summary>
        public static double Grams(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var s = state.Assembly;
            var cell = Consts.Cell;
            var can = Consts.Can(state.CanSize);
            double areaC = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0;
            double areaA = s["anode_width_mm"] * s["anode_height_mm"] / 100.0;
            double areaS = s["anode_width_mm"] * s["separator_height_mm"] / 100.0;
            const double um = 1e-4;
            double coat = 2 * (c["loading_mg_cm2"] * areaC + a["loading_mg_cm2"] * areaA) / 1000.0;
            double foils = cell["al_foil_um"] * um * cell["al_density"] * areaC + cell["cu_foil_um"] * um * cell["cu_density"] * areaA;
            double sep = 2 * cell["separator_um"] * um * (1 - cell["separator_porosity"]) * cell["separator_density"] * areaS;
            double ro = can.DiameterMm / 2.0, ri = ro - can.WallMm;
            double shell = Math.PI * (ro * ro - ri * ri) * can.HeightMm + Math.PI * ro * ro * can.BaseMm; // mm³
            double discs = Math.PI * Math.Pow(s["roll_diameter_mm"] / 2.0, 2) * can.DiscMm * (cell["al_density"] + cell["cu_density"]) / 1000.0;
            return coat + foils + sep + state.Activation["electrolyte_g"] + shell * Consts.Cylinder["can_density"] / 1000.0 + can.CapG + discs;
        }
    }
}
