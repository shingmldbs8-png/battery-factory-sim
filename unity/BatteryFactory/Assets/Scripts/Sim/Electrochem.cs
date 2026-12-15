// 수학 도우미와 전극 조성·두께 → 단위 면적 용량 계산. Python sim/core/mathutil.py, electrochem.py 이식.
using System;

namespace BatteryFactory.Sim
{
    public static class SimMath
    {
        public static double Clamp(double x, double lo, double hi) => Math.Max(lo, Math.Min(hi, x));

        public static double Sigmoid(double x)
        {
            if (x < -60) return 0.0;
            if (x > 60) return 1.0;
            return 1.0 / (1.0 + Math.Exp(-x));
        }

        /// <summary>Python round(x, n)과 같은 반올림 (짝수 반올림).</summary>
        public static double Round(double x, int nd = 4) => Math.Round(x, nd, MidpointRounding.ToEven);
    }

    public static class Electrochem
    {
        public const double Y100Max = 0.98; // 음극이 받을 수 있는 최대 화학량론
        public const double TransportShareExp = 1.6;

        /// <summary>질량 조성 → (고체 부피 중 활물질 비율, 고체 평균 밀도 g/cm3).</summary>
        public static (double share, double rhoSolid) ActiveShare(string polarity, double activePct, double conductivePct,
            double binderPct, string cathode = Consts.DefaultCathode)
        {
            var m = Consts.Materials[polarity];
            double vAct = activePct / (polarity == "cathode" ? Consts.Cathode(cathode).ActiveDensity : m.ActiveDensity);
            double vCon = conductivePct / m.ConductiveDensity;
            double vBin = binderPct / m.BinderDensity;
            double vTot = vAct + vCon + vBin;
            return (vAct / vTot, (activePct + conductivePct + binderPct) / vTot);
        }

        /// <summary>양극 사용 창(x100→x0) 용량 [Ah/m2].</summary>
        public static double QPosWindowAhM2(double thicknessUm, double epsAct, string cathode)
        {
            var c = Consts.Cathode(cathode);
            return Consts.F * c.CmaxP * epsAct * thicknessUm * 1e-6 * (c.X0 - c.X100) / 3600.0;
        }

        /// <summary>음극 전체(0→1) 용량 [Ah/m2].</summary>
        public static double QNegTotalAhM2(double thicknessUm, double epsAct) =>
            Consts.F * Consts.Chen.CmaxN * epsAct * thicknessUm * 1e-6 / 3600.0;

        /// <summary>Chen2020 셀의 (음극으로 옮겨지는 리튬) / (양극 사용 창) 비율. LFP도 같은 값을 쓴다 (같은 음극이라는 가정, 확인 필요).</summary>
        public static double LiInventoryFactor()
        {
            var c = Consts.Chen;
            double qpw = QPosWindowAhM2(c.PosThicknessM * 1e6, c.PosEpsAct, Consts.DefaultCathode);
            double qn = QNegTotalAhM2(c.NegThicknessM * 1e6, c.NegEpsAct);
            return (c.Y100 - c.Y0) * qn / qpw;
        }

        /// <summary>만충 음극 화학량론. N/P가 작으면 상한에 걸리고 plating = true.</summary>
        public static double NegY100(double npRatio, out bool plating)
        {
            double y = Consts.Chen.Y0 + LiInventoryFactor() / npRatio;
            plating = y > Y100Max;
            return plating ? Y100Max : y;
        }

        /// <summary>단위 면적 가역 용량 추정 [Ah/m2] (저율, 기준 ICE).</summary>
        public static double CyclableAhM2(double posThicknessUm, double posEpsAct, double npRatio, string cathode)
        {
            double qpw = QPosWindowAhM2(posThicknessUm, posEpsAct, cathode);
            double qn = qpw * npRatio;
            double y100 = NegY100(npRatio, out _);
            return Math.Min(LiInventoryFactor() * qpw, (y100 - Consts.Chen.Y0) * qn);
        }

        /// <summary>활물질 부피당 사용 용량 / NMC811 값 (κ).</summary>
        public static double CapacityRatio(string cathode)
        {
            var m = Consts.Cathode(cathode);
            var r = Consts.Cathode(Consts.DefaultCathode);
            return m.CmaxP * (m.X0 - m.X100) / (r.CmaxP * (r.X0 - r.X100));
        }

        /// <summary>수송 지표 κ(L/100µm)²(1−ε)share^1.6/ε^1.5 — 계산표 축 1.</summary>
        public static double TransportIndex(double posThicknessUm, double posPorosity, double posActiveShare, string cathode) =>
            CapacityRatio(cathode) * Math.Pow(posThicknessUm / 100.0, 2) * (1.0 - posPorosity) * Math.Pow(posActiveShare, TransportShareExp)
            / Math.Pow(posPorosity, 1.5);
    }
}
