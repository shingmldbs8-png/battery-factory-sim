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
                    case "red": color = new Color(1f,.08f,.03f); metal = 0f; break;
                    case "blue": color = ToolBlue; metal = 0f; break;
                    case "copper": color = Copper; break;
                    case "gold": color = Gold; metal = 0f; break;
                }
                string name = parent.name + "_" + finish;
                if (name == "cyf_elback_steel") smooth = .91f;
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
                    // 전극 설비. 위치와 크기는 화면용 값이다.
                    case "pzbase":
                        Unit("panel",0,1.67f,3.31f,10.5f,5.1f,.12f);
                        Unit("iron",0,-.92f,-.25f,10.56f,.14f,7.08f);
                        Unit("white",0,-1.29f,-.22f,10.48f,.66f,6.94f);
                        Detail("black"); Detail("steel");
                        if (WorkModels.Find("cyf_pzbase_steel")==null)
                            for (int i=-1;i<=1;i+=2)
                            {
                                Slide(HousingPaint,new Vector3(i*5.19f,1.67f,0),new Vector3(.128f,5.1f,6.74f));
                                Slide(ShaftSteel,new Vector3(i*2.94f,1.67f,3.15f),new Vector3(.164f,5.1f,.21f));
                                Slide(Enamel,new Vector3(i*2.57f,1.67f,3.106f),new Vector3(.39f,5,.31f));
                            }
                        break;
                    case "pzreel":
                        Shaft("steel",-.014f,.17f,.053f);
                        Shaft("black",-.04f,.065f,.034f);
                        Detail("iron");
                        Unit("white",.285f,0,-.006f,.082f,.014f,.008f); break;
                    case "pzfoot":
                        Unit("iron",0,.032f,0,.251f,.064f,.236f);
                        Unit("black",0,.113f,0,.168f,.133f,.168f);
                        Unit("steel",0,.179f,0,.182f,.034f,.182f); break;
                    case "pzhandle":
                        Unit("black",0,0,.106f,.082f,.479f,.082f);
                        Shaft("steel",0,.036f,.22f); break;
                    case "pzjoint":
                        Unit("black",0,0,0,.179f,.243f,.148f);
                        Unit("iron",0,0,-.085f,.208f,.154f,.041f);
                        Detail("steel"); break;
                    case "pzram":
                        Unit("black",0,0,0,.293f,.094f,.276f);
                        Unit("steel",0,.255f,0,.234f,.426f,.234f);
                        Unit("iron",0,-.054f,0,.174f,.043f,.174f);
                        Detail("blue");
                        if (WorkModels.Find("cyf_pzram_black")==null)
                            Slide(Ink,Vector3.up*.508f,new Vector3(.293f,.094f,.276f));
                        break;
                    case "pzslide":
                        Unit("black",0,0,0,.373f,.326f,.216f);
                        Unit("iron",0,.115f,-.087f,.387f,.065f,.084f);
                        Detail("steel"); Detail("blue"); break;
                    case "pzcap":
                        Unit("iron",0,0,0,.236f,.236f,.113f);
                        Shaft("steel",-.009f,.055f,.242f);
                        Shaft("black",-.13f,.026f,.022f); break;
                    case "pzmotor":
                        Unit("black",0,0,.185f,.32f,.326f,.38f);
                        Unit("steel",0,0,.012f,.349f,.35f,.054f);
                        Detail("iron"); break;
                    case "pzpad":
                        Unit("black",0,.069f,0,.26f,.067f,.303f);
                        Unit("steel",0,.115f,0,.164f,.056f,.164f);
                        Unit("iron",0,.024f,0,.22f,.048f,.25f); break;
                    case "pzlaser":
                        Unit("black",0,.292f,0,.224f,.261f,.216f);
                        Unit("iron",0,.413f,0,.29f,.066f,.24f);
                        Unit("steel",0,.082f,0,.125f,.164f,.125f);
                        Unit("blue",0,.002f,0,.044f,.015f,.044f); break;
                    case "pzpin":
                        Unit("black",0,.031f,0,.121f,.063f,.14f);
                        Unit("steel",0,.157f,0,.058f,.26f,.058f);
                        Detail("iron"); break;
                    case "pzsonic":
                        Unit("steel",0,.12f,0,.156f,.24f,.156f);
                        Unit("black",0,.379f,0,.254f,.302f,.254f);
                        Unit("iron",0,.53f,0,.274f,.029f,.274f);
                        Detail("blue"); break;
                    // 파우치 셀의 고정 부품. 화면용 값
                    case "pzlock":
                        Unit("iron",0,-.04f,0,.18f,.128f,.084f);
                        Unit("black",0,.028f,.028f,.184f,.026f,.142f);
                        Detail("steel"); break;
                    case "pzlight":
                        Unit("black",0,.03f,0,.41f,.074f,.41f);
                        Unit("iron",0,.09f,0,.32f,.11f,.06f);
                        Unit("white",0,-.006f,0,.43f,.033f,.43f); break;
                    case "pzgland":
                        Unit("steel",0,0,0,.25f,.06f,.25f);
                        Unit("black",0,0,0,.135f,.13f,.135f); break;
                    case "pzhood":
                        Unit("iron",0,.11f,0,.34f,.20f,.34f);
                        Unit("black",0,.006f,0,.30f,.018f,.30f); break;
                    case "pzfan":
                        Unit("black",0,.0f,.044f,.582f,.582f,.128f);
                        Shaft("iron",-.052f,.066f,.058f);
                        Shaft("steel",-.036f,.25f,.026f); break;
                    case "pztank":
                        Unit("steel",0,.62f,0,.58f,1.24f,.58f);
                        Unit("iron",0,1.28f,0,.19f,.19f,.19f);
                        Unit("black",0,.62f,-.301f,.183f,1.085f,.06f);
                        Unit("white",-.048f,.62f,-.334f,.032f,.92f,.009f); break;
                    case "pzprobe":
                        Unit("black",0,0,.021f,.21f,.085f,.058f);
                        Unit("steel",0,0,-.055f,.17f,.038f,.116f);
                        Unit("iron",0,0,-.055f,.18f,.05f,.042f); break;
                    case "rsgate":
                        Detail("steel"); Detail("black"); Detail("iron");
                        if (WorkModels.Find("cyf_rsgate_steel")==null)
                        {
                            for (int side=-1;side<=1;side+=2)
                            {
                                float z = side*1.06f;
                                Slide(Ink,new Vector3(0,.065f,z),new Vector3(.94f,.13f,.34f));
                                Slide(ShaftSteel,new Vector3(0,.23f,z),new Vector3(.39f,.24f,.21f));
                                Slide(SteelBright,new Vector3(0,2.2f,z),new Vector3(.85f,.19f,.31f));
                                for (int j=-1;j<=1;j+=2)
                                {
                                    float x = .294f*j;
                                    Slide(ShaftSteel,new Vector3(x,.516f,z),new Vector3(.17f,.866f,.19f));
                                    Slide(ShaftSteel,new Vector3(x,1.81f,z),new Vector3(.17f,.91f,.19f));
                                    if (side>0) Slide(ShaftSteel,new Vector3(x,1.15f,z),new Vector3(.17f,.54f,.19f));
                                }
                                Slide(ShaftSteel,new Vector3(.294f*side,2.22f,0),new Vector3(.17f,.14f,2.22f));
                                Cyl(t,Steel,.59f,.8f).Put(new Vector3(0,2.52f,z),new Vector3(.33f,.23f,.33f));
                                Slide(Ink,new Vector3(0,2.73f,z),new Vector3(.40f,.08f,.40f));
                            }
                            Slide(Ink,new Vector3(-.43f,.64f,1.28f),new Vector3(1.16f,.41f,.32f));
                            Slide(ShaftSteel,new Vector3(.29f,2.648f,-1.06f),new Vector3(.61f,.06f,.06f));
                            Slide(ShaftSteel,new Vector3(.576f,2.648f,-1.145f),new Vector3(.07f,.07f,.18f));
                        }
                        break;
                    case "rsjournal":
                    case "rsaxle":
                        Shaft("iron",1.10f,name=="rsjournal" ? .066f : .113f,.68f);
                        Shaft("steel",1.29f,name=="rsjournal" ? .091f : .165f,.058f);
                        Detail("black"); break;
                    case "rsknife":
                        Unit("black",0,0,1.219f,.39f,.40f,.433f);
                        Shaft("steel",.99f,.199f,.067f);
                        Shaft("iron",.938f,.13f,.083f); break;
                    case "mixstand":
                        Unit("white",0,1.59f,1.56f,1.34f,3.18f,.46f);
                        Unit("iron",0,3.02f,.63f,1.32f,.38f,2.14f);
                        Unit("black",0,3.33f,.94f,.75f,.35f,.85f);
                        Unit("steel",0,2.79f,0,.82f,.22f,.75f);
                        Detail("blue");
                        if (WorkModels.Find("cyf_mixstand_white") == null)
                            for (int side=-1; side<=1; side+=2)
                                Slide(ShaftSteel,new Vector3(.48f*side,1.45f,1.27f),new Vector3(.12f,2.86f,.16f));
                        break;
                    case "mixlift":
                        Unit("iron",0,-.11f,.69f,1.32f,.14f,1.18f);
                        Unit("black",0,0,1.21f,1.21f,.45f,.16f);
                        Detail("steel"); break;
                    case "mixlid":
                        Shaft("steel",0,1.12f,.10f); Detail("black"); Detail("iron"); break;
                    case "mixsmallrim":
                        Detail("steel");
                        if (WorkModels.Find("cyf_mixsmallrim_steel")==null)
                            for (int i=0;i<24;i++)
                            {
                                var q = Quaternion.Euler(0,0,i*15);
                                var edge = Block(t,"cyl_slide",ShaftSteel,Vector3.zero,Vector3.one);
                                edge.Put(q*Vector3.up*.484f,new Vector3(.13f,.032f,.043f));
                                edge.T.localRotation=q;
                            }
                        break;
                    case "mixrim":
                        Detail("steel"); Detail("iron");
                        if (WorkModels.Find("cyf_mixrim_steel")==null)
                            for (int i=0;i<32;i++)
                            {
                                var q = Quaternion.Euler(0,0,i*11.25f);
                                var rim = Block(t,"cyl_slide",ShaftSteel,Vector3.zero,Vector3.one);
                                rim.Put(q*Vector3.up*1.071f,new Vector3(.217f,.084f,.07f));
                                rim.T.localRotation=q;
                            }
                        break;
                    case "mixblade":
                        Unit("steel",0,-.21f,0,.09f,.46f,.09f);
                        Detail("iron");
                        if (WorkModels.Find("cyf_mixblade_steel")==null)
                        {
                            for (int i=0;i<2;i++)
                                Slide(SteelBright,new Vector3(0,-.39f-i*.91f,0),new Vector3(.68f,.07f,.08f));
                            for (int side=-1;side<=1;side+=2)
                            {
                                var from = new Vector3(side*.31f,-.39f,0);
                                for (int i=1;i<=12;i++)
                                {
                                    float a = i*Mathf.PI/12;
                                    var to = new Vector3(side*.31f*Mathf.Cos(a),-.39f-i*.91f/12,side*.31f*Mathf.Sin(a));
                                    var strip = Box(t,SteelBright,.6f,.8f);
                                    strip.Put((from+to)*.5f,new Vector3(.075f,.06f,(to-from).magnitude+.018f));
                                    strip.T.localRotation = Quaternion.FromToRotation(Vector3.forward,to-from);
                                    from = to;
                                }
                            }
                        }
                        break;
                    case "mixdisc":
                        Unit("steel",0,-.63f,0,.07f,1.28f,.07f);
                        Detail("iron");
                        if (WorkModels.Find("cyf_mixdisc_iron")==null)
                        {
                            Cyl(t,ShaftSteel,.58f,.84f).Put(Vector3.down*1.23f,new Vector3(.43f,.016f,.43f));
                            for (int i=0;i<18;i++)
                            {
                                var q = Quaternion.Euler(0,i*20,0);
                                var tooth = Box(t,ShaftSteel,.59f,.8f);
                                tooth.Put(q*new Vector3(0,-1.23f,.221f),new Vector3(.044f,.05f,.055f));
                                tooth.T.localRotation=q;
                            }
                        }
                        break;
                    case "mixdial":
                        Shaft("iron",0,.17f,.10f); Shaft("white",-.056f,.15f,.02f);
                        Detail("black"); Detail("steel"); break;
                    case "mixcart":
                        Unit("black",0,.066f,0,1.04f,.132f,1.04f);
                        Unit("steel",0,.15f,0,1.06f,.07f,1.06f);
                        Detail("iron"); break;
                    case "mixvalve":
                        Unit("iron",1.32f,-.18f,0,.21f,.20f,.20f);
                        Unit("black",1.32f,-.025f,0,.13f,.16f,.13f);
                        Detail("steel"); Detail("blue"); break;
                    case "elback":
                    case "eltension":
                    case "eldraw":
                    case "elsupport":
                        float radius = name == "elback" ? .34f : name == "eldraw" ? .15f : name == "eltension" ? .09f : .08f;
                        Shaft("steel",0,radius,1.53f);
                        Shaft("iron",1.09f,.065f,.70f);
                        Shaft("black",-.793f,.034f,.067f);
                        break;
                    case "eldie":
                        Unit("steel",-.072f,.048f,0,.144f,.096f,1.32f);
                        Unit("iron",-.185f,.25f,0,.31f,.33f,1.32f);
                        Unit("black",-.417f,.47f,.246f,.36f,.24f,1.94f);
                        if (WorkModels.Find("cyf_eldie_steel") == null)
                            Slide(SteelBright,new Vector3(-.49f,.68f,.36f),new Vector3(.10f,.21f,.10f));
                        break;
                    case "elrail":
                        Unit("black",0,.79f,1.34f,.82f,1.24f,.18f);
                        Unit("steel",0,.79f,1.213f,.24f,1.19f,.079f);
                        Unit("iron",0,1.34f,1.14f,.40f,.12f,.22f);
                        break;
                    case "eldose":
                        Unit("iron",0,-.043f,.39f,.51f,.086f,1.09f);
                        Unit("black",0,-.23f,.24f,.27f,.32f,.62f);
                        Unit("steel",.22f,-.27f,0,.39f,.105f,.105f);
                        Detail("blue");
                        if (WorkModels.Find("cyf_eldose_steel") == null)
                            Slide(SteelBright,new Vector3(0,.492f,0),new Vector3(.42f,.05f,.42f));
                        break;
                    case "eloven":
                        Unit("panel",0,0,.96f,2.1f,1.95f,.245f);
                        Unit("white",0,.913f,0,2.18f,.207f,1.77f);
                        Unit("iron",0,-.869f,0,2.12f,.76f,1.77f);
                        Detail("black"); Detail("steel");
                        if (WorkModels.Find("cyf_eloven_white") == null)
                        {
                            for (int i = -1; i <= 1; i++)
                            {
                                Slide(ShaftSteel,new Vector3(.70f*i,.705f,0),new Vector3(.48f,.26f,1.5f));
                                Slide(ShaftSteel,new Vector3(.70f*i,-.38f,0),new Vector3(.48f,.31f,1.5f));
                                Slide(SteelBright,new Vector3(.70f*i,1.12f,.24f),new Vector3(.25f,.26f,.25f));
                            }
                            Slide(ShaftSteel,new Vector3(0,1.32f,.24f),new Vector3(1.82f,.18f,.18f));
                        }
                        break;
                    case "elgauge":
                        Unit("iron",0,1.047f,1,.214f,2.10f,.21f);
                        Unit("steel",0,2.02f,.085f,.142f,.115f,1.92f);
                        Unit("black",0,.62f,.085f,.142f,.115f,1.92f);
                        break;
                    case "elprobe":
                        Unit("black",0,0,0,.23f,.161f,.212f);
                        Unit("iron",0,-.126f,0,.127f,.13f,.135f);
                        Unit("steel",0,-.19f,0,.114f,.08f,.114f);
                        Detail("blue"); break;
                    case "elpanel":
                        Unit("white",0,0,0,.57f,.71f,.158f);
                        Unit("iron",0,0,.28f,.088f,.12f,.74f);
                        Unit("black",0,.069f,-.083f,.499f,.482f,.042f);
                        Unit("blue",0,.069f,-.109f,.4f,.31f,.013f);
                        Detail("panel"); Detail("red"); break;
                    case "ram":
                        Unit("iron", 0,.21f,.76f,.31f,.19f,1.36f);
                        Unit("black", 0,.046f,0,.31f,.092f,.31f);
                        Unit("steel", 0,.24f,0,.23f,.41f,.23f);
                        Detail("blue"); break;
                    case "socket":
                        Unit("black", 0,.147f,0,.216f,.096f,.198f);
                        Unit("steel", 0,.06f,0,.135f,.12f,.135f); break;
                    case "pressbed":
                        Unit("black", 0,-.205f,.04f,2.63f,.36f,1.48f);
                        Unit("iron", 0,2.49f,.07f,2.37f,.139f,.44f);
                        Detail("steel");
                        if (WorkModels.Find("cyf_pressbed_steel") == null)
                            for (int i = -1; i <= 1; i += 2)
                                for (int j = -1; j <= 1; j += 2)
                                    Slide(SteelBright, new Vector3(i*1.04f,1.20f,.05f+j*.56f),new Vector3(.128f,2.8f,.128f));
                        break;
                    case "platen":
                        Unit("iron", 0,.06f,.106f,2.29f,.12f,.406f);
                        Detail("steel"); Detail("black"); break;
                    case "shoe":
                        Unit("black", .049f,0,0,.098f,.407f,.163f);
                        Unit("iron", .196f,0,0,.206f,.279f,.219f);
                        Detail("steel"); break;
                    case "bus":
                        Unit("black", 0,.105f,.76f,.31f,.19f,1.36f);
                        Unit("steel", 0,.18f,0,.25f,.18f,.25f);
                        Unit("copper", 0,.06f,0,.17f,.12f,.17f); break;
                    case "oven":
                        Unit("panel", 0,1,1.24f,2.15f,2.4f,.29f);
                        Unit("white", 0,2.19f,.23f,2.48f,.185f,1.84f);
                        Unit("steel", 0,-.049f,.12f,2.04f,.078f,1.37f);
                        Detail("black"); Detail("iron");
                        if (WorkModels.Find("cyf_oven_white") == null)
                            for (int i = -1; i <= 1; i += 2)
                                Slide(Enamel,new Vector3(i*1.12f,1.03f,.24f),new Vector3(.21f,2.4f,1.8f));
                        break;
                    case "door":
                        Unit("white", 1.09f,0,0,2.18f,2.18f,.17f);
                        Unit("iron", 1.09f,0,0,1.22f,1.22f,.25f,true);
                        Detail("black"); Detail("steel"); break;
                    case "heater":
                        Unit("black", 0,0,.014f,.432f,1.42f,.098f);
                        Unit("red", 0,0,-.071f,.284f,1.16f,.024f);
                        Detail("steel"); break;
                    case "pump":
                        Unit("black", 0,0,.98f,.25f,.459f,.92f);
                        Unit("iron", 0,0,.508f,.24f,.38f,.068f);
                        Unit("steel", 0,0,.409f,.19f,.476f,.19f);
                        Detail("blue"); break;
                    case "manifold":
                        Unit("iron", 0,0,0,2.92f,.131f,.186f);
                        Detail("steel"); Detail("black"); break;
                    case "hood":
                        Unit("iron", 0,0,-.55f,3.09f,.062f,.075f);
                        Unit("black", 0,-1.809f,-.55f,3.07f,.035f,.067f);
                        Detail("steel"); break;
                    case "stand":
                        Unit("black", 0,-.083f,0,.91f,.079f,.145f);
                        Unit("iron", 0,-.185f,0,.27f,.27f,.132f);
                        Unit("steel", 0,-.332f,0,.36f,.102f,.206f); break;
                    case "supply":
                        Shaft("blue",0,.343f,.685f); Shaft("steel",0,.086f,.811f);
                        Shaft("iron",-.35f,.159f,.039f); Detail("black"); break;
                    case "shear":
                        Unit("black", 0,0,0,.139f,.183f,.815f);
                        Unit("steel", .088f,0,0,.054f,.028f,.742f); Detail("iron"); break;
                    case "tower":
                        Unit("iron", 0,1.602f,0,.18f,3.974f,.194f);
                        Unit("steel", 0,-.332f,0,.326f,.107f,.357f); Detail("black"); break;
                    case "header":
                        Unit("panel", 0,0,0,6.49f,1.30f,.118f);
                        Detail("iron"); Detail("steel"); break;
                    case "gate":
                        Unit("black", 0,-.197f,0,1.58f,.371f,.81f);
                        Unit("white", -.62f,.77f,0,.245f,1.70f,.71f);
                        Unit("iron", .62f,.77f,0,.245f,1.70f,.71f);
                        Detail("steel"); break;
                    case "station":
                        Unit("panel", 0, 1.21f, 1.49f, 6.5f, 3.22f, .12f);
                        Unit("white", 0, -.68f, -.36f, 6.5f, .5f, 3.7f);
                        Unit("iron", 0, -.44f, -.36f, 6.64f, .11f, 3.8f);
                        Unit("steel", 0, 2.76f, 1.37f, 5f, .1f, .12f);
                        Detail("blue"); Detail("black"); break;
                    case "bridge":
                        Unit("iron", 0, 0, .4f, 4.16f, .22f, .12f);
                        Unit("steel", 0, 0, .314f, 3.64f, .16f, .056f);
                        Detail("black");
                        if (WorkModels.Find("cyf_bridge_iron") == null)
                            for (int i = -1; i <= 1; i += 2)
                                Slide(ShaftSteel, new Vector3(i*2.01f,-.85f,.41f), new Vector3(.13f,1.86f,.14f));
                        break;
                    case "truck":
                        Unit("black", 0, 0, .25f, .265f, .25f, .12f);
                        Unit("iron", 0, 0, .091f, .193f, .123f, .38f);
                        Unit("steel", 0, .157f, 0, .14f, .23f, .14f);
                        Detail("blue"); break;
                    case "feed":
                        Unit("iron", 0, .269f, -.477f, 2.64f, .119f, .572f);
                        Unit("black", 0, .269f, .603f, 2.64f, .119f, .572f);
                        Detail("steel");
                        if (WorkModels.Find("cyf_feed_steel") == null)
                            for (int i = -1; i <= 1; i += 2)
                            {
                                Slide(Ink, new Vector3(i*1.64f,.092f,.18f), new Vector3(.11f,.11f,2.51f));
                                Slide(ShaftSteel, new Vector3(0,-.09f,i*.54f+.08f), new Vector3(2f,.61f,.29f));
                            }
                        break;
                    case "trap":
                        Unit("black", 0, -.21f, -.965f, 2.86f, .37f, .353f);
                        Unit("iron", 0, -.21f, .115f, 2.86f, .37f, .353f);
                        Detail("steel"); break;
                    case "horn":
                        Unit("steel", 0, .062f, .015f, .055f, .124f, .147f);
                        Unit("iron", 0, .262f, .015f, .14f, .31f, .15f);
                        Unit("black", 0, .45f, 0, .194f, .099f, .191f); break;
                    case "anvil":
                        Unit("steel", 0, -.047f, 0, .244f, .094f, .254f);
                        Unit("black", 0, -.406f, 0, .195f, .63f, .219f);
                        Unit("iron", 0, -.68f, 0, .32f, .10f, .32f); break;
                    case "applicator":
                        Shaft("steel", 0, .105f, .245f); Shaft("iron", .03f, .035f, .39f); Detail("black"); break;
                    case "reel":
                        Shaft("gold", 0, .151f, .247f); Shaft("steel", .024f, .065f, .358f); Detail("black"); break;
                    case "bracket":
                        Unit("black", 0, .182f, .173f, .116f, .45f, .075f);
                        Unit("iron", .14f, .361f, .065f, .42f, .108f, .27f); Detail("steel"); break;
                    case "optic":
                        Unit("steel", 0, .085f, 0, .10f, .17f, .10f);
                        Unit("black", 0, .248f, 0, .188f, .18f, .19f);
                        Unit("iron", 0, .33f, 0, .216f, .056f, .215f); Detail("blue"); break;
                    case "camera":
                        Unit("black", 0, 0, .251f, .335f, .306f, .231f);
                        Shaft("steel", .131f, .15f, .045f); Shaft("iron", .072f, .102f, .14f);
                        Shaft("red", .044f, .15f, .045f); Shaft("blue", 0, .06f, .08f); Detail("white"); break;
                    case "mast":
                        Unit("iron", 0, .615f, 0, .152f, 2.01f, .193f);
                        Unit("steel", 0, -.335f, 0, .31f, .11f, .36f); Detail("black"); break;
                    case "rest":
                        Shaft("steel", 0, .069f, 1.09f); Shaft("iron", 0, .033f, 1.263f); Detail("black"); break;
                    case "bearing":
                        Unit("black", 0, 0, .12f, .153f, .102f, .38f);
                        Unit("steel", 0, 0, .307f, .185f, .15f, .068f); break;
                    case "beam":
                        Unit("iron", 0, 0, 0, 3.41f, .151f, .217f);
                        Unit("steel", 0, 0, -.117f, 3.34f, .09f, .026f); Detail("black"); break;
                    case "jaw":
                        Unit("black", 0, -.343f, 0, .069f, .64f, .143f);
                        Unit("iron", 0, -.018f, -.025f, .115f, .176f, .239f);
                        Unit("steel", 0, -.57f, 0, .079f, .20f, .17f); break;
                    case "deck":
                        Unit("iron", 0, -.201f, 0, 4.84f, .39f, 1.1f);
                        Unit("black", 0, -.033f, 0, 4.71f, .068f, 1.04f); Detail("steel"); break;
                    case "riser":
                        Unit("iron", -.634f, -.704f, .91f, .56f, .63f, 1.05f);
                        Unit("black", .634f, -.704f, .91f, .56f, .63f, 1.05f); Detail("steel"); break;
                    case "yoke":
                        Unit("iron", 0, 0, .826f, .35f, .124f, 1.21f);
                        Unit("black", 0, 0, .249f, .65f, .11f, .239f);
                        Unit("steel", 0, .146f, .235f, .24f, .19f, .134f); break;
                    case "clamp":
                        Unit("black", 0, .036f, 0, .082f, .072f, .079f);
                        Unit("steel", 0, .091f, 0, .062f, .059f, .062f); break;
                    case "lensrail":
                        Unit("iron", 0, 0, -.13f, .154f, .048f, .37f);
                        Unit("steel", 0, -.029f, -.171f, .117f, .016f, .285f); break;
                    case "clampbar":
                        Unit("black", 0, 0, 0, .35f, .046f, .18f); Detail("steel"); break;
                    case "dieguide":
                        Unit("iron", 0, 0, 0, .114f, .052f, .41f); Detail("steel"); break;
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

            public static void Vertical(P rod, Vector3 joint, float mountY, float diameter) =>
                Connect(rod, joint, new Vector3(joint.x, mountY, joint.z), diameter);

            public static void Connect(P rod, Vector3 a, Vector3 b, float diameter)
            {
                var delta = b-a;
                rod.Put((a+b)*.5f, new Vector3(diameter, diameter, delta.magnitude));
                if (rod.On) rod.T.localRotation = Quaternion.FromToRotation(Vector3.forward, delta);
            }
        }
    }
}
