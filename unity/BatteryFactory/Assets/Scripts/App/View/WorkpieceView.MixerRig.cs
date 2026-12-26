// 대표 구성. 구동 머리와 진공 배관, 창, 이동 받침과 배출 밸브의 치수와 속도는 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        const float MixerSeat = .99f, BowlHeight = 1.64f, LidY = MixerSeat+BowlHeight;
        // 너무 매끈하면 밝은 천장이 비쳐 검은 윗면이 회색으로 보인다.
        const float SlurryGloss = .46f;
        const float TankX = 1.87f, OutletY = -.29f;
        Transform mixCart, mixBowl, mixRotor, mixNeedle;
        readonly Transform[] mixTools = new Transform[3];
        float mixSpin;
        P mixJet, mixPour, mixFill;
        BatchSkin mixLiquid, mixHeap;
        readonly GrainBatch[] mixGrains = new GrainBatch[4];
        P[] mixBubbles;

        static Transform PressureDial(MachineRig rig, Vector3 position)
        {
            var dial = rig.Mount("mixdial",position);
            var pivot = MachineRig.Child(dial,"needle");
            Box(pivot,new Color(.95f,.09f,.035f)).Put(new Vector3(0,.048f,-.081f),new Vector3(.012f,.14f,.011f));
            Cyl(dial,DarkSteel).Put(new Vector3(0,0,-.09f),new Vector3(.045f,.013f,.045f)).Rot(90,0,0);
            return pivot;
        }

        void BuildMixerRig(Transform g)
        {
            var owner = gameObject.AddComponent<FoilLook>();
            var round = RoundMesh(owner);
            P Round(P p) { p.T.GetComponent<MeshFilter>().sharedMesh = round; return p; }
            var rig = new MachineRig(g,"cyf_mixer");
            rig.Mount("station",new Vector3(0,.385f,.38f));
            rig.Mount("mixstand",Vector3.zero);
            rig.Mount("elpanel",new Vector3(1.71f,2.09f,1.17f));
            if (WorkModels.Find("cyf_mixstand_white")==null)
                Cyl(rig.Root,DarkSteel,.5f,.7f).Put(new Vector3(0,2.793f,-.51f),
                    new Vector3(.29f,.554f,.29f)).Rot(90,0,0);
            var mixWindow = GlassCyl(rig.Root,new Color(.28f,.64f,.73f,.36f));
            mixWindow.Put(new Vector3(0,2.793f,-1.07f),new Vector3(.248f,.006f,.248f)).Rot(90,0,0);
            var lid = rig.Mount("mixlid",Vector3.up*(LidY+.05f));
            lid.localRotation = Quaternion.Euler(-90,0,0);
            mixRotor = MachineRig.Child(rig.Root,"planet");
            mixRotor.localPosition = Vector3.up*2.515f;
            Round(Cyl(mixRotor,ShaftSteel,.6f,.85f)).Put(Vector3.up*.058f,new Vector3(1.47f,.058f,1.47f));
            var drive = new MachineRig(mixRotor,"spindles");
            mixTools[0] = drive.Mount("mixblade",Vector3.left*.53f);
            mixTools[1] = drive.Mount("mixblade",Vector3.right*.53f);
            mixTools[2] = drive.Mount("mixdisc",Vector3.forward*.53f);

            // 투입구는 회전판 바깥에 놓는다.
            void Tube(MachineRig r, Vector3 a, Vector3 b, float d) => MachineRig.Connect(r.Rod(),a,b,d);
            Tube(rig,new Vector3(.52f,2.53f,-.65f),new Vector3(.52f,2.86f,-.65f),.17f);
            Tube(rig,new Vector3(-.68f,2.53f,-.48f),new Vector3(-.68f,3.05f,-.48f),.098f);
            Tube(rig,new Vector3(-.68f,3.015f,-.48f),new Vector3(-1.93f,3.015f,-.48f),.095f);
            Tube(rig,new Vector3(-1.9f,3.015f,-.51f),new Vector3(-1.9f,3.015f,1.82f),.095f);
            Tube(rig,new Vector3(-.936f,2.685f,0),new Vector3(-.936f,2.935f,0),.105f);
            Tube(rig,new Vector3(-.936f,2.91f,0),new Vector3(-1.47f,2.91f,0),.099f);
            Tube(rig,new Vector3(-1.43f,2.91f,-.03f),new Vector3(-1.43f,2.91f,1.82f),.099f);
            Tube(rig,new Vector3(-1.43f,2.91f,0),new Vector3(-1.43f,2.48f,0),.066f);
            mixNeedle = PressureDial(rig,new Vector3(-1.43f,2.48f,-.095f));
            mixJet = GlassCyl(g,WithAlpha(Solvent,.52f),4);
            mixJet.T.name = "solvent_jet";

            var carriage = new MachineRig(rig.Root,"bowl");
            mixBowl = carriage.Root;
            carriage.Mount("mixlift",Vector3.zero);
            carriage.Mount("mixvalve",Vector3.zero);
            carriage.Mount("mixrim",Vector3.up*(BowlHeight-.035f)).localRotation = Quaternion.Euler(-90,0,0);
            Round(Cyl(mixBowl,SteelBright,.67f,.83f)).Put(Vector3.down*.053f,new Vector3(2.22f,.053f,2.22f));
            Round(GlassCyl(mixBowl,WithAlpha(GlassTint,.03f))).Put(Vector3.up*.81f,new Vector3(2.15f,.81f,2.15f)).T.name = "bowl_wall";
            Tube(carriage,new Vector3(.77f,0,0),new Vector3(.77f,-.22f,0),.134f);
            Tube(carriage,new Vector3(.77f,-.18f,0),new Vector3(TankX+.04f,-.18f,0),.117f);
            Tube(carriage,new Vector3(TankX,-.18f,0),new Vector3(TankX,OutletY,0),.133f);

            var cart = new MachineRig(g,"receiver");
            mixCart = cart.Root;
            cart.Mount("mixcart",Vector3.right*TankX);
            Round(GlassCyl(mixCart,WithAlpha(GlassTint,.03f))).Put(new Vector3(TankX,.35f,0),new Vector3(.972f,.166f,.972f));
            Round(Cyl(mixCart,Steel,.54f,.8f)).Put(new Vector3(TankX,.184f,0),new Vector3(1,.02f,1));
            var rim = cart.Mount("mixsmallrim",new Vector3(TankX,.516f,0));
            rim.localRotation = Quaternion.Euler(-90,0,0);
            mixFill = Round(Cyl(mixCart,CathodeBlack));
            mixFill.T.name = "receiver_fill";
            mixPour = Cyl(g,CathodeBlack);
            mixPour.T.name = "slurry_stream";

            mixLiquid = new BatchSkin(mixBowl,owner,"mix_liquid");
            mixHeap = new BatchSkin(mixBowl,owner,"powder_heap");
            mixGrains[0] = new GrainBatch(mixBowl,owner,"active_powder",1050);
            mixGrains[1] = new GrainBatch(mixBowl,owner,"carbon_powder",260);
            mixGrains[2] = new GrainBatch(mixBowl,owner,"binder_powder",160);
            mixGrains[3] = new GrainBatch(mixBowl,owner,"agglomeration",14);
            mixBubbles = Many(32,()=>Make(mixBowl,PrimitiveType.Sphere,new Color(.77f,.85f,.9f,.19f),.75f,0,true,6));
        }

        // 기본 원통은 각진 면이 보여서 옆면을 잘게 나눈 원통을 쓴다. 크기는 기본 원통과 같다.
        static Mesh RoundMesh(FoilLook owner)
        {
            const int sides = 72;
            var points = new Vector3[4*sides];
            var normals = new Vector3[4*sides];
            var indices = new int[6*sides+6*(sides-2)];
            int n = 0;
            for (int i=0;i<sides;i++)
            {
                float a = i*Mathf.PI*2/sides;
                var radial = new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                for (int k=0;k<4;k++)
                {
                    points[k*sides+i] = radial*.5f+(k%2==0 ? Vector3.down : Vector3.up);
                    normals[k*sides+i] = k<2 ? radial : k==2 ? Vector3.down : Vector3.up;
                }
                int j = (i+1)%sides;
                indices[n++]=i; indices[n++]=sides+i; indices[n++]=j;
                indices[n++]=j; indices[n++]=sides+i; indices[n++]=sides+j;
                if (i<1 || i>sides-2) continue;
                indices[n++]=2*sides; indices[n++]=2*sides+i; indices[n++]=2*sides+i+1;
                indices[n++]=3*sides; indices[n++]=3*sides+i+1; indices[n++]=3*sides+i;
            }
            var mesh = new Mesh { name="mix_round", vertices=points, normals=normals, triangles=indices };
            mesh.RecalculateBounds();
            owner.Own(mesh);
            return mesh;
        }

        void DrawMixerRig(string tag, float t, float rate, float mix, float drain, float level, Color slurry)
        {
            mixBowl.localPosition = Vector3.up*(MixerSeat-.31f*(1-Ease(Phase(mix,0,.15f))));
            // 배출구가 올라간 뒤에 이송 통이 그 아래로 들어온다.
            mixCart.localPosition = Vector3.right*(.71f*(1-Ease(Phase(mix,.15f,.48f))));
            // 한 바퀴에 자전 다섯 번. 교반이 끝난 뒤에는 마지막 자세를 유지한다.
            if (tag=="stir") mixSpin = Mathf.Repeat(Clock*rate*420f,1800f);
            else if (mix==0) mixSpin = 0;
            mixRotor.localRotation = Quaternion.Euler(0,mixSpin*.2f,0);
            for (int i=0;i<3;i++)
                mixTools[i].localRotation = Quaternion.Euler(0,i==2 ? mixSpin*3 : mixSpin+i*90,0);
            float vacuum = tag=="degas" ? t : tag=="discharge" ? 1-t : 0;
            mixNeedle.localRotation = Quaternion.Euler(0,0,118-236*vacuum);
            float surface = mixBowl.localPosition.y+level;
            mixJet.Put(new Vector3(-.68f,(2.53f+surface)*.5f,-.48f),
                If(tag=="solvent" && t<1,new Vector3(.067f,(2.53f-surface)*.5f,.067f)));
            float fill = .282f*drain;
            mixFill.Put(new Vector3(TankX,.204f+fill*.5f,0),new Vector3(.946f,fill*.5f,.946f)).Paint(slurry,SlurryGloss);
            float top = mixBowl.localPosition.y+OutletY, bottom = .204f+fill;
            mixPour.Put(new Vector3(TankX,(top+bottom)*.5f,0),
                If(tag=="discharge" && drain<1,new Vector3(.083f,(top-bottom)*.5f,.083f))).Paint(slurry,SlurryGloss);
        }

        // 가루 더미와 액체의 옆면, 윗면을 같은 원형 격자로 만든다.
        static P BatchPart(Transform parent, FoilLook owner, string name, Vector3[] points, int[] indices, out Mesh mesh)
        {
            var child = MachineRig.Child(parent,name);
            mesh = new Mesh { name=name };
            owner.Own(mesh);
            mesh.MarkDynamic();
            mesh.vertices = points;
            mesh.triangles = indices;
            child.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var part = new P { T=child, R=child.gameObject.AddComponent<MeshRenderer>() };
            part.R.sharedMaterial = Solid;
            return part;
        }

        sealed class BatchSkin
        {
            const int Sides = 64, Rings = 12;
            readonly Vector3[] points = new Vector3[1+Sides*(Rings+2)];
            readonly Mesh mesh;
            readonly P part;

            public BatchSkin(Transform parent, FoilLook owner, string name)
            {
                var indices = new int[Sides*(Rings*2+1)*3];
                int n = 0;
                for (int i=0;i<Sides;i++)
                {
                    int a = i+1, b = (i+1)%Sides+1;
                    indices[n++]=0; indices[n++]=b; indices[n++]=a;
                    for (int k=0;k<=Rings;k++,a+=Sides,b+=Sides)
                    {
                        if (k==Rings-1) continue;
                        indices[n++]=a; indices[n++]=b; indices[n++]=a+Sides;
                        indices[n++]=b; indices[n++]=b+Sides; indices[n++]=a+Sides;
                    }
                }
                part = BatchPart(parent,owner,name,points,indices,out mesh);
                part.R.sortingOrder=2;
            }

            public void Draw(float radius, float height, Color color, bool powder, float wave=0, float phase=0)
            {
                part.On = height>.001f;
                if (!part.On) return;
                points[0] = Vector3.up*(height-wave);
                for (int i=0;i<Sides;i++)
                {
                    float angle = i*Mathf.PI*2/Sides;
                    var radial = new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle))*radius;
                    int index = i+1;
                    for (int k=1;k<=Rings;k++,index+=Sides)
                    {
                        float r = (float)k/Rings;
                        float h = powder ? height*(1-.96f*r)*(.96f+.08f*Hash(index))
                            : height+wave*(r*r-1+.48f*Mathf.Sin(2*(angle+phase)+r*5)*r);
                        points[index] = radial*r+Vector3.up*h;
                    }
                    points[index] = points[index-Sides];
                    points[index+Sides] = radial;
                }
                mesh.vertices = points;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                var mat = color.a<1 ? Glass : Solid;
                if (part.R.sharedMaterial!=mat) part.R.sharedMaterial=mat;
                part.Paint(color,powder ? .14f : color.a<1 ? .79f : SlurryGloss);
            }
        }

        // 재료마다 메시 하나에 작은 알갱이를 모은다. 점과 삼각형은 처음 한 번만 준비한다.
        sealed class GrainBatch
        {
            static readonly int[] Faces = { 0,4,2, 0,2,5, 0,5,3, 0,3,4, 1,2,4, 1,5,2, 1,3,5, 1,4,3 };
            readonly P part;
            readonly Mesh mesh;
            readonly Vector3[] points;
            readonly Vector4[] seeds;
            readonly int[] indices;

            public GrainBatch(Transform parent, FoilLook owner, string name, int count)
            {
                seeds = new Vector4[count];
                points = new Vector3[6*count];
                indices = new int[Faces.Length*count];
                for (int i=0;i<count;i++)
                {
                    float key = i+count;
                    seeds[i] = new Vector4(Hash(key)*Mathf.PI*2,Mathf.Sqrt(Hash(key+48)),Hash(key+7),Hash(key+13));
                    for (int j=0;j<Faces.Length;j++) indices[i*Faces.Length+j] = 6*i+Faces[j];
                }
                part = BatchPart(parent,owner,name,points,indices,out mesh);
            }

            public void Draw(float powder, float height, float radius, float level, float mix, float angle,
                float inlet, Color color, bool lumps)
            {
                int count = lumps ? seeds.Length : Mathf.CeilToInt(seeds.Length*Mathf.Clamp01(powder/.875f));
                part.On = count>0 && (lumps ? mix>.5f && level>.08f : mix<.97f);
                if (!part.On) return;
                for (int i=0;i<count;i++)
                {
                    var s = seeds[i];
                    float fall = Phase(powder,.875f*i/seeds.Length,.875f*i/seeds.Length+.125f);
                    var from = new Vector3(.52f+.105f*(s.z-.5f),inlet,-.65f+.105f*(s.w-.5f));
                    var radial = new Vector3(Mathf.Cos(s.x),0,Mathf.Sin(s.x));
                    var pile = radial*(s.y*radius)+Vector3.up*(height*(1-.96f*s.y)+.016f*s.z);
                    var pos = Vector3.Lerp(from,pile,fall*fall);
                    float wet = Phase(level-pos.y,-.04f,.05f);
                    pos.y *= 1-.24f*wet;
                    float a = s.x-angle;
                    float r = lumps ? .96f : .97f*s.y;
                    var spread = new Vector3(r*Mathf.Cos(a),level*(lumps ? 1 : .22f+.79f*s.z),r*Mathf.Sin(a));
                    pos = Vector3.Lerp(pos,spread,lumps ? 1 : Phase(mix,0,.6f));
                    float size = lumps ? .045f+.026f*s.w : (.012f+.021f*s.w)*(1-.77f*mix)*(1-.15f*wet);
                    int k = i*6;
                    points[k] = pos+Vector3.up*size;
                    points[k+1] = pos-Vector3.up*size;
                    points[k+2] = pos+Vector3.right*size;
                    points[k+3] = pos-Vector3.right*size;
                    points[k+4] = pos+Vector3.forward*size;
                    points[k+5] = pos-Vector3.forward*size;
                }
                mesh.vertices = points;
                mesh.SetTriangles(indices,0,count*Faces.Length,0,false);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                part.Paint(color,.16f);
            }
        }

        void DrawBatch(bool cat, float powder, float mix, float bubbles, float level, bool lumps, Color slurry, string tag)
        {
            float angle = mixSpin*.2f*Mathf.Deg2Rad;
            float wave = tag=="stir" ? .066f*Bell(mix) : 0;
            float dark = Phase(mix,0,.54f);
            var tint = Color.Lerp(WithAlpha(Solvent,.22f),slurry,Mathf.Sqrt(dark));
            mixLiquid.Draw(1.048f,level,tint,false,wave,angle);
            float radius = .94f*Mathf.Sqrt(powder);
            float height = .69f*Mathf.Sqrt(powder)*(1-.33f*Mathf.Clamp01(level))*(1-Phase(mix,0,.61f));
            var active = cat ? new Color(.29f,.32f,.40f) : new Color(.42f,.42f,.44f);
            float wet = .54f*Mathf.Clamp01(level);
            mixHeap.Draw(radius,height,Color.Lerp(active,slurry,wet),true);
            float inlet = 2.53f-mixBowl.localPosition.y;
            for (int i=0;i<3;i++)
            {
                var color = i==0 ? active : i==1 ? CarbonBlack : Binder;
                mixGrains[i].Draw(powder,height,radius,level,mix,angle,inlet,Color.Lerp(color,slurry,wet),false);
            }
            mixGrains[3].Draw(powder,height,radius,level,lumps ? mix : 0,angle,inlet,Warn,true);
            // 통 안쪽 벽과 액면에서 기포가 올라오다 터진다.
            for (int i=0;i<mixBubbles.Length;i++)
            {
                float a = Hash(i+70)*Mathf.PI*2;
                float progress = Mathf.Repeat(Hash(i+72)+Clock*(tag=="degas" ? .57f : .17f),1);
                float r = i%3==0 ? .9f*Hash(i+71) : 1.052f;
                float fade = Phase(bubbles,i*.025f,i*.025f+.2f)*Bell(progress);
                float y = level*(i%3==0 ? .98f+.07f*progress : progress);
                float size = (.029f+.039f*Hash(i+73))*fade;
                mixBubbles[i].Put(new Vector3(Mathf.Cos(a)*r,y,Mathf.Sin(a)*r),Vector3.one*size);
            }
        }
    }
}
