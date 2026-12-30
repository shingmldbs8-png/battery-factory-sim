// 작업물 무대 — 조립·활성화 장면(적층, 파우치, 주액, 포메이션, 에이징·디개싱)과 완성품 보기.
// 셀의 가로·세로는 계산 결과(mm)를 같은 비율로 줄인 것, 두께는 제작 장면에서만 과장한다 (08_cell_build_view.md 8.4).
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>가장자리는 평평하고 가운데가 볼록한 얇은 필름 (파우치 한 장).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    internal sealed class FilmMesh
    {
        readonly int nx, nz;
        readonly Vector3[] verts;
        readonly Mesh mesh;
        Vector4 key = new Vector4(float.NaN, 0, 0, 0);
        float key2;
        public readonly Transform T;
        public readonly MeshRenderer R;
        static MaterialPropertyBlock mpb;

        public FilmMesh(Transform parent, string name, Material mat, int nx = 36, int nz = 64)
        {
            this.nx = nx;
            this.nz = nz;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            T = go.transform;
            R = go.AddComponent<MeshRenderer>();
            R.sharedMaterial = mat;
            mesh = new Mesh { name = name };
            mesh.MarkDynamic();
            verts = new Vector3[(nx + 1) * (nz + 1)];
            var tris = new int[nx * nz * 6];
            int k = 0;
            for (int z = 0; z < nz; z++)
            for (int x = 0; x < nx; x++)
            {
                int a = z * (nx + 1) + x, b = a + 1, c = a + nx + 1, d = c + 1;
                tris[k++] = a; tris[k++] = c; tris[k++] = b;
                tris[k++] = b; tris[k++] = c; tris[k++] = d;
            }
            mesh.vertices = verts;
            mesh.triangles = tris;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>x0~x1, z0~z1 범위의 필름. height(x, z)가 볼록한 높이. k1·k2가 그대로면 다시 만들지 않는다.</summary>
        public void Shape(Vector4 k1, float k2, float x0, float x1, float z0, float z1, System.Func<float, float, float> height)
        {
            if (key == k1 && Mathf.Approximately(key2, k2)) return;
            key = k1;
            key2 = k2;
            for (int z = 0; z <= nz; z++)
            for (int x = 0; x <= nx; x++)
            {
                float px = Mathf.Lerp(x0, x1, (float)x / nx), pz = Mathf.Lerp(z0, z1, (float)z / nz);
                verts[z * (nx + 1) + x] = new Vector3(px, height(px, pz), pz);
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        public void Paint(Material mat, Color c, int order, float smooth = 0.62f)
        {
            if (mat != null && R.sharedMaterial != mat) R.sharedMaterial = mat;
            R.sortingOrder = order;
            R.shadowCastingMode = c.a < 1f ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            R.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", c);
            mpb.SetColor("_Color", c);
            mpb.SetFloat("_Smoothness", smooth);
            mpb.SetFloat("_Metallic", 0.25f);
            R.SetPropertyBlock(mpb);
        }

        public Mesh Mesh => mesh;

        public bool On { set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }

        public void Dispose() => FactoryLine.Kill(mesh);
    }

    public sealed partial class WorkpieceView
    {
        /// <summary>mm → 무대 단위 (셀 장면·완성품).</summary>
        public const float CellScale = 0.012f;
        const float SheetScale = 0.0085f;
        static float SheetLen(WorkpieceSpec w) => w.SheetH * SheetScale;

        /// <summary>양방향 셀: 양극 탭은 앞쪽(-z) 끝, 음극 탭은 뒤쪽(+z) 끝.</summary>
        internal static float TabSide(bool cathode) => cathode ? -1f : 1f;
        /// <summary>탭 폭 (전극 폭 대비). 한쪽 끝을 혼자 쓰므로 가운데에 넓게 둔다.</summary>
        const float TabWidth = 0.42f;

        static Color LayerColor(CellLayers.Kind k) =>
            k == CellLayers.Kind.Cathode ? CathodeBlack : k == CellLayers.Kind.Anode ? new Color(0.30f, 0.29f, 0.30f) : Separator;

        // ── 적층: 낱장 → 스택 ─────────────────────────────

        const int MaxLayers = 4 * 9 + 1;
        P[] stLayer, stFoil, stTab, stFold, stLead;
        P stRollA, stRollB, stSepRoll, stSepWeb, stPress, stMark, stKnife, stSepTail;
        readonly List<CellLayers.Kind>[] stackOrders = new List<CellLayers.Kind>[10];
        Transform stackShell;

        void BuildStack(Transform g)
        {
            stackShell = new MachineRig(g,"stackBase").Mount("pzbase",Vector3.zero);
            BuildLamFrame(g);
            BuildStackFrame(g);
            BuildHot(g);
            BuildWeldFrame(g);
            for (int i=1;i<stackOrders.Length;i++) stackOrders[i] = CellLayers.Order(i);
            stLayer = Many(MaxLayers, () => Box(g,PzFilm));
            stFoil = Many(MaxLayers, () => FoilPlate(g));
            stTab = Many(MaxLayers, () => FoilPlate(g));
            stFold = Many(MaxLayers, () => Box(g,PzFilm));
            stLead = Many(2, () => FoilPlate(weldFrame.Root));
            for (int i=0;i<MaxLayers;i++)
            {
                stLayer[i].T.name = "layer";
                stTab[i].T.name = "tab";
            }
            stRollA = Stock(lamFrame.Root,"upperRoll",SteelBright,false,true);
            stRollB = Stock(lamFrame.Root,"lowerRoll",SteelBright,false,true);
            stSepRoll = Cyl(zigFrame.Root,PzFilm);
            stSepWeb = Box(zigFrame.Root,PzFilm);
            stSepWeb.T.name = "foldWeb";
            stPress = Stock(hotFrame.Root,"upperHeat",SteelBright);
            stMark = Box(g,Warn);
            stMark.T.name = "offsetMark";
            stKnife = Stock(lamFrame.Root,"blade",SteelBright);
            stSepTail = Box(lamFrame.Root,PzFilm);
            stSepTail.T.name = "sepTail";
            BuildWeld(weldFrame.Root);
        }

        void DrawStack(WorkpieceState s, WorkpieceSpec w, bool azs, string tag, float t, VisualParams v)
        {
            var order = stackOrders[w.ShownCathodes];
            int n = order.Count;
            float lami = s[Ce.Lami], stack = s[Ce.Stack], comp = s[Ce.Compress], tabs = s[Ce.Tabs];
            float sw = w.SheetW * SheetScale, sh = SheetLen(w), oh = Mathf.Max(0.02f, w.OverhangMm * 0.03f);
            const float eh = 0.046f, ph = 0.014f, baseY = 0.07f;
            float squeeze = 1f - 0.28f * comp;
            // 라미·스택은 먼저 붙인 단위 셀(음극·분리막·양극·분리막) 위에 쌓는다
            int pre = azs ? 0 : Mathf.Min(4, n);
            float placed = azs ? stack * n : pre + stack * (n - pre);
            string bad = w.Defect(w.Method);
            float y = baseY, topY = baseY, surface = baseY;
            float midY = baseY + 0.5f * squeeze * (order.Count * 0.004f + 0.5f * (n - 1) * ph + 0.5f * (n + 1) * eh);
            int falling = -1;
            Vector3 fallPos = Vector3.zero;
            for (int i = 0; i < MaxLayers; i++)
            {
                if (i >= n) { stLayer[i].Hide(); stFoil[i].Hide(); stTab[i].Hide(); stFold[i].Hide(); continue; }
                var kind = order[i];
                bool sep = kind == CellLayers.Kind.Separator, cat = kind == CellLayers.Kind.Cathode;
                float h = (sep ? ph : eh) * squeeze;
                float p = Mathf.Clamp01(placed - i);
                float cy = y + h * 0.5f;
                y += h + 0.004f * squeeze;
                if (p <= 0f) { stLayer[i].Hide(); stFoil[i].Hide(); stTab[i].Hide(); stFold[i].Hide(); continue; }
                topY = y;
                // 정렬 공차만큼 층이 어긋난다 (과장)
                float off = sep ? 0f : (Hash(i + 60) - 0.5f) * 2f * Mathf.Min(0.16f, w.TolMm * 0.13f);
                var pos = new Vector3(off, cy, 0);
                if (!azs && i < pre && tag == "lami")
                {
                    // 롤러가 지나가며 벌어진 네 겹이 붙는다
                    pos.y = cy + i * 0.22f * (1f - Ease(lami));
                }
                else if (p < 1f)
                {
                    if (azs && sep) pos.y += 0.22f * (1f - Ease(p));
                    else
                    {
                        // 매거진에서 집어 올려 옆으로 옮기고 내려놓는다
                        float rest = StockTop + h * 0.5f, high = Mathf.Max(cy, rest) + 0.4f;
                        pos.x = Mathf.Lerp(StockSide(azs, kind) * StockX, off, Ease(Phase(p, 0.15f, 0.7f)));
                        pos.y = Mathf.Lerp(Mathf.Lerp(rest, high, Ease(Phase(p, 0f, 0.3f))), cy, Ease(Phase(p, 0.65f, 1f)));
                    }
                    falling = i;
                    fallPos = pos;
                }
                float lw = sw + (cat ? 0f : oh * 2f) + (sep ? oh * 2f : 0f), ll = sh + (cat ? 0f : oh * 2f) + (sep ? oh * 2f : 0f);
                surface = pos.y+h*.5f;
                float wide = lw;
                if (azs && sep && p < 1f)
                {
                    // 접기 롤이 지나간 데까지만 분리막이 깔린다
                    float back = -FoldSide(i) * lw * 0.5f, lead = Mathf.Clamp(HeadSide(i, p) * FoldReach(lw), -lw * 0.5f, lw * 0.5f);
                    wide = Mathf.Max(0.002f, Mathf.Abs(lead - back));
                    pos.x = (lead + back) * 0.5f;
                }
                stLayer[i].Put(pos, new Vector3(wide, h, ll)).Paint(sep ? PzFilm : FoilLook.Dry(cat), sep ? 0.1f : 0.4f);
                stFoil[i].Put(pos, If(!sep, new Vector3(lw + 0.005f, FoilLook.Stack(h), ll + 0.005f))).Paint(FoilLook.Metal(cat),.82f,1);
                // 탭: 정렬 전에는 들쭉날쭉
                float jitter = (1f - tabs) * (Hash(i + 80) - 0.5f) * 0.12f;
                // 탭 모으기: 바깥 끝이 가운데 높이로 모인다
                float bend = tabs > 0f ? Mathf.Atan2(midY - cy, 0.30f) * Mathf.Rad2Deg * Ease(tabs) : 0f, ts = TabSide(cat);
                var tip = new Vector3(0, Mathf.Sin(bend * Mathf.Deg2Rad), Mathf.Cos(bend * Mathf.Deg2Rad) * ts);
                stTab[i].Put(pos + new Vector3(jitter, 0, ts * ll * 0.5f) + tip * 0.15f, If(!sep, new Vector3(sw * TabWidth, FoilLook.Stack(h), 0.32f))).Rot(-bend * ts, 0, 0).Paint(FoilLook.Metal(cat),.82f,1);
                // AZS: 분리막이 좌우로 번갈아 꺾여 Z자로 이어진다
                bool fold = azs && sep && p >= 1f && i + 2 < n && placed > i + 1.5f;
                float side = FoldSide(i);
                float span = (eh + ph) * squeeze + 0.008f;
                stFold[i].Put(new Vector3(side * lw * 0.5f, cy + span * 0.5f, 0), If(fold, new Vector3(0.014f, span + ph, ll))).Paint(PzFilm, 0.1f);
            }

            bool arm = falling >= 0 && (tag == "stack" || tag == "fold");
            bool sepFalling = arm && azs && order[falling] == CellLayers.Kind.Separator;
            bool piling = tag=="stack" || tag=="fold";
            bool welding = tag=="gather" || tag=="lead";
            stackShell.localRotation = Quaternion.Euler(0,welding ? -90 : tag=="lami" ? -38 : -12,0);
            stackFrame.Show(piling);
            if (!piling) zigFrame.Show(false);
            hotFrame.Show(tag=="press");
            weldFrame.Show(welding);
            lamFrame.Show(tag=="lami");
            if (piling)
            {
                float fixedTop = falling>=0 ? topY-(order[falling]==CellLayers.Kind.Separator ? ph : eh)-.004f : topY;
                int turn = Mathf.Min(n,Mathf.FloorToInt(placed));
                DrawPiling(sw,sh,oh,fixedTop,new Vector3(fallPos.x,surface,0),order,turn,pre,placed-turn,
                    azs,sepFalling,fallPos,1.48f+.136f*w.ShownCathodes);
            }

            bool rolling = tag == "lami";
            var hot = FactoryLine.HeatColor(v.Heat);
            // 라미 칼: 롤을 지난 뒤 이어진 분리막 띠를 잘라 단위 셀 하나로 (라미 사이클)
            float lph = Mathf.Min(t, 0.9999f), knifeDown = rolling ? MachineCycle.Tool01("lami", lph) : 0f, sepCut = MachineCycle.DeformOnce("lami", t);
            // 롤이 지나간 반대쪽(들어오는 쪽) 끝에서 다음 단위 셀로 이어진 분리막을 자른다
            float edgeZ = -(sh * 0.5f + oh * 2f + 0.06f);
            if (rolling)
            {
                float edge = sh*.5f+oh*2;
                DrawLam(sw,sh,oh,Mathf.Lerp(-edge,edge,t),surface,edgeZ,knifeDown,hot);
            }
            float away = Phase(t, 0.8f, 1f);
            stSepTail.Put(new Vector3(0, baseY + 0.01f, edgeZ - 0.45f - 0.1f * sepCut - 0.8f * away), If(rolling && away < 1f, new Vector3(sw + oh * 4f, 0.012f, 0.9f))).Paint(PzFilm, 0.1f);
            float down = tag == "press" ? Phase(t, 0f, 0.3f) * (1f - Phase(t, 0.85f, 1f)) : 0f;
            if (tag=="press") DrawHot(sw,sh,surface,down,hot,1.46f+.136f*w.ShownCathodes);

            bool shifted = (bad == "misalignment" || bad == "short_circuit" || bad == "lithium_plating") && placed > n * 0.4f;
            stMark.Put(new Vector3(sw * 0.5f + 0.2f, (topY + baseY) * 0.5f, -sh * 0.5f), If(shifted, new Vector3(0.03f, topY - baseY, 0.03f)));
            if (shifted) Labels.Add(("층이 어긋남", new Vector3(sw * 0.5f + 0.2f, topY + 0.05f, -sh * 0.5f)));

            if (rolling)
            {
                Labels.Add(("음극 · 분리막 · 양극 · 분리막", new Vector3(0, baseY + 0.8f, -sh * 0.5f)));
                if (sepCut > 0f) Labels.Add(("칼이 분리막을 잘라 단위 셀로", new Vector3(0, baseY + 0.35f, edgeZ - 0.3f)));
            }
            else if (arm)
                Labels.Add((order[falling] == CellLayers.Kind.Cathode ? "양극" : order[falling] == CellLayers.Kind.Anode ? "음극" : "분리막", fallPos + new Vector3(0, 0.12f, -sh * 0.4f)));
            if (welding) DrawWeld(s, w, tag, sw, sh, midY, v);
            if (tag == "gather" && tabs > 0.4f)
            {
                Labels.Add(("양극 탭", new Vector3(0, topY * 0.5f, TabSide(true) * (sh * 0.5f + 0.5f))));
                Labels.Add(("음극 탭", new Vector3(0, topY * 0.5f, TabSide(false) * (sh * 0.5f + 0.5f))));
            }
        }

        // ── 파우치 셀: 실링 → 주액 → 포메이션 → 에이징 ─────

        const int WetX = 10, WetZ = 16, PackCathodes = 3;
        /// <summary>확대 그림과 그래프·검사 부품은 원통형 장면이 빌려 쓴다 (WorkpieceView.CylinderCell.cs).</summary>
        Transform cellRoot, packRoot, bagRoot, microRoot, extrasRoot;
        FilmMesh upper, lower, bagUp, bagLow;
        P[] packLayer, leads, seals, bagSeals, wetTiles, air, gasBalls, clamps, lamps, fillDrops;
        P punch, nozzle, bagLiquid, tray, needle, knife, seal4;
        float microMix;

        // 반사를 붙일 때 두 묶음 밖에 둔다. 먼저 들어온 형식이 한 번만 만든다.
        void EnsureCellShared()
        {
            if (microRoot != null) return;
            var home = MachineRig.Child(root,"shared");
            home.gameObject.SetActive(false);
            BuildMicro(home);
            extrasRoot = MachineRig.Child(home,"그래프·검사 부품");
            BuildExtras(extrasRoot);
        }

        readonly List<CellLayers.Kind>[] packOrders = new List<CellLayers.Kind>[PackCathodes+1];
        void BuildCell(Transform g)
        {
            for (int i=0;i<=PackCathodes;i++) packOrders[i] = CellLayers.Order(i);
            cellRoot = new GameObject("셀").transform;
            cellRoot.SetParent(g, false);
            packRoot = new GameObject("스택").transform;
            packRoot.SetParent(cellRoot, false);
            bagRoot = new GameObject("가스 주머니").transform;
            bagRoot.SetParent(cellRoot, false);
            lower = new FilmMesh(cellRoot, "아래 필름", Film);
            upper = new FilmMesh(cellRoot, "위 필름", Film);
            bagLow = new FilmMesh(bagRoot, "주머니 아래", Film, 16, 40);
            bagUp = new FilmMesh(bagRoot, "주머니 위", Film, 16, 40);
            packLayer = Many(4 * PackCathodes + 1, () => Box(packRoot, Separator));
            leads = Many(2, () => FoilPlate(packRoot));
            seals = Many(3, () => Box(cellRoot, Steel, 0.4f));
            seal4 = Box(cellRoot, Steel, 0.4f);
            bagSeals = Many(3, () => Box(bagRoot, Steel, 0.4f));
            wetTiles = Many(WetX * WetZ, () => Box(cellRoot, Liquid, 0.9f));
            air = Many(24, () => Ball(cellRoot, Color.white, 0.5f));
            gasBalls = Many(30, () => Make(g, PrimitiveType.Sphere, new Color(1, 1, 1, 0.5f), 0.2f, 0f, true, 14));
            fillDrops = Many(8, () => Ball(g, Liquid, 0.9f));
            bagLiquid = Make(bagRoot, PrimitiveType.Sphere, WithAlpha(Liquid, 0.8f), 0.9f, 0f, true, 3);
            foreach (var layer in packLayer) layer.T.name = "packLayer";
            foreach (var lead in leads) lead.T.name = "cellLead";
            foreach (var tile in wetTiles) tile.T.name = "wetTile";
            for (int i=0;i<3;i++) seals[i].T.name = "seam"+i;
            seal4.T.name = "seam3";
            punch = Stock(g,"cupPunch",SteelBright);
            nozzle = Stock(g,"fillTip",SteelBright,false,true);
            tray = Stock(g,"cellTray",PzInk,true);
            clamps = Many(2, () => Stock(g,"insulation",PzInk,true));
            lamps = Many(6, () => Stock(g,"chargeLight",PzInk,true));
            needle = Stock(g,"gasNeedle",SteelBright,false,true);
            knife = Stock(g,"trimKnife",SteelBright);
            BuildCellRigs(g);
        }

        /// <summary>선반이나 벨트로 옮긴 거리. 무대 원점이 설비 안의 제자리다 (화면용 값).</summary>
        static Vector3 CellSlide(WorkpieceState s, string kind, float W, float L)
        {
            if (kind == "trimming") return Vector3.left * (OutfeedStep(W) * Ease(s[Ce.Exit]));
            if (kind != "wetting" && kind != "hot_aging" && kind != "rt_aging") return Vector3.zero;
            float into = 1f - Ease(s[Ce.Shelf]), side = 0f;
            if (kind == "rt_aging")
            {
                // 따뜻한 방에서 앞으로 나와 옆으로 간 뒤 상온 선반으로 들어간다
                float r = s[Ce.Room];
                into = Mathf.Max(into, Ease(Phase(r, 0f, 0.34f)) - Ease(Phase(r, 0.66f, 1f)));
                side = WarmStep(W) * (1f - Ease(Phase(r, 0.34f, 0.66f)));
            }
            return new Vector3(side, 0, -DockStep(L) * into);
        }

        static float DockStep(float length) => length + 0.95f;
        static float WarmStep(float width) => 1.5f * width + 0.64f;
        static float OutfeedStep(float width) => width + 0.35f;

        static float CellThick(WorkpieceSpec w) => Mathf.Clamp(w.CellT * CellScale * 2.2f, 0.07f, 0.62f);

        /// <summary>전극이 들어가는 컵 영역 안에서만 볼록한 높이.</summary>
        static float CupHeight(float x, float z, float halfW, float z0, float z1, float h)
        {
            float bev = Mathf.Clamp(h * 1.2f, 0.05f, 0.14f);
            float d = Mathf.Min(Mathf.Min(halfW - Mathf.Abs(x), z - z0), z1 - z);
            return h * Ease(Mathf.Clamp01(d / bev));
        }

        /// <param name="fold">양옆 실링을 접어 올린 정도 (0 ~ 1). 접은 만큼 평평한 폭이 줄고, 접힌 띠는 따로 그린다.</param>
        static void ShapeShell(FilmMesh m, WorkpieceSpec w, float half, float sign, float fold = 0f)
        {
            float W = w.CellW * CellScale, L = w.CellL * CellScale, seal = w.SealMm * CellScale;
            float z1 = L * 0.5f - seal - w.TabSpaceMm * CellScale, z0 = -z1;   // 탭 공간이 양쪽 끝에 있다
            float x1 = W * 0.5f - seal * 0.96f * Mathf.Clamp01(fold);
            m.Shape(new Vector4(W, L, half, sign), seal + 10f * fold, -x1, x1, -L * 0.5f, L * 0.5f,
                (x, z) => sign * CupHeight(x, z, W * 0.5f - seal, z0, z1, half));
        }

        void DrawCell(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, VisualParams v)
        {
            if (microRoot.parent != cellRoot.parent) microRoot.SetParent(cellRoot.parent, false);
            if (extrasRoot.parent != cellRoot.parent) extrasRoot.SetParent(cellRoot.parent, false);
            float W = w.CellW * CellScale, L = w.CellL * CellScale, seal = w.SealMm * CellScale, B = W * 0.5f;
            float T = CellThick(w), half = T * 0.5f;
            float cup = s[Ce.Cup], insert = s[Ce.Insert], lid = s[Ce.Lid], sealed_ = s[Ce.Seal];
            float vac = s[Ce.Vacuum], fill = s[Ce.Fill], wet = s[Ce.Wet], gas = s[Ce.Gas], trim = s[Ce.Trim];
            const float zMid = 0f;   // 양쪽 탭 공간이 같아 전극이 가운데 온다
            bool clear = kind == "filling" || kind == "vacuum_seal" || kind == "wetting";
            bool micro = tag == "charge" || tag == "discharge" || tag == "recharge";
            float evac = s[Ce.Evac], edge = s[Ce.Edge];
            // 실링한 뒤 공기가 남아 헐렁하다가 진공 실링에서 스택에 달라붙는다
            float puff = 1f + 0.55f * sealed_ * (1f - evac) * (1f - 0.35f * vac);
            microMix = micro ? 1f : 0f;
            // 트레이에 실려 선반을 드나드는 만큼, 그리고 벨트로 나가는 만큼 옮긴다
            var slide = CellSlide(s, kind, W, L);
            cellRoot.localPosition = new Vector3(micro ? -1.65f : 0f, half + 0.02f, 0) + slide;
            cellRoot.localScale = Vector3.one * (micro ? Mathf.Min(0.62f, 1.7f / L) : 1f);

            // 필름 두 장
            ShapeShell(lower, w, half * cup, -1f, edge);
            ShapeShell(upper, w, half * cup * puff, 1f, edge);
            bool hasLid = lid > 0f;
            upper.On = hasLid;
            upper.T.localPosition = new Vector3(0, 1.5f * (1f - Ease(lid)) + 0.004f, 0);
            // 진공 틀 아래로 뒤에서 앞으로 펼쳐진다 (갑자기 나타나지 않게)
            float unroll = Mathf.Max(0.02f, Ease(Phase(lid, 0f, 0.14f)));
            upper.T.localPosition += Vector3.forward * (L * 0.5f * (1f - unroll));
            upper.T.localScale = bagUp.T.localScale = new Vector3(1f, 1f, unroll);
            var silver = CellSilver;
            // 속이 비치는 장면은 필름 두 장의 반사가 겹쳐 하얗게 뜨므로 덜 매끈하게 한다
            float gloss = clear ? 0.40f : 0.62f;
            lower.Paint(Film, silver, 0, gloss);
            upper.Paint(clear ? FilmGlass : Film, WithAlpha(silver, clear ? 0.30f : 1f), 11, gloss);

            // 가스 주머니 (오른쪽): 주액 통로이자 포메이션 가스가 모이는 곳. 마지막에 잘려 나간다
            float open = 0.05f * cup * (1f - 0.8f * evac) + 0.10f * fill * (1f - wet) + 0.24f * gas * (1f + 0.35f * s[Ce.Draw]) - 0.04f * vac * (1f - fill);
            open = Mathf.Max(0.004f, open);
            for (int i=0;i<2;i++)
            {
                var m = i==0 ? bagLow : bagUp;
                float sign = i==0 ? -1 : 1;
                float sg = sign, op = open * (sign > 0 ? 1f : 0.35f);
                m.Shape(new Vector4(W, L, op, sign), B, W * 0.5f, W * 0.5f + B, -L * 0.5f, L * 0.5f, (x, z) =>
                {
                    float u = Mathf.Clamp01((x - W * 0.5f) / B), q = Mathf.Clamp01((z + L * 0.5f) / L);
                    return sg * op * Mathf.Sin(Mathf.PI * u) * Mathf.Sqrt(Mathf.Max(0f, Mathf.Sin(Mathf.PI * q)));
                });
            }
            bagUp.On = hasLid;
            bagUp.T.localPosition = upper.T.localPosition;
            bagLow.Paint(Film, silver, 0, gloss);
            bagUp.Paint(clear ? FilmGlass : Film, WithAlpha(silver, clear ? 0.30f : 1f), 11, gloss);
            bagRoot.gameObject.SetActive(trim < 0.98f);
            bagRoot.localPosition = new Vector3(1.6f * Ease(trim), -0.2f * trim, 0);
            bagRoot.localRotation = Quaternion.Euler(0, 0, -12f * trim);

            // 전극 묶음
            packRoot.localPosition = new Vector3(0, 1.5f * (1f - Ease(insert)), zMid);
            bool showPack = insert > 0f && (clear || lid < 0.999f);
            var order = packOrders[Mathf.Min(PackCathodes, w.ShownCathodes)];
            float lh = T * 0.9f / order.Count;
            for (int i = 0; i < packLayer.Length; i++)
            {
                if (i >= order.Count || !showPack) { packLayer[i].Hide(); continue; }
                bool cat = order[i] == CellLayers.Kind.Cathode, sep = order[i] == CellLayers.Kind.Separator;
                float grow = cat ? 0f : sep ? 2.6f : 2f * w.OverhangMm;
                packLayer[i].Put(new Vector3(0, (i - (order.Count - 1) * 0.5f) * lh, 0), new Vector3((w.SheetW + grow) * CellScale, lh * 0.94f, (w.SheetH + grow) * CellScale))
                    .Paint(sep ? PzFilm : FoilLook.Dry(cat), sep ? 0.1f : 0.4f);
            }
            for (int i = 0; i < 2; i++)
            {
                bool cat = i == 0;
                float inner = w.SheetH * CellScale * 0.5f, outer = L * 0.5f + 0.3f;
                leads[i].Put(new Vector3(0, 0, TabSide(cat) * (inner + outer) * 0.5f), If(insert > 0f, new Vector3(W * TabWidth, 0.022f, outer - inner)))
                    .Paint(FoilLook.Metal(cat) * (cat ? 0.78f : 1f), 0.62f, 1f);   // 양극 탭이 조명에 하얗게 뜨지 않게
            }

            // 실링 변: 0 음극 탭 쪽 · 1 양극 탭 쪽 · 2 왼쪽, 네 번째(오른쪽)는 재실링 때
            var sealC = new Color(.63f,.65f,.69f);
            // 세 변을 차례로: 변 k는 실링 사이클 k번째. 바가 닿는 순간 물린 자리가 생긴다
            float e0 = MachineCycle.DeformOnce("insert_seal", sealed_ * 3f), e1 = MachineCycle.DeformOnce("insert_seal", sealed_ * 3f - 1f), e2 = MachineCycle.DeformOnce("insert_seal", sealed_ * 3f - 2f);
            const float sy = 0.026f;
            seals[0].Put(new Vector3(0, 0, L * 0.5f - seal * 0.5f), new Vector3(W * e0 - 2f * seal * edge, sy, seal)).Paint(sealC, 0.35f);
            seals[1].Put(new Vector3(0, 0, -L * 0.5f + seal * 0.5f), new Vector3(W * e1 - 2f * seal * edge, sy, seal)).Paint(sealC, 0.35f);
            // 트리밍 뒤 양옆 실링 띠가 위로 접힌다
            float fa = 90f * Ease(edge), fx = Mathf.Cos(fa * Mathf.Deg2Rad) * seal * 0.5f, fy = Mathf.Sin(fa * Mathf.Deg2Rad) * seal * 0.5f;
            seals[2].Put(new Vector3(-W * 0.5f + seal - fx, fy, 0), new Vector3(seal, sy, L * e2)).Rot(0, 0, -fa).Paint(w.Defect("pkg") == "leak" ? Warn : sealC, 0.35f);
            float re = s[Ce.Reseal];
            seal4.Put(new Vector3(W * 0.5f - seal + fx, fy, 0), new Vector3(seal, sy, L * Phase(re, 0.35f, 0.7f))).Rot(0, 0, fa).Paint(sealC, 0.35f);
            bagSeals[0].Put(new Vector3(W * 0.5f + B * 0.5f, 0, L * 0.5f - seal * 0.5f), new Vector3(B * e0, sy, seal)).Paint(sealC, 0.35f);
            bagSeals[1].Put(new Vector3(W * 0.5f + B * 0.5f, 0, -L * 0.5f + seal * 0.5f), new Vector3(B * e1, sy, seal)).Paint(sealC, 0.35f);
            bagSeals[2].Put(new Vector3(W * 0.5f + B - seal * 0.5f, 0, 0), new Vector3(seal, sy, L * s[Ce.Close])).Paint(sealC, 0.35f);

            var hot = FactoryLine.HeatColor(v.Heat);
            float mid = half + 0.02f;
            // 성형 펀치: 닿은 뒤 더 누르는 만큼 컵이 깊어진다 (Ce.Cup도 같은 사이클)
            float down = MachineCycle.Tool01("forming", Mathf.Min(t, 0.9999f));
            punch.Put(new Vector3(0, mid + 0.12f + 0.9f * (1f - down) - T * 0.5f * Ease(cup), zMid), If(tag == "form", new Vector3(w.SheetW * CellScale, 0.24f, w.SheetH * CellScale)));
            DrawFilling(s, w, kind, tag, t, W, L, B, T, zMid, mid);
            DrawFormation(s, kind, tag, W, L, T, mid, v);
            DrawAging(s, w, kind, tag, t, W, L, B, mid);
            DrawExtras(s, w, kind, tag, W, L, B, T, mid);
            DrawCellRigs(s,w,kind,tag,t,v,W,L,T,mid,seal,hot,slide);

            if (tag == "form" && cup > 0.6f) Labels.Add(("눌러 만든 컵", new Vector3(0, mid, zMid)));
            if (tag == "insert" && insert < 0.9f) Labels.Add(("전극 스택", new Vector3(0, mid + 1.5f * (1f - Ease(insert)) + T * 0.6f, 0)));
        }

        void DrawFilling(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, float W, float L, float B, float T, float zMid, float mid)
        {
            float vac = s[Ce.Vacuum], fill = s[Ce.Fill], wet = s[Ce.Wet];
            bool here = kind == "filling" || kind == "vacuum_seal" || kind == "wetting";
            for (int i = 0; i < air.Length; i++)
            {
                float gone = Phase(vac, i * 0.8f / air.Length, i * 0.8f / air.Length + 0.2f);
                var b = new Vector3((Hash(i) - 0.5f) * W * 0.85f, T * 0.5f + 0.03f, (Hash(i + 2) - 0.5f) * L * 0.8f);
                air[i].Put(Vector3.Lerp(b, new Vector3(W * 0.5f + B + 0.3f, 0.15f, b.z), gone), If(here && gone < 1f, Vector3.one * 0.07f));
            }
            // 전해액: 주머니에 고였다가(주입) 전극 속으로 사라진다(함침)
            float pool = fill * (1f - wet);
            bagLiquid.Put(new Vector3(W * 0.5f + B * 0.42f, 0.01f, 0), If(here && pool > 0.01f, new Vector3(B * 0.85f, 0.06f + 0.14f * pool, L * 0.85f * Mathf.Sqrt(pool))));
            bool inj = tag == "inject";
            float nozzleY = mid + 0.55f + 0.5f * (1f - (inj ? Mathf.Min(1f, 4f * Bell(t)) : 0f));
            nozzle.Put(new Vector3(W * 0.5f + B * 0.95f, nozzleY, 0), If(kind=="filling", new Vector3(0.1f, 0.4f, 0.1f))).Rot(0, 0, -25);
            for (int i = 0; i < fillDrops.Length; i++)
            {
                float q = Mathf.Repeat((float)i / fillDrops.Length + Clock * 1.4f, 1f);
                fillDrops[i].Put(new Vector3(Mathf.Lerp(W * 0.5f + B * .95f - .4f * Mathf.Sin(25f*Mathf.Deg2Rad), W * .5f + B * .5f, q), Mathf.Lerp(nozzleY - .4f * Mathf.Cos(25f*Mathf.Deg2Rad), mid, q), 0), If(inj && t > 0.1f && t < 0.92f, Vector3.one * 0.08f));
            }
            // 젖은 영역: 가장자리 → 가운데
            bool dryCore = w.Defect("aging_degassing") == "poor_wetting" || w.Defect("filling") != null;
            float sw = w.SheetW * CellScale, sh = w.SheetH * CellScale;
            for (int z = 0; z < WetZ; z++)
            for (int x = 0; x < WetX; x++)
            {
                var tile = wetTiles[z * WetX + x];
                float ux = (x + 0.5f) / WetX, uz = (z + 0.5f) / WetZ;
                float depth = 1f - Mathf.Max(Mathf.Abs(ux - 0.5f), Mathf.Abs(uz - 0.5f)) * 2f;   // 0 가장자리 ~ 1 가운데
                depth = Mathf.Clamp01(depth + (Hash(x * 7 + z) - 0.5f) * 0.12f);
                float p = Phase(wet * 1.15f, depth, depth + 0.15f);
                bool core = dryCore && depth > 0.72f;
                if (!here || (p <= 0f && !(core && wet > 0.9f))) { tile.Hide(); continue; }
                tile.Put(new Vector3((ux - 0.5f) * sw, T * 0.46f + 0.004f, (uz - 0.5f) * sh + zMid), new Vector3(sw / WetX * 1.001f, 0.006f, sh / WetZ * 1.001f));
                tile.Paint(core ? Warn : Color.Lerp(new Color(0.16f, 0.26f, 0.42f), new Color(0.10f, 0.38f, 0.75f), p), 0.19f);
            }
            if (tag == "vacuum") Labels.Add(("빠져나가는 공기", new Vector3(W * 0.5f + B * 0.5f, mid + 0.2f, 0)));
            if (tag == "wet" && wet > 0.2f)
            {
                Labels.Add(("젖은 곳", new Vector3(-W * 0.36f, mid + T * 0.5f, -L * 0.36f)));
                if (wet < 0.85f) Labels.Add(("아직 마른 곳", new Vector3(0, mid + T * 0.5f, zMid)));
                else if (dryCore) Labels.Add(("덜 젖은 곳", new Vector3(0, mid + T * 0.5f, zMid)));
            }
        }

        void DrawFormation(WorkpieceState s, string kind, string tag, float W, float L, float T, float mid, VisualParams v)
        {
            bool here = kind == "formation" || kind == "cycling";
            bool micro = microMix > 0f;
            float k = cellRoot.localScale.x, ox = cellRoot.localPosition.x;
            float trayIn = s[Ce.Tray];
            if (!here) tray.Hide();
            for (int i = 0; i < 2; i++)
            {
                clamps[i].Put(new Vector3(ox, cellRoot.localPosition.y, TabSide(i == 0) * ((L * 0.5f + 0.38f) * k + 0.8f * (1f - Ease(trayIn)))), If(here, new Vector3(W * .38f, .124f, .15f) * k))
                    .Paint(i == 0 ? new Color(0.85f, 0.2f, 0.18f) : new Color(0.12f, 0.13f, 0.15f), 0.4f);
            }
            for (int i = 0; i < lamps.Length; i++)
            {
                bool on = here && trayIn > 0.5f;
                bool lit = micro && s[Ce.Charge] * lamps.Length > i;
                var c = tag == "discharge" ? new Color(0.35f, 0.65f, 1f) : new Color(0.3f, 0.9f, 0.4f);
                lamps[i].Put(new Vector3(ox - (W * 0.5f + 0.14f) * k, 0.06f, (i - 2.5f) * 0.2f * k * W), If(on, new Vector3(0.12f, 0.06f, 0.15f * W) * k)).Paint(lit ? c : DarkSteel, 0.5f);
            }
            DrawMicro(s, here && micro, v);
            if (tag == "load")
            {
                Labels.Add(("＋ 단자 (양극 탭)", new Vector3(0, mid + 0.15f, TabSide(true) * (L * 0.5f + 0.4f))));
                Labels.Add(("－ 단자 (음극 탭)", new Vector3(0, mid + 0.15f, TabSide(false) * (L * 0.5f + 0.4f))));
            }
        }

        void DrawAging(WorkpieceState s, WorkpieceSpec w, string kind, string tag, float t, float W, float L, float B, float mid)
        {
            float gas = s[Ce.Gas], re = s[Ce.Reseal], trim = s[Ce.Trim];
            bool age = tag == "age" || tag == "hot";
            bool degas = tag == "degas";
            var hole = new Vector3(W * 0.5f + B * 0.55f, mid, 0);
            float dph = MachineCycle.StagePhase("degassing", "degas", t);
            float n = degas ? MachineCycle.Tool01("degassing", dph) : 0f;
            needle.Put(hole + Vector3.up * (0.45f + 0.8f * (1f - Ease(n))), If(kind == "degassing", new Vector3(0.07f, 0.45f, 0.07f)));
            for (int i = 0; i < gasBalls.Length; i++)
            {
                float q = Mathf.Repeat(Hash(i) + Clock * 0.6f, 1f);
                bool on = degas && dph > 0.4f && gas > 0.04f;
                gasBalls[i].Put(hole + new Vector3((Hash(i + 4) - 0.5f) * (0.2f + q), 0.1f + q * 1.1f, (Hash(i + 5) - 0.5f) * (0.2f + q)), If(on, Vector3.one * (0.06f + 0.12f * q)));
                gasBalls[i].Paint(new Color(1f, 1f, 1f, 0.55f * (1f - q)), 0.2f);
            }
            // 트리밍 칼: 닿는 순간 주머니가 잘리고 (Ce.Trim), 그 뒤 조각이 빠진다
            float cut = tag == "trim" ? MachineCycle.Tool01("trimming", MachineCycle.StagePhase("trimming", "trim", t)) : 0f;
            knife.Put(new Vector3(W * 0.5f + 0.02f, mid + 0.75f - 0.62f * cut, 0), If(tag == "trim", new Vector3(0.025f, 0.5f, L + 0.3f)));
            if (age && gas > 0.75f) Labels.Add(("가스가 모인 주머니", new Vector3(W * 0.5f + B * 0.5f, mid + 0.3f, 0)));
            if (degas && dph > 0.3f && dph < 0.42f) Labels.Add(("바늘이 주머니를 뚫음", hole + Vector3.up * 0.6f));
            if (degas && dph > 0.42f && gas > 0.1f) Labels.Add(("빠지는 가스", hole + Vector3.up * 0.9f));
            if (tag == "trim" && trim > 0.1f && trim < 0.9f) Labels.Add(("잘려 나가는 주머니", new Vector3(W * 0.5f + B * 0.5f + 1.2f * trim, mid + 0.15f, 0)));
            if (tag == "reseal" && re > 0.7f) Labels.Add(("새 실링 선", new Vector3(W * 0.5f, mid + 0.1f, -L * 0.25f)));
            if (tag == "edge" && s[Ce.Edge] > 0.3f) Labels.Add(("접은 가장자리", new Vector3(W * 0.5f, mid + 0.1f, 0)));
            if (tag == "hot") Labels.Add(("따뜻한 방", new Vector3(-W * .5f - .32f, 1.26f, -L * .5f - .4f)));
        }

        // ── 포메이션 확대: 리튬 이온이 양극 → 음극으로 (셀 속 한 쌍) ──

        const int Ions = 36;
        P[] mCat, mAno, mSei, ions;
        P mAl, mCu, mSep;

        void BuildMicro(Transform g)
        {
            microRoot = new GameObject("확대").transform;
            microRoot.SetParent(g, false);
            Box(microRoot, new Color(0.22f, 0.26f, 0.32f)).Put(new Vector3(1.15f, 0.8f, 0.3f), new Vector3(3.1f, 1.75f, 0.04f));
            mAl = Box(microRoot, Alu, 0.7f, 0.3f).Put(new Vector3(-0.25f, 0.8f, 0), new Vector3(0.08f, 1.6f, 0.5f));
            mCu = Box(microRoot, Copper, 0.7f, 0.3f).Put(new Vector3(2.55f, 0.8f, 0), new Vector3(0.08f, 1.6f, 0.5f));
            mSep = Box(microRoot, Separator).Put(new Vector3(1.15f, 0.8f, 0.05f), new Vector3(0.1f, 1.6f, 0.4f));
            mCat = Many(15, () => Ball(microRoot, CathodeBlack, 0.4f));
            mAno = Many(15, () => Ball(microRoot, AnodeGray, 0.4f));
            mSei = Many(15, () => Make(microRoot, PrimitiveType.Sphere, WithAlpha(Warn, 0.35f), 0.4f, 0f, true, 5));
            ions = Many(Ions, () => Ball(microRoot, new Color(0.35f, 0.95f, 0.55f), 0.8f));
        }

        static Vector3 MicroGrain(int i, bool cat)
        {
            int col = i % 3, row = i / 3;
            float x = cat ? 0.0f + col * 0.33f : 1.6f + col * 0.33f;
            return new Vector3(x + (cat ? 0f : 0.02f), 0.17f + row * 0.315f + (col % 2) * 0.03f, 0);
        }

        void DrawMicro(WorkpieceState s, bool on, VisualParams v)
        {
            if (microRoot.gameObject.activeSelf != on) microRoot.gameObject.SetActive(on);
            if (!on) return;
            float charge = s[Ce.Charge], sei = s[Ce.Sei];
            var anode = Color.Lerp(AnodeGray, Gold, charge);   // 리튬이 들어간 흑연은 금색을 띤다
            for (int i = 0; i < mCat.Length; i++)
            {
                mCat[i].Put(MicroGrain(i, true), Vector3.one * 0.3f);
                mAno[i].Put(MicroGrain(i, false), Vector3.one * 0.28f).Paint(anode, 0.45f, 0.25f * charge);
                mSei[i].Put(MicroGrain(i, false), If(sei > 0.02f, Vector3.one * (0.285f + 0.06f * sei)));
            }
            for (int i = 0; i < Ions; i++)
            {
                float from = (float)i / Ions * 0.75f;
                float p = Ease(Phase(charge, from, from + 0.25f));
                var a = MicroGrain(i % 15, true) + new Vector3((Hash(i) - 0.5f) * 0.16f, (Hash(i + 1) - 0.5f) * 0.16f, -0.17f);
                var b = MicroGrain((i * 7) % 15, false) + new Vector3((Hash(i + 2) - 0.5f) * 0.16f, (Hash(i + 3) - 0.5f) * 0.16f, -0.17f);
                ions[i].Put(Vector3.Lerp(a, b, p) + new Vector3(0, 0.06f * Mathf.Sin(p * 9f + i), 0), Vector3.one * 0.085f);
            }
            Labels.Add(("양극", new Vector3(0.33f, 1.72f, 0)));
            Labels.Add(("분리막", new Vector3(1.15f, 1.72f, 0)));
            Labels.Add((charge > 0.6f ? "음극 (금색 = 충전됨)" : "음극", new Vector3(2.0f, 1.72f, 0)));
            Labels.Add(("리튬 이온", new Vector3(1.15f, 0.25f, -0.2f)));
        }

        // ── 완성품: 돌리기 · 분해 ─────────────────────────

        Transform finRoot;
        FilmMesh fUp, fLow;
        P[] fLayer, fFoil, fTabs, fLead, fSeal;

        void BuildFinished(Transform g)
        {
            finRoot = new GameObject("완성 셀").transform;
            finRoot.SetParent(g, false);
            fLow = new FilmMesh(finRoot, "아래 파우치", Film);
            fUp = new FilmMesh(finRoot, "위 파우치", Film);
            int n = 4 * PackCathodes + 1;
            fLayer = Many(n, () => Box(finRoot, Separator));
            fFoil = Many(n, () => Box(finRoot, Copper, 0.7f, 0.3f));
            fTabs = Many(n, () => Box(finRoot, Copper, 0.7f, 0.3f));
            fLead = Many(2, () => Box(finRoot, Alu, 0.7f, 0.4f));
            fSeal = Many(4, () => Box(finRoot, Steel, 0.35f));
        }

        /// <summary>이름표를 점의 오른쪽에 붙인다 (분해 보기에서 층을 가리지 않게).</summary>
        public bool LabelsOnRight { get; private set; }

        /// <summary>완성품을 그린다. explode 0 = 완성 셀, 1 = 층별로 벌린 모습. 각도는 도 단위.</summary>
        public void ShowFinished(WorkpieceSpec w, float explode, float yaw, float pitch, float zoom)
        {
            Ensure();
            cam.backgroundColor = UiKit.Backdrop;
            Switch(w.IsCylinder ? "cylFinished" : "finished");
            lastStep = null;
            Labels.Clear();
            explode = Mathf.Clamp01(explode);
            if (w.IsCylinder)
            {
                ShowFinishedCylinder(w, explode, yaw, pitch, zoom);
                return;
            }
            float W = w.CellW * CellScale, L = w.CellL * CellScale, seal = w.SealMm * CellScale;
            float T = Mathf.Max(0.04f, w.CellT * CellScale), half = T * 0.5f;   // 실제 비율
            bool bloated = w.Defect("formation") == "gas";
            float h = half * (bloated ? 1.35f : 1f);
            // 트리밍·접기를 마친 모습. 분해하면 접은 띠를 펴서 감춘다
            float fold = explode < 0.01f ? 1f : 0f;
            ShapeShell(fLow, w, h, -1f, fold);
            ShapeShell(fUp, w, h, 1f, fold);
            var order = CellLayers.Order(Mathf.Min(PackCathodes, w.ShownCathodes));
            int n = order.Count;
            float pitchClosed = T * 0.9f / n;
            var ys = CellLayers.Heights(n, pitchClosed, 0.17f, explode);
            float spread = ys[n - 1] + 0.42f * explode;
            fUp.T.localPosition = new Vector3(0, spread * explode + 0.003f, 0);
            fLow.T.localPosition = new Vector3(0, -spread * explode, 0);
            fUp.Paint(Film, PouchSilver, 0);
            fLow.Paint(Film, PouchSilver, 0);
            const float zMid = 0f;   // 양쪽 탭 공간이 같아 전극이 가운데 온다
            string mis = w.Defect(w.Method);
            for (int i = 0; i < fLayer.Length; i++)
            {
                if (i >= n || explode < 0.01f) { fLayer[i].Hide(); fFoil[i].Hide(); fTabs[i].Hide(); continue; }
                bool cat = order[i] == CellLayers.Kind.Cathode, sep = order[i] == CellLayers.Kind.Separator;
                float grow = (cat ? 0f : sep ? 2.6f : 2f * w.OverhangMm) * CellScale;
                float off = sep ? 0f : (Hash(i + 60) - 0.5f) * 2f * w.TolMm * CellScale * 2f;
                var pos = new Vector3(off, ys[i], zMid);
                var size = new Vector3(w.SheetW * CellScale + grow, Mathf.Max(0.006f, pitchClosed * (sep ? 0.35f : 0.9f)), w.SheetH * CellScale + grow);
                fLayer[i].Put(pos, size).Paint(LayerColor(order[i]), sep ? 0.1f : 0.4f);
                fFoil[i].Put(pos, If(!sep, new Vector3(size.x + 0.006f, FoilLook.Stack(size.y), size.z + 0.006f))).Paint(FoilOf(cat), 0.7f, 0.3f);
                fTabs[i].Put(pos + new Vector3(0, 0, TabSide(cat) * (size.z * 0.5f + 0.06f)), If(!sep, new Vector3(W * TabWidth, FoilLook.Stack(size.y), 0.13f))).Paint(FoilOf(cat), 0.7f, 0.3f);
            }
            for (int i = 0; i < 2; i++)
            {
                bool cat = i == 0;
                fLead[i].Put(new Vector3(0, 0, TabSide(cat) * (L * 0.5f + 0.1f + 0.15f * explode)), new Vector3(W * TabWidth, 0.012f, 0.36f)).Paint(cat ? Alu : Copper, 0.7f, 0.4f);
            }
            bool leak = w.Defect("pkg") == "leak";
            var sc = Color.Lerp(Steel, Color.white, 0.15f);
            float sv = 1f - Phase(explode, 0f, 0.1f);
            float flat = W - 2f * seal * fold, fx = seal * 0.5f * (1f - fold), fy = seal * 0.5f * fold;
            fSeal[0].Put(new Vector3(0, 0, L * 0.5f - seal * 0.5f), new Vector3(flat, 0.014f, seal) * sv).Paint(sc, 0.35f);
            fSeal[1].Put(new Vector3(0, 0, -L * 0.5f + seal * 0.5f), new Vector3(flat, 0.014f, seal) * sv).Paint(sc, 0.35f);
            fSeal[2].Put(new Vector3(-W * 0.5f + seal - fx, fy, 0), new Vector3(seal, 0.014f, L) * sv).Rot(0, 0, -90f * fold).Paint(leak ? Warn : sc, 0.35f);
            fSeal[3].Put(new Vector3(W * 0.5f - seal + fx, fy, 0), new Vector3(seal, 0.014f, L) * sv).Rot(0, 0, 90f * fold).Paint(sc, 0.35f);

            finRoot.localRotation = Quaternion.Euler(0, yaw, 0);
            LabelsOnRight = explode > 0.6f;
            if (LabelsOnRight)
            {
                // 카메라는 위아래로만 기울므로, 돌아간 셀의 오른쪽 끝 바로 옆이 화면에서도 오른쪽
                float ry = yaw * Mathf.Deg2Rad;
                float side = Mathf.Abs(Mathf.Cos(ry)) * W * 0.5f + Mathf.Abs(Mathf.Sin(ry)) * L * 0.5f + 0.08f;
                void Tag(string text, float y) => Labels.Add((text, new Vector3(side, y, 0)));
                int a = order.FindLastIndex(k => k == CellLayers.Kind.Anode);
                // 이름표가 한곳에 몰리지 않게 분리막은 중간, 양극은 아래쪽 층에 붙인다
                int sp = order.FindLastIndex(n * 2 / 3, k => k == CellLayers.Kind.Separator);
                int c = order.FindLastIndex(Mathf.Max(2, n / 3), k => k == CellLayers.Kind.Cathode);
                Tag("파우치 필름", spread * explode);
                Tag($"음극 (구리 + 흑연) 한 면 {w.PressA:0} µm", ys[a]);
                Tag($"분리막 {w.SeparatorUm:0} µm", ys[sp]);
                Tag($"양극 (알루미늄 + 활물질) 한 면 {w.PressC:0} µm", ys[c]);
                if (mis == "misalignment" || mis == "short_circuit" || mis == "lithium_plating") Tag("층 어긋남 (경향)", ys[0]);
            }
            else if (explode < 0.1f)
            {
                Labels.Add(("양극 탭", finRoot.localRotation * new Vector3(0, 0.02f, TabSide(true) * (L * 0.5f + 0.25f))));
                Labels.Add(("음극 탭", finRoot.localRotation * new Vector3(0, 0.02f, TabSide(false) * (L * 0.5f + 0.25f))));
                if (leak) Labels.Add(("누액 위험 (경향)", finRoot.localRotation * new Vector3(-W * 0.5f, 0.02f, 0)));
                if (bloated) Labels.Add(("가스로 부풂 (경향)", new Vector3(0, h, 0)));
            }

            // 카메라: 셀 전체가 들어오는 거리
            float radius = Mathf.Sqrt(W * W + L * L) * 0.5f + 0.25f;
            radius = Mathf.Max(radius, Mathf.Lerp(radius, spread + radius * 0.75f, explode));
            float fit = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f / Mathf.Min(1f, cam.aspect);
            var rot = Quaternion.Euler(Mathf.Clamp(pitch, -80f, 85f), 0, 0);
            cam.transform.localRotation = rot;
            cam.transform.localPosition = -(rot * Vector3.forward) * (fit / Mathf.Clamp(zoom, 0.6f, 2.5f));
        }
    }
}
