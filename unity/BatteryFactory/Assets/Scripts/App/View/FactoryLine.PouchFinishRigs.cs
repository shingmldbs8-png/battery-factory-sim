// 파우치 조립과 활성화. 길이, 위치, 속도와 색은 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        // 대표 구성. 전해액 용기와 펌프, 주액량 눈금.
        void Supply(EquipmentNode n)
        {
            if (LineMesh(n,"psupply_iron",Steel)!=null)
            {
                LineMesh(n,"psupply_black",Gunmetal);
                LineMesh(n,"psupply_steel",Alloy);
                return;
            }
            Round(n,new Vector3(.55f,1.36f,.39f),.52f,1.2f,Steel).name = LinePrefix+"psupply_iron";
            Round(n,new Vector3(.55f,2.07f,.39f),.28f,.24f,Gunmetal).name = LinePrefix+"psupply_black";
            var b = new FrameBoxes(n);
            b.Add(.55f,2.23f,.39f,.068f,.22f,.068f);
            b.Add(.55f,2.325f,.105f,.068f,.068f,.64f);
            b.Add(.175f,2.325f,ToolZ,.75f,.068f,.068f);
            for (int i=0;i<8;i++) b.Add(.46f,.85f+i*.10f,-.09f,.058f,.016f,.02f);
            b.Finish("psupply_steel",Alloy);
            b.Close();
        }

        // 대표 구성. 왼쪽 보관실 가운데 선반 옆은 셀이 지나가도록 열어 둔다.
        void StorageChamber(EquipmentNode n)
        {
            var b = new FrameBoxes(n);
            foreach (float x in new[] {-1.19f,.42f})
            {
                b.Add(x,1.42f,-.78f,.092f,1.76f,.078f);
                b.Add(x,2.25f,0,.092f,.10f,1.58f);
            }
            b.Add(-.385f,2.17f,-.75f,1.63f,.25f,.14f);
            b.Add(-.385f,2.28f,0,1.70f,.08f,1.56f);
            b.Add(1.04f,1.695f,.09f,1.19f,.072f,1.10f);
            foreach (float x in new[] {.48f,1.60f})
                b.Add(x,1.105f,-.448f,.05f,1.14f,.05f);
            var door = b.Finish("pstoreDoor_white",Enamel);
            n.AddCover(door);
            n.KeepDoor(door);

            b.Add(-.38f,1.31f,-.78f,1.54f,1.53f,.018f);
            b.Add(1.05f,1.10f,-.449f,1.15f,1.12f,.016f);
            foreach (float x in new[] {.48f,1.60f})
            {
                b.Add(x,.72f,.09f,.016f,.36f,1.08f);
                b.Add(x,1.48f,.09f,.016f,.44f,1.08f);
            }
            b.Add(1.05f,1.10f,.62f,1.15f,1.12f,.016f);
            n.KeepDoor(b.Finish("pstoreDoor_glass",ClearPane));

            // 천장 가열기와 앞의 바람 구멍, 손잡이, 받침과 자투리 통.
            b.Add(-.38f,2.14f,.06f,1.48f,.20f,1.48f);
            for (int i=0;i<4;i++) b.Add(-.39f,2.12f+i*.04f,-.827f,1.25f,.02f,.023f);
            b.Add(.415f,1.39f,-.83f,.125f,.72f,.08f);
            b.Add(-.38f,.30f,-.966f,1.55f,.135f,.036f);
            b.Add(.84f,.653f,.10f,.56f,.226f,.84f);
            ScrapBin(b,1.37f,.11f,.49f,.87f);
            b.Finish("pstoreFrame",Gunmetal);
            b.Add(1.18f,1.96f,.54f,.81f,.14f,.77f);
            foreach (float x in new[] {.98f,1.12f,1.38f})
                b.Add(x,1.95f,.29f,.12f,.10f,.44f);
            b.Add(1.04f,1.715f,.73f,1.17f,.08f,.36f);
            b.Add(.64f,.79f,.72f,.16f,.50f,.23f);
            b.Add(.64f,.99f,.63f,.08f,.08f,.33f);
            b.Finish("pstoreRail",Steel);
            b.Close();
        }

        // 바늘, 재실링 바와 칼은 가로 위치가 다른 실린더에 하나씩 단다.
        void GasTools(EquipmentNode n, EquipmentAnimator a, out Transform pocket, out Transform hole,
            out Transform seam)
        {
            var needle = Named(Round(n,new Vector3(1.38f,1.29f,.20f),.049f,.12f,Alloy),"needle");
            var jaw = Named(LineBox(n,.98f,1.33f,.10f,.104f,.10f,.74f,HeatColor(.5f)),"resealBar");
            var blade = Named(LineBox(n,1.12f,1.435f,.10f,.036f,.23f,.76f,Alloy),"trimKnife");
            void Mount(Transform tip,string key,float x,float y,float z,float width,float depth)
            {
                LineBox(n,x,y,z,width,.09f,depth,Backplate).SetParent(tip,true);
                Piston(n,tip,key,new Vector3(x,y+.034f,z),2.44f-y,1.97f,.46f,.053f);
            }
            Mount(needle,"pierce",1.38f,1.39f,.2f,.13f,.13f);
            Mount(jaw,"reseal",.98f,1.42f,.10f,.116f,.73f);
            Mount(blade,"trim",1.12f,1.59f,.10f,.091f,.75f);
            a.AddCycle(needle,"degassing",Vector3.down,.38f,DegasPeriod,"degas");
            a.AddCycle(jaw,"degassing",Vector3.down,.42f,DegasPeriod,"reseal",1);
            a.AddCycle(blade,"trimming",Vector3.down,.55f,TrimPeriod,"trim");
            pocket = Named(LineBox(n,1.33f,.845f,.10f,.41f,.16f,.70f,PouchColor),"gasPocket");
            hole = Named(Round(n,new Vector3(1.38f,.93f,.20f),.081f,.012f,Gunmetal),"gasHole");
            seam = Named(LineBox(n,.98f,.861f,.10f,.078f,.012f,.69f,Color.white),"gasSeam");
        }

        // 대표 구성. 세로로 꽂힌 셀의 누름판과 스프링 접촉 핀, 뒤판의 배선 통로.
        void ContactRack(EquipmentNode n)
        {
            if (LineMesh(n,"ppins_steel",Alloy)!=null)
            {
                LineMesh(n,"ppins_black",Gunmetal);
                LineMesh(n,"ppins_iron",Steel);
                return;
            }
            var pins = new FrameBoxes(n);
            var frame = new FrameBoxes(n);
            var plate = new FrameBoxes(n);
            for (int c=0;c<3;c++)
            {
                float x = (c-1)*.6f;
                frame.Add(x,1.33f,.48f,.24f,2.25f,.39f);
                for (int r=0;r<3;r++)
                {
                    float y = .25f+r*.75f;
                    plate.Add(x,y+.21f,-.36f,.42f,.41f,.10f);
                    frame.Add(x,y+.60f,-.09f,.42f,.10f,.94f);
                    foreach (float s in new[] {-.11f,.11f})
                    {
                        pins.Add(x+s,y+.49f,-.50f,.045f,.16f,.045f);
                        frame.Add(x+s,y+.53f,-.50f,.08f,.06f,.08f);
                        plate.Add(x+s*1.9f,y+.19f,-.46f,.042f,.37f,.29f);
                    }
                }
            }
            pins.Finish("ppins_steel",Alloy);
            frame.Finish("ppins_black",Gunmetal);
            plate.Finish("ppins_iron",Steel);
            pins.Close();
            frame.Close();
            plate.Close();
        }
    }
}
