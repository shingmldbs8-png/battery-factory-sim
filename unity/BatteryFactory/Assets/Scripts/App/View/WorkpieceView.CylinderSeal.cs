// 원통형 후반. 셀의 형상은 CanView가 맡고 설비가 같은 단면과 위상을 읽는다.
using BatteryFactory.Sim;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // 무대 위 여유, 공구 치수, 카메라와 효과 배율은 화면용 값이다.
        static class SealLayout
        {
            public const float Cut = 116f, Lift = 0.37f, Clearance = 0.12f;
            public const float Plunger = 0.18f, Roller = 0.12f, DieHeight = 0.18f;
            public const float BarY = 2.02f, NozzleLift = 0.30f, Outlet = 0.024f;
            public const float RailLength = 2.56f, Wave = 0.39f, Drop = 0.24f;
            public const int RailSteps = 32, Mist = 12;
        }

        CylinderRig cyBack;
        CanView cySealCell;
        CanView[] cyFillCells;
        LatheMesh cyDie;
        P cyBase, cyDrop;
        readonly Vector2[] cyOuter = new Vector2[CanProfile.Points], cyInner = new Vector2[CanProfile.Points];
        readonly Vector2[] cyDieOuter = new Vector2[3], cyDieInner = new Vector2[3];

        void BuildCylinderSeal(Transform g)
        {
            cyBack = new CylinderRig(g, 144);
            cySealCell = new CanView(g, "cyl_cell");
            cyFillCells = new[] { new CanView(g, "cyl_left", 14), new CanView(g, "cyl_right", 14) };
            cyDie = new LatheMesh(g, "cyl_die", StageSteel, 3);
            cyBase = Block(g, "cyl_bed", BedPaint, Vector3.zero, Vector3.one);
            cyDrop = Ball(g, Liquid, 0.88f);
            BuildBeader(g);
        }

        // 공용 부품과 같은 캡 단면. 캡 가운데 구멍과 리벳의 위치를 찾는다.
        static float CapRim(CanShape c) => (c.Height - c.Wall - c.Seat) * 0.45f;
        static float PortY(CanShape c) => c.Seat + CapRim(c) * 0.75f;

        // 액면은 같은 크기에서 양에 따라 커지는 화면용 값. 실제 기공 안의 분포를 뜻하지 않는다.
        static float PoolLevel(WorkpieceSpec w)
        {
            float volume = Mathf.PI * w.RollMm * w.RollMm * 0.25f * w.CathodeHighMm / 1000f;
            return w.ElectrolyteG / Mathf.Max(0.001f, w.ElectrolyteG + volume * 0.16f);
        }

        // 작업물에는 공정별 최고 리스크만 남는다. 동시에 생긴 다른 쪽은 CanAssemblyStep과 같은 식으로 확인한다.
        static bool SealRisk(WorkpieceSpec w, string id)
        {
            if (w.Risks.TryGetValue("can_assembly", out var risk) && risk.id == id) return risk.score >= 0.33;
            double value = id == "can_crack" ? (w.BeadPct - 135.0) / 7.0 : 8.0 * (0.7 - w.CrimpSeal);
            return SimMath.Sigmoid(value) >= 0.33;
        }

        void DrawCylinderSeal(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v)
        {
            var action = CylinderTimeline.Channel(stepId, tag);
            var cycle = CylinderCycle.At(action, t);
            var c = CanProfile.Of(w);
            var look = CanLook.Of(s, w);
            float k = CanScale(w), r = c.R * k;
            var at = Vector3.zero;
            var rotation = Quaternion.identity;
            bool fill = action == Cy.Fill || action == Cy.Vacuum;
            bool closed = action == Cy.Out || action == Cy.Sleeve || action == Cy.Plug;
            look.Can = true;
            look.Cut = closed || action == Cy.Bead ? 0f : SealLayout.Cut;
            if (!closed) look.Liquid *= PoolLevel(w);
            cyDie.On = action == Cy.Crimp;
            beader.Show(action == Cy.Bead);
            cyBase.On = action != Cy.Bead && action != Cy.Joint && action != Cy.Insert && action != Cy.Out;
            if (cyBase.On) cyBase.Put(new Vector3(0, -0.11f, 0), new Vector3(4.4f, 0.20f, 2.6f));
            if (!fill) foreach (var cell in cyFillCells) cell.On = false;

            switch (action)
            {
                case Cy.Insert:
                    DrawTurret(w, c, cycle, ref look, out at);
                    break;
                case Cy.Joint:
                    DrawBottom(w, c, cycle);
                    break;
                case Cy.Bead:
                    rotation = DrawGroove(w, c, cycle, look);
                    break;
                case Cy.Dried:
                    DrawOven(w, c, cycle);
                    break;
                case Cy.Vacuum:
                case Cy.Fill:
                    DrawNozzles(w, c, cycle, look, action == Cy.Fill);
                    break;
                case Cy.Cap:
                    DrawCapTool(w, c, cycle, ref look);
                    break;
                case Cy.Crimp:
                    DrawDie(c, cycle, look, k);
                    break;
                case Cy.Sleeve:
                    DrawSleeve(c, cycle, k, ref look);
                    break;
                case Cy.Plug:
                    DrawRivet(w, c, cycle, ref look);
                    break;
                case Cy.Out:
                    at = DrawExit(r, cycle.Change);
                    break;
            }
            if (look.Cut > 0f && look.Cap)
            {
                if (w.Tabless) DrawCollectorEdge(c, look, k);
                else DrawCapTab(w, c, look, action == Cy.Cap ? cycle.CapWeld : 1f);
            }
            cySealCell.Draw(w, look, k);
            cySealCell.T.localPosition = at;
            cySealCell.T.localRotation = rotation;
            DrawSealRisks(w, c, look, at, k, action);
            cyBack.End();
        }

        void DrawTurret(WorkpieceSpec w, CanShape c, CylinderCycle cycle, ref CanLook look, out Vector3 at)
        {
            float k = CanScale(w), r = c.R * k, track = r * 2f + 0.17f;   // 여섯 자리가 겹치지 않는 반지름
            float a = (cycle.Approach - 1f) * Mathf.PI * 0.36f;
            var center = Vector3.forward * track;
            at = center + CyRadial(a) * track;
            cyBack.Drum(center - Vector3.up * 0.118f, track + r + 0.11f, 0.22f, FramePaint, -a * Mathf.Rad2Deg);
            for (int i = 0; i < 6; i++)
            {
                Vector3 slot = center + CyRadial(a + i * Mathf.PI / 3f) * track;
                cyBack.Drum(slot - Vector3.up * 0.012f, r + 0.055f, 0.024f, i == 0 ? ToolBlue : ShaftSteel);
            }
            float lift = (c.OpenHeight - c.RollBottom + SealLayout.Clearance / k) * (1f - cycle.Change);
            look.RollLift = lift;
            float top = (c.RollTop + lift) * k;
            float mid = top - (c.RollTop - c.RollBottom) * k * 0.5f;
            if (mid > c.OpenHeight * k)
                DrawBand(cyBack, at + Vector3.up * mid, RollRadius(w, c), 1f, -1.45f);   // 앞을 잘라 보이므로 테이프는 옆으로 돌린다
            float face = top + SealLayout.Clearance * (1f - cycle.Reach);
            cyBack.Drum(at + Vector3.up * (face + 0.04f), r * 0.69f, 0.08f, SteelBright);
            cyBack.Pin(at + Vector3.up * (face + 0.08f + SealLayout.Plunger * 0.5f), r * 0.2f, SealLayout.Plunger, ShaftSteel);
            Labels.Add(("젤리롤", at + new Vector3(r, top - 0.11f, 0)));
            Labels.Add(("열린 캔", at + new Vector3(-r, CanStageHeight * 0.55f, 0)));
            Labels.Add(("회전판", at + new Vector3(r + 0.15f, 0, 0)));
        }

        void DrawBottom(WorkpieceSpec w, CanShape c, CylinderCycle cycle)
        {
            float k = CanScale(w), r = c.R * k, core = w.CoreMm * k * 0.5f;
            float size = SpotSize(w);
            Vector3 joint;
            if (w.Tabless)
            {
                // CanView의 아래 단자 끝과 같은 위치. 앞을 잘라 절연 고리를 남긴다.
                joint = Vector3.down * (0.85f * k);
                float face = joint.y - (1f - cycle.Reach) * 0.42f;
                cyBack.Head(Vector3.up * (face - 0.14f), r * 0.20f, 0.28f).Rot(90, 0, 0);
                cyBack.Pin(Vector3.up * ((c.RollBottom + c.Base) * k * 0.5f), r * 0.105f, (c.RollBottom - c.Base) * k, Alu);
                Labels.Add(("양극 단자", joint));
                Labels.Add(("절연 고리", new Vector3(0.28f * r, 0, 0)));
            }
            else
            {
                joint = Vector3.up * ((c.RollBottom - c.Dia * 0.001f) * k);
                float rod = c.OpenHeight * k + 0.15f;
                float tip = Mathf.Lerp(rod, joint.y, cycle.Reach);
                cyBack.Pin(Vector3.up * (tip + rod * 0.5f), core * 0.70f, rod, Copper);
                cyBack.Drum(Vector3.up * (tip + rod + 0.04f), core * 1.65f, 0.08f, ShaftSteel);
                cyBack.Pin(Vector3.up * (c.Base * k * 0.5f), size, c.Base * k, Steel);
                Labels.Add(("가운데 용접봉", new Vector3(0, CanStageHeight * 0.7f, 0)));
                Labels.Add(("음극 탭과 바닥", joint));
            }
            cyBack.Spark(joint, cycle.Change, size * 2.4f);
            cyBack.Pin(joint, size * cycle.Change, 0.012f, Gold);
            if (w.Defect("tab_weld") == "weld_damage" && cycle.Change > 0f)
                for (int i = 0; i < 8; i++)
                    cyBack.Mark(joint + CyRadial(i * 2.4f) * size * (1f + Hash(i)), Vector3.one * 0.012f, CarbonBlack);
        }

        MachineRig beader;
        Transform beadSlide, beadFork, beadTable;
        readonly Transform[] beadRails = new Transform[2], supportRolls = new Transform[2], supportPosts = new Transform[2];
        CanView[] waitingCans;
        P driveScrew, topPlate, clampStem;

        void BuildBeader(Transform g)
        {
            beader = new MachineRig(g, "cyf_beader");
            beader.Mount("bead", Vector3.zero);
            beadSlide = beader.Mount("slide", Vector3.zero);
            beadFork = beader.Mount("fork", Vector3.zero);
            beadTable = beader.Mount("table", Vector3.down*.05f);
            driveScrew = beader.Rod();
            topPlate = Round(beader.Root, "cyl_spool", ShaftSteel, .68f, 1f, 1f);
            clampStem = beader.Rod();
            for (int i = 0; i < 2; i++)
            {
                beadRails[i] = beader.Mount("rail", Vector3.zero);
                supportRolls[i] = beader.Mount("support", Vector3.zero);
                supportPosts[i] = beader.Mount("post", Vector3.zero);
            }
            waitingCans = new CanView[4];
            for (int i = 0; i < waitingCans.Length; i++)
                waitingCans[i] = new CanView(beader.Root, "cyf_wait_" + i, 14);
        }

        Quaternion DrawGroove(WorkpieceSpec w, CanShape c, CylinderCycle cycle, CanLook look)
        {
            // 대표 구성. 두 받침 롤과 위아래 고정대로 잡고 뒤 레일에서 다음 캔이 기다린다.
            float k = CanScale(w), r = c.R*k, y = c.GrooveY*k;
            float depth = CanProfile.GrooveAt(c, c.GrooveY, look.Bead)*k;
            float x = r-depth + SealLayout.Roller + (1f-cycle.Reach)*SealLayout.Lift;
            float angle = 720f*cycle.Change;
            cyBack.Drum(new Vector3(x, y, 0), SealLayout.Roller, c.GrooveHalf*1.6f*k, SteelBright,
                -angle*(r-depth*.5f)/SealLayout.Roller);
            beadFork.localPosition = new Vector3(x, y, 0);
            beadSlide.localPosition = Vector3.up*y;
            MachineRig.Connect(driveScrew, new Vector3(x+.34f, y, -.078f), new Vector3(1.69f, y, -.078f), .082f);
            beadTable.localRotation = Quaternion.Euler(-90, angle, 0);
            float top = c.OpenHeight*k;
            topPlate.Put(Vector3.up*(top+.045f), new Vector3(2f*r+.025f, 2f*r+.025f, .09f)).Rot(-90, angle, 0);
            MachineRig.Connect(clampStem, Vector3.up*(top+.084f), Vector3.up*1.99f, .132f);
            const float railZ = 1.056f, radius = .069f;
            for (int i = 0; i < 2; i++)
            {
                float side = 2*i-1;
                var at = new Vector3(-Mathf.Cos(.53f), 0, side*Mathf.Sin(.53f))*(r+radius);
                supportPosts[i].localPosition = at;
                supportRolls[i].localPosition = at+Vector3.up*1.027f;
                supportRolls[i].localRotation = Quaternion.Euler(-90, -angle*r/radius, 0);
                beadRails[i].localPosition = Vector3.forward*(railZ+side*(r+.043f));
            }
            var shell = new CanLook { Can = true };
            for (int i = 0; i < waitingCans.Length; i++)
            {
                var cell = waitingCans[i];
                cell.Draw(w, shell, k);
                float offset = .65f+r + (i/2)*(2f*r+.115f);
                cell.T.localPosition = new Vector3(i%2 == 0 ? -offset : offset, 0, railZ);
            }
            cyBack.Mark(CyRadial(-angle*Mathf.Deg2Rad)*(r+.003f) + Vector3.up*(y-.16f),
                new Vector3(.016f, .072f, .006f), ToolBlue).Rot(0, angle, 0);
            Labels.Add(("홈을 누르는 롤러", new Vector3(x+.37f, y-.24f, -.16f)));
            Labels.Add((w.Tabless ? "돌아가는 캔 (홈은 추정)" : "돌아가는 캔", new Vector3(-r, .68f, -r*.6f)));
            Labels.Add(("공급 레일", new Vector3(-1.32f, .23f, railZ-r)));
            return Quaternion.Euler(0, angle, 0);
        }

        void DrawOven(WorkpieceSpec w, CanShape c, CylinderCycle cycle)
        {
            float k = CanScale(w), r = c.R * k, width = r * 2f + 0.66f;
            float heat = Mathf.InverseLerp(40f, 110f, w.DryTempC) * cycle.Approach;
            float moisture = (float)(NotchingDryingStep.ResidualMoisturePpm(w.DryTempC, w.DryHours * cycle.Change) /
                                    NotchingDryingStep.ResidualMoisturePpm(w.DryTempC, 0));
            var hot = Color.Lerp(GlassTint, new Color(1f, 0.32f, 0.07f, 0.22f), heat);
            cyBack.Pane(Vector3.up * 1.02f, new Vector3(width, 2.04f, width), hot);
            for (int i = -1; i <= 1; i += 2)
            {
                cyBack.BlockAt(new Vector3(i * width * 0.5f, 1f, 0), new Vector3(0.09f, 2f, width), HousingPaint);
                for (int j = 0; j < 6; j++)
                    cyBack.Mark(new Vector3(i * (width * 0.5f - 0.06f), 0.22f + j * 0.28f, 0),
                        new Vector3(0.04f, 0.065f, width * 0.92f), Color.Lerp(ShaftSteel, Warn, heat));
            }
            cyBack.BlockAt(Vector3.up * 2.05f, new Vector3(width + 0.1f, 0.12f, width), FramePaint);
            float y = (w.Tabless ? PortY(c) : c.OpenHeight) * k;
            DrawVapor(0f, y, r, cycle.Change, moisture, w.Tabless);
            Labels.Add(("따뜻한 방", new Vector3(-width * 0.5f, 1.24f, 0)));
            Labels.Add(("빠져나가는 수분", new Vector3(0, y + 0.23f, 0)));
        }

        void DrawVapor(float x, float y, float r, float progress, float amount, bool hole)
        {
            if (progress <= 0f || progress >= 1f) return;
            for (int j = 0; j < SealLayout.Mist; j++)
            {
                float u = Mathf.Repeat(progress * 2f + Hash(j), 1f);
                var radial = CyRadial(j * 2.4f) * r * (hole ? 0.04f : 0.54f);
                var p = new Vector3(x, y + u * 0.45f, 0) + radial * (1f + u);
                float radius = (0.012f + amount * 0.027f) * Bell(u);
                cyBack.Mark(p, new Vector3(radius, radius * 1.6f, radius), Solvent).Rot(0, 45, 15);
            }
        }

        void DrawNozzles(WorkpieceSpec w, CanShape c, CylinderCycle cycle, CanLook look, bool inject)
        {
            float k = CanScale(w), r = c.R * k, spacing = r * 2f + 0.23f;
            float port = (w.Tabless ? PortY(c) : c.OpenHeight) * k;
            float lift = SealLayout.NozzleLift * (1f - (inject ? cycle.Reach : 0f));
            float bar = SealLayout.BarY + lift, tip = port + lift;
            float outlet = w.Tabless ? r * 0.082f : SealLayout.Outlet;
            cyBack.BlockAt(Vector3.up * bar, new Vector3(2f * spacing + 0.43f, 0.13f, 0.20f), FramePaint);
            for (int i = -1; i <= 1; i++)
            {
                float x = i * spacing;
                if (i != 0)
                {
                    var neighbor = cyFillCells[i < 0 ? 0 : 1];
                    var shell = look;
                    neighbor.Draw(w, shell, k);
                    neighbor.T.localPosition = Vector3.right * x;
                }
                cyBack.Head(new Vector3(x, bar - 0.15f, 0), 0.082f, 0.25f);
                float len = bar - 0.24f - tip;
                cyBack.Pin(new Vector3(x, tip + len * 0.5f, 0), outlet, len, SteelBright);
                if (!inject) DrawVapor(x, port, r, cycle.Change, 1f - cycle.Change, w.Tabless);
                else if (cycle.Working)
                {
                    float level = Mathf.Lerp(c.Base + 0.2f, c.GrooveY - c.GrooveHalf, look.Liquid) * k;
                    cyBack.Pane(new Vector3(x, (tip + level) * 0.5f, 0), new Vector3(outlet, tip - level, outlet), WithAlpha(Liquid, 0.85f));
                }
            }
            Labels.Add((inject ? "한 줄로 내려온 노즐" : "공기를 빼요", new Vector3(0, bar - 0.1f, 0)));
            Labels.Add((w.Tabless ? "캡 가운데 구멍" : "열린 캔", new Vector3(-spacing, port, 0)));
            if (inject) Labels.Add(("전해액 높이", new Vector3(0, Mathf.Lerp(c.Base + 0.2f, c.GrooveY - c.GrooveHalf, look.Liquid) * k, -r * 0.4f)));
        }

        void DrawCapTool(WorkpieceSpec w, CanShape c, CylinderCycle cycle, ref CanLook look)
        {
            float k = CanScale(w), r = c.R * k;
            look.Cap = true;
            look.CapLift = (1f - (w.Tabless ? cycle.Change : cycle.CapDrop)) * SealLayout.Lift / k;
            float y = (c.Seat + look.CapLift) * k;
            float face = (w.Tabless ? c.Seat + CapRim(c) : c.Height + c.Dia * 0.012f) * k + look.CapLift * k;
            cyBack.Drum(Vector3.up * (face + 0.05f + (1f - cycle.Reach) * 0.19f), r * 0.46f, 0.10f, ToolBlue);
            if (!w.Tabless)
            {
                float core = w.CoreMm * k * 0.5f;
                float z = Mathf.Lerp(core, RollRadius(w, c), 0.30f);
                Vector3 tip = new Vector3(0, CapTabY(c, look, k), z);
                if (cycle.CapWeld < 1f)
                {
                    float gap = (1f - cycle.Approach) * SealLayout.Lift;
                    cyBack.Pin(tip + Vector3.back * (0.13f + gap), 0.028f, 0.26f, Copper).Rot(0, 0, 0);
                    cyBack.Spark(tip, cycle.CapWeld, SpotSize(w) * 1.8f);
                }
                Labels.Add(("양극 탭 용접", tip));
            }
            Labels.Add((w.Tabless ? "구멍 있는 캡" : "양극 캡", new Vector3(0, y + 0.05f, 0)));
            Labels.Add(("고무 고리", new Vector3(-r, y, 0)));
        }

        static float CapTabY(CanShape c, CanLook look, float k) =>
            (c.Height + c.Dia * 0.012f - Mathf.Max(0.5f, c.Dia * 0.02f) + look.CapLift) * k;

        void DrawCapTab(WorkpieceSpec w, CanShape c, CanLook look, float weld)
        {
            float k = CanScale(w), y = CapTabY(c, look, k);
            float z = Mathf.Lerp(w.CoreMm * 0.5f * k, RollRadius(w, c), 0.30f);
            cyBack.Mark(new Vector3(0, (c.Seat * k + y) * 0.5f, z),
                new Vector3(c.Dia * 0.16f * k, y - c.Seat * k, c.Dia * 0.014f * k), Alu, 0.76f);
            cyBack.Pin(new Vector3(0, y, z), SpotSize(w) * weld, 0.014f, Gold);
        }

        void DrawCollectorEdge(CanShape c, CanLook look, float k)
        {
            // 잘린 양쪽 면에서 집전판의 가장자리가 홈에 눌려 붙는 모습을 보인다.
            float y = (c.RollTop + c.Dia * 0.018f) * k;
            float inner = (c.InnerR - CanProfile.GrooveAt(c, c.GrooveY, look.Bead)) * k;
            for (int i = -1; i <= 1; i += 2)
            {
                var side = CyRadial(i * (look.Cut * 0.5f + 2f) * Mathf.Deg2Rad);
                var tip = side * (inner - 0.026f * (1f - look.Crimp)) + Vector3.up * (c.GrooveY * k);
                cyBack.Line(side * inner + Vector3.up * y, tip, 0.018f, Copper, 0.8f);
            }
        }

        void DrawDie(CanShape c, CylinderCycle cycle, CanLook look, float k)
        {
            // 실제 단면의 제일 높은 점을 금형 바닥으로 쓴다. 압력이 낮으면 덜 내려온다.
            int n = CanProfile.Fill(c, look.Bead, look.Crimp, cyOuter, cyInner);
            var edge = cyOuter[n - 1];
            float y = edge.y * k + (1f - cycle.Reach) * SealLayout.Lift;
            float r = c.R * k, lip = edge.x * k;
            cyDieOuter[0] = new Vector2(r + 0.065f, y);
            cyDieOuter[1] = new Vector2(r + 0.085f, y + 0.025f);
            cyDieOuter[2] = new Vector2(r + 0.085f, y + SealLayout.DieHeight);
            cyDieInner[0] = new Vector2(lip - 0.015f, y);
            cyDieInner[1] = new Vector2(lip - 0.034f, y + 0.025f);
            cyDieInner[2] = new Vector2(lip - 0.034f, y + SealLayout.DieHeight);
            cyDie.Shape((y, lip, r).GetHashCode(), cyDieOuter, cyDieInner, 3, SealLayout.Cut, 1f);
            cyDie.Paint(ShaftSteel, 0.78f, 0.88f);
            for (int i = -1; i <= 1; i += 2)
                cyBack.Pin(new Vector3(i * r, y + SealLayout.DieHeight + 0.11f, 0), 0.04f, 0.22f, SteelBright);
            Labels.Add(("누르는 금형", new Vector3(-r, y + 0.11f, 0)));
            Labels.Add(("안으로 말리는 끝", new Vector3(lip, edge.y * k, 0)));
        }

        void DrawSleeve(CanShape c, CylinderCycle cycle, float k, ref CanLook look)
        {
            look.Sleeve = Mathf.Max(0.001f, cycle.Change);
            look.SleeveLift = (1f - cycle.Approach) * (c.Height + SealLayout.Clearance / k);
            float r = c.R * k, lift = look.SleeveLift * k;
            for (int i = -1; i <= 1; i += 2)
            {
                cyBack.BlockAt(new Vector3(i * (r + 0.22f), 0.75f, 0), new Vector3(0.14f, 1.45f, 0.40f), FramePaint);
                cyBack.BlockAt(new Vector3(i * (r + 0.05f + cycle.Return * 0.12f), lift + CanStageHeight - 0.05f, 0),
                    new Vector3(0.065f, 0.12f, 0.12f), ShaftSteel);
                for (int j = 0; j < 5; j++)
                    cyBack.Mark(new Vector3(i * (r + 0.14f), (j + 0.5f) * CanStageHeight / 5f, 0),
                        new Vector3(0.028f, 0.065f, 0.33f), Color.Lerp(DarkSteel, Warn, Bell(cycle.Change)));
            }
            Labels.Add(("절연 튜브", new Vector3(0, lift + CanStageHeight * 0.5f, -r)));
            Labels.Add(("열로 줄여요", new Vector3(r + 0.2f, CanStageHeight * 0.5f, 0)));
        }

        void DrawRivet(WorkpieceSpec w, CanShape c, CylinderCycle cycle, ref CanLook look)
        {
            float k = CanScale(w), r = c.R * k;
            look.Plug = Mathf.Max(0.001f, cycle.Approach);
            float rim = CapRim(c);
            float y = (c.Seat + rim + c.Dia * 0.2f * (1f - Ease(look.Plug))) * k;
            cyBack.Pin(Vector3.up * (y + rim * 0.28f * k + 0.09f + 0.24f * cycle.Return), r * 0.09f, 0.18f, ShaftSteel);
            var at = Vector3.up * (y + rim * 0.28f * k);
            const int steps = 20;
            Vector3 point = at + CyRadial(0f) * r * 0.15f;
            for (int j = 0; j < steps; j++)
            {
                float u = Mathf.Clamp01(cycle.Change * steps - j);
                if (u <= 0f) break;
                var next = at + CyRadial((j + u) * Mathf.PI * 2f / steps) * r * 0.15f;
                cyBack.Line(point, next, SpotSize(w) * 0.23f, Gold, 0.6f);
                point = next;
            }
            if (cycle.Working) cyBack.Laser(point, 0.32f, cycle.Change);
            Labels.Add(("주액구 마개", at));
            Labels.Add(("가장자리 용접", point + Vector3.right * r));
        }

        // 굵은 셀은 통로가 넓어 안쪽 변이 접힌다. 폭에 맞춰 덜 휘게 한다.
        static float RailWave(float half) => Mathf.Min(SealLayout.Wave, 0.1f / half);

        static Vector3 ExitPoint(float u, float wave) => new Vector3(u * SealLayout.RailLength,
            -SealLayout.Drop * Phase(u, 0.75f, 1f), wave * Mathf.Sin(2f * Mathf.PI * u));

        static Vector3 RailOffset(int j, float half, float wave)
        {
            float u = (float)j / SealLayout.RailSteps;
            float dz = 2f * Mathf.PI * wave * Mathf.Cos(2f * Mathf.PI * u);
            return new Vector3(-dz, 0, SealLayout.RailLength).normalized * half + Vector3.up * 0.055f;
        }

        Vector3 DrawExit(float r, float progress)
        {
            // 회전판의 접선에서 통로로 보낸다. 같은 곡선에서 레일의 양 변과 셀의 중심을 구한다.
            float track = r + 0.24f, half = r + 0.11f, wave = RailWave(half);
            var center = new Vector3(-track, -0.09f, 0);
            cyBack.Drum(center, track + r + 0.04f, 0.16f, FramePaint, -progress * 180f);
            for (int i = 0; i < 4; i++)
                cyBack.Drum(center + CyRadial((i * 0.5f + progress) * Mathf.PI) * track + Vector3.up * 0.078f,
                    r * 0.81f, 0.016f, ShaftSteel);
            for (int j = 0; j < SealLayout.RailSteps; j++)
            {
                var a = ExitPoint((float)j / SealLayout.RailSteps, wave);
                var b = ExitPoint((float)(j + 1) / SealLayout.RailSteps, wave);
                var direction = b - a;
                var mid = (a + b) * 0.5f;
                var bed = cyBack.Mark(mid - Vector3.up * 0.04f, new Vector3(direction.magnitude * 1.7f, 0.08f, half * 2f), FramePaint);
                bed.T.localRotation = Quaternion.FromToRotation(Vector3.right, direction);
                for (int side = -1; side <= 1; side += 2)
                {
                    cyBack.Line(a + RailOffset(j, side * half, wave), b + RailOffset(j + 1, side * half, wave), 0.042f, SteelBright, 0.85f);
                }
            }
            var at = ExitPoint(progress, wave);
            Labels.Add(("다음 공정으로", at + Vector3.up * CanStageHeight));
            Labels.Add(("경사 레일", ExitPoint(0.94f, wave)));
            return at;
        }

        void DrawSealRisks(WorkpieceSpec w, CanShape c, CanLook look, Vector3 at, float k, Cy action)
        {
            float r = c.R * k;
            if (action == Cy.Bead && look.Bead > 0f && SealRisk(w, "can_crack"))
            {
                float y = c.GrooveY * k;
                Vector3 prev = default;
                for (int j = 0; j <= 6; j++)
                {
                    float level = c.GrooveY + (j - 3) * c.GrooveHalf * 0.46f;
                    float radius = (c.R - CanProfile.GrooveAt(c, level, look.Bead)) * k;
                    var point = CyRadial(j % 2 == 0 ? -0.25f : -0.16f) * (radius + 0.005f) + Vector3.up * (level * k);
                    if (j > 0) cyBack.Line(prev, point, 0.012f, CarbonBlack);
                    prev = point;
                }
                Labels.Add(("금이 갈 위험", new Vector3(0, y, -r)));
            }
            bool leak = action == Cy.Crimp && look.Crimp > 0f && SealRisk(w, "leak");
            cyDrop.On = leak;
            if (leak)
            {
                var point = at + CyRadial(1.14f) * (r + 0.02f) + Vector3.up * (c.Seat * k - 0.08f * look.Crimp);
                cyDrop.Put(point, new Vector3(0.064f, 0.105f, 0.064f) * Mathf.Sqrt(look.Crimp));
                Labels.Add(("샐 위험", point));
            }
        }

        static Pose CylinderSealPose(string stepId, string tag, WorkpieceSpec w)
        {
            float d = w.DiaMm * CanScale(w);
            switch (tag)
            {
                case "insert": return new Pose(-0.30f, 1.5f, 0.1f, -12, 18, 6.9f + d);
                case "weld": return w.Tabless ? new Pose(0, 0.55f, 0, -10, -26, 3.85f + d)
                    : new Pose(0, 0.85f, 0, -8, 7, 4.35f + d);
                case "bead": return new Pose(.12f, .91f, 0, -12, 10, 4.52f + .52f*d);
                case "dry": return new Pose(0, 1f, 0, -12, 14, 4.8f + d);
                case "vacuum":
                case "inject": return new Pose(0, 1.10f, 0, -9, 19, 4.94f + d);
                case "cap":
                case "crimp": return new Pose(0, 1.04f, 0, -12, 15, 4.76f + d * 0.7f);
                case "sleeve": return new Pose(0, 1.50f, 0, -14, 12, 6.55f + d);
                case "plug": return new Pose(0, 0.93f, 0, -13, 44, 3.94f + d);
                default: return new Pose(SealLayout.RailLength * 0.5f, 0.65f, 0, -7, 27, 5.8f + d);
            }
        }

        void DisposeCylinderSealScenes()
        {
            cySealCell?.Dispose();
            if (waitingCans != null) foreach (var cell in waitingCans) cell.Dispose();
            if (cyFillCells != null) foreach (var cell in cyFillCells) cell.Dispose();
            cyDie?.Dispose();
        }
    }
}
