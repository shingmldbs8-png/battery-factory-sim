// 원통형 공장 라인의 조립·활성화 설비 (docs/design/14_cylindrical.md). 전극 라인은 파우치와 같은 설비를 쓴다.
// 부품의 Stage 태그는 DetailCatalog의 세부 단계 태그와 같다. 움직임은 화면용 과장이고 실제 속도가 아니다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        static readonly Color CanColor = new Color(0.76f, 0.78f, 0.81f);
        static readonly Color SleeveColor = new Color(0.20f, 0.42f, 0.62f);
        static readonly Color RollColor = new Color(0.93f, 0.93f, 0.95f);

        void BuildCylinderLine(string method)
        {
            bool tabless = method == "winding_tabless";
            // 조립 1 (위 줄): 탭·노칭 → 와인딩 → (집전판) → 캔 삽입·바닥 용접 → 비딩(·크림핑)
            float[] x = tabless ? new[] { 4.6f, 7.3f, 9.9f, 12.4f, 15.0f } : new[] { 4.8f, 8.2f, 0f, 11.6f, 14.8f };
            CylPrep("cyl_prep", tabless ? "레이저 노칭기" : "탭 용접기", new Vector3(x[0], 0, 0), tabless);
            Winder(method, tabless ? "탭리스 와인더" : "와인더·젤리롤 검사", new Vector3(x[1], 0, 0), tabless);
            if (tabless) DiscWelder("cyl_disc", "집전판 용접기", new Vector3(x[2], 0, 0));
            Inserter("cyl_insert", tabless ? "캔 삽입·단자 용접기" : "캔 삽입·바닥 용접기", new Vector3(x[3], 0, 0));
            Beader("cyl_bead", tabless ? "비딩·크림핑기" : "비딩기", new Vector3(x[4], 0, 0), tabless);
            var stops = new List<float> { x[0], x[1], x[3], x[4] };
            if (tabless) stops.Insert(2, x[2]);
            for (int i = 0; i + 1 < stops.Count; i++)
                Conveyor(new[] { new Vector3(stops[i] + 1.05f, 0, 0), new Vector3(stops[i + 1] - 1.05f, 0, 0) }, i == 0 ? CathodeFoil : RollColor, 1, 1f, i == 0, i > 0);

            // 조립 2 (아래 줄): 건조 → 주액 → 크림핑·튜브(구멍 막기), 이어서 활성화
            CellDryer("cell_drying", "진공 건조기", new Vector3(14.2f, 0, ActivationZ));
            RoundFiller("filling", tabless ? "주액기 (캡 구멍)" : "주액기", new Vector3(11.3f, 0, ActivationZ));
            Finisher("cyl_finish", tabless ? "구멍 막음 용접기" : "크림핑·튜브기", new Vector3(8.4f, 0, ActivationZ), tabless);
            RoundAging("aging_degassing", "에이징실", new Vector3(5.0f, 0, ActivationZ));
            RoundFormation("formation", "충방전기 (포메이션)", new Vector3(0.6f, 0, ActivationZ));
            RoundTester("grading", "등급·품질검사기", new Vector3(-4.4f, 0, ActivationZ));
            var bare = CanColor;
            var done = tabless ? CanColor : SleeveColor;
            Conveyor(new[] { new Vector3(16.2f, 0, 0), new Vector3(16.8f, 0, 0), new Vector3(16.8f, 0, ActivationZ), new Vector3(15.5f, 0, ActivationZ) }, bare, 6, 1f, false, true);
            Conveyor(new[] { new Vector3(13.0f, 0, ActivationZ), new Vector3(12.5f, 0, ActivationZ) }, bare, 1, 1f, false, true);
            Conveyor(new[] { new Vector3(10.1f, 0, ActivationZ), new Vector3(9.6f, 0, ActivationZ) }, bare, 1, 1f, false, true);
            Conveyor(new[] { new Vector3(7.2f, 0, ActivationZ), new Vector3(6.4f, 0, ActivationZ) }, done, 1, 1f, false, true);
            Conveyor(new[] { new Vector3(3.6f, 0, ActivationZ), new Vector3(1.9f, 0, ActivationZ) }, done, 3, 1f, false, true);
            Conveyor(new[] { new Vector3(-0.7f, 0, ActivationZ), new Vector3(-3.0f, 0, ActivationZ) }, done, 3, 1f, false, true);
        }

        /// <summary>세워 둔 원통 (가운데 위치, 지름, 높이).</summary>
        Transform Round(EquipmentNode n, Vector3 pos, float dia, float height, Color c) =>
            Part(n, PrimitiveType.Cylinder, pos, new Vector3(dia, height * 0.5f, dia), c);

        static float Ph(float t, float a, float b) => WorkpieceTimeline.Phase(t, a, b);

        void CylPrep(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.95f, 1.0f, 0), new Vector3(0.6f, 0.4f, 0.6f), tabless ? AnodeFoil : CathodeFoil, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, 140f);
            Part(n, PrimitiveType.Cube, new Vector3(0.1f, 0.45f, 0), new Vector3(1.6f, 0.9f, 1.8f), Dark);
            Part(n, PrimitiveType.Cube, new Vector3(0.05f, 1.02f, 0), new Vector3(1.9f, 0.03f, 0.9f), Slurry);
            Part(n, PrimitiveType.Cube, new Vector3(0.05f, 1.02f, 0.52f), new Vector3(1.9f, 0.02f, 0.14f), tabless ? AnodeFoil : CathodeFoil);
            Part(n, PrimitiveType.Cube, new Vector3(0.1f, 2.1f, 0.2f), new Vector3(0.9f, 0.3f, 1.2f), Accent);
            Transform mark;
            if (tabless)
            {
                a.AddBlink(Part(n, PrimitiveType.Cylinder, new Vector3(0.1f, 1.5f, 0.52f), new Vector3(0.05f, 0.45f, 0.05f), Red), Red, new Color(1f, 0.8f, 0.8f), 0.2f, "notch");
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.1f, 1.85f, 0.52f), new Vector3(0.25f, 0.2f, 0.25f), Dark), MotionKind.Stroke, Vector3.right, 0.4f, 0.8f, "notch");
                mark = Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.04f, 0.52f), new Vector3(0.5f, 0.03f, 0.1f), Dark);
            }
            else
            {
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.1f, 1.65f, 0.3f), new Vector3(0.25f, 0.55f, 0.25f), Steel), MotionKind.Stroke, Vector3.down, 0.35f, 1.1f, "weld");
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.45f, 1.6f, 0.3f), new Vector3(0.3f, 0.25f, 0.4f), Warm), MotionKind.Stroke, Vector3.down, 0.4f, 1.1f, "tape");
                mark = Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.05f, 0.45f), new Vector3(0.12f, 0.03f, 0.5f), Steel);
            }
            Pass(n, t => mark.gameObject.SetActive(t < 0f || t > 0.3f));
        }

        void Winder(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, 0.55f), new Vector3(2.0f, 2.2f, 0.25f), Dark);
            // 네 겹의 롤: 분리막 두 개, 양극, 음극
            var webs = new[] { (new Vector3(-0.75f, 1.95f, 0), RollColor), (new Vector3(-0.8f, 1.35f, 0), CathodeFoil), (new Vector3(-0.8f, 0.75f, 0), AnodeFoil), (new Vector3(-0.15f, 2.05f, 0), RollColor) };
            var core = new Vector3(0.45f, 1.25f, 0);
            foreach (var (at, c) in webs)
            {
                a.Add(Part(n, PrimitiveType.Cylinder, at, new Vector3(0.45f, 0.35f, 0.45f), c, new Vector3(90, 0, 0)), MotionKind.Spin, Vector3.up, 150f, 1f, "wind");
                var d = core - at;
                var web = Part(n, PrimitiveType.Cube, (at + core) * 0.5f, new Vector3(d.magnitude, 0.02f, 0.6f), c);
                web.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
            var roll = Part(n, PrimitiveType.Cylinder, core, new Vector3(0.5f, 0.36f, 0.5f), RollColor, new Vector3(90, 0, 0));
            a.Add(roll, MotionKind.Spin, Vector3.up, 420f, 1f, "wind");
            var pin = Part(n, PrimitiveType.Cylinder, core, new Vector3(0.12f, 0.5f, 0.12f), Steel, new Vector3(90, 0, 0));
            a.Add(pin, MotionKind.Spin, Vector3.up, 420f, 1f, "thread");
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.45f, 1.85f, 0), new Vector3(0.06f, 0.35f, 0.7f), Steel), MotionKind.Stroke, Vector3.down, 0.25f, 1.0f, "finish");
            Transform picked = null;
            if (!tabless)
            {
                // 검사 자리: 붉은 빛 아래에서 돌리고 집게가 옮긴다
                Part(n, PrimitiveType.Cube, new Vector3(0.6f, 0.4f, -0.7f), new Vector3(1.2f, 0.8f, 0.7f), Dark);
                picked = Round(n, new Vector3(0.45f, 1.05f, -0.7f), 0.28f, 0.5f, RollColor);
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.45f, 1.05f, -0.52f), new Vector3(0.05f, 0.45f, 0.02f), Red), MotionKind.Stroke, Vector3.right, 0.1f, 0.8f, "scan");
                a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0.0f, 1.2f, -0.7f), new Vector3(0.1f, 0.3f, 0.3f), LampOff), LampOff, Red, 0.5f, "scan");
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.45f, 1.75f, -0.7f), new Vector3(0.7f, 0.2f, 0.25f), Accent), MotionKind.Stroke, Vector3.down, 0.35f, 1.2f, "pick");
            }
            float full = 0.5f;
            Pass(n, t =>
            {
                // 감은 길이에 비례해 단면적이 커진다
                float f = t < 0f ? 1f : Ph(t, 0.1f, tabless ? 0.9f : 0.62f), d = Mathf.Sqrt(Mathf.Lerp(0.02f, full * full, f));
                roll.localScale = new Vector3(d, 0.36f, d);
                if (picked != null) picked.gameObject.SetActive(t < 0f || t > 0.75f);
            });
            Hook(n, v => a.Rate = v.Rate);
        }

        void DiscWelder(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(1.9f, 0.9f, 1.8f), Dark);
            Round(n, new Vector3(-0.3f, 1.25f, 0), 0.6f, 0.65f, RollColor);
            var disc = Round(n, new Vector3(-0.3f, 1.62f, 0), 0.58f, 0.04f, AnodeFoil);
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.3f, 2.1f, 0), new Vector3(0.4f, 0.12f, 0.4f), Steel), MotionKind.Stroke, Vector3.down, 0.35f, 1.0f, "fold");
            a.AddBlink(Part(n, PrimitiveType.Cylinder, new Vector3(-0.2f, 1.85f, 0), new Vector3(0.04f, 0.22f, 0.04f), Red), Red, new Color(1f, 0.8f, 0.8f), 0.2f, "weld");
            Part(n, PrimitiveType.Cube, new Vector3(-0.3f, 2.4f, 0.3f), new Vector3(0.7f, 0.25f, 0.9f), Accent);
            Part(n, PrimitiveType.Cube, new Vector3(-0.3f, 1.65f, 0.75f), new Vector3(0.25f, 1.5f, 0.2f), Steel);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.6f, 1.85f, 0), new Vector3(0.35f, 0.2f, 0.5f), Warm), MotionKind.Stroke, Vector3.down, 0.35f, 1.2f, "pick");
            Pass(n, t => disc.localPosition = new Vector3(-0.3f, 1.62f + (t < 0f ? 0f : 0.5f * (1f - Ph(t, 0.35f, 0.5f))), 0));
        }

        void Inserter(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.35f, 0), new Vector3(1.9f, 0.7f, 2.0f), Dark);
            // 회전판 위의 캔들과 그 위에서 내려오는 젤리롤
            var plate = Round(n, new Vector3(0, 0.75f, 0), 1.7f, 0.1f, Steel);
            a.Add(plate, MotionKind.Spin, Vector3.up, 40f, 1f, "insert");
            for (int i = 0; i < 6; i++)
            {
                float q = i * Mathf.PI / 3f;
                Round(n, new Vector3(0.6f * Mathf.Cos(q), 1.08f, 0.6f * Mathf.Sin(q)), 0.3f, 0.55f, CanColor);
            }
            var roll = Round(n, new Vector3(-0.6f, 1.75f, 0), 0.24f, 0.5f, RollColor);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.6f, 2.3f, 0), new Vector3(0.35f, 0.25f, 0.35f), Accent), MotionKind.Stroke, Vector3.down, 0.35f, 1.1f, "insert");
            a.Add(Round(n, new Vector3(0.6f, 1.95f, 0), 0.06f, 0.9f, Copper), MotionKind.Stroke, Vector3.down, 0.45f, 1.0f, "weld");
            Part(n, PrimitiveType.Cube, new Vector3(0.6f, 2.5f, 0.1f), new Vector3(0.35f, 0.25f, 0.5f), Warm);
            var spot = Round(n, new Vector3(0.6f, 1.38f, 0), 0.1f, 0.05f, Warm);
            Pass(n, t =>
            {
                spot.gameObject.SetActive(t > 0.75f);   // 바닥(단자) 용접
                float down = t < 0f ? 0.3f : Ph(t, 0.1f, 0.5f);
                roll.localPosition = new Vector3(-0.6f, Mathf.Lerp(1.85f, 1.1f, down), 0);
            });
        }

        void Beader(string id, string title, Vector3 p, bool crimps)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(1.9f, 0.8f, 1.9f), Dark);
            var can = Round(n, new Vector3(-0.35f, 1.2f, 0), 0.42f, 0.75f, CanColor);
            a.Add(can, MotionKind.Spin, Vector3.up, 360f, 1f, "bead");
            // 홈: 추천보다 깊으면 더 굵게 보인다
            var groove = Round(n, new Vector3(-0.35f, 1.44f, 0), 0.43f, 0.05f, Dark);
            var wheel = Round(n, new Vector3(-0.02f, 1.44f, 0), 0.36f, 0.05f, Steel);
            a.Add(wheel, MotionKind.Spin, Vector3.up, -420f, 1f, "bead");
            Part(n, PrimitiveType.Cube, new Vector3(0.35f, 1.3f, 0.3f), new Vector3(0.3f, 1.0f, 0.5f), Accent);
            Part(n, PrimitiveType.Cube, new Vector3(0, 2.45f, 0.4f), new Vector3(1.6f, 0.2f, 0.7f), Steel);
            Transform lid = null;
            if (crimps)
            {
                lid = Round(n, new Vector3(-0.35f, 1.6f, 0), 0.36f, 0.04f, Steel);
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(-0.35f, 2.05f, -0.35f), new Vector3(0.2f, 0.2f, 0.4f), Warm), MotionKind.Stroke, Vector3.down, 0.3f, 1.0f, "cap");
                a.Add(Round(n, new Vector3(-0.35f, 2.2f, 0), 0.5f, 0.3f, Accent), MotionKind.Stroke, Vector3.down, 0.4f, 1.0f, "crimp");
            }
            Pass(n, t =>
            {
                groove.gameObject.SetActive(t < 0f || t > 0.2f);
                if (lid != null) lid.gameObject.SetActive(t < 0f || t > 0.6f);
            });
            Hook(n, v => groove.localScale = new Vector3(0.43f, Mathf.Lerp(0.045f, 0.015f, v.Gap), 0.43f));
        }

        void CellDryer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, 0), new Vector3(2.0f, 2.0f, 1.8f), Steel));
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.08f, 0), new Vector3(2.1f, 0.16f, 1.9f), Dark);
            var cells = new List<Renderer>();
            for (int r = 0; r < 2; r++)
            for (int c = 0; c < 4; c++)
                cells.Add(Round(n, new Vector3(-0.6f + c * 0.4f, 0.5f + r * 0.85f, 0), 0.26f, 0.55f, CanColor).GetComponent<Renderer>());
            var lamp = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0, 2.2f, -0.6f), new Vector3(1.2f, 0.1f, 0.2f), LampOff), LampOff, HeatColor(0.5f), 0.7f, "dry");
            Part(n, PrimitiveType.Cylinder, new Vector3(0.85f, 2.35f, 0.4f), new Vector3(0.4f, 0.25f, 0.4f), Accent);
            float heat = 0.5f;
            Pass(n, t =>
            {
                foreach (var r in cells)
                {
                    r.gameObject.SetActive(t >= 0f);
                    if (t >= 0f) n.SetPartColor(r, Color.Lerp(CanColor, HeatColor(heat), 0.5f * Ph(t, 0f, 0.4f)));
                }
            });
            Hook(n, v => { heat = v.Heat; lamp.On = HeatColor(v.Heat); });
        }

        void RoundFiller(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(2.0f, 0.8f, 1.8f), Dark);
            var bar = Part(n, PrimitiveType.Cube, new Vector3(-0.1f, 2.15f, 0), new Vector3(1.6f, 0.2f, 0.4f), Accent);
            a.Add(bar, MotionKind.Stroke, Vector3.down, 0.2f, 1.0f, "inject");
            for (int i = 0; i < 4; i++)
            {
                float x = -0.7f + i * 0.4f;
                Round(n, new Vector3(x, 1.08f, 0), 0.28f, 0.55f, CanColor);
                a.Add(Round(n, new Vector3(x, 1.8f, 0), 0.07f, 0.5f, Steel), MotionKind.Stroke, Vector3.down, 0.2f, 1.0f, "inject");
            }
            Part(n, PrimitiveType.Cylinder, new Vector3(0.7f, 1.7f, 0.65f), new Vector3(0.6f, 0.8f, 0.6f), Steel);
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0.7f, 2.6f, 0.65f), new Vector3(0.25f, 0.1f, 0.25f), LampOff), LampOff, Green, 0.4f, "vacuum");
            Part(n, PrimitiveType.Cube, new Vector3(1.0f, 1.2f, -0.6f), new Vector3(0.1f, 0.8f, 0.2f), LampOff);
            var gauge = Part(n, PrimitiveType.Cube, new Vector3(1.03f, 0.85f, -0.6f), new Vector3(0.1f, 0.4f, 0.16f), Blue);
            float full = 0.4f, run = -1f;
            void LayGauge()
            {
                float h = Mathf.Max(0.02f, full * (1f - 0.9f * Ph(run, 0.4f, 0.95f)));
                gauge.localScale = new Vector3(0.1f, h, 0.16f);
                gauge.localPosition = new Vector3(1.03f, 0.81f + h * 0.5f, -0.6f);
            }
            Pass(n, t => { run = t; LayGauge(); });
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                full = Mathf.Lerp(0.1f, 0.78f, v.Fill);
                LayGauge();
            });
        }

        void Finisher(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(2.0f, 0.8f, 1.8f), Dark);
            var skin = tabless ? CanColor : SleeveColor;
            var right = Round(n, new Vector3(0.55f, 1.1f, 0), 0.34f, 0.6f, CanColor);
            var left = Round(n, new Vector3(-0.45f, 1.1f, 0), 0.34f, 0.6f, skin);
            Part(n, PrimitiveType.Cube, new Vector3(0, 2.4f, 0.45f), new Vector3(1.8f, 0.2f, 0.6f), Steel);
            if (tabless)
            {
                a.Add(Round(n, new Vector3(0.55f, 1.95f, 0), 0.12f, 0.6f, Accent), MotionKind.Stroke, Vector3.down, 0.35f, 1.0f, "plug");
                a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0.55f, 1.43f, 0), new Vector3(0.1f, 0.05f, 0.1f), LampOff), LampOff, HeatColor(0.4f), 0.2f, "plug");
            }
            else
            {
                a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.55f, 1.8f, -0.4f), new Vector3(0.2f, 0.2f, 0.4f), Warm), MotionKind.Stroke, Vector3.down, 0.25f, 1.0f, "cap");
                a.Add(Round(n, new Vector3(0.55f, 2.05f, 0), 0.44f, 0.3f, Accent), MotionKind.Stroke, Vector3.down, 0.42f, 1.0f, "crimp");
                a.Add(Round(n, new Vector3(-0.45f, 2.0f, 0), 0.40f, 0.35f, SleeveColor), MotionKind.Stroke, Vector3.down, 0.5f, 1.2f, "sleeve");
            }
            // S자 통로로 나가는 셀
            a.Add(Round(n, new Vector3(-0.85f, 0.95f, -0.5f), 0.2f, 0.3f, skin), MotionKind.Slide, Vector3.forward, 0.8f, 1.0f, "out");
            var lid = Round(n, new Vector3(0.55f, 1.42f, 0), 0.26f, 0.05f, Steel);
            Pass(n, t =>
            {
                lid.gameObject.SetActive(tabless ? t < 0f || t > 0.4f : t < 0f || t > 0.2f && t < 0.65f);
                float go = t < 0f ? 1f : Ph(t, 0.50f, 0.65f);
                left.gameObject.SetActive(go > 0.99f);
                right.gameObject.SetActive(t < 0f || go < 0.99f || tabless);
            });
        }

        void RoundAging(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, 0), new Vector3(2.4f, 2.2f, 2.0f), new Color(0.55f, 0.50f, 0.70f)));
            n.AddCover(Part(n, PrimitiveType.Cube, new Vector3(0, 1.1f, -1.02f), new Vector3(1.6f, 1.6f, 0.05f), new Color(0.75f, 0.85f, 0.95f)));
            var cells = new List<Transform>();
            var shelves = new List<Transform>();
            for (int r = 0; r < 3; r++)
            {
                shelves.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 0.3f + r * 0.62f, 0), new Vector3(2.0f, 0.04f, 1.6f), Steel));
                for (int c = 0; c < 5; c++)
                    cells.Add(Round(n, new Vector3(-0.72f + c * 0.36f, 0.52f + r * 0.62f, 0), 0.22f, 0.4f, CanColor));
            }
            var homes = cells.ConvertAll(c => c.localPosition);
            float hotness = 0.5f;
            Pass(n, t =>
            {
                float slide = t < 0f ? 1f : Ph(t, 0f, 0.12f), warm = Ph(t, 0.15f, 0.22f) - Ph(t, 0.25f, 0.32f);
                foreach (var s in shelves) s.gameObject.SetActive(t >= 0f);
                for (int i = 0; i < cells.Count; i++)
                {
                    cells[i].gameObject.SetActive(t >= 0f);
                    cells[i].localPosition = homes[i] + new Vector3(0, 0, -1.2f * (1f - slide));
                    if (t >= 0f) n.SetPartColor(cells[i].GetComponent<Renderer>(), Color.Lerp(CanColor, HeatColor(hotness), 0.6f * Mathf.Max(0f, warm)));
                }
            });
            var lamps = new List<Motion>();
            for (int i = 0; i < 4; i++)
            {
                var m = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-0.6f + i * 0.4f, 2.0f, -1.05f), new Vector3(0.2f, 0.08f, 0.04f), LampOff), LampOff, HeatColor(0.5f), 1.6f, "age");
                m.Phase = i * 0.4f;
                lamps.Add(m);
            }
            a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(0.95f, 1.6f, -1.05f), new Vector3(0.12f, 0.3f, 0.04f), LampOff), LampOff, Blue, 0.9f, "wet");
            var days = Part(n, PrimitiveType.Cube, new Vector3(0, 0.22f, -1.06f), new Vector3(1.2f, 0.1f, 0.04f), Green);
            Hook(n, v =>
            {
                foreach (var m in lamps) m.On = HeatColor(v.Heat);
                hotness = v.HotHeat;
                float w = Mathf.Lerp(0.2f, 1.5f, v.Fill);
                days.localScale = new Vector3(w, 0.1f, 0.04f);
                days.localPosition = new Vector3(-0.75f + w * 0.5f, 0.22f, -1.06f);
            });
        }

        void RoundFormation(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            var cab = Part(n, PrimitiveType.Cube, new Vector3(0, 1.3f, 0), new Vector3(2.2f, 2.6f, 1.6f), Dark);
            n.AddCover(cab);
            var cells = new List<Transform>();
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 5; c++)
                cells.Add(Round(n, new Vector3(-0.72f + c * 0.36f, 0.42f + r * 0.75f, 0), 0.24f, 0.48f, CanColor));
            Pass(n, t =>
            {
                for (int i = 0; i < cells.Count; i++)
                {
                    cells[i].gameObject.SetActive(t >= 0f && t * 3.2f > (float)i / cells.Count);
                    float charged = Ph(t, 0.1f, 0.6f) - 0.8f * Ph(t, 0.6f, 0.8f) + 0.8f * Ph(t, 0.8f, 1f);
                    if (t >= 0f) n.SetPartColor(cells[i].GetComponent<Renderer>(), Color.Lerp(CanColor, Green, 0.6f * charged));
                }
            });
            for (int r = 0; r < 3; r++)
            for (int c = 0; c < 3; c++)
            {
                var lamp = Part(n, PrimitiveType.Cube, new Vector3(-0.6f + c * 0.6f, 0.6f + r * 0.75f, -0.82f), new Vector3(0.4f, 0.12f, 0.05f), LampOff);
                var m = r < 2 ? a.AddBlink(lamp, LampOff, Green, 0.8f, "charge") : a.AddBlink(lamp, LampOff, Blue, 0.8f, "discharge");
                m.Phase = c * 0.15f;
            }
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0, 0.15f, -1.3f), new Vector3(1.4f, 0.12f, 0.6f), Steel), MotionKind.Stroke, Vector3.forward, 0.5f, 1.2f, "load");
            Part(n, PrimitiveType.Cube, new Vector3(1.15f, 1.3f, -0.4f), new Vector3(0.08f, 2.0f, 0.3f), LampOff);
            var volt = Part(n, PrimitiveType.Cube, new Vector3(1.18f, 0.8f, -0.4f), new Vector3(0.08f, 1.0f, 0.24f), Green);
            var cr = cab.GetComponent<Renderer>();
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                float h = Mathf.Lerp(0.6f, 1.9f, v.Fill);
                volt.localScale = new Vector3(0.08f, h, 0.24f);
                volt.localPosition = new Vector3(1.18f, 0.32f + h * 0.5f, -0.4f);
                n.SetPartColor(cr, Color.Lerp(Dark, new Color(0.45f, 0.22f, 0.18f), v.Heat * 0.8f));
            });
        }

        void RoundTester(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            Part(n, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(3.0f, 0.9f, 1.8f), Dark);
            var cell = Round(n, new Vector3(0, 1.2f, 0), 0.32f, 0.6f, CanColor);
            var label = Part(n, PrimitiveType.Cube, new Vector3(0, 1.2f, -0.17f), new Vector3(0.16f, 0.2f, 0.02f), Green);
            a.Add(Part(n, PrimitiveType.Cube, new Vector3(0.7f, 1.3f, -0.8f), new Vector3(0.3f, 0.3f, 0.4f), Accent), MotionKind.Stroke, Vector3.forward, 0.35f, 0.9f, "grade");
            Part(n, PrimitiveType.Cube, new Vector3(-0.7f, 2.2f, 0), new Vector3(0.2f, 0.2f, 1.8f), Steel);
            a.Add(Part(n, PrimitiveType.Cylinder, new Vector3(-0.7f, 1.9f, -0.4f), new Vector3(0.25f, 0.2f, 0.25f), Steel), MotionKind.Stroke, Vector3.forward, 0.8f, 1.4f, "check");
            for (int i = 0; i < 5; i++)
            {
                var m = a.AddBlink(Part(n, PrimitiveType.Cube, new Vector3(-1.2f + i * 0.28f, 0.7f, -0.93f), new Vector3(0.2f, 0.14f, 0.05f), LampOff), LampOff, Green, 1.4f, "check");
                m.Phase = i * 0.28f;
            }
            Pass(n, t =>
            {
                float x = t < 0f ? 0f : Mathf.Lerp(1.3f, -1.2f, t);
                cell.localPosition = new Vector3(x, 1.2f, 0);
                label.localPosition = new Vector3(x, 1.2f, -0.17f);
                label.gameObject.SetActive(t < 0f || t > 0.3f);
            });
        }

        static readonly Color Copper = new Color(0.86f, 0.52f, 0.30f);
    }
}
