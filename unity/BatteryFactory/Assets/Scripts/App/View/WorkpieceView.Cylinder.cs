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
            public const int Layers = 4, Teeth = 28, Rows = 3, Petals = 18;
            public const float Hub = 0.80f, Supply = -1.28f, Guide = -0.63f, Merge = 0.23f;
            public const float SupplyR = 0.19f, GuideR = 0.072f, CutX = 0.38f;
            public const float LaneStep = 0.52f, ExitStep = 0.25f, Sag = 0.14f;
            public const float StripY = 0.35f, StripLength = 2.54f, StripDepth = 0.72f, BareWidth = 0.13f;
            public const float TapeWidth = 0.125f, JawTravel = 0.62f, PickHeight = 0.33f;
        }

        CylinderRig cyFront;
        CanView[] cyRolls;
        SpiralMesh[] cySpirals, cyFeeds;
        WebPath[] cyPaths;
        P[] cySupply, cyBlade;
        P cyBed;
        LatheMesh[] cyFolds;
        readonly Vector2[] cyFoldOuter = new Vector2[2], cyFoldInner = new Vector2[2];
        float cyLabelTurns = -1f;
        string cyTurnsLabel;

        static Color WindColor(int i) => i == 0 ? AnodeGray : i == 2 ? CathodeBlack : Separator;
        static Vector3 CyRadial(float a) => new Vector3(Mathf.Sin(a), 0, -Mathf.Cos(a));
        static float RollRadius(WorkpieceSpec w, in CanShape c) => Mathf.Min(w.RollMm * 0.5f, c.InnerR * 0.985f) * CanScale(w);
        static float RollCone(WorkpieceSpec w, in CanShape c) => Mathf.Min((c.RollTop - c.RollBottom) * 0.03f, w.TolMm * 1.6f) * CanScale(w);
        static float SpotSize(WorkpieceSpec w) => Mathf.Sqrt(w.WeldPct / 100f) * 0.046f;
        static float Slack(WorkpieceSpec w) => Mathf.Max(Mathf.InverseLerp(100f, 40f, w.TensionPct),
            w.Defect(w.Method) == "separator_wrinkle" ? 0.65f : 0f);

        void BuildCylinder(Transform g)
        {
            cyFront = new CylinderRig(g, 200);
            cyBed = Block(g, "cyl_bed", BedPaint, Vector3.zero, Vector3.one);
            cyRolls = new CanView[3];
            for (int i = 0; i < cyRolls.Length; i++) cyRolls[i] = new CanView(g, "cyl_roll");
            cyFolds = new LatheMesh[WindLayout.Rows * 2];
            for (int i = 0; i < cyFolds.Length; i++) cyFolds[i] = new LatheMesh(g, "cyl_fold", StageSteel, 2);
            cySpirals = new SpiralMesh[WindLayout.Layers];
            cyFeeds = new SpiralMesh[WindLayout.Layers];
            cyPaths = new WebPath[WindLayout.Layers];
            cySupply = Many(WindLayout.Layers, () => Model(g, "cyl_spool", StageCoat, Separator, 0.4f, 0f,
                PrimitiveType.Cylinder, Vector3.zero, Vector3.one));
            cyBlade = Many(2, () => Block(g, "cyl_blade", SteelBright, Vector3.zero, Vector3.one));
            for (int i = 0; i < WindLayout.Layers; i++)
            {
                cySpirals[i] = new SpiralMesh(g, "cyl_spiral_" + i, StageCoat, WindColor(i));
                cyFeeds[i] = new SpiralMesh(g, "cyl_feed_" + i, StageCoat, WindColor(i), true);
                cyPaths[i] = new WebPath();
            }
        }

        void DrawCylinder(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v)
        {
            var cycle = CylinderCycle.At(CylinderTimeline.Channel(stepId, tag), t);
            bool winding = stepId == "cyl_wind", transfer = stepId == "cyl_move" || stepId == "cyl_disc";
            cyBed.Put(new Vector3(0, -0.11f, 0), new Vector3(4.6f, 0.20f, 2.9f));
            if (tag != "fold") foreach (var die in cyFolds) die.On = false;
            if (!winding)
            {
                foreach (var mesh in cySpirals) mesh.On = false;
                foreach (var mesh in cyFeeds) mesh.On = false;
                foreach (var spool in cySupply) spool.Hide();
            }
            if (!winding || tag != "finish") foreach (var blade in cyBlade) blade.Hide();
            if (!transfer && !winding) foreach (var roll in cyRolls) roll.On = false;
            if (winding) DrawWind(s, w, tag, cycle);
            else if (transfer) DrawTransfer(s, w, tag, cycle);
            else DrawElectrodePair(s, w, tag, cycle);
            cyFront.End();
        }

        void DrawWind(WorkpieceState s, WorkpieceSpec w, string tag, CylinderCycle cycle)
        {
            float k = CanScale(w), u = CylinderPath.Feed(s[Cy.Wind], w.SpeedPct);
            var c = CanProfile.Of(w);
            var path = CylinderPath.Shown(w, k);
            float r = path.Radius(u), a = path.Angle(u), slack = Slack(w);
            float y0 = c.RollBottom * k, h = (c.RollTop - c.RollBottom) * k, mid = y0 + h * 0.5f;
            float pitch = (r - path.CoreRadius) / (path.TurnsAt(u) + 1f);
            float pack = Mathf.Max(path.Pitch * 0.12f, pitch), hub = WindLayout.Hub;
            bool finish = tag == "finish";
            float tail = finish ? cycle.Tail : 0f, spin = tail * (hub - WindLayout.CutX) / r;
            float lead = (hub - WindLayout.Merge) * (1f - s[Cy.Thread]);
            float travel = u * path.Length - lead;
            bool complete = finish && tail >= 1f;
            cyRolls[1].On = cyRolls[2].On = false;
            cyRolls[0].On = complete;
            var axis = new Vector3(hub, 0, 0);
            if (complete)
            {
                var look = CanLook.Of(s, w);
                look.Can = false;
                cyRolls[0].Draw(w, look, k);
                cyRolls[0].T.localPosition = axis;
                cyRolls[0].T.localRotation = Quaternion.identity;
            }
            cyFront.Drum(new Vector3(hub, mid, 0), path.CoreRadius, h + 0.12f, SteelBright, -(a + spin) * Mathf.Rad2Deg);
            cyFront.Mark(new Vector3(hub, y0 + h + 0.064f, 0), new Vector3(path.CoreRadius * 1.8f, 0.008f, 0.012f), Gold)
                .Rot(0, -(a + spin) * Mathf.Rad2Deg, 0);
            for (int i = 0; i < WindLayout.Layers; i++)
            {
                bool filmLayer = (i & 1) != 0;
                float layer = (i / 2) * 0.5f + (filmLayer ? 0.43f : 0.18f);
                float width = (filmLayer ? 0.12f : 0.36f) * (1f - slack * 0.42f);
                float inset = h * (filmLayer ? 0f : i == 0 ? 0.012f : 0.024f);
                float cone = i == 2 ? 0f : RollCone(w, c) * u;
                float length = h - 2f * inset;
                if (complete) cySpirals[i].On = false;
                else cySpirals[i].Wind(axis + Vector3.up * (y0 + inset), path, u, layer, width, length, cone, spin);
                float z = -Mathf.Max(r, path.CoreRadius + pack) + (1f - layer) * pack;
                DrawSupply(i, z, y0 + inset, length, width * pack, slack, cone, travel, lead, tail);
            }
            if (finish) DrawCut(cycle, hub, r, mid, h, pack);
            if (w.Tabless && u > 0f) DrawPetals(w, c, axis, r, 0f, a + spin);
            if (!complete) DrawFeedDetails(w, path, u, travel, spin, y0, h, lead, tail, pack);
            if (cyLabelTurns != w.Turns)
            {
                cyLabelTurns = w.Turns;
                cyTurnsLabel = $"계산한 감은 수 {w.Turns:0.0}바퀴";
            }
            Labels.Add((cyTurnsLabel, new Vector3(hub, y0 + h + 0.10f, 0)));
            Labels.Add(("그림은 실제보다 적게 감았어요", new Vector3(hub, y0, -r)));
            Labels.Add((finish ? "자르고 테이프로 고정" : "양극과 음극, 분리막 두 장", new Vector3(-0.72f, y0 + h, -0.36f)));
        }

        void DrawSupply(int i, float z, float y, float h, float width, float slack, float cone, float travel, float lead, float tail)
        {
            float lane = 1.5f - i, side = Mathf.Sign(lane), mid = y + h * 0.5f;
            const float axisZ = -0.16f, guideR = WindLayout.GuideR, supplyR = WindLayout.SupplyR;
            float exit = lane * WindLayout.ExitStep + axisZ;
            var source = new Vector2(WindLayout.Supply, lane * WindLayout.LaneStep + axisZ);
            var guide = new Vector2(WindLayout.Guide, exit + side * guideR);
            int sign = (int)side;
            var p = cyPaths[i].BeginOnRoll(source, supplyR, -sign, side * Mathf.PI * 0.5f)
                .ToRoll(guide, guideR, sign);
            var dir = p.At(p.Length).Dir;
            p.Wrap(Mathf.Abs(Mathf.Atan2(dir.y, dir.x))).Line(WindLayout.Hub - WindLayout.Guide);
            float end = p.Length - lead;
            if (tail > 0f) end = p.Length - (WindLayout.Hub - WindLayout.CutX) - tail * 0.09f;
            cyFeeds[i].Feed(p, end, WindLayout.Guide, WindLayout.Merge, z - exit, slack * WindLayout.Sag,
                y, h, width, cone, travel);
            float spin = side * travel / supplyR * Mathf.Rad2Deg;
            cySupply[i].Put(new Vector3(source.x, mid, source.y), new Vector3(supplyR * 2f, supplyR * 2f, h))
                .Rot(-90, spin, 0).Paint(WindColor(i), 0.32f);
            cyFront.Drum(new Vector3(guide.x, mid, guide.y), guideR, h + 0.05f, SteelBright, -side * travel / guideR * Mathf.Rad2Deg);
            cyFront.Drum(new Vector3(source.x, mid, source.y), supplyR * 0.35f, h + 0.06f, ShaftSteel, spin);
            cyFront.Mark(new Vector3(source.x, y + h + 0.031f, source.y), new Vector3(supplyR * 0.6f, 0.008f, 0.016f), Gold).Rot(0, spin, 0);
            if ((i & 1) == 0)
                cyFront.Pin(new Vector3(source.x, y + (i == 0 ? h : 0f), source.y), supplyR * 0.99f, 0.014f, i == 0 ? Copper : Alu);
        }

        void DrawFeedDetails(WorkpieceSpec w, CylinderPath path, float wound, float travel, float spin,
            float bottom, float height, float lead, float tail, float pack)
        {
            // 진행한 길이를 기준으로 아직 들어가지 않은 탭과 노칭 끝단을 띠에 붙인다.
            float end = tail > 0f ? WindLayout.CutX - tail * 0.09f : WindLayout.Hub - lead;
            float radius = Mathf.Max(path.Radius(wound), path.CoreRadius + pack);
            for (int i = 0; i < 2; i++)
            {
                bool anode = i == 0;
                float z = -radius + (anode ? 0.82f : 0.32f) * pack;
                float y = bottom + (anode == w.Tabless ? height : 0f);
                if (!w.Tabless)
                {
                    float entry = anode ? 0f : 0.5f;
                    float distance = travel - path.Length * entry;
                    float x = WindLayout.Hub + distance;
                    if (x < WindLayout.Merge) continue;
                    float a = distance < 0f ? 0f : path.Angle(wound) - path.Angle(entry) + spin;
                    float radial = distance < 0f ? -z : path.Radius(entry);
                    var p = new Vector3(Mathf.Min(x, WindLayout.Hub), y, 0) + CyRadial(a) * radial;
                    cyFront.Mark(p, new Vector3(w.DiaMm * CanScale(w) * 0.16f, 0.12f, 0.009f), anode ? Steel : Alu, 0.8f)
                        .Rot(0, -a * Mathf.Rad2Deg, 0);
                    continue;
                }
                const float spacing = 0.055f;
                float start = (1f - w.NotchShare) * 0.5f;
                for (float x = WindLayout.Merge + Mathf.Repeat(travel, spacing); x < end; x += spacing)
                {
                    float f = (travel + WindLayout.Hub - x) / path.Length;
                    bool tooth = f >= start && f <= 1f - start;
                    cyFront.Mark(new Vector3(x, y, z), new Vector3(spacing * (tooth ? 0.80f : 1f), 0.06f, 0.005f),
                        anode ? Copper : Alu, 0.84f);
                }
            }
        }

        void DrawCut(CylinderCycle cycle, float hub, float r, float mid, float h, float pack)
        {
            float gap = (1f - cycle.Blade) * 0.23f + pack * 0.5f * (1f - Mathf.Clamp01(cycle.Change / 0.12f));
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                cyBlade[i].Put(new Vector3(WindLayout.CutX, mid, -r + pack * 0.5f + side * (gap + 0.05f)),
                    new Vector3(0.045f, h + 0.06f, 0.10f)).Rot(0, i * 180, 0);
            }
            if (cycle.Tail > 0f && cycle.Tail < 1f)
            {
                float left = Mathf.Lerp(WindLayout.CutX, hub, cycle.Tail);
                cyFront.Mark(new Vector3((left + hub) * 0.5f, mid, -r + pack * 0.5f), new Vector3(hub - left, h, pack), Separator);
            }
            float angle = Mathf.Lerp(-0.4f, 0.4f, cycle.Fasten);
            const float wheel = 0.064f;
            cyFront.Drum(new Vector3(hub, mid, 0) + CyRadial(angle) * (r + wheel + (1f - cycle.TapePress) * 0.25f),
                wheel, WindLayout.TapeWidth, Gold, cycle.Fasten * 180f);
            DrawBand(cyFront, new Vector3(hub, mid, 0), r, cycle.Fasten, 0f);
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
                case "cyl_wind": return tag == "finish" ? new Pose(0.50f, 0.75f, -0.12f, -20, 28, 3.9f + d)
                    : new Pose(-0.14f, 0.66f, -0.20f, 11, 50, 5.95f + 0.44f * d);   // 위에서 봐야 네 겹이 갈라져 보인다
                case "cyl_disc": return new Pose(0, 0.83f, 0, -12, 42, 4.2f + d);
                default: return new Pose(0, 0.74f, 0, -12, 18, 3.6f + d);
            }
        }

        void DisposeCylinderScenes()
        {
            if (cyFolds != null) foreach (var die in cyFolds) die.Dispose();
            if (cyRolls != null) foreach (var roll in cyRolls) roll.Dispose();
            if (cySpirals != null) foreach (var mesh in cySpirals) mesh.Dispose();
            if (cyFeeds != null) foreach (var mesh in cyFeeds) mesh.Dispose();
        }
    }
}
