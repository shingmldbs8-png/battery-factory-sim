// 결과 대시보드: 방전 곡선(0.2C·1C·2C), 성능 지표, 불량 리스크, 신뢰도 배지, 직전 결과와 비교.
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class ResultDashboard : SidePanel
    {
        public ResultDashboard() : base("result-panel") { }

        /// <summary>[완성품 보기]를 눌렀을 때.</summary>
        public event Action FinishedRequested;

        /// <summary>올라가면 좋은 지표인지 (색 표시용).</summary>
        public static bool HigherIsBetter(string key) =>
            !(key.EndsWith("dcir_mohm") || key.StartsWith("risk.") || key.EndsWith("cell_mass_g"));

        public override void Refresh()
        {
            Root.Clear();
            var r = GameSession.LastResult;
            if (GameSession.RevealPending)
            {
                Root.Add(UiKit.Label("결과", "panel-title"));
                Root.Add(UiKit.Label("셀을 만드는 중이에요. 제작 과정이 끝나고 완성품 화면에서 [결과 보기]를 누르면 열려요.", "muted"));
                return;
            }
            if (r == null)
            {
                Root.Add(UiKit.Label("결과", "panel-title"));
                Root.Add(UiKit.Label("위쪽의 [제작] 버튼을 누르면 지금 설계로 셀을 만들고 결과를 보여줘요.", "muted"));
                return;
            }
            var prev = GameSession.PrevResult;
            bool beginner = GameSession.Level == Levels.Beginner;

            var head = UiKit.Box("result-head");
            head.Add(UiKit.Label("결과", "panel-title"));
            head.Add(UiKit.Label($"계산 {r.ElapsedMs:F0} ms · 내장 엔진(오프라인)", "muted"));
            Root.Add(head);
            Root.Add(UiKit.Button("완성품 보기 (돌리기 · 분해)", () => FinishedRequested?.Invoke(), "btn-finished"));

            // 방전 곡선
            Root.Add(UiKit.Section("방전 곡선"));
            var chart = new CurveChart();
            var series = new List<CurveChart.Series>();
            var curves = r.Performance.Curves.OrderBy(c => c.CRate).ToList();
            if (prev != null)
            {
                foreach (var (c, i) in prev.Performance.Curves.OrderBy(c => c.CRate).Select((c, i) => (c, i)))
                    series.Add(new CurveChart.Series
                    {
                        X = c.X, Y = c.Y, Color = Faded(CurveChart.Palette[i % 3]), Dashed = true, Width = 1.5f,
                        Name = i == 0 ? "직전 결과 (점선)" : null,
                    });
            }
            for (int i = 0; i < curves.Count; i++)
                series.Add(new CurveChart.Series
                {
                    X = curves[i].X, Y = curves[i].Y, Color = CurveChart.Palette[i % 3], Name = $"{curves[i].CRate:0.#}C",
                });
            var first = curves.FirstOrDefault();
            chart.SetData(series, first?.XLabel ?? "용량 (Ah)", first?.YLabel ?? "전압 (V)");
            Root.Add(chart);
            var legendRow = UiKit.Box("legend-row");
            legendRow.Add(chart.Legend);
            if (first != null) legendRow.Add(UiKit.Badge(first.Confidence));
            Root.Add(legendRow);
            if (first != null) Root.Add(UiKit.Label("출처: " + SourceCatalog.Join(first.Sources), "source"));

            // 지표 카드
            Root.Add(UiKit.Section("성능 지표" + (prev != null ? " (직전 대비)" : "")));
            var grid = UiKit.Box("metric-grid");
            foreach (var key in Performance.Keys)
            {
                var m = r.Performance.Get(key);
                if (m == null) continue;
                grid.Add(MetricCard("perf." + key, m, prev?.Performance.Get(key)));
            }
            Root.Add(grid);

            // C-rate 표
            if (!beginner && r.Performance.RateTable.Count > 0)
            {
                Root.Add(UiKit.Section("C-rate별 용량"));
                var table = UiKit.Box("table");
                var hdr = UiKit.Box("tr", "th");
                hdr.Add(UiKit.Label("C-rate", "td"));
                hdr.Add(UiKit.Label("용량 (Ah)", "td"));
                hdr.Add(UiKit.Label("0.2C 대비", "td"));
                hdr.Add(UiKit.Label("신뢰도", "td"));
                table.Add(hdr);
                double baseCap = r.Performance.RateTable[0].CapacityAh.Value;
                foreach (var row in r.Performance.RateTable)
                {
                    var tr = UiKit.Box("tr");
                    tr.Add(UiKit.Label($"{row.CRate:0.##}C", "td"));
                    tr.Add(UiKit.Label(UiText.Num(row.CapacityAh.Value), "td"));
                    tr.Add(UiKit.Label($"{row.CapacityAh.Value / Math.Max(1e-9, baseCap) * 100:F0}%", "td"));
                    var bc = UiKit.Box("td");
                    bc.Add(UiKit.Badge(row.CapacityAh.Confidence));
                    tr.Add(bc);
                    table.Add(tr);
                }
                Root.Add(table);
            }

            // 설계에서 오는 위험만 (장비 조건은 기본값이라 나머지는 변하지 않는다, 21_cell_spec)
            Root.Add(UiKit.Section("설계 위험"));
            foreach (var risk in r.Risks.Where(x => SpecExplain.IsDesignRisk(x.Id)).OrderByDescending(x => x.Score))
                Root.Add(RiskRow(risk, prev?.Risks.FirstOrDefault(x => x.Id == risk.Id)));

            // 설계 값 (중급 이상)
            if (!beginner && r.Design.Count > 0)
            {
                Root.Add(UiKit.Section("셀 설계 값"));
                var grid2 = UiKit.Box("metric-grid");
                foreach (var kv in r.Design)
                    grid2.Add(MetricCard("design." + kv.Key, kv.Value, prev != null && prev.Design.TryGetValue(kv.Key, out var pm) ? pm : null));
                Root.Add(grid2);
            }

            if (r.Warnings.Count > 0)
            {
                Root.Add(UiKit.Section("주의"));
                foreach (var w in r.Warnings) Root.Add(UiKit.Label("· " + w, "warning"));
            }
        }

        static Color Faded(Color c) => new Color(c.r, c.g, c.b, 0.45f);

        static Label DeltaLabel(string key, string dir, string text)
        {
            bool good = (dir == "up") == HigherIsBetter(key);
            return UiKit.Label(text, "delta", good ? "delta-good" : "delta-bad");
        }

        /// <summary>위험 한 줄: 이름, 등급, 막대, 까닭.</summary>
        public static VisualElement RiskRow(Risk risk, Risk prevRisk)
        {
            var row = UiKit.Box("risk-row", "risk-" + risk.Level);
            var top = UiKit.Box("risk-top");
            top.Add(UiKit.Label(risk.Label, "risk-label"));
            top.Add(UiKit.Label(UiText.RiskLevelName(risk.Level), "risk-level"));
            if (prevRisk != null)
            {
                var dir = SimEngine.DirectionOf(prevRisk.Score, risk.Score, "risk." + risk.Id).dir;
                if (dir != "flat") top.Add(DeltaLabel("risk." + risk.Id, dir, UiText.Arrow(dir)));
            }
            top.Add(UiKit.Badge(risk.Confidence));
            row.Add(top);
            var wrap = UiKit.Box("risk-bar-wrap");
            var bar = UiKit.Box("risk-bar");
            bar.style.width = Length.Percent((float)Math.Min(100, risk.Score * 100));
            wrap.Add(bar);
            row.Add(wrap);
            if (!string.IsNullOrEmpty(risk.Cause)) row.Add(UiKit.Label(risk.Cause, "risk-cause"));
            if (GameSession.Level != Levels.Beginner && risk.Sources.Count > 0) row.Add(UiKit.Label("출처: " + SourceCatalog.Join(risk.Sources), "source"));
            return row;
        }

        public static VisualElement MetricCard(string key, Metric m, Metric prev)
        {
            var card = UiKit.Box("metric-card");
            var top = UiKit.Box("metric-top");
            top.Add(UiKit.Label(SimLabels.Metric(key), "metric-label"));
            top.Add(UiKit.Badge(m.Confidence));
            card.Add(top);
            var valRow = UiKit.Box("metric-val-row");
            valRow.Add(UiKit.Label(UiText.NumOf(key, m.Value), "metric-value"));
            valRow.Add(UiKit.Label(UiText.UnitOf(key, m.Unit), "metric-unit"));
            if (prev != null)
            {
                var (dir, _) = SimEngine.DirectionOf(prev.Value, m.Value, key);
                double pct = Math.Abs(prev.Value) > 1e-12 ? (m.Value - prev.Value) / Math.Abs(prev.Value) * 100 : 0;
                valRow.Add(dir == "flat"
                    ? UiKit.Label("→ 같음", "delta")
                    : DeltaLabel(key, dir, $"{UiText.Arrow(dir)} {UiText.Signed(pct, "%")}"));
            }
            card.Add(valRow);
            if (m.Sources != null && m.Sources.Count > 0)
            {
                var src = UiKit.Label("출처: " + SourceCatalog.Join(m.Sources), "source");
                src.tooltip = string.Join("\n", m.Sources.Select(SourceCatalog.Title));
                card.Add(src);
            }
            if (!string.IsNullOrEmpty(m.Note)) card.Add(UiKit.Label(m.Note, "metric-note"));
            if (key == "perf.cycle_life_80") card.Add(UiKit.Label("충전 상한 전압의 효과는 넣지 않은 값", "metric-note"));
            return card;
        }
    }

    /// <summary>비교 화면: 고정한 조건 세트(A)와 현재 조건(B)의 지표 표 + 곡선 겹치기.</summary>
    public sealed class ComparePanel : SidePanel
    {
        public ComparePanel() : base("compare-panel") { }

        public override void Refresh() => Build();

        async void Build()
        {
            Root.Clear();
            Root.Add(UiKit.Label("비교", "panel-title"));
            if (GameSession.RevealPending)
            {
                Root.Add(UiKit.Label("셀을 만드는 중이에요. 제작 과정이 끝나면 비교할 수 있어요.", "muted"));
                return;
            }
            var a = GameSession.PinnedA ?? GameSession.PrevResultRequest;
            var actions = UiKit.Box("row");
            actions.Add(UiKit.Button("지금 설계를 A로 고정", () =>
            {
                GameSession.PinnedA = GameSession.Clone(GameSession.Request);
                GameSession.Save();
                Build();
            }));
            if (GameSession.PinnedA != null)
                actions.Add(UiKit.Button("고정 풀기", () => { GameSession.PinnedA = null; GameSession.Save(); Build(); }));
            Root.Add(actions);
            if (a == null)
            {
                Root.Add(UiKit.Label("A로 고정하거나 [제작]을 두 번 이상 하면, 이전 설계(A)와 지금 설계(B)를 나란히 비교해요.", "muted"));
                return;
            }
            Root.Add(UiKit.Label(GameSession.PinnedA != null ? "A = 고정한 설계 · B = 지금 설계" : "A = 직전에 만든 설계 · B = 지금 설계", "muted"));

            CompareResponse cmp;
            try { cmp = await GameSession.Backend.Compare(a, GameSession.Clone(GameSession.Request)); }
            catch (SimError e)
            {
                Root.Add(UiKit.Label("비교 오류: " + e.Message, "error"));
                return;
            }

            // 곡선 겹치기 (양극재가 다르면 범례에 재료 이름을 붙인다)
            var mc = cmp.ChangedInputs.FirstOrDefault(c => c.Step == "cell" && c.Input == "cathode_material");
            string nameA = mc == null ? "A" : "A " + UiText.CathodeName(mc.A as string);
            string nameB = mc == null ? "B" : "B " + UiText.CathodeName(mc.B as string);
            var chart = new CurveChart();
            var series = new List<CurveChart.Series>();
            var ca = cmp.A.Performance.Curves.OrderBy(c => c.CRate).ToList();
            var cb = cmp.B.Performance.Curves.OrderBy(c => c.CRate).ToList();
            for (int i = 0; i < ca.Count; i++)
                series.Add(new CurveChart.Series { X = ca[i].X, Y = ca[i].Y, Color = CurveChart.Palette[i % 3], Dashed = true, Width = 2f, Name = $"{nameA} {ca[i].CRate:0.#}C" });
            for (int i = 0; i < cb.Count; i++)
                series.Add(new CurveChart.Series { X = cb[i].X, Y = cb[i].Y, Color = CurveChart.Palette[i % 3], Name = $"{nameB} {cb[i].CRate:0.#}C" });
            chart.SetData(series, cb.FirstOrDefault()?.XLabel ?? "용량 (Ah)", cb.FirstOrDefault()?.YLabel ?? "전압 (V)");
            Root.Add(chart);
            Root.Add(chart.Legend);

            // 표
            var table = UiKit.Box("table", "compare-table");
            var hdr = UiKit.Box("tr", "th");
            // 제목 칸도 행과 같은 열 클래스를 써야 열 위치가 맞는다 (첫 칸은 넓은 이름 열)
            hdr.Add(UiKit.Label("지표", "td", "td-name"));
            foreach (var h in new[] { "A", "B", "차이", "%", "신뢰도" }) hdr.Add(UiKit.Label(h, "td"));
            table.Add(hdr);
            foreach (var d in cmp.Diff)
            {
                if (GameSession.Level == Levels.Beginner && d.Metric.StartsWith("design.")) continue;
                if (d.Metric.StartsWith("risk.") && !SpecExplain.IsDesignRisk(d.Metric.Substring(5))) continue;
                var tr = UiKit.Box("tr");
                tr.Add(UiKit.Label(d.Label + (UiText.UnitOf(d.Metric, d.Unit) is { Length: > 0 } unit ? $" ({unit})" : ""), "td", "td-name"));
                tr.Add(UiKit.Label(UiText.NumOf(d.Metric, d.A), "td"));
                tr.Add(UiKit.Label(UiText.NumOf(d.Metric, d.B), "td"));
                var deltaCell = UiKit.Label(d.Direction == "flat" ? "→" : $"{UiText.Arrow(d.Direction)} {UiText.Signed(d.Delta, "", d.Metric)}", "td");
                if (d.Direction != "flat")
                    deltaCell.AddToClassList((d.Direction == "up") == ResultDashboard.HigherIsBetter(d.Metric) ? "delta-good" : "delta-bad");
                tr.Add(deltaCell);
                tr.Add(UiKit.Label(d.DeltaPct.HasValue ? UiText.Signed(d.DeltaPct.Value, "%") : "-", "td"));
                var bc = UiKit.Box("td");
                bc.Add(UiKit.Badge(d.Confidence));
                tr.Add(bc);
                table.Add(tr);
            }
            Root.Add(table);

            var changes = UiText.SpecChanges(a, GameSession.Request);
            if (changes.Count > 0)
            {
                Root.Add(UiKit.Section("바뀐 스펙"));
                foreach (var c in changes) Root.Add(UiKit.Label("· " + c, "muted"));
            }
        }
    }
}
