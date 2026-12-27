// 방전 곡선 그래프 (Painter2D). 여러 계열을 겹쳐 그리고 축 눈금은 Label로 붙인다.
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class CurveChart : VisualElement
    {
        public sealed class Series
        {
            public string Name;
            public IList<double> X;
            public IList<double> Y;
            public Color Color;
            public bool Dashed;
            public float Width = 2.5f;
        }

        public static readonly Color[] Palette =
        {
            new Color(0.16f, 0.47f, 0.85f), new Color(0.93f, 0.55f, 0.13f), new Color(0.85f, 0.22f, 0.30f),
        };

        const float PadLeft = 44f, PadRight = 10f, PadTop = 22f, PadBottom = 24f;

        readonly List<Series> series = new List<Series>();
        readonly VisualElement labels;
        readonly VisualElement legend;
        string xTitle = "", yTitle = "";
        float xMin, xMax = 1, yMin, yMax = 1;

        public IReadOnlyList<Series> Data => series;

        public CurveChart()
        {
            AddToClassList("chart");
            generateVisualContent += Draw;
            labels = new VisualElement { pickingMode = PickingMode.Ignore };
            labels.style.position = Position.Absolute;
            labels.style.left = labels.style.top = labels.style.right = labels.style.bottom = 0;
            Add(labels);
            legend = new VisualElement();
            legend.AddToClassList("chart-legend");
            RegisterCallback<GeometryChangedEvent>(_ => RebuildLabels());
        }

        public VisualElement Legend => legend;

        public void SetData(IEnumerable<Series> data, string xLabel, string yLabel, float? fixedYMin = null)
        {
            series.Clear();
            series.AddRange(data);
            xTitle = xLabel;
            yTitle = yLabel;
            xMin = float.MaxValue; xMax = float.MinValue; yMin = float.MaxValue; yMax = float.MinValue;
            foreach (var s in series)
            {
                for (int i = 0; i < s.X.Count; i++)
                {
                    xMin = Mathf.Min(xMin, (float)s.X[i]); xMax = Mathf.Max(xMax, (float)s.X[i]);
                    yMin = Mathf.Min(yMin, (float)s.Y[i]); yMax = Mathf.Max(yMax, (float)s.Y[i]);
                }
            }
            if (xMin > xMax) { xMin = 0; xMax = 1; yMin = 0; yMax = 1; }
            xMin = 0f;
            xMax = Nice(xMax);
            yMin = fixedYMin ?? Mathf.Floor(yMin * 5f) / 5f;
            yMax = Mathf.Ceil(yMax * 5f) / 5f;
            if (yMax - yMin < 0.2f) yMax = yMin + 0.2f;

            legend.Clear();
            foreach (var s in series)
            {
                if (string.IsNullOrEmpty(s.Name)) continue;
                var item = new VisualElement();
                item.AddToClassList("legend-item");
                var sw = new VisualElement();
                sw.AddToClassList("legend-swatch");
                sw.style.backgroundColor = s.Color;
                if (s.Dashed) sw.AddToClassList("legend-dashed");
                item.Add(sw);
                item.Add(new Label(s.Name));
                legend.Add(item);
            }
            RebuildLabels();
            MarkDirtyRepaint();
        }

        static float Nice(float v)
        {
            if (v <= 0) return 1;
            float mag = Mathf.Pow(10, Mathf.Floor(Mathf.Log10(v)));
            foreach (var m in new[] { 1f, 1.2f, 1.5f, 2f, 2.5f, 3f, 4f, 5f, 6f, 8f, 10f })
                if (v <= m * mag * 1.0001f) return m * mag;
            return 10 * mag;
        }

        Rect Plot => new Rect(PadLeft, PadTop, Mathf.Max(1, contentRect.width - PadLeft - PadRight),
            Mathf.Max(1, contentRect.height - PadTop - PadBottom));

        Vector2 Map(double x, double y)
        {
            var p = Plot;
            float u = (float)((x - xMin) / Mathf.Max(1e-6f, xMax - xMin));
            float v = (float)((y - yMin) / Mathf.Max(1e-6f, yMax - yMin));
            return new Vector2(p.x + u * p.width, p.yMax - Mathf.Clamp01(v) * p.height);
        }

        void RebuildLabels()
        {
            labels.Clear();
            var p = Plot;
            for (int i = 0; i <= 4; i++)
            {
                float y = yMin + (yMax - yMin) * i / 4f;
                var l = new Label(y.ToString("F1", CultureInfo.InvariantCulture));
                l.AddToClassList("axis-label");
                l.style.position = Position.Absolute;
                l.style.left = 0;
                l.style.width = PadLeft - 6;
                l.style.top = Map(xMin, y).y - 8;
                l.style.unityTextAlign = TextAnchor.MiddleRight;
                labels.Add(l);
            }
            for (int i = 0; i <= 4; i++)
            {
                float x = xMin + (xMax - xMin) * i / 4f;
                var l = new Label(x.ToString(xMax >= 10 ? "F0" : "F1", CultureInfo.InvariantCulture));
                l.AddToClassList("axis-label");
                l.style.position = Position.Absolute;
                l.style.left = Map(x, yMin).x - 20;
                l.style.width = 40;
                l.style.top = p.yMax + 2;
                l.style.unityTextAlign = TextAnchor.UpperCenter;
                labels.Add(l);
            }
            var xt = new Label(xTitle);
            xt.AddToClassList("axis-title");
            xt.style.position = Position.Absolute;
            xt.style.right = PadRight + 4;
            xt.style.top = 2;
            labels.Add(xt);
            var yt = new Label(yTitle);
            yt.AddToClassList("axis-title");
            yt.style.position = Position.Absolute;
            yt.style.left = 4;
            yt.style.top = 2;
            labels.Add(yt);
        }

        void Draw(MeshGenerationContext ctx)
        {
            var p = Plot;
            var g = ctx.painter2D;
            // 격자
            g.lineWidth = 1f;
            g.strokeColor = new Color(0.15f, 0.22f, 0.30f, 0.12f);
            for (int i = 0; i <= 4; i++)
            {
                float y = p.y + p.height * i / 4f;
                g.BeginPath(); g.MoveTo(new Vector2(p.x, y)); g.LineTo(new Vector2(p.xMax, y)); g.Stroke();
                float x = p.x + p.width * i / 4f;
                g.BeginPath(); g.MoveTo(new Vector2(x, p.y)); g.LineTo(new Vector2(x, p.yMax)); g.Stroke();
            }
            g.strokeColor = new Color(0.15f, 0.22f, 0.30f, 0.55f);
            g.BeginPath(); g.MoveTo(new Vector2(p.x, p.y)); g.LineTo(new Vector2(p.x, p.yMax)); g.LineTo(new Vector2(p.xMax, p.yMax)); g.Stroke();

            foreach (var s in series)
            {
                if (s.X == null || s.X.Count < 2) continue;
                g.strokeColor = s.Color;
                g.lineWidth = s.Width;
                g.lineJoin = LineJoin.Round;
                if (!s.Dashed)
                {
                    g.BeginPath();
                    g.MoveTo(Map(s.X[0], s.Y[0]));
                    for (int i = 1; i < s.X.Count; i++) g.LineTo(Map(s.X[i], s.Y[i]));
                    g.Stroke();
                }
                else
                {
                    // 점선: 화면 거리 기준으로 6px 그리고 4px 쉼
                    float acc = 0f;
                    bool on = true;
                    var prev = Map(s.X[0], s.Y[0]);
                    g.BeginPath();
                    g.MoveTo(prev);
                    for (int i = 1; i < s.X.Count; i++)
                    {
                        var cur = Map(s.X[i], s.Y[i]);
                        acc += Vector2.Distance(prev, cur);
                        if (on) g.LineTo(cur); else g.MoveTo(cur);
                        if (acc > (on ? 6f : 4f)) { acc = 0f; on = !on; }
                        prev = cur;
                    }
                    g.Stroke();
                }
            }
        }
    }
}
