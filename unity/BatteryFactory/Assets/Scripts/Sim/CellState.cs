// 공정 체인을 따라 흐르는 셀 상태와, 성능 모델에 넘기는 CellDesign. Python sim/core/state.py 이식.
using System.Collections.Generic;
using System.Linq;

namespace BatteryFactory.Sim
{
    public sealed class CellState
    {
        public string CellType = "pouch";
        public string StackingMethod = "lami_stack";
        public string CathodeMaterial = Consts.DefaultCathode;
        /// <summary>원통형 규격 (18650 …). 파우치는 null.</summary>
        public string CanSize;
        public bool IsCylinder => CellType == "cylindrical";
        public readonly Dictionary<string, Dictionary<string, double>> Electrodes = new Dictionary<string, Dictionary<string, double>>
        {
            { "cathode", new Dictionary<string, double>() },
            { "anode", new Dictionary<string, double>() },
        };
        public readonly Dictionary<string, double> Assembly = new Dictionary<string, double>();
        public readonly Dictionary<string, double> Activation = new Dictionary<string, double>();
        public readonly Dictionary<string, Dictionary<string, object>> Params = new Dictionary<string, Dictionary<string, object>>();
        public readonly Dictionary<string, Dictionary<string, Metric>> Outputs = new Dictionary<string, Dictionary<string, Metric>>();
        public readonly Dictionary<string, List<Risk>> StepRisks = new Dictionary<string, List<Risk>>();
        public readonly List<string> Warnings = new List<string>();

        /// <summary>같은 리스크 id는 가장 높은 점수 하나만 남긴다 (점수 내림차순).</summary>
        public List<Risk> MergedRisks()
        {
            var best = new Dictionary<string, Risk>();
            var order = new List<string>();
            foreach (var risks in StepRisks.Values)
            foreach (var r in risks)
            {
                if (!best.TryGetValue(r.Id, out var cur))
                {
                    best[r.Id] = r;
                    order.Add(r.Id);
                }
                else if (r.Score > cur.Score) best[r.Id] = r;
            }
            return order.Select(id => best[id]).OrderBy(r => -r.Score).ToList();
        }

        public static double Get(Dictionary<string, double> d, string key, double fallback) =>
            d.TryGetValue(key, out var v) ? v : fallback;
    }

    /// <summary>성능 계산과 에너지밀도 계산에 필요한 최종 설계값.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CellDesign
    {
        public double PosThicknessUm, PosPorosity, PosActiveShare, PosRadiusUm;
        public double NegThicknessUm, NegPorosity, NegActiveShare, NegRadiusUm;
        public double NpRatio;
        public double SheetWidthMm, SheetHeightMm;
        public int NLayers;
        public double IceScale, CellMassG, CellVolumeCm3, CellThicknessMm, ElectrolyteG;
        public string CathodeMaterial = Consts.DefaultCathode;

        public double AreaM2 => SheetWidthMm * SheetHeightMm * 1e-6;
        public int Pairs => 2 * NLayers;
        public double PosEpsAct => (1.0 - PosPorosity) * PosActiveShare;
        public double NegEpsAct => (1.0 - NegPorosity) * NegActiveShare;

        /// <summary>design.* 지표 키 순서 (Python DESIGN_UNITS).</summary>
        public static readonly (string key, string unit)[] Keys =
        {
            ("pos_thickness_um", "µm"), ("pos_porosity", ""), ("pos_active_share", ""), ("pos_radius_um", "µm"),
            ("neg_thickness_um", "µm"), ("neg_porosity", ""), ("neg_active_share", ""), ("neg_radius_um", "µm"),
            ("np_ratio", ""), ("n_layers", "장"), ("cell_mass_g", "g"), ("cell_volume_cm3", "cm³"),
            ("cell_thickness_mm", "mm"), ("electrolyte_g", "g"),
        };

        public double ValueOf(string key)
        {
            switch (key)
            {
                case "pos_thickness_um": return PosThicknessUm;
                case "pos_porosity": return PosPorosity;
                case "pos_active_share": return PosActiveShare;
                case "pos_radius_um": return PosRadiusUm;
                case "neg_thickness_um": return NegThicknessUm;
                case "neg_porosity": return NegPorosity;
                case "neg_active_share": return NegActiveShare;
                case "neg_radius_um": return NegRadiusUm;
                case "np_ratio": return NpRatio;
                case "n_layers": return NLayers;
                case "cell_mass_g": return CellMassG;
                case "cell_volume_cm3": return CellVolumeCm3;
                case "cell_thickness_mm": return CellThicknessMm;
                case "electrolyte_g": return ElectrolyteG;
            }
            throw new KeyNotFoundException(key);
        }
    }
}
