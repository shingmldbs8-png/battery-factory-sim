// 공정 상세 보기의 "단면 확대" 그림 (Painter2D). 조건·리스크에 따라 모양이 달라진다.
// 크기·개수는 이해를 돕기 위한 과장 표현이다 (실제 값은 값 카드에).
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class CrossSectionView : VisualElement
    {
        public string Kind = "coating";
        public VisualParams Params = new VisualParams();
        /// <summary>세부 단계 진행률 (0 ~ 1). 그림이 이 값에 맞춰 움직인다.</summary>
        public float T;
        public string StageTag;

        static readonly Color Bg = new Color(0.20f, 0.23f, 0.28f);
        static readonly Color Foil = new Color(0.78f, 0.78f, 0.82f);
        static readonly Color Cu = new Color(0.85f, 0.52f, 0.30f);
        static readonly Color Particle = new Color(0.30f, 0.32f, 0.36f);
        static readonly Color ParticleEdge = new Color(0.55f, 0.58f, 0.62f);
        static readonly Color Liquid = new Color(0.35f, 0.65f, 1f, 0.75f);
        static readonly Color Warn = new Color(1f, 0.78f, 0.25f);
        static readonly Color Sep = new Color(0.92f, 0.92f, 0.95f);

        /// <summary>포메이션 트레이 장착·첫 충전에서 쓰는 SEI 애니메이션 (11_sei_animation).</summary>
        readonly SeiAnimationView sei = new SeiAnimationView(true);

        /// <summary>지금 SEI 애니메이션을 보여주는지.</summary>
        public bool SeiActive { get; private set; }
        public int SeiSceneNo => sei.Scene;
        /// <summary>장면 번호 · 이름 · 설명 (HUD 설명 줄에 쓴다).</summary>
        public string SeiCaption => $"{sei.Scene}. {SeiScene.Titles[sei.Scene - 1]} — {sei.Caption.text}";

        public CrossSectionView()
        {
            AddToClassList("cross-view");
            generateVisualContent += Draw;
            sei.style.position = Position.Absolute;
            sei.style.left = 0; sei.style.top = 0; sei.style.right = 0; sei.style.bottom = 0;
            sei.style.display = DisplayStyle.None;
            Add(sei);
        }

        /// <summary>제작 단계 진행률 → SEI 한 바퀴 시간: 장착 = 1장면, 첫 충전 = 2장면~5장면.</summary>
        public static float SeiTime(string stage, float t) =>
            stage == "load" ? Mathf.Clamp01(t) * SeiScene.Starts[1]
            : SeiScene.Starts[1] + Mathf.Clamp01(t) * (SeiScene.Loop - SeiScene.Starts[1] - 0.01f);

        public void Set(string kind, VisualParams p, float t, string stage)
        {
            Kind = kind;
            Params = p ?? new VisualParams();
            T = t;
            StageTag = stage;
            SeiActive = kind == "sei" && (stage == "load" || stage == "charge");
            sei.style.display = SeiActive ? DisplayStyle.Flex : DisplayStyle.None;
            if (SeiActive) sei.Set(SeiTime(stage, t), Params.Sei ?? SeiParams.Reference(Params.Rate), null, GameSession.Level);
            MarkDirtyRepaint();
        }

        // 같은 그림이 매 프레임 흔들리지 않도록 고정 씨앗 난수
        static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.5453f, 1f);

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width < 10 || r.height < 10) return;
            var p = ctx.painter2D;
            Fill(p, r, Bg);
            switch (Kind)
            {
                case "mixing": DrawMixing(p, r); break;
                case "coating": DrawCoating(p, r); break;
                case "press": DrawPress(p, r); break;
                case "notch": DrawNotch(p, r); break;
                case "stack": DrawStack(p, r); break;
                case "weld": DrawWeld(p, r); break;
                case "seal": DrawSeal(p, r); break;
                case "wetting": DrawWetting(p, r); break;
                case "sei": if (!SeiActive) DrawSei(p, r); break;
                case "gas": DrawGas(p, r); break;
            }
        }

        static void Fill(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax));
            p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath();
            p.Fill();
        }

        static void Circle(Painter2D p, Vector2 c, float rad, Color fill, Color? edge = null)
        {
            p.fillColor = fill;
            p.BeginPath();
            p.Arc(c, rad, 0f, 360f);
            p.Fill();
            if (edge.HasValue)
            {
                p.strokeColor = edge.Value;
                p.lineWidth = 1f;
                p.Stroke();
            }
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

        // 믹싱: 처음엔 뭉친 가루 → 시간이 지나며 고르게 퍼짐. 뭉침 리스크가 크면 덩어리가 남음
        void DrawMixing(Painter2D p, Rect r)
        {
            float spread = StageTag == "feed" ? 0.1f : StageTag == "solvent" ? 0.25f : StageTag == "stir" ? 0.3f + 0.6f * T : 0.95f;
            bool agglomerate = Params.ShowDefect && Params.RiskId == "agglomeration";
            int count = 70;
            var center = r.center;
            float solvent = StageTag == "feed" ? 0f : 1f;
            if (solvent > 0) Fill(p, new Rect(r.x + 6, r.y + 6, r.width - 12, r.height - 12), new Color(0.2f, 0.25f, 0.32f, 0.6f + 0.3f * Params.Thickness));
            for (int i = 0; i < count; i++)
            {
                var home = new Vector2(r.x + 12 + Hash(i) * (r.width - 24), r.y + 12 + Hash(i + 99) * (r.height - 24));
                var clump = center + new Vector2((Hash(i + 7) - 0.5f) * 40f, (Hash(i + 13) - 0.5f) * 30f);
                float s = agglomerate && i % 3 == 0 ? Mathf.Min(spread, 0.25f) : spread;
                var pos = Vector2.Lerp(clump, home, s);
                Circle(p, pos, i % 5 == 0 ? 2.5f : 4f, i % 5 == 0 ? new Color(0.1f, 0.1f, 0.1f) : Particle, ParticleEdge);
            }
            if (StageTag == "degas")
                for (int i = 0; i < 6; i++)
                {
                    float y = Mathf.Lerp(r.yMax - 10, r.yMin + 10, Mathf.Repeat(T + Hash(i), 1f));
                    Circle(p, new Vector2(r.x + 20 + Hash(i + 3) * (r.width - 40), y), 3f, new Color(1, 1, 1, 0.5f));
                }
        }

        // 코팅: 호일 위 코팅층 두께 = 목표 로딩. 건조 중엔 용매(파랑)가 줄어듦. 갈라짐 리스크면 균열
        void DrawCoating(Painter2D p, Rect r)
        {
            float foilY = r.yMax - 22;
            Fill(p, new Rect(r.x, foilY, r.width, 3), Foil);
            float thick = Mathf.Lerp(14f, r.height - 44f, Params.Thickness);
            float width = StageTag == "unwind" ? 0f : StageTag == "die" ? r.width * T : r.width;
            var layer = new Rect(r.x, foilY - thick, width, thick);
            Fill(p, layer, new Color(0.16f, 0.16f, 0.18f));
            float wet = StageTag == "dry" ? 1f - T : StageTag == "die" || StageTag == "unwind" ? 1f : 0f;
            if (wet > 0) Fill(p, new Rect(layer.x, layer.y, layer.width, layer.height * wet * 0.5f), new Color(0.35f, 0.6f, 1f, 0.35f));
            if (StageTag == "dry" && Params.Heat > 0.6f)
                // 바인더 이동: 뜨거우면 바인더(노랑 점)가 위로 몰림
                for (int i = 0; i < 18; i++)
                    Circle(p, new Vector2(r.x + 10 + Hash(i) * (r.width - 20), layer.y + 4 + Hash(i + 5) * 8 * (1 - T)), 2f, Warn);
            if (Params.ShowDefect && (Params.RiskId == "coating_crack" || Params.RiskId == "binder_migration") && StageTag != "unwind" && StageTag != "die")
                for (int i = 0; i < 4; i++)
                {
                    float x = r.x + (i + 0.5f) * r.width / 4f;
                    Line(p, new Vector2(x, layer.y), new Vector2(x + 6, layer.y + thick * 0.5f), Warn, 2f);
                    Line(p, new Vector2(x + 6, layer.y + thick * 0.5f), new Vector2(x - 2, layer.y + thick * 0.8f), Warn, 2f);
                }
            if (StageTag == "gauge")
            {
                float x = r.x + T * r.width;
                Line(p, new Vector2(x, r.yMin + 4), new Vector2(x, layer.y), new Color(0.3f, 0.9f, 0.4f), 2f);
            }
        }

        // 롤 압착: 입자 사이 빈틈이 줄어듦. 세게 누를수록(간격 작을수록) 더 빽빽
        void DrawPress(Painter2D p, Rect r)
        {
            float pressed = StageTag == "press" ? T : StageTag == "feed" ? 0f : 1f;
            float squeeze = Mathf.Lerp(1f, Mathf.Lerp(0.55f, 0.85f, Params.Gap), pressed);
            float foilY = r.yMax - 18;
            Fill(p, new Rect(r.x, foilY, r.width, 3), Foil);
            int cols = 12, rows = 5;
            float cw = (r.width - 20) / cols;
            float rh = (r.height - 50) / rows * squeeze;
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var c = new Vector2(r.x + 10 + cw * (x + 0.5f + (y % 2) * 0.5f) - (y % 2) * cw * 0.25f, foilY - rh * (y + 0.5f));
                bool crack = Params.ShowDefect && Params.RiskId == "particle_crack" && (x + y) % 4 == 0 && pressed > 0.8f;
                Circle(p, c, Mathf.Min(cw, rh) * 0.48f + 2f * pressed, crack ? Warn : Particle, ParticleEdge);
            }
            // 롤 표시
            float top = foilY - rh * rows - 6;
            Fill(p, new Rect(r.x, top - 8, r.width, 8), new Color(0.62f, 0.66f, 0.70f));
        }

        // 노칭·슬리팅: 잘린 가장자리. 버·분진 리스크면 톱니처럼 거침
        void DrawNotch(Painter2D p, Rect r)
        {
            float cut = StageTag == "feed" ? 0f : StageTag == "notch" || StageTag == "slit" ? T : 1f;
            var sheet = new Rect(r.x + 20, r.y + 20, r.width - 40, r.height - 40);
            Fill(p, sheet, new Color(0.2f, 0.2f, 0.22f));
            // 탭(코팅 없는 호일 부분)
            Fill(p, new Rect(sheet.x + sheet.width * 0.15f, sheet.y - 14, sheet.width * 0.2f, 14), Foil);
            float edgeX = sheet.xMax;
            bool rough = Params.ShowDefect && (Params.RiskId == "burr" || Params.RiskId == "dust") || Params.Wear > 0.6f;
            int teeth = 14;
            p.strokeColor = rough ? Warn : new Color(0.85f, 0.85f, 0.9f);
            p.lineWidth = 2f;
            p.BeginPath();
            for (int i = 0; i <= teeth * cut; i++)
            {
                float y = sheet.y + sheet.height * i / teeth;
                float x = edgeX + (rough && i % 2 == 1 ? 6f : 0f);
                if (i == 0) p.MoveTo(new Vector2(x, y)); else p.LineTo(new Vector2(x, y));
            }
            p.Stroke();
            if (!Params.Laser && StageTag == "notch")
                Fill(p, new Rect(edgeX - 10, sheet.y - 10 + 20 * Mathf.Abs(Mathf.Sin(T * 12f)), 30, 10), new Color(0.62f, 0.66f, 0.70f));
            if (Params.Laser && StageTag == "notch")
                Line(p, new Vector2(edgeX, r.yMin), new Vector2(edgeX, sheet.y + sheet.height * cut), new Color(1f, 0.3f, 0.25f), 3f);
        }

        // 적층: 양극(회색)·분리막(흰색)·음극(구리) 순서. 정렬 공차만큼 음극이 어긋나 보임 (과장)
        void DrawStack(Painter2D p, Rect r)
        {
            int layers = Mathf.Max(2, Params.Layers);
            int shown = StageTag == "stack" || StageTag == "fold" ? Mathf.Max(1, Mathf.RoundToInt(layers * T)) : layers;
            float h = Mathf.Min(12f, (r.height - 30) / (layers * 1.6f));
            float w = r.width * 0.6f;
            float x0 = r.center.x - w * 0.5f;
            float y = r.yMax - 12;
            for (int i = 0; i < shown; i++)
            {
                bool cathode = i % 2 == 0;
                float off = cathode ? 0f : (i % 4 == 1 ? 1f : -1f) * Params.Misalign * 26f;
                float ew = cathode ? w * 0.92f : w; // 음극이 양극보다 조금 큼 (오버행)
                float ex = x0 + (w - ew) * 0.5f + off;
                Fill(p, new Rect(ex, y - h, ew, h), cathode ? Foil : Cu);
                y -= h;
                // 분리막 (AZS는 Z자로 꺾여 이어짐)
                Fill(p, new Rect(x0 - 8, y - h * 0.35f, w + 16, h * 0.35f), Sep);
                if (Kind == "stack" && StageTag != null && Params.Gap < 0.3f && i % 3 == 1)
                    Line(p, new Vector2(x0 - 8, y - h * 0.2f), new Vector2(x0 + 20, y - h * 0.6f), Warn, 1.5f);
                y -= h * 0.35f;
            }
            if (Params.ShowDefect && (Params.RiskId == "misalignment" || Params.RiskId == "short_circuit"))
                Line(p, new Vector2(x0 + w + 4, r.yMax - 12), new Vector2(x0 + w + 4, y), Warn, 3f);
        }

        // 실링: 파우치 두 장이 실링 바에 눌려 붙음. 온도가 낮으면 틈(누액 위험)
        void DrawSeal(Painter2D p, Rect r)
        {
            float close = StageTag == "seal" || StageTag == "reseal" || StageTag == "close" ? T : StageTag == "trim" || StageTag == "edge" || StageTag == "exit" || StageTag == "open" ? 1f : StageTag == "form" ? 0f : 0.3f;
            float mid = r.center.y;
            float gap = Mathf.Lerp(30f, 2f, close);
            Fill(p, new Rect(r.x + 20, mid - gap - 6, r.width - 40, 6), new Color(0.75f, 0.72f, 0.62f));
            Fill(p, new Rect(r.x + 20, mid + gap, r.width - 40, 6), new Color(0.75f, 0.72f, 0.62f));
            var bar = FactoryLine.HeatColor(Params.Heat);
            Fill(p, new Rect(r.x + 30, mid - gap - 26, r.width * 0.3f, 18), bar);
            Fill(p, new Rect(r.x + 30, mid + gap + 8, r.width * 0.3f, 18), bar);
            if (Params.ShowDefect && Params.RiskId == "leak" && close > 0.9f)
                for (int i = 0; i < 3; i++)
                    Circle(p, new Vector2(r.x + 40 + i * 14, mid + 2), 3f, Liquid);
            if (StageTag == "insert")
                Fill(p, new Rect(Mathf.Lerp(r.xMax, r.x + 50, T), mid - 8, 80, 16), new Color(0.25f, 0.25f, 0.28f));
        }

        // 탭 용접: 겹친 호일이 모이고, 붙은 면적만큼 주황 용접부가 생김
        void DrawWeld(Painter2D p, Rect r)
        {
            bool lead = StageTag == "lead";
            float gather = lead ? 1f : T, join = lead ? Mathf.Clamp01((T - 0.4f) / 0.45f) : 0f;
            const int foils = 6;
            float mid = r.center.y + 10f, gap = Mathf.Lerp(16f, 6f, gather);
            for (int i = 0; i < foils; i++)
                Fill(p, new Rect(r.x + 14, mid + (i - foils * 0.5f) * gap, r.width - 28, 4), Cu);
            if (!lead) return;
            float top = mid - foils * 0.5f * gap;
            Fill(p, new Rect(r.x + r.width * 0.3f, top - 12, r.width * 0.7f - 14, 9), Foil);
            float press = Mathf.Sin(Mathf.PI * Mathf.Clamp01((T - 0.25f) / 0.7f));
            Fill(p, new Rect(r.center.x - 34, top - 56 + 18 * press, 68, 24), FactoryLine.HeatColor(Params.Heat));
            // 에너지가 낮으면 좁게, 높으면 넓게 붙는다 (지나치면 노란 손상)
            float wide = Mathf.Lerp(14f, 80f, Params.Heat) * join;
            if (wide > 1f) Fill(p, new Rect(r.center.x - wide * 0.5f, top - 6, wide, foils * gap), Params.ShowDefect && Params.RiskId == "weld_damage" ? Warn : new Color(0.95f, 0.55f, 0.25f, 0.8f));
        }

        // 함침·진공: 전극 구멍(흰 원) 안으로 전해액(파랑)이 차오름
        void DrawWetting(Painter2D p, Rect r)
        {
            float fill = StageTag == "wet" ? T * (0.6f + 0.4f * Params.Fill) : StageTag == "inject" ? 0.15f * T : 0f;
            if (StageTag == "dry") fill = 0f;
            int cols = 10, rows = 4;
            float cw = (r.width - 20) / cols, rh = (r.height - 20) / rows;
            for (int y = 0; y < rows; y++)
            for (int x = 0; x < cols; x++)
            {
                var c = new Vector2(r.x + 10 + cw * (x + 0.5f), r.y + 10 + rh * (y + 0.5f));
                Circle(p, c, Mathf.Min(cw, rh) * 0.45f, Particle, ParticleEdge);
                // 왼쪽부터 스며듦
                float local = Mathf.Clamp01(fill * 1.6f - (float)x / cols * 0.6f);
                if (local > 0) Circle(p, c + new Vector2(cw * 0.5f, rh * 0.5f), Mathf.Min(cw, rh) * 0.2f * local, Liquid);
            }
            if (StageTag == "dry" || StageTag == "vacuum")
                for (int i = 0; i < 8; i++)
                {
                    float yy = Mathf.Lerp(r.yMax, r.yMin, Mathf.Repeat(T * 1.5f + Hash(i), 1f));
                    Circle(p, new Vector2(r.x + 10 + Hash(i + 4) * (r.width - 20), yy), 2.5f, new Color(1, 1, 1, 0.6f));
                }
        }

        // 포메이션: 음극 입자 표면에 보호막(SEI)이 자라고, 그만큼 리튬이 쓰임
        void DrawSei(Painter2D p, Rect r)
        {
            float grow = StageTag == "charge" ? T : StageTag == "recharge" ? 1f : StageTag == "load" ? 0f : 1f;
            int n = 6;
            float rad = Mathf.Min(r.width / (n * 2.6f), r.height * 0.3f);
            for (int i = 0; i < n; i++)
            {
                var c = new Vector2(r.x + r.width * (i + 0.5f) / n, r.center.y);
                Circle(p, c, rad + 5f * grow, new Color(0.95f, 0.75f, 0.3f, 0.6f));
                Circle(p, c, rad, new Color(0.25f, 0.25f, 0.28f), ParticleEdge);
            }
            // 리튬 이온 이동 (충전: 오른쪽 → 왼쪽)
            for (int i = 0; i < 10; i++)
            {
                float x = StageTag == "discharge" ? Mathf.Lerp(r.x, r.xMax, Mathf.Repeat(T * 2f + Hash(i), 1f))
                    : Mathf.Lerp(r.xMax, r.x, Mathf.Repeat(T * 2f * Params.Rate + Hash(i), 1f));
                Circle(p, new Vector2(x, r.y + 14 + Hash(i + 2) * 16), 2.5f, new Color(0.4f, 0.9f, 0.5f));
            }
            if (Params.ShowDefect && Params.RiskId == "gas")
                for (int i = 0; i < 5; i++) Circle(p, new Vector2(r.x + 20 + i * 30, r.yMax - 14), 5f, new Color(1, 1, 1, 0.5f));
        }

        // 에이징·디개싱: 가스 방울이 주머니로 모였다가 빠짐
        void DrawGas(Painter2D p, Rect r)
        {
            var pocket = new Rect(r.xMax - r.width * 0.3f, r.y + 10, r.width * 0.3f - 10, r.height - 20);
            var cell = new Rect(r.x + 10, r.y + 10, r.width * 0.65f, r.height - 20);
            Fill(p, cell, new Color(0.75f, 0.72f, 0.62f));
            Fill(p, pocket, new Color(0.65f, 0.62f, 0.55f));
            float collected = StageTag == "shelve" ? 0.3f : StageTag == "hot" ? 0.3f + 0.7f * T : 1f;
            float vented = StageTag == "degas" ? T : StageTag == "reseal" || StageTag == "open" ? 1f : 0f;
            int bubbles = Params.ShowDefect ? 14 : 8;
            for (int i = 0; i < bubbles; i++)
            {
                var start = new Vector2(cell.x + Hash(i) * cell.width, cell.y + Hash(i + 9) * cell.height);
                var end = new Vector2(pocket.x + Hash(i + 2) * pocket.width, pocket.y + Hash(i + 5) * pocket.height);
                var pos = Vector2.Lerp(start, end, collected);
                if (vented > Hash(i + 11)) continue;
                Circle(p, pos, 4f, new Color(1, 1, 1, 0.7f));
            }
        }
    }
}
