// PerformanceModel: CellDesign → 용량·에너지·에너지밀도·C-rate·DCIR·수명 경향.
// Python sim/perf/performance.py의 table 모드 이식 (앱은 계산표 보간만 쓴다).
using System;
using System.Collections.Generic;
using System.Linq;

namespace BatteryFactory.Sim
{
    public sealed class PerfResult
    {
        public Performance Performance;
        public List<string> Warnings = new List<string>();
        public bool Clamped;
    }

    public static class PerformanceModel
    {
        static readonly string[] SDesignExtra = { "lain2019", "korthauer2018" };
        static readonly string[] SSei = { "an2016" };

        // 도전재 망 보정 (경험식, trend). 기준(도전재 3%, 분산 0.865)에서 1.
        const double CondRefPct = 3.0;
        const double DispersionRef = 0.8647;

        static double NetGain(double cRate) => cRate == 1.0 ? 0.015 : cRate == 2.0 ? 0.03 : 0.0;

        /// <summary>√사이클 용량 감소 계수 (SEI 성장 √t 경향 기반 경험식).</summary>
        public static double LifeK(CellState state, double plating)
        {
            var act = state.Activation;
            double sei = CellState.Get(act, "sei_quality", 1.0);
            double fill = CellState.Get(act, "fill_ratio", 1.1);
            double moisture = CellState.Get(act, "moisture_ppm", 100.0);
            double wet = CellState.Get(act, "wetting_final", 1.0);
            return 0.35 * Consts.Cathode(state.CathodeMaterial).LifeKFactor / sei * (1 + 1.5 * Math.Max(0.0, 1.1 - fill)) * (1 + Math.Max(0.0, moisture - 100.0) / 500.0)
                   * (1 + 1.5 * plating) * (1 + 0.5 * Math.Max(0.0, 0.97 - wet));
        }

        /// <summary>양극 도전재 망 지수 = √(도전재/기준) × (분산도/기준).</summary>
        public static double ConductiveNetwork(CellState state)
        {
            var e = state.Electrodes["cathode"];
            double cond = Math.Max(CellState.Get(e, "conductive_pct", CondRefPct), 0.05);
            double disp = Math.Max(CellState.Get(e, "dispersion", DispersionRef), 0.05);
            return Math.Sqrt(cond / CondRefPct) * (disp / DispersionRef);
        }

        public static double NetworkFactor(double net, double cRate) =>
            Math.Min(Math.Max(1.0 + NetGain(cRate) * Math.Log(net), 0.85), 1.02);

        static Metric Mt(double value, int nd, string unit, string conf, string[] src, string note = "") =>
            new Metric(SimMath.Round(value, nd), unit, conf, src, note);

        public static PerfResult Evaluate(CellDesign design, CellState state, PerfTableInterpolator interp, VoltageWindowIn voltageWindow = null)
        {
            var arr = interp.Evaluate(design, out bool clamped);
            var cRates = interp.Table.CRates;
            int nPoints = interp.Table.Points;
            double net = ConductiveNetwork(state);
            for (int k = 1; k < cRates.Length; k++)
                arr[k, 0] = Math.Min(arr[k, 0] * NetworkFactor(net, cRates[k]), arr[0, 0]);

            double scaleArea = design.AreaM2 * design.Pairs;
            double scale = scaleArea * design.IceScale;
            double qNomM2 = Electrochem.CyclableAhM2(design.PosThicknessUm, design.PosEpsAct, design.NpRatio, design.CathodeMaterial);
            var mat = Consts.Cathode(design.CathodeMaterial);
            string[] sPerf = mat.PerfSources, sLife = mat.LifeSources, sPerfDesign = sPerf.Concat(SDesignExtra).ToArray();

            bool inRec = state.Warnings.Count == 0; // 추천 범위 밖 조건이 있으면 검증 영역 밖
            string conf, confNote;
            if (interp.Table.Validated && !clamped && inRec)
            {
                conf = "high";
                confNote = "";
            }
            else
            {
                conf = "medium";
                confNote = "추천 범위 밖 조건·계산표 범위 밖·검증 미달 중 하나 → 신뢰도 낮춤";
            }
            if (conf == "high" && mat.ConfidenceCap != "high")
            {
                conf = mat.ConfidenceCap;
                confNote = mat.PerfNote;
            }

            bool window = VoltageWindow.Resolve(voltageWindow, design.CathodeMaterial, out double upperV, out double lowerV);
            double skip = window ? VoltageWindow.UpperCut(upperV, design.NpRatio, design.CathodeMaterial) : 0.0;
            string confHighRate = conf; // 1C·2C 결과의 신뢰도
            if (window)
            {
                // 잘라 낸 곡선은 직접 계산과 비교하지 않았으므로 한 단계 낮춘다
                conf = "medium";
                confNote = "전압 범위를 좁혀 방전 곡선의 일부만 사용";
                confHighRate = "trend";
            }

            var perf = new Performance();
            var caps = new double[cRates.Length];
            var energies = new double[cRates.Length];
            for (int k = 0; k < cRates.Length; k++)
            {
                double cap = arr[k, 0] * qNomM2 * scale;
                var v = new double[nPoints];
                var x = new double[nPoints];
                for (int i = 0; i < nPoints; i++)
                {
                    v[i] = arr[k, i + 1];
                    x[i] = i == nPoints - 1 ? cap : cap / (nPoints - 1) * i; // np.linspace
                }
                double energy = 0.0;
                if (cap > 0)
                    for (int i = 0; i < nPoints - 1; i++)
                        energy += (v[i] + v[i + 1]) * 0.5 * (x[i + 1] - x[i]); // np.trapezoid
                string cConf = k == 0 ? conf : confHighRate;
                if (window)
                {
                    double util = arr[k, 0];
                    double start = util > 0 ? Math.Min(1.0, skip / util) : 1.0;
                    double end = Math.Max(start, VoltageWindow.LowerCut(v, lowerV));
                    if (k == 0)
                        perf.VoltageWindow = new VoltageWindowOut
                        {
                            UpperV = upperV, LowerV = lowerV, StartAh = SimMath.Round(start * cap, 4), EndAh = SimMath.Round(end * cap, 4),
                            FullCurve = new Curve
                            {
                                CRate = cRates[k], XLabel = "용량 (Ah)", YLabel = "전압 (V)",
                                X = x.Select(a => SimMath.Round(a, 4)).ToList(), Y = v.Select(b => SimMath.Round(b, 4)).ToList(),
                                Confidence = conf, Sources = sPerf.ToList(),
                            },
                        };
                    v = VoltageWindow.CutCurve(v, start, end, out double meanV);
                    cap *= end - start;
                    for (int i = 0; i < nPoints; i++) x[i] = i == nPoints - 1 ? cap : cap / (nPoints - 1) * i;
                    energy = meanV * cap;
                }
                caps[k] = cap;
                energies[k] = energy;
                perf.Curves.Add(new Curve
                {
                    CRate = cRates[k], XLabel = "용량 (Ah)", YLabel = "전압 (V)",
                    X = x.Select(a => SimMath.Round(a, 4)).ToList(), Y = v.Select(b => SimMath.Round(b, 4)).ToList(),
                    Confidence = cConf, Sources = sPerf.ToList(),
                });
                perf.RateTable.Add(new RateRow { CRate = cRates[k], CapacityAh = Mt(cap, 4, "Ah", cConf, sPerf, confNote) });
            }

            double cap02 = caps[0], energy02 = energies[0];
            double retention = cap02 > 0 ? caps[2] / cap02 * 100.0 : 0.0;
            double iUnit = qNomM2 * scaleArea; // 1C 전류 [A]
            double dcir = iUnit > 0 ? (arr[0, 2] - arr[1, 2]) / (0.8 * iUnit) * 1000.0 : 0.0;

            double weld = CellState.Get(state.Assembly, "weld_factor", 1.0); // 탭 용접 저항 배율 (trend)
            dcir *= weld;
            double foil = CellState.Get(state.Assembly, "foil_resistance_mohm", 0.0); // 원통형: 전류가 호일을 따라 나가는 저항
            dcir += foil;

            double plating = state.MergedRisks().Where(r => r.Id == "lithium_plating").Select(r => r.Score).DefaultIfEmpty(0.0).Max();
            double kLife = LifeK(state, plating);
            double cycles80 = Math.Pow(20.0 / kLife, 2);
            var ns = Enumerable.Range(0, 31).Select(i => i * 100.0).ToList();
            var lifeY = ns.Select(n => SimMath.Round(Math.Max(50.0, 100.0 - kLife * Math.Sqrt(n)), 3)).ToList();
            double ice = CellState.Get(state.Activation, "ice", 0.88);

            perf.CapacityAh = Mt(cap02, 4, "Ah", conf, sPerf, confNote != "" ? confNote : "0.2C 방전");
            perf.EnergyWh = Mt(energy02, 3, "Wh", conf, sPerf, "0.2C 방전 곡선 적분");
            perf.MeanVoltageV = Mt(cap02 > 0 ? energy02 / cap02 : 0.0, 4, "V", conf, sPerf, "0.2C 방전 에너지 / 용량");
            perf.WhPerKg = Mt(energy02 / (design.CellMassG / 1000.0), 2, "Wh/kg", "medium", sPerfDesign, "셀 무게는 부품 구성표로 추정");
            perf.WhPerL = Mt(energy02 / (design.CellVolumeCm3 / 1000.0), 2, "Wh/L", "medium", sPerfDesign, state.IsCylinder ? "원통 외형 부피 기준" : "실링부 포함 외형 부피 기준");
            perf.IcePct = Mt(ice * 100.0, 2, "%", "trend", SSei);
            perf.Retention2CPct = Mt(retention, 3, "%", confHighRate, sPerf, "2C 용량 / 0.2C 용량");
            perf.DcirMohm = Mt(dcir, 4, "mΩ", weld == 1.0 && foil == 0.0 ? "medium" : "trend", sPerf,
                "0.2C·1C 초기 전압 차로 추정" + (weld == 1.0 ? "" : ", 탭 용접 경향식 반영")
                + (foil == 0.0 ? "" : ", 호일 저항 더함. 방전 곡선에는 넣지 않음"));
            perf.CycleLife80 = Mt(cycles80, 0, "cycles", "trend", sLife, "SEI √t 성장 경험식");
            perf.CycleTrend = new Curve
            {
                XLabel = "사이클", YLabel = "용량 유지율 (%)", X = ns, Y = lifeY, Confidence = "trend", Sources = sLife.ToList(),
            };

            var res = new PerfResult { Performance = perf, Clamped = clamped };
            if (clamped) res.Warnings.Add("성능 계산 조합이 계산표 범위 밖이라 가장 가까운 경계값으로 계산했습니다");
            return res;
        }
    }
}
