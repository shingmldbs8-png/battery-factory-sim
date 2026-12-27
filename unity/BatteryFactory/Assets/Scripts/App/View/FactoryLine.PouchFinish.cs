// 파우치 조립과 활성화. 길이, 위치, 속도와 색은 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        void Filler(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            LineCabinet(n);
            // 대표 구성. 열린 변을 위로 잡고 투명한 방 안에서 주입한다.
            var b = new FrameBoxes(n);
            b.Add(-.2f,.81f,ToolZ,.99f,.10f,.74f);
            foreach (float x in new[] {-.57f,.17f})
            {
                b.Add(x,1.105f,ToolZ,.07f,.49f,.27f);
                b.Add(x,1.31f,ToolZ,.12f,.08f,.21f);
            }
            b.Add(.55f,1.24f,-.03f,.29f,.96f,.10f);
            b.Add(.55f,1.845f,.165f,.24f,.10f,.10f);
            b.Finish("pfillClamp",Gunmetal);
            b.Add(-.2f,1.22f,-.55f,1,.72f,.016f);
            foreach (float x in new[] {-.69f,.29f}) b.Add(x,1.22f,ToolZ,.016f,.72f,.74f);
            b.Add(-.2f,1.58f,ToolZ,1,.016f,.74f);
            b.Add(-.2f,1.22f,.19f,1,.72f,.016f);
            b.Finish("pfill_glass",ClearPane);
            b.Add(-.2f,.91f,ToolZ,.7f,.105f,.18f);
            foreach (float z in new[] {ToolZ-.072f,ToolZ+.072f})
                b.Add(-.2f,1.18f,z,.7f,.52f,.036f);
            b.Finish("pfillFilm",PouchColor).name = "fillPouch";
            b.Close();
            var wet = Named(LineBox(n,-.2f,1.16f,-.279f,.42f,.24f,.02f,PouchColor),"wetWindow");
            a.AddBlink(wet,PouchColor,Blue,.9f,"wet");

            var head = LineHead(n,-.2f,1.89f,.25f,"inject");
            var nozzle = Round(n,new Vector3(-.2f,1.75f,ToolZ),.072f,.30f,Alloy);
            Named(nozzle,"nozzle").SetParent(head,true);
            // 용기에서 펌프를 지나 실린더로 가는 관. 속 막대가 내려가도 관 끝을 벗어나지 않는다.
            Piston(n,head,"inject",new Vector3(-.2f,2.12f,ToolZ),.39f,2.335f,.235f,.085f);
            Supply(n);
            a.AddBlink(LineBox(n,.55f,1.845f,.112f,.22f,.08f,.04f,LampOff),LampOff,Green,.4f,"vacuum");
            var gauge = Named(LineBox(n,.55f,1,-.103f,.10f,.4f,.04f,Blue),"fillGauge");
            float full = .4f, progress = -1;
            void LayGauge()
            {
                float h = Mathf.Max(.02f,full*(1-.9f*Ph(progress,.33f,.66f)));
                gauge.localScale = new Vector3(.1f,h,.04f);
                gauge.localPosition = new Vector3(.55f,.81f+h/2,-.103f);
            }
            Pass(n,t => { progress = t; LayGauge(); });
            Hook(n,v =>
            {
                a.Rate = v.Rate;
                full = Mathf.Lerp(.1f,.78f,v.Fill);
                LayGauge();
            });
        }

        void VacuumSealer(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"pvac",-1.08f,1.08f,1.04f);
            // 대표 구성. 위와 앞에 창이 있는 진공 방과 뒤쪽 펌프, 압력 계기.
            var b = new FrameBoxes(n);
            b.Add(0,.73f,0,1.78f,.38f,1.58f);
            b.Add(.43f,2.065f,.565f,.29f,.115f,.89f);
            b.Add(-.68f,1.27f,.82f,.29f,1.46f,.2f);
            b.Finish("pvacBase",Steel);
            foreach (float x in new[] {-.83f,.83f})
            {
                b.Add(x,1.655f,0,.09f,.09f,1.57f);
                b.Add(x,1.29f,0,.045f,.74f,1.56f);
            }
            foreach (float z in new[] {-.75f,.75f})
            {
                b.Add(0,1.655f,z,1.65f,.075f,.06f);
                foreach (float x in new[] {-.83f,.83f}) b.Add(x,1.28f,z,.095f,.72f,.09f);
            }
            var door = b.Finish("pvacLid_white",Enamel);
            n.AddCover(door);
            n.KeepDoor(door);
            b.Add(0,1.65f,0,1.59f,.017f,1.47f);
            foreach (float z in new[] {-.75f,.75f}) b.Add(0,1.27f,z,1.6f,.71f,.017f);
            n.KeepDoor(b.Finish("pvacLid_glass",ClearPane));
            b.Add(-.68f,1.89f,.32f,.065f,.50f,.065f);
            b.Add(-.68f,2.11f,.465f,.065f,.065f,.32f);
            b.Add(-.56f,1.75f,.32f,.26f,.055f,.055f);
            b.Finish("pvacPipe",Alloy);
            b.Close();
            if (LineMesh(n,"ppump_black",Gunmetal)!=null)
                LineMesh(n,"ppump_iron",Steel);
            else
            {
                Drum(n,-.68f,2.11f,.66f,.36f,.40f,Gunmetal).name = LinePrefix+"ppump_black";
                Drum(n,-.68f,2.11f,.46f,.29f,.04f,Steel).name = LinePrefix+"ppump_iron";
            }
            Drum(n,-.405f,1.75f,.32f,.30f,.12f,Gunmetal);
            Drum(n,-.405f,1.75f,.254f,.25f,.018f,Enamel);
            var dial = LineBox(n,-.405f,1.775f,.237f,.018f,.13f,.018f,Dark);
            var lamp = LineBox(n,-.405f,1.687f,.235f,.115f,.04f,.024f,LampOff);
            a.AddBlink(lamp,LampOff,Green,.4f,"evacuate");

            var pouch = Named(LineBox(n,0,.98f,0,1.2f,.12f,1.40f,PouchColor),"vacuumPouch");
            var bar = Named(LineBox(n,.43f,1.48f,0,.126f,.12f,1.43f,HeatColor(.5f)),"lastSeal");
            Piston(n,bar,"lastSeal",new Vector3(.43f,1.53f,.17f),.94f,2.095f,.56f,.123f);
            var stripe = Named(LineBox(n,.43f,1.046f,0,.1f,.012f,1.4f,PouchColor),"lastLine");
            stripe.gameObject.SetActive(false);
            var stroke = a.AddCycle(bar,"vacuum_seal",Vector3.down,.38f,SealPeriod,"close",0,(ph,idx) =>
            {
                float d = MachineCycle.Deform01("vacuum_seal",ph);
                stripe.gameObject.SetActive(d>0);
                n.SetPartColor(stripe.GetComponent<Renderer>(),Color.Lerp(PouchColor,Color.white,d));
            });
            Pass(n,t =>
            {
                float h = t<0 ? .12f : Mathf.Lerp(.34f,.12f,Ph(t,0,.5f));
                float x = t<0 ? 0 : -.12f*Ph(t,.5f,1);
                pouch.localScale = new Vector3(1.2f,h,1.4f);
                pouch.localPosition = new Vector3(x,.92f+h/2,0);
                stripe.localPosition = new Vector3(.43f,.926f+h,0);
                stroke.Amount = .50f-h;
                dial.localRotation = Quaternion.Euler(0,0,55-110*Ph(t,0,.5f));
            });
            Hook(n,v =>
            {
                a.Rate = v.Rate;
                n.SetPartColor(bar.GetComponent<Renderer>(),HeatColor(v.Heat));
            });
        }

        void Aging(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"pstore",-1.28f,1.64f,.96f);
            StorageChamber(n);
            var cells = new Renderer[9];
            var homes = new Vector3[9];
            for (int r=0;r<3;r++)
            {
                float floor = .61f+r*.495f;
                // 은빛 셀이 하나씩 구분되도록 선반은 어둡게, 셀 사이는 벌린다.
                LineBox(n,-.39f,floor-.035f,0,1.56f,.07f,1.40f,Gunmetal);
                for (int c=0;c<3;c++)
                {
                    int i = r*3+c;
                    homes[i] = new Vector3(-.90f+.51f*c,floor+.06f,-.33f);
                    cells[i] = Named(Part(n,PrimitiveType.Cube,homes[i],new Vector3(.42f,.12f,.70f),PouchColor),
                        "stored"+i).GetComponent<Renderer>();
                }
            }
            var lamps = new Motion[4];
            for (int i=0;i<4;i++)
            {
                var lamp = LineBox(n,.415f,1.34f+i*.105f,-.881f,.101f,.064f,.024f,LampOff);
                lamps[i] = a.AddBlink(lamp,LampOff,HeatColor(.5f),1.6f,"age");
                lamps[i].Phase = i*.4f;
            }
            a.AddBlink(LineBox(n,.415f,1.16f,-.881f,.101f,.12f,.024f,LampOff),LampOff,Blue,.9f,"wet");
            var heater = Named(LineBox(n,-.39f,2.177f,-.85f,.62f,.066f,.024f,LampOff),"heaterLamp");
            var days = Named(LineBox(n,-.38f,.30f,-.992f,1.2f,.085f,.024f,Green),"daysGauge");

            GasTools(n,a,out var pocket,out var hole,out var seam);
            var moving = cells[5].transform;
            float progress = -1, hotness = .5f, pierce = 0, seal = 0, trim = 0;
            void Bag()
            {
                bool cutting = progress>=.66f;
                bool ready = progress>=.50f;
                float cut = cutting ? MachineCycle.Deform01("trimming",trim) : 0;
                float flat = cutting ? 1 : ready ? Ph(pierce,.4f,.8f) : 0;
                float h = Mathf.Lerp(.16f,.04f,flat);
                float y = moving.localPosition.y-moving.localScale.y/2;
                Vector3 edge = new Vector3(moving.localPosition.x+moving.localScale.x/2,y,moving.localPosition.z);
                pocket.localScale = new Vector3(.41f,h,.70f);
                pocket.localPosition = edge+new Vector3(.205f,h/2,0);
                // 칼이 지난 뒤 같은 조각을 통 안으로 떨어뜨린다.
                float fall = cut>=1 ? Ph(trim,.38f,.70f) : 0;
                pocket.localPosition += new Vector3(.045f*fall,-.22f*fall*fall,0);
                pocket.localRotation = Quaternion.Euler(0,0,-18*fall*(1-fall));
                pocket.gameObject.SetActive(progress>=.33f && fall<1);
                hole.gameObject.SetActive(ready && !cutting && MachineCycle.Deform01("degassing",pierce)>0 && pierce<.85f);
                hole.localPosition = new Vector3(1.38f,y+h+.006f,.20f);
                seam.gameObject.SetActive(ready && (cutting || MachineCycle.Deform01("degassing",seal,1)>0));
                seam.localPosition = new Vector3(.98f,y+moving.localScale.y+.006f,.10f);
            }
            a.AddCycle(null,"degassing",Vector3.zero,0,DegasPeriod,"degas",0,(ph,idx) => pierce = ph);
            a.AddCycle(null,"degassing",Vector3.zero,0,DegasPeriod,"reseal",1,(ph,idx) => seal = ph);
            a.AddCycle(null,"trimming",Vector3.zero,0,TrimPeriod,"trim",0,(ph,idx) => { trim = ph; Bag(); });
            void Store(float t)
            {
                progress = t;
                float slide = t<0 ? 1 : Ph(t,0,.12f);
                float warm = Ph(t,.15f,.22f)-Ph(t,.25f,.32f);
                Color heat = HeatColor(hotness);
                n.SetPartColor(heater.GetComponent<Renderer>(),Color.Lerp(LampOff,heat,warm));
                for (int i=0;i<cells.Length;i++)
                {
                    cells[i].transform.localPosition = homes[i]-Vector3.forward*(1.2f*(1-slide));
                    n.SetPartColor(cells[i],Color.Lerp(PouchColor,heat,.6f*warm));
                }
                float q = Ph(t,.33f,.50f);
                float height = t<0 ? .12f : Mathf.Lerp(.16f,.09f,Ph(t,.45f,.66f));
                float width = .42f-.15f*Ph(t,.66f,.85f);
                moving.localScale = new Vector3(width,height,.70f);
                // 가운데 선반을 벗어난 뒤 아래 받침으로 내린다.
                var at = moving.localPosition;
                at.x = Mathf.Lerp(at.x,1.12f-width/2,q);
                at.y = Mathf.Lerp(at.y, .765f+height/2,Ph(q,.68f,1));
                at.z = Mathf.Lerp(at.z,.10f,q);
                moving.localPosition = at;
                Bag();
            }
            Pass(n,Store);
            Hook(n,v =>
            {
                foreach (var lamp in lamps) lamp.On = HeatColor(v.Heat);
                hotness = v.HotHeat;
                float w = Mathf.Lerp(.2f,1.5f,v.Fill);
                days.localScale = new Vector3(w,.085f,.024f);
                days.localPosition = new Vector3(-1.13f+w/2,.30f,-.992f);
                Store(progress);
            });
        }

        void Formation(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            LineCabinet(n,"charge",2.20f,.18f,2.60f,1.60f);
            // 기본 도형의 신호등 아래 받침에도 모델과 같은 이름을 붙인다.
            if (WorkModels.Find(LinePrefix+"tower_black")==null)
            {
                var green = n.transform.Find(LinePrefix+"tower_green");
                n.transform.GetChild(green.GetSiblingIndex()-1).name = LinePrefix+"tower_black";
            }
            ContactRack(n);
            var cells = new Renderer[9];
            for (int r=0;r<3;r++)
            {
                float floor = .25f+r*.75f;
                Shelf(n,floor,2);
                for (int c=0;c<3;c++)
                {
                    float x = -.60f+c*.60f;
                    int i = r*3+c;
                    cells[i] = Named(LineBox(n,x,floor+.205f,-.48f,.38f,.41f,.15f,PouchColor),
                        "chargeCell"+i).GetComponent<Renderer>();
                    var lamp = Named(LineBox(n,x,floor-.034f,-.721f,.33f,.067f,.05f,LampOff),"slotLamp"+i);
                    var m = r<2 ? a.AddBlink(lamp,LampOff,Green,.8f,"charge")
                        : a.AddBlink(lamp,LampOff,Blue,.8f,"discharge");
                    m.Phase = c*.15f;
                }
            }
            var tray = Named(LineBox(n,0,.22f,-1.19f,1.40f,.08f,.60f,Steel),"chargeTray");
            a.Add(tray,MotionKind.Stroke,Vector3.forward,.5f,1.2f,"load");
            var b = new FrameBoxes(n);
            foreach (float x in new[] {-.64f,.64f}) b.Add(x,.154f,-1.03f,.087f,.06f,.74f);
            b.Add(-.99f,1.30f,-.88f,.125f,2.05f,.29f);
            b.Add(0,2.54f,-.79f,.46f,.08f,.10f);
            b.Finish("pchargeFrame",Gunmetal);
            b.Close();
            var volt = Named(LineBox(n,-.99f,.82f,-1.037f,.084f,1,.028f,Green),"voltGauge");
            var heat = Named(LineBox(n,0,2.54f,-.853f,.38f,.044f,.027f,LampOff),"chargeHeat");
            Pass(n,t =>
            {
                float charged = Ph(t,.1f,.6f)-.8f*Ph(t,.6f,.8f)+.8f*Ph(t,.8f,1);
                for (int i=0;i<cells.Length;i++)
                {
                    cells[i].gameObject.SetActive(t<0 || t*3.2f>(float)i/cells.Length);
                    n.SetPartColor(cells[i],Color.Lerp(PouchColor,Green,.6f*charged));
                }
            });
            Hook(n,v =>
            {
                a.Rate = v.Rate;
                float h = Mathf.Lerp(.6f,1.9f,v.Fill);
                volt.localScale = new Vector3(.084f,h,.028f);
                volt.localPosition = new Vector3(-.99f,.32f+h/2,-1.037f);
                n.SetPartColor(heat.GetComponent<Renderer>(),HeatColor(v.Heat));
            });
        }

        void Tester(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            PouchCase(n,"ptest",-1.5f,1.5f,.88f);
            // 대표 구성. 뒤 가로 레일에서 앞으로 나온 두 실린더와 카메라 이송 축.
            var b = new FrameBoxes(n);
            b.Add(0,.715f,0,2.96f,.35f,1.34f);
            b.Add(0,2.08f,.716f,2.88f,.17f,.22f);
            foreach (float x in new[] {0,.57f})
            {
                b.Add(x,2.08f,.35f,.26f,.13f,.82f);
                b.Add(x,2.08f,.65f,.32f,.21f,.25f);
            }
            foreach (float z in new[] {-.645f,.645f}) b.Add(0,.91f,z,2.96f,.084f,.065f);
            b.Finish("ptestFrame",Steel);
            b.Add(0,.905f,0,2.96f,.03f,1.20f);
            b.Add(0,2.08f,.60f,2.78f,.052f,.018f);
            b.Add(-.64f,.691f,-.68f,1.48f,.20f,.07f);
            b.Finish("ptestBelt",Belt);
            b.Close();
            var cell = Named(LineBox(n,0,.98f,0,.74f,.12f,1.1f,PouchColor),"gradeCell");
            var label = Named(LineBox(n,0,1.05f,0,.26f,.02f,.28f,Green),"gradeLabel");
            var stamp = Named(LineBox(n,.57f,1.50f,0,.32f,.16f,.32f,Backplate),"sticker");
            LineBox(n,.57f,1.405f,0,.26f,.03f,.28f,Gunmetal).SetParent(stamp,true);
            Piston(n,stamp,"sticker",new Vector3(.57f,1.57f,0),.93f,2.12f,.51f,.104f);
            a.Add(stamp,MotionKind.Stroke,Vector3.down,.35f,.9f,"grade");
            var contact = Named(LineBox(n,0,1.59f,0,.32f,.125f,.21f,Gunmetal),"probe");
            foreach (float x in new[] {-.109f,.109f})
                Round(n,new Vector3(x,1.456f,0),.05f,.15f,Alloy).SetParent(contact,true);
            Piston(n,contact,"probe",new Vector3(0,1.64f,0),.89f,2.12f,.51f,.104f);
            a.Add(contact,MotionKind.Stroke,Vector3.down,.34f,1.4f,"check");

            // 카메라가 뒤로 갈 때도 앞에서 보이도록 레일을 왼쪽에 둔다.
            Named(LineBox(n,-.72f,2.024f,.106f,.19f,.126f,1.39f,Alloy),"cameraRail");
            // 조명 모델의 배율이 1로 남도록 크기 1인 이송대에 함께 단다.
            var camera = Carrier(n,"cameraHead",new Vector3(-.56f,1.66f,-.40f));
            Named(LineBox(n,-.56f,1.66f,-.40f,.27f,.20f,.26f,Backplate),"camera").SetParent(camera,true);
            Named(LineBox(n,-.56f,1.86f,-.40f,.097f,.24f,.105f,Alloy),"cameraRod").SetParent(camera,true);
            Named(LineBox(n,-.64f,1.98f,-.40f,.35f,.13f,.21f,Gunmetal),"cameraGuide").SetParent(camera,true);
            var ring = LineMesh(n,"plight_steel",Color.white,camera.localPosition);
            if (ring==null) ring = Named(Round(n,new Vector3(-.56f,1.466f,-.40f),.39f,.043f,Color.white),
                LinePrefix+"plight_steel");
            ring.SetParent(camera,true);
            Round(n,new Vector3(-.56f,1.49f,-.40f),.21f,.16f,Gunmetal).SetParent(camera,true);
            a.Add(camera,MotionKind.Stroke,Vector3.forward,.8f,1.4f,"check");
            for (int i=0;i<5;i++)
            {
                var lamp = Named(LineBox(n,-1.2f+i*.28f,.69f,-.733f,.2f,.12f,.04f,LampOff),"checkLamp"+i);
                a.AddBlink(lamp,LampOff,Green,1.4f,"check").Phase = i*.28f;
            }
            Pass(n,t =>
            {
                float x = t<0 ? 0 : Mathf.Lerp(1.3f,-1.2f,t);
                cell.localPosition = new Vector3(x,.98f,0);
                label.localPosition = new Vector3(x,1.05f,0);
                label.gameObject.SetActive(t<0 || t>.3f);
            });
        }
    }
}
