// 원통형 활성화 설비의 대표 구성. 간격, 이동 거리, 핀과 받침 치수는 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // 캡 단추와 주액 마개, 돌출된 바닥 단자의 높이는 캔 단면과 같다.
        readonly struct RoundContact
        {
            public readonly float Top, Bottom, Rim;
            public readonly bool Tabless;
            public RoundContact(CanShape c,float scale,float floor,bool tabless)
            {
                Tabless=tabless;
                float rim=(c.Height-c.Wall-c.Seat)*.45f;
                Top=floor+scale*(tabless ? c.Seat+rim*1.28f : c.Height+c.Dia*.012f);
                Bottom=floor-(tabless ? c.StudRise*scale:0);
                Rim=floor+c.Height*scale;
            }
        }

        // 전원함과 배선 통로. 방열 구멍은 뒤판에 둔다.
        static void PowerBox(MachineRig rig,float x,float y,float z)
        {
            Shoe(rig).Put(new Vector3(x,y,z),new Vector3(1.36f,.86f,.32f));
            Bar(rig).Put(new Vector3(x,y,z-.17f),new Vector3(1.30f,.80f,.036f));
            rig.Mount("pzfan",new Vector3(x-.29f,y,z-.25f));
            for (int j=0;j<8;j++)
                Shoe(rig).Put(new Vector3(x+.32f,y-.245f+.07f*j,z-.194f),new Vector3(.42f,.026f,.022f));
        }

        sealed class RoundStorage
        {
            readonly MachineRig oven, spare, vent, stand;
            readonly P dock;
            readonly P[] glides;
            readonly P basePlate, tray, back, gauge, temp, roof, glass;
            readonly P[] posts, rails, frame, edge, coils, shelves, cells, caps;
            readonly Transform fan, door, grip;
            readonly Monitor screen;

            public RoundStorage(MachineRig rig)
            {
                basePlate=Shoe(rig); tray=Shoe(rig); back=Bar(rig);
                posts=Many(2,()=>Bar(rig)); rails=Many(2,()=>Bar(rig));
                fan=rig.Mount("pzfan",Vector3.zero);
                vent=new MachineRig(rig.Root,"warmAir");
                Shoe(vent).Span(.44f,1.26f,.27f,.46f,1.156f,.096f);
                for (int i=0;i<5;i++)
                    Bar(vent).Span(.48f,1.22f,.31f+i*.085f,.032f,1.095f,.052f);
                gauge=Shoe(rig); temp=Stock(rig.Root,"temperature",ToolBlue,true);
                oven=new MachineRig(rig.Root,"oven");
                coils=Many(2,()=>
                {
                    var coil=oven.Mount("heater",Vector3.zero).Find("cyf_heater_red");
                    return new P { T=coil,R=coil.GetComponentInChildren<Renderer>(true) };
                });
                frame=Many(4,()=>Bar(oven));
                roof=Stock(oven.Root,"canopy",PzWhite,true);
                var panel=new MachineRig(oven.Root,"glassDoor");
                door=panel.Root;
                edge=Many(4,()=>Bar(panel));
                grip=panel.Mount("pzhandle",Vector3.zero);
                grip.localRotation=Quaternion.Euler(0,180,0);
                glass=Window(panel);
                spare=new MachineRig(rig.Root,"sideRack");
                screen=new Monitor(spare);
                stand=new MachineRig(rig.Root,"dock");
                dock=Shoe(stand); glides=Many(2,()=>Bar(stand));
                shelves=Many(4,()=>Shoe(spare));
                cells=Many(2,()=>Cyl(spare.Root,CanSteel));
                caps=Many(2,()=>Tube(spare));
            }

            public void Fit(string kind,string tag,float half,float r,float pitch,float t,float warm,Color hot,bool tabless,Vector3 slide)
            {
                bool wet=kind=="wetting", age=kind=="rt_aging";
                bool moving=tag=="shelve" || tag=="move" || tag=="leave";
                stand.Show(moving);
                vent.Show(wet);
                oven.Show(!wet);
                spare.Show(age);
                float x=wet ? half+.105f : half+.43f, front=wet ? -.62f:-.73f;
                float z=wet ? 1.20f:1.04f, h=wet ? 1.83f:2.03f;
                // 상온 선반 오른쪽에는 셀이 나온 따뜻한 방 한 칸이 붙어 있다.
                float end=age ? x+CanDoor(r):x;
                basePlate.Span(-x,end,DeckY,-.11f-DeckY,(front+z)*.5f,z-front);
                tray.Span(-x-.05f,end+.05f,-.11f,.085f,(front+z)*.5f,z-front+.08f).Paint(HousingPaint,.48f);
                back.Span(-x,end,-.025f,h+.025f,z+.075f,.16f).Paint(DarkSteel,.48f,.65f);
                for (int i=0;i<2;i++)
                {
                    float side=i==0 ? -x:end;
                    Post(posts[i],side,z,h,.125f,-.04f);
                    Along(rails[i],side,.018f,front,z,.087f,.10f);
                }
                fan.localPosition=new Vector3(wet ? .72f:-x+.37f,h-.43f,z-.083f);
                gauge.Put(new Vector3(x-.23f,h-.52f,z-.08f),new Vector3(.19f,.73f,.18f));
                temp.Put(new Vector3(x-.23f,h-.52f,z-.18f),new Vector3(.096f,.59f,.031f))
                    .Paint(wet || age ? ToolBlue:Color.Lerp(PzInk,hot,warm),.36f);
                if (moving)
                {
                    // 셀을 내주고 받는 받침대. 라인에서는 운반 대차가 서는 자리다.
                    float at=-(CanDock+r);
                    dock.Put(new Vector3(slide.x,(DeckY-.07f)*.5f,at),new Vector3(2*r+.40f,-.07f-DeckY,2*r+.40f));
                    for(int i=0;i<2;i++)
                        glides[i].Put(new Vector3(slide.x+(i==0 ? -1:1)*(r+.10f),-.048f,at),new Vector3(.06f,.046f,2*r+.44f));
                }
                if (wet) return;

                // 문을 옆으로 열어도 손잡이와 창은 한 몸으로 남는다.
                // 고온은 선반 전체를, 상온은 오른쪽 따뜻한 방 한 칸만 감싼다. 상온 쪽 문은 셀이 왼쪽으로 가도록 오른쪽에 단다.
                float a=age ? x:-x, width=end-a, turn=age ? -1:1;
                roof.Span(a-.07f,end+.07f,h-.05f,.10f,z-.16f,.45f);
                door.localPosition=new Vector3(age ? end:a,0,front-.079f);
                float open=age ? tag=="move" ? 1-Ease(Phase(t,.42f,.72f)):0 :
                    tag=="shelve" ? 1-Ease(Phase(t,.74f,1)) : Ease(Phase(t,.94f,1));
                door.localRotation=Quaternion.Euler(0,turn*(age ? 90:98)*open,0);
                for (int i=0;i<2;i++)
                {
                    float sign=2*i-1;
                    coils[i].T.parent.localPosition=new Vector3(age ? (a+end)*.5f:sign*pitch*.5f,1.12f,z-.058f);
                    coils[i].Paint(Color.Lerp(DarkSteel,hot,warm),.46f);
                    float px=i==0 ? a:end;
                    Post(frame[i],px,front,h,.094f,-.03f);
                    Along(frame[i+2],px,h,front,z,.108f,.099f);
                    edge[i].Span(Mathf.Min(0,turn*width),Mathf.Max(0,turn*width),i==0 ? -.026f:h-.049f,.052f,0,.068f);
                    Post(edge[i+2],turn*width*i,0,h,.065f,-.026f);
                }
                coils[1].T.parent.gameObject.SetActive(!age);
                grip.localPosition=new Vector3(turn*(width-.025f),1,-.02f);
                glass.Put(new Vector3(turn*width*.5f,h*.5f,0),new Vector3(width,h,.014f));
                if (!age) return;
                screen.Fit(0,.95f,2.17f,3.27f,2.90f);
                float left=-x-2*r-.24f;
                shelves[0].Span(left,-x,DeckY,-DeckY,.31f,2.10f);
                shelves[1].Span(left,-x,1.75f,.086f,.31f,2.10f);
                for (int i=0;i<2;i++)
                {
                    Post(shelves[i+2],left,i==0 ? -.68f:1.30f,1.84f,.094f);
                    var pos=new Vector3(left+r+.12f,.75f,-.18f+i*(2*r+.08f));
                    cells[i].Put(pos,new Vector3(2*r,.75f,2*r)).Paint(tabless ? CanSteel:SleeveColor,.62f,tabless ? .85f:0);
                    caps[i].Put(pos+Vector3.up*.76f,new Vector3(1.24f*r,.01f,1.24f*r));
                }
            }
        }

        // 접촉점에서 절연판까지 이어지는 스프링 핀과 전선
        sealed class SpringPin
        {
            readonly P pin, collar, socket;
            public SpringPin(MachineRig rig,string name)
            {
                pin=Stock(rig.Root,name,Gold,false,true);
                collar=Tube(rig);
                socket=Stock(rig.Root,"socket",PzInk,true,true);
            }

            public void Hide()
            {
                pin.Hide(); collar.Hide(); socket.Hide();
            }

            public void Fit(float x,float tip,float plate,int sign)
            {
                var a=new Vector3(x,tip,0);
                var b=new Vector3(x,plate,0);
                Join(pin,a,b,.058f);
                Join(collar,b-Vector3.up*(sign*.118f),b,.094f);
                Join(socket,b-Vector3.up*(sign*.058f),b,.14f);
            }
        }

        sealed class ContactBank
        {
            readonly P plate, insulation, wire, terminal;
            readonly SpringPin[] pins;
            readonly int sign;
            readonly Lift lift;
            public ContactBank(MachineRig rig,int direction,bool single)
            {
                sign=direction;
                plate=Bar(rig); insulation=Shoe(rig);
                wire=Stock(rig.Root,"cable",PzInk,true,true);
                terminal=Stock(rig.Root,"terminal",PzInk,true);
                pins=new SpringPin[single ? 1:5];
                for (int i=0;i<pins.Length;i++)
                    pins[i]=new SpringPin(rig,(sign>0 ? "upperPin":"lowerPin")+i);
                if (single) return;
                var drive=new MachineRig(rig.Root,sign>0 ? "topDrive":"bottomDrive");
                if (sign<0) drive.Root.localRotation=Quaternion.Euler(0,0,180);
                lift=new Lift(drive,"contactLift");
            }

            public float Fit(RoundContact c,float x,float half,float pitch,int count,float gap,float rear)
            {
                float travel=gap*(sign>0 ? .27f:.18f);
                float tip=sign>0 ? c.Top+travel:c.Bottom-travel;
                float y=sign>0 ? c.Rim+.218f+travel : c.Bottom-.255f-travel;
                for (int i=0;i<count;i++)
                {
                    float end=i==0 ? tip:sign>0 ? c.Rim+.02f+travel:c.Rim-CanStageHeight-travel;
                    pins[i].Fit(x+RoundSlot(i)*pitch,end,y,sign);
                }
                for (int i=count;i<pins.Length;i++) pins[i].Hide();
                float width=half-.055f;
                insulation.Put(new Vector3(x,y+.022f*sign,0),new Vector3(2*width,.050f,.245f));
                plate.Put(new Vector3(x,y+.079f*sign,0),new Vector3(2*width+.04f,.073f,.28f));
                var lug=new Vector3(x-width+.15f,y+.08f*sign,0);
                var color=(sign<0)==c.Tabless ? new Color(.64f,.085f,.065f):PzInk;
                terminal.Put(lug,new Vector3(.104f,.096f,.33f)).Paint(color,.45f);
                Join(wire,lug,new Vector3(lug.x,y+.08f*sign,rear),.036f);
                wire.Paint(color,.45f);
                lift?.Fit(Vector3.up*(sign*y+.103f),sign>0 ? 2.61f:.264f,.11f);
                return y+.079f*sign;
            }
        }

        sealed class RoundLoader
        {
            readonly ContactBank upper, lower;
            readonly Transform tray;
            readonly P[] sides, runners, beams, guides, feet, cross, bush, fingers;
            readonly P spine, duct, bed;
            public RoundLoader(MachineRig rig)
            {
                upper=new ContactBank(rig,1,false);
                lower=new ContactBank(rig,-1,false);
                var carrier=new MachineRig(rig.Root,"carrier");
                tray=carrier.Root;
                sides=Many(2,()=>Bar(carrier));   // 검은 뒤판 앞에서 트레이가 보이게 밝은 틀로 둔다
                fingers=Many(5,()=>Bar(carrier));
                spine=Bar(carrier);
                runners=Many(2,()=>Tube(rig)); beams=Many(2,()=>Bar(rig));
                guides=Many(4,()=>Tube(rig)); feet=Many(4,()=>Shoe(rig));
                cross=Many(2,()=>Bar(rig)); bush=Many(4,()=>Shoe(rig));
                duct=Shoe(rig); bed=Shoe(rig);
                new CellRail(rig).Fit(-2.22f,2.22f,1.52f,2.78f);
                for (int i=-1;i<=1;i++)
                    PowerBox(rig,i*1.39f,1.26f,1.26f);
                Along(Bar(rig),0,2.78f,0,1.52f,.24f,.15f);
                Bar(rig).Span(-2.23f,2.23f,1.64f,.096f,1.46f,.15f);
            }

            public void Fit(RoundContact c,float r,float pitch,int count,float half,float z,float gap)
            {
                tray.localPosition=new Vector3(0,.38f,z);
                float axis=half+.22f;
                spine.Span(-half,half,-.066f,.112f,r+.09f,.103f);
                for (int i=0;i<5;i++)
                {
                    if (i>=count) { fingers[i].Hide(); continue; }
                    Along(fingers[i],RoundSlot(i)*pitch,-.035f,r*.73f,r+.105f,.153f,.06f);
                }
                float top=upper.Fit(c,0,axis+.08f,pitch,count,gap,1.46f);
                float low=lower.Fit(c,0,half-.10f,pitch,count,gap,1.46f);
                duct.Span(-axis-.10f,axis+.10f,DeckY,3.56f,1.46f,.12f);
                bed.Span(-axis-.08f,axis+.08f,DeckY,.17f,0,.76f);
                for (int i=0;i<2;i++)
                {
                    float sign=2*i-1,x=sign*half;
                    Along(sides[i],x,-.027f,-r-.075f,r+.135f,.11f,.10f);
                    Join(runners[i],new Vector3(x,.26f,-1.71f),new Vector3(x,.26f,.73f),.096f);
                    Along(beams[i],x,.187f,-1.71f,.73f,.145f,.099f);
                    for (int j=0;j<2;j++)
                    {
                        Post(feet[2*i+j],x,j==0 ? -1.60f:.62f,.17f,.134f);
                        float y=j==0 ? top:low;
                        Post(bush[2*i+j],sign*(j==0 ? axis:half-.18f),0,y+.072f,.145f,y-.072f);
                    }
                    Join(guides[i+2],new Vector3(sign*(half-.18f),-.46f,0),new Vector3(sign*(half-.18f),.14f,0),.074f);
                    Join(guides[i],new Vector3(sign*axis,-.72f,0),new Vector3(sign*axis,2.83f,0),.087f);
                    cross[i].Span(-axis-.09f,axis+.09f,i==0 ? 2.68f:-.47f,.15f,0,.27f);
                }
            }
        }

        // 왼쪽 한 칸과 뒤쪽 선반. 이온 그림과 곡선은 파우치와 같은 모니터 안에 놓는다.
        sealed class RoundCharger
        {
            readonly Monitor monitor;
            readonly P seam, basePlate, panel, column;
            readonly P[] links, lamps;
            readonly ContactBank upper, lower;
            public RoundCharger(MachineRig rig)
            {
                monitor=new Monitor(rig);
                seam=Shoe(rig);
                upper=new ContactBank(rig,1,true);
                lower=new ContactBank(rig,-1,true);
                basePlate=Shoe(rig); panel=Bar(rig); column=Shoe(rig);
                links=Many(2,()=>Bar(rig));
                lamps=Many(6,()=>Stock(rig.Root,"chargeLamp",DarkSteel,true));
                Shoe(rig).Span(-3.04f,-.55f,DeckY,4.44f,2.18f,.18f);
                for (int i=0;i<2;i++) Post(Bar(rig),i==0 ? -3:-.59f,1.65f,3.62f,.14f);
                for (int i=0;i<4;i++)
                {
                    float y=.64f+i*.93f;
                    Bar(rig).Span(-3.05f,-.54f,y,.087f,1.84f,.63f);
                    Shoe(rig).Span(-2.91f,-.66f,y+.084f,.117f,1.61f,.15f);
                    for (int j=0;j<6;j++)
                        Bar(rig).Span(-2.8f+j*.355f,-2.64f+j*.355f,y+.115f,.031f,1.526f,.024f);
                    if (i==3) continue;
                    Bar(rig).Span(-2.83f,-.80f,y+.63f,.095f,1.85f,.38f);
                    Post(Bar(rig),-1.81f,1.85f,y+.94f,.091f,y+.72f);
                }
            }

            public void Fit(RoundContact c,float x,float r,bool curve,bool discharge,float charge)
            {
                monitor.Fit(1.15f,.3f,-.075f,curve ? 3.125f:1.675f,3.1f);
                seam.Span(-.4f,2.7f,1.675f,curve ? .10f:0,.3f,.12f);
                float half=r+.24f;
                float top=upper.Fit(c,x,half,0,1,0,.62f);
                float low=lower.Fit(c,x,half,0,1,0,.62f);
                basePlate.Span(x-.61f,x+.61f,DeckY,low-DeckY-.03f,0,1.26f);
                column.Span(x-half,x+half,DeckY,top-DeckY+.064f,.66f,.165f);
                Along(links[0],x,top,.1f,.66f,.24f,.105f);
                Along(links[1],x,low,.1f,.66f,.24f,.105f);
                panel.Span(x-.57f,x+.57f,low-.21f,.18f,-.64f,.07f);
                var color=discharge ? new Color(.35f,.65f,1):new Color(.3f,.9f,.4f);
                for (int i=0;i<6;i++)
                    lamps[i].Put(new Vector3(x+(i-2.5f)*.175f,low-.12f,-.685f),new Vector3(.138f,.086f,.046f))
                        .Paint(charge*6>i ? color:DarkSteel,.5f);
            }
        }

        // 가운데가 열린 두 줄 벨트와 양끝 롤. 아래 단자까지 핀이 올라올 길을 둔다.
        sealed class RoundExit
        {
            readonly MachineRig grade, check, bottom;
            readonly CellArm magnet;
            readonly Lift lower, scan;
            readonly P head, pin, basePin, pad, finger, slide, shaft, lampBox;
            readonly P[] jaws, hooks, bezels;
            readonly Transform chuck, camera;
            public RoundExit(MachineRig rig)
            {
                for (int i=0;i<2;i++)
                {
                    float side=i*2-1;
                    Shoe(rig).Span(-1.62f,1.62f,-.235f,.13f,side*.378f,.389f);
                    Bar(rig).Span(-1.62f,1.62f,-.32f,.19f,side*.64f,.13f);
                    Shoe(rig).Span(-1.51f,1.51f,DeckY,.555f,side*.52f,.294f);
                    var end=new Vector3(side*1.62f,-.236f,0);
                    Join(Tube(rig),end-Vector3.forward*.57f,end+Vector3.forward*.57f,.258f);
                    new RollEnds(rig).Fit(end,Vector3.forward*.64f);
                }
                rig.Mount("pzmotor",new Vector3(1.62f,-.236f,.755f));
                new CellRail(rig).Fit(-1.50f,1.50f,1.42f,2.42f);
                PowerBox(rig,-.73f,1.02f,1.23f);
                PowerBox(rig,.73f,1.02f,1.23f);
                Bar(rig).Span(-1.54f,1.54f,.66f,.10f,1.414f,.16f);
                grade=new MachineRig(rig.Root,"magnet");
                magnet=new CellArm(grade,"magnetDrive");
                head=Stock(grade.Root,"magnetHead",PzInk,true,true);
                pin=Stock(grade.Root,"magnetTip",Gold,false,true);
                bottom=new MachineRig(grade.Root,"studDrive");
                bottom.Root.localRotation=Quaternion.Euler(0,0,180);
                lower=new Lift(bottom,"studLift");
                basePin=Stock(bottom.Root,"studPin",Gold,false,true);
                Bar(bottom).Span(-.39f,.39f,.42f,.12f,0,.80f);
                // 앞뒤 레일 위의 이송대에 달린 팔로 스티커를 누른다.
                Post(Bar(grade),-1.16f,-.83f,.74f,.144f);
                grade.Mount("pzjoint",new Vector3(-1.16f,.675f,-1.6f));
                grade.Mount("pzfoot",new Vector3(-1.16f,DeckY,-.83f));
                Along(Shoe(grade),-1.16f,.675f,-1.61f,-.14f,.16f,.15f);
                Join(Tube(grade),new Vector3(-1.065f,.675f,-1.61f),new Vector3(-1.065f,.675f,-.14f),.063f);
                slide=Bar(grade); finger=Shoe(grade); shaft=Tube(grade);
                pad=Stock(grade.Root,"labelPad",PzInk,true);
                check=new MachineRig(rig.Root,"opticalCheck");
                lampBox=Shoe(check);
                bezels=Many(5,()=>Bar(check));
                Along(Bar(check),0,2.42f,-.10f,1.42f,.25f,.135f);
                check.Mount("pzmotor",new Vector3(0,2.14f,0)).localRotation=Quaternion.Euler(-90,0,0);
                Join(Tube(check),Vector3.up*1.71f,Vector3.up*2.16f,.137f);
                chuck=MachineRig.Child(check.Root,"rotor");
                var rotor=new MachineRig(chuck,"jaws");
                Join(Stock(rotor.Root,"hub",PzInk,true,true),Vector3.up*1.69f,Vector3.up*1.84f,.29f);
                jaws=Many(3,()=>Shoe(rotor)); hooks=Many(3,()=>Bar(rotor));

                // 카메라와 양옆의 띠 조명은 같은 기둥에 고정한다.
                Post(Bar(check),-1.29f,0,2.38f,.153f);
                Post(Shoe(check),-1.18f,0,2.16f,.095f,-.29f);
                Along(Bar(check),-1.22f,2.31f,0,1.42f,.216f,.13f);
                scan=new Lift(check,"cameraLift");
                camera=MachineRig.Child(check.Root,"scanSlide");
                var optical=new MachineRig(camera,"lens");
                Shoe(optical).Put(Vector3.zero,new Vector3(.21f,.22f,.24f));
                optical.Mount("camera",new Vector3(.403f,0,0)).localRotation=Quaternion.Euler(0,-90,0);
                for (int i=0;i<2;i++)
                {
                    float s=2*i-1;
                    Along(Bar(check),-1.29f,.85f,0,s*.42f,.10f,.088f);
                    Bar(check).Span(-1.29f,-.76f,.808f,.088f,s*.42f,.09f);
                    Shoe(check).Put(new Vector3(-.76f,.85f,s*.42f),new Vector3(.103f,1.69f,.129f)).Rot(0,32*s,-7*s);
                    Stock(check.Root,"strip",PzWhite,true).Put(new Vector3(-.711f,.844f,s*.39f),new Vector3(.021f,1.61f,.089f)).Rot(0,32*s,-7*s);
                }
            }

            public float Fit(RoundContact c,float radius,float r,float g,float travel,bool qc,float progress,float spin)
            {
                grade.Show(!qc); check.Show(qc);
                if (qc)
                {
                    chuck.localRotation=Quaternion.Euler(0,spin,0);
                    for (int i=0;i<3;i++)
                    {
                        float a=i*120+60;
                        var dir=Quaternion.Euler(0,a,0)*Vector3.back;
                        jaws[i].Put(dir*(r+.029f)+Vector3.up*1.605f,new Vector3(.095f,.26f,.066f)).Rot(0,a,0);
                        hooks[i].Put(dir*(r*.5f)+Vector3.up*1.728f,new Vector3(.115f,.092f,r+.109f)).Rot(0,a,0);
                    }
                    camera.localPosition=new Vector3(-1.15f,CanStageHeight*Mathf.Clamp01(progress),0);
                    scan.Fit(camera.localPosition+Vector3.up*.08f,2.04f,.071f);
                    float x=radius+.70f;
                    lampBox.Put(new Vector3(x,.40f,.117f),new Vector3(.279f,2.5f,.118f));
                    for (int i=0;i<5;i++)
                        bezels[i].Put(new Vector3(x,CanStageHeight*(.95f-i*.21f),.064f),new Vector3(.207f,.208f,.059f));
                    return 0;
                }
                float gap=1-Ease(Phase(g,0,.31f))+Ease(Phase(g,.69f,.96f));
                float y=c.Rim+.24f*gap;
                float top=y+.149f;
                head.Put(Vector3.up*top,new Vector3(r*2.04f,.063f,r*2.04f));
                magnet.Fit(Vector3.up*(top+.046f),1.42f,2.42f);
                Join(pin,Vector3.up*(c.Top+.24f*gap),Vector3.up*top,.081f);
                bottom.Show(c.Tabless);
                float low=-c.Bottom+.083f*gap;
                Join(basePin,Vector3.up*low,Vector3.up*(low+.078f),.10f);
                lower.Fit(Vector3.up*(low+.068f),.284f);

                float release=Ease(Phase(g,.6f,.74f)), back=Ease(Phase(g,.67f,.92f));
                float z=-r-.006f-travel-.145f*release;
                float xPad=-.71f*back;
                pad.Put(new Vector3(xPad,.675f,z-.049f),new Vector3(.083f,.238f,.099f));
                slide.Put(new Vector3(-1.056f,.675f,z-.108f),new Vector3(.186f,.212f,.235f));
                finger.Span(-1.05f,-.88f,.604f,.142f,z-.108f,.145f);
                Join(shaft,new Vector3(-.92f,.675f,z-.108f),new Vector3(xPad,.675f,z-.108f),.074f);
                return y;
            }
        }
    }
}
