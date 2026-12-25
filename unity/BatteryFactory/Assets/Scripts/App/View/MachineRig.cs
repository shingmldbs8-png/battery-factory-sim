// 무대의 고정 부품은 원래 크기로 놓는다. 움직이는 축만 두 끝을 기준으로 길이를 맞춘다.
// 대체 도형과 장착부 치수는 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        sealed class MachineRig
        {
            public readonly Transform Root;
            static readonly Color Ink = new Color(.10f, .11f, .12f);
            static readonly Color Enamel = new Color(.86f, .87f, .88f);

            public MachineRig(Transform parent, string name)
            {
                Root = Child(parent, name);
            }

            public static Transform Child(Transform parent, string name)
            {
                var t = new GameObject(name).transform;
                t.SetParent(parent, false);
                return t;
            }

            public void Show(bool active)
            {
                if (Root.gameObject.activeSelf != active) Root.gameObject.SetActive(active);
            }

            // 같은 원점의 색별 메시를 묶어 회전과 이송을 한 번에 적용한다.
            static void Part(Transform parent, string finish, Vector3 center, Vector3 size, bool round = false)
            {
                Color color = SteelBright;
                float smooth = .72f, metal = .86f;
                switch (finish)
                {
                    case "panel": color = new Color(.35f, .39f, .44f); smooth = .5f; break;
                    case "iron": color = new Color(.46f, .51f, .56f); smooth = .5f; break;
                    case "black": color = Ink; smooth = .5f; metal = 0f; break;
                    case "white": color = Enamel; smooth = .4f; metal = 0f; break;
                    case "blue": color = ToolBlue; metal = 0f; break;
                    case "gold": color = Gold; metal = 0f; break;
                }
                string name = parent.name + "_" + finish;
                var p = Model(parent, name, metal > 0f ? StageSteel : StagePaint, color, smooth, metal,
                    round ? PrimitiveType.Cylinder : PrimitiveType.Cube, center, size);
                if (size == Vector3.zero && p.R.transform != p.T) p.Hide();
            }

            public Transform Mount(string name, Vector3 pos, float angle = 0f)
            {
                var t = Child(Root, "cyf_" + name);
                t.localPosition = pos;
                t.localRotation = Quaternion.Euler(0, 0, angle);
                // 모델이 없을 때도 주요 부품은 같은 피벗과 접촉면을 쓴다.
                void Unit(string finish, float x, float y, float z, float w, float h, float d, bool round = false) =>
                    Part(t, finish, new Vector3(x, y, z), new Vector3(w, h, d), round);
                void Detail(string finish) => Part(t, finish, Vector3.zero, Vector3.zero);
                // 단위 모델과 대체 상자 모두 부모에서 한 번만 위치와 크기를 정한다.
                void Slide(Color color, Vector3 center, Vector3 size) =>
                    Block(t, "cyl_slide", color, Vector3.zero, Vector3.one).Put(center, size);
                void Shaft(string finish, float z, float radius, float length) =>
                    Unit(finish, 0, 0, z, radius*2f, radius*2f, length, true);
                switch (name)
                {
                    case "wind":
                    case "bead":
                        bool wind = name == "wind";
                        float floor = wind ? -.07f : -.236f, back = wind ? .96f : 1.75f;
                        Unit("panel", 0, floor+1.61f, back+.06f, 6.5f, 3.22f, .12f);
                        Unit("white", 0, floor-.18f, back-1.25f, 6.6f, .36f, 2.8f);
                        Unit("steel", 0, floor+3.16f, back-.06f, 5f, .1f, .12f);
                        if (wind)
                        {
                            Unit("black", 1.15f, .14f, -.92f, .28f, .42f, .38f);
                            Unit("iron", 1.15f, 1.2f, .89f, .32f, .32f, .17f, true);
                        }
                        else
                        {
                            Unit("iron", 0, -.118f, 1.056f, 6.4f, .236f, 1.04f);
                            Unit("black", 0, 2.03f, .81f, .35f, .22f, 1.9f);
                            Slide(ShaftSteel, new Vector3(1.35f, .57f, .04f), new Vector3(.27f, 1.62f, .32f));
                            Slide(Ink, new Vector3(0, -.15f, 0), new Vector3(.46f, .21f, .46f));
                        }
                        Detail("blue");
                        break;
                    case "guide":
                        Shaft("steel", 0, .055f, 1.43f);
                        Shaft("iron", .836f, .027f, .26f);
                        Shaft("black", -.732f, .026f, .04f);
                        break;
                    case "flange": Shaft("iron", .856f, .322f, .21f); break;
                    case "hub":
                        Shaft("steel", .01f, .09f, 1.53f);
                        Shaft("black", -.773f, .048f, .042f);
                        Unit("gold", .06f, 0, -.76f, .044f, .012f, .01f);
                        break;
                    case "tray": Unit("iron", 0, 0, .095f, 1.48f, .045f, 1.73f); Detail("steel"); break;
                    case "arm":
                        Unit("iron", 0, -.50f, 0, .068f, 1.02f, .078f);
                        Unit("black", 0, -.91f, 0, .25f, .15f, .18f);
                        Detail("steel");
                        break;
                    case "chuck": Shaft("steel", 0, .05f, .18f); Shaft("iron", -.09f, .025f, .02f); break;
                    case "knife":
                        Unit("steel", 0, .045f, 0, .024f, .09f, 1.44f);
                        Unit("black", 0, .136f, .02f, .112f, .112f, 1.54f);
                        break;
                    case "drive":
                        Unit("black", 0, .035f, .09f, .18f, .082f, 1.74f);
                        Unit("steel", 0, .23f, -.54f, .14f, .38f, .14f);
                        Unit("iron", 0, .23f, .48f, .14f, .38f, .14f);
                        break;
                    case "tape": Shaft("gold", 0, .12f, .126f); Shaft("steel", .436f, .048f, 1.05f); Detail("black"); break;
                    case "press":
                        Shaft("steel", 0, .05f, .145f);
                        Shaft("iron", .419f, .025f, 1.015f);
                        Unit("black", 0, 0, .91f, .14f, .14f, .105f);
                        break;
                    case "rail":
                        Unit("steel", 0, .204f, 0, 6.32f, .05f, .04f);
                        Unit("black", 0, .084f, 0, .064f, .28f, .077f);
                        break;
                    case "table": Shaft("iron", 0, .25f, .077f); Shaft("steel", .038f, .187f, .024f); Detail("black"); break;
                    case "slide":
                        Unit("iron", 1.48f, 0, .189f, 1.76f, .63f, .134f);
                        Unit("steel", 1.39f, 0, .081f, 1.57f, .48f, .097f);
                        Unit("black", 1.99f, 0, -.086f, .58f, .34f, .35f);
                        Detail("blue");
                        break;
                    case "fork":
                        Unit("black", .294f, 0, 0, .20f, .51f, .24f);
                        Unit("iron", .143f, .18f, 0, .43f, .07f, .16f);
                        Unit("steel", .143f, -.18f, 0, .43f, .07f, .16f);
                        Slide(SteelBright, Vector3.zero, new Vector3(.065f, .47f, .065f));
                        break;
                    case "post":
                        Unit("black", -.145f, .605f, 0, .135f, 1.67f, .125f);
                        Unit("iron", -.08f, .647f, 0, .255f, .075f, .129f);
                        Unit("steel", -.08f, 1.407f, 0, .255f, .075f, .129f);
                        break;
                    case "support": Shaft("steel", 0, .069f, .68f); Shaft("iron", 0, .035f, .84f); Detail("black"); break;
                }
                return t;
            }

            public P Rod() => Round(Root, "cyl_pin", SteelBright, .84f, 1f, 1f);

            public static void Connect(P rod, Vector3 a, Vector3 b, float diameter)
            {
                var delta = b-a;
                rod.Put((a+b)*.5f, new Vector3(diameter, diameter, delta.magnitude));
                if (rod.On) rod.T.localRotation = Quaternion.FromToRotation(Vector3.forward, delta);
            }
        }
    }
}
