// 원통형 셀 한 개를 그리는 공용 부품: 캔 · 젤리롤 · 집전판(탭) · 캡 · 개스킷 · 튜브 · 전해액 (docs/design/14_cylindrical.md).
// 조립·활성화·완성품 장면이 모두 이 부품을 쓰므로 장면이 바뀌어도 셀 모습이 같다. 셀은 세워 두고 열린 끝이 위(+y), 바닥이 y = 0이다.
using System;
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        /// <summary>캔 하나를 어떻게 그릴지. 기본값은 아무것도 없는 상태.</summary>
        internal struct CanLook
        {
            /// <summary>앞쪽을 잘라내 속을 보이는 각도 (0 = 안 자름).</summary>
            public float Cut;
            public bool Can, Roll, Cap;
            /// <summary>홈 깊이 (1 = 추천 깊이) · 캔 끝이 말린 정도 (0~1).</summary>
            public float Bead, Crimp;
            /// <summary>젤리롤 위아래 집전판(탭리스) 또는 탭(탭 방식)이 붙은 정도 (0~1).</summary>
            public float Joined;
            /// <summary>튜브를 씌운 정도 (0 없음, 0~1 줄어듦) · 구멍 막음 (0~1).</summary>
            public float Sleeve, Plug;
            /// <summary>전해액 높이 (0~1) · 위아래에서 젖어 든 정도 (0~1) · 가운데가 덜 젖음.</summary>
            public float Liquid, Wet;
            public bool DryCore;
            /// <summary>제자리에서 위로 옮긴 거리 (mm).</summary>
            public float RollLift, CapLift, SleeveLift;

            /// <summary>작업물 상태 그대로의 모습.</summary>
            public static CanLook Of(WorkpieceState s, WorkpieceSpec w) => new CanLook
            {
                Can = s[Cy.Insert] > 0f, Roll = s[Cy.Wind] > 0f, Cap = s[Cy.Cap] > 0f,
                Bead = s[Cy.Bead] * w.BeadPct / 100f, Crimp = s[Cy.Crimp] * Mathf.Lerp(0.7f, 1f, w.CrimpSeal),
                Joined = w.Tabless ? s[Cy.Disc] : s[Cy.Tab], Sleeve = s[Cy.Sleeve], Plug = s[Cy.Plug],
                Liquid = s[Cy.Fill] * (1f - s[Ce.Wet]), Wet = s[Ce.Wet],
            };
        }

        /// <summary>원통형 장면의 셀 높이 (무대 단위). 규격이 달라도 화면에 꽉 차게 높이를 맞춘다.</summary>
        internal const float CanStageHeight = 1.5f;
        /// <summary>mm → 무대 단위 (원통형 장면).</summary>
        internal static float CanScale(WorkpieceSpec w) => CanStageHeight / Mathf.Max(1f, w.HeightMm);

        static readonly Color CanSteel = new Color(0.74f, 0.76f, 0.79f);
        static readonly Color SleeveColor = new Color(0.20f, 0.42f, 0.62f);
        static readonly Color GasketColor = new Color(0.16f, 0.17f, 0.19f);
        static readonly Color GraphiteCut = new Color(0.33f, 0.32f, 0.33f);

        internal sealed class CanView
        {
            const int Turns = WorkpieceSpec.MaxShownTurns;
            public readonly Transform T;
            readonly Transform rollRoot;
            readonly LatheMesh can, cap, gasket, sleeve, discTop, discLow, liquid, wet, dry;
            readonly BandMesh cathode, anode, separator;
            readonly P tabTop, tabLow, stud, studRing, plug;
            readonly Vector2[] outer = new Vector2[CanProfile.Points], inner = new Vector2[CanProfile.Points];
            readonly Vector2[] a = new Vector2[CanProfile.Points], b = new Vector2[CanProfile.Points];

            /// <summary>마지막으로 그린 캔의 치수 (mm)와 배율.</summary>
            public CanShape Shape { get; private set; }
            public float Scale { get; private set; }

            /// <param name="rollSides">층의 둘레 칸 수. 옆에 놓이는 셀은 적게 해서 삼각형을 줄인다.</param>
            public CanView(Transform parent, string name, int rollSides = 40)
            {
                T = new GameObject(name).transform;
                T.SetParent(parent, false);
                rollRoot = new GameObject("젤리롤").transform;
                rollRoot.SetParent(T, false);
                cathode = new BandMesh(rollRoot, "양극 층", Solid, Turns, false, rollSides);
                anode = new BandMesh(rollRoot, "음극 층", Solid, Turns, true, rollSides);
                separator = new BandMesh(rollRoot, "분리막 층", Solid, Turns * 2, true, rollSides);
                discTop = new LatheMesh(rollRoot, "위 집전판", Solid, 2);
                discLow = new LatheMesh(rollRoot, "아래 집전판", Solid, 2);
                tabTop = Box(rollRoot, Alu, 0.7f, 0.4f);
                tabLow = Box(rollRoot, Steel, 0.7f, 0.4f);
                wet = new LatheMesh(rollRoot, "젖은 곳", Glass, 5);
                dry = new LatheMesh(rollRoot, "덜 젖은 곳", Glass, 2);
                can = new LatheMesh(T, "캔", Solid, CanProfile.Points);
                cap = new LatheMesh(T, "캡", Solid, 6);
                gasket = new LatheMesh(T, "개스킷", Solid, 4);
                sleeve = new LatheMesh(T, "튜브", Solid, CanProfile.Points);
                liquid = new LatheMesh(T, "전해액", Glass, 2);
                stud = Cyl(T, Alu, 0.75f, 0.6f);
                studRing = Cyl(T, GasketColor, 0.3f);
                plug = Cyl(T, Alu, 0.8f, 0.6f);
                foreach (var m in new[] { wet, dry, liquid }) m.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            public bool On { set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); } }

            // 매 프레임 부르므로 배열을 만들지 않게 인자를 하나씩 받는다.
            static int Key(float a, float b, float c, float d, float e, float f = 0, float g = 0, float h = 0) =>
                Mix(Mix(Mix(Mix(Mix(Mix(Mix(Mix(17, a), b), c), d), e), f), g), h);
            static int Mix(int key, float x) => unchecked(key * 486187739 + Mathf.RoundToInt(x * 1000f));

            public void Draw(WorkpieceSpec w, in CanLook k, float scale)
            {
                On = true;
                var c = CanProfile.Of(w);
                Shape = c;
                Scale = scale;
                float cut = Mathf.Clamp(k.Cut, 0f, 300f), R = c.R, ri = c.InnerR;
                int n = CanProfile.Fill(c, k.Bead, k.Crimp, outer, inner);

                can.On = k.Can;
                if (k.Can)
                {
                    can.Shape(Key(R, c.Height, k.Bead, k.Crimp, cut, scale * 1000f), outer, inner, n, cut, scale);
                    can.Paint(CanSteel, 0.72f, 0.85f);
                }
                DrawRoll(w, c, k, cut, scale);
                DrawCap(w, c, k, cut, scale);

                // 튜브: 캔 옆면을 덮고 위아래 모서리를 살짝 감싼다. 씌운 직후는 헐렁하고 데우면 달라붙는다
                sleeve.On = k.Sleeve > 0f;
                if (k.Sleeve > 0f)
                {
                    float gap = 0.12f + 0.9f * (1f - k.Sleeve), th = 0.022f * R;
                    int m = 0;
                    void Add(float r, float y)
                    {
                        a[m] = new Vector2(r + gap + th, y);
                        b[m] = new Vector2(r + gap, y);
                        m++;
                    }
                    Add(R * 0.90f, -gap - th * 0.5f);
                    Add(R, 0.02f * R);
                    int groove = 0;
                    for (int i = 4; i < n && outer[i].y <= c.Height - c.Bend + 1e-3f; i++)
                    {
                        // 튜브는 홈의 절반쯤만 따라 들어간다
                        Add(Mathf.Lerp(R, outer[i].x, 0.6f * k.Sleeve), outer[i].y);
                        groove = i;
                    }
                    for (int i = groove + 1; i < n && outer[i].x > R * 0.86f; i++)
                    {
                        a[m] = new Vector2(outer[i].x, outer[i].y + gap + th);
                        b[m] = new Vector2(outer[i].x, outer[i].y + gap);
                        m++;
                    }
                    sleeve.Shape(Key(R, c.Height, k.Bead, k.Crimp, k.Sleeve, cut, scale * 1000f), a, b, m, cut, scale);
                    sleeve.Paint(SleeveColor, 0.62f, 0f);
                    sleeve.T.localPosition = Vector3.up * (k.SleeveLift * scale);
                }

                // 바닥 단자 (탭리스): 캔과 고무로 떨어진 양극 단자
                float sr = R * 0.24f;
                bool bottom = k.Can && w.Tabless;
                stud.Put(new Vector3(0, (c.Base * 0.5f - 0.35f) * scale, 0), If(bottom, new Vector3(sr * 2f, c.Base * 0.5f + 0.5f, sr * 2f) * scale));
                studRing.Put(new Vector3(0, (c.Base * 0.5f - 0.1f) * scale, 0), If(bottom, new Vector3(sr * 2.5f, c.Base * 0.5f + 0.2f, sr * 2.5f) * scale));

                // 전해액: 캔 안쪽을 채운 높이. 잘린 면보다 조금 앞에 그려 겹쳐 보이지 않게
                bool wetPool = k.Can && k.Liquid > 0.01f;
                liquid.On = wetPool;
                if (wetPool)
                {
                    float top = Mathf.Lerp(c.Base + 0.2f, c.GrooveY - c.GrooveHalf, k.Liquid), r = ri * 0.985f;
                    Solidify(liquid, r, c.Base + 0.05f, top, Mathf.Max(0f, cut - 1.2f), scale);
                    liquid.Paint(WithAlpha(Liquid, 0.38f), 0.9f, 0f);
                    liquid.R.sortingOrder = 6;
                }
            }

            /// <summary>속이 찬 원기둥 (잘리면 절단면이 보인다).</summary>
            void Solidify(LatheMesh m, float r, float y0, float y1, float cut, float scale)
            {
                a[0] = new Vector2(r, y0); a[1] = new Vector2(r, y1);
                b[0] = new Vector2(0, y0); b[1] = new Vector2(0, y1);
                m.Shape(Key(r, y0, y1, cut, scale * 1000f), a, b, 2, cut, scale);
            }

            void DrawRoll(WorkpieceSpec w, in CanShape c, in CanLook k, float cut, float scale)
            {
                rollRoot.gameObject.SetActive(k.Roll);
                if (!k.Roll) return;
                rollRoot.localPosition = Vector3.up * (k.RollLift * scale);
                float r0 = w.CoreMm * 0.5f, r1 = Mathf.Min(w.RollMm * 0.5f, c.InnerR * 0.985f);
                int n = w.ShownTurns;
                float p = (r1 - r0) / n, y0 = c.RollBottom, y1 = c.RollTop, inset = (y1 - y0) * 0.012f;
                // 정렬 공차만큼 바깥으로 갈수록 층이 밀려 올라간다 (과장)
                float cone = Mathf.Min((y1 - y0) * 0.03f, w.TolMm * 1.6f);
                int key = Key(r0, r1, n, y0, y1, cone, cut, scale * 1000f);
                anode.Shape(key, n, r0 * scale, p * scale, p * 0.36f * scale, (y0 + inset) * scale, (y1 - inset) * scale, cone * scale, cut);
                cathode.Shape(key, n, (r0 + p * 0.5f) * scale, p * scale, p * 0.36f * scale, (y0 + inset * 2f) * scale, (y1 - inset * 2f) * scale, 0f, cut);
                separator.Shape(key, n * 2, (r0 + p * 0.37f) * scale, p * 0.5f * scale, p * 0.12f * scale, y0 * scale, y1 * scale, cone * scale, cut);
                anode.Paint(GraphiteCut, 0.35f, 0f);
                cathode.Paint(CathodeBlack, 0.35f, 0f);
                separator.Paint(Separator, 0.15f, 0f);

                // 탭리스: 위 = 음극 집전판(구리, 캔 어깨에 닿음), 아래 = 양극 집전판(알루미늄, 단자에 닿음)
                bool discs = w.Tabless && k.Joined > 0f;
                float th = c.Dia * 0.018f, drop = (1f - Ease(k.Joined)) * c.Dia * 0.5f;
                Plate(discTop, discs, r0, r1 * 0.96f, y1 + drop, th, cut, scale, Copper);
                Plate(discLow, discs, 0.05f, r1 * 0.90f, y0 - th - drop, th, cut, scale, Alu);
                // 탭 방식: 위 = 양극 알루미늄 탭, 아래 = 음극 탭 (둘 다 뒤쪽에 두어 잘라 봐도 남는다)
                bool tabs = !w.Tabless && k.Joined > 0f;
                float tw = c.Dia * 0.16f, up = Mathf.Max(0.5f, c.Seat - y1);
                tabTop.Put(new Vector3(0, y1 + up * 0.5f, r0 + (r1 - r0) * 0.3f) * scale, If(tabs, new Vector3(tw, up * k.Joined, c.Dia * 0.014f) * scale)).Paint(Alu, 0.7f, 0.5f);
                tabLow.Put(new Vector3(0, y0 - c.Dia * 0.008f, r1 * 0.45f) * scale, If(tabs, new Vector3(tw, c.Dia * 0.014f, r1 * 0.95f) * scale)).Paint(Steel, 0.7f, 0.5f);

                // 젖은 곳: 위아래 끝에서 가운데로
                bool wets = k.Wet > 0.01f && cut > 0f;
                wet.On = wets;
                float h = y1 - y0, reach = h * 0.5f * Mathf.Clamp01(k.Wet) * (k.DryCore ? 0.72f : 1.001f);
                if (wets)
                {
                    a[0] = new Vector2(r1, y0); a[1] = new Vector2(r1, y0 + reach); a[2] = new Vector2(float.NaN, 0); a[3] = new Vector2(r1, y1 - reach); a[4] = new Vector2(r1, y1);
                    for (int i = 0; i < 5; i++) b[i] = new Vector2(i == 2 ? float.NaN : r0, a[i].y);
                    wet.Shape(Key(r0, r1, y0, y1, reach, cut, scale * 1000f), a, b, 5, cut - 1.5f, scale);
                    wet.Paint(WithAlpha(new Color(0.12f, 0.45f, 0.95f), 0.50f), 0.9f, 0f);
                    wet.R.sortingOrder = 7;
                }
                bool core = wets && k.DryCore && k.Wet > 0.9f;
                dry.On = core;
                if (core)
                {
                    a[0] = new Vector2(r1, y0 + reach); a[1] = new Vector2(r1, y1 - reach);
                    b[0] = new Vector2(r0, a[0].y); b[1] = new Vector2(r0, a[1].y);
                    dry.Shape(Key(r0, r1, y0, y1, reach, cut, scale * 1000f), a, b, 2, cut - 1.5f, scale);
                    dry.Paint(WithAlpha(Warn, 0.55f), 0.3f, 0f);
                    dry.R.sortingOrder = 7;
                }
            }

            void Plate(LatheMesh m, bool on, float r0, float r1, float y, float th, float cut, float scale, Color color)
            {
                m.On = on;
                if (!on) return;
                a[0] = new Vector2(r1, y + th); a[1] = new Vector2(r0, y + th);
                b[0] = new Vector2(r1, y); b[1] = new Vector2(r0, y);
                m.Shape(Key(r0, r1, y, th, cut, scale * 1000f), a, b, 2, cut, scale);
                m.Paint(color, 0.72f, 0.7f);
            }

            void DrawCap(WorkpieceSpec w, in CanShape c, in CanLook k, float cut, float scale)
            {
                cap.On = gasket.On = k.Cap;
                plug.On = k.Cap && k.Plug > 0f;
                if (!k.Cap) return;
                var at = Vector3.up * (k.CapLift * scale);
                float gw = c.Dia * 0.03f, rc = c.InnerR - gw, seat = c.Seat;
                float room = c.Height - c.Wall - seat, rim = room * 0.45f, th = Mathf.Max(0.5f, c.Dia * 0.02f);
                int m = 0;
                void Add(float r, float y0, float y1)
                {
                    a[m] = new Vector2(r, y1);
                    b[m] = new Vector2(r, y0);
                    m++;
                }
                Add(rc, seat, seat + rim);
                if (w.Tabless)
                {
                    // 평평한 캡, 가운데 주액 구멍
                    Add(rc * 0.80f, seat, seat + rim);
                    Add(rc * 0.74f, seat + rim - th * 1.6f, seat + rim * 0.75f);
                    Add(c.R * 0.10f, seat + rim - th * 1.6f, seat + rim * 0.75f);
                }
                else
                {
                    // 가운데가 솟은 ＋ 단자
                    float nub = c.Height + c.Dia * 0.012f;
                    Add(rc * 0.62f, seat, seat + rim);
                    Add(rc * 0.52f, nub - th, nub);
                    Add(0f, nub - th, nub);
                }
                cap.Shape(Key(rc, seat, rim, cut, scale * 1000f), a, b, m, cut, scale);
                cap.Paint(new Color(0.84f, 0.85f, 0.87f), 0.78f, 0.85f);
                cap.T.localPosition = at;

                // 고무 고리: 캡 옆면을 감싸고, 말리면 위로도 물린다
                float ri = c.InnerR * 0.998f, y2 = Mathf.Lerp(seat + rim + room * 0.5f, c.Height - c.Wall * 1.05f, k.Crimp), lap = Mathf.Lerp(0f, c.Lip * 0.8f, k.Crimp);
                a[0] = new Vector2(ri, seat); b[0] = new Vector2(rc, seat);
                a[1] = new Vector2(ri, seat + rim); b[1] = new Vector2(rc, seat + rim);
                a[2] = a[1]; b[2] = new Vector2(rc - lap, seat + rim);
                a[3] = new Vector2(ri - c.Bend * 0.5f * k.Crimp, y2); b[3] = new Vector2(rc - lap, y2);
                gasket.Shape(Key(ri, seat, rim, y2, lap, cut, scale * 1000f), a, b, 4, cut, scale);
                gasket.Paint(GasketColor, 0.3f, 0f);
                gasket.T.localPosition = at;

                float pr = c.R * 0.15f, py = seat + rim + c.Dia * 0.2f * (1f - Ease(k.Plug));
                plug.Put(new Vector3(0, py, 0) * scale + at, If(w.Tabless && k.Plug > 0f, new Vector3(pr * 2f, rim * 0.28f, pr * 2f) * scale)).Paint(Alu, 0.8f, 0.6f);
            }

            public void Dispose()
            {
                foreach (var m in new[] { can, cap, gasket, sleeve, discTop, discLow, liquid, wet, dry }) m.Dispose();
                foreach (var m in new[] { cathode, anode, separator }) m.Dispose();
            }
        }
    }
}
