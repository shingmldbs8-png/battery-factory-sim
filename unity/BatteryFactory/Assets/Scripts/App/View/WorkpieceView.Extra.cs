// 작업물 무대 — 22공정에서 새로 보이는 장면 (docs/design/10_process_map.md 10.4).
// 폴딩, 진공 실링, 전압 그래프, 트리밍·접기, 그레이딩, 품질검사, 전 → 후 그림.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // ── 폴딩: 긴 분리막 띠 위의 단위 셀을 말아 접는다 ─────

        const int MaxFoldUnits = 5;
        Transform[] fdUnit;
        P[][] fdLayer, fdTab;
        P fdStrip, fdRoll, fdMark;
        readonly List<int> foldOrder = new List<int>(MaxFoldUnits);

        static int FoldUnits(WorkpieceSpec w) => Mathf.Clamp(w.ShownCathodes, 2, MaxFoldUnits);
        static float FoldPitch(WorkpieceSpec w) => w.SheetW * SheetScale + 0.16f;

        void BuildFold(Transform g)
        {
            BuildFoldFrame(g);
            fdUnit = new Transform[MaxFoldUnits];
            fdLayer = new P[MaxFoldUnits][];
            fdTab = new P[MaxFoldUnits][];
            for (int i = 0; i < MaxFoldUnits; i++)
            {
                var u = new GameObject("단위 셀 " + i).transform;
                u.SetParent(g, false);
                fdUnit[i] = u;
                fdLayer[i] = Many(4, () => Box(u, Separator));
                fdTab[i] = Many(2, () => FoilPlate(u));
                foreach (var layer in fdLayer[i]) layer.T.name = "unitLayer";
            }
            fdStrip = Box(g, PzFilm);
            fdRoll = Cyl(g, PzFilm);
            fdMark = Box(g, Warn);
        }

        void DrawFold(WorkpieceState s, WorkpieceSpec w, string tag)
        {
            const float baseY = 0.07f;
            int n = FoldUnits(w);
            float lay = s[Ce.Lay], fold = s[Ce.Stack];
            float sw = w.SheetW * SheetScale, sh = SheetLen(w), oh = Mathf.Max(0.02f, w.OverhangMm * 0.03f), pitch = FoldPitch(w);
            float uH = (w.ShownCathodes * 0.136f + 0.05f) / n;   // 다 접으면 적층 장면과 같은 두께
            float X(int i) => (i - (n - 1)) * pitch;

            // k번 접은 뒤의 순서: 접을 때마다 묶음이 뒤집혀 다음 단위 셀 위에 올라간다
            float f = fold * (n - 1);
            int k = Mathf.Min(n - 1, Mathf.FloorToInt(f + 1e-4f));
            float q = k >= n - 1 ? 0f : Ease(f - k);
            var pile = foldOrder;
            pile.Clear();
            pile.Add(0);
            Vector3 load = Vector3.zero;
            bool laying = false;
            for (int i = 1; i <= k; i++)
            {
                pile.Reverse();
                pile.Insert(0, i);
            }
            float pileH = pile.Count * uH;
            var hinge = new Vector3((X(k) + X(Mathf.Min(n - 1, k + 1))) * 0.5f, baseY + (uH + pileH) * 0.5f, 0);
            var turn = Quaternion.Euler(0, 0, -180f * q);

            string bad = w.Defect(w.Method);
            for (int i = 0; i < MaxFoldUnits; i++)
            {
                bool on = i < n;
                fdUnit[i].gameObject.SetActive(on);
                if (!on) continue;
                int at = pile.IndexOf(i);
                float off = (Hash(i + 60) - 0.5f) * 2f * Mathf.Min(0.16f, w.TolMm * 0.13f);   // 정렬 공차 (과장)
                var pos = new Vector3(X(at >= 0 ? k : i) + off, baseY + uH * ((at >= 0 ? at : 0) + 0.5f), 0);
                var rot = Quaternion.identity;
                if (at >= 0 && q > 0f)
                {
                    pos = hinge + turn * (pos - hinge);
                    rot = turn;
                }
                // 띠에 올리기: 마지막 단위 셀은 라미네이션에서 이미 놓여 있다
                float drop = i == n - 1 ? 1f : Phase(lay, 0.15f + 0.8f * i / (n - 1), 0.15f + 0.8f * (i + 1) / (n - 1));
                pos += Vector3.up * (1.5f * (1f - Ease(drop)));
                if (drop>0 && drop<1)
                {
                    laying = true;
                    load = pos+Vector3.up*(uH*.4375f);
                }
                fdUnit[i].localPosition = pos;
                fdUnit[i].localRotation = rot;
                float h = uH * 0.25f;
                for (int j = 0; j < 4; j++)
                {
                    bool sep = j == 1 || j == 3, cat = j == 2;
                    float grow = cat ? 0f : sep ? oh * 4f : oh * 2f;
                    fdLayer[i][j].Put(new Vector3(0, (j - 1.5f) * h, 0), If(drop > 0f, new Vector3(sw + grow, h * (sep ? 0.5f : 0.95f), sh + grow)))
                        .Paint(sep ? PzFilm : FoilLook.Dry(cat), sep ? 0.1f : 0.4f);
                }
                for (int j = 0; j < 2; j++)
                    fdTab[i][j].Put(new Vector3(0, 0, TabSide(j == 0) * (sh * 0.5f + 0.13f)), If(drop > 0f, new Vector3(sw * TabWidth, FoilLook.Stack(h * .95f), 0.26f))).Paint(FoilLook.Metal(j==0),.82f,1);
            }

            // 분리막 띠: 왼쪽으로 펼쳐지고, 접힐수록 짧아진다
            float right = X(n - 1) + sw * 0.5f + 0.06f;
            float left = Mathf.Lerp(right - 0.2f, X(0) - sw * 0.5f - 0.1f, Phase(lay, 0f, 0.25f));
            if (fold > 0f) left = hinge.x - (q > 0f ? 0.02f : sw * 0.5f + 0.1f);
            fdStrip.Span(left, right, baseY - 0.016f, 0.014f, 0, sh + oh * 6f).Paint(PzFilm, 0.1f);
            float payX = tag=="lay" && lay<.3f ? left : X(0)-sw*.5f-.51f;
            DrawBelt(X(0),sw,sh,oh,payX,tag=="lay" ? left : payX,hinge,turn,load,laying,uH,tag=="fold" && k<n-1);

            bool shifted = (bad == "misalignment" || bad == "short_circuit" || bad == "lithium_plating") && fold > 0.6f;
            fdMark.Put(new Vector3(X(k) + sw * 0.5f + 0.2f, baseY + pileH * 0.5f, -sh * 0.5f), If(shifted, new Vector3(0.03f, pileH, 0.03f)));
            if (shifted) Labels.Add(("층이 어긋남", new Vector3(X(k) + sw * 0.5f + 0.2f, baseY + pileH + 0.05f, -sh * 0.5f)));
            if (tag == "lay")
            {
                Labels.Add(("긴 분리막 띠", new Vector3(X(0), baseY, sh * 0.5f + 0.1f)));
                if (lay > 0.4f) Labels.Add(("단위 셀", new Vector3(X(0), baseY + uH, -sh * 0.3f)));
            }
            else if (fold < 0.95f) Labels.Add(("말아 접는 방향 →", new Vector3(hinge.x, baseY + pileH + sw * 0.8f, 0)));
        }

        // ── 탭 용접 ───────────────────────────────────────

        P[] wdHorn, wdAnvil, wdMark, wdSpark, wdKnife, wdTip;

        void BuildWeld(Transform g)
        {
            wdHorn = Many(2, () => Stock(g,"hornTip",SteelBright));
            wdAnvil = Many(2, () => Stock(g,"anvil",DarkSteel));
            wdMark = Many(6, () => Box(g, Steel, 0.8f));
            wdSpark = Many(12, () => Ball(g, Warn, 0.9f));
            wdKnife = Many(2, () => Stock(g,"shear",SteelBright));
            wdTip = Many(2, () => FoilPlate(g));
            foreach (var p in wdSpark) p.T.name = "spark";
            foreach (var p in wdMark) p.T.name = "weldMark";
            foreach (var p in stLead) p.T.name = "lead";
        }

        /// <summary>모은 탭 위에 리드를 겹치고 진동 혼으로 눌러 붙인다. midY = 탭이 모이는 높이.</summary>
        void DrawWeld(WorkpieceState s, WorkpieceSpec w, string tag, float sw, float sh, float midY, VisualParams v)
        {
            float weld = s[Ce.Weld];
            bool here = tag == "lead";
            float ph = Mathf.Min(weld, 0.9999f);
            float press = here ? MachineCycle.Tool01("tab_weld", ph) : 0f, done = MachineCycle.DeformOnce("tab_weld", weld);
            bool buzzing = here && MachineCycle.InContact("tab_weld", ph);
            float knife = here ? MachineCycle.Tool01("tab_weld", ph, 1) : 0f, trimmed = MachineCycle.DeformOnce("tab_weld", weld, 1);
            float fall = weld >= 1f ? 1f : Phase(weld, 0.85f, 1f);
            bool damaged = w.Defect("tab_weld") == "weld_damage";
            float width = sw * TabWidth;
            weldSeat.Put(new Vector3(0,-.39f,0),new Vector3(sw+.24f,.92f,sh));
            for (int i = 0; i < 2; i++)
            {
                bool cat = i == 0;
                float side = TabSide(cat), z = side * (sh * 0.5f + 0.34f);
                float slide = 0.9f * (1f - Ease(Phase(weld, 0f, 0.3f)));
                stLead[i].Put(new Vector3(0, midY + 0.035f, side * (sh * 0.5f + 0.50f + slide)), If(weld > 0f, new Vector3(width, 0.03f, 0.46f))).Paint(FoilLook.Metal(cat),.82f,1);
                float shake = 0.012f * Mathf.Sin(Clock * 70f) * (buzzing ? 1f : 0f);
                // 남는 탭 끝: 칼이 지나가면 잘려 떨어진다
                float tipZ = side * (sh * 0.5f + 0.86f);
                float cutY = midY+.05f+.59f*(1-Mathf.Min(1,knife/.85f));
                var blade = new Vector3(0,cutY+.091f,side*(sh*.5f+.76f));
                wdKnife[i].Put(blade,new Vector3(width*1.3f,.182f,.063f));
                wdTip[i].Put(new Vector3(0, midY + 0.035f - 0.5f * fall * fall, tipZ + side * 0.3f * fall), If(weld > 0f && fall < 1f, new Vector3(width, 0.02f, 0.18f)))
                    .Rot(side * 60f * fall, 0, 0).Paint(FoilLook.Metal(cat),.82f,1);
                float gap = .70f*(1-Mathf.Min(1,press/.8f));
                var face = new Vector3(shake,midY+.05f+gap,z);
                wdHorn[i].Put(face+Vector3.up*.024f,new Vector3(width*.9f,.048f,.16f));
                float seat = midY+.02f-(here ? 0 : .25f);
                wdAnvil[i].Put(new Vector3(0,seat-.081f,z),new Vector3(width*1.04f,.162f,.157f));
                Post(wdFeet[i],0,z,seat-.15f,.137f);
                weldEnds[i].Fit(i,z,midY,width,-sw*.5f-.52f,slide,s[Ce.Tabs],2*midY,face,blade,here,trimmed);
                // 붙은 자국: 용접 면적 지수만큼 넓다
                for (int j = 0; j < 3; j++)
                    wdMark[i * 3 + j].Put(new Vector3((j - 1) * width * 0.3f, midY + 0.052f, z),
                        new Vector3(width * 0.25f * Mathf.Lerp(0.25f, 1f, w.WeldArea), 0.006f, 0.12f) * done).Paint(damaged ? Warn : DarkSteel, 0.8f);
                for (int j = 0; j < 6; j++)
                {
                    float q = Mathf.Repeat(Clock * 2.2f + Hash(i * 6 + j), 1f), a = (Hash(j + 20 + i) - 0.5f) * 2f;
                    wdSpark[i * 6 + j].Put(new Vector3(a * (width * 0.4f + 0.5f * q), midY + 0.06f + 0.35f * q * (1f - q) * 3f, z + (Hash(j + 33) - 0.5f) * q),
                        If(buzzing && v.Heat > 0.05f, Vector3.one * (0.02f + 0.04f * v.Heat) * (1f - q)));
                }
            }
            if (here && weld > 0.3f)
            {
                Labels.Add(("알루미늄 리드 (＋)", new Vector3(0, midY + 0.1f, TabSide(true) * (sh * 0.5f + 0.7f))));
                Labels.Add(("구리 리드 (－)", new Vector3(0, midY + 0.1f, TabSide(false) * (sh * 0.5f + 0.7f))));
                if (damaged && done > 0.5f) Labels.Add(("상한 호일 (경향)", new Vector3(width * 0.5f, midY + 0.1f, TabSide(true) * (sh * 0.5f + 0.34f))));
                if (trimmed > 0f && fall < 0.8f) Labels.Add(("잘린 탭 끝", new Vector3(0, midY + 0.2f, TabSide(false) * (sh * 0.5f + 1.1f))));
            }
        }

        // ── 셀 장면 추가 부품 ─────────────────────────────

        const int CurveDots = 40;
        P curveBoard, curveAxisX, curveAxisY, sticker, scanner;
        P[] curveDots, qcLamps, vacBubbles;

        void BuildExtras(Transform g)
        {
            curveBoard = Box(g, new Color(0.13f, 0.16f, 0.21f));
            curveAxisX = Box(g, Steel);
            curveAxisY = Box(g, Steel);
            curveDots = Many(CurveDots, () => Ball(g, Warn, 0.4f));
            sticker = Box(g, Color.white, 0.3f);
            scanner = GlassBox(g, new Color(0.35f, 0.9f, 0.55f, 0.35f), 13);
            qcLamps = Many(5, () => Box(g, DarkSteel, 0.5f));
            vacBubbles = Many(16, () => Ball(g, Color.white, 0.5f));
        }

        /// <summary>작은 그래프 판. f(u) = 0~1 높이, shown = 어디까지 그릴지.</summary>
        void DrawCurve(bool on, Vector3 c, float width, float height, float shown, System.Func<float, float> f, Color color)
        {
            curveBoard.Put(c + new Vector3(0, 0, 0.05f), If(on, new Vector3(width + 0.3f, height + 0.3f, 0.03f)));
            curveAxisX.Put(c + new Vector3(0, -height * 0.5f, 0), If(on, new Vector3(width, 0.02f, 0.02f)));
            curveAxisY.Put(c + new Vector3(-width * 0.5f, 0, 0), If(on, new Vector3(0.02f, height, 0.02f)));
            for (int i = 0; i < CurveDots; i++)
            {
                float u = (float)i / (CurveDots - 1);
                curveDots[i].Put(c + new Vector3((u - 0.5f) * width, (Mathf.Clamp01(f(u)) - 0.5f) * height, -0.02f), If(on && shown > 0f && u <= shown + 1e-4f, Vector3.one * 0.06f)).Paint(color, 0.4f);
            }
        }

        static float SampleCurve(List<Vector2> pts, float u)
        {
            if (pts.Count == 0) return 0f;
            for (int i = 1; i < pts.Count; i++)
                if (pts[i].x >= u)
                    return Mathf.Lerp(pts[i - 1].y, pts[i].y, Mathf.InverseLerp(pts[i - 1].x, pts[i].x, u));
            return pts[pts.Count - 1].y;
        }

        static readonly Color PassGreen = new Color(0.30f, 0.85f, 0.42f);

        void DrawExtras(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, float W, float L, float B, float T, float mid, Color hot)
        {
            // 진공 실링: 챔버 안에서 공기가 빠지고 마지막 변이 닫힌다
            if (kind == "vacuum_seal")
            {
                bool ev = tag == "evacuate";
                float dome = ev ? 1f : 1f - Phase(t, 0.85f, 1f);
                chamber.Put(new Vector3(B * 0.4f, 0.75f, 0), If(dome > 0.02f, new Vector3(W + B + 0.7f, 1.5f * dome, L + 1.0f)));
                chamber.Paint(GlassTint, 0.8f);
                float edge = W * 0.5f + B - w.SealMm * CellScale * 0.5f, press = tag == "close" ? MachineCycle.Tool01("vacuum_seal", Mathf.Min(t, 0.9999f)) : 0f;
                sealBar.Put(new Vector3(edge, mid + 0.1f + 0.5f * (1f - press), 0), If(tag == "close", new Vector3(0.16f, 0.16f, L + 0.1f))).Paint(hot, 0.5f);
                if (ev) Labels.Add(("빠지는 공기", new Vector3(W * 0.5f + B, mid + 0.75f, 0)));
                else Labels.Add((s[Ce.Close] > 0.8f ? "완전히 닫힘" : "마지막 변", new Vector3(edge, mid + 0.1f, -L * 0.3f)));
            }
            for (int i = 0; i < vacBubbles.Length; i++)
            {
                float q = Mathf.Repeat(Hash(i) + Clock * 0.7f, 1f);
                vacBubbles[i].Put(new Vector3(W * 0.5f + B * Mathf.Lerp(0.6f, 1.05f, q), mid + 0.1f + 0.9f * q, (Hash(i + 3) - 0.5f) * L * 0.7f),
                    If(tag == "evacuate" && s[Ce.Evac] < 0.95f, Vector3.one * (0.07f * (1f - 0.6f * q))));
            }

            // 전압 그래프: 상온 에이징은 안정되는 모습(그림), 충방전은 계산한 0.2C 방전 곡선
            if (tag == "age")
            {
                DrawCurve(true, new Vector3(B * 0.4f, 2.15f, L * 0.5f + 0.2f), 2.6f, 0.8f, s[Ce.Days],
                    u => 0.45f + 0.45f * Mathf.Exp(-4f * u) + 0.10f * Mathf.Exp(-3f * u) * Mathf.Sin(u * 30f), PassGreen);
                Labels.Add(("전압이 안정되는 모습 (그림)", new Vector3(B * 0.4f, 2.65f, L * 0.5f + 0.2f)));
            }
            else if (kind == "cycling")
            {
                DrawCurve(true, new Vector3(1.15f, 2.45f, 0.25f), 2.8f, 1.05f, w.Discharge.Count > 0 ? s[Ce.Measure] : 0f, u => SampleCurve(w.Discharge, u), Warn);
                Labels.Add(("방전 전압 곡선 (0.2C)", new Vector3(1.15f, 3.05f, 0.25f)));
            }
            else DrawCurve(false, Vector3.zero, 1f, 1f, 0f, u => 0f, Warn);

            // 등급 스티커와 품질검사 표시등
            float g = s[Ce.Grade];
            bool post = kind == "grading" || kind == "inspection";
            var stick = new Vector3(W * 0.12f, mid + T * 0.5f + 0.014f, -L * 0.2f);
            float down = Ease(Phase(g, 0.1f, 0.6f));
            sticker.Put(stick + Vector3.up * (0.9f * (1f - down)), If(post && g > 0.02f, new Vector3(W * 0.4f, 0.016f, L * 0.2f)))
                .Paint(w.Grade >= 3 ? PassGreen : w.Grade == 2 ? Warn : new Color(0.95f, 0.5f, 0.3f), 0.3f);
            if (post && g > 0.5f) Labels.Add(("등급 " + w.GradeName, stick + Vector3.up * (0.06f + 0.9f * (1f - down))));
            float check = s[Ce.Check];
            bool qc = kind == "inspection";
            scanner.Put(new Vector3(0, mid + 0.12f, Mathf.Lerp(-L * 0.5f, L * 0.5f, Mathf.PingPong(check * 5f, 1f))), If(qc && check > 0.01f && check < 0.99f, new Vector3(W + 0.3f, 0.5f, 0.03f)));
            int count = WorkpieceSpec.CheckedCount(check);
            for (int i = 0; i < qcLamps.Length; i++)
            {
                var p = new Vector3(W * 0.5f + 0.45f, 0.08f, (i - 2) * L * 0.2f);
                bool done = i < count;
                qcLamps[i].Put(p, If(qc, new Vector3(0.22f, 0.12f, 0.22f))).Paint(!done ? DarkSteel : w.Qc[i] ? PassGreen : Warn, 0.5f);
                if (qc) Labels.Add((done ? $"{WorkpieceSpec.QcNames[i]} {(w.Qc[i] ? "통과" : "주의")}" : WorkpieceSpec.QcNames[i], p + new Vector3(0.3f, 0.1f, 0)));
            }
            if (qc && check > 0.98f) Labels.Add(("완성된 셀", new Vector3(-W * 0.2f, mid + T * 0.5f + 0.05f, L * 0.15f)));
        }

        // ── 전 → 후 그림 (R-54) ───────────────────────────

        /// <summary>작업물 한 장면을 그림 한 장으로 찍는다. 무대를 켰다가 바로 끄므로 평소 그리는 비용이 없다.</summary>
        public void Capture(RenderTexture into, WorkpieceState s, WorkpieceSpec w, string key, string tag, float t, string poseTag, VisualParams v)
        {
            Ensure();
            root.gameObject.SetActive(true);
            lastStep = null;             // 카메라를 바로 맞춘다
            Clock = 1.3f;
            cam.targetTexture = into;
            cam.aspect = (float)into.width / into.height;
            Show(s, w, key, tag, t, v, 0f, poseTag);
            cam.enabled = false;
            cam.Render();
            cam.targetTexture = null;
            root.gameObject.SetActive(false);
        }
    }
}
