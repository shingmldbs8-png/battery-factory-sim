// 작업물 무대 — 원통형 셀의 활성화 장면(함침 ~ 품질검사)과 완성품 보기 (docs/design/14_cylindrical.md).
// 셀은 CanView가 그리고, 이온 확대 그림·전압 그래프·검사등은 파우치 장면의 부품을 옮겨 와 같이 쓴다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        CanView cyCell, cyFinished;
        P[] cyNeighbors, cyNeighborCaps, cyPins, cyLamps;
        P cyTray, cyContact, cyChamber, cyShelf;

        void BuildCylinderCell(Transform g)
        {
            Box(g, Table).Put(new Vector3(0.2f, -0.1f, 0), new Vector3(6.4f, 0.2f, 4.6f));
            cyCell = new CanView(g, "원통형 셀");
            cyNeighbors = Many(4, () => Cyl(g, CanSteel, 0.6f, 0.4f));
            cyNeighborCaps = Many(4, () => Cyl(g, SteelBright, 0.75f, 0.6f));
            cyTray = Box(g, DarkSteel);
            cyContact = Cyl(g, Gold, 0.7f, 0.5f);
            cyPins = Many(2, () => Cyl(g, Gold, 0.7f, 0.5f));
            cyLamps = Many(6, () => Box(g, DarkSteel, 0.5f));
            cyChamber = GlassBox(g, GlassTint, 12);
            cyShelf = Box(g, Steel);
        }

        /// <summary>함께 놓인 셀 자리: 가운데(주인공)를 뺀 양옆 네 개.</summary>
        static float NeighborX(int i) => i < 2 ? i - 2 : i - 1;

        void DrawCylinderCell(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, VisualParams v)
        {
            var here = groups["cylCell"];
            if (microRoot.parent != here) microRoot.SetParent(here, false);
            if (extrasRoot.parent != here) extrasRoot.SetParent(here, false);

            float k = CanScale(w), D = w.DiaMm * k, R = D * 0.5f, H = CanStageHeight;
            bool micro = tag == "charge" || tag == "discharge" || tag == "recharge";
            bool wetting = kind == "wetting", tray = kind == "formation" || kind == "cycling", room = tag == "hot" || tag == "age";
            float lift = tray ? 0.9f * (1f - Ease(s[Ce.Tray])) : 0f, floor = tray ? 0.07f : room ? 0.04f : 0f;
            float x = micro ? -1.55f : 0f, size = micro ? 0.8f : 1f;

            var look = CanLook.Of(s, w);
            look.Cut = wetting ? 130f : 0f;
            look.DryCore = w.Defect("aging_degassing") == "poor_wetting" || w.Defect("filling") != null;
            if (!wetting) look.Liquid = look.Wet = 0f;
            cyCell.Draw(w, look, k);
            cyCell.T.localPosition = new Vector3(x, floor + lift, 0);
            cyCell.T.localScale = Vector3.one * size;

            // 같은 트레이(방)에 함께 들어간 셀들
            bool others = (tray && !micro) || room;
            float pitch = Mathf.Max(D * 1.35f, 0.62f);
            bool wideCell = D > 0.55f;   // 46시리즈는 굵어서 세 개만 놓는다
            float span = pitch * (wideCell ? 3f : 5f);
            var skin = w.Tabless ? CanSteel : SleeveColor;
            for (int i = 0; i < cyNeighbors.Length; i++)
            {
                var at = new Vector3(NeighborX(i) * pitch, floor + H * 0.5f, 0);
                bool show = others && !(wideCell && (i == 0 || i == 3));
                cyNeighbors[i].Put(at, If(show, new Vector3(D, H * 0.5f, D))).Paint(skin, 0.62f, w.Tabless ? 0.85f : 0f);
                cyNeighborCaps[i].Put(at + Vector3.up * (H * 0.5f), If(show, new Vector3(D * 0.62f, 0.02f, D * 0.62f)));
            }

            DrawCylinderTray(s, w, tag, tray, micro, x, size, floor + lift, D, H, span);
            DrawMicro(s, tray && micro, v);
            DrawCylinderRoom(s, w, tag, t, room, D, H, span, v);
            DrawCylinderChecks(s, w, kind, D, R, H);

            if (kind == "cycling")
            {
                DrawCurve(true, new Vector3(1.15f, 2.45f, 0.25f), 2.8f, 1.05f, w.Discharge.Count > 0 ? s[Ce.Measure] : 0f, u => SampleCurve(w.Discharge, u), Warn);
                Labels.Add(("방전 전압 곡선 (0.2C)", new Vector3(1.15f, 3.05f, 0.25f)));
            }
            else if (tag == "age")
            {
                DrawCurve(true, new Vector3(0, 2.45f, 0.9f), 2.6f, 0.8f, s[Ce.Days],
                    u => 0.45f + 0.45f * Mathf.Exp(-4f * u) + 0.10f * Mathf.Exp(-3f * u) * Mathf.Sin(u * 30f), PassGreen);
                Labels.Add(("전압이 안정되는 모습 (그림)", new Vector3(0, 2.95f, 0.9f)));
            }
            else DrawCurve(false, Vector3.zero, 1f, 1f, 0f, u => 0f, Warn);

            if (wetting)
            {
                float wet = s[Ce.Wet];
                if (wet > 0.15f) Labels.Add(("위아래 끝부터 젖어요", new Vector3(R * 0.5f, H * 0.80f, -R * 0.5f)));
                if (wet < 0.85f) Labels.Add(("아직 마른 가운데", new Vector3(R * 0.5f, H * 0.45f, -R * 0.5f)));
                else if (look.DryCore) Labels.Add(("덜 젖은 곳", new Vector3(R * 0.5f, H * 0.45f, -R * 0.5f)));
            }
        }

        void DrawCylinderTray(WorkpieceState s, WorkpieceSpec w, string tag, bool on, bool micro, float x, float size, float y, float D, float H, float span)
        {
            float wide = micro ? D * size + 0.5f : span;
            cyTray.Put(new Vector3(x, 0.03f, 0), If(on, new Vector3(wide, 0.06f, D + 0.5f)));
            cyContact.Put(new Vector3(x, 0.065f, 0), If(on, new Vector3(D * 0.5f, 0.01f, D * 0.5f)));
            // 위에서 내려오는 접촉 핀: 가운데는 캡, 옆은 캔 어깨에 닿는다
            float down = Ease(Phase(s[Ce.Tray], 0.55f, 1f)), top = y + H * size;
            for (int i = 0; i < 2; i++)
                cyPins[i].Put(new Vector3(x + (i == 0 ? 0f : D * 0.45f * size), top + 0.22f + 0.3f * (1f - down), 0), If(on, new Vector3(0.06f, 0.21f, 0.06f)));
            var c = tag == "discharge" ? new Color(0.35f, 0.65f, 1f) : new Color(0.3f, 0.9f, 0.4f);
            for (int i = 0; i < cyLamps.Length; i++)
            {
                bool lit = micro && s[Ce.Charge] * cyLamps.Length > i;
                cyLamps[i].Put(new Vector3(x + (i - 2.5f) * 0.15f, 0.08f, -(D * 0.5f + 0.18f)), If(on, new Vector3(0.11f, 0.05f, 0.08f))).Paint(lit ? c : DarkSteel, 0.5f);
            }
            if (tag != "load") return;
            Labels.Add((w.Tabless ? "－ 접촉 (캡·캔)" : "＋ 접촉 (캡)", new Vector3(x, top + 0.45f + 0.3f * (1f - down), 0)));
            Labels.Add((w.Tabless ? "＋ 접촉 (바닥 단자)" : "－ 접촉 (캔 바닥)", new Vector3(x, 0.1f, -(D * 0.5f + 0.1f))));
        }

        void DrawCylinderRoom(WorkpieceState s, WorkpieceSpec w, string tag, float t, bool on, float D, float H, float span, VisualParams v)
        {
            float open = on ? 1f - Phase(t, 0.94f, 1f) : 0f, wide = span + 0.2f, deep = D + 1.0f;
            cyShelf.Put(new Vector3(0, 0.02f, 0), If(on, new Vector3(wide, 0.04f, deep)));
            cyChamber.Put(new Vector3(0, (H + 0.4f) * 0.5f * open, 0), If(on, new Vector3(wide, (H + 0.4f) * open, deep)));
            float warm = tag == "hot" && w.HotDays > 0f ? Phase(t, 0f, 0.3f) : 0f;
            cyChamber.Paint(Color.Lerp(WithAlpha(new Color(0.7f, 0.85f, 1f), 0.09f), WithAlpha(FactoryLine.HeatColor(v.HotHeat), 0.26f), warm), 0.8f);
            if (tag == "hot") Labels.Add(("따뜻한 방", new Vector3(-wide * 0.35f, (H + 0.4f) * open, -deep * 0.4f)));
        }

        void DrawCylinderChecks(WorkpieceState s, WorkpieceSpec w, string kind, float D, float R, float H)
        {
            foreach (var b in vacBubbles) b.Hide();
            float g = s[Ce.Grade], check = s[Ce.Check];
            bool post = kind == "grading" || kind == "inspection", qc = kind == "inspection";
            float near = Ease(Phase(g, 0.1f, 0.6f));
            var stick = new Vector3(0, H * 0.45f, -(R + 0.02f) - 0.9f * (1f - near));
            sticker.Put(stick, If(post && g > 0.02f, new Vector3(D * 0.5f, H * 0.2f, 0.02f)))
                .Paint(w.Grade >= 3 ? PassGreen : w.Grade == 2 ? Warn : new Color(0.95f, 0.5f, 0.3f), 0.3f);
            if (post && g > 0.5f) Labels.Add(("등급 " + w.GradeName, stick + new Vector3(0, H * 0.13f, 0)));
            scanner.Put(new Vector3(0, H * Mathf.PingPong(check * 5f, 1f), 0), If(qc && check > 0.01f && check < 0.99f, new Vector3(D + 0.4f, 0.03f, D + 0.4f)));
            int count = WorkpieceSpec.CheckedCount(check);
            for (int i = 0; i < qcLamps.Length; i++)
            {
                var p = new Vector3(R + 0.7f, H * (0.95f - i * 0.21f), 0);
                bool done = i < count;
                qcLamps[i].Put(p, If(qc, new Vector3(0.16f, 0.16f, 0.12f))).Paint(!done ? DarkSteel : w.Qc[i] ? PassGreen : Warn, 0.5f);
                if (qc) Labels.Add((done ? $"{WorkpieceSpec.QcNames[i]} {(w.Qc[i] ? "통과" : "주의")}" : WorkpieceSpec.QcNames[i], p + new Vector3(0.25f, 0.05f, 0)));
            }
            if (qc && check > 0.98f) Labels.Add(("완성된 셀", new Vector3(0, H + 0.1f, 0)));
        }

        static Pose CylinderCellPose(string kind, string tag)
        {
            switch (kind + "/" + tag)
            {
                case "wetting/wet": return new Pose(0, 0.72f, 0, -10, 18, 4.6f);
                case "formation/load": return new Pose(0, 1.15f, 0, -20, 20, 8.0f);
                case "formation/charge": return new Pose(0.3f, 0.75f, 0, -10, 20, 8.6f);
                case "cycling/discharge":
                case "cycling/recharge": return new Pose(0.3f, 1.75f, 0, -10, 16, 11.4f);
                case "hot_aging/hot": return new Pose(0, 0.85f, 0, -24, 18, 7.8f);
                case "rt_aging/age": return new Pose(0, 1.45f, 0, -12, 14, 9.4f);
                case "inspection/check": return new Pose(0.45f, 0.75f, 0, -12, 14, 5.6f);
                default: return new Pose(0, 0.75f, 0, -14, 14, 4.8f);
            }
        }

        // ── 완성품: 돌리기 · 분해 ─────────────────────────

        void BuildCylinderFinished(Transform g) => cyFinished = new CanView(g, "완성된 원통형 셀");

        /// <summary>분해 0 = 완성 셀, 1 = 앞을 잘라낸 캔 위로 젤리롤과 캡이 빠져나온 모습. 튜브는 아래로 벗겨진다.</summary>
        void ShowFinishedCylinder(WorkpieceSpec w, float explode, float yaw, float pitch, float zoom)
        {
            float k = CanScale(w), D = w.DiaMm * k, H = CanStageHeight, h = w.HeightMm;
            string bad = w.Defect("can_assembly");
            float rollUp = h * 1.02f * explode, capUp = h * 1.42f * explode;
            cyFinished.Draw(w, new CanLook
            {
                Can = true, Roll = true, Cap = true, Joined = 1f, Bead = w.BeadPct / 100f,
                Crimp = Mathf.Lerp(0.7f, 1f, w.CrimpSeal) * (1f - Phase(explode, 0f, 0.15f)),
                Sleeve = w.Tabless ? 0f : 1f, Plug = w.Tabless ? 1f : 0f, Cut = 120f * Phase(explode, 0f, 0.4f),
                RollLift = rollUp, CapLift = capUp, SleeveLift = -h * 0.55f * explode,
            }, k);
            float low = w.Tabless ? 0f : -0.55f * H * explode, high = H + capUp * k, mid = (low + high) * 0.5f;
            var spin = Quaternion.Euler(0, yaw, 0);
            // 자른 면이 늘 앞에 보이도록 분해할수록 회전을 되돌린다
            cyFinished.T.localRotation = Quaternion.Slerp(spin, Quaternion.Euler(0, Mathf.Sin(yaw * Mathf.Deg2Rad) * 25f, 0), explode);
            cyFinished.T.localPosition = new Vector3(0, -mid, 0);

            LabelsOnRight = explode > 0.6f;
            if (LabelsOnRight)
            {
                float side = D * 0.5f + 0.06f;
                void Tag(string text, float y) => Labels.Add((text, new Vector3(side, y - mid, 0)));
                Tag(w.Tabless ? "캡 (－) · 고무 고리" : "캡 (＋) · 고무 고리", high - 0.04f);
                Tag(w.Tabless ? "음극 집전판 (구리)" : "양극 탭 (알루미늄)", rollUp * k + H * 0.93f);
                Tag($"젤리롤 {w.Turns:0}바퀴 · 지름 {w.RollMm:0.0} mm", rollUp * k + H * 0.52f);
                Tag($"분리막 {w.SeparatorUm:0} µm · 양극 · 음극", rollUp * k + H * 0.30f);
                Tag(w.Tabless ? "캔 (－) · 바닥에 ＋ 단자" : "캔 (－)", H * 0.35f);
                if (!w.Tabless) Tag("절연 튜브", low + 0.12f);
            }
            else if (explode < 0.1f)
            {
                Labels.Add((w.Tabless ? "－ 캡 (캔과 같은 극)" : "＋ 캡", new Vector3(0, H * 0.5f + 0.03f, 0)));
                Labels.Add((w.Tabless ? "＋ 단자 (바닥)" : "－ 캔 바닥", new Vector3(0, -H * 0.5f, 0)));
                if (bad == "leak") Labels.Add(("누액 위험 (경향)", new Vector3(D * 0.5f, H * 0.46f, 0)));
                if (bad == "can_crack") Labels.Add(("홈이 갈라질 위험 (경향)", new Vector3(D * 0.5f, H * 0.38f, 0)));
            }

            float radius = new Vector2((high - low) * 0.5f, D * 0.5f).magnitude + 0.12f;   // 굵은 셀은 기울이면 대각선만큼 커 보인다
            float fit = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f / Mathf.Min(1f, cam.aspect * 1.4f);
            var rot = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 85f), 0, 0);
            cam.transform.localRotation = rot;
            float away = fit / Mathf.Clamp(zoom, 0.6f, 2.5f);
            float shift = cam.aspect > 0.9f ? 0.11f * 2f * away * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect : 0f;   // 왼쪽 사양표를 피해 오른쪽으로
            cam.transform.localPosition = -(rot * Vector3.forward) * away - Vector3.right * shift;
        }

        void DisposeCylinder()
        {
            cyCell?.Dispose();
            cyFinished?.Dispose();
        }
    }
}
