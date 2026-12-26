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
            Inserter("cyl_insert", tabless ? "캔 삽입·단자 용접기" : "캔 삽입·바닥 용접기", new Vector3(x[3], 0, 0), tabless);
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

        // 치수와 이동 거리는 모두 라인 화면용 값이다.
        void CylPrep(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s*.703f;
                Drum(n, x, 1.12f, .38f, .119f, .82f, Steel);
                a.Add(ElectrodeDrum(n, x, 1.12f, -.133f, .40f, .73f, tabless ? AnodeFoil : CathodeFoil),
                    MotionKind.Spin, Vector3.up, 140f);
                Drum(n, x, 1.12f, -.53f, .14f, .071f, Gunmetal);
            }
            LineBox(n, 0, 1.32f, -.07f, 1.41f, .026f, .63f, Slurry);
            LineBox(n, 0, 1.32f, -.455f, 1.41f, FoilLook.Line, .14f, tabless ? AnodeFoil : CathodeFoil);
            LineBox(n, 0, 1.036f, -.075f, .90f, .552f, .55f, Backplate);
            Transform mark;
            if (tabless)
            {
                // 레이저 머리와 빛줄기가 한 이송대에 붙어 가로 레일을 따른다.
                LineBox(n, 0, 1.94f, .66f, 1.52f, .18f, .27f, Steel);
                LineBox(n, 0, 1.94f, .518f, 1.51f, .046f, .02f, Gunmetal);
                var slide = LineBox(n, -.10f, 1.94f, .033f, .24f, .20f, 1.06f, Dark);
                var lens = Round(n, new Vector3(-.10f, 1.76f, -.455f), .185f, .20f, Alloy);
                var ray = Round(n, new Vector3(-.10f, 1.497f, -.455f), .032f, .335f, Red);
                lens.SetParent(slide, true);
                ray.SetParent(slide, true);
                a.AddBlink(ray, Red, new Color(1f, .8f, .8f), .2f, "notch");
                a.Add(slide, MotionKind.Stroke, Vector3.right, .4f, .8f, "notch");
                mark = LineMesh(n, "notch_black", Gunmetal);
                if (mark == null) mark = LineBox(n, .29f, 1.337f, -.455f, .48f, .018f, .085f, Dark);
                LineBox(n, .13f, .91f, -.38f, .78f, .30f, .33f, Gunmetal);
            }
            else
            {
                var horn = LineHead(n, -.19f, 1.748f, .35f, "weld", 1.1f);
                LineBox(n, -.19f, 1.721f, -.26f, .16f, .055f, .38f, Alloy).SetParent(horn, true);
                var tape = LineHead(n, .31f, 1.832f, .40f, "tape", 1.1f);
                Drum(n, .31f, 1.832f, -.31f, .196f, .32f, Amber).SetParent(tape, true);
                mark = LineBox(n, -.19f, 1.342f, -.38f, .13f, .018f, .50f, Alloy);
            }
            Pass(n, t => mark.gameObject.SetActive(t < 0f || t > .3f));
        }

        static void LayWeb(Transform web, Vector2 start, Vector2 end)
        {
            var delta = end-start;
            web.localPosition = (Vector3)((end+start)*.5f)+Vector3.forward*.075f;
            web.localScale = new Vector3(delta.magnitude, .014f, .67f);
            web.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x)*Mathf.Rad2Deg);
        }

        void Winder(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            var centers = new[] { new Vector2(-.70f, 2.015f), new Vector2(-.73f, 1.64f),
                new Vector2(-.73f, 1.255f), new Vector2(-.10f, .98f) };
            var exits = new[] { new Vector2(.073f, 1.89f), new Vector2(-.73f, 1.788f),
                new Vector2(.073f, 1.456f), new Vector2(.001f, .87f) };
            var colors = new[] { RollColor, CathodeFoil, RollColor, AnodeFoil };
            var feeds = new Transform[4];
            bool model = LineMesh(n, "web_iron", Dark) != null;
            if (model)
            {
                LineMesh(n, "web_steel", Alloy);
                LineMesh(n, "web_black", Gunmetal);
                LineMesh(n, "web_film", RollColor);
            }
            else
            {
                for (int s = -1; s <= 1; s += 2)
                {
                    var prev = s > 0 ? new Vector2(-.70f, 2.165f) : new Vector2(-.73f, 1.105f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -.392f+.155f*i, y = (s > 0 ? 2.10f : 1.25f)-s*.164f*(i%2);
                        Drum(n, x, y, .213f, .086f, 1.14f, Steel);
                        var next = new Vector2(x, y+s*(i%2 == 0 ? .046f : -.046f));
                        LayWeb(LineBox(n, 0, 0, 0, 1, 1, 1, RollColor), prev, next);
                        prev = next;
                    }
                }
            }
            for (int i = 0; i < 4; i++)
            {
                var at = centers[i];
                if (!model) Drum(n, at.x, at.y, .60f, .15f, .40f, Steel);
                var source = i % 2 == 0 ? Drum(n, at.x, at.y, .075f, .30f, .77f, colors[i])
                    : ElectrodeDrum(n, at.x, at.y, .075f, .30f, .77f, colors[i]);
                a.Add(source, MotionKind.Spin, Vector3.up, 150f, 1f, "wind");
                feeds[i] = LineBox(n, 0, 0, .075f, 1, .018f, .67f, i % 2 == 0 ? colors[i] : Slurry);
            }
            var roll = Drum(n, .53f, 1.62f, .075f, .5f, .77f, RollColor);
            roll.name = LinePrefix+"cell";
            a.Add(roll, MotionKind.Spin, Vector3.up, 420f, 1f, "wind");
            var pin = Drum(n, .53f, 1.62f, .17f, .097f, 1.23f, Gunmetal);
            a.Add(pin, MotionKind.Spin, Vector3.up, 420f, 1f, "thread");
            var knife = LineHead(n, .247f, 2.035f, .20f, "finish");
            LineBox(n, .247f, 1.998f, .055f, .047f, .08f, .68f, Alloy).SetParent(knife, true);
            Transform picked = null;
            if (!tabless)
            {
                // 검사 카메라와 집게는 앞쪽의 별도 레일에 놓는다.
                LineBox(n, .49f, .825f, -.60f, .78f, .13f, .47f, Steel);
                picked = Product(n, .53f, 1.105f, -.61f, .26f, .43f, RollColor);
                LineBox(n, .145f, .937f, -.61f, .097f, .35f, .14f, Gunmetal);
                var lens = LineBox(n, .145f, 1.12f, -.61f, .185f, .174f, .20f, LampOff);
                a.AddBlink(lens, LampOff, Red, .5f, "scan");
                a.Add(LineBox(n, .315f, 1.12f, -.61f, .23f, .021f, .021f, Red),
                    MotionKind.Stroke, Vector3.right, .021f, .8f, "scan");
                LineBox(n, .841f, 1.22f, -.61f, .072f, .91f, .10f, Steel);
                a.Add(LineBox(n, .657f, 1.562f, -.61f, .425f, .085f, .143f, Dark),
                    MotionKind.Stroke, Vector3.down, .20f, 1.2f, "pick");
            }
            Pass(n, t =>
            {
                float f = t < 0f ? 1f : Ph(t, .1f, tabless ? .9f : .62f);
                float d = Mathf.Sqrt(Mathf.Lerp(.02f, .25f, f));
                roll.localScale = new Vector3(d, .385f, d);
                for (int i = 0; i < 4; i++)
                {
                    // 마지막 안내 롤에서 각 층까지의 접선으로 감는 지름을 따라간다.
                    var center = new Vector2(.53f, 1.62f);
                    var axis = center-exits[i];
                    float radius = d*.5f-.014f*i;
                    float angle = Mathf.Atan2(axis.y, axis.x)+Mathf.Asin(radius/axis.magnitude);
                    var end = center + new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle))*radius;
                    LayWeb(feeds[i], exits[i], end);
                }
                if (picked != null) picked.gameObject.SetActive(t < 0f || t > .75f);
            });
            Hook(n, v => a.Rate = v.Rate);
        }

        void DiscWelder(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            Round(n, new Vector3(-.30f, .83f, ToolZ), .72f, .14f, Gunmetal);
            Product(n, -.30f, 1.225f, ToolZ, .60f, .65f, RollColor);
            foreach (float y in new[] { .97f, 1.48f })
                Round(n, new Vector3(-.30f, y, ToolZ), .606f, .085f, SleeveColor);
            var disc = Round(n, new Vector3(-.30f, 1.57f, ToolZ), .58f, .04f, Copper);
            var die = LineHead(n, -.30f, 1.98f, 0, "fold");
            var face = Round(n, new Vector3(-.30f, 1.94f, ToolZ), .39f, .08f, Steel);
            face.SetParent(die, true);
            a.Add(face, MotionKind.Spin, Vector3.up, 180f, 1f, "fold");
            LineHead(n, .18f, 1.94f, 0, "weld");
            var beam = LineBox(n, .01f, 1.765f, ToolZ, .022f, .49f, .022f, Red);
            beam.localRotation = Quaternion.Euler(0, 0, -44f);
            a.AddBlink(beam, Red, new Color(1f, .80f, .8f), .2f, "weld");
            var pick = LineHead(n, .61f, 1.88f, .35f, "pick", 1.2f);
            LineBox(n, .61f, 1.845f, ToolZ, .36f, .08f, .27f, Dark).SetParent(pick, true);
            Round(n, new Vector3(.61f, .805f, ToolZ), .48f, .09f, Steel);
            Product(n, .61f, 1.17f, ToolZ, .37f, .64f, RollColor);
            Pass(n, t =>
            {
                // 접기 도구가 올라간 뒤 같은 축으로 집전판을 내려놓는다.
                float fold = Ph(t, .03f, .16f)-Ph(t, .23f, .35f);
                float drop = t < 0f ? 1f : Ph(t, .35f, .5f);
                float press = t < 0f ? 0f : drop-Ph(t, .50f, .59f);
                die.localPosition = new Vector3(-.30f, 1.98f-.35f*fold-.31f*press, ToolZ);
                disc.gameObject.SetActive(t < 0f || t >= .35f);
                disc.localPosition = new Vector3(-.30f, 1.88f-.31f*drop, ToolZ);
                beam.gameObject.SetActive(t < 0f || t >= .5f);
            });
        }

        void Inserter(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            var plate = Round(n, new Vector3(0, .81f, ToolZ), 1.56f, .10f, Steel);
            a.Add(plate, MotionKind.Spin, Vector3.up, 40f, 1f, "insert");
            Round(n, new Vector3(0, .935f, ToolZ), .71f, .15f, Dark);
            for (int i = 0; i < 6; i++)
            {
                float q = i*Mathf.PI/3f;
                float x = .56f*Mathf.Cos(q), z = ToolZ+.54f*Mathf.Sin(q);
                Round(n, new Vector3(x, 1.135f, z), .30f, .55f, CanColor).name =
                    i == 0 || i == 3 ? LinePrefix+"cell" : LinePrefix+"queue";
                Round(n, new Vector3(x, 1.412f, z), .244f, .009f, Dark);
            }
            var roll = Round(n, new Vector3(-.56f, 1.75f, ToolZ), .239f, .50f, RollColor);
            var push = LineHead(n, -.56f, 2.10f, 0, "insert");
            Round(n, new Vector3(-.56f, .87f, ToolZ), .37f, .027f, Dark);
            var welder = LineHead(n, .56f, 2.02f, .36f, "weld");
            Round(n, new Vector3(.56f, 1.875f, ToolZ), .074f, .29f, Copper).SetParent(welder, true);
            if (tabless) Round(n, new Vector3(.56f, 1.433f, ToolZ), .25f, .04f, Alloy);
            var spot = Round(n, new Vector3(.56f, tabless ? 1.465f : 1.429f, ToolZ), .115f, .025f, Copper);
            Pass(n, t =>
            {
                spot.gameObject.SetActive(t > .75f);
                float down = t < 0f ? .3f : Ph(t, .1f, .5f);
                float y = Mathf.Lerp(1.85f, 1.11f, down);
                roll.localPosition = new Vector3(-.56f, y, ToolZ);
                push.localPosition = new Vector3(-.56f, y+.25f+.74f*Ph(t, .50f, .60f), ToolZ);
            });
        }

        void Beader(string id, string title, Vector3 p, bool crimps)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            // 대표 구성. 뒤쪽 공급 레일과 두 받침 롤, 오른쪽에서 함께 들어오는 포크와 홈 롤러.
            LineBox(n, 0, .814f, .39f, 1.82f, .108f, .40f, Steel);
            for (int i = 0; i < 4; i++)
                Round(n, new Vector3(-.68f+i*.432f, 1.158f, .39f), .30f, .58f, CanColor);
            Round(n, new Vector3(-.35f, .807f, ToolZ), .56f, .094f, Gunmetal);
            var can = Product(n, -.35f, 1.229f, ToolZ, .42f, .75f, CanColor);
            a.Add(can, MotionKind.Spin, Vector3.up, 360f, 1f, "bead");
            for (int s = -1; s <= 1; s += 2)
            {
                float z = ToolZ+s*.147f;
                Round(n, new Vector3(-.60f, 1.095f, z), .081f, .67f, Dark);
                Round(n, new Vector3(-.60f, 1.26f, z), .158f, .39f, Steel);
            }
            var groove = Round(n, new Vector3(-.35f, 1.46f, ToolZ), .43f, .05f, Gunmetal);
            LineBox(n, .76f, 1.11f, ToolZ, .21f, .70f, .34f, Dark);
            LineBox(n, .525f, 1.46f, ToolZ, .78f, .089f, .14f, Alloy);
            LineBox(n, .76f, 1.46f, ToolZ, .285f, .31f, .36f, Gunmetal);
            var slide = LineBox(n, .41f, 1.46f, ToolZ, .19f, .355f, .26f, Backplate);
            a.Add(slide, MotionKind.Stroke, Vector3.left, .10f, 1f, "bead");
            foreach (float y in new[] { 1.31f, 1.61f })
                LineBox(n, .25f, y, ToolZ, .38f, .057f, .14f, Steel).SetParent(slide, true);
            Round(n, new Vector3(.115f, 1.46f, ToolZ), .075f, .36f, Gunmetal).SetParent(slide, true);
            var wheel = Round(n, new Vector3(.115f, 1.46f, ToolZ), .32f, .075f, Alloy);
            wheel.SetParent(slide, true);
            a.Add(wheel, MotionKind.Spin, Vector3.up, -420f, 1f, "bead");
            Transform lid = null;
            var head = LineHead(n, -.35f, crimps ? 2.10f : 1.704f, crimps ? .38f : 0, "crimp");
            Round(n, head.localPosition-Vector3.up*.05f, crimps ? .47f : .37f, .10f, Steel).SetParent(head, true);
            if (crimps)
            {
                lid = Round(n, new Vector3(-.35f, 1.624f, ToolZ), .36f, .04f, Alloy);
                var arm = LineBox(n, -.66f, 1.86f, ToolZ, .37f, .081f, .183f, Dark);
                LineBox(n, -.83f, 1.41f, ToolZ, .079f, 1.30f, .082f, Alloy);
                a.Add(arm, MotionKind.Stroke, Vector3.down, .21f, 1f, "cap");
            }
            Pass(n, t =>
            {
                groove.gameObject.SetActive(t < 0f || t > .2f);
                if (lid != null) lid.gameObject.SetActive(t < 0f || t > .6f);
            });
            Hook(n, v => groove.localScale = new Vector3(.43f, Mathf.Lerp(.045f, .015f, v.Gap), .43f));
        }

        void CellDryer(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n, "dry", 2.10f, .22f, 2.22f, 1.9f);
            // 대표 구성. 열판과 선반은 문을 열어도 그대로 남아 있다.
            var cells = new List<Renderer>();
            for (int r = 0; r < 2; r++)
            {
                float floor = .29f+r*.85f;
                Shelf(n, floor, 1.91f);
                LineBox(n, 0, floor+.32f, .665f, 1.78f, .57f, .13f, Gunmetal);
                for (int i = 0; i < 3; i++)
                    LineBox(n, 0, floor+.13f+i*.176f, .587f, 1.68f, .049f, .036f, new Color(.76f, .21f, .086f));
                for (int c = 0; c < 4; c++)
                    cells.Add(Product(n, -.6f+c*.4f, floor+.275f, -.50f, .26f, .55f, CanColor).GetComponent<Renderer>());
            }
            var lamp = a.AddBlink(LineBox(n, 0, 2.16f, -.99f, 1.2f, .08f, .04f, LampOff),
                LampOff, HeatColor(.5f), .7f, "dry");
            float heat = .5f;
            Pass(n, t =>
            {
                foreach (var r in cells)
                    n.SetPartColor(r, Color.Lerp(CanColor, HeatColor(heat), .5f*Ph(t, 0f, .4f)));
            });
            Hook(n, v => { heat = v.Heat; lamp.On = HeatColor(v.Heat); });
        }

        void RoundFiller(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            // 대표 구성. 안내 축에 걸린 가로대와 네 노즐이 함께 이동한다.
            LineBox(n, -.10f, .81f, ToolZ, 1.64f, .10f, .52f, Dark);
            var bar = LineBox(n, -.10f, 2.15f, ToolZ, 1.60f, .16f, .27f, Backplate);
            a.Add(bar, MotionKind.Stroke, Vector3.down, .20f, 1f, "inject");
            foreach (float x in new[] { -.845f, .645f })
                Round(n, new Vector3(x, 1.55f, ToolZ+.096f), .062f, 1.58f, Alloy);
            for (int i = 0; i < 4; i++)
            {
                float x = -.7f+i*.4f;
                Product(n, x, 1.135f, ToolZ, .28f, .55f, CanColor);
                Round(n, new Vector3(x, 1.84f, ToolZ), .068f, .46f, Alloy).SetParent(bar, true);
                Round(n, new Vector3(x, 1.998f, ToolZ), .143f, .16f, Gunmetal).SetParent(bar, true);
                LineBox(n, x, 2.132f, .086f, .056f, .069f, .532f, Steel).SetParent(bar, true);
            }
            LineBox(n, -.10f, 2.132f, .35f, 1.4f, .08f, .11f, Steel).SetParent(bar, true);
            Round(n, new Vector3(.55f, 1.535f, .46f), .49f, 1.55f, Steel);
            var vacuum = LineBox(n, -.10f, 2.15f, -.325f, .26f, .075f, .038f, LampOff);
            vacuum.SetParent(bar, true);
            a.AddBlink(vacuum, LampOff, Green, .4f, "vacuum");
            LineBox(n, .835f, 1.205f, -.29f, .16f, .89f, .19f, Gunmetal);
            var gauge = LineBox(n, .835f, 1f, -.396f, .11f, .40f, .04f, Blue);
            float full = .4f, run = -1f;
            void LayGauge()
            {
                float h = Mathf.Max(.02f, full*(1f-.9f*Ph(run, .4f, .95f)));
                gauge.localScale = new Vector3(.11f, h, .04f);
                gauge.localPosition = new Vector3(.835f, .81f+h*.5f, -.396f);
            }
            Pass(n, t => { run = t; LayGauge(); });
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                full = Mathf.Lerp(.1f, .78f, v.Fill);
                LayGauge();
            });
        }

        void Finisher(string id, string title, Vector3 p, bool tabless)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n);
            var skin = tabless ? CanColor : SleeveColor;
            LineBox(n, 0, .80f, ToolZ, 1.57f, .08f, .55f, Steel);
            var right = Product(n, .49f, 1.14f, ToolZ, .34f, .60f, CanColor);
            var left = Product(n, -.38f, 1.14f, ToolZ, .34f, .60f, CanColor);
            Transform laser = null, head = null, tube = null;
            if (tabless)
            {
                var pin = LineHead(n, .49f, 2.04f, .35f, "plug");
                Round(n, new Vector3(.49f, 1.945f, ToolZ), .076f, .19f, Steel).SetParent(pin, true);
                LineHead(n, -.04f, 1.95f, 0, "plug");
                laser = LineBox(n, .225f, 1.72f, ToolZ, .022f, .70f, .022f, Red);
                laser.localRotation = Quaternion.Euler(0, 0, 49f);
                laser.name = LinePrefix+"plug_beam";
                a.AddBlink(laser, Red, new Color(1f, .8f, .8f), .2f, "plug");
            }
            else
            {
                LineBox(n, .10f, 1.41f, ToolZ, .075f, 1.30f, .10f, Steel);
                a.Add(LineBox(n, .233f, 1.767f, ToolZ, .34f, .077f, .16f, Gunmetal),
                    MotionKind.Stroke, Vector3.down, .25f, 1f, "cap");
                var press = LineHead(n, .49f, 2.06f, .42f, "crimp");
                Round(n, new Vector3(.49f, 1.985f, ToolZ), .44f, .15f, Steel).SetParent(press, true);
                // 공급 롤은 단계 속도를 따르고, 도구와 튜브는 같은 진행률로 한 번만 내려간다.
                head = LineHead(n, -.38f, 1.94f, 0, "sleeve");
                tube = Round(n, left.localPosition, .40f, .35f, SleeveColor);
                tube.name = LinePrefix+"wrap";
                var supply = Drum(n, -.68f, 2.06f, .45f, .37f, .68f, SleeveColor);
                a.Add(supply, MotionKind.Spin, Vector3.up, 150f, 1.2f, "sleeve");
                Drum(n, -.68f, 2.06f, .09f, .11f, .06f, Steel);
            }
            LineBox(n, -.84f, .80f, 0, .27f, .08f, 1.35f, Dark);
            a.Add(Round(n, new Vector3(-.84f, .99f, -.50f), .20f, .30f, skin), MotionKind.Slide, Vector3.forward, .8f, 1f, "out");
            var lid = Round(n, new Vector3(.49f, 1.465f, ToolZ), tabless ? .108f : .26f, .05f, tabless ? Copper : Steel);
            // 두 공정 모두 첫 단계에서 작업하고 다음 단계에서 내보낸다.
            var range = PassRange(tabless ? "cyl_plug" : "cyl_sleeve");
            float end = Mathf.Lerp(range.from, range.to, .5f);
            Pass(n, t =>
            {
                bool idle = t < 0f;
                float progress = Ph(t, range.from, end);
                if (tabless)
                {
                    var plug = CylinderCycle.At(Cy.Plug, progress);
                    lid.gameObject.SetActive(idle || progress >= plug.Touch);
                    laser.gameObject.SetActive(!idle && plug.Working);
                    left.gameObject.SetActive(idle || t >= .65f);
                    return;
                }

                bool ready = idle || t >= range.from;
                right.gameObject.SetActive(idle || !ready);
                lid.gameObject.SetActive(idle || !ready && t > .2f);
                left.gameObject.SetActive(ready);
                tube.gameObject.SetActive(ready);
                // 화면용 값. 튜브 아래가 캔에 닿으면 펼치고, 줄인 뒤에는 빈 도구만 올린다.
                var sleeve = CylinderCycle.At(Cy.Sleeve, idle ? 1f : progress);
                float top = 1.94f-.15f*sleeve.Approach-.34f*sleeve.Change;
                float bottom = 1.59f-.15f*sleeve.Approach-.59f*sleeve.Change;
                float dia = Mathf.Lerp(.40f, .354f, sleeve.Change);
                tube.localPosition = new Vector3(-.38f, (top+bottom)*.5f, ToolZ);
                tube.localScale = new Vector3(dia, (top-bottom)*.5f, dia);
                float lift = idle ? 1f : Ph(progress, sleeve.End, 1f);
                head.localPosition = new Vector3(-.38f, Mathf.Lerp(top, 1.94f, lift), ToolZ);
            });
        }

        void RoundAging(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n, "age", 2.40f, .28f, 2.36f, 2f);
            var cells = new List<Renderer>();
            var shelves = new List<Transform>();
            for (int r = 0; r < 3; r++)
            {
                float floor = .35f+r*.62f;
                var shelf = Shelf(n, floor, 2f);
                shelves.Add(shelf);
                for (int c = 0; c < 5; c++)
                {
                    var cell = Product(n, -.72f+c*.36f, floor+.20f, -.54f, .22f, .4f, CanColor);
                    cell.SetParent(shelf, true);
                    cells.Add(cell.GetComponent<Renderer>());
                }
            }
            float hotness = .5f;
            Pass(n, t =>
            {
                float slide = t < 0f ? 1f : Ph(t, 0f, .12f);
                float warm = Ph(t, .15f, .22f)-Ph(t, .25f, .32f);
                foreach (var shelf in shelves)
                    shelf.localPosition = new Vector3(0, shelf.localPosition.y, -1.2f*(1f-slide));
                foreach (var r in cells)
                    n.SetPartColor(r, Color.Lerp(CanColor, HeatColor(hotness), .6f*Mathf.Max(0f, warm)));
            });
            var lamps = new List<Motion>();
            for (int i = 0; i < 4; i++)
            {
                var m = a.AddBlink(LineBox(n, -.6f+i*.4f, 2.30f, -1.05f, .20f, .08f, .043f, LampOff),
                    LampOff, HeatColor(.5f), 1.6f, "age");
                m.Phase = i*.4f;
                lamps.Add(m);
            }
            a.AddBlink(LineBox(n, -1.10f, 1.82f, -1.09f, .12f, .30f, .04f, LampOff), LampOff, Blue, .9f, "wet");
            LineBox(n, 0, .16f, -1.015f, 1.55f, .145f, .05f, Gunmetal);
            var days = LineBox(n, 0, .16f, -1.05f, 1.2f, .10f, .04f, Green);
            Hook(n, v =>
            {
                foreach (var m in lamps) m.On = HeatColor(v.Heat);
                hotness = v.HotHeat;
                float w = Mathf.Lerp(.2f, 1.5f, v.Fill);
                days.localScale = new Vector3(w, .10f, .04f);
                days.localPosition = new Vector3(-.75f+w*.5f, .16f, -1.05f);
            });
        }

        void RoundFormation(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n, "charge", 2.20f, .18f, 2.60f, 1.60f);
            var bus = LineBox(n, 0, 1.31f, .56f, 1.94f, 2.23f, .25f, Dark).GetComponent<Renderer>();
            var cells = new List<Renderer>();
            for (int r = 0; r < 3; r++)
            {
                float floor = .25f+r*.75f;
                Shelf(n, floor, 2f);
                for (int c = 0; c < 5; c++)
                    cells.Add(Product(n, -.72f+c*.36f, floor+.24f, -.51f, .24f, .48f, CanColor).GetComponent<Renderer>());
                for (int c = 0; c < 3; c++)
                {
                    var lamp = LineBox(n, -.6f+c*.6f, floor-.039f, -.716f, .40f, .084f, .05f, LampOff);
                    var m = r < 2 ? a.AddBlink(lamp, LampOff, Green, .8f, "charge") : a.AddBlink(lamp, LampOff, Blue, .8f, "discharge");
                    m.Phase = c*.15f;
                }
            }
            Pass(n, t =>
            {
                float charged = Ph(t, .1f, .6f)-.8f*Ph(t, .6f, .8f)+.8f*Ph(t, .8f, 1f);
                for (int i = 0; i < cells.Count; i++)
                {
                    cells[i].gameObject.SetActive(t < 0f || t*3.2f > (float)i/cells.Count);
                    n.SetPartColor(cells[i], Color.Lerp(CanColor, Green, .6f*charged));
                }
            });
            a.Add(LineBox(n, 0, .135f, -1.10f, 1.40f, .09f, .66f, Steel), MotionKind.Stroke, Vector3.forward, .5f, 1.2f, "load");
            LineBox(n, -.995f, 1.30f, -.94f, .126f, 2.05f, .145f, Gunmetal);
            var volt = LineBox(n, -.995f, .82f, -1.02f, .092f, 1f, .04f, Green);
            Hook(n, v =>
            {
                a.Rate = v.Rate;
                float h = Mathf.Lerp(.6f, 1.9f, v.Fill);
                volt.localScale = new Vector3(.092f, h, .04f);
                volt.localPosition = new Vector3(-.995f, .32f+h*.5f, -1.02f);
                n.SetPartColor(bus, Color.Lerp(Dark, new Color(.45f, .22f, .18f), v.Heat*.8f));
            });
        }

        void RoundTester(string id, string title, Vector3 p)
        {
            var n = Node(id, title, p);
            var a = Anim(n);
            LineCabinet(n, "test", 3f, .84f, 2.33f);
            LineBox(n, 0, .87f, 0, 2.94f, .06f, .54f, Belt);
            foreach (float z in new[] { -.30f, .30f })
                LineBox(n, 0, .92f, z, 2.94f, .04f, .046f, Alloy);
            var cell = Product(n, 0, 1.2f, 0, .32f, .6f, CanColor);
            var label = LineBox(n, 0, 1.2f, -.17f, .16f, .20f, .02f, Green);
            LineBox(n, .70f, .953f, -.78f, .26f, .226f, .19f, Dark);
            LineBox(n, .70f, 1.057f, -.61f, .11f, .086f, .58f, Alloy);
            a.Add(LineBox(n, .70f, 1.057f, -.724f, .27f, .19f, .28f, Gunmetal),
                MotionKind.Stroke, Vector3.forward, .35f, .9f, "grade");
            LineBox(n, -.70f, 2.12f, .096f, .184f, .15f, 1.40f, Steel);
            var sensor = LineBox(n, -.70f, 2.024f, -.40f, .31f, .20f, .32f, Gunmetal);
            Round(n, new Vector3(-.70f, 1.805f, -.40f), .23f, .25f, Alloy).SetParent(sensor, true);
            a.Add(sensor, MotionKind.Stroke, Vector3.forward, .80f, 1.4f, "check");
            for (int i = 0; i < 5; i++)
            {
                var m = a.AddBlink(LineBox(n, -1.2f+i*.28f, .69f, -.927f, .20f, .14f, .067f, LampOff),
                    LampOff, Green, 1.4f, "check");
                m.Phase = i*.28f;
            }
            Pass(n, t =>
            {
                float x = t < 0f ? 0f : Mathf.Lerp(1.3f, -1.2f, t);
                cell.localPosition = new Vector3(x, 1.2f, 0);
                label.localPosition = new Vector3(x, 1.2f, -.17f);
                label.gameObject.SetActive(t < 0f || t > .3f);
            });
        }

        static readonly Color Copper = new Color(.86f, .52f, .30f);
    }
}
