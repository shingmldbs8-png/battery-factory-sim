// 작업물 무대 — 원통형 셀의 활성화 장면(함침 ~ 품질검사)과 완성품 보기 (docs/design/14_cylindrical.md).
// 셀은 CanView가 그리고, 이온 확대 그림·전압 그래프·검사등은 파우치 장면의 부품을 옮겨 와 같이 쓴다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        CanView cyCell, cyFinished;
        P[] cyNeighbors, cyNeighborCaps;
        MachineRig cyStorageRig, cyLoaderRig, cyPowerRig, cyExitRig;
        RoundStorage cyStorage;
        RoundLoader cyLoader;
        RoundCharger cyPower;
        RoundExit cyExit;
        Transform cyBaseIron, cyBaseBlack;
        P cyDeck;
        // 받침 다섯 개와 자석 고리, 스티커. 규격이 바뀔 때만 단면을 다시 만든다.
        LatheMesh[] cyRings;
        const int MagnetRing = 5, GradeBand = 6;

        void BuildCylinderCell(Transform g)
        {
            var stage = new MachineRig(g,"roundBase");
            var shell = stage.Mount("pzbase",Vector3.zero);
            cyBaseIron = shell.Find("cyf_pzbase_iron");
            cyBaseBlack = shell.Find("cyf_pzbase_black");
            if (!cyBaseBlack.gameObject.activeSelf) cyBaseBlack = null;
            cyDeck = Bar(stage);
            cyCell = new CanView(g, "원통형 셀");
            cyNeighbors = Many(4, () => Cyl(g, CanSteel, .6f, .4f));
            cyNeighborCaps = Many(4, () => Cyl(g, SteelBright, .75f, .6f));
            cyRings = new LatheMesh[7];
            for (int i=0;i<5;i++) cyRings[i] = new LatheMesh(g,"nest"+i,StageSteel,2,36);
            cyRings[MagnetRing] = new LatheMesh(g,"magnetRing",StageSteel,2);
            cyRings[GradeBand] = new LatheMesh(g,"roundLabel",StagePaint,2,16);
            cyStorage = new RoundStorage(cyStorageRig = new MachineRig(g,"roundStorage"));
            cyLoader = new RoundLoader(cyLoaderRig = new MachineRig(g,"roundLoader"));
            cyPower = new RoundCharger(cyPowerRig = new MachineRig(g,"roundPower"));
            cyExit = new RoundExit(cyExitRig = new MachineRig(g,"roundExit"));
        }

        // 화면용 값. 따뜻한 방 한 칸의 폭과 받침대까지의 거리.
        static float CanDoor(float r) => 2*r+.62f;
        const float CanDock = 1.62f;
        static Vector3 CanSlide(WorkpieceState s,string kind,float half,float r)
        {
            if (kind!="wetting" && kind!="hot_aging" && kind!="rt_aging") return Vector3.zero;
            float into=1-Ease(s[Ce.Shelf]), side=0;
            if (kind=="rt_aging")
            {
                float room=s[Ce.Room];
                into=Mathf.Max(into,Ease(Phase(room,0,.34f))-Ease(Phase(room,.66f,1)));
                side=(half+.43f+CanDoor(r)*.5f)*(1-Ease(Phase(room,.34f,.66f)));
            }
            return new Vector3(side,0,-(CanDock+r)*into);
        }

        // 화면용 값. 가운데 셀과 이웃 셀에 같은 자리를 쓴다.
        static int RoundSlot(int i) => i==0 ? 0 : i%2==0 ? i/2 : -(i+1)/2;

        void DrawCylinderCell(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, VisualParams v)
        {
            var here = groups["cylCell"];
            if (microRoot.parent != here) microRoot.SetParent(here, false);
            if (extrasRoot.parent != here) extrasRoot.SetParent(here, false);

            bool wet = kind=="wetting", load = tag=="load", room = kind=="hot_aging" || kind=="rt_aging";
            bool curve = kind=="cycling", micro = tag=="charge" || curve;
            bool qc = tag=="check", exit = qc || tag=="grade";
            cyStorageRig.Show(wet || room);
            cyLoaderRig.Show(load);
            cyPowerRig.Show(micro);
            cyExitRig.Show(exit);
            // 파우치와 같이 두 화면 뒤에서 보이지 않는 발과 뒤판 이면을 뺀다.
            if (cyBaseIron.gameObject.activeSelf==micro) cyBaseIron.gameObject.SetActive(!micro);
            if (cyBaseBlack!=null && cyBaseBlack.gameObject.activeSelf==micro) cyBaseBlack.gameObject.SetActive(!micro);
            cyDeck.Put(new Vector3(0,-.92f,-.25f),If(micro,new Vector3(10.56f,.14f,7.08f)));

            float k=CanScale(w), size=micro ? .8f:1f;
            float r=w.DiaMm*k*.5f, pitch=wet ? r+.50f : Mathf.Max(2.70f*r,.64f);
            int count=wet ? 2 : load || room ? (w.Tabless ? 3:5) : 1;
            float half=wet ? 1.29f : pitch*(count-1)*.5f+r+.12f;
            float z=load ? -1.04f*(1-Ease(Phase(s[Ce.Tray],0,.5f))) : 0;
            float floor=load ? .38f : micro ? .205f : exit ? 0 : .04f;
            float spin=qc ? 360*Phase(s[Ce.Check],.05f,.95f) : 0;
            var home=new Vector3(micro ? -1.55f:0,floor,z);
            // 지금 셀만 선반을 드나든다. 이웃 셀은 제자리에 있다.
            var slide=CanSlide(s,kind,half,r);
            var at=home+slide;
            var look=CanLook.Of(s,w);
            look.Cut=wet ? 130*Ease(Phase(s[Ce.Shelf],.7f,1)):0;
            look.DryCore=w.Defect("aging_degassing")=="poor_wetting" || w.Defect("filling")!=null;
            if (!wet)
            {
                look.Liquid=look.Wet=0;
                look.Roll=false;
            }
            cyCell.Draw(w,look,k);
            cyCell.T.localPosition=at;
            cyCell.T.localScale=Vector3.one*size;
            cyCell.T.localRotation=Quaternion.Euler(0,spin,0);

            for (int i=0;i<5;i++)
            {
                bool on=i<count;
                var pos=(i==0 ? at:home)+new Vector3(RoundSlot(i)*pitch,0,wet && i>0 ? .58f:0);
                if (i>0)
                {
                    cyNeighbors[i-1].Put(pos+Vector3.up*.75f,If(on,new Vector3(2*r,.75f,2*r)))
                        .Paint(w.Tabless ? CanSteel:SleeveColor,.62f,w.Tabless ? .85f:0);
                    cyNeighborCaps[i-1].Put(pos+Vector3.up*(CanStageHeight+.01f),If(on,new Vector3(r*1.24f,.01f,r*1.24f)));
                }
                // 앞을 열어 아래 핀이 구멍으로 들어오는 자리를 보인다.
                if (on && !micro)
                    RingSection(cyRings[i],pos,r+.047f,r*.56f,exit ? -.105f:-.065f,0,load || wet ? 108 : exit ? 76:0,ShaftSteel);
                else cyRings[i].On=false;
            }

            var contact=new RoundContact(cyCell.Shape,k*size,floor,w.Tabless);
            if (load)
            {
                float gap=1-Ease(Phase(s[Ce.Tray],.55f,1));
                cyLoader.Fit(contact,r,pitch,count,half,z,gap);
                Labels.Add((w.Tabless ? "－ 접촉 (캡·캔)" : "＋ 접촉 (캡)",new Vector3(.69f,contact.Top+.12f+.27f*gap,-.12f)));
                Labels.Add((w.Tabless ? "＋ 접촉 (바닥 단자)" : "－ 접촉 (캔 바닥)",new Vector3(.83f,contact.Bottom-.24f-.18f*gap,-r)));
            }
            if (micro) cyPower.Fit(contact,at.x,r*size,curve,tag=="discharge",s[Ce.Charge]);
            DrawMicro(s,micro,v);
            if (room || wet)
            {
                float warm=w.HotDays<=0 ? 0 : tag=="hot" ? Phase(t,0,.3f) : tag=="move" ? 1-Phase(t,.4f,1) : 0;
                cyStorage.Fit(kind,tag,half,r,pitch,t,warm,FactoryLine.HeatColor(v.HotHeat),w.Tabless,slide);
                if (kind=="hot_aging") Labels.Add(("따뜻한 방",new Vector3(-half-.18f,1.88f,-.73f)));
                if (tag=="move")
                {
                    Labels.Add(("따뜻한 방",new Vector3(half+.43f+CanDoor(r)*.5f,2.05f,-.73f)));
                    Labels.Add(("상온 선반",new Vector3(0,2.05f,.9f)));
                }
            }
            DrawCylinderChecks(s,w,contact,r,spin,exit,qc);

            if (curve)
            {
                DrawCurve(true, new Vector3(1.15f, 2.45f, 0.25f), 2.8f, 1.05f, w.Discharge.Count > 0 ? s[Ce.Measure] : 0f, u => SampleCurve(w.Discharge, u), Warn);
                Labels.Add(("방전 전압 곡선 (0.2C)", new Vector3(1.15f, 3.05f, 0.25f)));
            }
            else if (kind == "rt_aging")
            {
                DrawCurve(true, new Vector3(0, 2.72f, 0.9f), 2.6f, 0.8f, s[Ce.Days],
                    u => 0.45f + 0.45f * Mathf.Exp(-4f * u) + 0.10f * Mathf.Exp(-3f * u) * Mathf.Sin(u * 30f), PassGreen);
                if (tag == "age") Labels.Add(("전압이 안정되는 모습 (그림)", new Vector3(0, 3.22f, 0.9f)));
            }
            else DrawCurve(false, Vector3.zero, 1f, 1f, 0f, u => 0f, Warn);

            if (tag=="wet")
            {
                float reach=s[Ce.Wet];
                if (reach>.15f) Labels.Add(("위아래 끝부터 젖어요",new Vector3(r+.16f,1.24f,-r*.5f)));
                if (reach<.85f) Labels.Add(("아직 마른 가운데",new Vector3(r+.16f,.72f,-r*.5f)));
                else if (look.DryCore) Labels.Add(("덜 젖은 곳",new Vector3(r+.16f,.72f,-r*.5f)));
            }
        }

        void DrawCylinderChecks(WorkpieceState s,WorkpieceSpec w,RoundContact contact,float r,float spin,bool exit,bool qc)
        {
            foreach (var b in vacBubbles) b.Hide();
            sticker.Hide();
            scanner.Hide();
            float g=s[Ce.Grade], check=s[Ce.Check];
            var band=cyRings[GradeBand];
            var magnet=cyRings[MagnetRing];
            if (!exit || qc) magnet.On=false;
            if (!exit || g<=.02f) band.On=false;
            if (exit)
            {
                float travel=.9f*(1-Ease(Phase(g,.1f,.6f)));
                float surface=r+(w.Tabless ? 0 : .12f*CanScale(w)+.022f*r);
                float height=cyExit.Fit(contact,r,surface,g,travel,qc,check,spin);
                if (!qc)
                    RingSection(magnet,new Vector3(0,height,0),r*.965f,r*.82f,0,.094f,0,ShaftSteel);
                if (g>.02f)
                {
                    var color=w.Grade>=3 ? PassGreen : w.Grade==2 ? Warn : new Color(.95f,.5f,.3f);
                    RingSection(band,new Vector3(0,.675f,-travel),surface+.006f,surface+.001f,-.15f,.15f,300,color);
                    band.T.localRotation=Quaternion.Euler(0,180+spin,0);
                    band.Paint(color,.3f,0);
                }
                // 셀이 돌아 스티커가 뒤로 가면 이름표도 숨긴다.
                if (g>.5f && Mathf.Cos(spin*Mathf.Deg2Rad)>.5f) Labels.Add(("등급 "+w.GradeName,new Vector3(0,.89f,-surface-travel)));
            }
            int count=WorkpieceSpec.CheckedCount(check);
            for (int i=0;i<qcLamps.Length;i++)
            {
                var p=new Vector3(r+.7f,CanStageHeight*(.95f-i*.21f),0);
                bool done=i<count;
                qcLamps[i].Put(p,If(qc,new Vector3(.16f,.16f,.12f))).Paint(!done ? DarkSteel : w.Qc[i] ? PassGreen : Warn,.5f);
                if (qc) Labels.Add((done ? $"{WorkpieceSpec.QcNames[i]} {(w.Qc[i] ? "통과" : "주의")}" : WorkpieceSpec.QcNames[i],p+new Vector3(.4f,.03f,0)));
            }
            if (qc && check>.98f) Labels.Add(("완성된 셀",new Vector3(.82f,1.63f,0)));
        }

        // 화면용 값. 위아래 접촉과 두 화면은 좁은 창에서 가로 폭도 확보한다.
        static Pose CylinderCellPose(string kind, string tag)
        {
            switch (tag)
            {
                case "shelve": return kind=="wetting" ? new Pose(0,.62f,-.6f,-16,17,7.0f,1.3f) : new Pose(0,.85f,-.6f,-16,17,8.4f,1.45f);
                case "move": return new Pose(.35f,.95f,-.5f,-12,17,9.6f,1.55f);
                case "leave": return new Pose(-.35f,1.25f,-.4f,-14,15,9.0f,1.4f);
                case "wet": return new Pose(-.012f,.79f,0,-8,12,4.35f,1.12f);
                case "load": return new Pose(.18f,1.10f,-.24f,-8,4,6.35f,1.54f);
                case "charge": return new Pose(.23f,1,0,-6,8,6.8f,1.46f);
                case "discharge":
                case "recharge": return new Pose(.27f,1.42f,0,-5,8,7.55f,1.36f);
                case "hot": return new Pose(0,.97f,0,-12,12,6.46f,1.38f);
                case "age": return new Pose(-.48f,1.6f,0,-7,10,7.57f,1.38f);
                case "check": return new Pose(.2f,.78f,0,-7,8,4.87f,1.38f);
                default: return new Pose(-.15f,.79f,0,18,11,4.56f,1.08f);
            }
        }

        // ── 완성품: 돌리기 · 분해 ─────────────────────────

        void BuildCylinderFinished(Transform g) => cyFinished = new CanView(g, "완성된 원통형 셀");

        /// <summary>분해 0 = 완성 셀, 1 = 앞을 잘라낸 캔 위로 젤리롤과 캡이 빠져나온 모습. 튜브는 아래로 벗겨진다.</summary>
        void ShowFinishedCylinder(WorkpieceSpec w, float explode, float yaw, float pitch, float zoom)
        {
            float k = CanScale(w), D = w.DiaMm * k, H = CanStageHeight, h = w.HeightMm;
            string bad = w.Defect("can_assembly");
            float rollUp = h * 1.02f * explode, capUp = h * 1.42f * explode;
            cyFinished.Draw(w, new CanLook
            {
                Can = true, Roll = true, Cap = true, Joined = 1f, Bead = w.BeadPct / 100f,
                Crimp = Mathf.Lerp(0.7f, 1f, w.CrimpSeal) * (1f - Phase(explode, 0f, 0.15f)),
                Sleeve = w.Tabless ? 0f : 1f, Plug = w.Tabless ? 1f : 0f, Cut = 120f * Phase(explode, 0f, 0.4f),
                RollLift = rollUp, CapLift = capUp, SleeveLift = -h * 0.55f * explode,
            }, k);
            float low = w.Tabless ? 0f : -0.55f * H * explode, high = H + capUp * k, mid = (low + high) * 0.5f;
            var spin = Quaternion.Euler(0, yaw, 0);
            // 자른 면이 늘 앞에 보이도록 분해할수록 회전을 되돌린다
            cyFinished.T.localRotation = Quaternion.Slerp(spin, Quaternion.Euler(0, Mathf.Sin(yaw * Mathf.Deg2Rad) * 25f, 0), explode);
            cyFinished.T.localPosition = new Vector3(0, -mid, 0);

            LabelsOnRight = explode > 0.6f;
            if (LabelsOnRight)
            {
                float side = D * 0.5f + 0.06f;
                void Tag(string text, float y) => Labels.Add((text, new Vector3(side, y - mid, 0)));
                Tag(w.Tabless ? "캡 (－) · 고무 고리" : "캡 (＋) · 고무 고리", high - 0.04f);
                Tag(w.Tabless ? "음극 집전판 (구리)" : "양극 탭 (알루미늄)", rollUp * k + H * 0.93f);
                Tag($"젤리롤 {w.Turns:0}바퀴 · 지름 {w.RollMm:0.0} mm", rollUp * k + H * 0.52f);
                Tag($"분리막 {w.SeparatorUm:0} µm · 양극 · 음극", rollUp * k + H * 0.30f);
                Tag(w.Tabless ? "캔 (－) · 바닥에 ＋ 단자" : "캔 (－)", H * 0.35f);
                if (!w.Tabless) Tag("절연 튜브", low + 0.12f);
            }
            else if (explode < 0.1f)
            {
                Labels.Add((w.Tabless ? "－ 캡 (캔과 같은 극)" : "＋ 캡", new Vector3(0, H * 0.5f + 0.03f, 0)));
                Labels.Add((w.Tabless ? "＋ 단자 (바닥)" : "－ 캔 바닥", new Vector3(0, -H * 0.5f, 0)));
                if (bad == "leak") Labels.Add(("누액 위험 (경향)", new Vector3(D * 0.5f, H * 0.46f, 0)));
                if (bad == "can_crack") Labels.Add(("홈이 갈라질 위험 (경향)", new Vector3(D * 0.5f, H * 0.38f, 0)));
            }

            float radius = new Vector2((high - low) * 0.5f, D * 0.5f).magnitude + 0.12f;   // 굵은 셀은 기울이면 대각선만큼 커 보인다
            float fit = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.08f / Mathf.Min(1f, cam.aspect * 1.4f);
            var rot = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 85f), 0, 0);
            cam.transform.localRotation = rot;
            float away = fit / Mathf.Clamp(zoom, 0.6f, 2.5f);
            float shift = cam.aspect > 0.9f ? 0.11f * 2f * away * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect : 0f;   // 왼쪽 사양표를 피해 오른쪽으로
            cam.transform.localPosition = -(rot * Vector3.forward) * away - Vector3.right * shift;
        }

        void DisposeCylinder()
        {
            cyCell?.Dispose();
            cyFinished?.Dispose();
            if (cyRings!=null) foreach (var ring in cyRings) ring?.Dispose();
        }
    }
}
