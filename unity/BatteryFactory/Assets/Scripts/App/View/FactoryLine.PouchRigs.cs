// 파우치 조립 틀. 길이, 위치, 색은 화면용 값이다. 앞은 -z, 뒤판은 +z다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        static Transform Named(Transform part, string name)
        {
            part.name = name;
            return part;
        }

        static Transform Carrier(EquipmentNode n, string name, Vector3 pos)
        {
            var root = new GameObject(name).transform;
            root.SetParent(n.transform,false);
            root.localPosition = pos;
            return root;
        }

        void PouchCase(EquipmentNode n, string key, float left, float right, float depth = 1.12f)
        {
            const float deck = .54f, top = 2.48f;
            if (WorkModels.Find(LinePrefix+key+"_white") != null)
            {
                ElectrodeCase(n,key,left,right,deck,top,depth);
                return;
            }

            // 폭이 다른 외함. 모델이 없을 때도 뒤 기둥과 조작반 팔을 같은 위치에 둔다.
            var b = new FrameBoxes(n);
            float x = (left+right)/2, w = right-left, y = (deck+top)/2;
            b.Add(x,deck/2,0,w,deck,depth*2);
            b.Add(x,top-.05f,depth-.19f,w,.1f,.38f);
            b.Finish(key+"_white",Enamel);
            b.Add(x,y,depth-.04f,w,top-deck,.08f);
            b.Finish(key+"_panel",Backplate);
            foreach (float u in new[] {left+.105f,right-.105f})
                b.Add(u,y,depth-.19f,.18f,top-deck,.26f);
            b.Add(right-.185f,.62f,-depth+.34f,.085f,.2f,.11f);
            b.Finish(key+"_steel",Alloy);
            b.Add(left+.025f,1,0,.018f,.92f,2*depth-.26f);
            b.Finish(key+"_glass",ClearPane);
            b.Close();

            var tower = new Vector3(left+.105f,top,depth-.19f);
            Round(n,tower+Vector3.up*.07f,.085f,.14f,Gunmetal).name = LinePrefix+"tower_black";
            Round(n,tower+Vector3.up*.18f,.16f,.1f,Green).name = LinePrefix+"tower_green";
            Round(n,tower+Vector3.up*.28f,.16f,.1f,Amber).name = LinePrefix+"tower_gold";
            Round(n,tower+Vector3.up*.38f,.16f,.1f,Red).name = LinePrefix+"tower_red";
            LineBox(n,right-.185f,.69f,-depth+.239f,.085f,.09f,.31f,Steel).name = LinePrefix+"console_steel";
            LineBox(n,right-.15f,.69f,-depth+.085f,.36f,.30f,.1f,Gunmetal).name = LinePrefix+"console_black";
            LineBox(n,right-.15f,.69f,-depth+.03f,.29f,.18f,.014f,Blue).name = LinePrefix+"console_blue";
            OpenBench(n,left,right,deck,top,depth);
        }

        // 받침과 네 안내 기둥, 위판. 실린더가 들어갈 뒤쪽까지 위판을 잇는다.
        static void DieFrame(FrameBoxes b, float x, float halfWidth, float front, float rear, float top)
        {
            foreach (float u in new[] {x-halfWidth,x+halfWidth})
                foreach (float z in new[] {front,rear})
                {
                    b.Add(u,(top+.54f)/2,z,.054f,top-.54f,.054f);
                    b.Add(u,.65f,z,.11f,.22f,.11f);
                    b.Add(u,top-.09f,z,.094f,.18f,.094f);
                }
            b.Add(x,top,(front+rear)/2,halfWidth*2+.12f,.092f,rear-front+.12f);
        }

        static void ScrapBin(FrameBoxes b, float x, float z, float width, float depth)
        {
            for (int s=-1;s<=1;s+=2)
            {
                b.Add(x+s*(width-.035f)/2,.655f,z,.035f,.23f,depth);
                b.Add(x,.655f,z+s*(depth-.035f)/2,width,.23f,.035f);
            }
        }

        // 자투리를 미리 만들어 등록한다. 양끝은 양극과 음극 순으로 둘씩 떨어진다.
        ScrapPool PouchScraps(EquipmentNode n, bool twoEnds)
        {
            var pool = ScrapPool.For(n);
            for (int i=0;i<ScrapPool.MaxPieces;i++)
            {
                var foil = twoEnds && i%2==1 ? AnodeFoil : CathodeFoil;
                pool.Spawn(Vector3.zero,Vector3.one*FoilLook.Line,foil,Vector3.zero,Vector3.zero);
                n.Register(pool.transform.GetChild(i).GetComponent<Renderer>(),foil);
            }
            pool.Advance(ScrapPool.Life);
            return pool;
        }

        // 막대의 아래 끝을 머리에 고정하고, 위 끝은 가장 낮은 위치에서도 안내 블록 안에 둔다.
        Transform Piston(EquipmentNode n, Transform head, string key, Vector3 bottom, float length,
            float guideY, float guideHeight, float diameter = .09f)
        {
            var rod = Round(n,bottom+Vector3.up*(length/2),diameter,length,Alloy);
            rod.name = key+"Rod";
            rod.SetParent(head,true);
            var guide = Round(n,new Vector3(bottom.x,guideY,bottom.z),diameter*2.35f,guideHeight,Dark);
            guide.name = key+"Guide";
            return guide;
        }

        // 가로 레일을 따라가는 안내 블록과 진공 그리퍼. 막대는 판에서 블록 중심까지 이어진다.
        System.Action<float,float> VacuumHead(EquipmentNode n, string key, float x, float y,
            float railY, float z, out Transform pad)
        {
            var slide = Named(LineBox(n,x,railY,(z+.9f)/2,.18f,.135f,.99f-z,Dark),key+"Guide");
            var rod = Named(Round(n,new Vector3(x,y,z),.067f,1,Alloy),key+"Rod");
            var head = Carrier(n,key,new Vector3(x,y,z));
            pad = head;
            var plate = LineMesh(n,"ppick_steel",Steel,head.localPosition);
            if (plate==null) plate = LineBox(n,x,y+.056f,z,.29f,.075f,.35f,Steel);
            plate.name = key+"Plate";
            plate.SetParent(head,true);
            var cups = LineMesh(n,"ppick_black",Gunmetal,head.localPosition);
            if (cups==null) cups = LineBox(n,x,y+.015f,z,.24f,.032f,.31f,Gunmetal);
            cups.SetParent(head,true);
            void Place(float u,float h)
            {
                head.localPosition = new Vector3(u,h,z);
                slide.localPosition = new Vector3(u,railY,(z+.9f)/2);
                rod.localPosition = new Vector3(u,(h+.07f+railY)/2,z);
                rod.localScale = new Vector3(.067f,(railY-h-.07f)/2,.067f);
            }
            Place(x,y);
            return Place;
        }

        // 대표 구성. 가열 롤의 앞뒤 베어링과 모터, 칼 안내 축, 쌓는 자리의 안내 핀.
        void LaminationFrame(EquipmentNode n, bool folding)
        {
            var b = new FrameBoxes(n);
            foreach (float y in new[] {.9f,1.4f})
            {
                b.Add(-1.47f,y,.83f,.33f,.33f,.46f);
                b.Add(-1.47f,y,-.64f,.20f,.17f,.11f);
            }
            b.Add(-1.47f,1.02f,-.64f,.082f,.96f,.075f);
            b.Add(-1.08f,1.03f,0,.16f,.16f,1.04f);
            b.Add(-1.08f,.76f,0,.11f,.46f,.84f);
            b.Add(-1.08f,1.98f,.56f,.18f,.105f,1.02f);
            b.Add(0,.665f,0,1.26f,.25f,1.01f);
            if (folding)
            {
                foreach (float z in new[] {-.62f,.62f})
                {
                    b.Add(.04f,1.22f,z,.079f,1.36f,.099f);
                    b.Add(.04f,1.79f,z,.25f,.23f,.14f);
                }
            }
            else
            {
                b.Add(-.39f,2.17f,.95f,1.51f,.165f,.22f);
                for (int x=-1;x<=1;x+=2)
                    for (int z=-1;z<=1;z+=2) b.Add(x*.56f,1.06f,z*.49f,.047f,.55f,.047f);
            }
            b.Finish("plamiFrame",Steel);
            b.Add(-1.47f,1.14f,.88f,.23f,.99f,.23f);
            for (int i=0;i<5;i++) b.Add(-1.47f,1.58f+i*.041f,.88f,.29f,.018f,.26f);
            if (!folding) b.Add(-.39f,2.17f,.837f,1.48f,.049f,.021f);
            b.Finish("plamiDrive",Gunmetal);
            b.Close();
        }

        Renderer Lamination(EquipmentNode n, bool folding, System.Func<float> top, out Transform unit)
        {
            var a = Anim(n);
            LaminationFrame(n,folding);
            var layers = new FrameBoxes(n);
            // 네 겹 띠의 검은 코팅과 흰 분리막을 롤 틈까지 보낸다.
            for (int i=0;i<4;i++)
            {
                float y = 1.12f+i*.02f;
                if (i%2==0) layers.Add(-1.535f,y,0,.91f,.02f,1.03f);
                else LineBox(n,-1.535f,y,0,.91f,.02f,.91f,FoilLook.Dry(i==1));
            }
            layers.Finish("plamiWeb",Color.white).name = "laminationWeb";
            layers.Close();
            // 금속 롤의 앞쪽 가열 띠만 온도 색으로 칠한다.
            foreach (float y in new[] {.9f,1.4f})
                SpinRoll(n,Drum(n,-1.47f,y,0,.42f,1.23f,Alloy),y<1 ? 200 : -200,"lami",.70f);
            var hot = LineMesh(n,"pheat_iron",HeatColor(.5f));
            if (hot==null)
            {
                hot = Drum(n,-1.47f,.9f,-.607f,.43f,.04f,HeatColor(.5f));
                Drum(n,-1.47f,1.4f,-.607f,.43f,.04f,HeatColor(.5f)).SetParent(hot,true);
            }
            hot.name = "heatBand";
            unit = LineBox(n,-1.47f,1.195f,0,.46f,.015f,.88f,Color.white);
            var knife = Named(LineBox(n,-1.08f,1.69f,0,.057f,.28f,1.09f,Alloy),"knife");
            Piston(n,knife,"knife",new Vector3(-1.08f,1.82f,.16f),.69f,2.03f,.28f);
            a.AddCycle(knife,"lami",Vector3.down,.42f,LamiPeriod,"lami");
            var piece = LineBox(n,-.81f,1.15f,0,.5f,.05f,.99f,Color.white);
            var coat = LineBox(n,-.81f,1.18f,0,.4f,.02f,.91f,FoilLook.Dry(true));
            a.AddCycle(null,"lami",Vector3.zero,0,LamiPeriod,"lami",0,(ph,idx) =>
            {
                float feed = MachineCycle.Segment01("lami","롤 통과",ph);
                float cut = MachineCycle.Deform01("lami",ph);
                float go = Ph(ph,.8f,1);
                float len = cut>0 ? .5f : .5f*Mathf.Max(.05f,feed);
                var c = new Vector3(-1.08f+len/2+.06f*cut+.77f*go,1.15f+.3f*Mathf.Sin(Mathf.PI*go),0);
                piece.localPosition = c;
                piece.localScale = new Vector3(len,.05f,.99f);
                coat.localPosition = c+Vector3.up*.03f;
                coat.localScale = new Vector3(len*.8f,.02f,.91f);
            });
            if (folding)
            {
                // 대표 구성. 긴 분리막과 양끝 베어링 사이로 도는 접기 축.
                LineBox(n,-.31f,.798f,0,1.92f,.016f,1.02f,Color.white);
                var shaft = SpinRoll(n,Drum(n,.04f,1.79f,0,.155f,1.41f,Dark),-180,"fold");
                LineBox(n,.04f,1.79f,0,.61f,.035f,.92f,Color.white).SetParent(shaft.T,true);
                LineBox(n,.26f,1.79f,-.47f,.083f,.071f,.055f,Steel).SetParent(shaft.T,true);
            }
            else
            {
                var pick = VacuumHead(n,"stackPick",-.72f,1.64f,2.17f,0,out var pad);
                var picked = LineBox(n,-.72f,1.627f,0,.49f,.026f,.86f,FoilLook.Dry(true));
                picked.SetParent(pad,true);
                picked.gameObject.SetActive(false);
                a.AddCycle(pad,"stack",Vector3.down,.7f,StackPeriod,"stack",0,(ph,idx) =>
                {
                    float u = MachineCycle.Segment01("stack","옮김",ph)-MachineCycle.Segment01("stack","복귀",ph);
                    float down = Mathf.Sin(Mathf.PI*MachineCycle.Segment01("stack","집기",ph));
                    picked.gameObject.SetActive(ph>=.125f && ph<.70f);
                    pick(-.72f*(1-u),1.64f-.45f*down-(1.614f-top())*MachineCycle.Tool01("stack",ph));
                });
            }
            return hot.GetComponent<Renderer>();
        }

        // 대표 구성. 분리막 롤, 장력 롤과 가로 이송대, 양쪽 진공 그리퍼, 옆 열 프레스.
        Renderer Zigzag(EquipmentNode n, System.Func<float> top, out System.Action update)
        {
            var a = Anim(n);
            var b = new FrameBoxes(n);
            b.Add(0,.665f,0,1.23f,.25f,1.08f);
            b.Add(-.65f,2.28f,.74f,.18f,.18f,.65f);
            b.Add(-.21f,2.15f,.74f,.115f,.115f,.65f);
            b.Add(0,1.72f,.89f,1.24f,.12f,.35f);
            b.Add(0,1.96f,.96f,1.82f,.13f,.20f);
            b.Add(1.43f,.665f,0,.84f,.25f,1.11f);
            DieFrame(b,1.43f,.406f,-.52f,.54f,2.09f);
            b.Finish("pzFrame",Steel);
            b.Add(0,1.72f,.714f,1.22f,.04f,.022f);
            b.Add(0,1.96f,.85f,1.8f,.046f,.027f);
            b.Add(1.43f,.775f,0,.82f,.03f,1.05f);
            b.Finish("pzRail",Gunmetal);
            b.Close();
            SpinRoll(n,Drum(n,-.65f,2.28f,.065f,.46f,.94f,Color.white),180,"fold");
            SpinRoll(n,Drum(n,-.21f,2.15f,.065f,.16f,.94f,Alloy),-360,"fold");
            var carriage = Named(LineBox(n,-.33f,1.72f,.60f,.33f,.15f,.29f,Dark),"foldSlide");
            for (int s=-1;s<=1;s+=2)
            {
                var roller = Drum(n,-.33f+s*.0825f,1.72f,.065f,.15f,.84f,Steel);
                roller.SetParent(carriage,true);
                Drum(n,-.33f+s*.0825f,1.72f,-.37f,.078f,.035f,Gunmetal).SetParent(carriage,true);
            }
            a.Add(carriage,MotionKind.Stroke,Vector3.right,.66f,.8f,"fold");
            var feed = Named(LineBox(n,0,0,0,1,.015f,.80f,Color.white),"supplyWeb");
            var web = Named(LineBox(n,0,0,0,1,.015f,.80f,Color.white),"foldWeb");
            var tail = Named(LineBox(n,0,0,0,1,.015f,.80f,Color.white),"foldTail");
            // 같은 접선의 양끝을 롤 둘레에 두고, 접기 롤 사이에서 전극 윗면까지 잇는다.
            void Ribbon(Transform strip,Vector2 start,Vector2 end)
            {
                Vector2 delta = end-start;
                strip.localScale = new Vector3(delta.magnitude,.015f,.80f);
                strip.localPosition = (Vector3)((start+end)/2)+Vector3.forward*.065f;
                strip.localRotation = Quaternion.Euler(0,0,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            }
            var supply = new Vector2(-.65f,2.28f);
            var tension = new Vector2(-.21f,2.15f);
            Vector2 axis = tension-supply;
            float ratio = (.23f-.08f)/axis.magnitude;
            Vector2 normal = axis.normalized*ratio+Vector2.Perpendicular(axis.normalized)*Mathf.Sqrt(1-ratio*ratio);
            Ribbon(feed,supply+normal*.23f,tension+normal*.08f);
            void Route()
            {
                float x = carriage.localPosition.x;
                // 장력 롤과 분리막이 닿는 쪽 접기 롤의 공통 접선을 구한다.
                const float radius = .0825f;
                float side = x<tension.x+.08f ? 1 : -1;
                var center = new Vector2(x+side*radius,1.72f);
                var delta = center-tension;
                float k = (.08f+side*radius)/delta.magnitude;
                var dir = delta.normalized;
                var radial = k*dir+Vector2.Perpendicular(dir)*Mathf.Sqrt(1-k*k);
                // 접선과 세로 띠의 교점. 롤을 지나면서도 양쪽 띠 끝이 떨어지지 않는다.
                var bend = new Vector2(x,center.y-side*radius*radial.y/(1+radial.x));
                Ribbon(web,tension+radial*.08f,bend);
                Ribbon(tail,bend,new Vector2(x,top()));
            }
            a.AddCycle(null,"stack",Vector3.zero,0,.8f,"fold",0,(ph,idx) => Route());
            for (int s=-1;s<=1;s+=2)
            {
                int side = s;
                var pick = VacuumHead(n,s<0 ? "leftPick" : "rightPick",s*.60f,1.45f,1.96f,-.455f,out var pad);
                var sheet = LineBox(n,s*.60f,1.44f,-.19f,.49f,.02f,.84f,FoilLook.Dry(s<0));
                sheet.SetParent(pad,true);
                sheet.gameObject.SetActive(false);
                a.AddCycle(pad,"stack",Vector3.down,.6f,.8f,"stack",0,(ph,idx) =>
                {
                    float f = Mathf.Repeat(ph+(side<0 ? 0 : .5f),1);
                    float reach = Mathf.Sin(Mathf.PI*f);
                    sheet.gameObject.SetActive(f<.5f);
                    pick(side*(.77f-.45f*reach),Mathf.Lerp(1.48f,top()+.02f,Mathf.Pow(reach,6)));
                });
            }
            var press = Named(LineBox(n,1.43f,1.63f,0,.735f,.08f,.90f,Alloy),"pressPlate");
            var face = Named(LineBox(n,1.43f,1.57f,0,.727f,.04f,.895f,HeatColor(.5f)),"hotPress");
            face.SetParent(press,true);
            Piston(n,press,"press",new Vector3(1.43f,1.66f,.18f),.98f,2.13f,.53f,.13f);
            var stroke = a.Add(press,MotionKind.Stroke,Vector3.down,.40f,1,"press");
            update = () =>
            {
                stroke.Amount = 1.55f-top();
                Route();
            };
            return face.GetComponent<Renderer>();
        }
    }
}
