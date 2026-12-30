// 파우치 조립 확대 장면. 틀 치수와 도구의 이동 거리는 화면용 값이다.
// 대표 구성. 제품 중심을 기준으로 레일과 축의 길이만 맞춘다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        static readonly Color PzInk = new Color(.10f,.11f,.12f);
        static readonly Color PzWhite = new Color(.86f,.87f,.88f);
        static readonly Color PzFilm = new Color(.79f,.82f,.87f);

        static P Stock(Transform g, string name, Color color, bool paint = false, bool round = false)
        {
            var p = round ? Cyl(g,color) : Box(g,color);
            p.T.name = name;
            p.R.sharedMaterial = paint ? StagePaint : StageSteel;
            return p.Paint(color,paint ? .5f : .54f,paint ? 0 : .85f);
        }

        static P Bar(MachineRig r) => Stock(r.Root,"bar",ShaftSteel);
        static P Shoe(MachineRig r) => Stock(r.Root,"shoe",PzInk,true);
        static P Tube(MachineRig r) => Stock(r.Root,"shaft",SteelBright,false,true);

        static void Join(P p, Vector3 a, Vector3 b, float diameter)
        {
            var v = b-a;
            p.Put((a+b)*.5f,new Vector3(diameter,.5f*v.magnitude,diameter));
            if (p.On) p.T.localRotation = Quaternion.FromToRotation(Vector3.up,v);
        }

        const float DeckY = -.85f;
        static void Post(P p, float x, float z, float high, float width, float low = DeckY) =>
            p.Put(new Vector3(x,(low+high)*.5f,z),new Vector3(width,high-low,width));

        static void Along(P p, float x, float y, float a, float b, float width, float height) =>
            p.Put(new Vector3(x,y,(a+b)*.5f),new Vector3(width,height,Mathf.Abs(a-b)));

        // 이송대와 막대를 한 좌표계에 둔다. 두 끝은 안내 블록과 몸통 안에서 끝난다.
        sealed class Lift
        {
            readonly Transform guide;
            readonly P rod;
            public Lift(MachineRig r, string name)
            {
                var unit = new MachineRig(r.Root,name);
                guide = unit.Mount("pzram",Vector3.zero);
                rod = Tube(unit);
                rod.T.name = "piston";
            }

            public void Fit(Vector3 seat, float high, float diameter = .085f)
            {
                guide.localPosition = new Vector3(seat.x,high,seat.z);
                Join(rod,seat,guide.localPosition,diameter);
            }
        }

        sealed class Picker
        {
            readonly Transform pad, slide;
            readonly Lift lift;
            readonly P arm, rail, runner;
            readonly P[] posts;
            /// <summary>shared: 레일과 기둥은 다른 그리퍼의 것을 같이 쓴다.</summary>
            public Picker(MachineRig r, bool shared = false)
            {
                pad = r.Mount("pzpad",Vector3.zero);
                slide = r.Mount("pzslide",Vector3.zero);
                lift = new Lift(r,"pickup");
                arm = Bar(r);
                if (shared) return;
                rail = Shoe(r);
                runner = Tube(r);
                posts = Many(2,()=>Bar(r));
            }

            public void Fit(Vector3 contact, float x0, float x1, float rear, float y)
            {
                pad.localPosition = contact;
                lift.Fit(contact+Vector3.up*.12f,y);
                slide.localPosition = new Vector3(contact.x,y+.13f,rear-.16f);
                Along(arm,contact.x,y+.13f,contact.z,rear-.16f,.17f,.103f);
                if (rail==null) return;
                rail.Span(x0,x1,y+.035f,.19f,rear,.18f);
                Join(runner,new Vector3(x0,y+.13f,rear-.106f),new Vector3(x1,y+.13f,rear-.106f),.065f);
                Post(posts[0],x0,rear,y+.31f,.154f);
                Post(posts[1],x1,rear,y+.31f,.154f);
            }
        }

        // 4개 기둥과 위쪽 열린 틀. 양끝 안내 부품은 간격만 바꾼다.
        sealed class Gate
        {
            readonly P[] shafts, beams;
            readonly Transform[] feet = new Transform[4], heads = new Transform[4];
            readonly P cross;
            public Gate(MachineRig r)
            {
                shafts = Many(4,()=>Tube(r));
                for (int i=0;i<4;i++)
                {
                    feet[i] = r.Mount("pzfoot",Vector3.zero);
                    heads[i] = r.Mount("pzjoint",Vector3.zero);
                }
                beams = Many(4,()=>Bar(r));
                cross = Bar(r);
            }

            public void Fit(float x, float z, float dx, float dz, float y, float at, float bottom)
            {
                for (int i=0;i<4;i++)
                {
                    float px = x+(i%2==0 ? -dx : dx), pz = z+(i<2 ? -dz : dz);
                    Join(shafts[i],new Vector3(px,bottom,pz),new Vector3(px,y+.12f,pz),.088f);
                    feet[i].localPosition = new Vector3(px,bottom,pz);
                    heads[i].localPosition = new Vector3(px,y-.07f,pz);
                    if (i<2) Along(beams[i],px,y,z-dz-.08f,z+dz+.08f,.16f,.14f);
                    else beams[i].Span(x-dx,x+dx,y-.06f,.12f,z+(i==2 ? -dz : dz),.13f);
                }
                Along(cross,at,y,z-dz,z+dz,.24f,.16f);
            }
        }

        sealed class CatchBox
        {
            readonly P floor;
            readonly P[] walls;
            public CatchBox(MachineRig r)
            {
                floor = Shoe(r);
                walls = Many(4,()=>Bar(r));
            }
            public void Fit(float x,float z,float w,float d,float lip)
            {
                floor.Put(new Vector3(x,DeckY+.045f,z),new Vector3(w,.09f,d));
                float h = lip-DeckY, y = lip-h*.5f;
                for (int i=0;i<2;i++)
                {
                    float sign = i==0 ? -1 : 1;
                    walls[i].Put(new Vector3(x+sign*(w-.04f)*.5f,y,z),new Vector3(.04f,h,d));
                    walls[i+2].Put(new Vector3(x,y,z+sign*(d-.04f)*.5f),new Vector3(w,h,.04f));
                }
            }
        }

        sealed class RollEnds
        {
            readonly Transform front, back;
            readonly P axle;
            public RollEnds(MachineRig r, bool across = false)
            {
                axle = Tube(r);
                front = r.Mount("pzcap",Vector3.zero);
                back = r.Mount("pzcap",Vector3.zero);
                front.localRotation = Quaternion.Euler(0,across ? 90 : 0,0);
                back.localRotation = Quaternion.Euler(0,across ? -90 : 180,0);
            }

            public void Fit(Vector3 center, Vector3 offset)
            {
                front.localPosition = center-offset;
                back.localPosition = center+offset;
                Join(axle,front.localPosition,back.localPosition,.081f);
            }
        }

        sealed class Nest
        {
            readonly Transform[] pin = new Transform[4];
            readonly P slab, foot;
            public Nest(MachineRig r)
            {
                for (int i=0;i<4;i++) pin[i] = r.Mount("pzpin",Vector3.zero);
                slab = Shoe(r);
                foot = Bar(r);
            }

            public void Fit(float x,float z,float half,float depth,float top)
            {
                slab.Put(new Vector3(x,top-.05f,z),new Vector3(2*half+.17f,.10f,2*depth+.17f));
                foot.Put(new Vector3(x,(top-.1f+DeckY)*.5f,z),new Vector3(2*half,top-.1f-DeckY,2*depth));
                for (int i=0;i<4;i++)
                    pin[i].localPosition = new Vector3(x+(i%2==0 ? -half : half),top,z+(i<2 ? -depth : depth));
            }
        }

        // 노칭. 시작 위치가 풀림 롤 왼쪽에 있는 동안에는 롤에서 나온 구간만 보인다.
        MachineRig feedFrame, sliceFrame, dieFrame, laserFrame, moveFrame, dryFrame;
        readonly Nest[] ndNest = new Nest[2];
        readonly Picker[] ndPick = new Picker[2];
        readonly CatchBox[] ndBin = new CatchBox[2];
        readonly Transform[] ndCore = new Transform[2];
        readonly RollEnds[] ndEnds = new RollEnds[2];
        readonly Transform[] ndOptics = new Transform[2], laserCars = new Transform[2];
        readonly P[] ndStrip = new P[2], ndEdge = new P[2], ndRoll = new P[2], ndGuide = new P[2],
            ndDie = new P[2], ndTool = new P[2], ndTable = new P[2], ndDuct = new P[2], ndPipe = new P[2],
            ndTrack = new P[2], ndAxis = new P[2], ndRail = new P[2], ndWebRoll = new P[2];
        readonly P[] ndPosts = new P[4], ndKnee = new P[4], ndHubs = new P[4];
        P ndRay, dieBridge;
        Gate dieGate, sliceGate;
        Lift dieDrive, sliceDrive;
        P sliceBridge, sliceHolder;
        P[] sliceBlades;
        Transform ndDoor, ndDial, ndOven, ndVac;
        P ndShelf, ndSkid, ndLine, ndRiser, ndGaugePipe;
        readonly P[] ndHeat = new P[2];

        void BuildNdFrame(Transform g)
        {
            var station = new MachineRig(g,"ndBase");
            station.Mount("pzbase",Vector3.zero);
            feedFrame = new MachineRig(g,"feedFrame");
            moveFrame = new MachineRig(g,"moveFrame");
            dieFrame = new MachineRig(g,"dieFrame");
            laserFrame = new MachineRig(g,"laserFrame");
            dryFrame = new MachineRig(g,"dryFrame");
            // 낱장 자르기. 네 칼날이 한 틀에 매달려 한 번만 내려온다.
            sliceFrame = new MachineRig(g,"sliceFrame");
            sliceGate = new Gate(sliceFrame);
            sliceDrive = new Lift(sliceFrame,"sliceLift");
            sliceBridge = Bar(sliceFrame);
            sliceHolder = Shoe(sliceFrame);
            sliceBlades = Many(NotchPieces,()=>Stock(sliceFrame.Root,"blade",SteelBright));
            dieGate = new Gate(dieFrame);
            dieDrive = new Lift(dieFrame,"punchLift");
            dieBridge = Bar(dieFrame);
            ndCutter = Shoe(dieFrame);
            ndRay = GlassBox(laserFrame.Root,Color.red,13);
            for (int i=0;i<2;i++)
            {
                ndHinge[i] = dryFrame.Mount("pzjoint",Vector3.zero);
                ndWalls[i] = Stock(dryFrame.Root,"ovenSide",PzWhite,true);
                ndBrackets[i] = Bar(moveFrame);
                ndNest[i] = new Nest(station);
                ndPick[i] = new Picker(moveFrame);
                ndBin[i] = new CatchBox(feedFrame);
                ndEnds[i] = new RollEnds(feedFrame);
                ndCore[i] = feedFrame.Mount("pzreel",Vector3.zero);
                ndStrip[i] = Box(feedFrame.Root,FoilLook.Dry(i==0));
                ndEdge[i] = FoilPlate(feedFrame.Root);
                ndRoll[i] = Cyl(feedFrame.Root,FoilLook.Dry(i==0));
                ndWebRoll[i] = Cyl(feedFrame.Root,FoilLook.Metal(i==0),.82f,1);
                ndWebRoll[i].R.sharedMaterial = StageFoil;
                ndGuide[i] = Tube(feedFrame);
                ndTable[i] = Bar(feedFrame);
                ndAxis[i] = Tube(feedFrame);
                ndDie[i] = Shoe(dieFrame);
                ndTool[i] = Stock(dieFrame.Root,"punchEdge",SteelBright);
                ndOptics[i] = laserFrame.Mount("pzlaser",Vector3.zero);
                laserCars[i] = laserFrame.Mount("pzslide",Vector3.zero);
                ndTrack[i] = Bar(laserFrame);
                ndRail[i] = Tube(laserFrame);
                ndDuct[i] = Tube(laserFrame);
                ndPipe[i] = Tube(laserFrame);
                for (int j=2*i;j<2*i+2;j++)
                {
                    ndPosts[j] = Shoe(laserFrame);
                    ndKnee[j] = Bar(laserFrame);
                    ndHubs[j] = Bar(feedFrame);
                }
            }
            ndOven = dryFrame.Mount("oven",Vector3.zero);
            ndDoor = dryFrame.Mount("door",Vector3.zero);
            ndDoor.localRotation = Quaternion.Euler(0,128,0);
            var handle = dryFrame.Mount("pzhandle",Vector3.zero);
            handle.SetParent(ndDoor,false);
            handle.localPosition = new Vector3(1.89f,0,.14f);
            ndDome = GlassCyl(ndDoor,new Color(.61f,.72f,.83f,.065f));
            ndDome.Put(new Vector3(1.09f,0,0),new Vector3(.96f,.022f,.96f)).Rot(90,0,0);
            ndVac = dryFrame.Mount("pump",Vector3.zero);
            ndDial = PressureDial(dryFrame,new Vector3(3.74f,1.06f,-.44f));
            foreach (var r in ndDial.parent.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial==Solid) r.sharedMaterial = StagePaint;
            ndPump = Tube(dryFrame);
            ndShelf = Bar(dryFrame);
            ndSkid = Shoe(dryFrame);
            ndLine = Tube(dryFrame);
            ndRiser = Tube(dryFrame);
            ndGaugePipe = Tube(dryFrame);
            for (int i=0;i<2;i++)
            {
                var panel = dryFrame.Mount("heater",Vector3.zero);
                var heat = panel.Find("cyf_heater_red");
                ndHeat[i] = new P { T=heat, R=heat.GetComponentInChildren<Renderer>(true) };
            }
        }

        readonly Transform[] ndHinge = new Transform[2];
        readonly P[] ndWalls = new P[2], ndBrackets = new P[2];
        void DrawNdFrame(string tag, float pw, float ph, float slide, float sheets,
            float front, float back, float cx, float trace, float punch, float dried, VisualParams v)
        {
            bool dry = tag=="dry", cutting = tag=="notch", laser = cutting && v.Laser;
            feedFrame.Show(!dry);
            laserFrame.Show(laser);
            dieFrame.Show(cutting && !laser);
            sliceFrame.Show(tag=="cut");
            moveFrame.Show(tag=="transfer");
            dryFrame.Show(dry);
            float left = -.6f-2*pw, reel = left-.99f, mid = (front+back)*.5f;
            float half = ph+.63f;
            if (dry)
            {
                float rear = half-1.02f;
                ndOven.localPosition = new Vector3(2.3f,0,rear);
                ndDoor.localPosition = new Vector3(1.18f,1,-half);
                ndShelf.Put(new Vector3(2.3f,-.056f,0),new Vector3(2.39f,.11f,half*2+.12f));
                ndVac.localPosition = new Vector3(3.89f,.34f,-.83f);
                ndSkid.Put(new Vector3(3.89f,-.37f,.10f),new Vector3(.57f,.96f,1.23f));
                Join(ndPump,new Vector3(3.89f,.31f,-.42f),new Vector3(3.89f,.83f,-.42f),.18f);
                Join(ndRiser,new Vector3(3.89f,.81f,-.42f),new Vector3(3.89f,.81f,.56f),.079f);
                Join(ndLine,new Vector3(3.89f,.81f,.56f),new Vector3(3.41f,.81f,.56f),.079f);
                Join(ndGaugePipe,new Vector3(3.74f,1.06f,-.41f),new Vector3(3.89f,.79f,-.41f),.06f);
                ndDial.localRotation = Quaternion.Euler(0,0,108-213*dried);
            }
            if (tag=="cut")
            {
                // 칼날 끝은 닿았을 때 시트 아래 면까지 내려간다. 틀은 위로 띄워 전극이 보이게 한다.
                float tip = .03f+.72f*punch, span = 2*half-.36f;
                sliceGate.Fit(-.6f,mid,2*pw+.24f,half+.33f,1.75f,-.6f,DeckY);
                sliceDrive.Fit(new Vector3(-.6f,tip+.62f,mid),1.77f,.129f);
                sliceBridge.Put(new Vector3(-.6f,tip+.60f,mid),new Vector3(4*pw+.1f,.07f,.3f));
                sliceHolder.Put(new Vector3(-.6f,tip+.53f,mid),new Vector3(4*pw+.05f,.07f,.22f));
                for (int i=0;i<NotchPieces;i++)
                    sliceBlades[i].Put(new Vector3(-.6f+pw*(i-2),tip+.25f,mid),new Vector3(.02f,.5f,span));
            }
            if (cutting && !laser)
            {
                dieGate.Fit(-.6f,mid,2*pw+.24f,half+.33f,1.57f,cx,DeckY);
                dieDrive.Fit(new Vector3(cx,.45f+.7f*punch,mid),1.59f,.129f);
                ndCutter.Put(new Vector3(cx,.334f+.7f*punch,mid),new Vector3(.79f*pw,.239f,2*half-.52f));
                dieBridge.Put(new Vector3(cx,.465f+.7f*punch,mid),new Vector3(.94f*pw,.084f,2*half-.36f));
            }
            for (int i=0;i<2;i++)
            {
                bool cat = i==0;
                float side = TabSide(cat), z = cat ? front : back, d = ph*(cat ? 1 : 1.03f);
                float edge = z+side*(d*.5f+.153f);
                ndNest[i].Fit(2.3f,z+.092f*side,pw*.5f+.066f,d*.5f+.086f,0);
                ndTrays[i].Put(new Vector3(2.3f,.0225f,z+.1f*side),new Vector3(pw+.035f,.045f,d+.42f));
                if (dry)
                {
                    ndHinge[i].localPosition = new Vector3(1.18f,1+side*.68f,-half);
                    Along(ndWalls[i],2.3f+side*1.12f,1,-half,half,.192f,2.18f);
                    ndHeat[i].T.parent.localPosition = new Vector3(2.3f+side*.62f,.86f,half+.037f);
                    ndHeat[i].Paint(Color.Lerp(DarkSteel,FactoryLine.HeatColor(v.Heat),.66f));
                    continue;
                }
                float stop = Mathf.Max(reel+.55f,slide-2*pw);
                ndStrip[i].Span(reel,stop,.035f,.05f,z,d);
                ndEdge[i].Span(reel,stop,.06f-FoilLook.Sheet*.5f,FoilLook.Sheet,edge,.30f)
                    .Paint(FoilLook.Metal(cat),.82f,1);
                var axle = new Vector3(reel,-.305f,z+side*.15f);
                ndRoll[i].Put(new Vector3(reel,-.305f,z),new Vector3(.78f,d*.5f,.78f)).Rot(90,0,0);
                ndWebRoll[i].Put(new Vector3(reel,-.305f,edge),new Vector3(.731f,.153f,.731f)).Rot(90,0,0);
                ndCore[i].localPosition = axle-Vector3.forward*(d*.5f+.15f);
                ndCore[i].localRotation = Quaternion.Euler(0,0,-slide*145);
                ndEnds[i].Fit(axle,Vector3.forward*(d*.5f+.21f));
                float guide = reel+.53f;
                Join(ndGuide[i],new Vector3(guide,-.082f,axle.z-d*.5f-.16f),new Vector3(guide,-.082f,axle.z+d*.5f+.16f),.234f);
                Join(ndAxis[i],new Vector3(guide,-.082f,axle.z-d*.5f-.21f),new Vector3(guide,-.082f,axle.z+d*.5f+.21f),.082f);
                for (int j=0;j<2;j++)
                {
                    float support = axle.z+(j==0 ? -1 : 1)*(d*.5f+.21f);
                    ndHubs[2*i+j].Span(reel-.06f,guide+.05f,DeckY,.783f,support,.085f);
                }
                ndTable[i].Span(guide+.14f,1.25f,DeckY,.885f,z,d);
                ndBin[i].Fit(-.6f,edge+side*.46f,pw*4+.21f,.64f,-.106f);
                if (tag=="transfer")
                {
                    int turn = Mathf.Min(3,Mathf.FloorToInt(sheets*4));
                    var sheet = ndCoat[2*(4*i+3-turn)].T;
                    var pos = sheet.localPosition+Vector3.up*(sheet.localScale.y*.5f);
                    ndPick[i].Fit(pos,left-.16f,2.88f,z+d*.5f+(cat ? .136f : .401f),1.45f);
                    ndBrackets[i].Span(left-.15f,2.9f,1.73f,.06f,z+d*.5f+(cat ? .136f : .401f),.16f);
                }
                if (!cutting) continue;
                if (!laser)
                {
                    ndTool[i].Put(new Vector3(cx,.1445f+.7f*punch,edge-side*.052f),new Vector3(pw*.96f,.161f,.256f));
                    ndDie[i].Put(new Vector3(cx,-.134f,edge-side*.024f),new Vector3(pw+.04f,.38f,.32f));
                    continue;
                }
                float x = cx+pw*(trace-.5f), railZ = edge+.169f;
                ndOptics[i].localPosition = new Vector3(x,.54f,edge);
                laserCars[i].localPosition = new Vector3(x,.96f,railZ);
                ndTrack[i].Span(left-.24f,-.36f+2*pw,.89f,.145f,railZ+.148f,.136f);
                Join(ndRail[i],new Vector3(left-.24f,1,railZ+.10f),new Vector3(-.36f+2*pw,1,railZ+.10f),.052f);
                for (int j=0;j<2;j++)
                {
                    float px = j==0 ? left-.24f : -.36f+2*pw;
                    float pz = edge+side*.331f;
                    Post(ndPosts[2*i+j],px,pz,1.16f,.119f);
                    Along(ndKnee[2*i+j],px,1.035f,pz,railZ+.19f,.15f,.108f);
                }
                Join(ndDuct[i],new Vector3(x+.17f,.39f,edge),new Vector3(x+.17f,.99f,edge),.088f);
                Join(ndPipe[i],new Vector3(x+.17f,.99f,edge),new Vector3(x+.17f,.99f,railZ+.15f),.092f);
                var ray = i==0 ? ndBeam : ndRay;
                ray.Put(new Vector3(x,.302f,edge),If(trace>0 && trace<1,new Vector3(.014f,.476f,.015f)))
                    .Paint(new Color(1,.14f,.05f,.75f+.18f*Mathf.Abs(Mathf.Sin(Clock*30))),.1f);
            }
        }

        // 라미네이션. 위아래 축 끝을 같은 이송대가 잡는다.
        MachineRig lamFrame, stackFrame, zigFrame, hotFrame, weldFrame;
        readonly RollEnds[] lamEnds = new RollEnds[2];
        readonly P[] lamTrack = new P[2], lamRunner = new P[2], lamTruck = new P[2],
            lamGuide = new P[2], lamEnd = new P[4], lamStand = new P[4], lamEdge = new P[4];
        Transform lamMotor;
        Lift lamLift;
        P lamBridge, lamBlade, lamFoot, lamBoard, lamRest, lamOut, lamReturn;
        void BuildLamFrame(Transform g)
        {
            var r = lamFrame = new MachineRig(g,"lamFrame");
            lamMotor = r.Mount("pzmotor",Vector3.zero);
            lamMotor.localRotation = Quaternion.Euler(0,-90,0);
            lamLift = new Lift(r,"cutLift");
            lamBridge = Bar(r);
            lamBlade = Shoe(r);
            lamFoot = Bar(r);
            lamBoard = Shoe(r);
            lamRest = Bar(r);
            lamOut = Bar(r);
            lamReturn = Shoe(r);
            for (int i=0;i<2;i++)
            {
                lamEnds[i] = new RollEnds(r,true);
                lamTrack[i] = Shoe(r);
                lamRunner[i] = Tube(r);
                lamTruck[i] = Bar(r);
                lamGuide[i] = Tube(r);
            }
            for (int i=0;i<4;i++)
            {
                lamEnd[i] = Shoe(r);
                lamStand[i] = Bar(r);
                lamEdge[i] = Tube(r);
            }
        }

        void DrawLam(float sw,float sh,float oh,float rz,float upper,float edge,float knifeDown,Color hot)
        {
            float x = sw*.5f+.41f, travel = sh*.5f+.65f;
            float tip = .086f+.88f*(1-Mathf.Min(1,knifeDown/.85f))+.45f*(1-Phase(rz,edge+.14f,edge+.46f));
            stKnife.Put(new Vector3(0,tip+.083f,edge),new Vector3(2*x+.29f,.166f,.028f));
            lamBlade.Put(new Vector3(0,tip+.221f,edge),new Vector3(2*x+.75f,.128f,.129f));
            lamBridge.Put(new Vector3(0,1.85f,edge),new Vector3(2*x+.88f,.129f,.192f));
            lamLift.Fit(new Vector3(0,tip+.261f,edge),1.87f);
            lamFoot.Put(new Vector3(0,-.43f,edge-.84f),new Vector3(sw+.42f,.84f,.465f));
            lamBoard.Put(new Vector3(0,.032f,edge-.84f),new Vector3(sw+.48f,.085f,.47f));
            // 롤 자리만 열어 두고 나머지는 이송대 양쪽의 받침이 받는다.
            Along(lamRest,0,.032f,edge-.62f,rz-.235f,sw+.27f,.076f);
            Along(lamOut,0,.032f,rz+.235f,travel,sw+.27f,.076f);
            lamReturn.Put(new Vector3(0,-.424f,travel-.076f),new Vector3(sw+.34f,.852f,.156f));
            for (int i=0;i<2;i++)
            {
                float side = i==0 ? -1 : 1;
                float y = i==0 ? upper+.21f : -.14f;
                var center = new Vector3(0,y,rz);
                var roll = i==0 ? stRollA : stRollB;
                roll.Put(center,new Vector3(.42f,sw*.5f+2*oh+.039f,.42f)).Rot(0,0,90)
                    .Paint(Color.Lerp(SteelBright,hot,.37f),.58f,.68f);
                lamEnds[i].Fit(center,Vector3.right*x);
                for (int j=0;j<2;j++)
                {
                    float sign = j==0 ? -1 : 1;
                    Join(lamEdge[2*i+j],center+Vector3.right*(sign*(sw*.5f+2*oh+.038f)),
                        center+Vector3.right*(sign*(x-.088f)),.412f);
                    Post(lamStand[2*i+j],side*x,sign*travel,-.40f,.17f);
                }
                Along(lamTrack[i],side*x,-.387f,-travel,travel,.182f,.124f);
                Join(lamRunner[i],new Vector3(side*x,-.315f,-travel),new Vector3(side*x,-.315f,travel),.068f);
                Post(lamTruck[i],side*x,rz,upper+.267f,.148f,-.32f);
                float gx = side*(x+.33f);
                Join(lamGuide[i],new Vector3(gx,DeckY,edge),new Vector3(gx,1.95f,edge),.068f);
                for (int j=0;j<2;j++)
                    lamEnd[2*i+j].Put(new Vector3(gx,j==0 ? tip+.221f : 1.85f,edge),new Vector3(.157f,.18f,.166f));
            }
            lamMotor.localPosition = new Vector3(-x-.095f,upper+.21f,rz);
        }

        // 정렬 카메라와 다음 전극을 담은 매거진
        // 그리퍼는 매거진마다 하나씩. 하나가 내려놓는 동안 다른 하나가 돌아간다.
        const float StockX = 1.9f, StockTop = .525f, HeadX = 1.42f;
        static float StockSide(bool azs, CellLayers.Kind kind) =>
            (azs ? kind==CellLayers.Kind.Cathode : kind==CellLayers.Kind.Separator) ? -1 : 1;
        // 접힌 자리는 전극이 들어오는 쪽의 반대편이라 띠와 전극이 엇갈리지 않는다.
        static float FoldSide(int i) => i/2%2==0 ? 1 : -1;
        static float FoldReach(float film) => film*.5f+.17f;
        static float HeadSide(int i, float part) =>
            i%2==1 ? Mathf.Lerp(-FoldSide(i),FoldSide(i),Ease(Phase(part,.2f,1))) : -FoldSide(i);
        readonly Picker[] stPick = new Picker[2];
        Nest stNest;
        Transform alignEye;
        P alignStand, alignArm;
        readonly P[] stockPile = new P[2], stockBed = new P[2], stockSheet = new P[2];
        readonly P[] stockRail = new P[4];
        readonly RollEnds[] zigEnds = new RollEnds[4];
        readonly P[] zigRoll = new P[3], zigRail = new P[2], zigYoke = new P[2], zigPost = new P[4],
            zigFlange = new P[2], zigBridge = new P[2], zigHead = new P[2];
        P zigWeb, zigRun, zigReturn;
        void BuildStackFrame(Transform g)
        {
            var r = stackFrame = new MachineRig(g,"stackFrame");
            for (int i=0;i<2;i++) stPick[i] = new Picker(r,i==1);
            stNest = new Nest(r);
            alignEye = r.Mount("camera",Vector3.zero);
            alignEye.localRotation = Quaternion.Euler(-55,-24,0);
            alignStand = Bar(r);
            alignArm = Shoe(r);
            for (int i=0;i<2;i++)
            {
                stockPile[i] = Bar(r);
                stockBed[i] = Shoe(r);
                stockSheet[i] = Box(r.Root,FoilLook.Dry(i==0));
                stockRail[2*i] = Bar(r);
                stockRail[2*i+1] = Bar(r);
            }
            r = zigFrame = new MachineRig(g,"zigFrame");
            zigWeb = Box(r.Root,PzFilm);
            zigRun = Box(r.Root,PzFilm);
            zigRun.T.name = "foldWeb";   // 롤 위아래로 이어진 한 장
            zigReturn = Box(r.Root,PzFilm);
            for (int i=0;i<4;i++)
            {
                zigEnds[i] = new RollEnds(r);
                zigPost[i] = Bar(r);
                if (i<3) zigRoll[i] = Tube(r);
                if (i>1) continue;
                zigRail[i] = Tube(r);
                zigBridge[i] = Bar(r);
                zigHead[i] = Shoe(r);
                zigYoke[i] = Shoe(r);
                zigFlange[i] = Tube(r);
            }
        }

        static void WebSpan(P p, Vector3 a, Vector3 b, float depth)
        {
            Vector3 d = b-a;
            p.Put((a+b)*.5f,new Vector3(.015f,d.magnitude+.003f,depth))
                .Rot(0,0,Mathf.Atan2(-d.x,d.y)*Mathf.Rad2Deg);
        }

        /// <summary>그리퍼가 닿는 곳. 나르는 중이면 낱장 윗면, 내려놓은 뒤에는 자기 매거진으로 돌아간다.</summary>
        static Vector3 HandAt(float side,bool azs,List<CellLayers.Kind> order,int turn,int first,float part,float top,Vector3 load)
        {
            bool Mine(int i) => i>=first && i<order.Count && !(azs && order[i]==CellLayers.Kind.Separator) &&
                StockSide(azs,order[i])==side;
            if (part>0 && Mine(turn)) return load;
            var home = new Vector3(side*StockX,StockTop+.02f,0);
            if (!Mine(turn-1)) return home;
            float high = Mathf.Max(top,StockTop)+.4f;
            return new Vector3(Mathf.Lerp(0,home.x,Ease(Phase(part,.12f,.7f))),
                Mathf.Lerp(Mathf.Lerp(top,high,Ease(Phase(part,0,.25f))),home.y,Ease(Phase(part,.65f,1))),0);
        }

        void DrawPiling(float sw,float sh,float oh,float top,Vector3 load,List<CellLayers.Kind> order,int turn,int first,float part,
            bool folding,bool sepFalling,Vector3 fall,float roof)
        {
            float d = sh*.5f+2*oh, gap = sw*.5f+2*oh+.128f;
            stNest.Fit(0,0,gap,d+.025f,.07f);
            for (int i=0;i<2;i++)
                stPick[i].Fit(HandAt(i==0 ? -1 : 1,folding,order,turn,first,part,top,load),-2.7f,2.7f,d+.64f,folding ? 2.69f : roof);
            int next = turn;
            while (next<order.Count && order[next]==CellLayers.Kind.Separator) next++;
            bool nextCat = next<order.Count && order[next]==CellLayers.Kind.Cathode;
            alignEye.localPosition = new Vector3(-gap-.25f,1.16f,d+.035f);
            Post(alignStand,-gap-.25f,d+.482f,1.53f,.113f);
            Along(alignArm,-gap-.25f,1.41f,d+.133f,d+.482f,.13f,.122f);
            for (int i=0;i<2;i++)
            {
                float x = i==0 ? -1.9f : 1.9f;
                stockPile[i].Put(new Vector3(x,-.288f,0),new Vector3(sw+.33f,1.124f,2*d+.19f));
                stockBed[i].Put(new Vector3(x,.325f,0),new Vector3(sw+.39f,.105f,2*d+.22f));
                stockSheet[i].Put(new Vector3(x,.451f,0),new Vector3(sw,.147f,sh))
                    .Paint(i==0 && !folding ? PzFilm : FoilLook.Dry(folding ? i==0 : nextCat),.3f);
                for (int j=0;j<2;j++)
                    Post(stockRail[2*i+j],x+(j==0 ? -1 : 1)*(sw*.5f+.06f),.23f*d,.68f,.098f,.36f);
            }
            zigFrame.Show(folding);
            if (!folding) return;
            float end = d+.351f;
            float pinch = Mathf.Max(top+.26f,sepFalling ? fall.y+.15f : 0);
            float edge = sw*.5f+2*oh;
            float sway = (turn<order.Count ? HeadSide(turn,part) : HeadSide(turn-1,1))*FoldReach(2*edge);
            // 분리막 롤 머리가 접기 롤과 함께 좌우로 오간다.
            var pay = new Vector3(sway,2.24f,0);
            var tension = new Vector3(sway-.085f,1.86f,0);
            var nip = new Vector3(sway,pinch,0);
            var target = new Vector3(Mathf.Clamp(sway,-edge,edge),sepFalling ? fall.y : top,0);
            WebSpan(zigWeb,pay+Vector3.right*.25f,tension+Vector3.right*.085f,d*2);
            WebSpan(zigRun,tension+new Vector3(.085f,0,0),nip,d*2);
            WebSpan(stSepWeb,nip,target,d*2);
            zigReturn.On = sepFalling;
            if (sepFalling)
            {
                float turnX = -FoldSide(turn)*edge;
                WebSpan(zigReturn,new Vector3(turnX,fall.y,0),new Vector3(turnX,top,0),2*d);
            }
            for (int i=0;i<4;i++)
            {
                float side = i%2==0 ? -1 : 1;
                var center = i==0 ? pay : i==1 ? tension : nip+Vector3.right*(side*.083f);
                float r = i==0 ? .25f : i==1 ? .086f : .076f;
                var roll = i==0 ? stSepRoll : zigRoll[i-1];
                roll.Put(center,new Vector3(2*r,d+.048f,2*r)).Rot(90,0,0);
                zigEnds[i].Fit(center,Vector3.forward*(i<2 ? end-.10f : end));
                Post(zigPost[i],i<2 ? -HeadX : HeadX,side*end,2.32f,.102f);
                if (i>1) continue;
                Join(zigFlange[i],pay+Vector3.forward*(side*(d+.045f)),pay+Vector3.forward*(side*(d+.094f)),.56f);
                zigBridge[i].Span(-HeadX,HeadX,2.05f,.13f,side*end,.09f);
                zigHead[i].Put(new Vector3(sway,2.05f,side*(end-.07f)),new Vector3(.27f,.60f,.055f));
                Join(zigRail[i],new Vector3(-HeadX,pinch,side*end),new Vector3(HeadX,pinch,side*end),.048f);
                zigYoke[i].Put(new Vector3(sway,pinch,side*end),new Vector3(.42f,.118f,.10f));
            }
        }

        Gate hotGate;
        Lift hotRam;
        P hotBase, hotPlate, hotLower, hotUpper, hotInsulation;
        readonly P[] hotPipe = new P[2];

        void BuildHot(Transform g)
        {
            var r = hotFrame = new MachineRig(g,"hotFrame");
            hotGate = new Gate(r);
            hotRam = new Lift(r,"pressLift");
            hotBase = Shoe(r);
            hotPlate = Bar(r);
            hotLower = Stock(r.Root,"lowerHeat",SteelBright);
            hotUpper = Stock(r.Root,"insulator",PzWhite,true);
            hotInsulation = Stock(r.Root,"insulator",PzWhite,true);
            for (int i=0;i<2;i++) hotPipe[i] = Tube(r);
        }

        void DrawHot(float sw,float sh,float top,float down,Color hot,float roof)
        {
            float w = sw+.50f, d = sh+.40f, y = top+.9f*(1-down);
            hotGate.Fit(0,0,w*.5f+.33f,d*.5f+.24f,roof,0,DeckY);
            hotBase.Put(new Vector3(0,-.423f,0),new Vector3(w+.23f,.854f,d+.09f));
            hotInsulation.Put(new Vector3(0,.027f,0),new Vector3(w,.048f,d));
            hotLower.Put(new Vector3(0,.060f,0),new Vector3(sw+.12f,.02f,sh+.12f)).Paint(hot,.51f,.42f);
            // 가열 판, 단열판, 누름판이 한 몸으로 오르내린다.
            stPress.Put(new Vector3(0,y+.01f,0),new Vector3(sw+.12f,.02f,sh+.12f)).Paint(hot,.51f,.42f);
            hotUpper.Put(new Vector3(0,y+.047f,0),new Vector3(w,.054f,d));
            hotPlate.Put(new Vector3(0,y+.144f,0),new Vector3(w+.045f,.142f,d+.04f));
            hotRam.Fit(new Vector3(0,y+.2f,0),roof+.02f,.197f);
            for (int i=0;i<2;i++)
            {
                float x = (i==0 ? -1 : 1)*w*.36f;
                Join(hotPipe[i],new Vector3(x,y+.14f,d*.44f),new Vector3(x,roof,d*.5f+.24f),.047f);
            }
        }

        // 폴딩. 접는 집게는 걸림 축 양끝에서 단위 셀과 같이 돈다.
        Picker fdPick;
        RollEnds fdEnds;
        Transform fdJaw;
        P fdBed, fdBelt, fdFloor, fdTurn, fdLeaf, fdLeader;
        readonly P[] fdTrack = new P[2], fdSled = new P[2], fdAxle = new P[2], fdPost = new P[2],
            fdRails = new P[2], fdFinger = new P[2];
        readonly Transform[] fdCap = new Transform[2];
        void BuildFoldFrame(Transform g)
        {
            var r = new MachineRig(g,"foldFrame");
            fdFloorRoot = r.Mount("pzbase",Vector3.zero);
            fdBed = Bar(r);
            fdBelt = Shoe(r);
            fdLeader = Box(r.Root,PzFilm);
            fdFloor = Stock(r.Root,"beltFrame",PzWhite,true);
            fdPick = new Picker(r);
            fdEnds = new RollEnds(r);
            fdTurn = Tube(r);
            fdJaw = MachineRig.Child(r.Root,"jaw");
            fdLeaf = Stock(fdJaw,"leaf",ShaftSteel);
            for (int i=0;i<2;i++)
            {
                fdCap[i] = r.Mount("pzcap",Vector3.zero);
                if (i==1) fdCap[i].localRotation = Quaternion.Euler(0,180,0);
                fdTrack[i] = Tube(r);
                fdSled[i] = Shoe(r);
                fdAxle[i] = Tube(r);
                fdPost[i] = Bar(r);
                fdRails[i] = Bar(r);
                fdFinger[i] = Stock(fdJaw,"finger",PzInk,true);
            }
        }
        Transform fdFloorRoot;

        void DrawBelt(float origin,float sw,float sh,float oh,float left,float webStart,Vector3 hinge,Quaternion turn,
            Vector3 load,bool laying,float unit,bool folding)
        {
            float start = origin-sw*.5f-1.06f, end = sw*.5f+.57f;
            float depth = sh*.5f+oh*3+.376f;
            fdFloorRoot.localPosition = Vector3.right*(origin*.5f);
            fdFloor.Span(start,end,DeckY,.639f,0,depth*2+.086f);
            fdBed.Span(start,end,-.212f,.20f,0,depth*2);
            fdBelt.Span(start,end,-.013f,.067f,0,depth*2-.239f);
            fdPick.Fit(laying ? load : new Vector3(start+.26f,1.43f,0),start,end,depth+.23f,2.21f);
            var roll = new Vector3(left,.174f,0);
            fdLeader.Span(left,webStart,.054f,.014f,0,sh+oh*6);
            fdRoll.Put(roll,new Vector3(.24f,sh*.5f+oh*3,.24f)).Rot(90,0,0);
            fdEnds.Fit(roll,Vector3.forward*(depth+.11f));
            fdJaw.localPosition = hinge;
            fdJaw.localRotation = turn;
            fdJaw.gameObject.SetActive(folding);
            fdLeaf.Put(new Vector3(-.033f,-unit*.5f,0),new Vector3(.044f,unit,sh+.16f));
            for (int i=0;i<2;i++)
            {
                float side = i==0 ? -1 : 1, z = side*depth;
                fdTrack[i].Put(new Vector3((start+end)*.5f,.016f,z),new Vector3(.053f,(end-start)*.5f,.053f)).Rot(0,0,90);
                fdRails[i].Span(start,end,-.085f,.108f,z+side*.11f,.17f);
                Post(fdPost[i],roll.x,z+side*.11f,.184f,.118f,-.067f);
                fdCap[i].localPosition = new Vector3(hinge.x,hinge.y,z);
                fdSled[i].Put(new Vector3(hinge.x,hinge.y*.5f,z),new Vector3(.155f,hinge.y,.111f));
                Join(fdAxle[i],fdCap[i].localPosition,new Vector3(hinge.x,hinge.y,side*sh*.5f),.069f);
                fdFinger[i].Put(new Vector3(-.11f,0,side*(sh*.5f+.049f)),new Vector3(.27f,.081f,.092f));
            }
            Join(fdTurn,new Vector3(end-.122f,-.085f,-depth),new Vector3(end-.122f,-.085f,depth),.24f);
        }

        // 탭 용접. 양쪽의 리드 받침과 집게는 탭의 높이와 폭을 따른다.
        sealed class WeldEnd
        {
            readonly Transform horn, sonic, carriage, carriageCut;
            readonly P rail, runner, mast, arm, bracket, support, feed, clamp, lower, link, jaw, holder;
            readonly Lift driver, cutter;
            readonly CatchBox bin;
            public WeldEnd(MachineRig r)
            {
                horn = r.Mount("horn",Vector3.zero);
                sonic = r.Mount("pzsonic",Vector3.zero);
                carriage = r.Mount("pzslide",Vector3.zero);
                carriageCut = r.Mount("pzslide",Vector3.zero);
                carriage.localRotation = carriageCut.localRotation = Quaternion.Euler(0,-90,0);
                rail = Shoe(r);
                runner = Tube(r);
                mast = Bar(r);
                arm = Bar(r);
                bracket = Bar(r);
                support = Shoe(r);
                feed = Bar(r);
                clamp = Shoe(r);
                lower = Shoe(r);
                link = Bar(r);
                jaw = Bar(r);
                holder = Shoe(r);
                driver = new Lift(r,"hornLift");
                cutter = new Lift(r,"shearLift");
                ledge = Bar(r);
                fingerRest = Shoe(r);
                track = Bar(r);
                bin = new CatchBox(r);
            }

            public void Fit(int i,float z,float mid,float width,float back,float slide,float tabs,
                float top,Vector3 face,Vector3 blade,bool lead,float trimmed)
            {
                float side = i==0 ? -1 : 1, cut = z+.42f*side;
                float beam = mid+1.98f;
                Post(mast,back,cut,beam+.24f,.185f);
                Along(rail,back,beam,z-.25f*side,cut+.19f*side,.182f,.24f);
                Join(runner,new Vector3(back+.1f,beam,z-.25f*side),new Vector3(back+.1f,beam,cut+.19f*side),.079f);
                carriage.localPosition = new Vector3(back+.165f,beam,z);
                carriageCut.localPosition = new Vector3(back+.165f,beam,cut);
                arm.Span(back+.168f,face.x+.046f,beam-.06f,.12f,z,.122f);
                bracket.Span(back+.168f,.046f,beam-.06f,.12f,cut,.125f);
                horn.localPosition = face+Vector3.up*.044f;
                sonic.localPosition = face+Vector3.up*.532f;
                driver.Fit(face+Vector3.up*1.049f,beam-.05f);
                holder.Put(blade+Vector3.up*.103f,new Vector3(width*1.42f,.123f,.121f));
                cutter.Fit(blade+Vector3.up*.139f,beam-.05f,.064f);
                float gap = Mathf.Lerp(top*.5f-.066f,.014f,Ease(tabs));
                float finger = lead ? mid+.23f : mid+gap;
                float seat = lead ? mid+.02f : mid-gap;
                float gatherZ = z-.142f*side;
                clamp.Put(new Vector3(0,finger+.027f,gatherZ),new Vector3(width*1.14f,.055f,.099f));
                lower.Put(new Vector3(0,seat-.031f,gatherZ),new Vector3(width*1.12f,.062f,.096f));
                link.Span(back,0,finger+.017f,.049f,gatherZ,.082f);
                jaw.Span(back,0,seat-.068f,.066f,gatherZ,.082f);
                Post(support,back,gatherZ,beam,.113f);
                feed.Put(new Vector3(0,mid-.013f,z+side*(.244f+slide)),new Vector3(width+.04f,.066f,.296f));
                float feedZ = feed.T.localPosition.z;
                ledge.Span(back,0,mid-.097f,.106f,feedZ,.129f);
                Along(track,back,mid-.085f,cut-side*.23f,cut+side*.97f,.113f,.16f);
                fingerRest.Span(back,Mathf.Lerp(width*.45f,-width*.62f,trimmed),mid-.056f,.081f,cut+side*.087f,.125f);
                bin.Fit(0,cut+side*.34f,width+.23f,.624f,mid-.273f);
            }

            readonly P ledge, track, fingerRest;
        }

        readonly WeldEnd[] weldEnds = new WeldEnd[2];
        P weldSeat;
        readonly P[] wdFeet = new P[2];
        void BuildWeldFrame(Transform g)
        {
            var r = weldFrame = new MachineRig(g,"weldFrame");
            weldSeat = Shoe(r);
            for (int i=0;i<2;i++)
            {
                weldEnds[i] = new WeldEnd(r);
                wdFeet[i] = Bar(r);
            }
        }
    }
}
