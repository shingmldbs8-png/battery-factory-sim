// 전압 범위 → 방전 곡선 가운데 쓰는 구간 (docs/design/21_cell_spec.md 21.4). Python sim/perf/voltage_window.py 이식.
// 계산표는 가장 높은 충전 상한에서 하한 2.5 V까지 방전한 곡선이라, 범위를 좁히면 앞과 뒤를 잘라 쓴다.
using System;
using System.Collections.Generic;

namespace BatteryFactory.Sim
{
    public static class VoltageWindow
    {
        /// <summary>흑연-SiOx 전위 [V] (Chen 2020).</summary>
        public static double OcpNegative(double y) =>
            1.9793 * Math.Exp(-39.3631 * y) + 0.2482 - 0.0909 * Math.Tanh(29.8538 * (y - 0.1234))
            - 0.04478 * Math.Tanh(14.9159 * (y - 0.2769)) - 0.0205 * Math.Tanh(30.4444 * (y - 0.6103));

        /// <summary>양극 전위 [V]. NMC811은 Chen 2020, LFP는 Afshar 2017.</summary>
        public static double OcpPositive(double x, string cathode) => cathode == "lfp"
            ? 3.4077 - 0.020269 * x + 0.5 * Math.Exp(-150.0 * x) - 0.9 * Math.Exp(-30.0 * (1.0 - x))
            : -0.8090 * x + 4.4875 - 0.0428 * Math.Tanh(18.5138 * (x - 0.5542))
              - 17.7326 * Math.Tanh(15.7890 * (x - 0.3117)) + 17.5842 * Math.Tanh(15.9308 * (x - 0.3120));

        /// <summary>만충에서 가역 용량의 qFrac만큼 방전한 뒤 쉬는 전압 [V].</summary>
        public static double RestVoltage(double qFrac, double npRatio, string cathode)
        {
            var m = Consts.Cathode(cathode);
            double qpw = Electrochem.QPosWindowAhM2(100.0, 0.6, cathode);
            double q = qFrac * Electrochem.CyclableAhM2(100.0, 0.6, npRatio, cathode);
            double x = m.X100 + q / qpw * (m.X0 - m.X100);
            double y = Electrochem.NegY100(npRatio, out _) - q / (qpw * npRatio);
            return OcpPositive(x, cathode) - OcpNegative(y);
        }

        /// <summary>충전 상한을 낮출 때 덜 채우는 양 (가역 용량 대비 0~1).</summary>
        public static double UpperCut(double upperV, double npRatio, string cathode)
        {
            if (upperV >= Consts.Cathode(cathode).UpperCutoffV - 1e-9) return 0.0;
            if (upperV >= RestVoltage(0.0, npRatio, cathode)) return 0.0;
            double lo = 0.0, hi = 0.95;
            for (int i = 0; i < 40; i++)
            {
                double mid = (lo + hi) / 2.0;
                if (RestVoltage(mid, npRatio, cathode) > upperV) lo = mid;
                else hi = mid;
            }
            return (lo + hi) / 2.0;
        }

        /// <summary>곡선이 하한 전압에 닿는 자리 (곡선 전체 길이 대비 0~1).</summary>
        public static double LowerCut(double[] v, double lowerV)
        {
            int n = v.Length;
            for (int i = 1; i < n; i++)
                if (v[i] < lowerV)
                {
                    if (v[i - 1] <= lowerV) return (i - 1) / (double)(n - 1);
                    return (i - 1 + (v[i - 1] - lowerV) / (v[i - 1] - v[i])) / (n - 1);
                }
            return 1.0;
        }

        /// <summary>균등 간격 곡선의 pos(0~1) 자리 전압.</summary>
        public static double ValueAt(double[] v, double pos)
        {
            int n = v.Length;
            double u = pos * (n - 1);
            int i = Math.Min(n - 2, (int)u);
            return v[i] + (v[i + 1] - v[i]) * (u - i);
        }

        /// <summary>쓰는 구간만 남긴 곡선 (점 수는 같음)과 평균 전압.</summary>
        public static double[] CutCurve(double[] v, double start, double end, out double meanV)
        {
            int n = v.Length;
            var o = new double[n];
            for (int i = 0; i < n; i++) o[i] = ValueAt(v, start + (end - start) * i / (n - 1));
            meanV = o[0];
            if (end - start <= 1e-12) return o;
            var xs = new List<double> { start };
            for (int i = 0; i < n; i++)
            {
                double x = i / (double)(n - 1);
                if (start < x && x < end) xs.Add(x);
            }
            xs.Add(end);
            double area = 0.0;
            for (int i = 0; i < xs.Count - 1; i++)
                area += (ValueAt(v, xs[i]) + ValueAt(v, xs[i + 1])) * 0.5 * (xs[i + 1] - xs[i]);
            meanV = area / (end - start);
            return o;
        }

        /// <summary>요청의 전압 범위를 검사해 채운다. 비었거나 기본 범위면 false (계산표 그대로).</summary>
        public static bool Resolve(VoltageWindowIn w, string cathode, out double upper, out double lower)
        {
            var lim = Consts.Spec.Voltage[cathode];
            upper = w?.UpperV ?? lim.UpperMax;
            lower = w?.LowerV ?? lim.LowerMin;
            Check(upper, lim.UpperMin, lim.UpperMax, "충전 상한 전압", "upper_v");
            Check(lower, lim.LowerMin, lim.LowerMax, "방전 하한 전압", "lower_v");
            return upper < lim.UpperMax - 1e-9 || lower > 2.5 + 1e-9;
        }

        static void Check(double v, double min, double max, string label, string key)
        {
            if (v < min - 1e-9 || v > max + 1e-9 || double.IsNaN(v))
                throw new SimError("out_of_range", $"{label}이(가) 허용 범위 밖입니다", "voltage_window." + key, new[] { min, max });
        }
    }
}
