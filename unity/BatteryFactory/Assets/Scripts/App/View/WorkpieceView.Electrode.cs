// 작업물 무대 — 전극 장면: 믹싱(가루 → 슬러리), 코팅·건조(호일 → 시트), 노칭·진공건조. (롤프레스·슬리팅은 WorkpieceView.Slit.cs)
// 시트는 왼쪽에서 오른쪽으로 흐르고, 설비를 지난 곳부터 모습이 바뀐다 (08_cell_build_view.md 8.4).
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // ── 믹싱: 가루 → 슬러리 ───────────────────────────

        void BuildMixing(Transform g)
        {
            StageLook.BuildLights(g);
            BuildMixerRig(g);
            StageLook.BindReflection(transform,g);
        }

        void DrawMixing(float[] e, bool cat, string tag, float t, VisualParams v)
        {
            float powder = e[(int)El.Powder], solvent = e[(int)El.Solvent], mix = e[(int)El.Mix];
            float bubbles = e[(int)El.Bubbles], drain = e[(int)El.Drain];
            bool lumps = v.ShowDefect && v.RiskId == "agglomeration";
            // 화면용 값. 고형분이 많을수록 용매가 적고 슬러리가 진하다.
            float level = Mathf.Lerp(1.04f,.80f,v.Thickness)*solvent*(1-drain);
            var slurry = Color.Lerp(CoatOf(cat),Color.black,.20f+.45f*v.Thickness);
            DrawMixerRig(tag,t,v.Rate,mix,drain,level,slurry);
            DrawBatch(cat,powder,mix,bubbles,level,lumps,slurry,tag);
            if (tag == "feed" && powder > .5f)
                Labels.Add(("활물질 + 도전재 + 바인더",new Vector3(0,1.44f,-.93f)));
            if (lumps && mix > .6f)
                Labels.Add(("덜 풀린 뭉침",new Vector3(0,mixBowl.localPosition.y+level,-1.04f)));
        }

        // ── 코팅·건조: 호일 → 젖은 시트 → 마른 시트 → 롤 ───

        readonly WebPath coPath = new WebPath();
        RibbonMesh coFoil, coWet, coDry;
        // 노즐의 세 구역과 관계없이 색과 반사 정도를 조금씩 바꾼다. 칸 수는 화면용 값이다.
        readonly DryingLayer[] coZones = new DryingLayer[48];
        P[] steam, cracks;

        static float CoatUnit(float um) => Mathf.Clamp(um * FoilLook.WebScale,.015f,.30f);

        // 각 구역의 양 끝 두께를 공통 함수로 구한다. 이음매에는 안쪽 벽을 만들지 않는다.
        sealed class DryingLayer
        {
            readonly Mesh mesh;
            readonly Vector3[] vertices = new Vector3[20];
            readonly Vector2[] uv = new Vector2[20];
            readonly P part;
            static readonly int[] Indices = { 0,1,2,2,1,3, 4,5,6,6,5,7, 8,9,10,10,9,11, 12,13,14,14,13,15, 16,17,18,18,17,19 };
            bool closed;

            public DryingLayer(Transform g, FoilLook owner)
            {
                var t = MachineRig.Child(g,"drying_layer");
                mesh = new Mesh { name = "drying_layer" };
                mesh.MarkDynamic();
                owner.Own(mesh);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                part = new P { T = t, R = t.gameObject.AddComponent<MeshRenderer>() };
                part.R.sharedMaterial = Solid;
                mesh.vertices = vertices;
                mesh.SetTriangles(Indices,0,24,0,false);
            }

            public void Draw(float x0, float x1, float y, float h0, float h1, float travel, Color color, float gloss, bool front, bool rear)
            {
                part.On = x1-x0 > .0001f;
                if (!part.On) return;
                if (closed != (front || rear))
                {
                    closed = front || rear;
                    mesh.SetTriangles(Indices,0,closed ? 30 : 24,0,false);
                }
                for (int i = 0; i < 2; i++)
                {
                    float x = i == 0 ? x0 : x1, h = i == 0 ? h0 : h1;
                    var low = new Vector3(x,y,-.66f);
                    var high = low+Vector3.up*h;
                    var back = Vector3.forward*1.32f;
                    int k = 2*i;
                    vertices[k] = vertices[k+9] = high;
                    vertices[k+1] = vertices[k+12] = high+back;
                    vertices[k+4] = vertices[k+13] = low+back;
                    vertices[k+5] = vertices[k+8] = low;
                    for (int j = 0; j < 16; j+=4)
                    {
                        uv[k+j] = new Vector2(x-travel,0);
                        uv[k+j+1] = new Vector2(x-travel,j < 8 ? 1.32f : h);
                    }
                }
                // 앞끝과 뒤끝이 건조로 안에 있을 때만 잘린 면을 닫는다.
                int end = front ? 2 : 0;
                vertices[16] = vertices[end+5];
                vertices[17] = vertices[end+(front ? 0 : 4)];
                vertices[18] = vertices[end+(front ? 4 : 0)];
                vertices[19] = vertices[end+1];
                uv[16] = Vector2.zero;
                uv[17] = Vector2.right;
                uv[18] = Vector2.up;
                uv[19] = Vector2.one;
                mesh.vertices = vertices;
                mesh.uv = uv;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                part.Paint(color,gloss);
            }
        }

        // 화면용 값. 띠를 따라 움직이는 밝기와 가장자리가 흐린 김을 처음에 한 번만 만든다.
        void BuildSurfaceMaps(Transform g, FoilLook owner)
        {
            var block = new MaterialPropertyBlock();
            var sheen = new Texture2D(128,1,TextureFormat.RGBA32,false,true)
                { name = "foil_sheen", wrapMode = TextureWrapMode.Repeat };
            owner.Own(sheen);
            for (int i = 0; i < sheen.width; i++)
            {
                float phase = 2*Mathf.PI*(i+.5f)/sheen.width;
                float light = .81f+.12f*Mathf.Cos(phase)+.065f*Mathf.Cos(3*phase+.6f);
                sheen.SetPixel(i,0,new Color(light,light,light,1));
            }
            sheen.Apply(false,true);
            // 띠의 가로 무늬 좌표에 이미 이동 거리가 반영된다.
            block.SetTexture("_BaseMap",sheen);
            coFoil.R.SetPropertyBlock(block);

            const int size = 32;
            var mist = new Texture2D(size,size,TextureFormat.RGBA32,false,true)
                { name = "steam_fade", wrapMode = TextureWrapMode.Clamp };
            owner.Own(mist);
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float u = (2*x+1f)/size-1, v = (2*y+1f)/size-1;
                    float a = Mathf.Max(0,1-u*u-v*v);
                    mist.SetPixel(x,y,new Color(1,1,1,a*a*a));
                }
            mist.Apply(false,true);
            steam = Many(16, () => Make(g,PrimitiveType.Quad,GlassTint,0,0,true,12));
            foreach (var puff in steam)
            {
                puff.T.name = "coating_steam";
                puff.R.GetPropertyBlock(block);
                block.SetTexture("_BaseMap",mist);
                puff.R.SetPropertyBlock(block);
            }
        }

        void BuildCoating(Transform g)
        {
            var owner = gameObject.AddComponent<FoilLook>();
            StageLook.BuildLights(g);
            BuildCoatingRig(g,owner);
            coFoil = new RibbonMesh(g,"coating_foil",StageFoil);
            coWet = new RibbonMesh(g,"coating_wet",Solid);
            coDry = new RibbonMesh(g,"coating_dry",StageCoat);
            owner.Own(coFoil.Mesh);
            owner.Own(coWet.Mesh);
            owner.Own(coDry.Mesh);
            for (int i = 0; i < coZones.Length; i++) coZones[i] = new DryingLayer(g,owner);
            BuildSurfaceMaps(g,owner);
            cracks = Many(10, () => Box(g,Warn));
            foreach (var mark in cracks) mark.T.name = "coating_crack";
            StageLook.BindReflection(transform,g);
        }

        void DrawCoating(float[] e, WorkpieceSpec w, bool cat, string tag, VisualParams v)
        {
            float foil = e[(int)El.Foil], coat = e[(int)El.Coat], dry = e[(int)El.Dry], gau = e[(int)El.Gauge], roll = e[(int)El.Roll];
            float metal = FoilLook.Coating(cat), dryH = w.DryUm(cat)*FoilLook.WebScale;
            // 양극 슬러리는 마른 전극과 같은 두께로 그린다 (화면용 값). 실제 두께 변화는 µm 글자로 알린다.
            float wetH = cat ? dryH : Mathf.Lerp(CoatUnit(w.WetUm(cat)),dryH,Phase(roll,0,.5f));
            float Height(float x) => Mathf.Lerp(wetH,dryH,Phase(x,OvenIn,OvenOut));

            // 화면용 값. 감긴 길이에 따라 단면 넓이가 바뀐다. 길의 기준은 호일 아래 면이다.
            float paid = foil*.18f + (coat+dry+gau)*.08f + .58f*Phase(roll,0,.35f);
            float left = Mathf.Sqrt(Mathf.Lerp(.46f*.46f,.135f*.135f,paid));
            float right = Mathf.Sqrt(Mathf.Lerp(.135f*.135f,.46f*.46f,roll));
            // 띠의 윗면이 롤의 겉면에 접한다. 감긴 구간은 롤이 그리므로 접점에서 띠를 끝낸다.
            float winding = Phase(roll,0,.15f);
            float skin = metal+dryH*winding;
            right = Mathf.Max(right,.12f+skin);
            coPath.BeginOnRoll(PayAxis,left-metal,-1,Mathf.PI*.95f)
                .ToRoll(coGuides[0].localPosition,.09f+metal,1)
                .ToRoll(coGuides[1].localPosition,.34f,-1);
            var dir = coPath.At(coPath.Length).Dir;
            coPath.Wrap(Mathf.Atan2(dir.y,dir.x));
            float start = coPath.Length;
            coPath.Line(DrawX-DieX).ToRoll(coGuides[5].localPosition,.15f,-1).ToRoll(TakeAxis,right-skin,-1);
            float release = coPath.LengthOf(0);
            float tail = Mathf.Lerp(release,coPath.Length,Phase(roll,.35f,1));
            float lead = Mathf.Lerp(release,coPath.Length,foil);
            float coated = start + Mathf.Lerp(DieX,OvenIn,coat)-DieX;
            coated = Mathf.Lerp(coated,start+OvenOut-DieX,dry);
            coated = Mathf.Lerp(coated,start+1.95f-DieX,gau);
            coated = Mathf.Lerp(coated,coPath.Length,winding);
            coated = Mathf.Min(lead,coated);
            float from = DieX+tail-start, to = DieX+coated-start;
            float used = coat*.35f+dry*.35f+gau*.15f+roll*.15f;
            DrawCoatingRolls(cat,v.Rate,left,right,roll,tail,lead,start);
            DrawCoatingRig(cat,tag,v,metal,wetH,dryH,used,foil,to);

            // 견인 롤을 지난 두 겹은 같은 간격으로 나눈다. 간격과 반사 정도는 화면용 값이다.
            const float step = .07f;
            coFoil.Shape(coPath,tail,lead,-.70f,.70f,new RibbonMesh.Layer { Lo=0, Hi=metal },coTravel,step);
            coFoil.Paint(FoilLook.Bare(cat),.81f,1);
            Color wetColor = FoilLook.Wet(cat), dryColor = FoilLook.Dry(cat);
            float moisture = 1-Phase(roll,0,.5f);
            coWet.Shape(coPath,Mathf.Max(tail,start),Mathf.Min(coated,start+OvenIn-DieX),-.66f,.66f,
                new RibbonMesh.Layer { Lo=metal, Hi=metal+wetH },coTravel);
            coWet.Paint(Color.Lerp(dryColor,wetColor,moisture),Mathf.Lerp(.12f,.92f,moisture),0);
            for (int i = 0; i < coZones.Length; i++)
            {
                float a = Mathf.Max(from,Mathf.Lerp(OvenIn,OvenOut,(float)i/coZones.Length));
                float b = Mathf.Min(to,Mathf.Lerp(OvenIn,OvenOut,(i+1f)/coZones.Length));
                float wet = moisture*(1-Phase((a+b)*.5f,OvenIn,OvenOut));
                coZones[i].Draw(a,b,WebY+metal,Height(a),Height(b),coTravel,Color.Lerp(dryColor,wetColor,wet),Mathf.Lerp(.12f,.92f,wet),
                    b == to && to <= OvenOut, a == from && from >= OvenIn);
            }
            coDry.Shape(coPath,Mathf.Max(tail,start+OvenOut-DieX),coated,-.66f,.66f,
                new RibbonMesh.Layer { Lo=metal, Hi=metal+dryH },coTravel,step);
            coDry.Paint(dryColor,.12f,0);

            for (int i = 0; i < steam.Length; i++)
            {
                float x = Mathf.Lerp(OvenIn,OvenOut-.2f,Hash(i+3));
                float up = Mathf.Repeat(Hash(i+5)+Clock*.7f,1);
                float h = Height(x);
                float y = WebY+metal+h+up*Mathf.Max(.02f,.52f-h);
                float fade = Phase(up,0,.10f)*(1-up)*(1-up);
                steam[i].Put(new Vector3(x,y,(Hash(i+6)-.5f)*1.18f),If(tag=="dry" && x<to,
                    new Vector3(.048f,.084f,1f)*(.7f+.5f*up))).Paint(new Color(.86f,.91f,1,.14f*fade),0);
                steam[i].T.rotation = cam.transform.rotation;
            }
            bool cracked = v.ShowDefect && (v.RiskId == "coating_crack" || v.RiskId == "binder_migration");
            for (int i = 0; i < cracks.Length; i++)
            {
                float x = Mathf.Lerp(OvenIn+1.2f,1.98f,(i+.5f)/cracks.Length);
                cracks[i].Put(new Vector3(x,WebY+metal+Height(x)+.003f,Hash(i+40)-.5f),
                    If(cracked && x<to && x>from,new Vector3(.018f,.01f,.30f))).Rot(0,60*(Hash(i+41)-.5f),0);
            }
            if (tag == "unwind" && foil > .3f) Labels.Add(("아직 빈 호일",(Vector3)coPath.At(Mathf.Min(start,lead-.06f)).Pos+Vector3.back*.71f));
            if (tag == "die" && coat > .3f) Labels.Add(("젖은 코팅",new Vector3(DieX+.29f*coat,WebY+metal+wetH,-.67f)));
            if (tag == "dry")
            {
                Labels.Add((cat ? "젖음" : "젖음 (두꺼움)",new Vector3(-1.15f,WebY+metal+wetH,-.67f)));
                if (dry > .8f) Labels.Add((cat ? "마름" : "마름 (얇음)",new Vector3(to-.1f,WebY+metal+Height(to-.1f),-.67f)));
            }
            if (tag == "gauge" && cracked) Labels.Add(("갈라진 자리",new Vector3(1.4f,WebY+metal+dryH,-.4f)));
        }

        // ── 노칭·진공건조: 시트 → 낱장 전극 ───────────────

        const int NotchPieces = 4;
        P[] ndCoat, ndFoil, ndTab, ndScrapL, ndScrapR, ndTrays, droplets;
        P ndCutter, ndBeam, ndDome, ndPump;

        static P FoilPlate(Transform g)
        {
            var p = Box(g,Alu,.82f,1f);
            p.R.sharedMaterial = StageFoil;
            return p;
        }

        void BuildNotch(Transform g)
        {
            BuildNdFrame(g);
            int n = NotchPieces * 2;
            ndCoat = Many(2*n, () => Box(g, CathodeBlack));
            ndFoil = Many(n, () => FoilPlate(g));
            ndTab = Many(n, () => FoilPlate(g));
            ndScrapL = Many(n, () => FoilPlate(g));
            ndScrapR = Many(n, () => FoilPlate(g));
            ndTrays = Many(2, () => Stock(g,"sheetTray",DarkSteel));
            ndBeam = GlassBox(laserFrame.Root, new Color(1f,.2f,.15f,.85f),13);
            droplets = Many(40, () => Make(g,PrimitiveType.Sphere,new Color(.57f,.81f,1,.54f),.7f,0,true,14));
            for (int i=0;i<n;i++)
            {
                ndCoat[i*2].T.name = "sheetFace";
                ndCoat[i*2+1].T.name = "sheetBack";
                ndTab[i].T.name = "sheetTab";
                ndScrapL[i].T.name = ndScrapR[i].T.name = "offcut";
            }
        }

        void DrawNotch(WorkpieceState s, WorkpieceSpec w, string tag, float t, VisualParams v)
        {
            float strip = s[Ce.Strip], notch = s[Ce.Notch], slice = s[Ce.Slice], sheets = s[Ce.Sheets], dried = s[Ce.Dried];
            float pw = Mathf.Max(0.36f, w.SheetW * 0.0066f), ph = Mathf.Clamp(w.SheetH * 0.0055f, 0.5f, 1.6f);
            const float margin = 0.3f, th = 0.05f, trayX = 2.3f;
            float total = pw * NotchPieces;
            float slide = Mathf.Lerp(-5.2f, 0f, Ease(strip)) - 0.6f;
            // 한 장 = 한 사이클. piece i의 사이클 위상 = notch·N − i (0 미만이면 아직, 1 이상이면 다 자름)
            float head = notch * NotchPieces;
            float frontZ = -ph * 0.5f - 0.1f, backZ = 0.25f + ph * 0.5f;
            for (int row = 0; row < 2; row++)
            {
                bool cat = row == 0;
                float z0 = cat ? frontZ : backZ;
                float big = cat ? 1f : 1.03f;   // 음극이 조금 큼 (오버행)
                float start = -.6f-total*.5f-.44f;
                for (int i = 0; i < NotchPieces; i++)
                {
                    int k = row * NotchPieces + i;
                    float x = slide - total * 0.5f + pw * (i + 0.5f);
                    float q = head - i;
                    // 낱장 이송: 오른쪽 것부터 들려서 트레이에 쌓인다
                    int turn = NotchPieces - 1 - i;
                    float mv = Ease(Phase(sheets, (float)turn / NotchPieces, (turn + 1f) / NotchPieces));
                    var pos = Vector3.Lerp(new Vector3(x, 0.06f, z0), new Vector3(trayX, 0.07f + turn * (th + 0.03f), z0), mv) + Vector3.up * (0.7f * Bell(mv));
                    // 이어져 있다가 낱장 자르기에서 칼날 폭만큼 벌어진다
                    float cw = (pw - 0.035f * slice) * big;
                    if (tag=="feed")
                    {
                        float hidden = Mathf.Clamp(start-(x-cw*.5f),0,cw);
                        cw -= hidden;
                        pos.x += hidden*.5f;
                        if (cw<.001f)
                        {
                            ndCoat[2*k].Hide(); ndCoat[2*k+1].Hide(); ndFoil[k].Hide();
                            ndTab[k].Hide(); ndScrapL[k].Hide(); ndScrapR[k].Hide();
                            continue;
                        }
                    }
                    const float layer = (th-FoilLook.Sheet)*.5f;
                    var rise = Vector3.up*((layer+FoilLook.Sheet)*.5f);
                    var coatSize = new Vector3(cw,layer,ph*big);
                    ndCoat[k*2].Put(pos+rise,coatSize).Paint(FoilLook.Dry(cat),.4f);
                    ndCoat[k*2+1].Put(pos-rise,coatSize).Paint(FoilLook.Dry(cat),.4f);
                    ndFoil[k].Put(pos, new Vector3(cw + 0.006f, FoilLook.Sheet, ph * big + 0.006f)).Paint(FoilLook.Metal(cat), .82f, 1f);
                    // 탭은 남고 양옆 조각은 떨어진다
                    float tabW = pw * TabWidth, tabX = 0f, side = TabSide(cat);   // 양방향 셀: 탭이 서로 반대쪽
                    float edgeZ = side * (ph * big * 0.5f + .003f + margin * 0.5f);
                    ndTab[k].Put(pos + new Vector3(tabX, 0, edgeZ), new Vector3(tabW, FoilLook.Sheet, margin)).Paint(FoilLook.Metal(cat), .82f, 1f);
                    float lw = pw * 0.5f + tabX - tabW * 0.5f, rw = pw * 0.5f - tabX - tabW * 0.5f;
                    if (tag=="feed")
                    {
                        float a = Mathf.Max(start,x-pw*.5f), b0 = x+pw*.5f;
                        ndTab[k].Span(a,b0,.06f-FoilLook.Sheet*.5f,FoilLook.Sheet,z0+edgeZ,margin);
                        ndScrapL[k].Hide(); ndScrapR[k].Hide();
                        continue;
                    }
                    float drop = q >= 1f ? 1f : Phase(q, 0.58f, 1f);
                    float keep = 1f - Phase(drop, 0.6f, 1f);
                    var fall = new Vector3(0, .087f*Bell(drop)-.60f*drop*drop, .5f*drop*side);
                    var b = new Vector3(x, 0.06f, z0 + edgeZ) + fall;
                    ndScrapL[k].Put(b + Vector3.right * (-pw * 0.5f + lw * 0.5f), new Vector3(lw, FoilLook.Sheet, margin) * keep).Rot(drop * 70f * side, 0, drop * -25f).Paint(FoilLook.Metal(cat), .82f, 1f);
                    ndScrapR[k].Put(b + Vector3.right * (pw * 0.5f - rw * 0.5f), new Vector3(rw, FoilLook.Sheet, margin) * keep).Rot(drop * 60f * side, 0, drop * 30f).Paint(FoilLook.Metal(cat), .82f, 1f);
                }
            }
            int at = Mathf.Min(NotchPieces - 1, Mathf.FloorToInt(head));
            float cq = Mathf.Clamp01(head - at), midZ = (frontZ + backZ) * 0.5f;
            float cx = slide - total * 0.5f + pw * (at + 0.5f);
            // 금형: 사이클대로 내려와 닿는 순간 자른다 · 레이저: 빔이 칸을 가로질러 탭 윤곽을 따라감
            float punch = 1f - MachineCycle.Tool01("notching", Mathf.Min(cq, 0.9999f));
            float trace = Phase(cq, 0.35f, 0.6f);
            if (tag == "cut")
            {
                punch = 1f - MachineCycle.Tool01("notching", Mathf.Min(t, 0.9999f));
                if (slice > 0.5f) Labels.Add(("한 장씩 떨어진 전극", new Vector3(slide, 0.3f, frontZ)));
            }
            DrawNdFrame(tag,pw,ph,slide,sheets,frontZ,backZ,cx,trace,
                tag == "cut" ? punch : Mathf.Clamp01((punch-.15f)/.85f),dried,v);
            for (int i = 0; i < droplets.Length; i++)
            {
                float from = i * 0.8f / droplets.Length;
                float gone = Phase(dried, from, from + 0.2f);
                var b = new Vector3(trayX + (Hash(i) - 0.5f) * pw, 0.4f, (Hash(i + 1.5f) - 0.5f) * ph + (i % 2 == 0 ? frontZ : backZ));
                droplets[i].Put(b + new Vector3(gone * 0.5f, gone * 0.8f, 0), If(tag == "dry" && gone < 1f, Vector3.one * (0.043f * (1f - gone * 0.7f))));
            }
            if (tag == "feed" && strip > 0.7f || tag == "notch")
            {
                Labels.Add(("양극 시트 (알루미늄)", new Vector3(slide, 0.12f, frontZ - ph * 0.5f - 0.35f)));
                Labels.Add(("음극 시트 (구리)", new Vector3(slide, 0.12f, backZ + ph * 0.5f + 0.35f)));
            }
            if (tag == "transfer" && sheets > 0.5f) Labels.Add(("탭이 달린 낱장", new Vector3(trayX, 0.5f, frontZ)));
            if (tag == "dry" && dried < 0.8f) Labels.Add(("빠져나가는 수분", new Vector3(trayX, 1.3f, midZ)));
        }
    }
}
