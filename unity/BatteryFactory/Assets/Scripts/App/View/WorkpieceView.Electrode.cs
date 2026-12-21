// 작업물 무대 — 전극 장면: 믹싱(가루 → 슬러리), 코팅·건조(호일 → 시트), 롤프레스·슬리팅, 노칭·진공건조.
// 시트는 왼쪽에서 오른쪽으로 흐르고, 설비를 지난 곳부터 모습이 바뀐다 (08_cell_build_view.md 8.4).
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        // ── 믹싱: 가루 → 슬러리 ───────────────────────────

        P[] granules, bubbles, blades;
        P liquidBody, hopper, pipe, spout, stream, bucket, bucketFill;

        void BuildMixing(Transform g)
        {
            Box(g, Table).Put(new Vector3(0.6f, -0.1f, 0), new Vector3(6f, 0.2f, 3.4f));
            liquidBody = GlassCyl(g, Solvent, 2);
            GlassCyl(g, GlassTint, 10).Put(new Vector3(0, 1.0f, 0), new Vector3(2.3f, 1.0f, 2.3f));
            Cyl(g, Steel, 0.6f).Put(new Vector3(0, 0.04f, 0), new Vector3(2.5f, 0.05f, 2.5f));
            Cyl(g, Steel, 0.6f).Put(new Vector3(0, 1.9f, 0), new Vector3(0.12f, 1.4f, 0.12f));
            blades = Many(3, () => Box(g, Steel, 0.6f));
            granules = Many(120, () => Ball(g, CathodeBlack));
            bubbles = Many(26, () => Ball(g, new Color(0.85f, 0.92f, 1f), 0.8f));
            hopper = Box(g, ToolBlue, 0.5f);
            pipe = Cyl(g, Steel, 0.6f);
            spout = Cyl(g, Steel, 0.6f).Put(new Vector3(1.35f, 0.35f, 0), new Vector3(0.22f, 0.25f, 0.22f)).Rot(0, 0, 90);
            stream = Cyl(g, CathodeBlack, 0.8f);
            bucket = GlassCyl(g, GlassTint, 10).Put(new Vector3(2.2f, 0.3f, 0), new Vector3(1.1f, 0.3f, 1.1f));
            bucketFill = Cyl(g, CathodeBlack, 0.8f);
        }

        void DrawMixing(float[] e, bool cat, string tag, float t, VisualParams v)
        {
            float powder = e[(int)El.Powder], solvent = e[(int)El.Solvent], mix = e[(int)El.Mix];
            float bub = e[(int)El.Bubbles], drain = e[(int)El.Drain];
            var active = CoatOf(cat);
            var slurry = Color.Lerp(Color.Lerp(active, Color.gray, 0.35f), Color.Lerp(active, Color.black, 0.35f), v.Thickness);
            float level = 0.08f + 1.25f * solvent * (1f - drain);
            bool lumps = v.ShowDefect && v.RiskId == "agglomeration";

            liquidBody.Put(new Vector3(0, level * 0.5f + 0.06f, 0), If(solvent > 0.01f && drain < 0.995f, new Vector3(2.12f, level * 0.5f, 2.12f)));
            liquidBody.Paint(WithAlpha(Color.Lerp(Solvent, slurry, Mathf.Sqrt(mix)), Mathf.Lerp(0.35f, 1f, Phase(mix, 0f, 0.7f))), 0.85f);

            float swirl = Clock * v.Rate * 2.2f;
            for (int i = 0; i < granules.Length; i++)
            {
                var g = granules[i];
                float order = (float)i / granules.Length;
                float fall = Phase(powder, order * 0.85f, order * 0.85f + 0.12f);
                bool lump = lumps && i % 10 == 3;
                if (fall <= 0f || (mix >= 0.97f && !lump) || drain > 0.9f) { g.Hide(); continue; }
                float ang = Hash(i) * Mathf.PI * 2f;
                float r = Mathf.Sqrt(Hash(i + 50)) * 0.95f;
                // 가루 더미 (가운데가 높은 모양)
                var pile = new Vector3(Mathf.Cos(ang) * r, 0.14f + order * 0.6f * (1.15f - r), Mathf.Sin(ang) * r);
                var top = new Vector3(0.1f + (Hash(i + 9) - 0.5f) * 0.25f, 2.75f, (Hash(i + 8) - 0.5f) * 0.25f);
                var pos = Vector3.Lerp(top, pile, fall * fall);
                // 섞이면 벽 쪽까지 고르게 퍼져 돈다
                float r2 = i % 2 == 0 ? 1.04f : 0.3f + 0.7f * Hash(i + 20);
                float a2 = ang + swirl * (1.2f - 0.4f * r2);
                var spread = new Vector3(Mathf.Cos(a2) * r2, 0.12f + Hash(i + 31) * Mathf.Max(0.05f, level - 0.1f), Mathf.Sin(a2) * r2);
                pos = Vector3.Lerp(pos, spread, Mathf.Clamp01(mix * 2.2f));
                float size = (i % 7 == 0 ? 0.11f : 0.17f) * (lump ? 1.5f : 1f - 0.75f * mix);
                g.Put(pos, Vector3.one * size);
                g.Paint(lump && mix > 0.5f ? Warn : i % 7 == 0 ? Binder : i % 7 == 3 ? CarbonBlack
                    : cat ? new Color(0.28f, 0.31f, 0.40f) : new Color(0.42f, 0.42f, 0.44f), 0.2f);
            }

            float spin = tag == "stir" ? Clock * v.Rate * 420f : 0f;
            for (int i = 0; i < blades.Length; i++)
                blades[i].Put(new Vector3(0, 0.45f + i * 0.38f, 0), new Vector3(1.5f, 0.07f, 0.16f)).Rot(0, spin + i * 60f, 0);

            for (int i = 0; i < bubbles.Length; i++)
            {
                float a = Hash(i + 70) * Mathf.PI * 2f, r = i % 2 == 0 ? 1.06f : 0.8f * Hash(i + 71);
                float y = Mathf.Repeat(Hash(i + 72) + Clock * (tag == "degas" ? 0.55f : 0.12f), 1f);
                float from = (float)i / bubbles.Length * 0.8f;
                float size = (0.05f + 0.07f * Hash(i + 73)) * Phase(bub, from, from + 0.2f);
                bubbles[i].Put(new Vector3(Mathf.Cos(a) * r, 0.1f + y * level, Mathf.Sin(a) * r), Vector3.one * size);
            }

            hopper.Put(new Vector3(0.1f, 3.0f, 0), If(tag == "feed", new Vector3(0.7f, 0.45f, 0.7f)));
            pipe.Put(new Vector3(-0.7f, 2.6f, 0), If(tag == "solvent", new Vector3(0.16f, 0.5f, 0.16f)));
            bool pouring = tag == "discharge";
            if (tag == "solvent")
                stream.Put(new Vector3(-0.7f, (2.1f + level) * 0.5f, 0), new Vector3(0.09f, (2.1f - level) * 0.5f, 0.09f)).Rot(0, 0, 0).Paint(Solvent, 0.9f);
            else if (pouring && t < 0.97f)
                stream.Put(new Vector3(1.78f, 0.34f, 0), new Vector3(0.14f, 0.35f, 0.14f)).Rot(0, 0, 75).Paint(slurry, 0.85f);
            else stream.Hide();
            spout.On = pouring;
            bucket.On = pouring;
            bucketFill.Put(new Vector3(2.2f, 0.02f + 0.26f * drain, 0), If(pouring, new Vector3(1.0f, 0.26f * drain, 1.0f))).Paint(slurry, 0.85f);

            if (tag == "feed" && powder > 0.5f) Labels.Add(("활물질 + 도전재 + 바인더", new Vector3(0, 0.95f, -0.9f)));
            if (lumps && mix > 0.6f) Labels.Add(("덜 풀린 뭉침", new Vector3(0, 1.0f, -1.1f)));
        }

        // ── 코팅·건조: 호일 → 젖은 시트 → 마른 시트 → 롤 ───

        const float WebY = 1.15f, UmToUnit = 0.0011f;
        const float DieX = -1.8f, OvenIn = -0.9f, OvenOut = 1.2f, CoatEnd = 2.7f;
        P coFoil, coRollL, coRollR, coRollRCoat, die, dieHopper, dieSlurry, oven, gaugeBeam, hubL, hubR;
        P[] coSeg, steam, heaters, cracks;

        /// <summary>코팅 두께(µm) → 화면 두께 (과장). 두꺼울수록 두껍게.</summary>
        static float CoatUnit(float um) => Mathf.Clamp(um * UmToUnit, 0.025f, 0.5f);

        void BuildCoating(Transform g)
        {
            Box(g, Table).Put(new Vector3(0, -0.1f, 0), new Vector3(7f, 0.2f, 2.8f));
            for (int i = 0; i < 5; i++)
                Cyl(g, Steel, 0.6f).Put(new Vector3(-1.8f + i * 1.0f, WebY - 0.1f, 0), new Vector3(0.18f, 0.85f, 0.18f)).Rot(90, 0, 0);
            coFoil = Box(g, Alu, 0.7f, 0.3f);
            coSeg = Many(48, () => Box(g, CathodeBlack));
            coRollL = Cyl(g, Alu, 0.7f, 0.3f);
            coRollR = Cyl(g, Alu, 0.7f, 0.3f);
            coRollRCoat = Cyl(g, CathodeBlack);
            hubL = Box(g, DarkSteel);
            hubR = Box(g, DarkSteel);
            die = Box(g, ToolBlue, 0.5f);
            dieHopper = GlassBox(g, GlassTint);
            dieSlurry = Box(g, CathodeBlack, 0.8f);
            float mid = (OvenIn + OvenOut) * 0.5f, len = OvenOut - OvenIn;
            oven = GlassBox(g, GlassTint).Put(new Vector3(mid, WebY + 0.15f, 0), new Vector3(len, 1.5f, 1.9f));
            Box(g, DarkSteel).Put(new Vector3(mid, WebY + 0.98f, 0), new Vector3(len + 0.1f, 0.12f, 0.5f));
            heaters = Many(3, () => Box(g, Warn));
            steam = Many(26, () => Make(g, PrimitiveType.Sphere, new Color(1, 1, 1, 0.3f), 0.1f, 0f, true, 12));
            Box(g, DarkSteel).Put(new Vector3(1.75f, WebY + 0.8f, 0), new Vector3(0.14f, 0.14f, 1.9f));
            Box(g, DarkSteel).Put(new Vector3(1.75f, (WebY + 0.8f) * 0.5f, 0.95f), new Vector3(0.12f, WebY + 0.8f, 0.12f));
            gaugeBeam = GlassBox(g, new Color(0.2f, 1f, 0.4f, 0.7f), 13);
            cracks = Many(10, () => Box(g, Warn));
        }

        void DrawCoating(float[] e, WorkpieceSpec w, bool cat, string tag, VisualParams v)
        {
            float foil = e[(int)El.Foil], coat = e[(int)El.Coat], dry = e[(int)El.Dry], gau = e[(int)El.Gauge], roll = e[(int)El.Roll];
            float wetH = CoatUnit(w.WetUm(cat)), dryH = CoatUnit(w.DryUm(cat));
            float tail = Mathf.Lerp(-2.7f, CoatEnd, Phase(roll, 0.35f, 1f));
            float lead = Mathf.Lerp(DieX, OvenIn, coat);
            lead = Mathf.Lerp(lead, OvenOut, dry);
            lead = Mathf.Lerp(lead, 2.2f, gau);
            lead = Mathf.Lerp(lead, CoatEnd, Phase(roll, 0f, 0.15f));
            coFoil.Span(tail, Mathf.Lerp(-2.7f, CoatEnd, foil), WebY, 0.03f, 0, 1.5f).Paint(FoilOf(cat), 0.7f, 0.3f);
            float from = Mathf.Max(tail, DieX);
            float step = (lead - from) / coSeg.Length;
            // 건조로를 지난 곳일수록 마르고 얇다. 마지막엔 뒤따라오는 부분도 다 마른다
            for (int i = 0; i < coSeg.Length; i++)
            {
                float x0 = from + i * step;
                float wet = (1f - Phase(x0, OvenIn, OvenOut - 0.25f)) * (1f - Phase(roll, 0f, 0.5f));
                float h = Mathf.Lerp(dryH, wetH, wet);
                coSeg[i].Span(x0, x0 + step, WebY + 0.03f, h, 0, 1.36f);
                coSeg[i].Paint(Color.Lerp(Color.Lerp(CoatOf(cat), Color.gray, 0.28f), Color.Lerp(CoatOf(cat), Color.black, 0.35f), wet), Mathf.Lerp(0.08f, 0.92f, wet));
            }

            float left = Mathf.Lerp(1.0f, 0.85f, foil) * (1f - 0.65f * Phase(roll, 0f, 0.6f));
            var lc = new Vector3(-2.7f, WebY - left * 0.5f + 0.02f, 0);
            coRollL.Put(lc, new Vector3(left, 0.75f, left)).Rot(90, 0, 0).Paint(FoilOf(cat), 0.7f, 0.3f);
            float right = 0.25f + 0.85f * roll;
            var rc = new Vector3(CoatEnd, WebY - right * 0.5f + 0.02f, 0);
            coRollR.Put(rc, new Vector3(right, 0.75f, right)).Rot(90, 0, 0).Paint(FoilOf(cat), 0.7f, 0.3f);
            coRollRCoat.Put(rc, If(roll > 0.05f, new Vector3(right + 0.03f, 0.68f, right + 0.03f))).Rot(90, 0, 0)
                .Paint(Color.Lerp(CoatOf(cat), Color.gray, 0.2f), 0.1f);
            float turn = -Clock * v.Rate * 160f;
            hubL.Put(lc + Vector3.back * 0.78f, new Vector3(0.24f, 0.07f, 0.06f)).Rot(0, 0, turn);
            hubR.Put(rc + Vector3.back * 0.78f, new Vector3(0.24f, 0.07f, 0.06f)).Rot(0, 0, turn);

            // 슬롯 다이와 슬러리 통 (바를수록 줄어듦)
            float lift = tag == "unwind" ? 0.25f : 0f;
            float dy = WebY + wetH + lift;
            die.Put(new Vector3(DieX - 0.05f, dy + 0.4f, 0), new Vector3(0.34f, 0.7f, 1.5f));
            dieHopper.Put(new Vector3(DieX - 0.05f, dy + 1.1f, 0), new Vector3(0.6f, 0.7f, 1.2f));
            float sh = 0.62f * (1f - 0.85f * (coat * 0.35f + dry * 0.35f + gau * 0.15f + roll * 0.15f));
            dieSlurry.Put(new Vector3(DieX - 0.05f, dy + 0.78f + sh * 0.5f, 0), new Vector3(0.54f, sh, 1.12f)).Paint(Color.Lerp(CoatOf(cat), Color.black, 0.2f), 0.85f);

            var hot = FactoryLine.HeatColor(v.Heat);
            for (int i = 0; i < heaters.Length; i++)
                heaters[i].Put(new Vector3(Mathf.Lerp(OvenIn, OvenOut, (i + 0.5f) / 3f), WebY + 0.88f, 0), new Vector3(0.55f, 0.06f, 1.3f))
                    .Paint(tag == "dry" ? Color.Lerp(hot, Color.white, 0.2f + 0.15f * Mathf.Sin(Clock * 5f + i)) : Color.Lerp(DarkSteel, hot, 0.35f));
            oven.Paint(WithAlpha(Color.Lerp(new Color(1f, 0.85f, 0.6f), hot, v.Heat), tag == "dry" ? 0.15f : 0.07f), 0.8f);

            for (int i = 0; i < steam.Length; i++)
            {
                float x = Mathf.Lerp(OvenIn, OvenOut - 0.2f, Hash(i + 3));
                float up = Mathf.Repeat(Hash(i + 5) + Clock * 0.7f, 1f);
                steam[i].Put(new Vector3(x, WebY + 0.22f + up * 0.6f, (Hash(i + 6) - 0.5f) * 1.2f), If(tag == "dry" && x < lead, Vector3.one * (0.07f + 0.1f * up)));
                steam[i].Paint(new Color(0.9f, 0.95f, 1f, 0.5f * (1f - up)), 0.1f);
            }

            gaugeBeam.Put(new Vector3(1.75f, WebY + 0.4f, 0.65f * Mathf.Sin(Clock * 3f)), If(tag == "gauge", new Vector3(0.05f, 0.75f, 0.05f)));

            bool cracked = v.ShowDefect && (v.RiskId == "coating_crack" || v.RiskId == "binder_migration");
            for (int i = 0; i < cracks.Length; i++)
            {
                float x = Mathf.Lerp(OvenIn + 1.2f, 2.1f, (i + 0.5f) / cracks.Length);
                cracks[i].Put(new Vector3(x, WebY + 0.035f + dryH + 0.02f, (Hash(i + 40) - 0.5f) * 1.0f),
                    If(cracked && x < lead && x > tail, new Vector3(0.03f, 0.015f, 0.35f))).Rot(0, 60f * (Hash(i + 41) - 0.5f), 0);
            }
            if (tag == "unwind" && foil > 0.3f) Labels.Add(("아직 빈 호일", new Vector3(-0.3f, WebY + 0.1f, -0.75f)));
            if (tag == "die" && coat > 0.3f) Labels.Add(("젖은 코팅", new Vector3(-1.3f, WebY + wetH + 0.08f, -0.7f)));
            if (tag == "dry")
            {
                Labels.Add(("젖음 (두꺼움)", new Vector3(-1.2f, WebY + wetH + 0.08f, -0.7f)));
                if (dry > 0.8f) Labels.Add(("마름 (얇음)", new Vector3(OvenOut - 0.2f, WebY + dryH + 0.08f, -0.7f)));
            }
            if (tag == "gauge" && cracked) Labels.Add(("갈라진 자리", new Vector3(1.4f, WebY + dryH + 0.08f, -0.4f)));
        }

        // ── 롤프레스·슬리터 ──────────────────────────────

        const float NipX = -0.6f, BladeX = 0.95f;
        P[] rsThick, rsThin, rsStripA, rsStripB, rsBlades, rsRolls, rsMarks, rsNips, rsEdge, rsBurr;
        static readonly float[] SlitBladeZ = { -0.55f, 0f, 0.55f };
        P rsRollL, rsRollLCoat;

        void BuildPress(Transform g)
        {
            Box(g, Table).Put(new Vector3(0, -0.1f, 0), new Vector3(7f, 0.2f, 2.8f));
            rsThick = Many(3, () => Box(g, CathodeBlack));
            rsThin = Many(3, () => Box(g, CathodeBlack));
            rsStripA = Many(3, () => Box(g, CathodeBlack));
            rsStripB = Many(3, () => Box(g, CathodeBlack));
            rsRollL = Cyl(g, Alu, 0.7f, 0.3f);
            rsRollLCoat = Cyl(g, CathodeBlack);
            rsRolls = Many(4, () => Cyl(g, CathodeBlack));
            rsNips = Many(2, () => Cyl(g, Steel, 0.85f, 0.4f));
            rsMarks = Many(4, () => Box(g, DarkSteel));
            rsBlades = Many(3, () => Cyl(g, Alu, 0.9f, 0.5f));
            rsEdge = Many(2, () => Box(g, Alu, 0.7f, 0.3f));
            rsBurr = Many(8, () => Box(g, Warn));
        }

        /// <summary>양면 코팅 전극: 아래 코팅 + 호일 + 위 코팅. y는 가운데 높이.</summary>
        static void Sandwich(P[] a, float x0, float x1, float y, float coatH, float z, float d, Color coat, Color foil, float smooth)
        {
            a[0].Span(x0, x1, y - 0.015f - coatH, coatH, z, d).Paint(coat, smooth);
            a[1].Span(x0, x1, y - 0.015f, 0.03f, z, d + 0.08f).Paint(foil, 0.7f, 0.3f);
            a[2].Span(x0, x1, y + 0.015f, coatH, z, d).Paint(coat, smooth);
        }

        void DrawPress(float[] e, WorkpieceSpec w, bool cat, string tag, VisualParams v)
        {
            float feed = e[(int)El.Feed], press = e[(int)El.Press], slit = e[(int)El.Slit], rew = e[(int)El.Rewind];
            float hT = CoatUnit(w.DryUm(cat)) * 1.5f, hP = CoatUnit(w.PressedUm(cat)) * 1.5f;
            var dryC = Color.Lerp(CoatOf(cat), Color.gray, 0.28f);
            var pressedC = Color.Lerp(CoatOf(cat), Color.white, 0.06f);
            string bad = v.ShowDefect ? v.RiskId : null;
            if (bad == "particle_crack") pressedC = Color.Lerp(pressedC, Warn, 0.25f);
            var foil = FoilOf(cat);
            float tail = Mathf.Lerp(-2.6f, 2.6f, Phase(rew, 0.2f, 1f));
            Sandwich(rsThick, tail, Mathf.Lerp(-2.6f, NipX, feed), WebY, hT, 0, 1.3f, dryC, foil, 0.08f);
            Sandwich(rsThin, Mathf.Max(tail, NipX), Mathf.Lerp(NipX, BladeX, press), WebY, hP, 0, 1.3f, pressedC, foil, 0.6f);
            float end = Mathf.Lerp(BladeX, 2.6f, slit);
            const float gap = 0.08f;
            // 칼 뒤에서 갈라진 띠는 서로 벌어지고, 가장자리 자투리는 바깥 아래로 빠진다
            float x0 = Mathf.Max(tail, BladeX);
            int lane = 0, edgeK = 0;
            foreach (var (z0, z1, scrap) in MachineCycle.SlitLanes(SlitBladeZ, -0.65f, 0.65f))
            {
                float zc = (z0 + z1) * 0.5f, d = z1 - z0 - 0.02f;
                if (!scrap)
                {
                    Sandwich(lane == 0 ? rsStripA : rsStripB, x0, end, WebY, hP, zc + Mathf.Sign(zc) * gap, d, pressedC, foil, 0.6f);
                    lane++;
                    continue;
                }
                float len = Mathf.Max(0f, end - x0) * 0.6f;
                rsEdge[edgeK++].Put(new Vector3(x0 + len * 0.5f, WebY - len * 0.2f, zc + Mathf.Sign(zc) * (gap + len * 0.15f)), If(len > 0.01f, new Vector3(len, 0.02f, d)))
                    .Rot(0, Mathf.Sign(zc) * -10f, -22f);
            }
            bool burr = bad == "burr" || v.Wear > 0.6f;
            for (int i = 0; i < rsBurr.Length; i++)
            {
                float bx = x0 + (i / 2 + 0.5f) * 0.28f;
                rsBurr[i].Put(new Vector3(bx, WebY + hP + 0.02f, (i % 2 == 0 ? -1f : 1f) * gap * 0.6f), If(burr && bx < end, new Vector3(0.035f, 0.05f, 0.035f))).Rot(0, 45, 20);
            }

            float left = 1.1f * (1f - 0.1f * feed - 0.1f * press - 0.1f * slit) * (1f - 0.75f * rew);
            var lc = new Vector3(-2.6f, WebY - left * 0.5f, 0);
            rsRollL.Put(lc, new Vector3(left * 0.97f, 0.72f, left * 0.97f)).Rot(90, 0, 0).Paint(foil, 0.7f, 0.3f);
            rsRollLCoat.Put(lc, new Vector3(left, 0.65f, left)).Rot(90, 0, 0).Paint(dryC, 0.08f);
            for (int i = 0; i < 2; i++)
            {
                float z = (i == 0 ? -1f : 1f) * (0.33f + gap);
                float r = 0.22f + 0.75f * rew;
                bool on = slit > 0.9f;
                rsRolls[i * 2].Put(new Vector3(2.6f, WebY - r * 0.5f, z), If(on, new Vector3(r, 0.3f, r))).Rot(90, 0, 0).Paint(pressedC, 0.5f);
                rsRolls[i * 2 + 1].Put(new Vector3(2.6f, WebY - r * 0.5f, z), If(on, new Vector3(r * 0.95f, 0.35f, r * 0.95f))).Rot(90, 0, 0).Paint(foil, 0.7f, 0.3f);
            }

            // 압착 롤: 롤 사이 간격 = 압착 뒤 두께 (세게 누르면 더 가까움)
            const float R = 0.45f;
            float nip = hP + 0.015f;
            float spin = tag == "feed" ? 0f : Clock * v.Rate * 150f;
            for (int i = 0; i < 2; i++)
            {
                float y = i == 0 ? WebY + nip + R : WebY - nip - R;
                rsNips[i].Put(new Vector3(NipX, y, 0), new Vector3(R * 2, 0.95f, R * 2)).Rot(90, 0, 0);
                for (int k = 0; k < 2; k++)
                    rsMarks[i * 2 + k].Put(new Vector3(NipX, y, -0.97f), new Vector3(R * 1.5f, 0.07f, 0.04f)).Rot(0, 0, (i == 0 ? -spin : spin) + k * 90f);
            }
            for (int i = 0; i < 3; i++)
                rsBlades[i].Put(new Vector3(BladeX, WebY + 0.24f, SlitBladeZ[i]), new Vector3(0.62f, 0.015f, 0.62f)).Rot(90, 0, 0)
                    .Paint(Color.Lerp(Alu, new Color(0.6f, 0.38f, 0.2f), v.Wear), 0.8f, 0.5f);
            if (tag == "press")
            {
                Labels.Add(("압착 전 (두꺼움)", new Vector3(-1.7f, WebY + hT + 0.06f, -0.65f)));
                if (press > 0.35f) Labels.Add((bad == "particle_crack" ? "압착 후 (입자 균열 주의)" : "압착 후 (얇음)", new Vector3(0.35f, WebY + hP + 0.06f, -0.65f)));
            }
            if (tag == "slit" && slit > 0.3f)
            {
                Labels.Add((burr ? "가장자리 버(거친 부분)" : "두 줄로 갈라짐", new Vector3(1.5f, WebY + hP + 0.05f, 0)));
                Labels.Add(("잘려 나가는 가장자리", new Vector3(BladeX + 0.6f, WebY - 0.2f, -0.95f)));
            }
        }

        // ── 노칭·진공건조: 시트 → 낱장 전극 ───────────────

        const int NotchPieces = 4;
        P[] ndCoat, ndFoil, ndTab, ndScrapL, ndScrapR, ndTrays, droplets;
        P ndCutter, ndBeam, ndDome, ndPump;

        void BuildNotch(Transform g)
        {
            Box(g, Table).Put(new Vector3(0.6f, -0.1f, 0.1f), new Vector3(7.4f, 0.2f, 5.2f));
            int n = NotchPieces * 2;
            ndCoat = Many(n, () => Box(g, CathodeBlack));
            ndFoil = Many(n, () => Box(g, Alu, 0.7f, 0.3f));
            ndTab = Many(n, () => Box(g, Alu, 0.7f, 0.3f));
            ndScrapL = Many(n, () => Box(g, Alu, 0.7f, 0.3f));
            ndScrapR = Many(n, () => Box(g, Alu, 0.7f, 0.3f));
            ndTrays = Many(2, () => Box(g, DarkSteel));
            ndCutter = Box(g, Steel, 0.6f);
            ndBeam = GlassBox(g, new Color(1f, 0.2f, 0.15f, 0.85f), 13);
            droplets = Many(40, () => Ball(g, Liquid, 0.9f));
            ndDome = GlassBox(g, GlassTint, 12);
            ndPump = Cyl(g, Steel, 0.6f);
        }

        void DrawNotch(WorkpieceState s, WorkpieceSpec w, string tag, float t, VisualParams v)
        {
            float strip = s[Ce.Strip], notch = s[Ce.Notch], sheets = s[Ce.Sheets], dried = s[Ce.Dried];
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
                ndTrays[row].Put(new Vector3(trayX, 0.02f, z0 + 0.1f * TabSide(cat)), new Vector3(pw + 0.25f, 0.04f, ph + 0.5f));
                for (int i = 0; i < NotchPieces; i++)
                {
                    int k = row * NotchPieces + i;
                    float x = slide - total * 0.5f + pw * (i + 0.5f);
                    float q = head - i;
                    float cut = MachineCycle.DeformOnce("notching", q);
                    // 낱장 이송: 오른쪽 것부터 들려서 트레이에 쌓인다
                    int turn = NotchPieces - 1 - i;
                    float mv = Ease(Phase(sheets, (float)turn / NotchPieces, (turn + 1f) / NotchPieces));
                    var pos = Vector3.Lerp(new Vector3(x, 0.06f, z0), new Vector3(trayX, 0.07f + turn * (th + 0.03f), z0), mv) + Vector3.up * (0.7f * Bell(mv));
                    float cw = (pw - 0.035f * cut) * big;
                    ndCoat[k].Put(pos, new Vector3(cw, th, ph * big)).Paint(CoatOf(cat), 0.4f);
                    ndFoil[k].Put(pos, new Vector3(cw + 0.006f, 0.016f, ph * big + 0.006f)).Paint(FoilOf(cat), 0.7f, 0.3f);
                    // 탭은 남고 양옆 조각은 떨어진다
                    float tabW = pw * TabWidth, tabX = 0f, side = TabSide(cat);   // 양방향 셀: 탭이 서로 반대쪽
                    float edgeZ = side * (ph * big * 0.5f + margin * 0.5f);
                    ndTab[k].Put(pos + new Vector3(tabX, 0, edgeZ), new Vector3(tabW, 0.018f, margin)).Paint(FoilOf(cat), 0.7f, 0.3f);
                    float lw = pw * 0.5f + tabX - tabW * 0.5f, rw = pw * 0.5f - tabX - tabW * 0.5f;
                    float drop = q >= 1f ? 1f : Phase(q, 0.58f, 1f);
                    float keep = 1f - Phase(drop, 0.6f, 1f);
                    var fall = new Vector3(0, 0.35f * Bell(drop), 0.5f * drop * side);
                    var b = new Vector3(x, 0.06f, z0 + edgeZ) + fall;
                    ndScrapL[k].Put(b + Vector3.right * (-pw * 0.5f + lw * 0.5f), new Vector3(lw, 0.018f, margin) * keep).Rot(drop * 70f * side, 0, drop * -25f).Paint(FoilOf(cat), 0.7f, 0.3f);
                    ndScrapR[k].Put(b + Vector3.right * (pw * 0.5f - rw * 0.5f), new Vector3(rw, 0.018f, margin) * keep).Rot(drop * 60f * side, 0, drop * 30f).Paint(FoilOf(cat), 0.7f, 0.3f);
                }
            }
            bool cutting = tag == "notch";
            int at = Mathf.Min(NotchPieces - 1, Mathf.FloorToInt(head));
            float cq = Mathf.Clamp01(head - at), span = backZ - frontZ + ph + 0.8f, midZ = (frontZ + backZ) * 0.5f;
            float cx = slide - total * 0.5f + pw * (at + 0.5f);
            // 금형: 사이클대로 내려와 닿는 순간 자른다 · 레이저: 빔이 칸을 가로질러 탭 윤곽을 따라감
            float punch = 1f - MachineCycle.Tool01("notching", Mathf.Min(cq, 0.9999f));
            float trace = Phase(cq, 0.35f, 0.6f);
            ndBeam.Put(new Vector3(cx - pw * 0.5f + pw * trace, 0.7f, midZ), If(cutting && v.Laser && trace > 0f && trace < 1f, new Vector3(0.035f, 1.3f, span)));
            ndBeam.Paint(new Color(1f, 0.25f, 0.2f, 0.28f + 0.2f * Mathf.Abs(Mathf.Sin(Clock * 30f))), 0.1f);
            ndCutter.Put(new Vector3(cx, v.Laser ? 1.45f : 0.3f + 0.75f * punch, midZ), If(cutting, new Vector3(v.Laser ? 0.28f : pw * 0.95f, v.Laser ? 0.2f : 0.5f, span)));

            float dome = tag == "dry" ? Ease(Phase(t, 0f, 0.15f)) : 0f;
            ndDome.Put(new Vector3(trayX, 0.75f + 1.6f * (1f - dome), midZ), If(dome > 0f, new Vector3(pw + 0.9f, 1.4f, span + 0.3f)));
            ndPump.Put(new Vector3(trayX + pw * 0.5f + 0.75f, 0.35f, midZ), If(dome > 0f, new Vector3(0.4f, 0.35f, 0.4f)));
            for (int i = 0; i < droplets.Length; i++)
            {
                float from = i * 0.8f / droplets.Length;
                float gone = Phase(dried, from, from + 0.2f);
                var b = new Vector3(trayX + (Hash(i) - 0.5f) * pw, 0.4f, (Hash(i + 1.5f) - 0.5f) * ph + (i % 2 == 0 ? frontZ : backZ));
                droplets[i].Put(b + new Vector3(gone * 0.5f, gone * 0.8f, 0), If(tag == "dry" && gone < 1f, Vector3.one * (0.08f * (1f - gone * 0.7f))));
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
