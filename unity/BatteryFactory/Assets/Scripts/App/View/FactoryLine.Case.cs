// 설비의 겉틀. 외함, 뒤판, 유리, 신호등과 조작반만 만든다. 속은 창의 장면을 비추거나(LineMirror) 쉬는 모습(LineSnapshot)으로 채운다.
// 치수와 간격은 모두 라인에서 구별하기 위한 화면용 값이다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        const string LinePrefix = "cyf_line_";
        static readonly Color Enamel = new Color(.86f, .87f, .88f);
        static readonly Color Alloy = new Color(.78f, .80f, .83f);
        static readonly Color Gunmetal = new Color(.10f, .11f, .12f);
        static readonly Color Backplate = new Color(.32f, .36f, .41f);
        static readonly Color Window = new Color(.79f, .88f, .93f, .105f);
        static readonly Color Amber = new Color(1f, .74f, .11f);
        static readonly Color ClearPane = new Color(.74f,.79f,.82f,.03f);

        Transform LineBox(EquipmentNode n, float x, float y, float z, float w, float h, float d, Color color)
            => Part(n, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(w, h, d), color);

        Transform Drum(EquipmentNode n, float x, float y, float z, float dia, float depth, Color color)
            => Part(n, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(dia, depth/2, dia),
                color, new Vector3(90, 0, 0));

        static Transform Named(Transform part, string name)
        {
            part.name = name;
            return part;
        }

        // 초록 신호등만 천천히 깜빡인다.
        void Beacon(EquipmentNode n, Transform lamp) =>
            Anim(n).AddBlink(lamp, Color.Lerp(Green, Dark, .72f), Green);

        /// <summary>세워 둔 원통 (가운데 위치, 지름, 높이).</summary>
        Transform Round(EquipmentNode n, Vector3 pos, float dia, float height, Color c) =>
            Part(n, PrimitiveType.Cylinder, pos, new Vector3(dia, height * 0.5f, dia), c);

        static void Glaze(Renderer r)
        {
            r.sharedMaterial = WorkpieceView.Glass;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 합친 메시의 중심과 크기를 바꾸지 않는다. 색마다 한 번만 등록한다.
        static Transform LineMesh(EquipmentNode n, string key, Color color, Vector3 pos = default)
        {
            string name = LinePrefix + key;
            var mesh = WorkModels.Find(name);
            if (mesh == null) return null;
            var obj = new GameObject(name);
            obj.transform.SetParent(n.transform, false);
            obj.transform.localPosition = pos;
            obj.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = obj.AddComponent<MeshRenderer>();
            r.sharedMaterial = WorkpieceView.Solid;
            if (color.a < 1f) Glaze(r);
            n.Register(r, color);
            return obj.transform;
        }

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

        void LineCabinet(EquipmentNode n, string kind = "open", float width = 2.08f,
            float deck = .76f, float roof = 2.42f, float depth = 1.8f)
        {
            float front = -depth/2, side = width/2-.055f;
            bool closed = kind == "dry" || kind == "age" || kind == "charge";
            string key = kind + "_";
            if (LineMesh(n, key+"white", Enamel) != null)
            {
                LineMesh(n, key+"iron", Steel);
                LineMesh(n, key+"black", Gunmetal);
                LineMesh(n, key+"steel", Alloy);
                LineMesh(n, key+"panel", Backplate);
                LineMesh(n, key+"glass", Window);
                if (closed) n.AddCover(LineMesh(n, key+"cover", Enamel));
            }
            else
            {
                float mid = (deck+roof)/2, height = roof-deck;
                LineBox(n, 0, deck/2, 0, width, deck, depth, Enamel).name = LinePrefix+key+"white";
                LineBox(n, 0, mid, -front-.06f, width, height, .12f, Backplate);
                for (int s = -1; s <= 1; s += 2)
                {
                    LineBox(n, s*side, mid, front+.05f, .10f, height, .10f, Alloy);
                    LineBox(n, s*side, roof-.05f, 0, .10f, .10f, depth, Alloy);
                }
                var pane = closed ? LineBox(n, 0, mid, front, width-.16f, height, .023f, Window)
                    : LineBox(n, -side, mid, 0, .023f, height, depth, Window);
                pane.name = LinePrefix+key+"glass";
                Glaze(pane.GetComponent<Renderer>());
                var top = LineBox(n, 0, roof-.05f, closed ? 0 : -front-.27f, width, .10f, closed ? depth : .54f, Enamel);
                if (closed) n.AddCover(top);
                Round(n, new Vector3(0, roof+.025f, -front-.26f), .36f, .05f, Dark);
            }

            var tower = new Vector3(-side, roof, -front-.41f);
            if (LineMesh(n, "tower_black", Gunmetal, tower) != null)
            {
                LineMesh(n, "tower_steel", Alloy, tower);
                Beacon(n, LineMesh(n, "tower_green", Green, tower));
                LineMesh(n, "tower_gold", Amber, tower);
                LineMesh(n, "tower_red", Red, tower);
            }
            else
            {
                Round(n, tower+Vector3.up*.07f, .08f, .14f, Gunmetal);
                Beacon(n, Named(Round(n, tower+Vector3.up*.18f, .16f, .1f, Green), LinePrefix+"tower_green"));
                Round(n, tower+Vector3.up*.28f, .16f, .1f, Amber).name = LinePrefix+"tower_gold";
                Round(n, tower+Vector3.up*.38f, .16f, .1f, Red).name = LinePrefix+"tower_red";
            }
            var arm = new Vector3(side+.035f, closed ? 1.52f : 1.12f, front-.235f);
            if (LineMesh(n, "console_black", Gunmetal, arm) != null)
            {
                LineMesh(n, "console_steel", Alloy, arm);
                LineMesh(n, "console_red", Red, arm);
                LineMesh(n, "console_blue", Blue, arm);
            }
            else
            {
                LineBox(n, side, arm.y, front-.08f, .08f, .09f, .31f, Steel);
                LineBox(n, arm.x, arm.y, arm.z, .36f, .30f, .10f, Gunmetal);
                LineBox(n, arm.x, arm.y, arm.z-.055f, .29f, .18f, .014f, Blue).name = LinePrefix+"console_blue";
            }
            // 화면용 값. 앞 기둥, 뒤판과 윗판 안쪽이다.
            n.SetInterior(-side+.05f,side-.05f,deck,roof-.10f,front,-front-.12f);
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
                Beacon(n,LineMesh(n,"tower_green",Green,tower));
                LineMesh(n,"tower_gold",Amber,tower);
                LineMesh(n,"tower_red",Red,tower);
            }
            else
            {
                Round(n,tower+Vector3.up*.07f,.085f,.14f,Gunmetal).name = LinePrefix+"tower_black";
                Beacon(n, Named(Round(n,tower+Vector3.up*.18f,.16f,.1f,Green), LinePrefix+"tower_green"));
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
        }

        // 화면용 값. 열린 앞쪽과 뒤 기둥 사이의 작업대.
        static void OpenBench(EquipmentNode n,float left,float right,float deck,float top,float depth) =>
            n.SetInterior(left+.21f,right-.21f,deck,top-.10f,-depth,depth-.09f);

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
            Beacon(n, Named(Round(n,tower+Vector3.up*.18f,.16f,.1f,Green), LinePrefix+"tower_green"));
            Round(n,tower+Vector3.up*.28f,.16f,.1f,Amber).name = LinePrefix+"tower_gold";
            Round(n,tower+Vector3.up*.38f,.16f,.1f,Red).name = LinePrefix+"tower_red";
            LineBox(n,right-.185f,.69f,-depth+.239f,.085f,.09f,.31f,Steel).name = LinePrefix+"console_steel";
            LineBox(n,right-.15f,.69f,-depth+.085f,.36f,.30f,.1f,Gunmetal).name = LinePrefix+"console_black";
            LineBox(n,right-.15f,.69f,-depth+.03f,.29f,.18f,.014f,Blue).name = LinePrefix+"console_blue";
            OpenBench(n,left,right,deck,top,depth);
        }

        // 대표 구성. 위와 앞에 창이 있는 진공 방의 뚜껑.
        void VacuumLid(EquipmentNode n)
        {
            var b = new FrameBoxes(n);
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
            n.AddCover(b.Finish("pvacLid_white",Enamel));
            b.Add(0,1.65f,0,1.59f,.017f,1.47f);
            foreach (float z in new[] {-.75f,.75f}) b.Add(0,1.27f,z,1.6f,.71f,.017f);
            b.Finish("pvacLid_glass",ClearPane);
            b.Close();
        }

        // 대표 구성. 왼쪽 보관실과 오른쪽 가스 제거 칸의 문과 창.
        void StorageDoors(EquipmentNode n)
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
            n.AddCover(b.Finish("pstoreDoor_white",Enamel));

            b.Add(-.38f,1.31f,-.78f,1.54f,1.53f,.018f);
            b.Add(1.05f,1.10f,-.449f,1.15f,1.12f,.016f);
            foreach (float x in new[] {.48f,1.60f})
            {
                b.Add(x,.72f,.09f,.016f,.36f,1.08f);
                b.Add(x,1.48f,.09f,.016f,.44f,1.08f);
            }
            b.Add(1.05f,1.10f,.62f,1.15f,1.12f,.016f);
            b.Finish("pstoreDoor_glass",ClearPane);
            b.Close();
        }
    }
}
