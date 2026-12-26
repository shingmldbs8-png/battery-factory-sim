// 원통형 조립 후반의 기계 틀. 부품 위치와 여유, 안내 축 길이는 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        MachineRig sealFrame, indexer, resistance, terminalPress, sealClamps, sealOven, dispenser, crimper,
            capWelder, wrapping, riveter, conveyor;
        Transform sealWall, sealHeader, insertRam, insertSocket, weldSocket, terminalSocket, pressPlate,
            capSocket, sealCover, nozzleBeam, sealFilmRoll, sealCutter, rivetSocket, plugOptic, capTorch;
        P insertStem, bottomStem, terminalStem, pressStem, rivetStem, capLead, cutterRod;
        readonly P[] sealGrips = new P[2], coverRods = new P[2], beamRods = new P[2], fingerRods = new P[2];
        readonly Transform[] sealShoes = new Transform[2], sealFingers = new Transform[2], sealPumps = new Transform[3],
            injectors = new Transform[3], sealStands = new Transform[5];
        readonly P[] ovenHeat = new P[2], wrapHeat = new P[2], sealPipes = new P[6], sealWire = new P[10];
        readonly LatheMesh[] sealPockets = new LatheMesh[6], sealNests = new LatheMesh[3], sealBlanks = new LatheMesh[5];
        LatheMesh funnel, sleeveStock;
        readonly LatheMesh[] turretSeats = new LatheMesh[6];
        readonly Vector3[] beltPoints = new Vector3[(SealLayout.BeltSteps+1)*8];
        readonly P[,] exitRails = new P[2,SealLayout.BeltSteps];
        readonly P[,] exitPosts = new P[2,SealLayout.RailSteps/4+3];
        Mesh sealBelt;
        float beltHalf;
        P[] sealVapor;
        Mesh vaporMesh;
        readonly LatheMesh[] ovenQueue = new LatheMesh[8];
        readonly P[] ovenLids = new P[8];

        static P HeatPanel(MachineRig rig, Vector3 at, float angle)
        {
            var panel = rig.Mount("heater", at);
            panel.localRotation = Quaternion.Euler(0,angle,0);
            var heat = panel.Find("cyf_heater_red");
            return new P { T = heat, R = heat.GetComponentInChildren<Renderer>() };
        }

        void BuildSealRigs(Transform g)
        {
            sealFrame = new MachineRig(g,"cyf_seal_frame");
            sealWall = sealFrame.Mount("station",Vector3.zero);
            sealHeader = sealFrame.Mount("header",Vector3.zero);
            indexer = new MachineRig(g,"cyf_indexer");
            insertRam = indexer.Mount("ram",Vector3.zero);
            insertSocket = indexer.Mount("socket",Vector3.zero);
            insertStem = indexer.Rod();
            funnel = new LatheMesh(indexer.Root,"cyf_funnel",StageSteel,2);
            for (int i = 0; i < 6; i++)
            {
                turretSeats[i] = new LatheMesh(indexer.Root,"cyf_turret_seat",StageSteel,2,32);
                sealPockets[i] = new LatheMesh(indexer.Root,"cyf_pocket",StagePaint,2,24);
                if (i > 0) sealBlanks[i-1] = new LatheMesh(indexer.Root,"cyf_blank",StageSteel,2,32);
            }
            resistance = new MachineRig(g,"cyf_resistance");
            resistance.Mount("bus",Vector3.zero,180);
            resistance.Mount("ram",Vector3.up*3.66f);
            resistance.Mount("tower",new Vector3(-.98f,0,.31f));
            weldSocket = resistance.Mount("socket",Vector3.zero);
            bottomStem = resistance.Rod();
            terminalPress = new MachineRig(g,"cyf_under");
            terminalPress.Mount("ram",Vector3.down*.79f,180);
            terminalSocket = terminalPress.Mount("socket",Vector3.zero,180);
            terminalStem = terminalPress.Rod();
            var leads = MachineRig.Child(resistance.Root,"cyf_leads");
            for (int i = 0; i < sealWire.Length; i++)
                sealWire[i] = Round(leads,"cyl_pin",CarbonBlack,.39f,1,1).Paint(CarbonBlack,.4f);
            sealClamps = new MachineRig(g,"cyf_side_grip");
            crimper = new MachineRig(g,"cyf_press");
            crimper.Mount("pressbed",Vector3.down*.028f);
            crimper.Mount("ram",Vector3.up*2.52f);
            pressPlate = crimper.Mount("platen",Vector3.zero);
            capSocket = crimper.Mount("socket",Vector3.zero);
            pressStem = crimper.Rod();
            capWelder = new MachineRig(g,"cyf_tab_contact");
            capTorch = capWelder.Mount("socket",Vector3.zero);
            capLead = capWelder.Rod();
            sealOven = new MachineRig(g,"cyf_chamber");
            sealOven.Mount("oven",Vector3.down*.028f);
            BuildOvenRack();
            var door = sealOven.Mount("door",new Vector3(-1.12f,1,-.755f));
            door.localRotation = Quaternion.Euler(0,120,0);
            GlassCyl(door,new Color(.68f,.82f,.89f,.12f)).Put(new Vector3(1.09f,0,0),
                new Vector3(.96f,.02f,.96f)).Rot(90,0,0);
            dispenser = new MachineRig(g,"cyf_dosing");
            dispenser.Mount("deck",Vector3.down*.038f);
            sealCover = dispenser.Mount("hood",Vector3.zero);
            nozzleBeam = dispenser.Mount("manifold",Vector3.zero);
            for (int i = 0; i < 3; i++)
            {
                sealPumps[i] = dispenser.Mount("pump",Vector3.zero);
                injectors[i] = dispenser.Mount("socket",Vector3.zero);
                for (int j = 0; j < 2; j++)
                    sealPipes[i*2+j] = GlassCyl(dispenser.Root,new Color(.52f,.81f,.96f,.42f));
            }
            wrapping = new MachineRig(g,"cyf_wrapping");
            wrapping.Mount("gate",Vector3.down*.018f);
            sleeveStock = new LatheMesh(wrapping.Root,"cyf_open_film",Solid,2);
            sealFilmRoll = wrapping.Mount("supply",new Vector3(-1.56f,2.24f,0));
            sealCutter = wrapping.Mount("shear",Vector3.zero,180);
            cutterRod = wrapping.Rod();
            riveter = new MachineRig(g,"cyf_riveter");
            riveter.Mount("deck",Vector3.down*.038f);
            riveter.Mount("ram",Vector3.up*2.29f);
            rivetSocket = riveter.Mount("socket",Vector3.zero);
            rivetStem = riveter.Rod();
            plugOptic = riveter.Mount("optic",new Vector3(-.57f,1.86f,.05f));
            conveyor = new MachineRig(g,"cyf_conveyor");
            BuildExitBelt();
            for (int i = 0; i < sealStands.Length; i++) sealStands[i] = conveyor.Mount("stand",Vector3.zero);
            for (int i = 0; i < 2; i++)
            {
                int sign = 2*i-1;
                indexer.Mount("tower",new Vector3(sign*1.77f,0,1.43f));
                sealShoes[i] = sealClamps.Mount("shoe",Vector3.zero);
                sealShoes[i].localRotation = Quaternion.Euler(0,180*(1-i),0);
                sealGrips[i] = sealClamps.Rod();
                ovenHeat[i] = HeatPanel(sealOven,new Vector3(sign*.706f,.851f,1.036f),0);
                wrapHeat[i] = HeatPanel(wrapping,new Vector3(sign*.494f,.759f,0),sign*90);
                wrapping.Mount("tower",new Vector3(sign*.871f,0,.529f));
                sealFingers[i] = wrapping.Mount("clamp",Vector3.zero);
                sealFingers[i].localRotation = Quaternion.Euler(0,0,sign*90);
                fingerRods[i] = wrapping.Rod();
                dispenser.Mount("mast",new Vector3(sign*1.68f,0,.21f));
                beamRods[i] = dispenser.Rod();
                coverRods[i] = dispenser.Rod();
            }
            for (int i = 0; i < sealNests.Length; i++)
                sealNests[i] = new LatheMesh(sealFrame.Root,"cyf_nest",StageSteel,2,32);
            BuildVapor();
        }

        // 대표 구성. 뒤 선반은 열선이 보이도록 앞쪽 판만 가늘게 남긴다.
        void BuildOvenRack()
        {
            var rack = MachineRig.Child(sealOven.Root,"cyf_drying_rack");
            void Bar(Vector3 pos, Vector3 size, Color color) =>
                Block(rack,"cyl_slide",color,Vector3.zero,Vector3.one).Put(pos,size);
            for (int side = -1; side <= 1; side += 2)
            {
                Bar(new Vector3(side*.938f,.931f,.742f),new Vector3(.051f,1.94f,.349f),DarkSteel);
                Bar(new Vector3(side*.939f,.93f,.555f),new Vector3(.026f,1.91f,.031f),ShaftSteel);
            }
            for (int j = 0; j < 3; j++)
            {
                float y = .112f+j*.824f;
                Bar(new Vector3(0,y-.03f,.733f),new Vector3(1.88f,.06f,.417f),DarkSteel);
                Bar(new Vector3(0,y-.018f,.515f),new Vector3(1.91f,.025f,.032f),ShaftSteel);
                for (int side = -1; side <= 1; side += 2)
                    Round(rack,"cyl_pin",ShaftSteel,.62f,1,1)
                        .Put(new Vector3(side*.935f,y-.035f,.496f),new Vector3(.031f,.031f,.024f));
            }
            for (int i = 0; i < ovenQueue.Length; i++)
            {
                ovenQueue[i] = new LatheMesh(rack,"cyf_waiting_shell",StageSteel,7,20);
                ovenLids[i] = Round(rack,"cyl_spool",DarkSteel,.47f,1,1);
            }
        }

        void DrawOvenRack(CanShape c, float k, bool closed)
        {
            // 화면용 값. 안쪽 두 층은 깊이를 보여 주기 위해 지름과 높이를 같은 비율로 줄인다.
            float scale = .42f*k, r = c.R*scale, h = (closed ? c.Height : c.OpenHeight)*scale;
            int count = r > .126f ? 2 : 4;
            cyOuter[0] = new Vector2(r*.95f,0);
            cyOuter[1] = new Vector2(r,.014f);
            cyOuter[2] = new Vector2(r,h-.075f);
            cyOuter[3] = new Vector2(r*.91f,h-.055f);
            cyOuter[4] = new Vector2(r,h-.036f);
            cyOuter[5] = new Vector2(r,h-.012f);
            cyOuter[6] = new Vector2(r*.97f,h);
            for (int j = 0; j < 7; j++) cyInner[j] = new Vector2(r*.86f,cyOuter[j].y);
            for (int i = 0; i < ovenQueue.Length; i++)
            {
                var can = ovenQueue[i];
                int column = i%4;
                can.On = ovenLids[i].On = column < count;
                if (column >= count) continue;
                float x = (column-(count-1)*.5f)*(count == 2 ? .94f : .304f);
                var seat = new Vector3(x,.112f+i/4*.824f,.734f);
                can.Shape((r,h).GetHashCode(),cyOuter,cyInner,7,0,1);
                can.Paint(Color.Lerp(FramePaint,ShaftSteel,.36f),.48f,.58f);
                can.T.localPosition = seat;
                ovenLids[i].Put(seat+Vector3.up*(h-(closed ? .017f : .054f)),
                    new Vector3(r*1.76f,r*1.76f,.024f)).Rot(-90,0,0);
            }
        }

        // 부드러운 법선을 가진 작은 구 하나를 모든 열에서 함께 쓴다.
        void BuildVapor()
        {
            const int slices = 10, rings = 6;
            var vertices = new Vector3[2+slices*(rings-1)];
            var indices = new int[6*slices*(rings-1)];
            vertices[0] = Vector3.down*.5f;
            vertices[vertices.Length-1] = Vector3.up*.5f;
            int cursor = 0;
            for (int row = 0; row < rings-1; row++)
            {
                float angle = Mathf.PI*((row+1f)/rings-.5f);
                for (int i = 0; i < slices; i++)
                {
                    int a = 1+row*slices+i, b = 1+row*slices+(i+1)%slices;
                    vertices[a] = (CyRadial(i*2*Mathf.PI/slices)*Mathf.Cos(angle)+Vector3.up*Mathf.Sin(angle))*.5f;
                    indices[cursor++] = a;
                    indices[cursor++] = b;
                    indices[cursor++] = row == 0 ? 0 : b-slices;
                    indices[cursor++] = b;
                    indices[cursor++] = a;
                    indices[cursor++] = row == rings-2 ? vertices.Length-1 : a+slices;
                }
            }
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = vertices[i].normalized;
            vaporMesh = new Mesh { name = "cyf_vapor", vertices = vertices, normals = normals, triangles = indices };
            sealVapor = Many(3*SealLayout.Mist, () =>
            {
                var t = MachineRig.Child(sealFrame.Root,"cyf_vapor");
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = vaporMesh;
                var renderer = t.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Glass;
                renderer.sortingOrder = 12;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return new P { T = t, R = renderer };
            });
        }

        void SelectSealRig(Cy action, bool tabless, float r)
        {
            bool insert = action == Cy.Insert, joint = action == Cy.Joint, lower = joint && tabless;
            bool press = action == Cy.Cap || action == Cy.Crimp, fill = action == Cy.Vacuum || action == Cy.Fill;
            bool exit = action == Cy.Out, wrap = action == Cy.Sleeve, plug = action == Cy.Plug;
            sealFrame.Show(action != Cy.Bead);
            sealWall.localPosition = new Vector3(exit ? 1.04f : 0,lower ? -.98f : exit ? -.30f : 0,insert ? 1.22f : 0);
            sealHeader.gameObject.SetActive(insert || joint || wrap);
            sealHeader.localPosition = sealWall.localPosition+new Vector3(0,3.46f,1.49f);
            indexer.Show(insert);
            resistance.Show(joint && !tabless);
            terminalPress.Show(lower);
            sealClamps.Show(joint || press);
            crimper.Show(press);
            capWelder.Show(action == Cy.Cap && !tabless);
            pressPlate.gameObject.SetActive(action == Cy.Crimp);
            capSocket.gameObject.SetActive(action == Cy.Cap);
            sealOven.Show(action == Cy.Dried);
            dispenser.Show(fill);
            wrapping.Show(wrap);
            riveter.Show(plug);
            conveyor.Show(exit);
            if (action != Cy.Dried && action != Cy.Vacuum)
                foreach (var p in sealVapor) p.Hide();
            else if (action == Cy.Dried)
                for (int i = 0; i < SealLayout.Mist; i++)
                {
                    sealVapor[i].Hide();
                    sealVapor[2*SealLayout.Mist+i].Hide();
                }
            for (int i = 0; i < sealNests.Length; i++)
                sealNests[i].On = fill || (i == 1 && (plug || press || exit || action == Cy.Dried));
            if (joint || press) GripCan(r);
            if (plug || press || action == Cy.Dried) SeatCan(1,0,r);
        }

        // 46 계열의 아래 단자가 받침판에 닿지 않게 안쪽을 비운다.
        void SeatCan(int i, float x, float r)
        {
            var seat = sealNests[i];
            seat.On = true;
            RingSection(seat,new Vector3(x,0,0),r+SealLayout.SeatLip,r*.52f,-.038f,0,0,ShaftSteel);
        }

        void RingSection(LatheMesh part, Vector3 pos, float outside, float inside, float low,
            float high, float cut, Color color, float flare = 0)
        {
            cyOuter[0] = new Vector2(outside,low);
            cyInner[0] = new Vector2(inside,low);
            cyOuter[1] = new Vector2(outside+flare,high);
            cyInner[1] = new Vector2(inside+flare,high);
            part.Shape((outside,inside,low,high,cut,flare).GetHashCode(),cyOuter,cyInner,2,cut,1);
            part.Paint(color,.58f,.74f);
            part.T.localPosition = pos;
        }

        void GripCan(float r)
        {
            for (int i = 0; i < 2; i++)
            {
                float side = 2*i-1;
                var at = new Vector3(side*r,.68f,0);
                sealShoes[i].localPosition = at;
                MachineRig.Connect(sealGrips[i],at+Vector3.right*(side*.296f),new Vector3(side*1.17f,.68f,0),.094f);
                cyBack.BlockAt(new Vector3(side*1.24f,.68f,.65f),new Vector3(.26f,.29f,1.56f),HousingPaint);
                cyBack.BlockAt(new Vector3(side*1.24f,.68f,1.36f),new Vector3(.41f,.48f,.15f),FramePaint);
            }
        }

        // S자 통로의 양옆과 바닥을 같은 단면으로 이어 경사에서도 이음새가 벌어지지 않는다.
        void BuildExitBelt()
        {
            for (int side = 0; side < 2; side++)
            {
                for (int j = 0; j < SealLayout.BeltSteps; j++)
                {
                    var rail = exitRails[side,j] = Box(conveyor.Root,SteelBright,.71f,.85f);
                    rail.T.name = "cyf_guard";
                }
                for (int j = 0; j < exitPosts.GetLength(1); j++)
                {
                    var post = exitPosts[side,j] = Box(conveyor.Root,HousingPaint,.38f);
                    post.T.name = "cyf_stanchion";
                }
            }
            var track = MachineRig.Child(conveyor.Root,"cyf_belt");
            sealBelt = new Mesh { name = "cyf_belt" };
            track.gameObject.AddComponent<MeshFilter>().sharedMesh = sealBelt;
            var renderer = track.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = StagePaint;
            new P { T = track, R = renderer }.Paint(FramePaint,.46f);
            var triangles = new int[SealLayout.BeltSteps*24+12];
            for (int i = 0; i < SealLayout.BeltSteps*4; i++)
            {
                int k = i*6, j = i*2;
                triangles[k] = j; triangles[k+1] = j+1; triangles[k+2] = j+8;
                triangles[k+3] = j+1; triangles[k+4] = j+9; triangles[k+5] = j+8;
            }
            int end = SealLayout.BeltSteps*8, n = triangles.Length-12;
            triangles[n] = 0; triangles[n+1] = 3; triangles[n+2] = 1;
            triangles[n+3] = 0; triangles[n+4] = 5; triangles[n+5] = 3;
            triangles[n+6] = end; triangles[n+7] = end+1; triangles[n+8] = end+3;
            triangles[n+9] = end; triangles[n+10] = end+3; triangles[n+11] = end+5;
            sealBelt.vertices = beltPoints;
            sealBelt.triangles = triangles;
        }

        void FitExitBelt(float half, float wave)
        {
            if (beltHalf == half) return;
            beltHalf = half;
            for (int j = 0; j <= SealLayout.BeltSteps; j++)
            {
                int i = j*8;
                beltPoints[i] = beltPoints[i+7] = BeltEdge(j,-1,half,wave);
                beltPoints[i+1] = beltPoints[i+2] = BeltEdge(j,1,half,wave);
                beltPoints[i+3] = beltPoints[i+4] = beltPoints[i+1]-Vector3.up*.08f;
                beltPoints[i+5] = beltPoints[i+6] = beltPoints[i]-Vector3.up*.08f;
                for (int side = 0; side < 2; side++)
                {
                    var basePoint = beltPoints[i+side];
                    var top = basePoint+Vector3.up*SealLayout.RailHeight;
                    if (j > 0)
                        MachineRig.Connect(exitRails[side,j-1],
                            beltPoints[i+side-8]+Vector3.up*SealLayout.RailHeight,top,SealLayout.RailWidth);
                    if (j == 0 || j == SealLayout.BeltSteps || (j-1)%4 == 0)
                    {
                        int post = j == 0 ? 0 : j == SealLayout.BeltSteps ? exitPosts.GetLength(1)-1 : 1+(j-1)/4;
                        MachineRig.Connect(exitPosts[side,post],basePoint-Vector3.up*.038f,top,.044f);
                    }
                }
            }
            sealBelt.vertices = beltPoints;
            sealBelt.RecalculateNormals();
            sealBelt.RecalculateBounds();
        }

        void DisposeSealRigs()
        {
            if (sealBelt != null) FactoryLine.Kill(sealBelt);
            if (vaporMesh != null) FactoryLine.Kill(vaporMesh);
            foreach (var can in ovenQueue) can?.Dispose();
            funnel?.Dispose();
            sleeveStock?.Dispose();
            foreach (var p in turretSeats) p?.Dispose();
            foreach (var p in sealBlanks) p?.Dispose();
            foreach (var p in sealPockets) p?.Dispose();
            foreach (var p in sealNests) p?.Dispose();
        }
    }
}
