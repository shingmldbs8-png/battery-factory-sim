// 원통형 전반. 설비 배치, 연출용 여유와 두께는 모두 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // 무대마다 한 번만 만든다. 같은 종류의 부품을 순서대로 쓰고 남은 것만 숨긴다.
        sealed class CylinderParts
        {
            readonly P[] parts;
            int used, previous;

            public CylinderParts(int count, System.Func<P> build) => parts = Many(count, build);

            public P Put(Vector3 pos, Vector3 size, Color color, float metal = 0f)
            {
                var item = parts[used++];
                item.T.localRotation = Quaternion.identity;
                return item.Put(pos, size).Paint(color, 0.38f + metal * 0.38f, metal);
            }

            public void End()
            {
                for (int i = used; i < previous; i++) parts[i].Hide();
                previous = used;
                used = 0;
            }

            public void Init()
            {
                previous = parts.Length;
                End();
            }
        }

        sealed class CylinderRig
        {
            readonly CylinderParts blocks, drums, marks, glass, heads, rods;
            readonly CylinderParts[] all;

            public CylinderRig(Transform g, int markCount)
            {
                blocks = new CylinderParts(20, () => Block(g, "cyl_slide", FramePaint, Vector3.zero, Vector3.one));
                drums = new CylinderParts(16, () => Round(g, "cyl_roller", Steel, 0.7f, 1f, 1f));
                heads = new CylinderParts(4, () => Round(g, "cyl_head", Steel, 0.7f, 1f, 1f));
                rods = new CylinderParts(12, () => Round(g, "cyl_pin", Steel, 0.7f, 1f, 1f));
                marks = new CylinderParts(markCount, () => Box(g, Steel));
                glass = new CylinderParts(10, () => GlassBox(g, GlassTint));
                all = new[] { blocks, drums, heads, rods, marks, glass };
                foreach (var set in all) set.Init();
            }

            public void End() { foreach (var set in all) set.End(); }

            public P BlockAt(Vector3 at, Vector3 size, Color color) => blocks.Put(at, size, color);
            public P Mark(Vector3 at, Vector3 size, Color color, float metal = 0f) => marks.Put(at, size, color, metal);
            public P Pane(Vector3 at, Vector3 size, Color color) => glass.Put(at, size, color);
            public P Drum(Vector3 at, float radius, float length, Color color, float angle = 0f) =>
                drums.Put(at, new Vector3(radius * 2f, radius * 2f, length), color, 0.78f).Rot(-90, angle, 0);
            public P Pin(Vector3 at, float radius, float length, Color color) =>
                rods.Put(at, new Vector3(radius * 2f, radius * 2f, length), color, 0.8f).Rot(-90, 0, 0);
            public P Head(Vector3 at, float radius, float length) =>
                heads.Put(at, new Vector3(radius * 2f, radius * 2f, length), SteelBright, 0.84f).Rot(-90, 0, 0);

            public void Line(Vector3 a, Vector3 b, float width, Color color, float metal = 0f)
            {
                Vector3 delta = b - a;
                var line = Mark((a + b) * 0.5f, new Vector3(width, width, delta.magnitude), color, metal);
                if (line.On) line.T.localRotation = Quaternion.FromToRotation(Vector3.forward, delta);
            }

            public void Spark(Vector3 point, float progress, float size)
            {
                if (progress <= 0f || progress >= 1f) return;
                for (int i = 0; i < 7; i++)
                {
                    float a = i * 2.4f, u = Mathf.Repeat(progress * 6f + Hash(i), 1f);
                    var d = new Vector3(Mathf.Cos(a), 0.4f + Hash(i), Mathf.Sin(a)) * size;
                    Line(point + d * u, point + d * (u + 0.32f), size * (1f - u) * 0.13f, i % 2 == 0 ? Warn : Color.white);
                }
            }

            public void Laser(Vector3 point, float height, float progress)
            {
                Head(point + Vector3.up * (height + 0.12f), 0.074f, 0.24f);
                if (progress <= 0f || progress >= 1f) return;
                Line(point, point + Vector3.up * height, 0.012f, new Color(1f, 0.19f, 0.06f));
                Spark(point, progress, 0.065f);
            }
        }

        static class WindLayout
        {
            // 화면용 값: x축을 따라 공급하고 심의 앞쪽(-z)에서 물린다.
            public const int Teeth = 28, Rows = 3, Petals = 18;
            public const float StripY = 0.35f, StripLength = 2.54f, StripDepth = 0.72f, BareWidth = 0.13f;
            public const float TapeWidth = 0.125f, JawTravel = 0.62f, PickHeight = 0.33f;
        }

        CylinderRig cyFront;
        CanView[] cyRolls;
        SpiralMesh[] cySpirals, cyFeeds;
        WebPath[] cyPaths;
        readonly WinderLayout.Run[] windRuns = new WinderLayout.Run[4];
        readonly float[] windEntries = new float[4];
        P[] cySupply;
        BandMesh cathodeEdge;
        P cyBed;
        LatheMesh[] cyFolds;
        readonly Vector2[] cyFoldOuter = new Vector2[2], cyFoldInner = new Vector2[2];
        float cyLabelTurns = -1f;
        string cyTurnsLabel;

        static readonly Color WindFilm = new Color(.74f, .76f, .79f);
        static Color WindColor(int i) => i == 0 ? AnodeGray : i == 2 ? CathodeBlack : WindFilm;
        static Vector3 CyRadial(float a) => new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
        static float RollRadius(WorkpieceSpec w, in CanShape c) => Mathf.Min(w.RollMm * 0.5f, c.InnerR * 0.985f) * CanScale(w);
        static float RollCone(WorkpieceSpec w, in CanShape c) => Mathf.Min((c.RollTop - c.RollBottom) * 0.03f, w.TolMm * 1.6f) * CanScale(w);
        static float SpotSize(WorkpieceSpec w) => Mathf.Sqrt(w.WeldPct / 100f) * 0.046f;
        static float Slack(WorkpieceSpec w) => Mathf.Max(Mathf.InverseLerp(100f, 40f, w.TensionPct),
            w.Defect(w.Method) == "separator_wrinkle" ? 0.65f : 0f);

        void BuildCylinder(Transform g)
        {
            frontTools = MachineRig.Child(g, "cyf_tools");
            cyFront = new CylinderRig(frontTools, 200);
            cyBed = Block(g, "cyl_bed", BedPaint, Vector3.zero, Vector3.one);
            cyRolls = new CanView[3];
            for (int i = 0; i < cyRolls.Length; i++) cyRolls[i] = new CanView(g, "cyl_roll");
            cyFolds = new LatheMesh[WindLayout.Rows * 2];
            for (int i = 0; i < cyFolds.Length; i++) cyFolds[i] = new LatheMesh(g, "cyl_fold", StageSteel, 2);
            BuildWinder(g);
        }

        void DrawCylinder(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v)
        {
            var cycle = CylinderCycle.At(CylinderTimeline.Channel(stepId, tag), t);
            bool winding = stepId == "cyl_wind", transfer = stepId == "cyl_move" || stepId == "cyl_disc";
            if (tag != "fold") foreach (var die in cyFolds) die.On = false;
            winder.Show(winding);
            if (winding) cyBed.Hide();
            else cyBed.Put(new Vector3(0, -0.11f, 0), new Vector3(4.6f, 0.20f, 2.9f));
            frontTools.localRotation = winding ? WindTurn : Quaternion.identity;
            if (!winding) frontTools.localPosition = Vector3.zero;
            if (!transfer) foreach (var roll in cyRolls) roll.On = false;
            if (winding) DrawWind(s, w, tag, cycle);
            else if (transfer) DrawTransfer(s, w, tag, cycle);
            else DrawElectrodePair(s, w, tag, cycle);
            cyFront.End();
        }

        MachineRig winder;
        Transform windPlane, frontTools, frontChuck, rearChuck, chuckArm, tapeReel, tapeWheel;
        readonly Transform[][] windRolls = new Transform[4][];
        readonly Transform[] knives = new Transform[2], rests = new Transform[2];
        readonly P[,] knifeRods = new P[2, 4];
        readonly P[] supplyEdges = new P[2];
        P mandrel, tapeStrip, wheelLink;
        static readonly Quaternion WindTurn = Quaternion.Euler(90, 0, 0);

        void BuildWinder(Transform g)
        {
            winder = new MachineRig(g, "cyf_winder");
            winder.Mount("wind", Vector3.zero);
            windPlane = MachineRig.Child(winder.Root, "cyf_plane");
            windPlane.localRotation = WindTurn;
            cySpirals = new SpiralMesh[4];
            cyFeeds = new SpiralMesh[4];
            cyPaths = new WebPath[4];
            cySupply = Many(4, () => Model(winder.Root, "cyl_spool", StageCoat, WindFilm, .4f, 0f,
                PrimitiveType.Cylinder, Vector3.zero, Vector3.one));
            for (int i = 0; i < 4; i++)
            {
                cySpirals[i] = new SpiralMesh(windPlane, "cyl_spiral_" + i, StageCoat, WindColor(i));
                cyFeeds[i] = new SpiralMesh(windPlane, "cyl_feed_" + i, StageCoat, WindColor(i), true);
                cyPaths[i] = new WebPath();
                windRolls[i] = new Transform[WinderLayout.Count(i)];
                for (int j = 0; j < windRolls[i].Length; j++)
                {
                    Vector3 pos = WinderLayout.At(i, j).Center;
                    if (j == 0) winder.Mount("flange", pos);
                    windRolls[i][j] = winder.Mount(j == 0 ? "hub" : "guide", pos);
                }
            }
            winder.Mount("tray", new Vector3(-.45f, 1.620f, 0), -1.01f);
            for (int i = 0; i < 2; i++)
            {
                supplyEdges[i] = i == 0 ? Round(winder.Root, "cyl_pin", Copper, .58f, 1f, 1f)
                    : Model(winder.Root, "cyl_pin", StageCoat, new Color(.32f, .34f, .37f), .38f, .12f,
                        PrimitiveType.Cylinder, Vector3.zero, Vector3.one);
                float rot = i == 0 ? 180f : 0f;
                winder.Mount("drive", new Vector3(WinderLayout.Cut, i == 0 ? .74f : 2.12f, 0), rot);
                knives[i] = winder.Mount("knife", Vector3.zero, rot);
                for (int j = 0; j < 4; j++) knifeRods[i, j] = winder.Rod();
                rests[i] = winder.Mount("guide", Vector3.zero);
            }
            // 풀림 롤의 앞면에 얇은 전극 겹을 표시한다. 단위 원판과 함께 작아진다.
            cathodeEdge = new BandMesh(supplyEdges[1].T, "cyf_cathode_edge", StagePaint, 9, false);
            cathodeEdge.Shape(1, 9, .234f, .03f, .012f, -.72f, -.5f, 0, 0);
            cathodeEdge.T.localRotation = WindTurn;
            cathodeEdge.Paint(CathodeBlack, .4f, .08f);
            mandrel = winder.Rod();
            chuckArm = winder.Mount("arm", Vector3.zero);
            frontChuck = winder.Mount("chuck", Vector3.zero);
            rearChuck = winder.Mount("chuck", Vector3.zero);
            tapeReel = winder.Mount("tape", WinderLayout.Tape);
            tapeWheel = winder.Mount("press", Vector3.zero);
            wheelLink = winder.Rod();
            tapeStrip = Box(winder.Root, Gold);
        }

        void DrawWind(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            float k = CanScale(w), u = CylinderPath.Feed(s[Cy.Wind], w.SpeedPct);
            var c = CanProfile.Of(w);
            var path = WinderLayout.Display(CylinderPath.Shown(w, k), w.DiaMm <= 21f);
            float r = path.Radius(u), a = path.Angle(u), slack = Slack(w);
            float y0 = c.RollBottom*k, h = (c.RollTop-c.RollBottom)*k, mid = y0+h*.5f;
            float pack = WinderLayout.Pack(path, u);
            const float hub = WinderLayout.Hub, cut = WinderLayout.Cut;
            bool finish = tag == "finish";
            float tail = finish ? cycle.Tail : 0f, press = finish ? cycle.Blade : 0f;
            float outer = path.CoreRadius + (path.TurnsAt(u)+1f)*pack;
            var knife = new Vector2(cut, WinderLayout.CutHeight(outer, pack));
            float spin = tail > 0f ? tail*Vector2.Distance(knife, WinderLayout.Touch(knife, outer-pack*.5f).Pos)/r : 0f;
            float lead = (hub-cut)*(1f-s[Cy.Thread]);
            float travel = u*path.Length-lead;
            float release = finish ? cycle.Return : 0f;
            float cone = RollCone(w, c)*u;
            float drop = .14f*Ease(Phase(release, .55f, 1f));
            var axis = new Vector3(hub, 0, -WinderLayout.Height+drop);
            var center = new Vector3(hub, WinderLayout.Height-drop, 0);
            windPlane.localPosition = frontTools.localPosition = Vector3.back*mid;
            for (int i = 0; i < 4; i++)
            {
                bool filmLayer = (i & 1) != 0;
                float layer = WinderLayout.Layer(i);
                float width = (filmLayer ? .12f : .36f)*(1f-slack*.42f);
                // 화면용 값. 단면에서 분리막이 전극을 덮지 않게 앞뒤 끝을 거의 같은 면에 둔다.
                float inset = filmLayer ? .0005f : 0f;
                float length = h-2f*inset;
                DrawSupply(i, outer, pack, y0+inset, length, width*pack, slack, cone, travel, path.Length, lead, tail, press);
                float entry = windRuns[i].Angle;
                if (tail > 0f)
                {
                    // 잘린 쪽은 칼이 물러나도 자를 때의 접선을 따라 감긴다.
                    float radius = outer - (1f-layer)*pack;
                    var from = knife + Vector2.up*((layer-.5f)*pack);
                    var hit = WinderLayout.Touch(from, radius);
                    entry = -Mathf.Atan2(hit.Dir.y, hit.Dir.x);
                    float remaining = (1f-tail)*Vector2.Distance(from, hit.Pos);
                    var at = hit.Pos - hit.Dir*(remaining*.5f);
                    if (remaining > .0005f)
                        cyFront.Mark(new Vector3(at.x, mid+cone, -at.y), new Vector3(remaining, length, width*pack),
                            WindColor(i)).Rot(0, -entry*Mathf.Rad2Deg, 0);
                }
                windEntries[i] = entry;
                cySpirals[i].Wind(axis + Vector3.up*(y0+inset), path, u, layer, width, length, cone, spin, entry);
            }
            DrawChucks(center, path.CoreRadius, path.OuterRadius, h, a+spin, release);
            DrawCut(finish ? cycle : default, center, r, mid, pack);
            if (w.Tabless && u > 0f) DrawPetals(w, c, axis, r, 0f, a+spin);
            DrawFeedDetails(w, path, u, travel, spin, y0, h, lead, tail, pack, drop, cone);
            if (cyLabelTurns != w.Turns)
            {
                cyLabelTurns = w.Turns;
                cyTurnsLabel = $"계산한 감은 수 {w.Turns:0.0}바퀴";
            }
            Labels.Add((cyTurnsLabel, center + new Vector3(.18f, -r-.14f, -h*.5f)));
            Labels.Add(("그림은 실제보다 적게 감았어요", new Vector3(.86f, .27f, -.48f)));
            Labels.Add((finish ? "자르고 테이프로 고정" : "양극과 음극, 분리막 두 장",
                finish ? new Vector3(1.21f, 2.21f, -.32f) : new Vector3(-1.44f, 2.16f, -.61f)));
        }

        void DrawSupply(int i, float outer, float pack, float y, float h, float width, float slack, float cone,
            float travel, float length, float lead, float tail, float press)
        {
            const float cut = WinderLayout.Cut, hub = WinderLayout.Hub;
            float paid = travel + hub-cut - tail*.065f, used = paid/(length+hub-cut);
            float radius = WinderLayout.Radius(i, used);
            var run = windRuns[i] = WinderLayout.Route(cyPaths[i], i, used, width*.5f, outer, pack, press);
            float end = run.FeedEnd(lead, tail);
            cyFeeds[i].Feed(run, end, slack, y, h, width, cone, paid);
            Vector3 source = WinderLayout.At(i, 0).Center;
            float angle = WinderLayout.Spin(i, 0, paid, used);
            cySupply[i].Put(source, new Vector3(radius*2, radius*2, h)).Rot(0, 0, angle).Paint(WindColor(i), .32f);
            if ((i & 1) == 0)
                supplyEdges[i/2].Put(source-Vector3.forward*(h*.5f+.002f),
                    new Vector3(radius*1.93f, radius*1.93f, .006f)).Rot(0, 0, angle);
            for (int j = 0; j < windRolls[i].Length; j++)
                windRolls[i][j].localRotation = Quaternion.Euler(0, 0, WinderLayout.Spin(i, j, paid, used));
        }

        void DrawChucks(Vector3 center, float core, float radius, float h, float angle, float release)
        {
            float pull = Ease(Phase(release, 0f, .55f)), half = h*.5f;
            var axis = new Vector3(center.x, WinderLayout.Height, 0);
            var front = axis-Vector3.forward*(half+.089f+pull*.17f);
            // 심을 먼저 빼고 받침대의 축을 중심으로 앞 팔과 고정대를 함께 돌린다.
            var swing = Quaternion.Euler(0, 0, -52f*Ease(Phase(release, .55f, 1f)));
            var pivot = Vector3.up*.91f;
            front += swing*pivot - pivot;
            chuckArm.localRotation = swing;
            frontChuck.localPosition = front;
            rearChuck.localPosition = axis+Vector3.forward*(half+.089f+pull*.17f);
            frontChuck.localRotation = rearChuck.localRotation = Quaternion.Euler(0, 0, -angle*Mathf.Rad2Deg);
            chuckArm.localPosition = front-Vector3.forward*.115f;
            MachineRig.Connect(mandrel, axis+Vector3.forward*Mathf.Lerp(-half-.012f, half+.08f, pull),
                axis+Vector3.forward*.96f, 2f*core);
            // 받침 롤 두 개 사이에 내려놓는다.
            for (int i = 0; i < 2; i++)
            {
                float d = radius+WinderLayout.GuideRadius;
                rests[i].localPosition = axis + new Vector3((i == 0 ? -1 : 1)*d*.6f, -.14f-d*.8f, 0);
            }
        }

        void DrawFeedDetails(WorkpieceSpec w, CylinderPath path, float wound, float travel, float spin,
            float bottom, float height, float lead, float tail, float pack, float drop, float cone)
        {
            const float hub = WinderLayout.Hub;
            for (int i = 0; i < 2; i++)
            {
                bool anode = i == 0;
                float y = bottom + (anode == w.Tabless ? height : 0f);
                var run = windRuns[2*i];
                float start = run.Path.Length;
                float end = run.FeedEnd(lead, tail);
                if (!w.Tabless)
                {
                    float entry = anode ? 0f : .5f;
                    float distance = travel-path.Length*entry;
                    float layer = WinderLayout.Layer(2*i);
                    float a = windEntries[2*i] + path.Angle(wound)-path.Angle(entry)+spin;
                    float radius = path.CoreRadius+(path.TurnsAt(entry)+layer)*pack;
                    var p = new Vector3(hub, y+cone, -WinderLayout.Height+drop) + CyRadial(a)*radius;
                    if (distance < 0f)
                    {
                        float s = anode ? end : run.Length+distance;
                        if (s < start) continue;
                        var pt = run.Sample(s);
                        p = new Vector3(pt.Pos.x, y+run.Shift(s, cone), -pt.Pos.y);
                        a = -Mathf.Atan2(pt.Dir.y, pt.Dir.x);
                    }
                    cyFront.Mark(p, new Vector3(w.DiaMm*CanScale(w)*.16f, .12f, .009f), anode ? Steel : Alu, .8f)
                        .Rot(0, -a*Mathf.Rad2Deg, 0);
                    continue;
                }
                const float spacing = .055f;
                float first = (1f-w.NotchShare)*.5f;
                float exit = run.Path.StartOf(run.Path.Count-1);
                float offset = Mathf.Repeat(travel+start-exit, spacing);
                for (float s = exit+offset; s < end; s += spacing)
                {
                    float f = (travel+run.Length-s)/path.Length;
                    bool tooth = f >= first && f <= 1f-first;
                    float length = Mathf.Min(spacing*(tooth ? .80f : 1f), end-s);
                    var pt = run.Sample(s+length*.5f);
                    cyFront.Mark(new Vector3(pt.Pos.x, y+cone, -pt.Pos.y), new Vector3(length, .06f, .005f),
                        anode ? Copper : Alu, .84f).Rot(0, Mathf.Atan2(pt.Dir.y, pt.Dir.x)*Mathf.Rad2Deg, 0);
                }
            }
        }

        void DrawCut(CylinderCycle cycle, Vector3 center, float r, float mid, float pack)
        {
            const float cut = WinderLayout.Cut, hub = WinderLayout.Hub;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, mount = i == 0 ? .74f : 2.12f;
                float tip = WinderLayout.BladeHeight(i == 0 ? -1 : 1, r, pack, cycle.Blade)
                    - side*pack*.5f*Mathf.Clamp01(cycle.Change/.12f)*cycle.Blade;
                knives[i].localPosition = new Vector3(cut, tip, 0);
                for (int j = 0; j < 4; j++)
                {
                    float z = j == 0 ? -.54f : j == 1 ? .48f : j == 2 ? -.705f : .69f;
                    MachineRig.Connect(knifeRods[i,j], new Vector3(cut, mount, z),
                        new Vector3(cut, tip+side*.18f, z), j < 2 ? .048f : .024f);
                }
            }
            // 테이프는 두 롤의 외접선을 지나 누름 롤을 감싸고, 눌린 만큼만 제품에 남긴다.
            float angle = 1.03f + cycle.Fasten*.8f;
            var normal = new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0);
            Vector3 tape = WinderLayout.Tape;
            var wheel = center+normal*(r+.05f+.117f*(1f-cycle.TapePress));
            tapeWheel.localPosition = wheel;
            const float small = .05f, large = .12f;
            float paid = cycle.Fasten*r*.8f;
            tapeWheel.localRotation = Quaternion.Euler(0, 0, -paid/small*Mathf.Rad2Deg);
            tapeReel.localRotation = Quaternion.Euler(0, 0, -paid/large*Mathf.Rad2Deg);
            MachineRig.Connect(wheelLink, tape+Vector3.forward*.879f, wheel+Vector3.forward*.879f, .052f);
            var d = wheel-tape;
            float phi = Mathf.Atan2(d.y, d.x)-Mathf.Asin((large-small)/d.magnitude);
            var outward = new Vector3(-Mathf.Sin(phi), Mathf.Cos(phi), 0);
            var from = tape+outward*large;
            var to = wheel+outward*small;
            tapeStrip.Put((from+to)*.5f, new Vector3((to-from).magnitude, .007f, WindLayout.TapeWidth))
                .Rot(0, 0, phi*Mathf.Rad2Deg);
            const int steps = 12;
            float arc = (angle+Mathf.PI+phi)/steps;
            for (int i = 0; i < steps; i++)
            {
                float a = -phi+(i+.5f)*arc;
                var point = new Vector3(wheel.x, mid, -wheel.y)+CyRadial(a)*small;
                cyFront.Mark(point, new Vector3(small*arc*1.05f, WindLayout.TapeWidth, .007f), Gold)
                    .Rot(0, -a*Mathf.Rad2Deg, 0);
            }
            DrawBand(cyFront, new Vector3(hub, mid, -center.y), r, cycle.Fasten, 1.43f);
        }

        static void DrawBand(CylinderRig rig, Vector3 center, float r, float progress, float rotation)
        {
            const int pieces = 8;
            for (int i = 0; i < pieces; i++)
            {
                float u = Mathf.Clamp01(progress * pieces - i);
                if (u <= 0f) break;
                float a = (i + u * 0.5f) * 0.1f - 0.4f + rotation;
                rig.Mark(center + CyRadial(a) * (r + 0.003f), new Vector3(r * u * 0.104f, WindLayout.TapeWidth, 0.009f), Gold)
                    .Rot(0, -a * Mathf.Rad2Deg, 0);
            }
        }

        void DrawElectrodePair(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            const float y = WindLayout.StripY, length = WindLayout.StripLength, d = WindLayout.StripDepth;
            bool notch = tag == "notch";
            float offset = notch ? (0.5f - s[Cy.Notch]) * 0.52f : 0f;
            cyFront.BlockAt(new Vector3(0, y * 0.5f - 0.018f, 0), new Vector3(3.8f, y, 1.98f), HousingPaint);
            for (int i = 0; i < 2; i++)
            {
                bool cat = i == 0;
                float z = (i - 0.5f) * (d + 0.24f), x = cat ? 0f : -length * 0.32f;
                Color foil = FoilOf(cat), coat = CoatOf(cat);
                cyFront.Mark(new Vector3(offset, y - 0.009f, z), new Vector3(length, 0.018f, d), foil, 0.95f);
                if (notch)
                {
                    cyFront.Mark(new Vector3(offset, y + 0.008f, z), new Vector3(length, 0.016f, d), coat);
                    DrawNotchedEdge(w, cycle, offset, z - d * 0.5f, foil);
                }
                else
                {
                    const float gap = 0.12f;
                    float edge = length * 0.5f;
                    cyFront.Mark(new Vector3((x - gap - edge) * 0.5f, y + 0.01f, z), new Vector3(x - gap + edge, 0.02f, d), coat);
                    cyFront.Mark(new Vector3((x + gap + edge) * 0.5f, y + 0.01f, z), new Vector3(edge - x - gap, 0.02f, d), coat);
                    DrawTab(s, w, tag, cycle, x, z, cat);
                }
                Labels.Add((cat ? "양극" : "음극", new Vector3(length * 0.39f + offset, y + 0.05f, z)));
            }
            Labels.Add((notch ? "끝단을 자르는 빛" : tag == "weld" ? "탭을 누르는 혼" : "절연 테이프",
                new Vector3(0, y + 0.49f, -0.52f)));
        }

        void DrawNotchedEdge(WorkpieceSpec w, CylinderCycle cycle, float offset, float edge, Color foil)
        {
            const float length = WindLayout.StripLength, depth = WindLayout.BareWidth, y = WindLayout.StripY;
            float run = length * Mathf.Clamp01(w.NotchShare), start = offset - run * 0.5f;
            float land = (length - run) * 0.5f, pitch = run / WindLayout.Teeth;
            float z = edge - depth * 0.5f;
            for (int i = -1; i <= 1; i += 2)
                cyFront.Mark(new Vector3(offset + i * (run + land) * 0.5f, y - 0.009f, z), new Vector3(land, 0.018f, depth), foil, 0.95f);
            for (int j = 0; j < WindLayout.Teeth; j++)
            {
                float cut = Mathf.Clamp01(cycle.Change * WindLayout.Teeth - j);
                float gap = pitch * 0.17f * cut;
                cyFront.Mark(new Vector3(start + (j + 0.5f) * pitch - gap * 0.5f, y - 0.009f, z),
                    new Vector3(pitch - gap, 0.018f, depth), foil, 0.95f);
            }
            float index = Mathf.Min(WindLayout.Teeth - 1, Mathf.FloorToInt(cycle.Change * WindLayout.Teeth));
            float sweep = Mathf.PingPong(cycle.Change * WindLayout.Teeth, 1f);
            cyFront.Laser(new Vector3(start + (index + 0.915f) * pitch, y, edge - depth * sweep), 0.27f, cycle.Change);
        }

        void DrawTab(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle, float x, float z, bool cat)
        {
            const float y = WindLayout.StripY, tab = 0.018f, tapeLength = 0.33f, wheel = 0.105f;
            bool weld = tag == "weld";
            float at = z - 0.23f, rise = weld ? (1f - cycle.TabDrop) * 0.17f : 0f;
            cyFront.Mark(new Vector3(x, y + tab * 0.5f + rise, at - 0.10f), new Vector3(0.145f, tab, 0.39f), cat ? Alu : Steel, 0.8f);
            if (weld)
            {
                float bottom = y + tab + 0.38f * (1f - cycle.Reach);
                cyFront.BlockAt(new Vector3(x, bottom + 0.12f, at), new Vector3(0.18f, 0.24f, 0.18f), SteelBright);
                cyFront.Pin(new Vector3(x, bottom + 0.36f, at), 0.06f, 0.24f, ShaftSteel);
            }
            float size = SpotSize(w) * s[Cy.Tab];
            for (int j = -1; j <= 1; j++)
                cyFront.Pin(new Vector3(x, y + tab + 0.002f, at + j * 0.06f), size * 0.5f, 0.006f, Gold);
            if (w.Defect("tab_weld") == "weld_damage" && size > 0f)
                for (int j = 0; j < 9; j++)
                    cyFront.Mark(new Vector3(x, y + tab, at) + CyRadial(j * 2.4f) * (0.067f + Hash(j) * 0.04f),
                        Vector3.one * (size * 0.28f), CarbonBlack);
            if (weld) return;
            float length = tapeLength * s[Cy.Tape], left = x - tapeLength * 0.5f;
            cyFront.Pane(new Vector3(left + length * 0.5f, y + 0.027f, at), new Vector3(length, 0.008f, 0.25f), WithAlpha(Gold, 0.72f));
            cyFront.Drum(new Vector3(left + length, y + 0.031f + wheel + 0.22f * (1f - cycle.Reach), at),
                wheel, 0.25f, SteelBright).Rot(0, 0, -length / wheel * Mathf.Rad2Deg);
        }

        void DrawTransfer(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            bool pick = tag == "pick", scan = tag == "scan", weld = tag == "weld";
            var c = CanProfile.Of(w);
            float k = CanScale(w), r = RollRadius(w, c), mid = (c.RollTop + c.RollBottom) * k * 0.5f;
            float spacing = r * 2f + 0.25f, angle = s[Cy.Scan] * 2f * Mathf.PI;
            var origin = pick ? new Vector3(cycle.Carry * WindLayout.JawTravel, cycle.Lift * WindLayout.PickHeight, 0) : Vector3.zero;
            var look = CanLook.Of(s, w);
            look.Can = false;
            if (weld) look.Joined = Mathf.Max(0.001f, cycle.Approach);
            for (int i = 0; i < cyRolls.Length; i++)
            {
                if (!pick && i > 0) { cyRolls[i].On = false; continue; }
                Vector3 at = origin + Vector3.right * (i == 0 ? 0f : i == 1 ? -spacing : spacing);
                cyRolls[i].Draw(w, look, k);
                cyRolls[i].T.localPosition = at;
                cyRolls[i].T.localRotation = Quaternion.Euler(0, -angle * Mathf.Rad2Deg, 0);
                DrawBand(cyFront, at + Vector3.up * mid, r, 1f, angle);
                if (!pick) continue;
                for (int j = -1; j <= 1; j += 2)
                {
                    float x = j * (r + 0.028f + (1f - cycle.Reach) * 0.064f);
                    cyFront.BlockAt(at + new Vector3(x, mid + 0.52f, 0), new Vector3(0.056f, 0.91f, 0.16f), ShaftSteel);
                    cyFront.BlockAt(at + new Vector3(x, mid + 0.14f, 0), new Vector3(0.056f, 0.20f, 0.19f), ToolBlue);
                }
            }
            if (pick)
            {
                if (w.Tabless) DrawSeams(w, c, r, cycle, origin, true);
                cyFront.BlockAt(origin + Vector3.up * (mid + 1f), new Vector3(spacing * 3f, 0.13f, 0.24f), FramePaint);
                Labels.Add(("함께 들어요", origin + Vector3.up * (mid + 1.09f)));
                Labels.Add(("다음 자리", new Vector3(WindLayout.JawTravel, 0.06f, -r)));
            }
            else if (scan)
            {
                float height = (c.RollTop - c.RollBottom) * k;
                cyFront.BlockAt(new Vector3(-r - 0.28f, mid, -r), new Vector3(0.14f, height, 0.13f), HousingPaint);
                cyFront.Pane(new Vector3(0, mid, -r), new Vector3(2f * r + 0.43f, height, 0.04f), new Color(1f, 0.03f, 0.02f, 0.32f));
                cyFront.Line(new Vector3(0, mid - height * 0.5f, -r - 0.012f), new Vector3(0, mid + height * 0.5f, -r - 0.012f), 0.014f, Color.red);
                Labels.Add(("검사 빛", new Vector3(-r - 0.28f, mid, -r)));
                Labels.Add(("한 바퀴 회전", new Vector3(0, c.RollTop * k, 0)));
            }
            else
            {
                DrawPetals(w, c, origin, r, s[Cy.Fold], 0f);
                DrawDiscs(w, c, r, cycle, weld);
            }
        }

        void DrawPetals(WorkpieceSpec w, CanShape c, Vector3 origin, float r, float folded, float rotation)
        {
            // 노칭한 길이의 양 끝을 반지름으로 바꿔 바깥 줄부터 접는다.
            float k = CanScale(w), first = (1f - w.NotchShare) * 0.5f;
            var path = CylinderPath.Shown(w, k);
            float inner = path.Radius(first), outer = Mathf.Min(r, path.Radius(1f - first));
            if (outer <= inner) return;
            float step = (outer - inner) / WindLayout.Rows;
            for (int row = 0; row < WindLayout.Rows; row++)
            {
                float radial = outer - row * step;
                float u = Ease(Mathf.Clamp01(folded * WindLayout.Rows - row)), bend = u * Mathf.PI * 0.5f;
                for (int i = 0; i < WindLayout.Petals; i++)
                {
                    float a = rotation + (i + row * 0.5f) * Mathf.PI * 2f / WindLayout.Petals;
                    var normal = CyRadial(a);
                    for (int sign = -1; sign <= 1; sign += 2)
                    {
                        float y = sign > 0 ? c.RollTop : c.RollBottom;
                        var pivot = origin + Vector3.up * (y * k) + normal * radial;
                        var delta = (Vector3.up * (sign * Mathf.Cos(bend)) - normal * Mathf.Sin(bend)) * step;
                        var petal = cyFront.Mark(pivot + delta * 0.5f, new Vector3(radial * 5f / WindLayout.Petals, step, 0.009f),
                            sign > 0 ? Copper : Alu, 0.85f);
                        petal.Rot(sign * bend * Mathf.Rad2Deg, -a * Mathf.Rad2Deg, 0);
                    }
                }
            }
        }

        void DrawDiscs(WorkpieceSpec w, CanShape c, float r, CylinderCycle cycle, bool weld)
        {
            float k = CanScale(w), y = c.RollTop * k;
            cyBed.Put(new Vector3(0, -0.70f, 0), new Vector3(4.6f, 0.20f, 2.9f));
            if (!weld)
            {
                var path = CylinderPath.Shown(w, k);
                float first = (1f - w.NotchShare) * 0.5f;
                float outer = Mathf.Min(r, path.Radius(1f - first)), inner = path.Radius(first);
                float step = (outer - inner) / WindLayout.Rows;
                float x = outer - cycle.Change * (outer - inner);
                // 동심 고리 금형의 아래 면이 각 줄의 접히는 끝을 계속 따라간다.
                for (int row = 0; row < WindLayout.Rows; row++)
                {
                    float radial = outer - row * step;
                    float bend = Ease(Mathf.Clamp01(cycle.Change * WindLayout.Rows - row)) * Mathf.PI * 0.5f;
                    float rise = step * Mathf.Cos(bend) + (1f - cycle.Reach) * 0.20f;
                    cyFoldOuter[0] = new Vector2(radial, 0f);
                    cyFoldOuter[1] = new Vector2(radial, 0.065f);
                    cyFoldInner[0] = new Vector2(radial - step * 0.97f, 0f);
                    cyFoldInner[1] = new Vector2(radial - step * 0.97f, 0.065f);
                    for (int face = 0; face < 2; face++)
                    {
                        var die = cyFolds[row * 2 + face];
                        die.Shape((radial, step).GetHashCode(), cyFoldOuter, cyFoldInner, 2, 105f, 1f);
                        die.T.localPosition = Vector3.up * (face == 0 ? y + rise : c.RollBottom * k - rise - 0.065f);
                        die.Paint(row % 2 == 0 ? SteelBright : ShaftSteel, 0.76f, 0.8f);
                    }
                }
                Labels.Add(("바깥부터 눌러요", new Vector3(x, y + 0.17f, 0)));
                Labels.Add(("조각난 끝단", new Vector3(-r, y, 0)));
                return;
            }
            DrawSeams(w, c, r, cycle, Vector3.zero, false);
            Labels.Add(("구리 집전판", new Vector3(-r, y, 0)));
            Labels.Add(("알루미늄 집전판", new Vector3(0, c.RollBottom * k, -r)));
            Labels.Add(("용접선", new Vector3(r * 0.66f, y + 0.03f, 0)));
        }

        void DrawSeams(WorkpieceSpec w, CanShape c, float r, CylinderCycle cycle, Vector3 origin, bool done)
        {
            float k = CanScale(w), y = c.RollTop * k, core = w.CoreMm * k * 0.5f;
            const int seams = 24;
            float size = SpotSize(w) * 0.36f;
            for (int sign = -1; sign <= 1; sign += 2)
            {
                float surface = (sign > 0 ? y : c.RollBottom * k) + sign * (c.Dia * 0.018f * k + 0.004f);
                Vector3 tip = origin + Vector3.up * surface + CyRadial(0f) * Mathf.Lerp(core, r, 0.37f);
                for (int j = 0; j < seams; j++)
                {
                    float u = done ? 1f : Mathf.Clamp01(cycle.Change * seams - j);
                    if (u <= 0f) break;
                    var next = origin + Vector3.up * surface + CyRadial((j + 1) * Mathf.PI * 2f / seams) * Mathf.Lerp(core, r, j % 2 == 0 ? 0.77f : 0.37f);
                    var end = Vector3.Lerp(tip, next, u);
                    cyFront.Line(tip, end, size, Gold, 0.68f);
                    tip = end;
                }
                if (cycle.Change > 0f && !done && w.Defect("tab_weld") == "weld_damage")
                    for (int i = 0; i < 7; i++)
                        cyFront.Mark(tip + CyRadial(i * 2.4f) * (size * (1f + Hash(i))), Vector3.one * size * 0.58f, CarbonBlack);
                if (done) continue;
                if (sign > 0) cyFront.Laser(tip, 0.22f + (1f - cycle.Reach) * r, cycle.Change);
                else if (cycle.Working) cyFront.Line(tip, tip - Vector3.up * 0.25f, 0.012f, Color.red);
            }
        }

        static Pose CylinderPose(string stepId, string tag, WorkpieceSpec w)
        {
            float d = w.DiaMm * CanScale(w);
            if (tag == "pick") return new Pose(0.31f, 1.02f, 0, -4, 13, 4.02f + 2.88f * d);
            switch (stepId)
            {
                case "cyl_tab": return new Pose(0, 0.38f, 0, -6, 51, 5.15f);
                case "cyl_notch": return new Pose(0, 0.38f, 0, -2, 51, 5.73f);
                case "cyl_wind": return new Pose(-.13f, 1.34f, 0, -10, 8, 6.15f + .1f*d);
                case "cyl_disc": return new Pose(0, 0.83f, 0, -12, 42, 4.2f + d);
                default: return new Pose(0, 0.74f, 0, -12, 18, 3.6f + d);
            }
        }

        void DisposeCylinderScenes()
        {
            cathodeEdge?.Dispose();
            if (cyFolds != null) foreach (var die in cyFolds) die.Dispose();
            if (cyRolls != null) foreach (var roll in cyRolls) roll.Dispose();
            if (cySpirals != null) foreach (var mesh in cySpirals) mesh.Dispose();
            if (cyFeeds != null) foreach (var mesh in cyFeeds) mesh.Dispose();
        }
    }
}
