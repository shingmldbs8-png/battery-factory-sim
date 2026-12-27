// 전극 라인의 대표 구성. 치수, 간격, 색과 속도는 모두 화면용 값이다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        static readonly Color ClearPane = new Color(.74f,.79f,.82f,.03f);

        // 모델이 없는 경우에도 고정 부품은 같은 색끼리 한 메시로 묶는다.
        sealed class FrameBoxes
        {
            readonly EquipmentNode node;
            readonly List<CombineInstance> boxes = new List<CombineInstance>();
            readonly GameObject cube;

            public FrameBoxes(EquipmentNode n)
            {
                node = n;
                cube = Primitive(PrimitiveType.Cube);
                cube.SetActive(false);
            }

            public void Add(float x, float y, float z, float width, float height, float depth)
            {
                boxes.Add(new CombineInstance {
                    mesh = cube.GetComponent<MeshFilter>().sharedMesh,
                    transform = Matrix4x4.TRS(new Vector3(x,y,z),Quaternion.identity,new Vector3(width,height,depth))
                });
            }

            public Transform Finish(string key, Color color)
            {
                var mesh = new Mesh { name = key };
                mesh.CombineMeshes(boxes.ToArray());
                boxes.Clear();
                var go = new GameObject(LinePrefix+key);
                go.transform.SetParent(node.transform,false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<FoilLook>().Own(mesh);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = WorkpieceView.Solid;
                if (color.a < 1) Glaze(r);
                node.Register(r,color);
                return go.transform;
            }

            public void Close() => Kill(cube);
        }

        void ElectrodeCase(EquipmentNode n, string key, float left, float right, float deck, float top, float depth)
        {
            if (LineMesh(n,key+"_white",Enamel) != null)
            {
                LineMesh(n,key+"_iron",Steel);
                LineMesh(n,key+"_panel",Backplate);
                LineMesh(n,key+"_steel",Alloy);
                LineMesh(n,key+"_black",Gunmetal);
                LineMesh(n,key+"_glass",ClearPane);
            }
            else
            {
                var b = new FrameBoxes(n);
                float x = (left+right)/2, w = right-left, mid = (deck+top)/2, h = top-deck;
                b.Add(x,deck/2,0,w,deck,depth*2);
                foreach (float u in new[] { left+.105f,right-.105f })
                    b.Add(u,mid,depth-.18f,.21f,h,.30f);
                b.Finish(key+"_white",Enamel);
                b.Add(x,mid,depth-.04f,w,h,.08f);
                b.Finish(key+"_panel",Backplate);
                b.Add(left+.025f,(deck+1.5f)/2,0,.018f,1.5f-deck,depth*1.8f);
                b.Finish(key+"_glass",ClearPane);
                b.Add(x,top-.045f,depth-.125f,w,.09f,.25f);
                b.Add(right-.185f,(deck+.69f)/2,-depth+.34f,.083f,.77f-deck,.115f);
                b.Finish(key+"_iron",Steel);
                b.Close();
            }

            var tower = new Vector3(left+.105f,top,depth-.19f);
            var arm = new Vector3(right-.15f,.69f,-depth+.085f);
            if (LineMesh(n,"tower_black",Gunmetal,tower) != null)
            {
                LineMesh(n,"tower_steel",Alloy,tower);
                LineMesh(n,"tower_green",Green,tower);
                LineMesh(n,"tower_gold",Amber,tower);
                LineMesh(n,"tower_red",Red,tower);
            }
            else
            {
                Round(n,tower+Vector3.up*.07f,.085f,.14f,Gunmetal).name = LinePrefix+"tower_black";
                Round(n,tower+Vector3.up*.18f,.16f,.1f,Green).name = LinePrefix+"tower_green";
                Round(n,tower+Vector3.up*.28f,.16f,.1f,Amber).name = LinePrefix+"tower_gold";
                Round(n,tower+Vector3.up*.38f,.16f,.1f,Red).name = LinePrefix+"tower_red";
            }
            if (LineMesh(n,"console_black",Gunmetal,arm) != null)
            {
                LineMesh(n,"console_steel",Alloy,arm);
                LineMesh(n,"console_blue",Blue,arm);
                LineMesh(n,"console_red",Red,arm);
            }
            else
            {
                LineBox(n,arm.x-.035f,arm.y,arm.z+.154f,.085f,.09f,.31f,Steel);
                LineBox(n,arm.x,arm.y,arm.z,.36f,.30f,.10f,Gunmetal);
                LineBox(n,arm.x,arm.y,arm.z-.055f,.29f,.18f,.014f,Blue).name = LinePrefix+"console_blue";
            }
            OpenBench(n,left,right,deck,top,depth);
            if (key=="mc" || key=="cc" || key=="rc") ElectrodeTools(n,key);
        }

        // 화면용 값. 열린 앞쪽과 뒤 기둥 사이의 작업대.
        static void OpenBench(EquipmentNode n,float left,float right,float deck,float top,float depth) =>
            n.BeginTools(left+.21f,right-.21f,deck,top-.10f,-depth,depth-.09f);

        void ElectrodeTools(EquipmentNode n,string key)
        {
            string prefix = key+"_tool_";
            if (LineMesh(n,prefix+"iron",Steel) != null)
            {
                LineMesh(n,prefix+"white",Enamel);
                LineMesh(n,prefix+"black",Gunmetal);
                LineMesh(n,prefix+"steel",Alloy);
                LineMesh(n,prefix+"glass",ClearPane);
                LineMesh(n,prefix+"panel",Backplate);
            }
            else
            {
                var b = new FrameBoxes(n);
                if (key=="mc")
                {
                    b.Add(0,2.51f,.33f,.84f,.35f,1.55f);
                    b.Finish(prefix+"white",Enamel);
                }
                if (key=="cc")
                {
                    b.Add(.51f,1.26f,-.81f,3.66f,1.31f,.018f);
                    b.Finish(prefix+"glass",ClearPane);
                }
                void Bearing(float u,float y) => b.Add(u,y,.74f,.18f,.18f,.58f);
                if (key=="mc")
                {
                    b.Add(0,2.25f,0,.48f,.26f,.48f);
                    b.Add(.60f,2.50f,0,.29f,.56f,.29f);
                    b.Add(-.61f,2.26f,0,.11f,.69f,.11f);
                    b.Add(-.61f,2.61f,.51f,.11f,.11f,1.12f);
                    b.Add(0,2.54f,-.50f,.30f,.30f,.16f);
                    b.Add(.98f,.69f,0,.48f,.12f,.12f);
                    for (int s=-1;s<=1;s+=2)
                    {
                        b.Add(s*.37f,1.52f,.91f,.10f,2.24f,.15f);
                        b.Add(s*.37f,.47f,.38f,.20f,.14f,1.04f);
                    }
                }
                else if (key=="cc")
                {
                    Bearing(-3,.673f); Bearing(-2.41f,.903f); Bearing(-1.75f,.733f); Bearing(3.52f,.673f);
                    b.Add(-2.20f,1.555f,.10f,.09f,.112f,1.70f);
                    b.Add(-2.67f,1.50f,.72f,.38f,.60f,.48f);
                    b.Add(-2.35f,1.79f,.65f,.72f,.08f,.08f);
                    b.Add(-2.01f,1.63f,.57f,.08f,.38f,.32f);
                    foreach (float y in new[] { .717f,1.59f }) b.Add(2.72f,y,0,.125f,.1f,1.64f);
                    foreach (float z in new[] { -.788f,.788f }) b.Add(2.72f,.97f,z,.12f,1.34f,.1f);
                    for (int i=0;i<3;i++)
                    {
                        b.Add(-.71f+i*1.22f,2.12f,.28f,.5f,.19f,.58f);
                        b.Add(-.71f+i*1.22f,1.58f,.125f,.97f,.108f,1.47f);
                        b.Add(-.71f+i*1.22f,1.74f,.32f,.16f,.25f,.14f);
                        b.Add(-.71f+i*1.22f,1.99f,-.554f,.72f,.08f,.40f);
                    }
                    b.Add(.51f,2.14f,.60f,3.24f,.15f,.15f);
                }
                else
                {
                    Bearing(-2.2f,1.26f); Bearing(2.4f,.80f); Bearing(2.4f,2.30f);
                    foreach (float y in new[] { 1.37f,1.75f }) b.Add(1.3f,y,.89f,.35f,.34f,.32f);
                    foreach (float z in new[] { -.855f,.855f })
                    {
                        foreach (float u in new[] { -1.135f,-.065f }) b.Add(u,1.38f,z,.124f,2.12f,.144f);
                        b.Add(-.60f,2.42f,z,1.27f,.17f,.233f);
                        b.Add(-.60f,1.21f,z,.96f,.22f,.165f);
                        b.Add(-.60f,2.67f,z,.32f,.36f,.32f);
                    }
                    b.Add(1.86f,.53f,0,.40f,.38f,1.83f);
                }
                b.Finish(prefix+"iron",Steel);
                b.Close();
            }
        }

        // 축 끝의 나사와 구멍이 롤과 함께 돈다. 원통형 조립에서 쓰는 롤은 그대로 둔다.
        Motion SpinRoll(EquipmentNode n, Transform roll, float speed, string tag, float face = 0)
        {
            var end = roll.localPosition-Vector3.forward*(face>0 ? face : roll.localScale.y);
            var pivot = new GameObject("spindle").transform;
            pivot.SetParent(n.transform,false);
            pivot.localPosition = roll.localPosition;
            roll.SetParent(pivot,true);
            var hub = LineMesh(n,"ehub_iron",Steel,end);
            if (hub != null)
            {
                hub.SetParent(pivot,true);
                LineMesh(n,"ehub_black",Gunmetal,end).SetParent(pivot,true);
            }
            else
                Drum(n,end.x+.046f,end.y,end.z-.021f,.055f,.047f,Gunmetal).SetParent(pivot,true);
            return Anim(n).Add(pivot,MotionKind.Spin,Vector3.forward,speed,1,tag);
        }

        void CoaterFrame(EquipmentNode n)
        {
            ElectrodeCase(n,"cc",-CoaterHalf,CoaterHalf,.30f,2.32f,1.02f);
            var cover = LineMesh(n,"ehood_white",Enamel);
            if (cover == null)
            {
                var b = new FrameBoxes(n);
                for (int i=0;i<3;i++) b.Add(-.71f+1.22f*i,1.93f,.185f,1.20f,.19f,1.36f);
                for (int i=0;i<4;i++) b.Add(-1.32f+1.22f*i,1.22f,-.81f,.077f,1.54f,.10f);
                cover = b.Finish("ehood_white",Enamel);
                b.Close();
            }
            n.AddCover(cover);

            var lip = new Vector3(-1.75f,1.035f,0);
            var die = LineMesh(n,"edie_steel",Alloy,lip);
            if (die != null)
            {
                LineMesh(n,"edie_iron",Steel,lip).SetParent(die,true);
                LineMesh(n,"edie_black",Gunmetal,lip).SetParent(die,true);
            }
            else
            {
                die = LineBox(n,-1.9791f,1.166f,0,.48f,.061f,1.14f,Alloy);
                die.name = LinePrefix+"edie_steel";
                die.localRotation = Quaternion.Euler(0,0,-26);
                LineBox(n,-2.048f,1.358f,0,.364f,.19f,1.14f,Steel).SetParent(die,true);
                LineBox(n,-2.164f,1.45f,0,.16f,.18f,1.28f,Gunmetal).SetParent(die,true);
            }
            Anim(n).Add(die,MotionKind.Stroke,Vector3.forward,.02f,.4f,"die");
            foreach (float y in new[] { .81f,1.48f })
            {
                var sensor = LineBox(n,2.72f,y,-.60f,.245f,.20f,.24f,Gunmetal);
                LineBox(n,2.72f,y,-.725f,.116f,.047f,.014f,Green).SetParent(sensor,true);
                Anim(n).Add(sensor,MotionKind.Stroke,Vector3.forward,1.2f,1.2f,"gauge");
            }
        }
    }
}
