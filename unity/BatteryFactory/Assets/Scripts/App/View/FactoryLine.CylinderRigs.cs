// 원통형 라인의 공용 부품. 치수와 간격은 라인에서 구별하기 위한 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class FactoryLine
    {
        const string LinePrefix = "cyf_line_";
        const float ToolZ = -.18f;
        static readonly Color Enamel = new Color(.86f, .87f, .88f);
        static readonly Color Alloy = new Color(.78f, .80f, .83f);
        static readonly Color Gunmetal = new Color(.10f, .11f, .12f);
        static readonly Color Backplate = new Color(.32f, .36f, .41f);
        static readonly Color Window = new Color(.79f, .88f, .93f, .105f);
        static readonly Color Amber = new Color(1f, .74f, .11f);

        Transform LineBox(EquipmentNode n, float x, float y, float z, float w, float h, float d, Color color)
            => Part(n, PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(w, h, d), color);

        Transform Drum(EquipmentNode n, float x, float y, float z, float dia, float depth, Color color)
            => Part(n, PrimitiveType.Cylinder, new Vector3(x, y, z), new Vector3(dia, depth/2, dia),
                color, new Vector3(90, 0, 0));

        Transform Product(EquipmentNode n, float x, float y, float z, float dia, float h, Color color)
        {
            var cell = Round(n, new Vector3(x, y, z), dia, h, color);
            cell.name = LinePrefix + "cell";
            return cell;
        }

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
                LineMesh(n, "tower_green", Green, tower);
                LineMesh(n, "tower_gold", Amber, tower);
                LineMesh(n, "tower_red", Red, tower);
            }
            else
            {
                Round(n, tower+Vector3.up*.07f, .08f, .14f, Gunmetal);
                Round(n, tower+Vector3.up*.18f, .16f, .1f, Green).name = LinePrefix+"tower_green";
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
            n.BeginTools(-side+.05f,side-.05f,deck,roof-.10f,front,-front-.12f);
        }

        // 끝에서 뒤쪽 안내 축까지 한 몸으로 이동한다. 축은 뒤판에 고정한다.
        Transform LineHead(EquipmentNode n, float x, float y, float travel, string tag, float period = 1f)
        {
            var at = new Vector3(x, 0, 0);
            if (LineMesh(n, "guide_black", Gunmetal, at) != null)
                LineMesh(n, "guide_steel", Alloy, at);
            else LineBox(n, x, 1.56f, .646f, .20f, 1.52f, .30f, Steel);
            var root = new GameObject(LinePrefix+tag).transform;
            root.SetParent(n.transform, false);
            root.localPosition = new Vector3(x, y, ToolZ);
            void Join(Transform t) => t.SetParent(root, true);
            if (WorkModels.Find(LinePrefix+"head_black") != null)
            {
                Join(LineMesh(n, "head_black", Gunmetal, root.localPosition));
                Join(LineMesh(n, "head_iron", Steel, root.localPosition));
                Join(LineMesh(n, "head_blue", Blue, root.localPosition));
                Join(LineMesh(n, "head_steel", Alloy, root.localPosition));
            }
            else
            {
                Join(LineBox(n, x, y+.21f, .175f, .19f, .126f, .82f, Steel));
                Join(LineBox(n, x, y+.20f, ToolZ, .24f, .18f, .22f, Gunmetal));
                Join(Round(n, new Vector3(x, y+.062f, ToolZ), .13f, .125f, Alloy));
            }
            if (travel > 0f) Anim(n).Add(root, MotionKind.Stroke, Vector3.down, travel, period, tag);
            return root;
        }

        // 대표 구성. 닫힌 설비에도 문과 별개인 선반을 둔다.
        Transform Shelf(EquipmentNode n, float y, float width)
            => LineBox(n, 0, y-.035f, 0, width, .07f, 1.40f, Steel);
    }
}
