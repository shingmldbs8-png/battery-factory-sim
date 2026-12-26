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
            public const float Roller = 0.12f, DieHeight = 0.18f;
            public const float BarY = 2.02f, NozzleLift = 0.30f, Outlet = 0.024f;
            public const float RailLength = 2.56f, Wave = 0.39f, Drop = 0.24f;
            public const int RailSteps = 32, BeltSteps = RailSteps+2, Mist = 16;
            public const float RailHeight = .16f, RailWidth = .037f, SeatLip = .039f;
        }

        CylinderRig cyBack;
        CanView cySealCell;
        CanView[] cyFillCells;
        LatheMesh cyDie;
        P cyDrop;
        readonly Vector2[] cyOuter = new Vector2[CanProfile.Points], cyInner = new Vector2[CanProfile.Points];
        readonly Vector2[] cyDieOuter = new Vector2[3], cyDieInner = new Vector2[3];

        void BuildCylinderSeal(Transform g)
        {
            cyBack = new CylinderRig(g, 144);
            cySealCell = new CanView(g, "cyl_cell");
            cyFillCells = new[] { new CanView(g, "cyl_left", 14), new CanView(g, "cyl_right", 14) };
            cyDie = new LatheMesh(g, "cyl_die", StageSteel, 3);
            BuildSealRigs(g);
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
            SelectSealRig(action,w.Tabless,r);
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
            float mouth = c.OpenHeight*k;
            cyBack.Drum(center-Vector3.up*.205f,track+r+.09f,.35f,FramePaint,-a*Mathf.Rad2Deg);
            cyBack.Drum(center+Vector3.up*.105f,track-r-.035f,.27f,HousingPaint,-a*Mathf.Rad2Deg);
            cyBack.Drum(center+Vector3.up*.25f,.168f,.055f,SteelBright);
            for (int i = 0; i < 6; i++)
            {
                float angle = a+i*Mathf.PI/3f;
                var slot = center+CyRadial(angle)*track;
                // 별 바퀴의 반달은 바깥쪽으로 열린다. 아래 단자가 들어갈 자리를 남긴다.
                var pocket = sealPockets[i];
                RingSection(pocket,slot,r+.055f,r,0,.23f,180,HousingPaint);
                pocket.T.localRotation = Quaternion.Euler(0,-angle*Mathf.Rad2Deg,0);
                if (i > 0) RingSection(sealBlanks[i-1],slot,r,c.InnerR*k,0,mouth,0,Steel);
                RingSection(turretSeats[i],slot,r+.052f,r*.51f,-.03f,0,0,ShaftSteel);
            }
            float lift = (mouth-c.RollBottom*k+SealLayout.Clearance)*(1f-cycle.Change);
            look.RollLift = lift/k;
            float top = c.RollTop*k+lift+(w.Tabless ? c.UpperPlate*k : RollCone(w,c));
            float face = top+SealLayout.Clearance*(1f-cycle.Reach);
            cyBack.Drum(at+Vector3.up*(face+.035f),r*.69f,.07f,SteelBright);
            insertSocket.localPosition = at+Vector3.up*(face+.07f);
            insertRam.localPosition = at+Vector3.up*3.56f;
            MachineRig.Vertical(insertStem,insertSocket.localPosition+Vector3.up*.17f,3.56f,.095f);
            // 누름봉과 안내 입구가 같은 자리를 따라간다. 뒤쪽 안내대에서 앞뒤 차이를 잇는다.
            cyBack.BlockAt(new Vector3(0,3.72f,1.43f),new Vector3(3.78f,.32f,.26f),FramePaint);
            cyBack.BlockAt(new Vector3(at.x,3.76f,1.43f+at.z*.5f),new Vector3(.48f,.28f,.27f+at.z),HousingPaint);
            RingSection(funnel,at,r+.022f,c.InnerR*k,mouth,mouth+.093f,SealLayout.Cut,SteelBright,.045f);
            cyBack.BlockAt(center+Vector3.up*((mouth+.25f)*.5f),new Vector3(.129f,mouth-.19f,.129f),FramePaint);
            cyBack.Line(center+Vector3.up*(mouth+.044f),
                at-CyRadial(a)*(r+.023f)+Vector3.up*(mouth+.044f),.075f,SteelBright,.82f);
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
                joint = Vector3.down * (c.StudRise * k);
                float face = joint.y - (1f - cycle.Reach) * 0.42f;
                cyBack.Pin(Vector3.up*(face-.052f),r*.157f,.104f,Copper);
                terminalSocket.localPosition = Vector3.up*(face-.104f);
                MachineRig.Vertical(terminalStem,Vector3.up*(face-.275f),-.79f,.092f);
                cyBack.Pin(Vector3.up * ((c.RollBottom + c.Base) * k * 0.5f), r * 0.105f, (c.RollBottom - c.Base) * k, Alu);
                Labels.Add(("양극 단자", joint+Vector3.right*(r+.16f)));
                Labels.Add(("절연 고리", new Vector3(-r-.17f, .16f, 0)));
            }
            else
            {
                joint = Vector3.up * ((c.RollBottom - c.Dia * 0.001f) * k);
                float rod = c.OpenHeight * k + 0.15f;
                float tip = Mathf.Lerp(rod, joint.y, cycle.Reach);
                cyBack.Pin(Vector3.up * (tip + rod * 0.5f), core * 0.70f, rod, Copper);
                weldSocket.localPosition = Vector3.up*(tip+rod);
                MachineRig.Vertical(bottomStem,Vector3.up*(tip+rod+.17f),3.66f,.081f);
                // 2개의 굵은 전선은 왼쪽 기둥에 고정하고 위쪽만 용접봉을 따라 움직인다.
                for (int side = 0; side < 2; side++)
                {
                    float y = side == 0 ? -.07f : tip+rod+.144f;
                    var from = new Vector3(-.071f,y,0);
                    for (int j = 1; j <= 5; j++)
                    {
                        float u = j*.2f;
                        var to = new Vector3(Mathf.Lerp(-.071f,-.98f,u),y-.068f*Bell(u),.25f*u*u);
                        MachineRig.Connect(sealWire[side*5+j-1],from,to,.077f);
                        from = to;
                    }
                    cyBack.BlockAt(new Vector3(-.98f,y,.20f),new Vector3(.217f,.161f,.194f),HousingPaint);
                }
                cyBack.Pin(Vector3.up * (c.Base * k * 0.5f), size, c.Base * k, Steel);
                Labels.Add(("가운데 용접봉", new Vector3(-r-.26f, CanStageHeight * 0.7f, 0)));
                Labels.Add(("음극 탭과 바닥", joint+Vector3.right*(r+.19f)));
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
            // 대표 구성. 열린 문 안쪽 판에서 열을 주고 수분은 캔 안에서 위로 빠진다.
            float k = CanScale(w), r = c.R*k;
            DrawOvenRack(c,k,w.Tabless);
            float heat = Mathf.InverseLerp(40f,110f,w.DryTempC)*cycle.Approach;
            float moisture = (float)(NotchingDryingStep.ResidualMoisturePpm(w.DryTempC,w.DryHours*cycle.Change) /
                                    NotchingDryingStep.ResidualMoisturePpm(w.DryTempC,0));
            foreach (var panel in ovenHeat) panel.Paint(Color.Lerp(DarkSteel,new Color(1f,.23f,.07f),heat));
            float y = (w.Tabless ? PortY(c) : c.OpenHeight) * k;
            DrawVapor(0f, y, r, cycle.Change, moisture, w.Tabless);
            Labels.Add(("따뜻한 방", new Vector3(-.84f, 1.24f, 0)));
            Labels.Add(("빠져나가는 수분", new Vector3(.49f, y + 0.19f, 0)));
        }

        void DrawVapor(float x, float y, float r, float progress, float amount, bool hole)
        {
            // 화면용 값. 구멍에서 올라온 알갱이는 양쪽으로 나뉘어 노즐 옆으로 빠진다.
            int lane = x < 0 ? 0 : x > 0 ? 2 : 1;
            float left = Mathf.Sqrt(Mathf.Clamp01(amount));
            float count = SealLayout.Mist*left;
            for (int j = 0; j < SealLayout.Mist; j++)
            {
                var particle = sealVapor[lane*SealLayout.Mist+j];
                if (progress <= 0 || progress >= 1 || j >= count) { particle.Hide(); continue; }
                float u = Mathf.Repeat(progress*2.28f+j*.381966f+lane*.17f,1);
                float side = j%2 == 0 ? -1 : 1;
                float spread = Ease(Phase(u,0,.39f));
                float start = r*(hole ? .036f : .36f);
                float drift = Mathf.Lerp(start,.126f+.078f*Hash(j+lane),spread);
                float dx = side*(drift+.027f*Mathf.Sin(7*u+j)*spread);
                float height = u*(.64f+.11f*Hash(j+6));
                var p = new Vector3(x+dx,y+height,.078f*spread*Hash(j));
                float fade = Mathf.Min(1,6f*Bell(u))*Mathf.Clamp01(count-j);
                float width = (.036f+.018f*Hash(j+2))*(.76f+.24f*left);
                particle.Put(p,new Vector3(width,width*1.24f,width))
                    .Paint(WithAlpha(Color.Lerp(Solvent,Color.white,.24f),.88f*fade),.64f);
            }
        }

        void DrawNozzles(WorkpieceSpec w, CanShape c, CylinderCycle cycle, CanLook look, bool inject)
        {
            float k = CanScale(w), r = c.R * k, spacing = r * 2f + 0.11f;
            float port = (w.Tabless ? PortY(c) : c.OpenHeight) * k;
            float lift = SealLayout.NozzleLift * (1f - (inject ? cycle.Reach : 0f));
            float bar = SealLayout.BarY + lift, tip = port + lift;
            float outlet = w.Tabless ? r * 0.082f : SealLayout.Outlet;
            // 대표 구성. 진공 방 앞을 열고 양옆과 뒤에만 유리를 남긴다.
            float roof = 1.83f+.25f*(inject ? cycle.Return : 1f-cycle.Approach);
            sealCover.localPosition = Vector3.up*roof;
            nozzleBeam.localPosition = Vector3.up*bar;
            var clear = new Color(.73f,.83f,.89f,.062f);
            cyBack.Pane(new Vector3(0,roof-.91f,.58f),new Vector3(2.99f,1.8f,.021f),clear);
            cyBack.Pane(new Vector3(0,roof,.02f),new Vector3(2.99f,.017f,1.13f),clear);
            for (int i = 0; i < 2; i++)
            {
                float sign = 2*i-1;
                cyBack.Pane(new Vector3(sign*1.46f,roof-.91f,.02f),new Vector3(.019f,1.8f,1.1f),clear);
                cyBack.BlockAt(new Vector3(sign*1.68f,2.52f,.738f),new Vector3(.244f,.19f,1.4f),HousingPaint);
                cyBack.BlockAt(new Vector3(sign*1.626f,bar,.111f),new Vector3(.37f,.158f,.354f),FramePaint);
                cyBack.BlockAt(new Vector3(sign*1.57f,roof,.48f),new Vector3(.209f,.092f,.234f),FramePaint);
                MachineRig.Vertical(beamRods[i],new Vector3(sign*1.68f,1.57f,.21f),2.50f,.084f);
                MachineRig.Vertical(coverRods[i],new Vector3(sign*1.60f,roof,.48f),2.48f,.057f);
            }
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
                SeatCan(i+1,x,r);
                injectors[i+1].localPosition = new Vector3(x,bar-.244f,0);
                sealPumps[i+1].localPosition = new Vector3(x,2.29f,0);
                // 뒤쪽 펌프에서 앞의 노즐까지 수평 관과 길이가 달라지는 수직 관을 잇는다.
                const float py = 2.09f;
                sealPipes[(i+1)*2].Put(new Vector3(x,py,.21f),new Vector3(.052f,.20f,.052f)).Rot(90,0,0);
                sealPipes[(i+1)*2+1].Put(new Vector3(x,(py+bar-.13f)*.5f,.027f),
                    new Vector3(.052f,Mathf.Abs(py-bar+.13f)*.5f,.052f));
                float len = bar-.244f-tip;
                cyBack.Pin(new Vector3(x, tip + len * 0.5f, 0), outlet, len, SteelBright);
                if (!inject) DrawVapor(x, port, r, cycle.Change, 1f - cycle.Change, w.Tabless);
                else if (cycle.Working)
                {
                    float level = Mathf.Lerp(c.Base + 0.2f, c.GrooveY - c.GrooveHalf, look.Liquid) * k;
                    cyBack.Pane(new Vector3(x, (tip + level) * 0.5f, 0), new Vector3(outlet, tip - level, outlet), WithAlpha(Liquid, 0.85f));
                }
            }
            Labels.Add((inject ? "한 줄로 내려온 노즐" : "공기를 빼요", new Vector3(spacing*.55f, bar - 0.1f, 0)));
            Labels.Add((w.Tabless ? "캡 가운데 구멍" : "열린 캔", new Vector3(-spacing, port, 0)));
            if (inject) Labels.Add(("전해액 높이", new Vector3(r+.052f, Mathf.Lerp(c.Base + 0.2f, c.GrooveY - c.GrooveHalf, look.Liquid) * k, -r * 0.4f)));
        }

        static readonly Vector3 CapTorchAxis = new Vector3(-.68f,-.18f,-.71f).normalized;

        void DrawCapTool(WorkpieceSpec w, CanShape c, CylinderCycle cycle, ref CanLook look)
        {
            float k = CanScale(w), r = c.R * k;
            look.Cap = true;
            look.CapLift = (1f - (w.Tabless ? cycle.Change : cycle.CapDrop)) * SealLayout.Lift / k;
            float y = (c.Seat + look.CapLift) * k;
            float face = (w.Tabless ? c.Seat + CapRim(c) : c.Height + c.Dia * 0.012f) * k + look.CapLift * k;
            float contact = face+(1f-cycle.Reach)*.19f;
            cyBack.Drum(Vector3.up*(contact+.028f),r*(w.Tabless ? .76f : .42f),.056f,ShaftSteel);
            capSocket.localPosition = Vector3.up*(contact+.056f);
            MachineRig.Vertical(pressStem,Vector3.up*(contact+.23f),2.52f,.099f);
            if (!w.Tabless)
            {
                float core = w.CoreMm * k * 0.5f;
                float z = Mathf.Lerp(core, RollRadius(w, c), 0.30f);
                Vector3 tip = new Vector3(0, CapTabY(c, look, k), z);
                float gap = SealLayout.Lift*(1f-cycle.Approach+Ease(Phase(cycle.Change,.26f,.39f)));
                // 캡이 내려갈 때 전극은 앞쪽으로 빠져 처음 높이에 남는다.
                tip.y += SealLayout.Lift-look.CapLift*k;
                // 비스듬한 용접봉의 축과 같은 방향으로 물러난다. 단면 앞을 비워 용접점을 보인다.
                var axis = CapTorchAxis;
                var end = tip+axis*gap;
                var pin = cyBack.Pin(end+axis*.19f,.014f,.38f,Copper);
                pin.T.localRotation = Quaternion.FromToRotation(Vector3.forward,axis);
                capTorch.localPosition = end+axis*.38f;
                capTorch.localRotation = Quaternion.FromToRotation(Vector3.up,axis);
                var guide = tip+axis*1.04f;
                MachineRig.Connect(capLead,end+axis*.56f,guide,.061f);
                cyBack.BlockAt(guide,new Vector3(.18f,.173f,.18f),HousingPaint);
                cyBack.BlockAt(new Vector3(guide.x,guide.y,(1.43f+guide.z)*.5f),
                    new Vector3(.125f,.11f,1.43f-guide.z),FramePaint);
                cyBack.Spark(tip,cycle.CapWeld,SpotSize(w)*1.8f);
                Labels.Add(("양극 탭 용접",new Vector3(-.69f,tip.y,-.77f)));
            }
            Labels.Add((w.Tabless ? "구멍 있는 캡" : "양극 캡", new Vector3(r+.22f, y + 0.05f, 0)));
            Labels.Add(("고무 고리", new Vector3(-r-.24f, y-.16f, 0)));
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
            // 실제로 여러 번 나누어 누르는 동작을 화면에서는 한 번으로 줄인다.
            float baseY = y+SealLayout.DieHeight;
            pressPlate.localPosition = Vector3.up*baseY;
            MachineRig.Vertical(pressStem,Vector3.up*(baseY+.093f),2.52f,.182f);
            Labels.Add(("누르는 금형", new Vector3(-r-.22f, y+.11f, 0)));
            Labels.Add(("안으로 말리는 끝", new Vector3(lip+.29f, edge.y*k-.11f, 0)));
        }

        void DrawSleeve(CanShape c, CylinderCycle cycle, float k, ref CanLook look)
        {
            float feed = Ease(Phase(cycle.Approach,0,.16f));
            float cut = Ease(Phase(cycle.Approach,.16f,.24f))-Ease(Phase(cycle.Approach,.24f,.34f));
            float down = Ease(Phase(cycle.Approach,.24f,1));
            look.Sleeve = Mathf.Max(.001f,cycle.Change);
            look.SleeveLift = (1-down)*(c.Height+SealLayout.Clearance/k);
            float r = c.R*k, lift = look.SleeveLift*k;
            float radius = r+(.12f+.9f*(1-look.Sleeve))*k+.022f*r;
            // 자르기 전에는 공급한 길이만 보인다. 칼이 지난 뒤 같은 크기의 셀 부품으로 넘긴다.
            bool attached = cycle.Approach < .24f;
            sleeveStock.On = attached;
            if (attached)
            {
                look.Sleeve = 0;
                float top = 2*CanStageHeight+SealLayout.Clearance+.005f;
                RingSection(sleeveStock,Vector3.zero,radius,radius-.022f*r,
                    top-.084f-feed*(CanStageHeight-.057f),top,0,SleeveColor);
                sleeveStock.Paint(SleeveColor,.62f,0);
            }
            float edge = lift+CanStageHeight-.084f;
            sealFilmRoll.localRotation = Quaternion.Euler(0,0,feed*CanStageHeight/.343f*Mathf.Rad2Deg);
            cyBack.Pin(new Vector3(-1.56f,2.24f,.91f),.072f,1.08f,ShaftSteel).Rot(0,0,0);
            cyBack.BlockAt(new Vector3(-1.56f,2.24f,1.31f),new Vector3(.38f,.38f,.24f),HousingPaint);
            // 납작한 튜브가 안내 롤에서 아래로 꺾여 벌어진다.
            cyBack.Mark(new Vector3(-1.217f,2.687f,0),new Vector3(.014f,.894f,.68f),SleeveColor);
            cyBack.Pin(new Vector3(-1.128f,3.134f,0),.083f,.742f,SteelBright).Rot(0,0,0);
            cyBack.Pin(new Vector3(-1.128f,3.134f,.88f),.035f,1.1f,ShaftSteel).Rot(0,0,0);
            cyBack.Mark(new Vector3(-.589f,3.223f,0),new Vector3(1.078f,.014f,.68f),SleeveColor);
            cyBack.Pin(new Vector3(-.05f,3.173f,0),.045f,.75f,SteelBright).Rot(0,0,0);
            cyBack.Pin(new Vector3(-.05f,3.173f,.88f),.023f,1.10f,ShaftSteel).Rot(0,0,0);
            for (int j = 0; j < 6; j++)
            {
                float a = (j+.5f)*Mathf.PI/12;
                cyBack.Mark(new Vector3(-1.128f-.089f*Mathf.Cos(a),3.134f+.089f*Mathf.Sin(a),0),
                    new Vector3(.026f,.014f,.68f),SleeveColor).Rot(0,0,90-a*Mathf.Rad2Deg);
                cyBack.Mark(new Vector3(-.05f+.05f*Mathf.Sin(a),3.173f+.05f*Mathf.Cos(a),0),
                    new Vector3(.015f,.014f,.68f),SleeveColor).Rot(0,0,-a*Mathf.Rad2Deg);
            }
            cyBack.Mark(new Vector3(0,3.15f,0),new Vector3(.014f,.05f,.68f),SleeveColor);
            sealCutter.localPosition = new Vector3(.419f-.308f*cut,3.137f,0);
            MachineRig.Connect(cutterRod,new Vector3(.82f,3.137f,0),sealCutter.localPosition,.061f);
            cyBack.BlockAt(new Vector3(.866f,3.137f,.231f),new Vector3(.176f,.184f,.66f),FramePaint);
            for (int i = 0; i < 2; i++)
            {
                float sign = i*2-1;
                float x = sign*(radius+.12f+.024f*cycle.Change);
                sealFingers[i].localPosition = new Vector3(x,edge,0);
                // 긴 안내대에서 짧은 블록이 미끄러진다.
                cyBack.BlockAt(new Vector3(sign*.873f,edge,.014f),new Vector3(.217f,.143f,1.16f),FramePaint);
                cyBack.BlockAt(new Vector3(x-sign*.027f,edge,-.25f),new Vector3(.065f,.067f,.56f),HousingPaint);
                MachineRig.Connect(fingerRods[i],new Vector3(sign*.87f,edge,-.49f),
                    new Vector3(x-sign*.025f,edge,-.49f),.054f);
                wrapHeat[i].Paint(Color.Lerp(DarkSteel,new Color(1f,.24f,.053f),Bell(cycle.Change)));
            }
            Labels.Add(("절연 튜브", new Vector3(-r-.22f, lift + CanStageHeight * 0.5f, -r)));
            Labels.Add(("열로 줄여요", new Vector3(r + 0.2f, CanStageHeight * 0.5f, 0)));
        }

        public static float RivetTraceWidth(WorkpieceSpec w) => SpotSize(w)*.23f;

        void DrawRivet(WorkpieceSpec w, CanShape c, CylinderCycle cycle, ref CanLook look)
        {
            float k = CanScale(w), r = c.R * k;
            look.Plug = Mathf.Max(0.001f, cycle.Approach);
            float rim = CapRim(c);
            float y = (c.Seat + rim + c.Dia * 0.2f * (1f - Ease(look.Plug))) * k;
            float withdraw = .24f*Ease(Phase(cycle.Change,0,.15f));
            cyBack.Pin(Vector3.up*(y+rim*.28f*k+.09f+withdraw),r*.09f,.18f,ShaftSteel);
            var at = Vector3.up * (y + rim * 0.28f * k);
            rivetSocket.localPosition = at+Vector3.up*(.18f+withdraw);
            MachineRig.Vertical(rivetStem,rivetSocket.localPosition+Vector3.up*.174f,2.29f,.081f);
            cyBack.BlockAt(new Vector3(-.57f,2.16f,.795f),new Vector3(.188f,.114f,1.29f),FramePaint);
            cyBack.BlockAt(new Vector3(-.285f,2.16f,1.31f),new Vector3(.77f,.16f,.233f),HousingPaint);
            const int steps = 20;
            Vector3 point = at + CyRadial(0f) * r * 0.15f;
            for (int j = 0; j < steps; j++)
            {
                float u = Mathf.Clamp01(cycle.Change * steps - j);
                if (u <= 0f) break;
                var next = at + CyRadial((j + u) * Mathf.PI * 2f / steps) * r * 0.15f;
                cyBack.Line(point, next, RivetTraceWidth(w), Gold, 0.6f);
                point = next;
            }
            if (cycle.Working)
            {
                cyBack.Line(plugOptic.localPosition,point,.009f,new Color(1f,.09f,.025f));
                cyBack.Spark(point,cycle.Change,.061f);
            }
            Labels.Add(("주액구 마개", at-Vector3.right*(r+.11f)));
            Labels.Add(("가장자리 용접", point + Vector3.right * r));
        }

        // 굵은 셀은 통로가 넓어 안쪽 변이 접힌다. 폭에 맞춰 덜 휘게 한다.
        static float RailWave(float half) => Mathf.Min(SealLayout.Wave, 0.1f / half);

        // 끝 구간은 옆으로 가는 속도를 0까지 줄인다. 끝에서 두 난간의 x가 같다.
        static Vector3 ExitPoint(float u, float wave)
        {
            float z = u < .75f ? Mathf.Sin(2*Mathf.PI*u) :
                -.64f-.36f*Mathf.Cos((u-.75f)*4*Mathf.PI);
            return new Vector3(u*SealLayout.RailLength,0,wave*z);
        }

        // 화면용 값. 고리의 뒤쪽까지 경사를 내려온 뒤 평평한 출구에 놓인다.
        static float ExitHeight(float x, float radius) =>
            -SealLayout.Drop*Phase(x,1.04f,SealLayout.RailLength-radius);

        static Vector3 BeltEdge(int j, float side, float half, float wave)
        {
            float u = Mathf.Clamp01((float)(j-1)/SealLayout.RailSteps);
            var center = ExitPoint(u,wave);
            float dz = u < .75f ? 2*Mathf.PI*wave*Mathf.Cos(2*Mathf.PI*u) :
                1.44f*Mathf.PI*wave*Mathf.Sin((u-.75f)*4*Mathf.PI);
            var tangent = new Vector3(SealLayout.RailLength,0,dz).normalized;
            // 0과 1은 셀 중심의 양 끝이다. 양쪽에 고리 한 반지름보다 긴 받침을 더한다.
            if (j == 0) center -= tangent*half;
            if (j == SealLayout.BeltSteps) center += Vector3.right*half;
            var p = center+new Vector3(-tangent.z,0,tangent.x)*(side*half);
            p.y = ExitHeight(p.x,half-.11f+SealLayout.SeatLip);
            return p;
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
            cyBack.Drum(center-Vector3.up*.33f,track*.65f,.53f,HousingPaint);
            FitExitBelt(half,wave);
            float radius = r+SealLayout.SeatLip;
            for (int i = 0; i < sealStands.Length; i++)
            {
                var p = ExitPoint(i*.25f,wave);
                if (i == sealStands.Length-1) p.x += half*.55f;
                p.y = ExitHeight(p.x,radius);
                sealStands[i].localPosition = new Vector3(p.x,-.30f,p.z);
                cyBack.BlockAt(new Vector3(p.x,(p.y-.43f)*.5f,p.z),
                    new Vector3(.29f,p.y+.27f,.178f),ShaftSteel);
            }
            var at = ExitPoint(progress,wave);
            float ground = ExitHeight(at.x,radius);
            at.y = ExitHeight(at.x-radius,radius);
            // 수평 고리 아래의 받침은 경사에서 높이 차이를 채운다.
            float rise = at.y-ground;
            cyBack.Drum(at-Vector3.up*(rise*.5f+.016f),r*.69f,rise+.032f,HousingPaint);
            at.y += .038f;
            SeatCan(1,0,r);
            sealNests[1].T.localPosition = at;
            Labels.Add(("다음 공정으로", at + Vector3.up * CanStageHeight));
            Labels.Add(("경사 레일", BeltEdge(30,-1,half,wave)));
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
                case "insert": return new Pose(-.24f,1.515f,0,8,8,6.06f+.05f*d);
                case "weld": return w.Tabless ? new Pose(0,.54f,0,-12,-17,4.32f+.37f*d)
                    : new Pose(0,.85f,0,-10,6,4.36f+.49f*d);
                case "bead": return new Pose(.12f, .91f, 0, -12, 10, 4.52f + .52f*d);
                case "dry": return new Pose(-.23f,.94f,0,-11,9,5.28f+.35f*d);
                case "vacuum":
                case "inject": return new Pose(0,1.097f,0,-7,9,5.12f+.26f*d);
                case "cap":
                case "crimp": return new Pose(0,1,0,-13,8,4.68f+.29f*d);
                case "sleeve": return new Pose(-.30f,1.60f,0,-3,0,6.35f+.09f*d);
                case "plug": return new Pose(0,.98f,0,-22,33,4.06f+.35f*d);
                default: return new Pose(1.14f,.64f,0,-8,23,5.09f+.23f*d);
            }
        }

        void DisposeCylinderSealScenes()
        {
            DisposeSealRigs();
            cySealCell?.Dispose();
            if (waitingCans != null) foreach (var cell in waitingCans) cell.Dispose();
            if (cyFillCells != null) foreach (var cell in cyFillCells) cell.Dispose();
            cyDie?.Dispose();
        }
    }
}
