// 공장 라인의 전극 설비. 치수와 속도는 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        void Mixer(string id, string title, Vector3 p)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            ElectrodeCase(n,"mc",-MixerHalf,MixerHalf,.40f,2.90f,1.20f);
            var vessel = LineMesh(n,"evessel_steel",new Color(.56f,.57f,.58f));
            if (vessel == null)
            {
                vessel = Round(n,new Vector3(0,1.34f,0),1.62f,1.52f,Steel);
                vessel.name = LinePrefix+"evessel_steel";
                Round(n,new Vector3(0,.51f,0),1.66f,.14f,Alloy);
            }
            n.AddCover(vessel);
            n.AddCover(LineMesh(n,"elid_iron",Steel) ?? Round(n,new Vector3(0,2.155f,0),1.68f,.15f,Steel));

            // 대표 구성. 뚜껑 아래 회전판을 따라 축이 공전하고 날개는 각자 돈다.
            var rotor = new GameObject("planet").transform;
            rotor.SetParent(n.transform,false);
            rotor.localPosition = new Vector3(0,2.10f,0);
            var plate = Round(n,new Vector3(0,2.078f,0),1.06f,.06f,Dark);
            plate.SetParent(rotor,true);
            n.AddCover(plate);
            a.Add(rotor,MotionKind.Spin,Vector3.up,120,1,"stir");
            for (int i=0;i<3;i++)
            {
                bool disc = i==2;
                var at = disc ? new Vector3(0,0,-.385f) : new Vector3(i==0 ? -.365f : .365f,0,0);
                string key = disc ? "edisc_steel" : "epaddle_iron";
                var tool = LineMesh(n,key,disc ? Alloy : Steel);
                if (tool == null)
                {
                    tool = new GameObject(LinePrefix+key).transform;
                    tool.SetParent(n.transform,false);
                    Round(n,new Vector3(0,-.65f,0),.066f,1.39f,Steel).SetParent(tool,true);
                    if (disc)
                    {
                        Round(n,new Vector3(0,-1.31f,0),.29f,.046f,Alloy).SetParent(tool,true);
                        LineBox(n,.14f,-1.31f,0,.04f,.08f,.04f,Dark).SetParent(tool,true);
                    }
                    else
                        for (int j=0;j<7;j++)
                        {
                            var blade = LineBox(n,0,-.26f-j*.16f,0,.38f,.17f,.066f,Steel);
                            blade.localRotation = Quaternion.Euler(0,j*28,0);
                            blade.SetParent(tool,true);
                        }
                }
                tool.SetParent(rotor,false);
                tool.localPosition = at;
                a.Add(tool,MotionKind.Spin,Vector3.up,disc ? 840 : 360,1,"stir");
            }
            a.Add(LineBox(n,.60f,2.44f,-.155f,.22f,.05f,.20f,Dark),MotionKind.Stroke,Vector3.back,.076f,.8f,"feed");
            var drop = Round(n,new Vector3(-.61f,1.895f,0),.054f,.084f,new Color(.74f,.85f,.91f,.38f));
            Glaze(drop.GetComponent<Renderer>());
            a.Add(drop,MotionKind.Stroke,Vector3.down,.15f,.5f,"solvent");
            a.AddBlink(LineBox(n,0,2.49f,-.59f,.088f,.026f,.018f,LampOff),LampOff,Green,.5f,"degas");
            a.Add(LineBox(n,.99f,.79f,0,.13f,.075f,.20f,Dark),MotionKind.Stroke,Vector3.right,.09f,.8f,"discharge");

            var fill = Round(n,new Vector3(0,1.15f,0),1.50f,1.2f,Slurry);
            fill.name = "slurry";
            var surface = fill.GetComponent<Renderer>();
            Color mixed = Slurry;
            float progress = -1;
            void Fill(float t)
            {
                progress = t;
                float level = t<0 ? .60f : Mathf.Lerp(.05f,.60f,Ph(t,0,.4f))*(1-.9f*Ph(t,.8f,1));
                fill.localScale = new Vector3(1.50f,level,1.50f);
                fill.localPosition = new Vector3(0,.55f+level,0);
                n.SetPartColor(surface,t<0 ? mixed : Color.Lerp(new Color(.55f,.56f,.60f),mixed,Ph(t,.2f,.6f)));
            }
            Pass(n,Fill);
            Hook(n,v =>
            {
                mixed = Color.Lerp(new Color(.42f,.42f,.45f),new Color(.08f,.08f,.09f),v.Thickness);
                Fill(progress);
            });
        }

        // 라인의 감긴 전극. 본체와 고리 모두 설비에 등록한다. 치수는 화면용 값.
        Transform ElectrodeDrum(EquipmentNode n, float x, float y, float z, float dia, float depth, Color foil)
        {
            var drum = Drum(n, x,y,z,dia,depth,FoilLook.Dry(foil == CathodeFoil));
            var edge = FoilLook.Rings(drum, WorkpieceView.Solid, true);
            edge.T.localScale = new Vector3(.5f, 2f + .008f/depth, .5f);
            drum.gameObject.AddComponent<FoilLook>().Own(edge.Mesh);
            n.Register(edge.R, foil);
            return drum;
        }

        void Coater(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            bool cat = foil==CathodeFoil;
            CoaterFrame(n);
            SpinRoll(n,Drum(n,-3,.673f,0,.70f,1.2f,foil),-120,"unwind");
            SpinRoll(n,Drum(n,-2.41f,.903f,0,.24f,1.26f,Alloy),-350,"unwind");
            SpinRoll(n,Drum(n,-1.75f,.733f,0,.58f,1.28f,Alloy),-145,"die");
            SpinRoll(n,ElectrodeDrum(n,3.52f,.673f,0,.70f,1.20f,foil),-120,"rewind");

            const float webTop = 1.035f, mid = webTop-FoilLook.Line*.5f;
            LineBox(n,-2.375f,mid,0,1.25f,FoilLook.Line,1.2f,foil);
            LineBox(n,.885f,mid,0,5.27f,FoilLook.Line,1.1f,FoilLook.Dry(cat));
            for (int side=-1;side<=1;side+=2)
                LineBox(n,.885f,mid,side*.575f,5.27f,FoilLook.Line,.05f,foil);
            a.Add(LineBox(n,-1.6f,webTop+.003f,-.573f,.045f,.006f,.042f,Dark),
                MotionKind.Slide,Vector3.right,1.2f,5);
            var wet = LineBox(n,0,webTop,0,1,.1f,1.10f,FoilLook.Wet(cat));
            var dry = LineBox(n,0,webTop,0,1,.06f,1.10f,FoilLook.Dry(cat));
            wet.name = "wet";
            dry.name = "dry";
            float height = .06f, progress = -1;
            void Lay(Transform t,float start,float end,float h)
            {
                t.gameObject.SetActive(end-start>.01f);
                if (end-start<=.01f) return;
                t.localScale = new Vector3(end-start,h,1.1f);
                t.localPosition = new Vector3((start+end)/2,webTop+h/2,0);
            }
            void Coat(float t)
            {
                progress = t;
                float lead = t<0 ? 3.52f : Mathf.Lerp(-1.75f,3.5f,Ph(t,.15f,.9f));
                // 양극 슬러리는 마른 전극과 같은 두께로 그린다 (화면용 값)
                Lay(wet,-1.75f,Mathf.Min(lead,1),height*(cat ? 1 : 1.9f));
                Lay(dry,1,lead,height);
            }
            Pass(n,Coat);
            var heaters = new Motion[3];
            var lamps = new Renderer[3];
            for (int i=0;i<3;i++)
            {
                float x = -.71f+i*1.22f;
                var heat = LineBox(n,x,1.493f,-.53f,.92f,.081f,.16f,HeatColor(.5f));
                heat.name = "heater";
                heaters[i] = a.AddBlink(heat,Color.Lerp(HeatColor(.5f),Dark,.25f),HeatColor(.5f),.6f+i*.1f,"dry");
                lamps[i] = LineBox(n,x,2.048f,-.654f,.66f,.04f,.16f,HeatColor(.5f)).GetComponent<Renderer>();
                lamps[i].name = "heatLamp";
            }
            Hook(n,v =>
            {
                a.Rate = v.Rate;
                height = Mathf.Lerp(.02f,.16f,v.Thickness);
                Coat(progress);
                Color hot = HeatColor(v.Heat);
                for (int i=0;i<3;i++)
                {
                    heaters[i].On = hot;
                    heaters[i].Off = Color.Lerp(hot,Dark,.25f);
                    n.SetPartColor(heaters[i].Renderer,hot);
                    n.SetPartColor(lamps[i],hot);
                }
                bool crack = v.ShowDefect && v.RiskId=="coating_crack";
                n.SetPartColor(dry.GetComponent<Renderer>(),crack ? new Color(.45f,.20f,.15f) : FoilLook.Dry(cat));
                n.SetPartColor(wet.GetComponent<Renderer>(),crack ? new Color(.32f,.14f,.11f) : FoilLook.Wet(cat));
            });
        }

        /// <summary>위쪽 베어링 블록 높이의 절반. 앞 블록 위아래로 롤이 보이게 얇게 둔다 (화면용 값).</summary>
        const float BearingHalf = .11f;

        void RollPress(string id, string title, Vector3 p, Color foil)
        {
            var n = Node(id,title,p);
            var a = Anim(n);
            ElectrodeCase(n,"rc",-PressHalf,PressHalf,.34f,2.53f,1.10f);
            var dry = FoilLook.Dry(foil==CathodeFoil);
            SpinRoll(n,ElectrodeDrum(n,-2.20f,1.26f,0,.60f,1.46f,foil),-120,"feed");
            SpinRoll(n,Drum(n,-.60f,1.21f,0,.70f,1.55f,Alloy),-200,"press",.94f);
            var upper = Drum(n,-.60f,1.96f,0,.70f,1.55f,Alloy);
            var spin = SpinRoll(n,upper,200,"press",.94f);
            var bearings = new Transform[2];
            var rods = new Transform[2];
            for (int i=0;i<2;i++)
            {
                float z = i==0 ? -.855f : .855f;
                bearings[i] = LineBox(n,-.6f,1.96f,z,.96f,2*BearingHalf,.165f,Steel);
                bearings[i].name = "bearing";
                rods[i] = Round(n,new Vector3(-.6f,2.27f,z),.154f,.28f,Alloy);
                rods[i].name = "rod";
            }

            const float floor = 1.56f, nip = -.60f, slit = 1.30f;
            var before = LineBox(n,-1.40f,floor+.04f,0,1.60f,.08f,1.40f,dry);
            before.name = "entryWeb";
            var contactWeb = LineBox(n,-.45f,floor+.025f,0,.30f,.05f,1.40f,dry);
            contactWeb.name = "nipWeb";
            var after = LineBox(n,.50f,floor+.025f,0,1.60f,.05f,1.40f,dry);
            after.name = "pressedWeb";
            for (int side=-1;side<=1;side+=2)
                LineBox(n,-.45f,floor+.006f,side*.715f,3.50f,FoilLook.Line,.03f,foil);
            a.Add(LineBox(n,nip,floor+.015f,-.715f,.07f,.006f,.03f,Steel),
                MotionKind.Slide,Vector3.right,.8f,1.9f,"press");

            // 칼 축의 양쪽 끝은 뒤쪽 모터와 앞쪽 고정 나사까지 이어진다.
            float[] cuts = { -.45f,0,.45f };
            var knives = new System.Collections.Generic.List<Renderer>();
            for (int i=0;i<2;i++)
            {
                float y = i==0 ? 1.75f : 1.37f;
                var at = new Vector3(slit,y,i==0 ? 0 : .044f);
                var axle = LineMesh(n,"eknife_black",Gunmetal,at);
                string name = i==0 ? "knife" : "counterKnife";
                if (axle != null)
                {
                    var knife = LineMesh(n,"eknife_steel",Alloy,at);
                    knife.SetParent(axle,true);
                    knife.name = name;
                    knives.Add(knife.GetComponent<Renderer>());
                    a.Add(axle,MotionKind.Spin,Vector3.forward,i==0 ? 360 : -360,1,"slit");
                }
                else
                {
                    axle = Drum(n,slit,y,at.z,.13f,1.66f,Dark);
                    foreach (float z in cuts)
                    {
                        var knife = Drum(n,slit,y,z+at.z,.38f,.042f,Alloy);
                        knife.name = name;
                        knife.SetParent(axle,true);
                        knives.Add(knife.GetComponent<Renderer>());
                    }
                    Drum(n,slit+.104f,y,at.z-.475f,.047f,.108f,Gunmetal).SetParent(axle,true);
                    a.Add(axle,MotionKind.Spin,Vector3.up,i==0 ? 360 : -360,1,"slit");
                }
            }
            SpinRoll(n,ElectrodeDrum(n,2.40f,.80f,0,.70f,.96f,foil),-120,"rewind");
            SpinRoll(n,ElectrodeDrum(n,2.40f,2.30f,0,.60f,.96f,foil),120,"rewind");
            var lanes = new Transform[2];
            var edges = new Transform[2];
            int lane = 0;
            foreach (var (z0,z1,scrap) in MachineCycle.SlitLanes(cuts,-.70f,.70f))
            {
                float z = (z0+z1)/2, width = z1-z0-.03f;
                var from = new Vector3(slit,floor+.006f,z);
                if (scrap)
                {
                    var to = new Vector3(1.91f,.65f,z+Mathf.Sign(z)*.15f);
                    var waste = LineBox(n,0,0,0,1,FoilLook.Line,width,foil);
                    Span(waste,from,to,FoilLook.Line);
                    continue;
                }
                lanes[lane] = LineBox(n,0,0,z,1,.04f,width,dry);
                edges[lane] = LineBox(n,0,0,z,1,FoilLook.Line,.022f,foil);
                lane++;
            }
            var teeth = new FrameBoxes(n);
            for (int i=0;i<5;i++) teeth.Add(.12f+i*.136f,.018f,0,.039f,.055f,.034f);
            var burr = teeth.Finish("eburr",new Color(.90f,.45f,.20f));
            teeth.Close();
            burr.gameObject.SetActive(false);

            // 진행 조각은 압착 전후의 표면을 따라가고 칼을 지난 뒤에는 두 줄로 갈린다.
            var patch = LineBox(n,0,0,0,.60f,.01f,1.30f,Color.Lerp(dry,Steel,.28f));
            var second = LineBox(n,0,0,0,.60f,.01f,.39f,Color.Lerp(dry,Steel,.28f));
            float progress = -1;
            void Feed(float t)
            {
                progress = t;
                float x = Mathf.Lerp(-2,2.1f,t);
                bool on = t>=0 && t<.98f;
                patch.gameObject.SetActive(on);
                second.gameObject.SetActive(on && x>=slit);
                if (!on) return;
                float h = MachineCycle.PressThickness(x,nip,.08f,after.localScale.y,.30f);
                if (x<slit)
                {
                    float length = Mathf.Lerp(.60f,.85f,Ph(x,-.9f,-.4f));
                    float start = Mathf.Max(-2.2f,x-length/2), end = Mathf.Min(slit,x+length/2);
                    patch.localPosition = new Vector3((start+end)/2,floor+h+.003f,0);
                    patch.localScale = new Vector3(end-start,.006f,1.30f);
                    patch.localRotation = Quaternion.identity;
                }
                else for (int i=0;i<2;i++)
                {
                    var strip = lanes[i];
                    var mark = i==0 ? patch : second;
                    float u = (x-slit)/1.1f;
                    float length = strip.localScale.x;
                    float start = Mathf.Max(0,u*length-.28f), end = Mathf.Min(length,u*length+.28f);
                    mark.localRotation = strip.localRotation;
                    mark.localScale = new Vector3(end-start,.006f,.39f);
                    mark.localPosition = strip.localPosition+strip.right*((start+end-length)/2)+strip.up*(h/2+.003f);
                }
            }
            void Gap(float gap)
            {
                float h = Mathf.Lerp(.026f,.068f,gap), y = floor+.35f+h;
                spin.T.localPosition = spin.BasePos = new Vector3(nip,y,0);
                contactWeb.localScale = new Vector3(.30f,h,1.4f);
                contactWeb.localPosition = new Vector3(-.45f,floor+h/2,0);
                after.localScale = new Vector3(1.60f,h,1.4f);
                after.localPosition = new Vector3(.50f,floor+h/2,0);
                for (int i=0;i<2;i++)
                {
                    float z = bearings[i].localPosition.z;
                    bearings[i].localPosition = new Vector3(nip,y,z);
                    float contact = y+BearingHalf;
                    rods[i].localPosition = new Vector3(nip,(contact+2.42f)/2,z);
                    rods[i].localScale = new Vector3(.154f,(2.42f-contact)/2,.154f);
                    float center = lanes[i].localPosition.z;
                    var from = new Vector3(slit,floor+h/2,center);
                    var to = new Vector3(2.40f,i==0 ? 2.00f-h/2 : 1.15f+h/2,center);
                    Span(lanes[i],from,to,h);
                    var edge = Vector3.back*((lanes[i].localScale.z+.022f)/2);
                    Span(edges[i],from+edge,to+edge,FoilLook.Line);
                }
                burr.localPosition = new Vector3(slit,floor+h/2,0);
                burr.localRotation = lanes[0].localRotation;
                Feed(progress);
            }
            Gap(.5f);
            Pass(n,Feed);
            Hook(n,v =>
            {
                Gap(v.Gap);
                foreach (var r in knives) n.SetPartColor(r,Color.Lerp(Steel,new Color(.55f,.35f,.20f),v.Wear));
                burr.gameObject.SetActive(v.Wear>.60f || v.ShowDefect && v.RiskId=="burr");
            });
        }

        static void Span(Transform strip, Vector3 from, Vector3 to, float h)
        {
            var d = to-from;
            strip.localPosition = (from+to)/2;
            strip.localScale = new Vector3(d.magnitude,h,strip.localScale.z);
            strip.localRotation = Quaternion.LookRotation(d.normalized,Vector3.up)*Quaternion.Euler(0,-90,0);
        }
    }
}
