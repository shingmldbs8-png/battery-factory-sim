// 파우치와 공용 공정 모듈. 원통형 전용은 CylinderSteps.cs. 14단계 (양극·음극 믹싱·코팅·RS, N·D, 라미·스택/폴딩/AZS, 탭 용접, PKG, 주액, 포메이션, 에이징·디개싱, 그레이딩).
// 경험식은 Python sim/process/*.py와 같다. 입력 사양·방향표·설명은 steps.json에서 읽는다.
using System;
using System.Collections.Generic;

namespace BatteryFactory.Sim
{
    /// <summary>출처 id 묶음 (content/sources.json).</summary>
    static class Src
    {
        public static readonly string[] Overview = { "kwade2018", "heimes2018" };
        public static readonly string[] Kd = { "krieger1959" };
        public static readonly string[] Cal = { "meyer2017" };
        public static readonly string[] Dry = { "jaiser2016", "kwade2018" };
        public static readonly string[] Proc = { "wood2015", "kwade2018" };
        public static readonly string[] Sei = { "an2016" };
        public static readonly string[] Moist = { "stich2018", "wood2015" };
        public static readonly string[] Laser = { "lutey2015" };
        public static readonly string[] Text = { "korthauer2018" };
        public static readonly string[] Weld = { "brand2015", "shin2021" };
        public static readonly string[] Cyl = { "lges_cyl2023", "baazouzi2023" };
        public static readonly string[] CylGeom = { "baazouzi2023", "ank2023" };
        public static readonly string[] SeiMoist = { "an2016", "stich2018", "wood2015" };
    }

    /// <summary>모든 공정 모듈의 부모 (Python ProcessStep).</summary>
    public abstract class ProcessStepCs
    {
        public readonly string Id;
        public readonly string Polarity;
        public StepSpec Spec;

        protected ProcessStepCs(string id, string polarity)
        {
            Id = id;
            Polarity = polarity;
        }

        public string Name => Spec?.Name ?? Id;

        public Dictionary<string, object> Defaults()
        {
            var d = new Dictionary<string, object>();
            foreach (var s in Spec.Inputs) d[s.Name] = s.DefaultValue();
            return d;
        }

        public void Run(CellState state, Dictionary<string, object> parameters)
        {
            var p = Defaults();
            if (parameters != null)
                foreach (var kv in parameters) p[kv.Key] = kv.Value;
            state.Params[Id] = p;
            var outputs = new Dictionary<string, Metric>();
            var risks = new List<Risk>();
            Compute(state, p, outputs, risks);
            state.Outputs[Id] = outputs;
            state.StepRisks[Id] = risks;
        }

        protected abstract void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r);

        // --- 도우미 (Python common.M, R) ---
        protected static double Num(Dictionary<string, object> p, string key) => Convert.ToDouble(p[key]);
        protected static string Str(Dictionary<string, object> p, string key) => Convert.ToString(p[key]);

        protected static Metric M(double value, string unit, string conf, string[] src, string note = "") =>
            new Metric(SimMath.Round(value, 4), unit, conf, src, note);

        protected static Risk R(string id, double score, string cause, string[] src) =>
            new Risk(id, SimMath.Clamp(score, 0.0, 1.0), cause, src);

        protected static double SolventDensity(string pol) => pol == "cathode" ? 1.03 : 1.00; // NMP, 물

        /// <summary>모듈 이름 → 인스턴스.</summary>
        public static ProcessStepCs Create(string module, string id, string polarity)
        {
            switch (module)
            {
                case "mixing": return new MixingStep(id, polarity);
                case "coating": return new CoatingStep(id, polarity);
                case "roll_slit": return new RollSlitStep(id, polarity);
                case "notching_drying": return new NotchingDryingStep(id, polarity);
                case "lami_stack": return new LamiStackStep(id, polarity);
                case "stack_fold": return new LamiStackStep(id, polarity); // 폴딩은 라미·스택과 같은 식
                case "azs": return new AzsStep(id, polarity);
                case "tab_weld": return new TabWeldStep(id, polarity);
                case "winding": return new WindingStep(id, polarity, false);
                case "winding_tabless": return new WindingStep(id, polarity, true);
                case "can_assembly": return new CanAssemblyStep(id, polarity);
                case "cell_drying": return new CellDryingStep(id, polarity);
                case "packaging": return new PackagingStep(id, polarity);
                case "filling": return new FillingStep(id, polarity);
                case "formation": return new FormationStep(id, polarity);
                case "aging_degassing": return new AgingDegassingStep(id, polarity);
                case "grading": return new GradingStep(id, polarity);
            }
            throw new SimError("not_implemented", $"공정 모듈 '{module}'은(는) 아직 C#에 없습니다");
        }
    }

    // ---------------- 전극 ----------------

    public sealed class MixingStep : ProcessStepCs
    {
        const double PhiMax = 0.64, Intrinsic = 2.5;

        public MixingStep(string id, string pol) : base(id, pol) { }

        static (double solid, double cond, double binder) Ref(string pol) =>
            pol == "cathode" ? (70.0, 3.0, 3.0) : (50.0, 1.0, 4.0);

        /// <summary>Krieger-Dougherty 상대 점도.</summary>
        public static double KdViscosity(double phi)
        {
            phi = Math.Min(phi, 0.97 * PhiMax);
            return Math.Pow(1.0 - phi / PhiMax, -Intrinsic * PhiMax);
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            string pol = Polarity;
            var rf = Ref(pol);
            double cond = Num(p, "conductive_pct"), binder = Num(p, "binder_pct");
            double active = 100.0 - cond - binder;
            var (share, rhoS) = Electrochem.ActiveShare(pol, active, cond, binder, state.CathodeMaterial);
            double solid = Num(p, "solid_content_pct");

            double PhiOf(double solidPct, double rho)
            {
                double vs = solidPct / rho;
                double vl = (100.0 - solidPct) / SolventDensity(pol);
                return vs / (vs + vl);
            }

            var (_, rhoRef) = Electrochem.ActiveShare(pol, 100 - rf.cond - rf.binder, rf.cond, rf.binder, state.CathodeMaterial);
            double phi = PhiOf(solid, rhoS);
            double visc = KdViscosity(phi) * Math.Exp(0.15 * (cond - rf.cond));
            double viscRel = visc / KdViscosity(PhiOf(rf.solid, rhoRef));

            double energy = Num(p, "mix_time_min") * Num(p, "mix_speed_rpm") / (60.0 * 1500.0);
            double e0 = 0.5 * (1.0 + 0.15 * (cond - rf.cond));
            double dispersion = 1.0 - Math.Exp(-energy / e0);
            double agglo = SimMath.Clamp((1.0 - dispersion) * 2.2 + 0.3 * Math.Max(0.0, viscRel - 2.5), 0.0, 1.0);

            var e = state.Electrodes[pol];
            e["active_pct"] = active;
            e["conductive_pct"] = cond;
            e["binder_pct"] = binder;
            e["active_share"] = share;
            e["solid_density"] = rhoS;
            e["solid_content_pct"] = solid;
            e["dispersion"] = dispersion;
            e["viscosity_rel"] = viscRel;
            e["radius_um"] = pol == "cathode" ? Num(p, "particle_d50_um") / 2.0 : Consts.Chen.NegRadiusM * 1e6;

            o["slurry_viscosity_rel"] = M(viscRel, "배", "medium", Src.Kd, "기준 조성 대비 상대 점도");
            o["solid_volume_fraction"] = M(phi, "", "medium", Src.Kd);
            o["dispersion_idx"] = M(dispersion, "", "trend", Src.Overview, "0~1, 클수록 고르게 분산");
            o["active_pct"] = M(active, "%", "medium", Src.Text);
            r.Add(R("agglomeration", agglo, "믹싱 에너지 부족 또는 점도 과다로 응집 덩어리가 남음", Src.Overview));
        }
    }

    public sealed class CoatingStep : ProcessStepCs
    {
        const double DryerLengthM = 30.0;

        public CoatingStep(string id, string pol) : base(id, pol) { }

        static (double loading, double temp, double solid) Ref(string pol) =>
            pol == "cathode" ? (20.0, 110.0, 70.0) : (12.5, 90.0, 50.0);

        static double BinderRef(string pol) => pol == "cathode" ? 3.0 : 4.0;

        /// <summary>목표 N/P 비를 만드는 음극 로딩 [mg/cm2].</summary>
        public static double AnodeLoadingForNp(CellState state, double npRatio)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            double cAct = c["loading_mg_cm2"] * c["active_pct"] / 100.0;
            double qp = Electrochem.QPosWindowAhM2(cAct * 10.0 / Consts.Cathode(state.CathodeMaterial).ActiveDensity, 1.0,
                state.CathodeMaterial);
            double actUm = npRatio * qp / Electrochem.QNegTotalAhM2(1.0, 1.0);
            double aAct = actUm * Consts.Materials["anode"].ActiveDensity / 10.0;
            return aAct / (a["active_pct"] / 100.0);
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            string pol = Polarity;
            var rf = Ref(pol);
            var e = state.Electrodes[pol];
            var mat = Consts.Materials[pol];
            double loading = pol == "cathode"
                ? Num(p, "target_loading_mg_cm2")
                : AnodeLoadingForNp(state, Num(p, "target_np_ratio"));
            double speed = Num(p, "coating_speed_m_min");
            double temp = Num(p, "drying_temp_c");
            double solid = e["solid_content_pct"];
            double rhoS = e["solid_density"];
            double sps = (100.0 - solid) / solid;
            double spsRef = (100.0 - rf.solid) / rf.solid;

            double dryThk = loading / (rhoS * (1.0 - mat.CoatPorosityDry)) * 10.0;
            double wetThk = (loading / rhoS + loading * sps / SolventDensity(pol)) * 10.0;
            double rateRel = Math.Exp(0.03 * (temp - rf.temp));
            double residence = DryerLengthM / speed;
            double demand = (loading * sps) / (rf.loading * spsRef) / (rateRel * residence / 1.5);
            double residual = SimMath.Sigmoid(6.0 * (demand - 1.6));
            double loadRel = loading / rf.loading;
            double migration = SimMath.Sigmoid(3.5 * (rateRel * Math.Sqrt(loadRel) - 1.6));
            double crack = SimMath.Sigmoid(3.0 * (rateRel * loadRel * Math.Sqrt(BinderRef(pol) / e["binder_pct"]) - 1.7));
            double cv = 0.8 + 0.02 * speed + 1.5 * (1.0 - e["dispersion"]) + 0.5 * Math.Max(0.0, e["viscosity_rel"] - 2.0);

            e["loading_mg_cm2"] = loading;
            e["coat_thickness_um"] = dryThk;
            e["coat_porosity"] = mat.CoatPorosityDry;
            e["binder_migration"] = migration;

            o["loading_mg_cm2"] = M(loading, "mg/cm²", "medium", Src.Text);
            o["wet_thickness_um"] = M(wetThk, "µm", "medium", Src.Text);
            o["dry_thickness_um"] = M(dryThk, "µm", "medium", Src.Text, "압연 전, 건조 공극률 50% 가정");
            o["loading_cv_pct"] = M(cv, "%", "trend", Src.Proc);
            o["drying_rate_rel"] = M(rateRel, "배", "trend", Src.Dry);
            r.Add(R("binder_migration", migration, "건조가 빨라 바인더가 표면으로 이동", Src.Dry));
            r.Add(R("coating_crack", crack, "두꺼운 코팅·빠른 건조·바인더 부족", Src.Dry));
            r.Add(R("residual_solvent", residual, "건조로 통과 시간 대비 용매가 많음", Src.Proc));
        }
    }

    public sealed class RollSlitStep : ProcessStepCs
    {
        public RollSlitStep(string id, string pol) : base(id, pol) { }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            var mat = Consts.Materials[Polarity];
            var e = state.Electrodes[Polarity];
            double epsMin = Polarity == "cathode" ? Consts.Cathode(state.CathodeMaterial).MinPorosity : mat.MinPorosity;
            double eps0 = e["coat_porosity"], gamma = mat.PressGammaNmm;
            double rhoS = e["solid_density"];
            double eps, q;
            if (Str(p, "press_mode") == "density" && p.TryGetValue("target_density_g_cc", out var td) && td != null)
            {
                eps = SimMath.Clamp(1.0 - Convert.ToDouble(td) / rhoS, epsMin + 0.005, eps0);
                q = -gamma * Math.Log((eps - epsMin) / (eps0 - epsMin));
            }
            else
            {
                q = Num(p, "line_load_n_mm");
                eps = epsMin + (eps0 - epsMin) * Math.Exp(-q / gamma);
            }
            double thickness = e["loading_mg_cm2"] / rhoS / (1.0 - eps) * 10.0;
            double density = rhoS * (1.0 - eps);
            double compaction = (eps0 - eps) / (eps0 - epsMin);
            double crack = SimMath.Sigmoid(12.0 * (compaction - 0.85));
            double burr = SimMath.Clamp(0.05 + 0.6 * Num(p, "slit_blade_wear_pct") / 100.0 + 0.1 * thickness / 100.0, 0.0, 1.0);

            e["porosity"] = eps;
            e["thickness_um"] = thickness;
            e["density_g_cc"] = density;
            e["burr"] = burr;

            o["thickness_um"] = M(thickness, "µm", "medium", Src.Cal);
            o["porosity"] = M(eps, "", "medium", Src.Cal);
            o["density_g_cc"] = M(density, "g/cm³", "medium", Src.Cal);
            o["equiv_line_load_n_mm"] = M(q, "N/mm", "medium", Src.Cal);
            o["compaction_ratio"] = M(compaction, "", "trend", Src.Cal, "0: 압연 전, 1: 최소 공극률");
            r.Add(R("particle_crack", crack, "과도한 압연으로 입자에 균열", Src.Cal));
            r.Add(R("burr", burr, "슬리터 칼날 마모·두꺼운 전극", Src.Overview));
        }
    }

    // ---------------- 조립 ----------------

    public sealed class NotchingDryingStep : ProcessStepCs
    {
        public NotchingDryingStep(string id, string pol) : base(id, pol) { }

        /// <summary>진공 건조 뒤 남은 수분 [ppm] (지수 감소 경험식). 셀 건조도 같이 쓴다.</summary>
        public static double ResidualMoisturePpm(double temp, double hours)
        {
            const double m0 = 600.0;
            double mEq = 50.0 * Math.Exp(-(temp - 110.0) / 40.0);
            double tau = 5.0 * Math.Exp(-(temp - 110.0) / 30.0);
            return mEq + (m0 - mEq) * Math.Exp(-hours / tau);
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double temp = Num(p, "vacuum_dry_temp_c");
            double hours = Num(p, "vacuum_dry_time_h");
            double moisture = ResidualMoisturePpm(temp, hours);
            bool laser = Str(p, "notching_method") == "laser";
            double burr = laser ? 0.12 : 0.30;
            double dust = laser ? 0.30 : 0.15;
            var size = Consts.SheetSizes[Str(p, "sheet_size")];
            double w = size[0], h = size[1];
            double oh = Consts.Cell["design_overhang_mm"];
            var a = state.Assembly;
            a["sheet_width_mm"] = w;
            a["sheet_height_mm"] = h;
            a["anode_width_mm"] = w + 2 * oh;
            a["anode_height_mm"] = h + 2 * oh;
            a["notch_burr"] = burr;
            a["notch_dust"] = dust;
            state.Activation["moisture_ppm"] = moisture;

            o["sheet_width_mm"] = M(w, "mm", "medium", Src.Text);
            o["sheet_height_mm"] = M(h, "mm", "medium", Src.Text);
            o["residual_moisture_ppm"] = M(moisture, "ppm", "trend", Src.Moist);
            r.Add(R("burr", burr, laser ? "레이저 노칭은 버가 적음" : "금형 타발 단면에 버 발생", Src.Laser));
            r.Add(R("dust", dust, laser ? "레이저 절단 스패터" : "타발 분진", Src.Laser));
            r.Add(R("binder_damage", SimMath.Sigmoid((temp - 140.0) / 4.0), "진공 건조 온도가 바인더 내열 한계에 가까움", Src.Text));
            r.Add(R("moisture", SimMath.Sigmoid((moisture - 300.0) / 60.0), "진공 건조 부족으로 수분 잔류", Src.Moist));
        }
    }

    public abstract class StackStepBase : ProcessStepCs
    {
        protected StackStepBase(string id, string pol) : base(id, pol) { }

        /// <summary>정렬 불량 + 버 + 분진을 독립 사건으로 합친 단락 리스크.</summary>
        public static double ShortRisk(CellState state, double alignTol)
        {
            double pAlign = SimMath.Sigmoid((alignTol - 0.9) / 0.12);
            double[] burrs =
            {
                CellState.Get(state.Electrodes["cathode"], "burr", 0.0), CellState.Get(state.Electrodes["anode"], "burr", 0.0),
                CellState.Get(state.Assembly, "notch_burr", 0.0),
            };
            double keep = 1.0 - pAlign;
            foreach (var b in burrs) keep *= 1.0 - 0.3 * b;
            keep *= 1.0 - 0.2 * CellState.Get(state.Assembly, "notch_dust", 0.0);
            return 1.0 - keep;
        }

        protected void StackCompute(CellState state, Dictionary<string, object> p, double temp, double press,
            Dictionary<string, Metric> o, List<Risk> r)
        {
            int n = (int)Math.Round(Num(p, "n_layers"), MidpointRounding.ToEven);
            double tol = Num(p, "align_tol_mm");
            double margin = Consts.Cell["design_overhang_mm"] - tol;
            double adhesion = SimMath.Sigmoid((temp - 75.0) / 8.0) * SimMath.Sigmoid((press - 0.4) / 0.25);
            double sepDamage = 1.0 - (1.0 - SimMath.Sigmoid((temp - 118.0) / 5.0)) * (1.0 - SimMath.Sigmoid((press - 3.0) / 0.4));
            double platingOh = SimMath.Sigmoid((0.3 - margin) / 0.1);
            var a = state.Assembly;
            a["n_layers"] = n;
            a["align_tol_mm"] = tol;
            a["overhang_margin_mm"] = margin;
            a["adhesion"] = adhesion;
            a["plating_overhang"] = platingOh;

            o["n_layers"] = M(n, "장", "medium", Src.Text);
            o["overhang_margin_mm"] = M(margin, "mm", "medium", Src.Text);
            o["adhesion_idx"] = M(adhesion, "", "trend", Src.Overview);
            r.Add(R("misalignment", SimMath.Sigmoid((tol - 0.6) / 0.12), "정렬 공차가 큼", Src.Overview));
            r.Add(R("short_circuit", ShortRisk(state, tol), "정렬 불량·버·분진이 겹침", Src.Overview));
            r.Add(R("lithium_plating", platingOh, "오버행 마진 부족 (가장자리 리튬 석출)", Src.Text));
            r.Add(R("separator_damage", sepDamage, "라미·히트프레스 온도 또는 압력 과다", Src.Text));
        }
    }

    public sealed class LamiStackStep : StackStepBase
    {
        public LamiStackStep(string id, string pol) : base(id, pol) { }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r) =>
            StackCompute(state, p, Num(p, "lami_temp_c"), Num(p, "lami_pressure_mpa"), o, r);
    }

    public sealed class AzsStep : StackStepBase
    {
        public AzsStep(string id, string pol) : base(id, pol) { }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            StackCompute(state, p, Num(p, "heat_press_temp_c"), Num(p, "heat_press_pressure_mpa"), o, r);
            double tension = Num(p, "separator_tension_n");
            r.Add(R("separator_wrinkle", SimMath.Sigmoid((4.0 - tension) / 0.8), "분리막 장력이 낮아 주름 발생", Src.Overview));
            double stretch = SimMath.Sigmoid((tension - 10.0) / 1.0);
            foreach (var x in r)
                if (x.Id == "separator_damage")
                    x.Score = 1.0 - (1.0 - x.Score) * (1.0 - stretch);
        }
    }

    /// <summary>탭 용접: 에너지 → 접합 저항 배율, 용접 손상 리스크 (경향용, sim/process/tab_weld.py).</summary>
    public sealed class TabWeldStep : ProcessStepCs
    {
        const double UnderGain = 0.6, OverGain = 0.2;

        public TabWeldStep(string id, string pol) : base(id, pol) { }

        /// <summary>DCIR에 곱하는 배율. 100%에서 정확히 1.</summary>
        public static double ResistanceFactor(double energyPct)
        {
            double under = Math.Max(0.0, 100.0 - energyPct) / 100.0;
            double over = Math.Max(0.0, energyPct - 100.0) / 100.0;
            return 1.0 + UnderGain * under * under + OverGain * over * over;
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double energy = Num(p, "weld_energy_pct");
            double factor = ResistanceFactor(energy);
            state.Assembly["weld_factor"] = factor;
            o["weld_area_idx"] = M(SimMath.Clamp(SimMath.Sigmoid((energy - 70.0) / 12.0), 0.0, 1.0), "", "trend", Src.Weld, "1에 가까울수록 고르게 붙음");
            o["weld_resistance_rel"] = M(factor, "배", "trend", Src.Weld, "1 = 추천 에너지로 용접한 셀");
            r.Add(R("weld_damage", SimMath.Sigmoid((energy - 125.0) / 6.0), "용접 에너지가 지나쳐 탭 호일이 상함", Src.Weld));
        }
    }

    /// <summary>충방전·그레이딩·품질검사: 성능 계산 뒤에 결과를 정리한다 (학습용 기준, sim/process/grading.py).</summary>
    public sealed class GradingStep : ProcessStepCs
    {
        const double QcLimit = 0.33;
        const string Note = "학습용 기준 (업체 기준 아님)";

        public GradingStep(string id, string pol) : base(id, pol) { }

        /// <summary>3 = A, 2 = B, 1 = C.</summary>
        public static int GradeOf(double capacityRatioPct, double weldFactor)
        {
            if (capacityRatioPct >= 96.0 && weldFactor <= 1.05) return 3;
            if (capacityRatioPct >= 90.0 && weldFactor <= 1.15) return 2;
            return 1;
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r) { } // 성능 계산 뒤에 Finish가 채운다

        public void Finish(CellState state, CellDesign design, Metric capacity)
        {
            var o = state.Outputs[Id];
            double ratio = design.IceScale * 100.0;
            double weld = CellState.Get(state.Assembly, "weld_factor", 1.0);
            var scores = new Dictionary<string, double>();
            foreach (var x in state.MergedRisks()) scores[x.Id] = x.Score;
            o["measured_capacity_ah"] = M(capacity.Value, "Ah", capacity.Confidence, capacity.Sources.ToArray(), capacity.Note);
            o["capacity_ratio_pct"] = M(ratio, "%", "trend", Src.Text, "손실이 없는 기준 설계 대비");
            o["grade"] = M(GradeOf(ratio, weld), "", "trend", Src.Text, "3 = A, 2 = B, 1 = C. " + Note);
            int passed = 0;
            void Check(string key, params string[] ids)
            {
                bool ok = true;
                foreach (var id in ids)
                    if (scores.TryGetValue(id, out var v) && v >= QcLimit) ok = false;
                if (key == "qc_resistance" && weld > 1.05) ok = false; // 용접이 덜 붙어 저항이 커진 셀
                if (ok) passed++;
                o[key] = M(ok ? 1.0 : 0.0, "", "trend", Src.Text, "1 = 통과, 0 = 주의. " + Note);
            }
            Check("qc_voltage", "short_circuit");
            Check("qc_resistance", "weld_damage", "poor_wetting");
            Check("qc_thickness", "gas");
            Check("qc_visual", state.IsCylinder ? "can_crack" : "seal_insulation"); // 캔은 실링부가 없어 홈의 균열을 본다
            Check("qc_leak", "leak");
            o["qc_pass_count"] = M(passed, "개", "trend", Src.Text, Note);
        }
    }

    public sealed class PackagingStep : ProcessStepCs
    {
        public PackagingStep(string id, string pol) : base(id, pol) { }

        public static double StackThicknessMm(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            double n = state.Assembly["n_layers"];
            var cell = Consts.Cell;
            double um = n * (2 * c["thickness_um"] + cell["al_foil_um"])
                        + (n + 1) * (2 * a["thickness_um"] + cell["cu_foil_um"])
                        + (2 * n + 2) * cell["separator_um"];
            return um / 1000.0;
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double temp = Num(p, "seal_temp_c"), t = Num(p, "seal_time_s");
            double strength = SimMath.Sigmoid((temp - 165.0) / 6.0) * (1.0 - 0.7 * SimMath.Sigmoid((temp - 215.0) / 6.0))
                              * (1.0 - Math.Exp(-t / 1.2));
            double leak = SimMath.Sigmoid(8.0 * (0.7 - strength));
            var a = state.Assembly;
            var cell = Consts.Cell;
            double clear = cell["pouch_clearance_mm"], seal = cell["seal_width_mm"];
            double thickness = StackThicknessMm(state) + 2 * cell["pouch_foil_mm"];
            double width = a["anode_width_mm"] + 2 * clear + 2 * seal;
            double length = a["anode_height_mm"] + 2 * clear + cell["tab_ends"] * cell["tab_space_mm"] + 2 * seal;
            double volume = width * length * thickness / 1000.0;
            a["cell_thickness_mm"] = thickness;
            a["cell_width_mm"] = width;
            a["cell_length_mm"] = length;
            a["cell_volume_cm3"] = volume;
            a["seal_strength"] = strength;

            o["seal_strength_idx"] = M(strength, "", "trend", Src.Text);
            o["cell_thickness_mm"] = M(thickness, "mm", "medium", Src.Text);
            o["cell_width_mm"] = M(width, "mm", "medium", Src.Text);
            o["cell_length_mm"] = M(length, "mm", "medium", Src.Text);
            o["cell_volume_cm3"] = M(volume, "cm³", "medium", Src.Text);
            r.Add(R("leak", leak, "실링 강도 부족", Src.Text));
            r.Add(R("seal_insulation", SimMath.Sigmoid((temp - 210.0) / 5.0), "실링 온도가 높아 실란트가 밀려남", Src.Text));
        }
    }

    // ---------------- 활성화 ----------------

    public sealed class FillingStep : ProcessStepCs
    {
        public FillingStep(string id, string pol) : base(id, pol) { }

        static double EpsAct(Dictionary<string, double> e) => (1.0 - e["porosity"]) * e["active_share"];

        /// <summary>공정 결과로 추정한 저율 용량 [Ah].</summary>
        public static double EstimateCapacityAh(CellState state, double iceScale = 1.0)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            double qpw = Electrochem.QPosWindowAhM2(c["thickness_um"], EpsAct(c), state.CathodeMaterial);
            double np = Electrochem.QNegTotalAhM2(a["thickness_um"], EpsAct(a)) / qpw;
            double area = state.Assembly["sheet_width_mm"] * state.Assembly["sheet_height_mm"] * 1e-6;
            double pairs = 2 * state.Assembly["n_layers"];
            return Electrochem.CyclableAhM2(c["thickness_um"], EpsAct(c), np, state.CathodeMaterial) * area * pairs * iceScale;
        }

        public static double PoreVolumeCm3(CellState state)
        {
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            var s = state.Assembly;
            var cell = Consts.Cell;
            double n = s["n_layers"];
            double nA = state.IsCylinder ? 1 : n + 1; // 원통형은 음극도 긴 띠 한 장
            double areaC = s["sheet_width_mm"] * s["sheet_height_mm"] / 100.0;
            double areaA = s["anode_width_mm"] * s["anode_height_mm"] / 100.0;
            return (2 * n * c["thickness_um"] * c["porosity"] * areaC
                    + 2 * nA * a["thickness_um"] * a["porosity"] * areaA
                    + 2 * nA * cell["separator_um"] * cell["separator_porosity"] * areaA) * 1e-4;
        }

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double gAh = Num(p, "electrolyte_g_ah");
            double hours = Num(p, "wetting_time_h");
            double qEst = EstimateCapacityAh(state);
            double electrolyteG = gAh * qEst;
            double pores = PoreVolumeCm3(state);
            double fill = electrolyteG / Consts.Cell["electrolyte_density"] / pores;
            var c = state.Electrodes["cathode"];
            var a = state.Electrodes["anode"];
            double thick = (c["thickness_um"] + a["thickness_um"]) / 2.0;
            double eps = (c["porosity"] + a["porosity"]) / 2.0;
            double areaCm2 = state.Assembly["sheet_width_mm"] * state.Assembly["sheet_height_mm"] / 100.0;
            if (state.IsCylinder) areaCm2 = Math.Pow(state.Assembly["sheet_height_mm"] / 10.0, 2); // 전해액은 위아래 끝면으로 스며든다
            double tau = 8.0 * Math.Pow(thick / 70.0, 2) * Math.Pow(0.3 / eps, 1.5) * Math.Sqrt(areaCm2 / 200.0);
            double wetting = Math.Min(1.0, fill) * (1.0 - Math.Exp(-hours * (0.5 + 0.5 * Math.Min(fill, 2.0)) / tau));
            var act = state.Activation;
            act["electrolyte_g"] = electrolyteG;
            act["fill_ratio"] = fill;
            act["wetting"] = wetting;
            act["q_est_ah"] = qEst;

            o["electrolyte_g"] = M(electrolyteG, "g", "medium", Src.Text);
            o["fill_ratio"] = M(fill, "", "medium", Src.Text, "1 미만이면 기공을 다 채우지 못함");
            o["wetting_idx"] = M(wetting, "", "trend", Src.Proc);
            // 함침 부족 리스크는 에이징 후 최종 함침도로 판단한다 (AgingDegassingStep)
        }
    }

    public sealed class FormationStep : ProcessStepCs
    {
        public FormationStep(string id, string pol) : base(id, pol) { }

        static double Log2(double x) => Math.Log(x) / Math.Log(2.0);

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double cRate = Num(p, "c_rate"), vcut = Num(p, "cutoff_v"), temp = Num(p, "temp_c");
            double vRef = Consts.Cathode(state.CathodeMaterial).UpperCutoffV; // 이 전압을 넘으면 부반응이 급증
            var act = state.Activation;
            double wetting = CellState.Get(act, "wetting", 1.0);
            double moisture = CellState.Get(act, "moisture_ppm", 100.0);
            double ice = Consts.Cell["ice_ref"] - 0.025 * Log2(cRate / 0.1) - 0.10 * (1.0 - wetting)
                         - 0.02 * (moisture / 100.0 - 1.0) - 0.0008 * (temp - 25.0) - 0.1 * Math.Max(0.0, vcut - vRef);
            ice = SimMath.Clamp(ice, 0.6, 0.95);
            double sei = SimMath.Clamp(1.0 - 0.12 * Log2(cRate / 0.1) - 0.3 * (1.0 - wetting), 0.3, 1.3);
            double gas = 0.2 * Math.Sqrt(cRate / 0.1) + 0.3 * moisture / 100.0 + 0.01 * (temp - 25.0)
                         + (vcut > vRef ? 0.5 : 0.1) * (vcut - vRef) / 0.1;
            act["ice"] = ice;
            act["sei_quality"] = sei;
            act["gas"] = gas;

            o["ice_pct"] = M(ice * 100.0, "%", "trend", Src.Sei);
            o["sei_quality_idx"] = M(sei, "", "trend", Src.Sei, "1 = 기준 조건");
            o["gas_idx"] = M(gas, "", "trend", Src.SeiMoist, "0.5 = 기준 조건");
            r.Add(R("gas", SimMath.Sigmoid((gas - 0.9) / 0.15), "빠른 포메이션·수분·높은 온도로 가스 증가", Src.Sei));
        }
    }

    public sealed class AgingDegassingStep : ProcessStepCs
    {
        public AgingDegassingStep(string id, string pol) : base(id, pol) { }

        /// <summary>기간·온도만큼 더 스며든 함침도.</summary>
        static double WetMore(double w, double days, double temp)
        {
            double tau = 3.0 * Math.Exp(-(temp - 25.0) / 20.0);
            return w + (1.0 - w) * (1.0 - Math.Exp(-days / tau));
        }

        /// <summary>보관 중 SEI가 자라 줄어드는 용량 비율.</summary>
        static double SeiLoss(double days, double temp) => 0.0015 * days * Math.Exp((temp - 25.0) / 15.0);

        protected override void Compute(CellState state, Dictionary<string, object> p, Dictionary<string, Metric> o,
            List<Risk> r)
        {
            double days = Num(p, "aging_days"), temp = Num(p, "aging_temp_c");
            var act = state.Activation;
            double w = CellState.Get(act, "wetting", 1.0);
            double hotDays = Num(p, "hot_days"), hotTemp = Num(p, "hot_temp_c");
            double wHot = WetMore(w, hotDays, hotTemp); // 고온 → 상온 순서
            double wFinal = WetMore(wHot, days, temp);
            double screen = 1.0 - Math.Exp(-days / 5.0);
            double loss = SeiLoss(days, temp) + SeiLoss(hotDays, hotTemp);
            double wetFactor = 1.0 - 0.5 * Math.Max(0.0, 0.97 - wFinal);
            double capFactor = (1.0 - loss) * wetFactor;
            double residualGas = CellState.Get(act, "gas", 0.5) * (state.IsCylinder ? 1.0 : 0.15); // 캔은 가스를 빼지 않는다
            double ice = CellState.Get(act, "ice", Consts.Cell["ice_ref"]);
            double iceScale = ice / Consts.Cell["ice_ref"] * capFactor;
            act["wetting_final"] = wFinal;
            act["ocv_screen"] = screen;
            act["aging_factor"] = capFactor;
            act["ice_scale"] = iceScale;
            act["residual_gas"] = residualGas;

            o["wetting_final_idx"] = M(wFinal, "", "trend", Src.Proc);
            o["ocv_screen_idx"] = M(screen, "", "trend", Src.Proc);
            o[state.IsCylinder ? "can_gas_idx" : "residual_gas_idx"] = M(residualGas, "", "trend", Src.Text);
            o["aging_capacity_factor_pct"] = M(capFactor * 100.0, "%", "trend", Src.Text);
            r.Add(R("poor_wetting", SimMath.Sigmoid((0.85 - wFinal) / 0.05), "에이징 후에도 함침이 덜 됨", Src.Proc));
        }
    }
}
