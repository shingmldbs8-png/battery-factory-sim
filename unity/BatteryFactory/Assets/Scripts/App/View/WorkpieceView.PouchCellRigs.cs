// 파우치 셀 설비의 대표 구성. 길이, 간격, 기울기와 색은 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        /// <summary>무대 조명 아래에서 은빛으로 보이는 필름 색. 완성품 화면은 PouchSilver 그대로다.</summary>
        static readonly Color CellSilver = new Color(.50f,.52f,.56f);
        static readonly Color CellGlass = new Color(.70f,.83f,.91f,.045f);
        static P Window(MachineRig r) => GlassBox(r.Root,CellGlass,12);
        static Transform Dial(MachineRig r)
        {
            var hand = PressureDial(r,Vector3.zero);
            foreach (var part in hand.parent.GetComponentsInChildren<Renderer>(true))
                if (part.sharedMaterial==Solid) part.sharedMaterial=StagePaint;
            return hand;
        }

        // 뒤 기둥 안쪽의 가로 안내 축. 앞쪽 도구까지 팔을 내민다.
        sealed class CellRail
        {
            readonly P cross, rail, left, right;
            readonly Transform a,b,footA,footB;
            public CellRail(MachineRig r)
            {
                cross=Shoe(r); rail=Tube(r); left=Bar(r); right=Bar(r);
                footA=r.Mount("pzfoot",Vector3.zero);
                footB=r.Mount("pzfoot",Vector3.zero);
                a=r.Mount("pzjoint",Vector3.zero);
                b=r.Mount("pzjoint",Vector3.zero);
            }
            public void Fit(float x0,float x1,float z,float y)
            {
                footA.localPosition=new Vector3(x0,DeckY,z);
                footB.localPosition=new Vector3(x1,DeckY,z);
                Post(left,x0,z,y+.16f,.15f);
                Post(right,x1,z,y+.16f,.15f);
                cross.Span(x0,x1,y-.09f,.18f,z,.17f);
                a.localPosition=new Vector3(x0,y,z-.08f);
                b.localPosition=new Vector3(x1,y,z-.08f);
                Join(rail,a.localPosition,b.localPosition,.065f);
            }
        }

        sealed class CellArm
        {
            readonly P arm, elbow;
            readonly float offset;
            readonly Transform car;
            readonly Lift lift;
            public CellArm(MachineRig r,string name,float offset=0)
            {
                // 두 이송대는 같은 레일 위에서 서로 지나지 않게 비켜 단다.
                this.offset=offset;
                if(offset!=0) elbow=Bar(r);
                arm=Bar(r);
                car=r.Mount("pzslide",Vector3.zero);
                lift=new Lift(r,name);
            }
            public void Fit(Vector3 seat,float rear,float y)
            {
                float x=seat.x+offset;
                car.localPosition=new Vector3(x,y,rear-.16f);
                Along(arm,x,y,seat.z,rear-.16f,.145f,.11f);
                if(elbow!=null) elbow.Span(Mathf.Min(x,seat.x)-.04f,Mathf.Max(x,seat.x)+.04f,y-.055f,.11f,seat.z,.128f);
                lift.Fit(seat,y-.19f);
            }
        }

        // 실링 바의 기준은 닿는 면 아래쪽이다. 아래 바는 받침 안으로 들어간다.
        sealed class SealHead
        {
            readonly P face, body, plate, rest, basePlate, bridge, wire;
            readonly Lift lift;
            public SealHead(MachineRig r,string name)
            {
                face=Stock(r.Root,name,SteelBright);
                body=Bar(r); plate=Shoe(r); rest=Bar(r); basePlate=Shoe(r);
                bridge=Bar(r); wire=Tube(r);
                lift=new Lift(r,name+"Lift");
            }
            public void Fit(Vector3 tip,float width,float depth,float mid,Color heat,Vector3 seat,float high)
            {
                face.Put(tip+Vector3.up*.009f,new Vector3(width,.018f,depth)).Paint(heat,.48f,.48f);
                body.Put(tip+Vector3.up*.069f,new Vector3(width,.102f,depth));
                plate.Put(tip+Vector3.up*.14f,new Vector3(width,.04f,depth));
                rest.Put(new Vector3(tip.x,mid-.052f,tip.z),new Vector3(width,.075f,depth));
                basePlate.Put(new Vector3(tip.x,(DeckY+mid-.08f)*.5f,tip.z),new Vector3(width,mid-.08f-DeckY,depth));
                seat.y=tip.y+.18f;
                var center=tip+Vector3.up*.18f;
                bridge.Put((center+seat)*.5f,new Vector3(Mathf.Abs(tip.x-seat.x)+.117f,.079f,Mathf.Abs(tip.z-seat.z)+.108f));
                Join(wire,tip+Vector3.up*.1f,seat+new Vector3(.04f,.026f,.038f),.028f);
                lift.Fit(seat,high);
            }
        }

        sealed class CupStation
        {
            readonly Gate gate;
            readonly Lift drive;
            readonly P plate, block, film, roll, guide;
            readonly P[] die, legs, flange;
            readonly RollEnds reelEnds,guideEnds;
            readonly Transform reel;
            public CupStation(MachineRig r)
            {
                gate=new Gate(r); drive=new Lift(r,"cupDrive");
                plate=Shoe(r); block=Bar(r);
                film=Box(r.Root,CellSilver,.62f,.25f);
                roll=Cyl(r.Root,CellSilver,.62f,.25f);
                film.R.sharedMaterial=roll.R.sharedMaterial=Film;
                guide=Tube(r);
                die=Many(4,()=>Bar(r)); legs=Many(4,()=>Shoe(r));
                flange=Many(2,()=>Tube(r));
                reelEnds=new RollEnds(r); guideEnds=new RollEnds(r);
                reel=r.Mount("pzreel",Vector3.zero);
            }
            public void Fit(P tool,float w,float l,float mid)
            {
                var c=tool.T.localPosition;
                float x=tool.T.localScale.x*.5f+.017f,z=tool.T.localScale.z*.5f+.017f;
                float h=l*.5f+.31f, left=-w*.5f-.27f, right=w+.23f;
                float top=mid+1.81f;
                gate.Fit((left+right)*.5f,0,(right-left)*.5f,h,top,0,DeckY);
                plate.Put(c+Vector3.up*.15f,new Vector3(2*x+.032f,.069f,2*z+.03f));
                block.Put(c+Vector3.up*.207f,new Vector3(x*1.68f,.062f,z*1.56f));
                drive.Fit(c+Vector3.up*.225f,top-.14f,.147f);
                float height=mid-.007f-DeckY;
                for (int i=0;i<2;i++)
                {
                    float sign=i==0 ? -1 : 1;
                    float outer=i==0 ? left : right;
                    float low=i==0 ? height : height-.024f;   // 주머니 쪽 필름이 처지는 만큼 낮다
                    die[i].Put(new Vector3((outer+sign*x)*.5f,DeckY+low*.5f,0),
                        new Vector3(Mathf.Abs(outer)-x,low,2*h-.22f));
                    die[2+i].Put(new Vector3(0,DeckY+height*.5f,sign*(z+h-.11f)*.5f),
                        new Vector3(2*x,height,h-.11f-z));
                }
                var a=new Vector3(left-1.04f,mid-.378f,0);
                var b=new Vector3(left-.32f,mid-.109f,0);
                roll.Put(a,new Vector3(.746f,l*.5f,.746f)).Rot(90,0,0);
                guide.Put(b,new Vector3(.208f,l*.5f,.208f)).Rot(90,0,0);
                reelEnds.Fit(a,Vector3.forward*(l*.5f+.114f));
                guideEnds.Fit(b,Vector3.forward*(l*.5f+.061f));
                for (int i=0;i<2;i++)
                {
                    float sign=i==0 ? -1 : 1;
                    flange[i].Put(a+Vector3.forward*(sign*(l*.5f+.018f)),new Vector3(.80f,.017f,.80f)).Rot(90,0,0);
                    Post(legs[i],a.x,sign*(l*.5f+.114f),a.y,.15f);
                    Post(legs[i+2],b.x,sign*(l*.5f+.061f),b.y,.113f);
                }
                reel.localPosition=a-Vector3.forward*(l*.5f+.037f);
                film.Span(a.x,-w*.5f,mid-.006f,.006f,0,l);
            }
        }

        sealed class LidStation
        {
            readonly P column, arm, finger, runner;
            readonly Transform pad, slide;
            readonly Lift drive;
            readonly CellRail rail;
            readonly CellArm lid;
            readonly P[] rim, pads;
            public LidStation(MachineRig r)
            {
                column=Bar(r); arm=Bar(r); finger=Shoe(r); runner=Tube(r);
                pad=r.Mount("pzpad",Vector3.zero); pad.name="packPad";
                slide=r.Mount("pzslide",Vector3.zero);
                drive=new Lift(r,"packDrive");
                rail=new CellRail(r); lid=new CellArm(r,"lidDrive");
                rim=Many(4,()=>Bar(r)); pads=Many(4,()=>Stock(r.Root,"lidPad",PzInk,true));
            }
            public void Fit(float w,float l,float mid,float thick,float pack,float cover,float progress)
            {
                // 진공 패드만 왼쪽으로 빼고 세로 막대는 항상 필름 바깥에 둔다.
                float left=-w*.5f-.54f,x=(left+.23f)*Ease(Phase(progress,0,.23f));
                float y=mid+pack+thick*.45f+.068f*Ease(Phase(progress,0,.065f));
                float high=mid+thick*.45f+1.97f;
                Post(column,left-.27f,0,high+.38f,.173f);
                arm.Span(left-.27f,left+.12f,high+.11f,.12f,0,.18f);
                drive.Fit(new Vector3(left,y+.105f,0),high);
                pad.localPosition=new Vector3(x,y,0);
                slide.localPosition=new Vector3(left-.27f,y+.11f,-.108f);
                finger.Span(left-.21f,x+.02f,y+.078f,.056f,0,.093f);
                Join(runner,new Vector3(left-.27f,y+.12f,-.07f),new Vector3(x,y+.12f,-.07f),.037f);
                float rear=l*.5f+.52f, top=mid+thick*.5f+2.22f, center=w*.25f;
                rail.Fit(-w*.5f-.19f,w+.23f,rear,top);
                float deck=mid+cover, frame=deck+thick*.5f+.087f;
                for(int i=0;i<2;i++)
                {
                    float sx=i==0 ? -w*.5f+.028f : w-.028f;
                    float sz=(i==0 ? -1 : 1)*(l*.5f-.028f);
                    Along(rim[i],sx,frame,-l*.5f,l*.5f,.053f,.057f);
                    rim[i+2].Span(-w*.5f,w,frame-.028f,.056f,sz,.052f);
                    for(int j=0;j<2;j++)
                        Post(pads[2*i+j],sx,j==0 ? -sz : sz,frame,.054f,deck);
                }
                lid.Fit(new Vector3(center,frame,l*.5f-.028f),rear,top);
            }
        }

        sealed class ThreeSeals
        {
            readonly SealHead[] heads=new SealHead[3];
            readonly P[] towers, arms;
            readonly Transform[] cars=new Transform[3];
            public ThreeSeals(MachineRig r)
            {
                towers=Many(3,()=>Bar(r)); arms=Many(3,()=>Shoe(r));
                for (int i=0;i<3;i++)
                {
                    heads[i]=new SealHead(r,"sealFace"+i);
                    cars[i]=r.Mount("pzjoint",Vector3.zero);
                }
            }

            public Vector3 Fit(float w,float l,float mid,float seal,float phase,Color heat)
            {
                int k=Mathf.Min(2,(int)(phase*3));
                var label=Vector3.zero;
                for (int i=0;i<3;i++)
                {
                    float press=i==k ? MachineCycle.Tool01("insert_seal",Mathf.Clamp(phase*3-k,0,.9999f)) : 0;
                    float x=i==2 ? -w*.5f+seal : w*.25f;
                    float z=i==2 ? 0 : (i==0 ? 1 : -1)*(l*.5f-seal);
                    var tip=new Vector3(x,mid+.02f+.55f*(1-press),z);
                    float sx=i==2 ? x-.46f : w+.15f;
                    float post=sx+(i==2 ? -.33f : .33f), high=mid+1.08f;
                    Post(towers[i],post,z,high+.27f,.135f);
                    arms[i].Span(Mathf.Min(sx,post),Mathf.Max(sx,post),high+.064f,.131f,z,.132f);
                    cars[i].localPosition=new Vector3(post,high+.12f,z-.061f);
                    heads[i].Fit(tip,i==2 ? seal*2.4f : 1.5f*w+.1f,i==2 ? l+.1f : seal*2.4f,
                        mid,heat,new Vector3(sx,0,z),high);
                    if (i==k) label=tip+Vector3.up*.23f;
                }
                return label;
            }
        }

        // 주액과 진공 실링. 앞창은 옆 안내 홈 안에서만 움직인다.
        sealed class VacuumRoom
        {
            readonly P[] posts, sides, hinges, frame, pipes;
            readonly Transform[] brackets=new Transform[4];
            readonly P front, side, sill, back, vent, platform;
            readonly Transform handle, motor, dial;
            public VacuumRoom(MachineRig r)
            {
                posts=Many(4,()=>Bar(r)); sides=Many(2,()=>Bar(r));
                for(int i=0;i<4;i++) brackets[i]=r.Mount("pzlock",Vector3.zero);
                hinges=Many(2,()=>Shoe(r)); frame=Many(2,()=>Shoe(r));
                pipes=Many(4,()=>Tube(r));
                front=Window(r); side=Window(r); sill=Bar(r); back=Shoe(r);
                platform=Shoe(r); vent=Shoe(r);
                handle=r.Mount("pzhandle",Vector3.zero);
                handle.localRotation=Quaternion.Euler(0,180,0);
                motor=r.Mount("pump",Vector3.zero); dial=Dial(r);
            }
            public void Fit(float w,float l,float h,float rise,float vacuum)
            {
                float x0=-w*.5f-.39f,x1=w+.33f,z=l*.5f+.45f;
                float y=.5f*h+rise;
                for (int i=0;i<2;i++)
                {
                    float x=i==0 ? x0:x1;
                    Post(posts[i],x,-z,h+.06f+rise,.076f);
                    brackets[i].localPosition=new Vector3(x,.027f,-z-.037f);
                    brackets[i+2].localPosition=new Vector3(x,h,z-.065f);
                    Post(posts[i+2],x,z,h+.06f,.112f);
                    Along(sides[i],x,h,-z,z,.089f,.075f);
                    hinges[i].Put(new Vector3(x0,rise+h*(i==0 ? .2f:.8f),-z-.042f),new Vector3(.119f,.136f,.087f));
                    frame[i].Span(x0,x1,rise+(i==0 ? .01f:h-.046f),.036f,-z,.039f);
                }
                sill.Span(x0,x1,-.057f,.078f,-z,.113f);
                back.Span(x0,x1,h-.075f,.13f,z,.11f);
                front.Put(new Vector3((x0+x1)*.5f,y,-z),new Vector3(x1-x0,h,.012f));
                side.Put(new Vector3(x0,h*.5f,0),new Vector3(.012f,h,z*2));
                handle.localPosition=new Vector3(x1-.028f,y,-z-.042f);
                Along(vent,x1,.22f,-l*.45f,l*.45f,.128f,.12f);
                var at=new Vector3(x1+.27f,.32f,z-1.38f);
                motor.localPosition=at;
                platform.Put(at+new Vector3(0,-.46f,.92f),new Vector3(.47f,.71f,1.31f));
                var port=at+Vector3.forward*.409f;
                var elbow=new Vector3(port.x,h+.08f,port.z);
                var tap=new Vector3(x1,h+.08f,z-.26f);
                Join(pipes[0],port,elbow,.099f);
                Join(pipes[1],elbow,tap,.099f);
                Join(pipes[2],tap,new Vector3(x1,.22f,l*.4f),.077f);
                dial.parent.localPosition=new Vector3(x0+.33f,h+.16f,z-.12f);
                dial.parent.localRotation=Quaternion.Euler(-22,-16,0);
                Join(pipes[3],dial.parent.localPosition,new Vector3(x0+.33f,h-.02f,z),.07f);
                dial.localRotation=Quaternion.Euler(0,0,112-222*vacuum);
            }
        }

        sealed class Dosing
        {
            readonly MachineRig axis;
            readonly Lift lift;
            readonly Transform gland, tank, car;
            readonly P clamp, support, rack, rail, gauge, riser, sleeve;
            readonly P[] hose;
            public Dosing(MachineRig r)
            {
                axis=new MachineRig(r.Root,"incline");
                axis.Root.localRotation=Quaternion.Euler(0,0,-25);
                lift=new Lift(axis,"doseDrive");
                clamp=Shoe(axis); gland=axis.Mount("pzgland",Vector3.zero);
                sleeve=Bar(r);
                car=r.Mount("pzslide",Vector3.zero); tank=r.Mount("pztank",Vector3.zero);
                support=Shoe(r); rack=Bar(r); rail=Bar(r); riser=Bar(r);
                gauge=Stock(r.Root,"level",Liquid,true);
                hose=Many(6,()=>Tube(r));
            }
            public void Fit(P tip,float w,float l,float fill,float roof)
            {
                var center=tip.T.localPosition;
                axis.Root.localPosition=center;
                clamp.Put(Vector3.up*.396f,new Vector3(.181f,.157f,.17f));
                lift.Fit(Vector3.up*.45f,.79f);
                float feed=(roof-center.y)/Mathf.Cos(25*Mathf.Deg2Rad);
                gland.localPosition=Vector3.up*feed;
                float gx=center.x+feed*Mathf.Sin(25*Mathf.Deg2Rad);
                sleeve.Span(gx+.052f,w+.38f,roof-.032f,.064f,0,.142f);
                var mount=center+axis.Root.localRotation*(Vector3.up*.93f);
                float rear=l*.5f+.22f;
                Post(rack,mount.x,rear,2.55f,.15f);
                Post(rail,mount.x,rear-.095f,2.47f,.069f,.65f);
                car.localPosition=new Vector3(mount.x,mount.y,rear-.17f);
                Along(riser,mount.x,mount.y,0,rear-.17f,.137f,.099f);
                var bottom=new Vector3(mount.x+.75f,.19f,rear-.31f);
                tank.localPosition=bottom;
                support.Put(bottom-Vector3.up*.5f,new Vector3(.66f,1.08f,.66f));
                gauge.Put(bottom+new Vector3(.029f,.16f+.46f*fill,-.337f),new Vector3(.056f,.92f*fill,.014f));
                var a=center+axis.Root.localRotation*(Vector3.up*.41f);
                var b=bottom+Vector3.up*1.365f;
                for (int i=0;i<hose.Length;i++)
                {
                    float u=(i+1f)/hose.Length;
                    var end=Vector3.Lerp(center+axis.Root.localRotation*(Vector3.up*.41f),b,u)
                        +new Vector3(.36f,.43f,-.19f)*Mathf.Sin(u*Mathf.PI);
                    Join(hose[i],a,end,.053f);
                    a=end;
                }
            }
        }

        sealed class ChamberSeal
        {
            readonly SealHead head;
            readonly Transform ring;
            readonly P roof, collar;
            public ChamberSeal(MachineRig r)
            {
                head=new SealHead(r,"lastFace"); ring=r.Mount("pzgland",Vector3.zero);
                roof=Bar(r); collar=Shoe(r);
            }
            public void Fit(float w,float l,float seal,float mid,float height,float press,Color heat)
            {
                float x=w-seal*.5f;
                var tip=new Vector3(x,mid+.02f+.5f*(1-press),0);
                head.Fit(tip,.16f,l+.1f,mid,heat,tip,height+.205f);
                ring.localPosition=new Vector3(x,height+.036f,0);
                roof.Span(x-.103f,w+.35f,height-.04f,.08f,0,.24f);
                collar.Put(new Vector3(x+.12f,height+.14f,0),new Vector3(.08f,.273f,.16f));
            }
        }

        sealed class Monitor
        {
            readonly P[] bezel;
            readonly P stand, arm, cable;
            public Monitor(MachineRig r)
            {
                bezel=Many(4,()=>Shoe(r)); stand=Bar(r); arm=Shoe(r); cable=Tube(r);
            }
            public void Fit(float x,float z,float low,float high,float width)
            {
                float mid=(low+high)*.5f;
                for(int i=0;i<2;i++)
                {
                    float sign=i==0 ? -1 : 1;
                    bezel[i].Span(x-width*.5f-.081f,x+width*.5f+.081f,mid+sign*((high-low)*.5f+.038f)-.04f,.08f,z,.119f);
                    bezel[i+2].Put(new Vector3(x+sign*(width*.5f+.039f),mid,z),new Vector3(.08f,high-low,.12f));
                }
                Post(stand,x,z+.26f,high-.05f,.15f);
                Along(arm,x,mid,z,z+.26f,.41f,.15f);
                Join(cable,new Vector3(x+.11f,mid,z+.18f),new Vector3(x+.11f,DeckY,z+.26f),.055f);
            }
        }

        // 대표 구성. 방열 구멍과 온도 표시가 있는 보관실 한 칸
        sealed class Storage
        {
            readonly P[] rail, pillars, rim, spare;
            readonly Transform[] locks=new Transform[2];
            readonly P back, roof, heat, temp, window, duct, hinge, lintel;
            readonly Transform fan, door, grip;
            readonly MachineRig room, next;
            readonly Monitor monitor;
            public Storage(MachineRig r)
            {
                for(int i=0;i<2;i++) locks[i]=r.Mount("pzlock",Vector3.zero);
                pillars=Many(2,()=>Bar(r)); rail=Many(2,()=>Bar(r)); back=Bar(r);
                fan=r.Mount("pzfan",Vector3.zero);
                duct=Shoe(r); temp=Stock(r.Root,"temperature",ToolBlue,true);
                room=new MachineRig(r.Root,"room");
                var coil=room.Mount("heater",Vector3.zero).Find("cyf_heater_red");
                heat=new P { T=coil,R=coil.GetComponentInChildren<Renderer>(true) };
                hinge=Bar(room); lintel=Bar(room);
                roof=Stock(room.Root,"canopy",PzWhite,true);
                door=MachineRig.Child(room.Root,"door");
                var panel=new MachineRig(door,"panel");
                rim=Many(4,()=>Bar(panel)); window=Window(panel);
                grip=panel.Mount("pzhandle",Vector3.zero);
                grip.localRotation=Quaternion.Euler(0,180,0);
                next=new MachineRig(r.Root,"spare");
                spare=Many(5,()=>Shoe(next));
                monitor=new Monitor(next);
            }
            public void Fit(string tag,float w,float l,float t,float warm,Color hot)
            {
                bool wet=tag=="wet", age=tag=="age";
                room.Show(!wet); next.Show(age);
                float x0=-w*.5f-.32f,x1=w+.32f,z=l*.5f+.4f,h=wet ? .73f : 1.56f;
                float top=age ? 2.99f:h;
                back.Span(x0,x1,0,top,z+.1f,.159f).Paint(DarkSteel,.45f,.61f);
                for(int i=0;i<2;i++)
                {
                    float x=i==0 ? x0:x1;
                    Post(pillars[i],x,z,top,.13f);
                    locks[i].localPosition=new Vector3(x,.068f,-z);
                    Along(rail[i],x,.018f,-z,z,.086f,.097f);
                }
                fan.localPosition=new Vector3(x0+.39f,h*.55f,z-.049f);
                duct.Put(new Vector3(x1-.29f,h*.53f,z-.07f),new Vector3(.187f,.568f,.195f));
                temp.Put(new Vector3(x1-.29f,h*.53f,z-.177f),new Vector3(.096f,.456f,.026f))
                    .Paint(wet || age ? ToolBlue : Color.Lerp(PzInk,hot,warm),.36f);
                if(wet) return;
                heat.T.parent.localPosition=new Vector3(w*.17f,.77f,z-.039f);
                heat.Paint(Color.Lerp(DarkSteel,hot,warm),.46f);
                roof.Span(x0,x1,h-.033f,.078f,z-.099f,.37f);
                Post(hinge,x0,-z,h,.092f);
                Along(lintel,x0,h,-z,z,.094f,.091f);
                door.localPosition=new Vector3(x0,0,-z);
                door.localRotation=Quaternion.Euler(0,age ? 0 : 102*Ease(Phase(t,.94f,1)),0);
                float width=x1-x0;
                for (int i=0;i<2;i++)
                {
                    rim[i].Span(0,width,i==0 ? 0:h-.047f,.047f,0,.052f);
                    Post(rim[i+2],i*width,0,h,.063f,0);
                }
                grip.localPosition=new Vector3(width-.019f,h*.5f,-.026f);
                window.Put(new Vector3(width*.5f,h*.5f,0),new Vector3(width,h,.013f))
                    .Paint(Color.Lerp(CellGlass,new Color(.96f,.83f,.69f,.045f),warm),.8f);
                if (!age) return;
                monitor.Fit(w*.2f,l*.5f+.25f,1.60f,2.70f,2.9f);
                for(int i=0;i<3;i++) spare[i].Span(x0-1.48f,x0,i*.746f,.076f,.38f,2.42f);
                Post(spare[3],x0-1.48f,-.81f,1.58f,.093f);
                Post(spare[4],x0-1.48f,1.55f,1.58f,.093f);
            }
        }

        // 대표 구성. 접촉 핀은 탭을 향하고 누름판 한가운데는 열어 둔다.
        sealed class Charger
        {
            readonly P basePlate, duct, ledge, seam, cabinet;
            readonly P[] rails, shoes, pins, wires, frame, racks, uprights, strips, terminals, harness, supports;
            readonly P[] presses, guides;
            readonly Transform[] tips=new Transform[2];
            readonly MachineRig display, graph;
            readonly Monitor monitor;
            public Charger(MachineRig r)
            {
                basePlate=Bar(r); duct=Shoe(r); ledge=Shoe(r);
                supports=Many(2,()=>Bar(r));
                presses=Many(4,()=>Shoe(r)); guides=Many(4,()=>Bar(r));
                for(int i=0;i<2;i++)
                {
                    tips[i]=r.Mount("pzprobe",Vector3.zero);
                    tips[i].localRotation=Quaternion.Euler(0,i==0 ? 180:0,0);
                }
                rails=Many(2,()=>Bar(r)); shoes=Many(2,()=>Shoe(r));
                pins=Many(6,()=>Tube(r));
                wires=Many(4,()=>Stock(r.Root,"cable",PzInk,true,true));
                frame=Many(4,()=>Bar(r));
                terminals=Many(6,()=>Stock(r.Root,"spring",ShaftSteel,false,true));
                display=new MachineRig(r.Root,"chargerMonitor");
                monitor=new Monitor(display);
                harness=Many(6,()=>Bar(display));
                cabinet=Shoe(display); racks=Many(4,()=>Bar(display));
                strips=Many(4,()=>Shoe(display)); uprights=Many(2,()=>Bar(display));
                graph=new MachineRig(display.Root,"topScreen");
                seam=Shoe(graph);
            }
            public void Fit(P tray,P[] jaws,float w,float l,float k,float mid,bool micro,bool curve)
            {
                display.Show(micro); graph.Show(curve);
                float x=micro ? -1.65f:0, left=x-(w*.5f+.29f)*k, right=x+(w+.06f)*k;
                float reach=(l*.5f+.43f)*k, rear=reach+(micro ? .16f:.79f);
                float floor=(mid-.02f)*(1-k);
                var center=new Vector3(x+.25f*w*k,0,0);
                center.y=floor-.01f;
                tray.Put(center,new Vector3(1.5f*w*k,.06f,(l+.36f)*k));
                basePlate.Put(new Vector3((left+right)*.5f,(DeckY+floor-.04f)*.5f,0),
                    new Vector3(right-left,floor-.04f-DeckY,2*reach));
                ledge.Put(new Vector3(x-(w*.5f+.14f)*k,-.014f,0),new Vector3(.18f*k,.148f-.06f*k,w*1.24f*k));
                duct.Span(left-.12f,right+.08f,DeckY,mid+.18f-DeckY,rear,.124f);
                for (int i=0;i<2;i++)
                {
                    var jaw=jaws[i].T.localPosition;
                    float sign=i==0 ? -1:1;
                    Along(rails[i],x,-.09f,sign*(reach-.13f),sign*rear,.23f,.16f);
                    Post(shoes[i],x,jaw.z,mid-.034f*k,.124f*k,-.049f);
                    if(tips[i].gameObject.activeSelf==micro) tips[i].gameObject.SetActive(!micro);
                    tips[i].localPosition=jaw-Vector3.forward*(sign*.052f);
                    Along(supports[i],i==0 ? left:right,(floor-.008f)*.5f,-reach,reach,.065f,floor+.064f);
                    for(int j=0;j<3;j++)
                    {
                        if (!micro) { pins[3*i+j].Hide(); terminals[3*i+j].Hide(); continue; }
                        var a=jaw+new Vector3((j-1)*w*.10f*k,0,-sign*.067f*k);
                        Join(pins[3*i+j],a,a-Vector3.forward*(sign*.077f*k),.037f*k);
                        Join(terminals[3*i+j],a,a-Vector3.forward*(sign*.037f*k),.056f*k);
                    }
                    var elbow=new Vector3(i==0 ? left-.058f:right+.058f,mid,jaw.z);
                    var color=i==0 ? new Color(.63f,.09f,.07f):PzInk;
                    Join(wires[2*i],jaw,elbow,.037f);
                    Join(wires[2*i+1],elbow,new Vector3(elbow.x,mid,rear),.037f);
                    wires[2*i].Paint(color); wires[2*i+1].Paint(color);
                    for(int j=0;j<2;j++)
                    {
                        int at=2*i+j;
                        float px0=j==0 ? left:right, px1=x+(j==0 ? -.38f:.89f)*w*k;
                        float end=sign*(l*.5f-.047f)*k;
                        Post(guides[at],px0,end,mid+.081f,.059f,floor+.04f);
                        presses[at].Span(Mathf.Min(px0,px1)-.025f,Mathf.Max(px0,px1)+.025f,mid+.015f*k,.038f,end,.058f);
                    }
                    float px=i==0 ? left:right;
                    Along(frame[i],px,floor+.05f,-reach,reach,.063f,.085f);
                    frame[i+2].Span(left,right,floor+.018f,.047f,sign*reach,.038f);
                }
                if (!micro) return;
                monitor.Fit(1.15f,.3f,-.075f,curve ? 3.125f:1.675f,3.1f);
                seam.Span(-.4f,2.7f,1.675f,.10f,.3f,.12f);
                cabinet.Put(new Vector3(-1.79f,1.32f,2.20f),new Vector3(2.42f,4.33f,.19f));
                for(int i=0;i<2;i++) Post(uprights[i],i==0 ? -2.99f:-.59f,1.64f,3.51f,.129f);
                for(int i=0;i<3;i++)
                {
                    float y=.68f+i*.887f;
                    harness[2*i].Span(-2.81f,-.84f,y+.61f,.077f,1.84f,.37f);
                    Post(harness[2*i+1],-1.8f,1.84f,y+.89f,.079f,y+.68f);
                }
                for(int i=0;i<4;i++)
                {
                    float y=.68f+i*.887f;
                    racks[i].Span(-3,-.58f,y,.091f,1.85f,.64f);
                    strips[i].Span(-2.91f,-.66f,y+.091f,.103f,1.61f,.146f);
                }
            }
        }

        // 대표 구성. 가스 입구는 바늘과 함께 움직이고 관은 뒤로 이어진다.
        sealed class DegasStation
        {
            readonly CellRail rail;
            readonly CellArm needleArm;
            readonly SealHead bar;
            readonly Transform port, hand, car;
            readonly P support, glassBack, glassSide, pipe, outlet, chuck, riser;
            public DegasStation(MachineRig r)
            {
                rail=new CellRail(r); needleArm=new CellArm(r,"needleDrive",.21f);
                bar=new SealHead(r,"resealFace");
                port=r.Mount("pzhood",Vector3.zero); hand=Dial(r);
                car=r.Mount("pzslide",Vector3.zero);
                support=Bar(r); glassBack=Window(r); glassSide=Window(r);
                pipe=Tube(r); outlet=Tube(r); chuck=Shoe(r); riser=Tube(r);
            }
            public void Fit(P needle,float w,float l,float mid,float seal,float press,float gas,Color heat,float raise)
            {
                float rear=l*.5f+.41f, top=mid+2.38f;
                rail.Fit(-w*.5f-.31f,w+.49f,rear,top);
                var at=needle.T.localPosition+Vector3.up*.426f;
                port.localPosition=at;
                chuck.Put(at+Vector3.up*.189f,new Vector3(.142f,.13f,.134f));
                needleArm.Fit(at+Vector3.up*.23f,rear,top);
                var elbow=new Vector3(w+.32f,at.y+.22f,0);
                Join(pipe,at+Vector3.up*.17f,elbow,.087f);
                Join(riser,elbow,new Vector3(elbow.x,top,0),.076f);
                Join(outlet,new Vector3(elbow.x,top,0),new Vector3(elbow.x,top,rear),.10f);
                hand.parent.localPosition=elbow;
                hand.localRotation=Quaternion.Euler(0,0,113*gas-46);
                float x=w*.5f-seal*.5f;
                var tip=new Vector3(x,mid+.01f+.60f*(1-press)+raise,0);
                var seat=new Vector3(x,0,l*.29f);
                bar.Fit(tip,.16f,l+.2f,mid,heat,seat,top-.19f);
                car.localPosition=new Vector3(x,top,rear-.16f);
                Along(support,x,top,seat.z,rear-.16f,.126f,.104f);
                glassBack.Span(-w*.5f-.31f,w+.49f,0,top,rear,.016f);
                Along(glassSide,w+.49f,top*.5f,-l*.5f,rear,.016f,top);
            }
        }

        sealed class TrimStation
        {
            readonly CellRail rail;
            readonly CellArm cutter;
            readonly P plate, lowerDie, bridge, chute;
            readonly P[] guides, arms;
            readonly CatchBox bin;
            public TrimStation(MachineRig r)
            {
                rail=new CellRail(r); cutter=new CellArm(r,"knifeDrive");
                bin=new CatchBox(r); chute=Bar(r); plate=Shoe(r); lowerDie=Bar(r); bridge=Bar(r);
                guides=Many(2,()=>Tube(r)); arms=Many(2,()=>Bar(r));
            }
            public void Fit(P blade,float w,float l,float mid)
            {
                var c=blade.T.localPosition;
                float x=c.x+.108f, top=mid+1.58f,rear=l*.5f+.35f;
                rail.Fit(-.65f,w+.35f,rear,top);
                plate.Put(c+new Vector3(.101f,.21f,0),new Vector3(.208f,.127f,l+.31f));
                lowerDie.Put(new Vector3(c.x,(DeckY+mid-.017f)*.5f,0),new Vector3(.077f,mid-.017f-DeckY,l+.31f));
                cutter.Fit(new Vector3(x,c.y+.252f,0),rear,top);

                for(int i=0;i<2;i++)
                {
                    float z=(i==0 ? -1:1)*l*.418f;
                    Join(guides[i],new Vector3(x,c.y+.25f,z),new Vector3(x,top,z),.061f);
                    arms[i].Put(new Vector3(x,top,z),new Vector3(.155f,.19f,.15f));
                }
                Along(bridge,x,top,-l*.45f,rear,.152f,.09f);
                bin.Fit(w*.75f+1.48f,0,w*.5f+.73f,l+.32f,-.18f);
                chute.Put(new Vector3(w*.5f+.6f,-.124f,0),new Vector3(1.12f,.051f,l+.1f)).Rot(0,0,-8);
            }
        }

        sealed class HemRoll
        {
            readonly P roll;
            readonly RollEnds ends;
            readonly P[] feet, links;
            public HemRoll(MachineRig r,string name)
            {
                roll=Stock(r.Root,name,SteelBright,false,true);
                ends=new RollEnds(r);
                feet=Many(2,()=>Shoe(r)); links=Many(2,()=>Tube(r));
            }
            public void Fit(P strip,float mid,float l,float sign)
            {
                // 실링 띠와 같은 좌표계. 바깥 면의 법선으로 반지름과 띠 두께의 반만큼 간다.
                const float radius=.056f;
                var c=strip.T.localPosition+Vector3.up*mid+
                    strip.T.localRotation*(Vector3.down*(radius+.013f));
                roll.Put(c,new Vector3(2*radius,l*.5f,2*radius)).Rot(90,0,0);
                ends.Fit(c,Vector3.forward*(l*.5f+.14f));
                for(int i=0;i<2;i++)
                {
                    float z=(i==0 ? -1:1)*(l*.5f+.14f);
                    var pivot=new Vector3(sign*.19f+strip.T.localPosition.x,-.20f,z);
                    Post(feet[i],pivot.x,z,pivot.y+.033f,.132f);
                    Join(links[i],pivot,new Vector3(c.x,c.y,z),.065f);
                }
            }
        }

        sealed class ExitStation
        {
            readonly P belt, motorPlate, lampBox, rail, arm, pad, probeBase, lightBand;
            readonly P[] rollers, rails, pillars;
            readonly RollEnds[] ends=new RollEnds[2];
            readonly CellRail rearRail;
            readonly CellArm label, contact;
            readonly Transform motor, slide, camera, light, probe;
            readonly MachineRig grade, check;
            public ExitStation(MachineRig r)
            {
                belt=Shoe(r); motorPlate=Bar(r);
                rollers=Many(2,()=>Tube(r)); rails=Many(2,()=>Bar(r));
                for (int i=0;i<2;i++) ends[i]=new RollEnds(r,true);
                motor=r.Mount("pzmotor",Vector3.zero);
                motor.localRotation=Quaternion.Euler(0,-90,0);
                rearRail=new CellRail(r);
                grade=new MachineRig(r.Root,"grading");
                label=new CellArm(grade,"labelDrive"); contact=new CellArm(grade,"contactDrive",.62f);
                pad=Stock(grade.Root,"labelPad",PzInk,true);
                probeBase=Shoe(grade);
                probe=grade.Mount("pzprobe",Vector3.zero);
                probe.localRotation=Quaternion.Euler(-90,0,0);
                check=new MachineRig(r.Root,"inspection");
                lampBox=Shoe(check); rail=Bar(check); arm=Shoe(check);
                pillars=Many(2,()=>Bar(check));
                slide=check.Mount("pzslide",Vector3.zero);
                slide.localRotation=Quaternion.Euler(0,-90,0);
                camera=check.Mount("camera",Vector3.zero);
                camera.localRotation=Quaternion.Euler(-90,0,0);
                light=check.Mount("pzlight",Vector3.zero);
                lightBand=GlassBox(check.Root,new Color(.63f,.95f,.79f,.19f),13);
            }
            public void Fit(bool qc,float w,float l,float mid,float thick,P sticker,float g,float scan)
            {
                grade.Show(!qc); check.Show(qc);
                float x=w*.5f+.21f,z=l*.5f+.44f,high=mid+thick*.5f+1.63f;
                belt.Put(new Vector3(0,-.061f,0),new Vector3(2*x,.162f,2*z));
                motorPlate.Put(new Vector3(0,-.525f,0),new Vector3(2*x,.65f,2*z));
                for(int i=0;i<2;i++)
                {
                    float sign=i==0 ? -1:1;
                    var c=new Vector3(0,-.117f,sign*z);
                    rollers[i].Put(c,new Vector3(.274f,x,.274f)).Rot(0,0,90);
                    ends[i].Fit(c,Vector3.right*(x+.064f));
                    Along(rails[i],sign*(x+.064f),-.122f,-z,z,.13f,.198f);
                }
                motor.localPosition=new Vector3(-x-.179f,-.117f,z);
                rearRail.Fit(-x-.31f,x+.26f,z+.31f,high);
                if (!qc)
                {
                    float up=Ease(Phase(g,.6f,.89f));
                    var seat=new Vector3(w*.12f-.55f*up,mid+thick*.5f+.064f+.9f*(1-Ease(Phase(g,.1f,.6f)))+.86f*up,-l*.2f);
                    if (sticker.On) seat=sticker.T.localPosition+new Vector3(-.55f*up,.05f+.86f*up,0);
                    pad.Put(seat,new Vector3(w*.34f,.084f,l*.167f));
                    label.Fit(seat+Vector3.up*.03f,z+.31f,high);
                    probe.localPosition=new Vector3(0,mid+.125f,l*.5f+.18f);
                    probeBase.Put(probe.localPosition+Vector3.up*.077f,new Vector3(.218f,.081f,.133f));
                    contact.Fit(probe.localPosition+Vector3.up*.104f,z+.31f,high);
                    return;
                }
                float y=mid+thick*.5f+.84f, left=-x-.31f;
                Along(rail,left,y,-z,z+.31f,.127f,.12f);
                Post(pillars[0],left,-z,y+.1f,.13f);
                Post(pillars[1],left,z,y+.1f,.13f);
                var at=new Vector3(-w*.16f,y,Mathf.Lerp(-l*.5f,l*.5f,Mathf.PingPong(scan*5f,1)));
                slide.localPosition=at+Vector3.right*(left+.09f);
                arm.Span(left+.13f,at.x+.065f,y-.054f,.108f,at.z,.135f);
                camera.localPosition=at-Vector3.up*.37f;
                light.localPosition=camera.localPosition;
                lightBand.Put(new Vector3(0,mid+thick*.5f+.039f,at.z),If(scan>.01f && scan<.99f,new Vector3(w,.006f,.047f)));
                lampBox.Put(new Vector3(w*.5f+.45f,(DeckY+.02f)*.5f,0),new Vector3(.355f,.02f-DeckY,l+.046f));
            }
        }

        MachineRig cupRig, insertRig, heatRig, vacRig, doseRig, closeRig, storeRig, chargeRig,
            gasRig, trimRig, hemRig, exitRig;
        Transform cabinetIron, cabinetBlack;
        P plainDeck, cellBed, mat;
        CupStation cupStation;
        LidStation lidStation;
        ThreeSeals heatStation;
        VacuumRoom vacStation;
        Dosing dosing;
        ChamberSeal lastSeal;
        Storage store;
        Charger charger;
        DegasStation exhaust;
        TrimStation trimmer;
        HemRoll leftHem, rightHem;
        ExitStation tester;

        void BuildCellRigs(Transform g)
        {
            var stage=new MachineRig(g,"cellBase");
            var shell=stage.Mount("pzbase",Vector3.zero);
            cabinetIron=shell.Find("cyf_pzbase_iron");
            cabinetBlack=shell.Find("cyf_pzbase_black");
            if (!cabinetBlack.gameObject.activeSelf) cabinetBlack=null;
            plainDeck=Bar(stage);
            cellBed=Bar(stage); mat=Shoe(stage);
            cupStation=new CupStation(cupRig=new MachineRig(g,"cup"));
            lidStation=new LidStation(insertRig=new MachineRig(g,"insertion"));
            heatStation=new ThreeSeals(heatRig=new MachineRig(g,"threeSeals"));
            vacStation=new VacuumRoom(vacRig=new MachineRig(g,"vacuumRoom"));
            dosing=new Dosing(doseRig=new MachineRig(g,"dosing"));
            lastSeal=new ChamberSeal(closeRig=new MachineRig(g,"chamberSeal"));
            store=new Storage(storeRig=new MachineRig(g,"storage"));
            charger=new Charger(chargeRig=new MachineRig(g,"charger"));
            exhaust=new DegasStation(gasRig=new MachineRig(g,"gas"));
            trimmer=new TrimStation(trimRig=new MachineRig(g,"trimmer"));
            hemRig=new MachineRig(g,"hem");
            leftHem=new HemRoll(hemRig,"leftHem"); rightHem=new HemRoll(hemRig,"rightHem");
            tester=new ExitStation(exitRig=new MachineRig(g,"exit"));
        }

        void DrawCellRigs(WorkpieceState s,WorkpieceSpec w,string kind,string tag,float t,VisualParams v,
            float width,float length,float thick,float mid,float seal,Color heat)
        {
            bool filling=kind=="filling", closing=kind=="vacuum_seal", micro=microMix>0;
            bool storage=tag=="hot" || tag=="age" || tag=="wet";
            bool charge=kind=="formation" || kind=="cycling", exit=tag=="grade" || tag=="check";
            bool cut=tag=="trim", edge=tag=="edge", gas=kind=="degassing";
            cupRig.Show(tag=="form"); insertRig.Show(tag=="insert"); heatRig.Show(tag=="seal");
            vacRig.Show(filling || closing); doseRig.Show(filling); closeRig.Show(closing);
            storeRig.Show(storage); chargeRig.Show(charge); gasRig.Show(gas);
            trimRig.Show(cut); hemRig.Show(edge); exitRig.Show(exit);
            // 두 화면에서는 보이지 않는 발과 뒤판 이면을 빼고 바닥을 같은 크기의 판으로 그린다.
            if (cabinetIron.gameObject.activeSelf==micro) cabinetIron.gameObject.SetActive(!micro);
            if (cabinetBlack!=null && cabinetBlack.gameObject.activeSelf==micro) cabinetBlack.gameObject.SetActive(!micro);
            plainDeck.Put(new Vector3(0,-.92f,-.25f),If(micro,new Vector3(10.56f,.14f,7.08f)));
            bool bed=tag!="form" && !exit && !charge;
            float x=edge || cut ? 0 : width*.25f;
            float span=edge ? width-2*seal-.042f : cut ? width : 1.5f*width+(storage ? .67f:.46f);
            float depth=length+(edge ? 0:storage ? .84f:.69f);
            mat.Put(new Vector3(x,-.036f,0),If(bed,new Vector3(span,.088f,depth)));
            cellBed.Put(new Vector3(x,(DeckY-.068f)*.5f,0),If(bed,new Vector3(span-.035f,-DeckY-.068f,depth-.053f)));
            if (tag=="form") cupStation.Fit(punch,width,length,mid);
            if (tag=="insert") lidStation.Fit(width,length,mid,thick,packRoot.localPosition.y,upper.T.localPosition.y,s[Ce.Lid]);
            if (tag=="seal")
            {
                var at=heatStation.Fit(width,length,mid,seal,s[Ce.Seal],heat);
                Labels.Add(("뜨거운 실링 바",at));
                Labels.Add(("가스 주머니",new Vector3(width*.8f,mid+.05f,0)));
            }
            if (filling || closing)
            {
                float h=mid+(closing ? 1.25f:.77f);
                vacStation.Fit(width,length,h,tag=="close" ? h*Phase(t,.85f,1):0,s[closing ? Ce.Evac:Ce.Vacuum]);
                if (filling) dosing.Fit(nozzle,width,length,s[Ce.Fill],h);
                else lastSeal.Fit(width,length,seal,mid,h,tag=="close" ? MachineCycle.Tool01("vacuum_seal",Mathf.Min(t,.9999f)):0,heat);
            }
            if (storage) store.Fit(tag,width,length,t,tag=="hot" && w.HotDays>0 ? Phase(t,0,.3f):0,FactoryLine.HeatColor(v.HotHeat));
            if (charge) charger.Fit(tray,clamps,width,length,cellRoot.localScale.x,mid,micro,kind=="cycling");
            if (gas)
            {
                float re=s[Ce.Reseal];
                float press=tag=="reseal" && re<1 ? MachineCycle.Tool01("degassing",MachineCycle.StagePhase("degassing","reseal",re),1):0;
                // 뚫는 동안에는 바를 더 올려 바늘 끝이 보이게 하고, 단계 끝에 대기 높이로 내린다
                float raise=tag=="degas" ? .8f*(1-Ease(Phase(t,.86f,1))) : 0;
                exhaust.Fit(needle,width,length,mid,seal,press,s[Ce.Gas],heat,raise);
            }
            if (cut) trimmer.Fit(knife,width,length,mid);
            if (edge)
            {
                leftHem.Fit(seals[2],mid,length,-1);
                rightHem.Fit(seal4,mid,length,1);
            }
            if (exit) tester.Fit(tag=="check",width,length,mid,thick,sticker,s[Ce.Grade],s[Ce.Check]);
        }
    }
}
