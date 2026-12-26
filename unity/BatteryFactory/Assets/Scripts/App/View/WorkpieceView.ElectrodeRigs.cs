// 코팅과 압착, 슬리팅 무대. 설비의 크기와 자리, 이동 거리는 모두 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // 대표 구성. 유압 통을 앞뒤 문틀 위에 두고 막대는 블록까지 잇는다. 치수는 화면용 값이다.
        readonly P[] rsRams = new P[2], rsSeats = new P[2];
        readonly Transform[] rsJournals = new Transform[3];
        Transform rsNeedle;

        void BuildPressRig(Transform g)
        {
            var rig = new MachineRig(g,"cyf_pressline");
            rig.Mount("station",new Vector3(0,.385f,0));
            rig.Mount("rsgate",Vector3.right*SlitLayout.NipX);
            rsNeedle = PressureDial(rig,new Vector3(SlitLayout.NipX+.576f,2.648f,-1.307f));
            rig.Mount("elpanel",new Vector3(2.39f,2.644f,.79f));
            for (int i=0;i<2;i++)
            {
                rsRams[i] = rig.Rod();
                rsRams[i].T.name = "hydraulic_rod";
                rsSeats[i] = rig.Rod();
                rig.Mount("rsknife",new Vector3(SlitLayout.BladeX,i==0 ? SlitLayout.KnifeUpY : SlitLayout.KnifeDownY,0));
            }
            for (int i=0;i<3;i++)
            {
                Vector2 axis = i==0 ? SlitLayout.Unwind : i==1 ? SlitLayout.RewindUp : SlitLayout.RewindDown;
                rig.Mount("rsaxle",axis);
                At(Model(rig.Root,"flange",StageSteel,ShaftSteel,.6f,1f,PrimitiveType.Cylinder,
                    new Vector3(0,0,-.03f),new Vector3(.35f,.35f,.06f)),axis.x,axis.y,1.15f);
                rsJournals[i] = rig.Mount("rsjournal",Vector3.zero);
            }
        }

        void DrawPressRig(float pressure)
        {
            for (int i=0;i<2;i++)
            {
                MachineRig.Vertical(rsRams[i],rsBlocks[i].T.localPosition+Vector3.up*.21f,2.119f,.143f);
                MachineRig.Vertical(rsSeats[i],rsBlocks[i+2].T.localPosition-Vector3.up*.21f,.336f,.19f);
            }
            for (int i=0;i<3;i++) rsJournals[i].localPosition = rsGuides[i].T.localPosition;
            rsNeedle.localRotation = Quaternion.Euler(0,0,114-228*pressure);
        }

        const float WebY = 1.25f, DieX = -1.52f, OvenIn = -.90f, OvenOut = 1.20f;
        const float DrawX = 2.02f, GaugeX = 1.62f;
        static readonly Vector2 PayAxis = new Vector2(-2.72f,.64f), TakeAxis = new Vector2(2.75f,.61f);
        readonly Transform[] coHubs = new Transform[2], coProbes = new Transform[2], coGuides = new Transform[6];
        readonly float[] coAngles = new float[8];
        readonly P[] heaters = new P[6], coCores = new P[2];
        Transform coDie, coRail;
        P coPayout, coTakeup, coTank, coHose, coBend, coBeam, coLowerBeam;
        BandMesh coRings;
        float coClock, coTravel;

        void BuildCoatingRig(Transform g, FoilLook owner)
        {
            var rig = new MachineRig(g,"cyf_coater");
            rig.Mount("station",Vector3.up*.40f);
            for (int i = 0; i < 2; i++)
            {
                Vector3 axis = i == 0 ? PayAxis : TakeAxis;
                coHubs[i] = rig.Mount("hub",axis);
                rig.Mount("flange",axis);
                // 심과 축 사이를 채우고 뒤판까지 잇는다.
                coCores[i] = rig.Rod();
                MachineRig.Connect(rig.Rod(),axis+Vector3.forward*.92f,axis+Vector3.forward*1.44f,.254f);
            }
            coPayout = Model(g,"cyl_spool",StageFoil,Alu,.86f,1f,PrimitiveType.Cylinder,Vector3.zero,Vector3.one);
            coTakeup = Model(g,"cyl_spool",StageCoat,CathodeBlack,.18f,0f,PrimitiveType.Cylinder,Vector3.zero,Vector3.one);
            coRings = FoilLook.Rings(g,StageFoil);
            owner.Own(coRings.Mesh);

            // 대표 구성. 큰 받침 롤 위에서 비스듬한 다이와 안내 블록이 레일을 따라 함께 움직인다.
            coGuides[0] = rig.Mount("eltension",new Vector3(-2.13f,.77f,0));
            coGuides[1] = rig.Mount("elback",new Vector3(DieX,WebY-.34f,0));
            coGuides[5] = rig.Mount("eldraw",new Vector3(DrawX,WebY-.15f,0));
            coRail = rig.Mount("elrail",Vector3.zero,Mathf.Atan(.45f)*Mathf.Rad2Deg);
            coDie = rig.Mount("eldie",Vector3.zero);
            rig.Mount("eldose",new Vector3(-2.87f,2.13f,.50f));
            // 유리 색이 진하면 속의 검은 슬러리가 파랗게 보인다.
            GlassCyl(g,new Color(.75f,.88f,1f,.03f)).Put(new Vector3(-2.87f,2.386f,.5f),new Vector3(.386f,.224f,.386f));
            coTank = Cyl(g,CathodeBlack);
            // 펌프와 밸브에서 다이까지 이어지는 배관
            MachineRig.Connect(rig.Rod(),new Vector3(-2.46f,1.86f,.50f),new Vector3(-2.46f,2.87f,.50f),.066f);
            MachineRig.Connect(rig.Rod(),new Vector3(-2.46f,2.87f,.53f),new Vector3(-2.46f,2.87f,.33f),.066f);
            coBend = rig.Rod();
            coHose = rig.Rod();

            // 대표 구성. 앞을 연 세 구역에 받침 롤과 위아래 노즐을 한 쌍씩 둔다.
            rig.Mount("eloven",new Vector3(.15f,WebY,0));
            for (int i = 0; i < 3; i++)
            {
                float x = Mathf.Lerp(OvenIn,OvenOut,(i+.5f)/3f);
                coGuides[2+i] = rig.Mount("elsupport",new Vector3(x,WebY-.08f,0));
                for (int j = 0; j < 2; j++)
                {
                    var heat = heaters[i*2+j] = Box(rig.Root,Warn);
                    heat.T.name = "nozzle_heat";
                    heat.Put(new Vector3(x,WebY+(j==0 ? .566f : -.216f),0),new Vector3(.244f,.022f,1.47f));
                }
            }
            // 대표 구성. C자 틀의 위아래 머리는 같은 폭 위치를 읽는다.
            rig.Mount("elgauge",new Vector3(GaugeX,0,0));
            coProbes[0] = rig.Mount("elprobe",Vector3.zero);
            coProbes[1] = rig.Mount("elprobe",Vector3.zero,180);
            coBeam = GlassBox(g,new Color(.10f,1f,.32f,.85f),13);
            coLowerBeam = GlassBox(g,new Color(.10f,1f,.32f,.85f),13);
            MachineRig.Connect(rig.Rod(),new Vector3(2.68f,2.07f,1.24f),new Vector3(2.68f,2.07f,1.44f),.13f);
            rig.Mount("elpanel",new Vector3(2.68f,2.07f,.66f));
        }

        void DrawCoatingRolls(bool cat, float rate, float left, float right, float roll, float tail, float lead, float start)
        {
            float moved = Mathf.Clamp(Clock-coClock,0f,.1f)*WebSpeed*rate;
            coClock = Clock;
            coTravel += moved;
            void Rotate(Transform part, int slot, float radius, float distance)
            {
                coAngles[slot] = Mathf.Repeat(coAngles[slot]+SlitLayout.SpinDeg(distance,radius),360f);
                part.localRotation = Quaternion.Euler(0,0,coAngles[slot]);
            }
            Rotate(coHubs[0],0,left,tail <= coPath.LengthOf(0) ? -moved : 0);
            Rotate(coHubs[1],1,right,roll > 0 ? -moved : 0);
            for (int i = 0; i < 2; i++)
            {
                Vector3 axis = coHubs[i].localPosition;
                float radius = i == 0 ? left : right;
                MachineRig.Connect(coCores[i],axis-Vector3.forward*.697f,axis+Vector3.forward*.77f,Mathf.Max(.24f,.66f*radius));
            }
            coPayout.Put(PayAxis,new Vector3(2*left,2*left,1.4f)).Rot(0,0,coAngles[0]).Paint(FoilLook.Metal(cat),.86f,1);
            coTakeup.Put(TakeAxis,new Vector3(2*right,2*right,1.4f)).Rot(0,0,coAngles[1])
                .Paint(roll > 0 ? FoilLook.Dry(cat) : ShaftSteel,.19f);
            coRings.On = roll > 0;
            if (roll > 0) FoilLook.Face(coRings,TakeAxis,right,1.4f,FoilLook.Metal(cat));
            for (int i = 0; i < coGuides.Length; i++)
            {
                float radius = i == 0 ? .09f : i == 1 ? .34f : i == 5 ? .15f : .08f;
                float contact = i == 0 ? coPath.StartOf(2) : start+coGuides[i].localPosition.x-DieX;
                Rotate(coGuides[i],2+i,radius,contact < tail || contact > lead ? 0 : i == 0 ? moved : -moved);
            }
        }

        void DrawCoatingRig(bool cat, string tag, VisualParams v, float foil, float wet, float dry,
            float used, float unwind, float coated)
        {
            float lift = tag == "unwind" ? .18f-.16f*Ease(Phase(unwind,.72f,1)) : 0;
            float rise = foil+wet+lift;
            coRail.localPosition = new Vector3(DieX-.49f,WebY+foil+wet+.50f,0)-coRail.localRotation*(Vector3.up*.70f);
            var lip = coDie.localPosition = new Vector3(DieX-.45f*lift,WebY+rise,0);
            var port = lip+new Vector3(-.49f,.77f,.36f);
            var elbow = new Vector3(port.x,2.87f,port.z);
            MachineRig.Connect(coHose,port,elbow,.066f);
            MachineRig.Connect(coBend,new Vector3(-2.46f,2.87f,.36f),elbow+Vector3.right*.03f,.066f);
            float level = .39f*(1f-.85f*used);
            coTank.Put(new Vector3(-2.87f,2.177f+level*.5f,.50f),new Vector3(.358f,level*.5f,.358f))
                .Paint(FoilLook.Wet(cat),.86f);
            var hot = FactoryLine.HeatColor(v.Heat);
            for (int i = 0; i < heaters.Length; i++)
                heaters[i].Paint(tag == "dry" ? Color.Lerp(hot,Color.white,.13f+.06f*Mathf.Sin(Clock*5+i/2))
                    : Color.Lerp(DarkSteel,hot,.38f),.42f);
            bool reading = tag == "gauge";
            float z = reading ? .59f*Mathf.Sin(Clock*3f) : .57f;
            coProbes[0].localPosition = new Vector3(GaugeX,2.02f,z);
            coProbes[1].localPosition = new Vector3(GaugeX,.62f,z);
            float top = WebY+foil+(coated >= GaugeX ? dry : 0);
            coBeam.Put(new Vector3(GaugeX,(1.79f+top)*.5f,z),If(reading,new Vector3(.013f,1.79f-top,.013f)));
            coLowerBeam.Put(new Vector3(GaugeX,(.85f+WebY)*.5f,z),If(reading,new Vector3(.013f,WebY-.85f,.013f)));
        }
    }
}
