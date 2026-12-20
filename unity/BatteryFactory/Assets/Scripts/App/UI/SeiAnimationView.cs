// SEI 애니메이션 그리기 (docs/design/11_sei_animation.md 11.3).
// SeiPane = 그림 한 칸 (Painter2D + 영역 이름표), SeiAnimationView = 한 칸 또는 추천·지금 두 칸 + 장면 설명,
// SeiOverlay = 공정 카드 버튼으로 여는 따로 보기 창. 크기·개수는 이해를 돕기 위한 과장이다.
using System;
using System.Collections.Generic;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    /// <summary>SEI 그림 한 칸.</summary>
    public sealed class SeiPane : VisualElement
    {
        public SeiParams Params = SeiParams.Reference();
        public float T;
        public SeiFrame Frame { get; private set; }

        static readonly Color Bg = new Color(0.16f, 0.19f, 0.24f);
        static readonly Color CathodeC = new Color(0.27f, 0.29f, 0.36f);
        static readonly Color CathodeGrain = new Color(0.38f, 0.40f, 0.48f);
        static readonly Color ElectrolyteC = new Color(0.22f, 0.34f, 0.50f);
        static readonly Color SepC = new Color(0.88f, 0.88f, 0.92f, 0.85f);
        static readonly Color AnodeC = new Color(0.21f, 0.21f, 0.23f);
        static readonly Color LayerC = new Color(0.45f, 0.45f, 0.50f);
        static readonly Color Gold = new Color(0.85f, 0.68f, 0.30f);
        static readonly Color Al = new Color(0.78f, 0.78f, 0.82f);
        static readonly Color Cu = new Color(0.85f, 0.52f, 0.30f);
        static readonly Color SeiC = new Color(0.98f, 0.66f, 0.22f);
        static readonly Color IonC = new Color(0.35f, 0.92f, 0.52f);
        static readonly Color TrappedC = new Color(0.55f, 0.48f, 0.30f);
        static readonly Color ElectronC = new Color(1f, 0.93f, 0.35f);
        static readonly Color MoleculeC = new Color(0.55f, 0.78f, 1f);
        static readonly Color WireC = new Color(0.70f, 0.72f, 0.78f);
        static readonly Color CrackC = new Color(1f, 0.35f, 0.30f);

        readonly List<(Label label, float x, float y)> tags = new List<(Label, float, float)>();
        readonly Label seiTag;

        public SeiPane()
        {
            AddToClassList("sei-pane");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
            Tag("양극", 0.02f, SeiScene.BodyTop + 0.01f);
            Tag("전해액", SeiScene.CathodeR + 0.02f, SeiScene.BodyTop + 0.01f);
            Tag("분리막", SeiScene.SepL - 0.02f, 0.94f);
            Tag("음극 (흑연)", SeiScene.AnodeL + 0.03f, SeiScene.BodyTop + 0.01f);
            Tag("충전기", 0.45f, 0f);
            seiTag = Tag("SEI", SeiScene.AnodeL - 0.09f, 0.94f);
        }

        Label Tag(string text, float x, float y)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.AddToClassList("sei-tag");
            l.style.position = Position.Absolute;
            l.style.left = Length.Percent(x * 100f);
            l.style.top = Length.Percent(y * 100f);
            Add(l);
            tags.Add((l, x, y));
            return l;
        }

        public void Set(SeiParams p, float t)
        {
            Params = p ?? SeiParams.Reference();
            T = t;
            Frame = SeiScene.Evaluate(t, Params);
            seiTag.style.display = Frame.Thickness > 0.2f ? DisplayStyle.Flex : DisplayStyle.None;
            MarkDirtyRepaint();
        }

        static Vector2 P(Rect r, float x, float y) => new Vector2(r.x + x * r.width, r.y + y * r.height);
        static Vector2 P(Rect r, Vector2 v) => P(r, v.x, v.y);

        static void Box(Painter2D p, Rect r, float x0, float y0, float x1, float y1, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(P(r, x0, y0));
            p.LineTo(P(r, x1, y0));
            p.LineTo(P(r, x1, y1));
            p.LineTo(P(r, x0, y1));
            p.ClosePath();
            p.Fill();
        }

        static void Dot(Painter2D p, Vector2 c, float rad, Color fill)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.Arc(c, rad, 0f, 360f);
            p.Fill();
        }

        static void Ring(Painter2D p, Vector2 c, float rad, Color stroke, float w = 1.2f)
        {
            p.strokeColor = stroke;
            p.lineWidth = w;
            p.BeginPath();
            p.Arc(c, rad, 0f, 360f);
            p.Stroke();
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b, Color c, float w)
        {
            p.strokeColor = c;
            p.lineWidth = w;
            p.BeginPath();
            p.MoveTo(a);
            p.LineTo(b);
            p.Stroke();
        }

        static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width < 20 || r.height < 20 || Frame == null) return;
            var p = ctx.painter2D;
            var f = Frame;
            float unit = Mathf.Min(r.width, r.height * 2f) / 100f;   // 점 크기 기준
            float top = SeiScene.BodyTop;

            Box(p, r, 0, 0, 1, 1, Bg);
            // 양극 + 알루미늄 호일, 전해액, 분리막, 음극 + 구리 호일
            Box(p, r, 0, top, SeiScene.CathodeR, 1, CathodeC);
            Box(p, r, 0, top, 0.015f, 1, Al);
            for (int i = 0; i < 9; i++)
                Dot(p, P(r, 0.05f + (i % 3) * 0.065f, top + 0.13f + (i / 3) * 0.27f), 3.2f * unit, CathodeGrain);
            Box(p, r, SeiScene.CathodeR, top, SeiScene.AnodeL, 1, ElectrolyteC);
            Box(p, r, SeiScene.SepL, top, SeiScene.SepR, 1, SepC);
            for (int i = 0; i < 8; i++)   // 분리막 구멍
                Box(p, r, SeiScene.SepL, top + 0.05f + i * 0.105f, SeiScene.SepR, top + 0.07f + i * 0.105f, ElectrolyteC);

            // 흑연: 층 사이로 들어온 이온 수만큼 금색을 띤다
            int inside = 0;
            foreach (var ion in f.Ions) if (!ion.Flag && ion.Pos.x > SeiScene.AnodeL + 0.02f) inside++;
            float gold = (float)inside / SeiParams.IonCount;
            Box(p, r, SeiScene.AnodeL, top, 1, 1, Color.Lerp(AnodeC, Gold, gold * 0.5f));
            for (int k = 0; k < SeiScene.GraphiteLayers; k++)
            {
                float y = Mathf.Lerp(top + 0.06f, 0.94f, (k + 0.5f) / SeiScene.GraphiteLayers);
                Line(p, P(r, SeiScene.AnodeL + 0.01f, y), P(r, 0.985f, y), LayerC, 2.2f * unit * 0.6f);
            }
            Box(p, r, 0.985f, top, 1, 1, Cu);

            // 바깥 전선 (충전기 → 음극)
            Line(p, P(r, 0.12f, SeiScene.WireY), P(r, 0.86f, SeiScene.WireY), WireC, 1.5f);
            Line(p, P(r, 0.12f, SeiScene.WireY), P(r, 0.12f, top), WireC, 1.5f);
            Line(p, P(r, 0.86f, SeiScene.WireY), P(r, 0.86f, top), WireC, 1.5f);

            // SEI 띠 (칸마다 두께가 다르고, 틈은 빨간 표시)
            float cellH = (1f - top) / SeiScene.BandCells;
            for (int j = 0; j < SeiScene.BandCells; j++)
            {
                float y0 = top + j * cellH, y1 = y0 + cellH;
                if (f.Band[j] > 0f)
                    Box(p, r, SeiScene.BandOuter(f, j), y0, SeiScene.AnodeL, y1, SeiC);
                else if (f.Thickness > 0.2f)
                    Line(p, P(r, SeiScene.AnodeL - 0.012f, (y0 + y1) / 2f), P(r, SeiScene.AnodeL, (y0 + y1) / 2f), CrackC, 2f);
            }

            // 전해액 분자 (두 알 붙은 모양, 깨지는 중이면 벌어짐)
            foreach (var m in f.Molecules)
            {
                if (m.Alpha <= 0.01f) continue;
                var c = P(r, m.Pos);
                float gap = m.Flag ? 2.2f * unit : 0.9f * unit;
                var col = new Color(MoleculeC.r, MoleculeC.g, MoleculeC.b, m.Alpha);
                Dot(p, c + new Vector2(-gap, 0), 1.4f * unit, col);
                Dot(p, c + new Vector2(gap, 0), 1.4f * unit, col);
            }

            // 가스 거품
            foreach (var b in f.Bubbles)
                Ring(p, P(r, b.Pos), 1.8f * unit, new Color(1f, 1f, 1f, 0.75f * b.Alpha), 1.4f);

            // 틈에서 다시 분해
            foreach (var s in f.Sparks)
                Dot(p, P(r, s), 1.3f * unit, CrackC);

            // 리튬 이온 (갇힌 것은 어둡게)
            foreach (var ion in f.Ions)
            {
                var c = P(r, ion.Pos);
                Dot(p, c, 1.5f * unit, ion.Flag ? TrappedC : IonC);
            }

            // 전자 (튕기는 순간은 고리 표시)
            foreach (var e in f.Electrons)
            {
                if (e.Alpha <= 0.01f) continue;
                var c = P(r, e.Pos);
                Dot(p, c, 0.9f * unit, new Color(ElectronC.r, ElectronC.g, ElectronC.b, e.Alpha));
                if (e.Flag) Ring(p, c, 2.2f * unit, new Color(ElectronC.r, ElectronC.g, ElectronC.b, 0.7f));
            }

            // 막 두께 작은 그래프 (4장면부터)
            if (f.Scene >= 4)
            {
                float gx0 = 0.72f, gy0 = 0.62f, gx1 = 0.97f, gy1 = 0.92f;
                Box(p, r, gx0, gy0, gx1, gy1, new Color(0.08f, 0.10f, 0.13f, 0.85f));
                float max = Mathf.Max(1.5f, Params.FinalThickness);
                p.strokeColor = SeiC;
                p.lineWidth = 1.6f;
                p.BeginPath();
                for (int i = 0; i <= 24; i++)
                {
                    float tt = SeiScene.Starts[2] + (SeiScene.Loop - SeiScene.Starts[2]) * i / 24f;
                    var pt = P(r, Mathf.Lerp(gx0 + 0.01f, gx1 - 0.01f, i / 24f), Mathf.Lerp(gy1 - 0.02f, gy0 + 0.02f, SeiScene.Thickness(tt, Params) / max));
                    if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
                }
                p.Stroke();
                float now = Mathf.Clamp01((SeiScene.Wrap(T) - SeiScene.Starts[2]) / (SeiScene.Loop - SeiScene.Starts[2]));
                Dot(p, P(r, Mathf.Lerp(gx0 + 0.01f, gx1 - 0.01f, now), Mathf.Lerp(gy1 - 0.02f, gy0 + 0.02f, f.Thickness / max)), 2.2f, Color.white);
            }
        }
    }

    /// <summary>한 칸(지금 조건) 또는 두 칸(추천 · 지금) + 장면 표시 + 설명.</summary>
    public sealed class SeiAnimationView : VisualElement
    {
        public readonly SeiPane Current = new SeiPane();
        public readonly SeiPane Reference = new SeiPane();
        readonly VisualElement panes, refBox, curBox, steps;
        readonly Label refTitle, curTitle;
        public readonly Label Caption;
        public readonly bool Compact;
        public int Scene { get; private set; } = 1;
        public bool SideBySide { get; private set; }

        public SeiAnimationView(bool compact)
        {
            Compact = compact;
            AddToClassList("sei-view");
            if (compact) AddToClassList("sei-compact");
            steps = new VisualElement();
            steps.AddToClassList("sei-steps");
            for (int i = 0; i < SeiScene.Titles.Length; i++)
            {
                var l = new Label($"{i + 1}. {SeiScene.Titles[i]}");
                l.AddToClassList("sei-step");
                steps.Add(l);
            }
            Add(steps);

            panes = new VisualElement();
            panes.AddToClassList("sei-panes");
            refBox = Column(Reference, out refTitle, "추천 조건");
            curBox = Column(Current, out curTitle, "지금 조건");
            panes.Add(refBox);
            panes.Add(curBox);
            Add(panes);

            Caption = new Label();
            Caption.AddToClassList("sei-caption");
            if (compact) Caption.style.display = DisplayStyle.None;
            Add(Caption);
            SetSideBySide(false);
        }

        static VisualElement Column(SeiPane pane, out Label title, string text)
        {
            var box = new VisualElement();
            box.AddToClassList("sei-col");
            title = new Label(text);
            title.AddToClassList("sei-col-title");
            box.Add(title);
            box.Add(pane);
            return box;
        }

        public void SetSideBySide(bool on)
        {
            SideBySide = on;
            refBox.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            curTitle.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>시간 t(초, 12초 한 바퀴)의 그림으로 바꾼다. refP가 있으면 왼쪽 칸에.</summary>
        public void Set(float t, SeiParams cur, SeiParams refP, string level)
        {
            Current.Set(cur, t);
            if (SideBySide) Reference.Set(refP ?? SeiParams.Reference(cur?.Rate ?? 1f), t);
            Scene = Current.Frame.Scene;
            int i = 0;
            foreach (var s in steps.Children())
            {
                s.EnableInClassList("done", i + 1 < Scene);
                s.EnableInClassList("now", i + 1 == Scene);
                i++;
            }
            Caption.text = SeiScene.Caption(Scene, level);
        }
    }

    /// <summary>
    /// 따로 보기 창 (R-63, R-64): 반복 재생 · 일시정지 · 장면 넘기기 · 추천과 비교 · 값 카드.
    /// 지금 조건과 추천 조건(포메이션 조건만 기본값)을 엔진으로 계산해 그림 변수를 채운다.
    /// </summary>
    public sealed class SeiOverlay : VisualElement
    {
        public readonly SeiAnimationView View = new SeiAnimationView(false);
        public float Time { get; private set; }
        public bool Paused { get; private set; }
        public SeiParams CurrentParams { get; private set; } = SeiParams.Reference();
        public SeiParams ReferenceParams { get; private set; } = SeiParams.Reference();
        public event Action Closed;

        readonly Button pauseBtn, compareBtn;
        readonly VisualElement cards;
        readonly IVisualElementScheduledItem ticker;
        float lastReal;
        int computeId;

        public SeiOverlay()
        {
            AddToClassList("sei-overlay");
            var win = new VisualElement();
            win.AddToClassList("sei-window");
            var head = UiKit.Box("row", "sei-head");
            head.Add(UiKit.Label("보호막(SEI)이 생기는 모습", "panel-title"));
            head.Add(UiKit.Box("spacer"));
            head.Add(UiKit.Button("닫기", Close, "btn-nav"));
            win.Add(head);
            win.Add(View);

            var ctrl = UiKit.Box("row", "sei-ctrl");
            ctrl.Add(UiKit.Button("◀ 장면", () => Jump(-1), "btn-nav"));
            pauseBtn = UiKit.Button("일시정지", TogglePause, "btn-nav");
            ctrl.Add(pauseBtn);
            ctrl.Add(UiKit.Button("장면 ▶", () => Jump(1), "btn-nav"));
            compareBtn = UiKit.Button("추천 조건과 비교", ToggleCompare, "btn-nav");
            if (GameSession.Level == Levels.Beginner) compareBtn.style.display = DisplayStyle.None;
            ctrl.Add(compareBtn);
            win.Add(ctrl);

            cards = UiKit.Box("row", "sei-cards");
            win.Add(cards);
            win.Add(UiKit.Label("크기·개수·속도는 이해를 돕기 위해 과장한 그림이에요. 실제 계산값은 값 카드와 결과 탭에 있어요.", "prod-note"));
            Add(win);

            GameSession.Changed += Recompute;
            GameSession.ValueChanged += Recompute;
            RegisterCallback<DetachFromPanelEvent>(_ => Unsubscribe());
            lastReal = UnityEngine.Time.realtimeSinceStartup;
            ticker = schedule.Execute(Tick).Every(33);
            Recompute();
            Advance(0f);
        }

        void Tick()
        {
            float now = UnityEngine.Time.realtimeSinceStartup;
            float dt = Mathf.Clamp(now - lastReal, 0f, 0.1f);
            lastReal = now;
            Advance(Paused ? 0f : dt);
        }

        /// <summary>시간을 dt초 진행하고 다시 그린다 (테스트에서도 부른다).</summary>
        public void Advance(float dt)
        {
            Time = SeiScene.Wrap(Time + dt);
            View.Set(Time, CurrentParams, ReferenceParams, GameSession.Level);
        }

        public void TogglePause()
        {
            Paused = !Paused;
            pauseBtn.text = Paused ? "▶ 계속" : "일시정지";
        }

        public void ToggleCompare()
        {
            View.SetSideBySide(!View.SideBySide);
            compareBtn.EnableInClassList("selected", View.SideBySide);
            Advance(0f);
        }

        /// <summary>앞뒤 장면의 시작으로.</summary>
        public void Jump(int dir)
        {
            int s = SeiScene.SceneAt(Time) - 1;
            int next = ((s + dir) % 5 + 5) % 5;
            Time = SeiScene.Starts[next] + 0.01f;
            Advance(0f);
        }

        void Unsubscribe()
        {
            GameSession.Changed -= Recompute;
            GameSession.ValueChanged -= Recompute;
        }

        public void Close()
        {
            ticker.Pause();
            Unsubscribe();
            RemoveFromHierarchy();
            Closed?.Invoke();
        }

        /// <summary>추천 조건 = 지금 조건에서 포메이션 조건만 기본값으로.</summary>
        public static SimulateRequest RecommendedRequest(SimulateRequest cur)
        {
            var r = GameSession.Clone(cur);
            r.Conditions.Remove("formation");
            return r;
        }

        /// <summary>지금 조건·추천 조건을 계산해 그림 변수와 값 카드를 채운다 (IT-61).</summary>
        public async void Recompute()
        {
            int id = ++computeId;
            var req = GameSession.Clone(GameSession.Request);
            float rate = VisualParams.Current("formation").Rate;
            try
            {
                var cur = await GameSession.Backend.Simulate(req);
                var rec = await GameSession.Backend.Simulate(RecommendedRequest(req));
                if (id != computeId) return;
                var f = cur.Steps.Find(s => s.StepId == "formation");
                Apply(SeiParams.From(f, rate), SeiParams.From(rec.Steps.Find(s => s.StepId == "formation"), RecommendedRate()), f);
            }
            catch (SimError) { }
        }

        /// <summary>포메이션 조건 기본값일 때의 충전 속도 배율.</summary>
        public static float RecommendedRate()
        {
            var specs = VisualParams.SpecsOf("formation");
            return VisualParams.For("formation",
                n => specs.TryGetValue(n, out var s) ? s.DefaultValue() : null,
                n => specs.TryGetValue(n, out var s) ? s : null).Rate;
        }

        public void Apply(SeiParams cur, SeiParams rec, StepResult formation)
        {
            CurrentParams = cur;
            ReferenceParams = rec;
            cards.Clear();
            if (GameSession.Level != Levels.Beginner && formation != null)
            {
                Card("첫 효율 (ICE)", formation, "ice_pct", "0.#", "%");
                Card("SEI 품질", formation, "sei_quality_idx", "0.00", " (1 = 기준)");
                Card("가스 지표", formation, "gas_idx", "0.00", " (0.5 = 기준)");
            }
            Advance(0f);
        }

        void Card(string label, StepResult r, string key, string fmt, string unit)
        {
            if (!r.Outputs.TryGetValue(key, out var m) || m == null) return;
            var card = UiKit.Box("prod-card");
            card.Add(UiKit.Label(label, "prod-card-label"));
            var row = UiKit.Box("row");
            row.Add(UiKit.Label(m.Value.ToString(fmt) + unit, "prod-card-value"));
            row.Add(UiKit.Badge(m.Confidence));
            card.Add(row);
            cards.Add(card);
        }
    }
}
