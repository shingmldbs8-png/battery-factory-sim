// 파우치 조립 윗줄. 치수, 색과 이동 거리는 라인에서 작업을 구별하기 위한 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        void Notcher(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"pnd",-1.36f,1.18f);
            var b = new FrameBoxes(n);
            b.Add(-.94f,.81f,.675f,.16f,.16f,.79f);
            b.Add(-.94f,.81f,.91f,.36f,.36f,.29f);
            b.Add(0,.785f,.03f,.62f,.49f,.63f);
            b.Add(.80f,.76f,0,.65f,.44f,.68f);
            b.Add(.80f,.99f,.32f,.65f,.16f,.06f);
            b.Add(.5f,2.27f,.96f,1.23f,.14f,.21f);
            b.Add(0,1.84f,.96f,.94f,.12f,.21f);
            ScrapBin(b,0,-.72f,.74f,.48f);
            b.Finish("pndFrame",Steel);
            b.Add(0,1.84f,.855f,.91f,.045f,.02f);
            b.Add(.50f,2.27f,.855f,1.18f,.046f,.02f);
            b.Add(0,.553f,-.72f,.68f,.025f,.42f);
            b.Finish("pndRail",Gunmetal);
            SpinRoll(n,ElectrodeDrum(n,-.94f,.81f,-.07f,.48f,.74f,CathodeFoil),150,"feed");

            // 대표 구성. 네 기둥 금형과 레이저 머리를 바꿔 단다.
            DieFrame(b,0,.35f,-.48f,.44f,1.93f);
            var frame = b.Finish("pndDie",Alloy);
            b.Close();
            var punch = Named(LineBox(n,0,1.445f,0,.50f,.20f,.79f,Dark),"notchPunch");
            var cylinder = Piston(n,punch,"notch",new Vector3(0,1.54f,.16f),.72f,2.06f,.43f,.13f);
            a.AddCycle(punch,"notching",Vector3.down,.33f,NotchPeriod,"notch");
            var laser = Named(LineBox(n,-.25f,1.84f,.27f,.18f,.18f,1.24f,Dark),"laserSlide");
            Round(n,new Vector3(-.25f,1.64f,-.30f),.14f,.23f,Alloy).SetParent(laser,true);
            var beam = Named(Round(n,new Vector3(-.25f,1.29f,-.30f),.035f,.48f,Red),"beam");
            beam.SetParent(laser,true);
            a.AddBlink(beam,Red,new Color(1,.8f,.8f),.2f,"notch");
            void Mode(bool useLaser)
            {
                frame.gameObject.SetActive(!useLaser);
                punch.gameObject.SetActive(!useLaser);
                cylinder.gameObject.SetActive(!useLaser);
                laser.gameObject.SetActive(useLaser);
            }
            Mode(true);

            const float pitch = .5f, stripY = 1.05f, margin = -.37f;
            LineBox(n,-.595f,stripY,0,.69f,.03f,.60f,FoilLook.Dry(true));
            LineBox(n,-.595f,stripY,margin,.69f,FoilLook.Line,.14f,CathodeFoil);
            var lead = LineBox(n,0,stripY,0,pitch,.03f,.60f,FoilLook.Dry(true));
            var edge = LineBox(n,0,stripY,margin,pitch,FoilLook.Line,.14f,CathodeFoil);
            var row = MachineCycle.NotchRow(pitch,pitch*.30f);
            var tab = LineBox(n,0,stripY,margin,row.tab,FoilLook.Line,.14f,CathodeFoil);
            var pick = VacuumHead(n,"transfer",.79f,1.49f,2.27f,0,out var pad);
            var valve = LineBox(n,.88f,1.605f,0,.06f,.065f,.09f,Gunmetal);
            valve.SetParent(pad,true);
            a.Add(valve,MotionKind.Stroke,Vector3.down,.028f,.45f,"transfer");
            var scraps = PouchScraps(n,false);
            int lastCut = int.MinValue;
            a.AddCycle(null,"notching",Vector3.zero,0,NotchPeriod,"notch",0,(ph,idx) =>
            {
                float feed = MachineCycle.Segment01("notching","보냄",ph);
                float cut = MachineCycle.Deform01("notching",ph);
                float away = Ph(ph,.62f,.95f);
                float len = cut>0 ? pitch : pitch*Mathf.Max(.02f,feed);
                var c = new Vector3(-.25f+.04f*cut+.76f*away+len/2,stripY+.25f*Mathf.Sin(Mathf.PI*away),0);
                lead.gameObject.SetActive(ph<.95f);
                lead.localPosition = c;
                lead.localScale = new Vector3(len,.03f,.6f);
                edge.gameObject.SetActive(cut<=0);
                edge.localPosition = c+Vector3.forward*margin;
                edge.localScale = new Vector3(len,FoilLook.Line,.14f);
                tab.gameObject.SetActive(ph<.95f && cut>0);
                tab.localPosition = c+Vector3.forward*margin;
                laser.localPosition = new Vector3(-.25f+pitch*Ph(ph,.35f,.6f),1.84f,.27f);
                // 금형이 올라오는 동안에는 출구 쪽에서 낱장을 받는다.
                float take = Ph(ph,.55f,.72f);
                pick(Mathf.Lerp(.79f,Mathf.Max(.54f,c.x),take),Mathf.Lerp(1.49f,c.y+.015f,take)+.425f*Ph(ph,.95f,1));
                if (cut<1 || idx==lastCut) return;
                lastCut = idx;
                for (int s=-1;s<=1;s+=2)
                {
                    float w = s<0 ? row.left : row.right;
                    scraps.Spawn(new Vector3(s*(pitch-w)/2,stripY,margin),new Vector3(w,FoilLook.Line,.14f),
                        CathodeFoil,new Vector3(s*.22f,.38f,-.89f),new Vector3(180,0,s*80));
                }
            });

            // 대표 구성. 앞쪽 진공 건조기의 둥근 문과 창, 펌프.
            var shell = LineMesh(n,"pdryer_white",Enamel) ?? Named(LineBox(n,0,.57f,-2.02f,1.10f,1.14f,.96f,Enamel),LinePrefix+"pdryer_white");
            n.AddCover(shell);
            var rim = LineMesh(n,"pdryer_steel",Alloy) ?? Named(Drum(n,0,.61f,-2.52f,.89f,.12f,Alloy),LinePrefix+"pdryer_steel");
            n.AddCover(rim);
            if (LineMesh(n,"pdryer_black",Gunmetal)==null)
            {
                Drum(n,.71f,.42f,-2.01f,.36f,.63f,Dark).name = LinePrefix+"pdryer_black";
                LineBox(n,.71f,.135f,-2.01f,.36f,.27f,.64f,Dark);
            }
            if (LineMesh(n,"pdryer_glass",Window)==null)
            {
                var glass = Named(Drum(n,0,.61f,-2.59f,.68f,.03f,Window),LinePrefix+"pdryer_glass");
                Glaze(glass.GetComponent<Renderer>());
            }
            var sheet = LineBox(n,.8f,1.04f,0,.50f,.12f,.60f,FoilLook.Dry(true));
            Pass(n,t =>
            {
                sheet.gameObject.SetActive(t>=0);
                if (t<0) return;
                float h = Mathf.Lerp(.02f,.14f,Ph(t,0,.7f));
                sheet.localScale = new Vector3(.50f,h,.60f);
                sheet.localPosition = Vector3.Lerp(new Vector3(.8f,1+h/2,0),new Vector3(0,.64f,-2.12f),Ph(t,.7f,.85f));
            });
            var lamp = a.AddBlink(LineBox(n,0,1.16f,-2.22f,.29f,.06f,.13f,LampOff),LampOff,HeatColor(.5f),.7f,"dry");
            Hook(n,v =>
            {
                Mode(v.Laser);
                lamp.On = HeatColor(v.Heat);
            });
        }

        void Stacker(string id, string title, Vector3 p, bool azs, bool folding)
        {
            var n = Node(id,title,p);
            if (azs) PouchCase(n,"pz",-1.22f,1.92f);
            else PouchCase(n,"plami",-1.99f,1.14f);

            const float step = .048f;
            float floor = folding ? .806f : .79f;
            int layers = VisualParams.MaxVisibleLayers, shown = layers;
            float progress = -1, misalign = 0;
            float Top() => floor+shown*step;
            var sheets = new Transform[layers];
            for (int i=0;i<layers;i++)
                sheets[i] = Named(LineBox(n,0,floor+(i+.5f)*step,0,.83f,step-.003f,.91f,FoilLook.Dry(i%2==0)),"layer"+i);
            var tabs = new Transform[2];
            for (int i=0;i<2;i++)
                tabs[i] = Named(LineBox(n,0,1,0,.29f,FoilLook.Stack(step),.19f,FoilLook.Metal(i==0)),"tab"+i);
            Transform unit = null;
            System.Action update = null;
            var hot = azs ? Zigzag(n,Top,out update) : Lamination(n,folding,Top,out unit);

            void Stack(float t)
            {
                progress = t;
                shown = t<0 ? layers : Mathf.Max(1,Mathf.CeilToInt(layers*Ph(t,.1f,.75f)));
                float slide = azs && t>=0 ? 1.43f*Ph(t,.75f,.92f) : 0;
                for (int i=0;i<sheets.Length;i++)
                {
                    sheets[i].gameObject.SetActive(i<shown);
                    float off = i%2==1 ? (i%4==1 ? 1 : -1)*misalign*.18f : 0;
                    sheets[i].localPosition = new Vector3(slide+off,floor+(i+.5f)*step,0);
                }
                // 양쪽 끝의 탭은 해당 극의 맨 위 낱장과 함께 움직인다.
                for (int i=0;i<2;i++)
                {
                    tabs[i].gameObject.SetActive(shown>i);
                    int last = shown-1;
                    if (last%2!=i) last--;
                    if (last>=0) tabs[i].localPosition = sheets[last].localPosition+Vector3.forward*(i==0 ? -.55f : .55f);
                }
                update?.Invoke();
                if (unit==null) return;
                unit.gameObject.SetActive(t>=0 && t<.1f);
                unit.localPosition = new Vector3(Mathf.Lerp(-1.76f,-.4f,Ph(t,0,.1f)),1.195f,0);
            }
            Pass(n,Stack);
            var heaters = azs ? new[] { hot } : hot.GetComponentsInChildren<Renderer>();
            Hook(n,v =>
            {
                layers = v.Layers;
                misalign = v.Misalign;
                Stack(progress);
                foreach (var r in heaters) n.SetPartColor(r,HeatColor(v.Heat));
            });
        }

        void Welder(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"pweld",-1.01f,1.01f,1.32f);
            var b = new FrameBoxes(n);
            b.Add(0,.715f,0,1.17f,.35f,1.01f);
            var stack = LineBox(n,0,1.04f,0,1.02f,.30f,1,FoilLook.Dry(true));
            var leads = new Transform[2];
            var scraps = PouchScraps(n,true);
            var sparkOn = HeatColor(.5f);
            // 대표 구성. 양끝 혼과 칼을 서로 다른 쪽의 안내 레일에 달아 앞에서 두 머리가 보이게 한다.
            for (int i=0;i<2;i++)
            {
                int s = i==0 ? -1 : 1;
                string key = i==0 ? "front" : "rear";
                float x = s*.205f, z = s*.61f, edge = s*.827f;
                var foil = FoilLook.Metal(i==0);
                b.Add(x,.80f,z,.45f,.52f,.29f);
                b.Add(x,1.07f,z,.45f,.048f,.38f);
                b.Add(s*.67f,1.47f,1.12f,.18f,1.86f,.24f);
                b.Add(s*.67f,2.16f,(1.16f+z)/2,.15f,.13f,1.28f-z);
                b.Add(-s*.67f,1.83f,(1.16f+edge)/2,.13f,.11f,1.28f-edge);
                ScrapBin(b,x,s*1.10f,.57f,.37f);
                var gather = LineBox(n,x,1.084f,z*.87f,.36f,FoilLook.Line,.18f,foil);
                a.Add(gather,MotionKind.Stroke,Vector3.up,.053f,.6f,"gather");
                var bundle = Named(LineBox(n,x,1.144f,z,.36f,.10f,.23f,foil),key+"Bundle");
                leads[i] = LineBox(n,x,1.10f,s*.75f,.36f,FoilLook.Line,.154f,foil);
                var tip = LineBox(n,x,1.10f,s*.925f,.36f,FoilLook.Line,.20f,foil);

                // 진동자, 증폭부, 혼의 축을 맞추고 받침까지 내려온다.
                var horn = Carrier(n,key+"Head",new Vector3(x,1.454f,z));
                var end = LineMesh(n,"phorn_steel",Alloy,horn.localPosition);
                if (end==null)
                {
                    end = LineBox(n,x,1.535f,z,.26f,.162f,.135f,Alloy);
                    Round(n,new Vector3(x,1.73f,z),.14f,.24f,Alloy).SetParent(horn,true);
                }
                end.name = key+"Horn";
                end.SetParent(horn,true);
                var driver = LineMesh(n,"phorn_black",Gunmetal,horn.localPosition)
                    ?? Round(n,new Vector3(x,1.939f,z),.235f,.29f,Gunmetal);
                driver.SetParent(horn,true);
                LineBox(n,s*.435f,1.934f,z,.55f,.104f,.128f,Steel).SetParent(horn,true);
                Piston(n,horn,key+"Horn",new Vector3(s*.67f,1.95f,z),.62f,2.19f,.33f);
                a.AddCycle(horn,"tab_weld",Vector3.down,.325f,WeldPeriod,"lead");

                // 뒤 칼은 혼 바깥으로 더 내어 칼날이 보이게 한다.
                float bladeX = x+s*.10f;
                var cutter = Named(LineBox(n,bladeX,1.52f,edge,.59f,.25f,.039f,Alloy),key+"Cutter");
                LineBox(n,-s*.18f,1.625f,edge,1.06f,.073f,.09f,Dark).SetParent(cutter,true);
                Piston(n,cutter,key+"Cut",new Vector3(-s*.67f,1.644f,edge),.68f,1.88f,.24f);
                a.AddCycle(cutter,"tab_weld",Vector3.down,.34f,WeldPeriod,"lead",1);
                var spark = LineMesh(n,"pspark_iron",sparkOn,new Vector3(x,1.15f,z))
                    ?? LineBox(n,x+.163f,1.15f,z,.084f,.07f,.067f,sparkOn);
                spark.name = key+"Spark";
                var light = spark.GetComponent<Renderer>();
                spark.gameObject.SetActive(false);
                int lastCut = int.MinValue;
                a.AddCycle(null,"tab_weld",Vector3.zero,0,WeldPeriod,"lead",0,(ph,idx) =>
                {
                    float h = Mathf.Lerp(.1f,.035f,MachineCycle.Deform01("tab_weld",ph));
                    bundle.localScale = new Vector3(.36f,h,.23f);
                    bundle.localPosition = new Vector3(x,1.094f+h/2,z);
                    bool on = MachineCycle.InContact("tab_weld",ph) && Mathf.Repeat(ph*40,1)<.5f;
                    spark.gameObject.SetActive(on);
                    if (on) n.SetPartColor(light,sparkOn);
                    float cut = MachineCycle.Deform01("tab_weld",ph,1);
                    tip.gameObject.SetActive(cut<1);
                    if (cut<1 || lastCut==idx) return;
                    lastCut = idx;
                    scraps.Spawn(tip.localPosition,tip.localScale,foil,new Vector3(.12f,.3f,s*.47f),new Vector3(160,0,40));
                });
            }
            b.Finish("pweldFrame",Steel);
            for (int s=-1;s<=1;s+=2)
            {
                b.Add(s*.205f,.556f,s*1.10f,.51f,.032f,.31f);
                b.Add(s*.67f,1.48f,.99f,.068f,1.72f,.046f);
            }
            b.Finish("pweldRail",Gunmetal);
            b.Close();
            Pass(n,t =>
            {
                float into = t<0 ? 1 : Ph(t,0,.3f), join = t<0 ? 1 : Ph(t,.5f,.8f);
                stack.localPosition = new Vector3(-.9f*(1-into),1.04f,0);
                for (int i=0;i<2;i++)
                {
                    float s = i==0 ? -1 : 1;
                    leads[i].localPosition = new Vector3(s*.205f,1.10f,s*(.75f+.35f*(1-join)));
                }
            });
            Hook(n,v => sparkOn = HeatColor(v.Heat));
        }

        void Sealer(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"ppkg",-1.24f,1.15f,1.18f);
            var film = new Color(.76f,.8f,.85f);
            var b = new FrameBoxes(n);
            // 대표 구성. 필름 롤과 네 기둥 성형 틀, 아래 금형, 실링 실린더 받침.
            SpinRoll(n,Drum(n,-.94f,.76f,0,.40f,1.01f,film),-135,"form");
            b.Add(-.94f,.76f,.76f,.16f,.16f,.60f);
            b.Add(-.94f,.76f,1,.30f,.32f,.24f);
            DieFrame(b,-.31f,.303f,-.46f,.46f,1.87f);
            b.Add(-.31f,.683f,0,.63f,.286f,.98f);
            b.Add(.38f,.731f,0,.72f,.382f,1.01f);
            b.Add(.38f,.90f,-.82f,.52f,.056f,.66f);
            b.Add(.38f,.716f,-1.06f,.47f,.35f,.06f);
            b.Add(.38f,2.02f,.79f,.30f,.13f,.69f);
            b.Add(.38f,1.29f,1.03f,.23f,1.50f,.16f);
            b.Finish("ppkgFrame",Steel);
            // 금형 한가운데는 비워서 펀치가 누르는 만큼 컵 바닥이 내려간다.
            for (int s=-1;s<=1;s+=2)
            {
                b.Add(-.31f+s*.275f,.885f,0,.08f,.12f,.95f);
                b.Add(-.31f,.885f,s*.408f,.47f,.12f,.134f);
            }
            b.Finish("ppkgDie",Gunmetal);
            var web = LineBox(n,-.78f,.96f,0,.32f,.016f,.97f,film);
            for (int s=-1;s<=1;s+=2)
            {
                b.Add(-.31f+s*.275f,0,0,.08f,.016f,.97f);
                b.Add(-.31f,0,s*.413f,.47f,.016f,.144f);
            }
            var rim = b.Finish("ppkgFilm",film);
            var cup = Named(LineBox(n,-.31f,.96f,0,.47f,.012f,.682f,Steel),"cup");
            var walls = new Transform[4];
            for (int i=0;i<4;i++)
            {
                float side = i%2==0 ? -1 : 1;
                walls[i] = LineBox(n,-.31f+(i<2 ? side*.235f : 0),1,i<2 ? 0 : side*.341f,
                    i<2 ? .012f : .47f,.012f,i<2 ? .69f : .012f,film);
            }
            var punch = Named(LineBox(n,-.31f,1.21f,0,.43f,.19f,.637f,Alloy),"formPunch");
            Piston(n,punch,"form",new Vector3(-.31f,1.30f,.15f),.91f,1.97f,.52f,.137f);
            float pouchTop = 1.05f, depth = 0;
            void DrawCup()
            {
                cup.localPosition = new Vector3(-.31f,pouchTop-depth-.006f,0);
                foreach (var wall in walls)
                {
                    var at = wall.localPosition;
                    var size = wall.localScale;
                    wall.localPosition = new Vector3(at.x,pouchTop-depth/2,at.z);
                    wall.localScale = new Vector3(size.x,depth+.009f,size.z);
                }
            }
            var form = a.AddCycle(punch,"forming",Vector3.down,.12f/(1-MachineCycle.Of("forming").Tools[0].TouchLevel),
                FormPeriod,"form",0,(ph,idx) =>
                {
                    depth = .12f*MachineCycle.Deform01("forming",ph);
                    DrawCup();
                });
            var pouch = LineBox(n,.38f,1,0,.76f,.1f,.97f,film);
            var cell = Named(LineBox(n,.38f,1.12f,-.677f,.46f,.106f,.63f,FoilLook.Dry(true)),"insertCell");
            var insert = a.Add(cell,MotionKind.Stroke,Vector3.forward,.68f,1.2f,"insert");
            // 필름 앞에서 셀을 받치는 이송대는 셀이 들어갈 때 뒤에 남는다.
            var tray = LineBox(n,.38f,1,-.823f,.48f,.14f,.66f,Steel);

            // 3변 바의 누르는 면과 실링 선은 같은 자리다.
            Transform Jaws(string key, float height, Color color)
            {
                for (int s=-1;s<=1;s+=2) b.Add(s*.314f,0,0,.087f,height,.88f);
                b.Add(0,0,.40f,.552f,height,.08f);
                return b.Finish(key,color);
            }
            var lower = Jaws("ppkgLower",.064f,Dark);
            lower.localPosition = new Vector3(.38f,.92f,0);
            var bar = Named(Jaws("ppkgBar",.067f,HeatColor(.5f)),"sealBar");
            bar.localPosition = new Vector3(.38f,1.6235f,0);
            b.Add(0,.083f,.36f,.71f,.10f,.15f);
            for (int s=-1;s<=1;s+=2) b.Add(s*.31f,.08f,0,.09f,.10f,.87f);
            var jaw = b.Finish("ppkgJaw",Steel);
            jaw.SetParent(bar,false);
            Piston(n,bar,"seal",new Vector3(.38f,1.736f,.36f),.88f,2.071f,.49f,.139f);
            var stripe = Named(Jaws("ppkgStripe",.012f,Color.white),"sealLine");
            b.Close();
            var stripeR = stripe.GetComponent<Renderer>();
            var sealGlow = Color.white;
            stripe.gameObject.SetActive(false);
            var seal = a.AddCycle(bar,"insert_seal",Vector3.down,.6f,SealPeriod,"seal",0,(ph,idx) =>
            {
                float d = MachineCycle.Deform01("insert_seal",ph);
                stripe.gameObject.SetActive(d>0);
                n.SetPartColor(stripeR,Color.Lerp(film,sealGlow,d));
            });
            var tools = new[] { form,insert,seal };
            Pass(n,t =>
            {
                float h = t<0 ? .10f : .03f+.05f*Ph(t,0,.3f)+.09f*Ph(t,.35f,.65f);
                float dy = .95f+h-pouchTop;
                pouchTop = .95f+h;
                pouch.localPosition = new Vector3(.38f,.95f+h/2,0);
                pouch.localScale = new Vector3(.76f,h,.97f);
                tray.localPosition = new Vector3(.38f,(.928f+pouchTop+.017f)/2,-.823f);
                tray.localScale = new Vector3(.48f,pouchTop+.017f-.928f,.66f);
                rim.localPosition = new Vector3(0,pouchTop-.008f,0);
                Span(web,new Vector3(-.94f,.96f,0),new Vector3(-.62f,pouchTop-.008f,0),.016f);
                stripe.localPosition = new Vector3(.38f,pouchTop+.006f,0);
                foreach (var m in tools)
                {
                    m.BasePos += Vector3.up*dy;
                    m.T.localPosition += Vector3.up*dy;
                }
                DrawCup();
            });
            Hook(n,v =>
            {
                a.Rate = v.Rate;
                n.SetPartColor(bar.GetComponent<Renderer>(),HeatColor(v.Heat));
                sealGlow = Color.Lerp(new Color(.80f,.84f,.89f),Color.white,v.Heat);
            });
        }
    }
}
