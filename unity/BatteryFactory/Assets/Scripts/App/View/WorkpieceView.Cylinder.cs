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
        BandMesh cathodeEdge, anodeEdge;
        LatheMesh[] cyFolds;
        readonly Vector2[] cyFoldOuter = new Vector2[2], cyFoldInner = new Vector2[2];
        float cyLabelTurns = -1f;
        string cyTurnsLabel;

        internal static readonly Color WindFilm = new Color(.74f, .76f, .79f);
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
            BuildStations(g);
            cyRolls = new CanView[3];
            for (int i = 0; i < cyRolls.Length; i++) cyRolls[i] = new CanView(g, "cyl_roll", i == 0 ? 40 : 24);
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
            SelectStation(winding,transfer,tag);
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
                supplyEdges[i] = Model(winder.Root, "cyl_pin", StageCoat,
                    i == 0 ? FoilLook.Dry(false) : new Color(.32f, .34f, .37f), .38f, .12f,
                        PrimitiveType.Cylinder, Vector3.zero, Vector3.one);
                float rot = i == 0 ? 180f : 0f;
                winder.Mount("drive", new Vector3(WinderLayout.Cut, i == 0 ? .74f : 2.12f, 0), rot);
                knives[i] = winder.Mount("knife", Vector3.zero, rot);
                for (int j = 0; j < 4; j++) knifeRods[i, j] = winder.Rod();
                rests[i] = winder.Mount("guide", Vector3.zero);
            }
            // 풀림 롤의 앞면에 얇은 전극 겹을 표시한다. 단위 원판과 함께 작아진다.
            // 화면용 값. 얇은 구리 고리만 어두운 음극 옆면 앞으로 낸다.
            anodeEdge = new BandMesh(supplyEdges[0].T, "cyf_anode_edge", StageFoil, 9, false);
            anodeEdge.Shape(1, 9, .234f, .03f, .006f, -.72f, -.5f, 0, 0);
            anodeEdge.T.localRotation = WindTurn;
            anodeEdge.Paint(FoilLook.Metal(false), .72f, 1f);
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

        void DrawBand(CylinderRig rig, Vector3 center, float r, float progress, float rotation)
        {
            // 삽입할 때의 띠는 셀 부품에서 함께 그린다.
            if (rig == cyBack) return;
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

        // 화면용 값. 같은 뒤판 앞에서 공정별로 쓰는 안내대만 보인다.
        MachineRig station, webRig, hornRig, tapeRig, notchRig, liftRig, scanRig, discRig, weldRig, restRig;
        readonly Transform[] jaws = new Transform[6], carriers = new Transform[2], inspectionRolls = new Transform[2];
        readonly Transform[] rollerPosts = new Transform[2], shoes = new Transform[4], discClamps = new Transform[4];
        readonly Transform[] horns = new Transform[2], cutters = new Transform[2], applicators = new Transform[2];
        readonly Transform[] brackets = new Transform[2], reels = new Transform[2], optics = new Transform[2];
        readonly Transform[] tapeSlides = new Transform[2], laserSlides = new Transform[2];
        readonly Transform[] lensRails = new Transform[2], clampBars = new Transform[2], dieGuides = new Transform[2];
        readonly P[] hornPistons = new P[2], tapePistons = new P[2], laserPistons = new P[2];
        readonly P[] clampRods = new P[4], dieRods = new P[6], liftRods = new P[2];
        readonly P[] electrodeRolls = new P[4];
        CylinderParts electrodeFoil;
        readonly BandMesh[] foilFaces = new BandMesh[4];
        Transform liftBeam, cameraHead;
        P cameraLink;
        const float RailY = 1.36f, ReelX = 1.64f, RollY = .092f;

        void BuildStations(Transform g)
        {
            station = new MachineRig(g, "cyf_cell_frame");
            station.Mount("station", Vector3.zero);
            webRig = new MachineRig(g, "cyf_electrodes");
            webRig.Mount("feed", Vector3.zero);
            electrodeFoil = new CylinderParts(2*(WindLayout.Teeth+6), () => FoilPlate(webRig.Root));
            electrodeFoil.Init();
            hornRig = new MachineRig(g, "cyf_welder");
            tapeRig = new MachineRig(g, "cyf_taping");
            notchRig = new MachineRig(g, "cyf_notching");
            notchRig.Mount("trap", Vector3.zero);
            liftRig = new MachineRig(g, "cyf_transfer");
            liftRig.Mount("deck", Vector3.zero);
            liftBeam = liftRig.Mount("beam", Vector3.zero);
            liftRig.Mount("bridge", new Vector3(.31f, 2.30f, 0));
            for (int i = 0; i < jaws.Length; i++) jaws[i] = liftRig.Mount("jaw", Vector3.zero);
            scanRig = new MachineRig(g, "cyf_inspect");
            scanRig.Mount("deck", Vector3.zero);
            cameraHead = scanRig.Mount("camera", Vector3.zero);
            scanRig.Mount("mast", new Vector3(-1.17f, 0, .24f));
            cameraLink = scanRig.Rod();
            restRig = new MachineRig(g, "cyf_cradle");
            discRig = new MachineRig(g, "cyf_form");
            discRig.Mount("riser", Vector3.zero);
            weldRig = new MachineRig(g, "cyf_join");
            for (int i = 0; i < 2; i++)
            {
                float z = (i-.5f)*1.08f, x = i == 0 ? 0 : -WindLayout.StripLength*.32f;
                var point = new Vector3(x, RailY, z-.23f);
                webRig.Mount("bridge", new Vector3(0, RailY, z-.23f));
                hornRig.Mount("truck", point);
                hornRig.Mount("anvil", new Vector3(x, WindLayout.StripY-FoilLook.Sheet, z-.23f));
                tapeRig.Mount("anvil", new Vector3(x, WindLayout.StripY-FoilLook.Sheet, z-.23f));
                horns[i] = hornRig.Mount("horn", Vector3.zero);
                hornPistons[i] = hornRig.Rod();
                tapeSlides[i] = tapeRig.Mount("truck", point);
                tapePistons[i] = tapeRig.Rod();
                applicators[i] = tapeRig.Mount("applicator", Vector3.zero);
                reels[i] = tapeRig.Mount("reel", Vector3.zero);
                brackets[i] = tapeRig.Mount("bracket", Vector3.zero);
                cutters[i] = notchRig.Mount("optic", Vector3.zero);
                laserSlides[i] = notchRig.Mount("truck", point);
                lensRails[i] = notchRig.Mount("lensrail", Vector3.zero);
                laserPistons[i] = notchRig.Rod();
                for (int j = 0; j < 2; j++)
                {
                    int n = i*2+j;
                    electrodeRolls[n] = Model(webRig.Root, "cyl_spool", StageCoat, FoilLook.Dry(i == 0), .34f, .04f,
                        PrimitiveType.Cylinder, Vector3.zero, Vector3.one);
                    foilFaces[n] = FoilLook.Rings(webRig.Root, StageFoil);
                }

                float sign = i == 0 ? 1 : -1;
                liftRig.Mount("mast", new Vector3(.31f+sign*2.01f, 0, .41f));
                carriers[i] = liftRig.Mount("truck", Vector3.zero);
                liftRods[i] = liftRig.Rod();
                inspectionRolls[i] = restRig.Mount("rest", Vector3.zero);
                rollerPosts[i] = restRig.Mount("mast", Vector3.zero);
                float blockY = i == 0 ? 1.98f : -.53f;
                discRig.Mount("yoke", Vector3.up*blockY, i*180);
                dieGuides[i] = discRig.Mount("dieguide", new Vector3(0,blockY-sign*.077f,.22f), i*180);
                clampBars[i] = weldRig.Mount("clampbar", Vector3.zero, i*180);
                optics[i] = weldRig.Mount("optic", Vector3.zero, i*180);
                var block = weldRig.Mount("truck", new Vector3(-.58f, i == 0 ? 2.06f : -.67f, .04f), i*180);
                MachineRig.Connect(weldRig.Rod(), block.localPosition+Vector3.forward*.25f,
                    new Vector3(-.58f, block.localPosition.y, 1.44f), .13f);
                for (int j = 0; j < 2; j++)
                {
                    int n = i*2+j;
                    shoes[n] = restRig.Mount("bearing", Vector3.zero);
                    discClamps[n] = weldRig.Mount("clamp", Vector3.zero, i*180);
                    clampRods[n] = weldRig.Rod();
                }
                for (int j = 0; j < 3; j++) dieRods[i*3+j] = discRig.Rod();
            }
        }

        void SelectStation(bool winding, bool transfer, string tag)
        {
            bool pick = transfer && tag == "pick", scan = tag == "scan", disc = transfer && !pick && !scan;
            bool web = !winding && !transfer;
            station.Show(!winding);
            station.Root.localPosition = disc ? Vector3.down*.63f : Vector3.zero;
            webRig.Show(web);
            notchRig.Show(web && tag == "notch");
            hornRig.Show(web && tag == "weld");
            tapeRig.Show(web && tag == "tape");
            liftRig.Show(pick);
            scanRig.Show(scan);
            restRig.Show(scan || disc);
            discRig.Show(disc);
            weldRig.Show(disc && tag == "weld");
        }

        // 호일 윗면은 그대로 두어 혼과 용접점, 테이프가 닿는 높이를 지킨다.
        void DrawElectrodePair(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            const float y = WindLayout.StripY, length = WindLayout.StripLength, d = WindLayout.StripDepth;
            const float radius = y - FoilLook.Sheet - RollY;
            bool notch = tag == "notch";
            float offset = notch ? (.5f-s[Cy.Notch])*.52f : 0f;
            for (int i = 0; i < 2; i++)
            {
                bool cat = i == 0;
                float z = (i-.5f)*1.08f, x = cat ? 0f : -length*.32f;
                Color foil = FoilLook.Metal(cat), coat = FoilLook.Dry(cat);
                float depth = d+(notch ? WindLayout.BareWidth : 0f);
                float center = z-(depth-d)*.5f;
                for (int j = 0; j < 2; j++)
                {
                    int n = 2*i+j;
                    float side = j == 0 ? -1 : 1;
                    float spin = notch ? .52f*s[Cy.Notch]/radius*Mathf.Rad2Deg : 0f;
                    var at = new Vector3(side*ReelX, RollY, center);
                    electrodeRolls[n].Put(at, new Vector3(2*radius,2*radius,depth)).Rot(0,0,spin);
                    FoilLook.Face(foilFaces[n], at, radius, depth, foil);
                    if (notch)
                    {
                        float edge = offset+side*length*.5f;
                        electrodeFoil.Put(new Vector3((edge+side*ReelX)*.5f,y-FoilLook.Sheet*.5f,z-(d+WindLayout.BareWidth)*.5f),
                            new Vector3(ReelX-side*edge,FoilLook.Sheet,WindLayout.BareWidth),foil,.94f);
                    }
                }
                electrodeFoil.Put(new Vector3(0,y-FoilLook.Sheet*.5f,z), new Vector3(2*ReelX,FoilLook.Sheet,d),foil,.95f);
                if (notch)
                {
                    cyFront.Mark(new Vector3(0,y+.008f,z),new Vector3(2*ReelX,.016f,d),coat);
                    DrawNotchedEdge(w,cycle,offset,z-d*.5f,foil,i);
                }
                else
                {
                    const float gap = .12f;
                    for (int side = -1; side <= 1; side += 2)
                        cyFront.Mark(new Vector3((x+side*(gap+ReelX))*.5f,y+.01f,z),
                            new Vector3(ReelX-gap-side*x,.02f,d),coat);
                    DrawTab(s,w,tag,cycle,x,z,cat);
                }
                Labels.Add((cat ? "양극" : "음극", new Vector3(-1.34f,y+.04f,z+.21f)));
            }
            electrodeFoil.End();
            Labels.Add((notch ? "끝단을 자르는 빛" : tag == "weld" ? "탭을 누르는 혼" : "절연 테이프",
                new Vector3(1.13f,1.32f,-.32f)));
        }

        void DrawNotchedEdge(WorkpieceSpec w, CylinderCycle cycle, float offset, float edge, Color foil, int lane)
        {
            const float length = WindLayout.StripLength, depth = WindLayout.BareWidth, y = WindLayout.StripY;
            float run = length * Mathf.Clamp01(w.NotchShare), start = offset - run * 0.5f;
            float land = (length - run) * 0.5f, pitch = run / WindLayout.Teeth;
            float z = edge - depth * 0.5f;
            for (int i = -1; i <= 1; i += 2)
                electrodeFoil.Put(new Vector3(offset + i * (run + land) * 0.5f, y - FoilLook.Sheet*.5f, z), new Vector3(land, FoilLook.Sheet, depth), foil, 0.95f);
            for (int j = 0; j < WindLayout.Teeth; j++)
            {
                float cut = Mathf.Clamp01(cycle.Change * WindLayout.Teeth - j);
                float gap = pitch * 0.17f * cut;
                electrodeFoil.Put(new Vector3(start + (j + 0.5f) * pitch - gap * 0.5f, y - FoilLook.Sheet*.5f, z),
                    new Vector3(pitch - gap, FoilLook.Sheet, depth), foil, 0.95f);
            }
            float index = Mathf.Min(WindLayout.Teeth - 1, Mathf.FloorToInt(cycle.Change * WindLayout.Teeth));
            float sweep = Mathf.PingPong(cycle.Change * WindLayout.Teeth, 1f);
            var tip = new Vector3(start+(index+.915f)*pitch,y,edge-depth*sweep);
            var lens = cutters[lane].localPosition = tip+Vector3.up*(.27f+.14f*(1f-cycle.Reach));
            var slide = laserSlides[lane].localPosition = new Vector3(tip.x,RailY,edge+.13f);
            // 대표 구성. 막대는 실린더 바로 아래에 두고 렌즈만 안내판을 따라 앞뒤로 보낸다.
            var rail = lensRails[lane].localPosition = new Vector3(slide.x,lens.y+.39f,slide.z);
            MachineRig.Vertical(laserPistons[lane],rail,slide.y,.058f);
            if (cycle.Working)
            {
                cyFront.Line(lens,tip,.009f,Color.red);
                cyFront.Spark(tip,cycle.Change,.057f);
                // 잘려 나온 조각이 바로 아래 통으로 떨어진다.
                float progress = Mathf.Repeat(cycle.Change*WindLayout.Teeth,1f);
                if (index > 0f)
                    electrodeFoil.Put(new Vector3(tip.x-pitch,y-.03f-.48f*progress*progress,z),
                        new Vector3(pitch*.17f,FoilLook.Sheet,depth*.92f),foil,.84f).Rot(68f*progress,0,0);
            }
        }

        void DrawTab(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle, float x, float z, bool cat)
        {
            const float y = WindLayout.StripY, tab = 0.018f, tapeLength = 0.33f, wheel = 0.105f;
            bool weld = tag == "weld";
            float at = z - 0.23f, rise = weld ? (1f - cycle.TabDrop) * 0.17f : 0f;
            cyFront.Mark(new Vector3(x, y + tab * 0.5f + rise, at - 0.10f), new Vector3(0.145f, tab, 0.39f), cat ? Alu : Steel, 0.8f);
            int i = cat ? 0 : 1;
            if (weld)
            {
                float bottom = y + tab + .38f*(1f-cycle.Reach);
                horns[i].localPosition = new Vector3(x,bottom,at+.018f);
                MachineRig.Vertical(hornPistons[i],new Vector3(x,bottom+.48f,at),RailY,.065f);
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
            var axis = new Vector3(left+length,y+.031f+wheel+.22f*(1f-cycle.Reach),at);
            var reel = axis+new Vector3(.324f,.345f,0);
            brackets[i].localPosition = applicators[i].localPosition = axis;
            reels[i].localPosition = reel;
            applicators[i].localRotation = Quaternion.Euler(0,0,-length/wheel*Mathf.Rad2Deg);
            reels[i].localRotation = Quaternion.Euler(0,0,-length/.151f*Mathf.Rad2Deg);
            var truck = tapeSlides[i].localPosition = new Vector3(axis.x,RailY,at);
            MachineRig.Vertical(tapePistons[i],axis+Vector3.up*.40f,truck.y,.058f);
            // 두 원의 공통 접선에서 누름 롤 아래까지 감는다.
            var delta = reel-axis;
            float angle = Mathf.Atan2(delta.y,delta.x)-Mathf.Acos((wheel-.151f)/delta.magnitude);
            var normal = new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);
            var a = axis+normal*wheel;
            var b = reel+normal*.151f;
            cyFront.Mark((a+b)*.5f,new Vector3((b-a).magnitude,.007f,.25f),Gold)
                .Rot(0,0,(angle+Mathf.PI*.5f)*Mathf.Rad2Deg);
            float arc = (angle+Mathf.PI*.5f)/6;
            for (int j = 0; j < 6; j++)
            {
                float q = (j+.5f)*arc;
                cyFront.Mark(axis+new Vector3(Mathf.Sin(q),-Mathf.Cos(q),0)*wheel,
                    new Vector3(arc*wheel*1.04f,.007f,.25f),Gold).Rot(0,0,q*Mathf.Rad2Deg);
            }
        }

        void DrawTransfer(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            bool pick = tag == "pick", scan = tag == "scan", weld = tag == "weld";
            var c = CanProfile.Of(w);
            float k = CanScale(w), r = RollRadius(w,c), mid = (c.RollTop+c.RollBottom)*k*.5f;
            float spacing = r*2f+.33f;
            float angle = (scan ? s[Cy.Scan] : !pick && !weld ? s[Cy.Fold] : 0f)*2f*Mathf.PI;
            var origin = pick ? new Vector3(cycle.Carry*WindLayout.JawTravel,cycle.Lift*WindLayout.PickHeight,0) : Vector3.zero;
            if (pick || scan) origin.y += (w.Tabless ? c.LowerPlate : c.Dia*.015f)*k-c.RollBottom*k+.002f;
            var look = CanLook.Of(s,w);
            look.Can = false;
            if (weld) look.Joined = Mathf.Max(.001f,cycle.Approach);
            for (int i = 0; i < cyRolls.Length; i++)
            {
                if (!pick && i > 0) { cyRolls[i].On = false; continue; }
                Vector3 at = origin+Vector3.right*(i == 0 ? 0f : i == 1 ? -spacing : spacing);
                cyRolls[i].Draw(w,look,k,weld ? cycle.Change : 1f);
                cyRolls[i].T.localPosition = at;
                cyRolls[i].T.localRotation = Quaternion.Euler(0,-angle*Mathf.Rad2Deg,0);
                if (!pick) continue;
                for (int j = 0; j < 2; j++)
                {
                    float x = (2*j-1)*(r+.0395f+(1f-cycle.Reach)*.058f);
                    jaws[i*2+j].localPosition = at+new Vector3(x,mid+.84f,0);
                }
            }
            if (pick)
            {
                var center = liftBeam.localPosition = origin+Vector3.up*(mid+.84f);
                for (int j = 0; j < 2; j++)
                {
                    var p = center+Vector3.right*((2*j-1)*.71f);
                    var slide = carriers[j].localPosition = new Vector3(p.x,2.30f,0);
                    MachineRig.Vertical(liftRods[j],p,slide.y,.071f);
                }
                Labels.Add(("함께 들어요",center+new Vector3(-.91f,.16f,0)));
                Labels.Add(("다음 자리",new Vector3(1.49f,-.10f,-.48f)));
                return;
            }

            // 대표 구성. 두 롤에 닿는 뒤쪽에서 지지하고 앞은 열어 둔다.
            for (int j = 0; j < 2; j++)
            {
                float x = (2*j-1)*(r+.069f)*.8f, z = (r+.069f)*.6f;
                float center = mid+origin.y;
                inspectionRolls[j].localPosition = new Vector3(x,center,z);
                inspectionRolls[j].localRotation = Quaternion.Euler(-90,angle*r/.069f*Mathf.Rad2Deg,0);
                var outward = new Vector3((2*j-1)*.8f,0,.6f);
                rollerPosts[j].localPosition = new Vector3(x,0,z)+outward*.36f;
                for (int n = 0; n < 2; n++)
                {
                    var bearing = shoes[j*2+n];
                    bearing.localPosition = new Vector3(x,center+(n*2-1)*.594f,z);
                    bearing.localRotation = Quaternion.LookRotation(outward);
                }
            }
            if (scan)
            {
                var hit = new Vector3(-r*.8f, mid+origin.y,-r*.6f);
                var direction = new Vector3(-.985f,0,.17f).normalized;
                var lens = cameraHead.localPosition = hit+direction*.56f;
                cameraHead.localRotation = Quaternion.LookRotation(direction);
                MachineRig.Connect(cameraLink,lens+direction*.26f,new Vector3(-1.17f,hit.y,.24f),.105f);
                float h = (c.RollTop-c.RollBottom)*k;
                cyFront.Line(lens,hit,.008f,Color.red);
                cyFront.Line(hit-Vector3.up*(h*.49f),hit+Vector3.up*(h*.49f),.012f,Color.red);
                Labels.Add(("검사 빛",lens+Vector3.up*.27f));
                Labels.Add(("한 바퀴 회전",new Vector3(r+.27f,c.RollTop*k,0)));
            }
            else
            {
                DrawPetals(w,c,origin,r,s[Cy.Fold],angle);
                DrawDiscs(w,c,r,cycle,weld);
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
            foreach (var rod in dieRods) rod.On = !weld;
            foreach (var guide in dieGuides) guide.gameObject.SetActive(!weld);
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
                        var joint = new Vector3(0,die.T.localPosition.y+(face == 0 ? .06f : .005f),radial-step*.5f);
                        MachineRig.Vertical(dieRods[face*3+row],joint,dieGuides[face].localPosition.y,Mathf.Min(.038f,step*.63f));
                        die.Paint(row % 2 == 0 ? SteelBright : ShaftSteel, 0.76f, 0.8f);
                    }
                }
                Labels.Add(("바깥부터 눌러요", new Vector3(x+.48f, y+.24f, 0)));
                Labels.Add(("조각난 끝단", new Vector3(-r-.35f, y, 0)));
                return;
            }
            DrawSeams(w,c,r,cycle);
            Labels.Add(("구리 집전판",new Vector3(.74f,y+.22f,0)));
            Labels.Add(("알루미늄 집전판",new Vector3(-.69f,c.RollBottom*k,-r)));
            Labels.Add(("용접선",new Vector3(-.83f,y+.12f,0)));
        }

        void DrawSeams(WorkpieceSpec w, CanShape c, float r, CylinderCycle cycle)
        {
            float k = CanScale(w), core = w.CoreMm*k*.5f;
            float drop = (1f-Ease(Mathf.Max(.001f,cycle.Approach)))*c.Dia*.5f*k;
            float size = SpotSize(w)*.34f;
            for (int face = 0; face < 2; face++)
            {
                float sign = face == 0 ? 1 : -1;
                float surface = (face == 0 ? c.RollTop+c.UpperPlate : c.RollBottom-c.LowerPlate)*k+sign*drop;
                float block = face == 0 ? 1.98f : -.53f;
                // 대표 구성. 가로 받침 아래 누름쇠만 제품 크기에 맞추고 두 막대는 실린더 축에 둔다.
                float contactY = surface+sign*.16f*cycle.Return;
                var bar = clampBars[face].localPosition = new Vector3(0,contactY+sign*.134f,.249f);
                for (int j = 0; j < 2; j++)
                {
                    int index = face*2+j;
                    float x = (2*j-1)*.18f*r;
                    discClamps[index].localPosition = new Vector3(x,contactY,.74f*r);
                    MachineRig.Vertical(clampRods[index],new Vector3((2*j-1)*.123f,bar.y,.235f),block,.045f);
                }
                var tip = CollectorTrace.Tip(cycle.Change,core,r);
                tip.x *= sign;
                tip.y = surface+sign*.001f;
                // 고정된 렌즈가 비추는 점만 한 줄씩 움직인다.
                var lens = optics[face].localPosition = new Vector3(-.58f,face == 0 ? 1.78f : -.39f,.04f);
                if (cycle.Working)
                {
                    cyFront.Line(lens,tip,.009f,Color.red);
                    cyFront.Spark(tip,cycle.Change,.044f);
                }
                if (cycle.Change > 0f && w.Defect("tab_weld") == "weld_damage")
                    for (int i = 0; i < 7; i++)
                        cyFront.Mark(tip+CyRadial(i*2.4f)*(size*(1f+Hash(i))),Vector3.one*size*.58f,CarbonBlack);
            }
        }

        static Pose CylinderPose(string stepId, string tag, WorkpieceSpec w)
        {
            float d = w.DiaMm * CanScale(w);
            if (tag == "pick") return new Pose(.31f, .99f, 0, -7, 10, 4.44f+.53f*d);
            switch (stepId)
            {
                case "cyl_tab": return new Pose(0, .59f, 0, 13, 31, 5.54f);
                case "cyl_notch": return new Pose(0, .55f, 0, -26, 39, 5.38f);
                case "cyl_wind": return new Pose(-.13f, 1.34f, 0, -10, 8, 6.15f + .1f*d);
                case "cyl_disc": return new Pose(0, 1.03f, 0, -12, 34, 3.80f+.30f*d);
                default: return new Pose(-.20f, .74f, 0, -22, 17, 3.62f+d);
            }
        }

        void DisposeCylinderScenes()
        {
            foreach (var face in foilFaces) face?.Dispose();
            anodeEdge?.Dispose();
            cathodeEdge?.Dispose();
            if (cyFolds != null) foreach (var die in cyFolds) die.Dispose();
            if (cyRolls != null) foreach (var roll in cyRolls) roll.Dispose();
            if (cySpirals != null) foreach (var mesh in cySpirals) mesh.Dispose();
            if (cyFeeds != null) foreach (var mesh in cyFeeds) mesh.Dispose();
        }
    }
}
