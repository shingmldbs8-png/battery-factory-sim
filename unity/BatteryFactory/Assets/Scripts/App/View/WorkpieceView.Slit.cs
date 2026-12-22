// 작업물 무대 — 롤프레스·슬리터 장면 (docs/design/13_visual_pilot.md).
// 띠는 WebPath를 따라 휘고, 설비는 블렌더 모델(없으면 기본 도형). 배치 숫자는 SlitLayout에 모여 있다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        /// <summary>호일 반 두께, 코팅 두께 배율 (띠가 롤에 감기는 게 보이도록 다른 장면보다 얇게).</summary>
        const float FoilHalf = 0.012f, SlitCoatScale = 0.6f;
        /// <summary>기본 띠 속도 (무대 단위/초).</summary>
        const float WebSpeed = 0.55f;

        /// <summary>코팅 + 호일 + 코팅 세 겹으로 된 띠.</summary>
        sealed class Web
        {
            public readonly RibbonMesh Top, Foil, Bottom;

            public Web(Transform g, string name)
            {
                Bottom = new RibbonMesh(g, name + " 아래 코팅", StageCoat);
                Foil = new RibbonMesh(g, name + " 호일", StageFoil);
                Top = new RibbonMesh(g, name + " 위 코팅", StageCoat);
            }

            /// <summary>s0~s1 구간. 코팅 폭 c0~c1, 호일 폭 f0~f1. before &gt; after면 압착 롤 앞에서 얇아진다.</summary>
            public void Shape(WebPath p, float s0, float s1, float c0, float c1, float f0, float f1, float before, float after, float travel, float step)
            {
                bool nip = before > after;
                Foil.Shape(p, s0, s1, f0, f1, new RibbonMesh.Layer { Lo = -FoilHalf, Hi = FoilHalf }, travel, step);
                Top.Shape(p, s0, s1, c0, c1, new RibbonMesh.Layer { Lo = FoilHalf, Hi = FoilHalf + after, Nip = nip ? 1 : 0, Before = before, After = after }, travel, step);
                Bottom.Shape(p, s0, s1, c0, c1, new RibbonMesh.Layer { Lo = -FoilHalf - after, Hi = -FoilHalf, Nip = nip ? -1 : 0, Before = before, After = after }, travel, step);
            }

            public void Paint(Color coat, float smooth, Color foil)
            {
                Top.Paint(coat, smooth, 0f);
                Bottom.Paint(coat, smooth, 0f);
                Foil.Paint(foil, 0.75f, 1f);
            }

            public void Dispose()
            {
                Top.Dispose();
                Foil.Dispose();
                Bottom.Dispose();
            }
        }

        Web rsThick, rsThin;
        Web[] rsStrips;
        RibbonMesh[] rsScraps, rsBurrs;
        P[] rsNips, rsBlocks, rsKnives, rsKnifeShafts, rsGuides, rsShafts, rsCores, rsWound, rsRings;
        readonly WebPath rsMain = new WebPath(), rsScrapPath = new WebPath();
        readonly WebPath[] rsStripPath = { new WebPath(), new WebPath() };
        // 회전 각도: 압착 롤 · 칼 · 입구 안내 · 출구 안내 · 풀림 · 감김 위 · 감김 아래
        readonly float[] rsSpin = new float[7];
        float rsTravel, rsClock, rsHead, rsTail;

        /// <summary>지금 그려진 압착 뒤 한 면 코팅 두께와 버 표시 (IT-81).</summary>
        public float SlitCoat { get; private set; }
        public bool SlitBurr { get; private set; }

        static readonly Dictionary<string, Material> stageMats = new Dictionary<string, Material>();

        static Material StageMat(string name)
        {
            if (stageMats.TryGetValue(name, out var m) && m != null) return m;
            m = Resources.Load<Material>("Materials/" + name);
            return stageMats[name] = m != null ? m : Solid;
        }

        internal static Material StageSteel => StageMat("StageSteel");
        internal static Material StagePaint => StageMat("StagePaint");
        internal static Material StageCoat => StageMat("StageCoat");
        internal static Material StageFoil => StageMat("StageFoil");

        static readonly Color SteelBright = new Color(0.78f, 0.80f, 0.83f);
        static readonly Color ShaftSteel = new Color(0.55f, 0.58f, 0.62f);
        static readonly Color FramePaint = new Color(0.30f, 0.36f, 0.42f);
        static readonly Color BedPaint = new Color(0.31f, 0.34f, 0.38f);
        static readonly Color BlockPaint = new Color(0.50f, 0.54f, 0.58f);
        static readonly Color HousingPaint = new Color(0.17f, 0.20f, 0.24f);

        /// <summary>블렌더 모델 하나. 없으면 같은 크기의 기본 도형 (축은 모두 z 방향).</summary>
        static P Model(Transform g, string name, Material mat, Color c, float smooth, float metal, PrimitiveType shape, Vector3 center, Vector3 size)
        {
            var holder = new GameObject(name);
            holder.transform.SetParent(g, false);
            var p = new P { T = holder.transform };
            var mesh = WorkModels.Find(name);
            if (mesh != null)
            {
                holder.AddComponent<MeshFilter>().sharedMesh = mesh;
                p.R = holder.AddComponent<MeshRenderer>();
            }
            else
            {
                var go = GameObject.CreatePrimitive(shape);
                FactoryLine.Kill(go.GetComponent<Collider>());
                go.transform.SetParent(holder.transform, false);
                go.transform.localPosition = center;
                bool round = shape == PrimitiveType.Cylinder;
                go.transform.localRotation = round ? Quaternion.Euler(90f, 0f, 0f) : Quaternion.identity;
                go.transform.localScale = round ? new Vector3(size.x, size.z * 0.5f, size.y) : size;
                p.R = go.GetComponent<Renderer>();
            }
            p.R.sharedMaterial = mat;
            return p.Paint(c, smooth, metal);
        }

        static P Round(Transform g, string name, Color c, float smooth, float dia, float length, float midZ = 0f) =>
            Model(g, name, StageSteel, c, smooth, 1f, PrimitiveType.Cylinder, new Vector3(0, 0, midZ), new Vector3(dia, dia, length));

        static P Block(Transform g, string name, Color c, Vector3 center, Vector3 size) =>
            Model(g, name, StagePaint, c, 0.45f, 0f, PrimitiveType.Cube, center, size);

        static P At(P p, float x, float y, float z)
        {
            p.T.localPosition = new Vector3(x, y, z);
            return p;
        }

        void BuildPress(Transform g)
        {
            StageLook.BuildLights(g);
            const float backZ = 1.15f, frameZ = 1.06f;
            Block(g, "bed", BedPaint, new Vector3(0, -0.12f, 0), new Vector3(7.2f, 0.24f, 2.9f));
            At(Block(g, "back_plate", FramePaint, new Vector3(0, 1.14f, 0.06f), new Vector3(6.6f, 2.28f, 0.12f)), 0, 0, backZ);
            for (int i = 0; i < 2; i++)
                At(Model(g, "nip_frame", StagePaint, HousingPaint, 0.45f, 0f, PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(0.9f, 0.1f, 0.2f)),
                    SlitLayout.NipX, 0, i == 0 ? -frameZ : frameZ);
            foreach (float z in new[] { -0.6f, 0.6f })
                At(Block(g, "scrap_bin", HousingPaint, new Vector3(0, 0.08f, 0), new Vector3(0.5f, 0.16f, 0.28f)), 1.42f, 0, z);

            rsNips = Many(2, () => Round(g, "nip_roll", SteelBright, 0.85f, SlitLayout.NipR * 2f, 1.9f));
            rsBlocks = Many(4, () => Block(g, "bearing_block", BlockPaint, Vector3.zero, new Vector3(0.42f, 0.42f, 0.18f)));
            rsKnifeShafts = Many(2, () => Round(g, "knife_shaft", ShaftSteel, 0.7f, 0.1f, 1.98f, 0.13f));
            rsKnives = new P[6];
            for (int i = 0; i < 6; i++)
                rsKnives[i] = Round(g, i < 3 ? "knife_upper" : "knife_lower", SteelBright, 0.88f, SlitLayout.BladeR * 2f, i < 3 ? 0.024f : 0.04f);
            rsGuides = Many(3, () => Round(g, "guide_roll", SteelBright, 0.8f, SlitLayout.GuideR * 2f, 1.54f));
            rsShafts = Many(3, () => Round(g, "shaft", ShaftSteel, 0.7f, 0.11f, 1.98f, 0.13f));
            rsCores = new P[3];
            for (int i = 0; i < 3; i++)
                rsCores[i] = Model(g, i == 0 ? "wide_core" : "core", StagePaint, new Color(0.62f, 0.56f, 0.46f), 0.25f, 0f, PrimitiveType.Cylinder, Vector3.zero,
                    new Vector3(SlitLayout.CoreR * 2f, SlitLayout.CoreR * 2f, i == 0 ? 1.44f : 0.62f));
            rsWound = Many(3, () => Model(g, "wound_roll", StageCoat, CathodeBlack, 0.4f, 0f, PrimitiveType.Cylinder, Vector3.zero, new Vector3(2, 2, 1)));
            rsRings = Many(3, () => Model(g, "wound_rings", StageFoil, Alu, 0.6f, 1f, PrimitiveType.Cylinder, Vector3.zero, new Vector3(1.94f, 1.94f, 1.01f)));

            // 축마다 뒤쪽 옆판에 베어링 집
            foreach (var c in new[]
            {
                SlitLayout.Unwind, SlitLayout.RewindUp, SlitLayout.RewindDown,
                new Vector2(SlitLayout.BladeX, SlitLayout.KnifeUpY), new Vector2(SlitLayout.BladeX, SlitLayout.KnifeDownY),
            })
                At(Model(g, "flange", StageSteel, ShaftSteel, 0.6f, 1f, PrimitiveType.Cylinder, new Vector3(0, 0, -0.03f), new Vector3(0.35f, 0.35f, 0.06f)), c.x, c.y, backZ);

            rsThick = new Web(g, "압착 전 띠");
            rsThin = new Web(g, "압착 뒤 띠");
            rsStrips = new[] { new Web(g, "띠 앞"), new Web(g, "띠 뒤") };
            rsScraps = new[] { new RibbonMesh(g, "자투리 앞", StageFoil), new RibbonMesh(g, "자투리 뒤", StageFoil) };
            rsBurrs = new RibbonMesh[4];
            for (int i = 0; i < 4; i++) rsBurrs[i] = new RibbonMesh(g, "버", StageFoil);
            StageLook.BindReflection(transform, g);
        }

        void DisposePress()
        {
            rsThick?.Dispose();
            rsThin?.Dispose();
            if (rsStrips != null) foreach (var s in rsStrips) s.Dispose();
            if (rsScraps != null) foreach (var s in rsScraps) s.Dispose();
            if (rsBurrs != null) foreach (var s in rsBurrs) s.Dispose();
        }

        void DrawPress(float[] e, WorkpieceSpec w, bool cat, string tag, VisualParams v)
        {
            float feed = e[(int)El.Feed], press = e[(int)El.Press], slit = e[(int)El.Slit], rew = e[(int)El.Rewind];
            float hT = Mathf.Min(CoatUnit(w.DryUm(cat)) * SlitCoatScale, 0.088f), hP = Mathf.Min(CoatUnit(w.PressedUm(cat)) * SlitCoatScale, hT);
            SlitCoat = hP;
            float halfT = FoilHalf + hT, halfP = FoilHalf + hP;
            var dryC = Color.Lerp(CoatOf(cat), Color.gray, 0.22f);
            var pressedC = Color.Lerp(CoatOf(cat), Color.white, 0.03f);
            string bad = v.ShowDefect ? v.RiskId : null;
            if (bad == "particle_crack") pressedC = Color.Lerp(pressedC, Warn, 0.25f);
            var foil = FoilOf(cat);

            // ── 길 ──
            float unwindR = SlitLayout.UnwindR(feed, press, slit, Mathf.Clamp01(rew / 0.2f), halfT);
            float rewindR = SlitLayout.RewindR(slit, rew, halfP);
            var main = SlitLayout.Main(rsMain, unwindR, halfT);
            for (int i = 0; i < 2; i++) SlitLayout.Strip(rsStripPath[i], i == 1, rewindR, halfP, 5.9f);
            SlitLayout.Scrap(rsScrapPath);
            float nipS = main.Length - (SlitLayout.BladeX - SlitLayout.NipX), stripLen = rsStripPath[0].Length;
            float tail = Mathf.Lerp(0f, main.Length + stripLen, Phase(rew, 0.2f, 1f));
            float headThick = Mathf.Lerp(nipS - 1.5f, nipS, feed), headThin = Mathf.Lerp(nipS, main.Length, press);
            float headStrip = stripLen * Mathf.Clamp01(slit / 0.6f);

            // ── 띠가 움직인 거리: 끝이 나아간 만큼, 멈춰 보일 땐 기본 속도 ──
            float dt = Mathf.Clamp(Clock - rsClock, 0f, 0.1f);
            rsClock = Clock;
            float head = feed * 1.5f + (headThin - nipS) + headStrip;
            float moved = Mathf.Max(head - rsHead, tail - rsTail);
            if (dt <= 0f || moved <= 0f || moved > 0.6f) moved = WebSpeed * v.Rate * dt;
            rsHead = head;
            rsTail = tail;
            rsTravel += moved;

            rsThick.Shape(main, Mathf.Min(tail, headThick), headThick, -SlitLayout.HalfCoat, SlitLayout.HalfCoat, -SlitLayout.HalfWeb, SlitLayout.HalfWeb, hT, hP, rsTravel, 0.045f);
            rsThick.Paint(dryC, 0.1f, foil);
            float thin0 = Mathf.Max(tail, nipS);
            rsThin.Shape(main, thin0, Mathf.Max(thin0, headThin), -SlitLayout.HalfCoat, SlitLayout.HalfCoat, -SlitLayout.HalfWeb, SlitLayout.HalfWeb, hP, hP, rsTravel, 0.25f);
            rsThin.Paint(pressedC, 0.4f, foil);

            // ── 칼 뒤: 앞 띠는 아래 축, 뒤 띠는 위 축으로. 가장자리 자투리는 통으로 ──
            SlitBurr = bad == "burr" || v.Wear > 0.6f;
            float strip0 = Mathf.Max(0f, tail - main.Length);
            int lane = 0, edge = 0;
            foreach (var (z0, z1, scrap) in SlitLanes)
            {
                if (scrap)
                {
                    var r = rsScraps[edge++];
                    r.Shape(rsScrapPath, 0f, tail > main.Length ? 0f : rsScrapPath.Length * Mathf.Clamp01(slit / 0.7f), z0, z1, new RibbonMesh.Layer { Lo = -FoilHalf, Hi = FoilHalf }, rsTravel, 0.12f);
                    r.Paint(foil, 0.75f, 1f);
                    continue;
                }
                const float cut = 0.004f;   // 칼이 지나간 틈
                var p = rsStripPath[lane];
                float s1 = Mathf.Max(strip0, headStrip);
                rsStrips[lane].Shape(p, strip0, s1, z0 + cut, z1 - cut, z0 + cut, z1 - cut, hP, hP, rsTravel, 0.25f);
                rsStrips[lane].Paint(pressedC, 0.4f, foil);
                for (int k = 0; k < 2; k++)
                {
                    var b = rsBurrs[lane * 2 + k];
                    float z = k == 0 ? z0 + cut : z1 - cut - 0.012f;
                    // 칼과 감김 롤 사이에서만 보인다 (감긴 뒤에는 겹에 가려짐)
                    float end = Mathf.Min(s1, p.StartOf(p.Count - 1) + 0.25f);
                    b.Shape(p, strip0, SlitBurr ? end : strip0, z, z + 0.012f, new RibbonMesh.Layer { Lo = halfP - 0.004f, Hi = halfP, Burr = 0.05f }, rsTravel, 0.024f);
                    b.Paint(Color.Lerp(foil, Warn, 0.3f), 0.7f, 0.8f);
                }
                lane++;
            }

            // ── 도는 부품: 표면 속도가 띠와 같다 ──
            Spin(0, SlitLayout.NipR, moved);
            Spin(1, SlitLayout.BladeR, moved);
            Spin(2, SlitLayout.GuideR, moved);
            Spin(3, SlitLayout.GuideR, slit > 0f ? moved : 0f);
            Spin(4, unwindR, tail > 0f ? 0f : moved);
            bool winding = slit >= 0.6f;
            Spin(5, rewindR, winding ? moved : 0f);
            Spin(6, rewindR, winding ? moved : 0f);
            float nipY = halfP + SlitLayout.NipR;
            for (int i = 0; i < 2; i++)
            {
                float sign = i == 0 ? 1f : -1f, y = SlitLayout.WebY + sign * nipY;
                At(rsNips[i], SlitLayout.NipX, y, 0).Rot(0, 0, sign * rsSpin[0]);
                At(rsBlocks[i * 2], SlitLayout.NipX, y, -1.06f);
                At(rsBlocks[i * 2 + 1], SlitLayout.NipX, y, 1.06f);
                float ky = i == 0 ? SlitLayout.KnifeUpY : SlitLayout.KnifeDownY;
                At(rsKnifeShafts[i], SlitLayout.BladeX, ky, 0).Rot(0, 0, sign * rsSpin[1]);
                for (int k = 0; k < 3; k++)
                    // 위·아래 칼은 옆으로 맞닿아 가위처럼 자른다
                    At(rsKnives[i * 3 + k], SlitLayout.BladeX, ky, SlitLayout.BladeZ[k] + sign * 0.016f).Rot(0, 0, sign * rsSpin[1])
                        .Paint(Color.Lerp(SteelBright, new Color(0.52f, 0.33f, 0.18f), v.Wear * v.Wear * 0.9f), Mathf.Lerp(0.9f, 0.5f, v.Wear), 1f);
            }
            At(rsGuides[0], SlitLayout.GuideInX, SlitLayout.WebY - SlitLayout.GuideR - halfT, 0).Rot(0, 0, -rsSpin[2]);
            At(rsGuides[1], SlitLayout.GuideOutX, SlitLayout.WebY + SlitLayout.GuideR + halfP, 0).Rot(0, 0, rsSpin[3]);
            At(rsGuides[2], SlitLayout.GuideOutX, SlitLayout.WebY - SlitLayout.GuideR - halfP, 0).Rot(0, 0, -rsSpin[3]);
            for (int i = 0; i < 3; i++)
            {
                var c = i == 0 ? SlitLayout.Unwind : i == 1 ? SlitLayout.RewindUp : SlitLayout.RewindDown;
                float sign = i == 1 ? 1f : -1f, z = i == 0 ? 0f : SlitLayout.RewindZ(i == 1), len = i == 0 ? SlitLayout.HalfCoat * 2f : 0.542f;
                At(rsShafts[i], c.x, c.y, 0).Rot(0, 0, sign * rsSpin[4 + i]);
                At(rsCores[i], c.x, c.y, z).Rot(0, 0, sign * rsSpin[4 + i]);
                float r = (i == 0 ? unwindR - 2f * halfT : rewindR - 2f * halfP) + 0.002f;
                bool on = r > SlitLayout.CoreR + 0.006f;
                rsWound[i].On = rsRings[i].On = on;
                if (!on) continue;
                At(rsWound[i], c.x, c.y, z).Rot(0, 0, sign * rsSpin[4 + i]).Paint(i == 0 ? dryC : pressedC, i == 0 ? 0.1f : 0.4f, 0f);
                At(rsRings[i], c.x, c.y, z).Rot(0, 0, sign * rsSpin[4 + i]).Paint(foil, 0.6f, 1f);
                rsWound[i].T.localScale = rsRings[i].T.localScale = new Vector3(r, r, len);
            }

            if (tag == "press")
            {
                Labels.Add(("압착 전 (두꺼움)", new Vector3(-1.6f, SlitLayout.WebY + halfT + 0.06f, -0.65f)));
                if (press > 0.35f) Labels.Add((bad == "particle_crack" ? "압착 후 (입자 균열 주의)" : "압착 후 (얇음)", new Vector3(0.35f, SlitLayout.WebY + halfP + 0.06f, -0.65f)));
            }
            if (tag == "slit" && slit > 0.3f)
            {
                Labels.Add((SlitBurr ? "가장자리 버(거친 부분)" : "두 줄로 갈라짐", new Vector3(1.45f, SlitLayout.WebY + halfP + 0.05f, 0)));
                Labels.Add(("잘려 나가는 가장자리", new Vector3(1.45f, 0.72f, -0.6f)));
            }
        }

        static readonly List<(float z0, float z1, bool scrap)> SlitLanes = MachineCycle.SlitLanes(SlitLayout.BladeZ, -SlitLayout.HalfWeb, SlitLayout.HalfWeb);

        void Spin(int i, float radius, float moved) => rsSpin[i] = Mathf.Repeat(rsSpin[i] + SlitLayout.SpinDeg(moved, radius), 360f);
    }
}
