// 사전 계산표 읽기와 6축 다선형 보간. Python sim/perf/table.py와 같은 알고리즘.
// 배열 형식: float32 little-endian, [축1..축6][C-rate][41]: 0번 = 이용률(방전 용량/공칭), 1~40번 = 전압.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace BatteryFactory.Sim
{
    public sealed class PerfTable
    {
        public string Version;
        public string[] AxisNames;
        public double[][] Axes;
        public double[] CRates;
        public int Points;
        public bool Validated;
        readonly float[] data;
        readonly int[] strides; // 축별 보폭 (float 개수)
        readonly int blockSize; // C-rate × (1+점수)

        PerfTable(JObject meta, float[] values)
        {
            Version = (string)meta["version"];
            var axes = (JArray)meta["axes"];
            AxisNames = new string[axes.Count];
            Axes = new double[axes.Count][];
            for (int i = 0; i < axes.Count; i++)
            {
                AxisNames[i] = (string)axes[i]["name"];
                Axes[i] = axes[i]["values"].ToObject<double[]>();
            }
            CRates = meta["c_rates"].ToObject<double[]>();
            Points = (int)meta["points"];
            Validated = meta["validation"]?["passed"]?.Value<bool>() ?? false;
            blockSize = CRates.Length * (Points + 1);
            strides = new int[Axes.Length];
            int s = blockSize;
            for (int d = Axes.Length - 1; d >= 0; d--)
            {
                strides[d] = s;
                s *= Axes[d].Length;
            }
            if (s != values.Length)
                throw new SimError("data_load_failed", $"계산표 크기가 맞지 않습니다 ({values.Length} != {s})");
            data = values;
        }

        public static PerfTable Load(string metaJson, byte[] bytes)
        {
            var values = new float[bytes.Length / 4];
            if (BitConverter.IsLittleEndian)
                Buffer.BlockCopy(bytes, 0, values, 0, values.Length * 4);
            else
                for (int i = 0; i < values.Length; i++)
                {
                    var b = new[] { bytes[4 * i + 3], bytes[4 * i + 2], bytes[4 * i + 1], bytes[4 * i] };
                    values[i] = BitConverter.ToSingle(b, 0);
                }
            return new PerfTable(JObject.Parse(metaJson), values);
        }

        /// <summary>격자점 원본 값 (테스트용). idx = 축별 격자 번호.</summary>
        public double Raw(int[] idx, int rate, int k)
        {
            int off = rate * (Points + 1) + k;
            for (int d = 0; d < idx.Length; d++) off += idx[d] * strides[d];
            return data[off];
        }

        /// <summary>반환: [C-rate, 1+점수] 배열. clamped = 한 축이라도 범위 밖이었는지.</summary>
        public double[,] Interpolate(IDictionary<string, double> point, out bool clamped)
        {
            int n = Axes.Length;
            var idx = new int[n];
            var frac = new double[n];
            clamped = false;
            for (int d = 0; d < n; d++)
            {
                var ax = Axes[d];
                double x = point[AxisNames[d]];
                if (x < ax[0] - 1e-9 || x > ax[ax.Length - 1] + 1e-9) clamped = true;
                x = Math.Min(Math.Max(x, ax[0]), ax[ax.Length - 1]);
                // searchsorted(side="right") - 1
                int i = UpperBound(ax, x) - 1;
                i = Math.Min(Math.Max(i, 0), ax.Length - 2);
                idx[d] = i;
                frac[d] = (x - ax[i]) / (ax[i + 1] - ax[i]);
            }

            int rates = CRates.Length, cols = Points + 1;
            var outArr = new double[rates, cols];
            for (int corner = 0; corner < (1 << n); corner++)
            {
                double w = 1.0;
                int off = 0;
                for (int d = 0; d < n; d++)
                {
                    int bit = (corner >> d) & 1;
                    w *= bit == 1 ? frac[d] : 1.0 - frac[d];
                    off += (idx[d] + bit) * strides[d];
                }
                if (w <= 0.0) continue;
                for (int r = 0; r < rates; r++)
                for (int k = 0; k < cols; k++)
                    outArr[r, k] += w * data[off + r * cols + k];
            }
            return outArr;
        }

        static int UpperBound(double[] a, double x)
        {
            int lo = 0, hi = a.Length;
            while (lo < hi)
            {
                int mid = (lo + hi) / 2;
                if (a[mid] <= x) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
    }

    /// <summary>CellDesign → 계산표 축 값 → 보간 결과.</summary>
    public sealed class PerfTableInterpolator
    {
        public readonly PerfTable Table;

        public PerfTableInterpolator(PerfTable table)
        {
            Table = table ?? throw new SimError("data_load_failed", "계산표가 없습니다");
        }

        public static Dictionary<string, double> TablePoint(CellDesign d) => new Dictionary<string, double>
        {
            { "transport_index", Electrochem.TransportIndex(d.PosThicknessUm, d.PosPorosity, d.PosActiveShare, d.CathodeMaterial) },
            { "pos_porosity", d.PosPorosity },
            { "pos_active_share", d.PosActiveShare },
            { "np_ratio", d.NpRatio },
            { "neg_porosity", d.NegPorosity },
            { "pos_radius_um", d.PosRadiusUm },
        };

        public double[,] Evaluate(CellDesign design, out bool clamped) =>
            Table.Interpolate(TablePoint(design), out clamped);
    }
}
