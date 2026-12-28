// 셀 설계 패널: 전압과 에너지만 정하면 전극 설계를 찾아 예측과 이유를 보여준다 (docs/design/21_cell_spec.md).
// 처음에는 막대와 이유 세 줄만 보이고, 나머지는 제목을 눌러 펼친다 (21.8 간소화).
// 위쪽 조절 부분은 한 번만 만들고, 아래 결과 부분만 값이 바뀔 때마다 다시 그린다 (끄는 중인 막대가 사라지지 않게).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class SpecPanel : SidePanel
    {
        /// <summary>막대 하나: 전압 상한·하한, 에너지밀도, 셀 에너지.</summary>
        sealed class Knob
        {
            public string Id, Unit;
            public double Step;
            public int Digits;
            public Func<DesignResponse, (double min, double max, double value)> Read;
            public Action<CellSpec, double> Write;
            public Slider Slider;
            public Label Value, Low, High;
            public string LowName = "", HighName = "";
        }

        static readonly (string key, string name, Color color)[] Parts =
        {
            ("cathode_coat", "양극", new Color(0.16f, 0.47f, 0.85f)), ("anode_coat", "음극", new Color(0.36f, 0.42f, 0.50f)),
            ("foils", "금속박", new Color(0.93f, 0.55f, 0.13f)), ("separator", "분리막", new Color(0.55f, 0.75f, 0.45f)),
            ("electrolyte", "전해액", new Color(0.45f, 0.75f, 0.85f)), ("case", "외장", new Color(0.72f, 0.75f, 0.78f)),
        };

        readonly VisualElement controls, output, summary;
        readonly List<Knob> knobs = new List<Knob>();
        IVisualElementScheduledItem pending;
        Action waiting;
        Knob active;
        bool updating;

        /// <summary>펼쳐 둔 칸. 값이 바뀌거나 탭을 옮겨도 그대로 둔다.</summary>
        readonly HashSet<string> open = new HashSet<string>();
        static readonly string[] Folds = { "lower", "why", "predict", "design" };

        public SpecPanel() : base("spec-panel")
        {
            controls = UiKit.Box("spec-controls");
            output = UiKit.Box("spec-output");
            summary = UiKit.Box("spec-summary");
            Root.Add(controls);
            Root.Add(output);
        }

        /// <summary>핵심 예측 네 칸과 한계 안내. 막대를 움직이는 동안에도 늘 보인다.</summary>
        public override VisualElement Pinned => summary;

        /// <summary>막대 이름표 (점검용).</summary>
        public IEnumerable<string> KnobIds => knobs.Select(k => k.Id);

        /// <summary>모든 칸을 펼치거나 접는다 (테스트와 점검 도구).</summary>
        public void OpenAll(bool on)
        {
            open.Clear();
            if (on) open.UnionWith(Folds);
            Refresh();
        }

        /// <summary>제목을 누르면 펼쳐지는 칸. 접혀 있으면 내용을 만들지 않는다.</summary>
        void Fold(VisualElement parent, string id, string title, Action<VisualElement> build, Action redraw)
        {
            bool on = open.Contains(id);
            var head = UiKit.Button($"{title}  {(on ? "▲" : "▼")}", () =>
            {
                if (!open.Remove(id)) open.Add(id);
                redraw();
            }, "fold");
            head.name = "fold-" + id;
            head.EnableInClassList("open", on);
            parent.Add(head);
            if (!on) return;
            var body = UiKit.Box("fold-body");
            parent.Add(body);
            build(body);
        }

        public override void Refresh()
        {
            waiting = null;
            pending?.Pause();
            active = null;
            BuildControls();
            Show();
        }

        // ── 조절 ──────────────────────────────────────

        void BuildControls()
        {
            controls.Clear();
            knobs.Clear();
            var spec = GameSession.Spec;
            var head = UiKit.Box("card-nav");
            head.Add(UiKit.Label("셀 설계", "panel-title"));
            head.Add(UiKit.Box("spacer"));
            head.Add(UiKit.Button("처음 값으로", GameSession.ResetSpec, "btn-nav"));
            controls.Add(head);
            var cathodes = Consts.Cathodes.Select(kv => (kv.Key, kv.Value.Label, true)).ToList();
            var pick = UiKit.Segmented(cathodes, spec.CathodeMaterial, GameSession.SetCathodeMaterial);
            pick.name = "spec-cathode";
            controls.Add(pick);
            var lim = Consts.Spec.Voltage[spec.CathodeMaterial];
            AddKnob(controls, new Knob
            {
                Id = "upper_v", Unit = "V", Step = 0.05, Digits = 2, LowName = spec.CathodeMaterial == "lfp" ? "일찍 멈추기" : "오래 쓰기", HighName = "많이 담기",
                Read = d => (lim.UpperMin, lim.UpperMax, d.Spec.UpperV.Value), Write = (s, v) => s.UpperV = v,
            }, "충전 상한 전압");

            AddKnob(controls, new Knob
            {
                Id = "wh_l", Unit = "Wh/L", Step = 1, Digits = 0, LowName = "출력형", HighName = "에너지형",
                Read = d => (d.Ranges.WhL[0], d.Ranges.WhL[1], d.Response.Performance.WhPerL.Value), Write = (s, v) => s.TargetWhL = v,
            }, "에너지밀도");
            if (spec.CellType == "pouch")
                AddKnob(controls, new Knob
                {
                    Id = "wh", Unit = "Wh", Step = 1, Digits = 0, LowName = "작은 셀", HighName = "큰 셀",
                    Read = d => (d.Ranges.Wh[0], d.Ranges.Wh[1], d.Response.Performance.EnergyWh.Value), Write = (s, v) => s.TargetWh = v,
                }, "셀 에너지");
            else
            {
                var box = UiKit.Box("input-row");
                box.Add(UiKit.Label("규격", "input-label"));
                var sizes = VisualParams.SpecsOf(spec.StackingMethod)["can_size"].Choices.ConvertAll(c => (c, c, true));
                var seg = UiKit.Segmented(sizes, GameSession.CanSize, GameSession.SetCanSize);
                seg.name = "spec-size";
                box.Add(seg);
                controls.Add(box);
            }
            Fold(controls, "lower", "방전 하한 전압도 바꾸기", box => AddKnob(box, new Knob
            {
                Id = "lower_v", Unit = "V", Step = 0.1, Digits = 1, LowName = "끝까지 쓰기", HighName = "일찍 멈추기",
                Read = d => (lim.LowerMin, lim.LowerMax, d.Spec.LowerV.Value), Write = (s, v) => s.LowerV = v,
            }, "방전 하한 전압"), Refresh);
        }

        void AddKnob(VisualElement parent, Knob k, string title)
        {
            var row = UiKit.Box("input-row");
            var top = UiKit.Box("input-top");
            top.Add(UiKit.Label(title, "input-label"));
            top.Add(k.Value = UiKit.Label("", "input-value"));
            row.Add(top);
            k.Slider = new Slider(0f, 1f) { name = "knob-" + k.Id };
            k.Slider.AddToClassList("slider");
            k.Slider.RegisterValueChangedCallback(e =>
            {
                e.StopPropagation();
                if (!updating) OnDrag(k, e.newValue);
            });
            // 손을 떼면 다른 막대의 범위까지 맞춘다
            k.Slider.RegisterCallback<PointerCaptureOutEvent>(_ => { active = null; Sync(); });
            row.Add(k.Slider);
            var ends = UiKit.Box("knob-ends");
            ends.Add(k.Low = UiKit.Label("", "rec-text"));
            ends.Add(k.High = UiKit.Label("", "rec-text"));
            row.Add(ends);
            parent.Add(row);
            knobs.Add(k);
        }

        static string Fmt(double v, int digits) => v.ToString("F" + digits, CultureInfo.InvariantCulture);

        void OnDrag(Knob k, float raw)
        {
            active = k;
            double v = Math.Round(Math.Round(raw / k.Step) * k.Step, 4);
            v = Math.Max(k.Slider.lowValue, Math.Min(k.Slider.highValue, v));
            v = Math.Round(v, 4);
            k.Value.text = $"{Fmt(v, k.Digits)} {k.Unit}";
            // 끄는 동안 계산이 밀리지 않게 60 ms마다 마지막 값으로 한 번 (ST-161: 0.2초 안)
            bool idle = waiting == null;
            waiting = () => GameSession.EditSpec(s => k.Write(s, v));
            if (pending == null) pending = Root.schedule.Execute(Flush);
            if (idle) pending.ExecuteLater(60);
        }

        /// <summary>기다리는 변경을 바로 계산해 보여준다.</summary>
        public void Flush()
        {
            if (waiting == null) return;
            var run = waiting;
            waiting = null;
            try { run(); }
            catch (SimError e)
            {
                output.Clear();
                output.Add(UiKit.Label("계산 오류: " + e.Message, "error"));
                return;
            }
            Show();
        }

        /// <summary>막대를 코드로 움직인다 (테스트와 점검 도구).</summary>
        public void Set(string knob, double value)
        {
            var k = knobs.First(x => x.Id == knob);
            OnDrag(k, (float)value);
            Flush();
            active = null;
            Sync();
        }

        /// <summary>막대의 범위와 값을 지금 설계에 맞춘다. 끄는 중인 막대는 건드리지 않는다.</summary>
        void Sync()
        {
            var d = GameSession.Design;
            updating = true;
            foreach (var k in knobs)
            {
                if (k == active) continue;
                var (min, max, value) = k.Read(d);
                k.Slider.lowValue = (float)min;
                k.Slider.highValue = (float)max;
                k.Slider.SetValueWithoutNotify((float)value);
                k.Value.text = $"{Fmt(value, k.Digits)} {k.Unit}";
                k.Low.text = $"{k.LowName} {Fmt(min, k.Digits)}";
                k.High.text = $"{k.HighName} {Fmt(max, k.Digits)}";
            }
            updating = false;
        }

        // ── 결과 ──────────────────────────────────────

        void Show()
        {
            Sync();
            var d = GameSession.Design;
            var b = GameSession.Reference;
            string level = GameSession.Level;
            output.Clear();
            BuildSummary(b, d);
            BuildReasons(b, d);
            void Part(string id, string title, Action<VisualElement> build) => Fold(output, id, title, build, Show);
            bool other = d.Spec.CathodeMaterial != Consts.DefaultCathode;
            var chain = SpecExplain.Chain(b, d);
            if (chain.Count > 0 || other || level == Levels.Advanced)
                Part("why", "이유 자세히", box =>
                {
                    foreach (var r in chain) box.Add(ReasonRow(r, level));
                    if (other) BuildCathodeCompare(box, d.Spec.CathodeMaterial);
                    if (level == Levels.Advanced) BuildFormulas(box, d);
                });
            Part("predict", "성능과 수명 예측", box => BuildPrediction(box, b, d, level));
            Part("design", "전극 설계와 그래프", box =>
            {
                BuildAutoDesign(box, b, d);
                BuildCurve(box, d);
                BuildParts(box, d);
            });
        }

        void BuildSummary(DesignResponse b, DesignResponse d)
        {
            summary.Clear();
            var row = UiKit.Box("sum-row");
            void Cell(string label, double from, double to, int digits, string unit)
            {
                var c = UiKit.Box("sum-cell");
                c.Add(UiKit.Label(label, "sum-label"));
                string x = Fmt(from, digits), y = Fmt(to, digits);
                string arrow = x == y ? "" : to > from ? " ↑" : " ↓";
                c.Add(UiKit.Label($"{y} {unit}{arrow}", "sum-value"));
                row.Add(c);
            }
            Performance p = d.Response.Performance, q = b.Response.Performance;
            Cell("에너지밀도", q.WhPerL.Value, p.WhPerL.Value, 0, "Wh/L");
            Cell("셀 에너지", q.EnergyWh.Value, p.EnergyWh.Value, d.Layers.HasValue ? 0 : 1, "Wh");
            Cell("양극 두께", b.Response.Design["pos_thickness_um"].Value, d.Response.Design["pos_thickness_um"].Value, 0, "µm");
            Cell("양극 공극률", b.Response.Design["pos_porosity"].Value * 100, d.Response.Design["pos_porosity"].Value * 100, 1, "%");
            Cell("2C 유지", q.Retention2CPct.Value, p.Retention2CPct.Value, 0, "%");
            summary.Add(row);
            foreach (var text in SpecExplain.Limits(d)) summary.Add(UiKit.Label(text, "notice", "spec-limit"));
        }

        /// <summary>바뀐 이유를 세 줄까지만. 나머지와 숫자는 "이유 자세히"에 있다.</summary>
        void BuildReasons(DesignResponse b, DesignResponse d)
        {
            var box = UiKit.Box("why-box");
            var chain = SpecExplain.Chain(b, d);
            if (chain.Count == 0) box.Add(UiKit.Label("막대를 움직이면 무엇이 왜 바뀌는지 여기에 나와요.", "muted"));
            foreach (var r in chain.Take(3)) box.Add(UiKit.Label($"{UiText.Arrow(r.Direction)}  {r.Text}", "why-line"));
            output.Add(box);
        }

        static VisualElement ReasonRow(Reason r, string level)
        {
            var row = UiKit.Box("effect-row", "reason-row");
            row.Add(UiKit.Arrow(r.Direction));
            var text = UiKit.Box("effect-text");
            text.Add(UiKit.Label(r.Text, "reason-text"));
            if (level != Levels.Beginner && r.Numbers != null) text.Add(UiKit.Label(r.Numbers, "effect-reason"));
            row.Add(text);
            return row;
        }

        void BuildAutoDesign(VisualElement output, DesignResponse b, DesignResponse d)
        {
            var table = UiKit.Box("table");
            void Row(string label, string key, string unit, int digits, double scale = 1)
            {
                var m = d.Response.Design[key];
                string from = Fmt(b.Response.Design[key].Value * scale, digits), to = Fmt(m.Value * scale, digits);
                AddRow(table, label, from == to ? $"{to} {unit}" : $"{from} → {to} {unit}", m.Confidence);
            }
            Row("양극 두께 (한 면)", "pos_thickness_um", "µm", 1);
            Row("양극 공극률", "pos_porosity", "%", 1, 100);
            Row("음극 두께 (한 면)", "neg_thickness_um", "µm", 1);
            Row("음극 공극률", "neg_porosity", "%", 1, 100);
            if (d.Layers.HasValue)
            {
                Row("양극 장 수", "n_layers", "장", 0);
                Row("셀 두께", "cell_thickness_mm", "mm", 1);
            }
            Row("셀 무게", "cell_mass_g", "g", d.Layers.HasValue ? 0 : 1);
            output.Add(table);
        }

        static void AddRow(VisualElement table, string label, string value, string confidence)
        {
            var tr = UiKit.Box("tr", "spec-tr");
            tr.Add(UiKit.Label(label, "spec-name"));
            tr.Add(UiKit.Label(value, "spec-value"));
            tr.Add(UiKit.Badge(confidence));
            table.Add(tr);
        }

        void BuildPrediction(VisualElement output, DesignResponse b, DesignResponse d, string level)
        {
            var p = d.Response.Performance;
            var q = b.Response.Performance;
            var grid = UiKit.Box("metric-grid");
            var keys = new List<string> { "energy_wh", "capacity_ah", "mean_voltage_v", "wh_per_l", "wh_per_kg", "retention_2c_pct" };
            if (level != Levels.Beginner) keys.Add("dcir_mohm");
            foreach (var key in keys) grid.Add(Card("perf." + key, p.Get(key), q.Get(key)));
            output.Add(grid);
            output.Add(UiKit.Label($"에너지 = 평균 전압 × 용량 = {Fmt(p.MeanVoltageV.Value, 2)} V × {Fmt(p.CapacityAh.Value, 2)} Ah", "spec-equation"));

            output.Add(UiKit.Section("수명 방향"));
            foreach (var r in SpecExplain.Life(b, d)) output.Add(ReasonRow(r, level));
            var note = UiKit.Box("legend-row");
            note.Add(UiKit.Label("충전 상한에 따른 수명은 방향만 알려줘요. 횟수는 예측하지 않아요.", "muted"));
            note.Add(UiKit.Badge("trend"));
            output.Add(note);
            if (level != Levels.Beginner && d.Spec.CathodeMaterial == "nmc811" && d.Spec.UpperV < b.Spec.UpperV)
                output.Add(UiKit.Label("출처: " + SourceCatalog.Join(SpecExplain.LifeSources), "source"));

            output.Add(UiKit.Section("설계 위험"));
            foreach (var id in SpecExplain.DesignRisks)
            {
                var r = d.Response.Risks.FirstOrDefault(x => x.Id == id);
                if (r != null) output.Add(ResultDashboard.RiskRow(r, b.Response.Risks.FirstOrDefault(x => x.Id == id)));
            }
        }

        static VisualElement Card(string key, Metric m, Metric from)
        {
            var card = ResultDashboard.MetricCard(key, m, from);
            if (GameSession.Level != Levels.Advanced) card.Query<Label>(className: "source").ForEach(l => l.RemoveFromHierarchy());
            card.Query<Label>(className: "metric-note").ForEach(l => l.RemoveFromHierarchy());
            return card;
        }

        void BuildCurve(VisualElement output, DesignResponse d)
        {
            output.Add(UiKit.Section("전압 곡선 (0.2C)"));
            var p = d.Response.Performance;
            var w = p.VoltageWindow;
            var used = p.Curves.OrderBy(c => c.CRate).First();
            var blue = CurveChart.Palette[0];
            var series = new List<CurveChart.Series>();
            double shift = w?.StartAh ?? 0.0;
            if (w != null)
                series.Add(new CurveChart.Series { X = w.FullCurve.X, Y = w.FullCurve.Y, Color = new Color(0.62f, 0.67f, 0.73f), Width = 4f, Name = "전압 제한으로 못 쓰는 곳" });
            series.Add(new CurveChart.Series { X = used.X.Select(x => x + shift).ToList(), Y = used.Y, Color = blue, Width = 4f, Name = "쓰는 구간" });
            var chart = new CurveChart { name = "spec-curve" };
            chart.SetData(series, used.XLabel, used.YLabel);
            output.Add(chart);
            var row = UiKit.Box("legend-row");
            row.Add(chart.Legend);
            row.Add(UiKit.Badge(used.Confidence));
            output.Add(row);
        }

        void BuildParts(VisualElement output, DesignResponse d)
        {
            output.Add(UiKit.Section("무게와 부피 구성"));
            output.Add(PartBar("무게", d.Breakdown.MassG, "g"));
            output.Add(PartBar("부피", d.Breakdown.VolumeCm3, "cm³"));
            var legend = UiKit.Box("chart-legend");
            foreach (var (_, name, color) in Parts)
            {
                var item = UiKit.Box("legend-item");
                var sw = UiKit.Box("part-swatch");
                sw.style.backgroundColor = color;
                item.Add(sw);
                item.Add(new Label(name));
                legend.Add(item);
            }
            output.Add(legend);
            var row = UiKit.Box("legend-row");
            row.Add(UiKit.Label("양극과 음극의 몫이 클수록 에너지밀도가 높아요. 부피의 외장에는 빈 공간이 들어 있고, 전해액은 전극 구멍 속에 있어 따로 세지 않아요.", "muted", "grow"));
            row.Add(UiKit.Badge("medium"));
            output.Add(row);
        }

        static VisualElement PartBar(string title, Dictionary<string, double> values, string unit)
        {
            double sum = values.Values.Sum();
            var box = UiKit.Box("part-box");
            box.Add(UiKit.Label($"{title} {UiText.Num(sum)} {unit}", "metric-label"));
            var bar = UiKit.Box("part-bar");
            foreach (var (key, name, color) in Parts)
            {
                if (!values.TryGetValue(key, out var v)) continue;
                float pct = (float)(v / sum * 100);
                var seg = UiKit.Label(pct >= 9f ? $"{pct:F0}%" : "", "part-seg");
                seg.style.width = Length.Percent(pct);
                seg.style.backgroundColor = color;
                seg.style.color = color.grayscale > 0.55f ? new Color(0.10f, 0.13f, 0.17f) : Color.white;
                seg.tooltip = $"{name} {UiText.Num(v)} {unit}";
                bar.Add(seg);
            }
            box.Add(bar);
            return box;
        }

        void BuildFormulas(VisualElement output, DesignResponse d)
        {
            output.Add(UiKit.Section("계산식과 출처"));
            foreach (var (formula, value) in SpecExplain.Formulas(d))
            {
                var row = UiKit.Box("trend-row");
                row.Add(UiKit.Label(formula, "trend-input", "wrap"));
                row.Add(UiKit.Label(value, "effect-reason"));
                output.Add(row);
            }
            output.Add(UiKit.Label("전압 식 출처: " + SourceCatalog.Join(SpecExplain.VoltageSources(d.Spec.CathodeMaterial)), "source"));
        }

        /// <summary>양극재 차이: 두 재료의 기본 설계끼리 비교 (방향표의 이유를 함께).</summary>
        void BuildCathodeCompare(VisualElement output, string cathode)
        {
            output.Add(UiKit.Section($"{UiText.CathodeName(Consts.DefaultCathode)}과 다른 점 (기본 설계끼리)"));
            var a = GameSession.ReferenceFor(Consts.DefaultCathode).Response.Performance;
            var b = GameSession.ReferenceFor(cathode).Response.Performance;
            foreach (var t in Consts.Cathode(cathode).SwitchTrends)
            {
                string key = t.Metric.Replace("perf.", "");
                Metric x = a.Get(key), y = b.Get(key);
                if (x == null || y == null) continue;
                var row = UiKit.Box("effect-row");
                row.Add(UiKit.Arrow(SimEngine.DirectionOf(x.Value, y.Value, t.Metric).dir));
                var text = UiKit.Box("effect-text");
                var title = UiKit.Box("effect-title");
                title.Add(UiKit.Label(SimLabels.Metric(t.Metric), "effect-label"));
                if (GameSession.Level != Levels.Beginner) title.Add(UiKit.Label($"{UiText.Num(x.Value)} → {UiText.Num(y.Value)} {y.Unit}", "effect-values"));
                title.Add(UiKit.Badge(y.Confidence));
                text.Add(title);
                text.Add(UiKit.Label(t.Reason, "effect-reason"));
                row.Add(text);
                output.Add(row);
            }
        }
    }
}
