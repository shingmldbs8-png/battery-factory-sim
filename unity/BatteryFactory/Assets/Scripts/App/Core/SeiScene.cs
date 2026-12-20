// SEI 애니메이션의 장면 계산 (docs/design/11_sei_animation.md 11.4).
// 그리기와 분리해 시간·변수만으로 위치를 정한다 → 단위 테스트 UT-60~65.
// 좌표는 그림 칸 안의 비율 (x: 왼쪽 0 → 오른쪽 1, y: 위 0 → 아래 1). 크기·개수는 과장 표현이다.
using System;
using System.Collections.Generic;
using BatteryFactory.Sim;
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>엔진 결과(포메이션) → 그림 변수. 모두 경향(trend) 값이다.</summary>
    public sealed class SeiParams
    {
        /// <summary>엔진 기준값: SEI 품질 1, 가스 0.5, ICE 0.88 (sim/process/formation.py).</summary>
        public const float RefQuality = 1f, RefGas = 0.5f, RefIce = 0.88f;
        public const int IonCount = 24;

        public float Quality = RefQuality;
        public float Gas = RefGas;
        public float Ice = RefIce;
        /// <summary>충전 속도 배율 (0.5 ~ 2). VisualParams.Rate와 같다.</summary>
        public float Rate = 1f;
        /// <summary>엔진 결과로 채웠는지 (아니면 기준값).</summary>
        public bool FromResult;

        /// <summary>막 고르기 (1 = 고른 띠, 0 = 울퉁불퉁).</summary>
        public float Uniform => Mathf.Clamp01((Quality - 0.3f) / 0.7f);
        public int Cracks => Mathf.RoundToInt(3f * (1f - Uniform));
        public int Bubbles => Mathf.Clamp(Mathf.RoundToInt(6f + 10f * (Gas - 0.5f)), 3, 16);
        /// <summary>막에 갇혀 돌아오지 않는 리튬 이온 수 (24개 중).</summary>
        public int Trapped => Mathf.Clamp(Mathf.RoundToInt(IonCount * (1f - Ice)), 0, IonCount);
        /// <summary>다 자란 막 두께 (기준 1).</summary>
        public float FinalThickness => 1f + 0.5f * (1f - Uniform);

        public static SeiParams Reference(float rate = 1f) => new SeiParams { Rate = rate };

        /// <summary>포메이션 공정 결과에서. 값이 없으면 기준값을 쓴다.</summary>
        public static SeiParams From(StepResult formation, float rate)
        {
            var p = Reference(rate);
            if (formation?.Outputs == null) return p;
            float? Get(string k) => formation.Outputs.TryGetValue(k, out var m) && m != null ? (float?)(float)m.Value : null;
            var q = Get("sei_quality_idx");
            var g = Get("gas_idx");
            var ice = Get("ice_pct");
            if (q.HasValue) p.Quality = q.Value;
            if (g.HasValue) p.Gas = g.Value;
            if (ice.HasValue) p.Ice = ice.Value / 100f;
            p.FromResult = q.HasValue || g.HasValue || ice.HasValue;
            return p;
        }
    }

    public struct SeiDot
    {
        public Vector2 Pos;
        public float Alpha;
        /// <summary>이온: 막에 갇힘 / 전자: 막에 튕기는 중 / 분자: 깨지는 중.</summary>
        public bool Flag;
    }

    /// <summary>한 순간의 그림.</summary>
    public sealed class SeiFrame
    {
        public int Scene;
        /// <summary>장면 안 진행률 (0 ~ 1).</summary>
        public float SceneT;
        /// <summary>막 두께 (0 ~ FinalThickness).</summary>
        public float Thickness;
        /// <summary>세로로 나눈 칸마다 막 두께 (그림 비율, 틈은 0).</summary>
        public float[] Band;
        public readonly List<SeiDot> Ions = new List<SeiDot>();
        public readonly List<SeiDot> Electrons = new List<SeiDot>();
        public readonly List<SeiDot> Molecules = new List<SeiDot>();
        public readonly List<SeiDot> Bubbles = new List<SeiDot>();
        /// <summary>틈에서 다시 일어나는 작은 분해 (5장면).</summary>
        public readonly List<Vector2> Sparks = new List<Vector2>();
    }

    public static class SeiScene
    {
        public const float Loop = 12f;
        /// <summary>장면 시작 시각: 1장면 0, 2장면 1.5, 3장면 4, 4장면 7, 5장면 9초. 12초에 다시 1장면.</summary>
        public static readonly float[] Starts = { 0f, 1.5f, 4f, 7f, 9f, Loop };
        public const float Tau = 1.2f;

        // 영역 (x 비율)
        public const float CathodeR = 0.24f;
        public const float SepL = 0.42f, SepR = 0.45f;
        public const float AnodeL = 0.66f;
        /// <summary>두께 1일 때 막 폭 (과장).</summary>
        public const float BandUnit = 0.045f;
        public const float WireY = 0.06f;
        public const float BodyTop = 0.16f;
        public const int BandCells = 20;
        public const int ElectronCount = 8;
        public const int MoleculeCount = 12;
        /// <summary>흑연 층 수 (가로 줄). 이온은 층 사이로 들어간다.</summary>
        public const int GraphiteLayers = 6;

        public static readonly string[] Titles = { "준비", "첫 충전", "전해액 분해", "막 완성", "이온만 통과" };

        static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 78.233f) * 43758.5453f, 1f);
        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        public static float Wrap(float t) => Mathf.Repeat(t, Loop);

        /// <summary>장면 번호 1 ~ 5.</summary>
        public static int SceneAt(float t)
        {
            t = Wrap(t);
            for (int i = Starts.Length - 2; i >= 0; i--)
                if (t >= Starts[i]) return i + 1;
            return 1;
        }

        /// <summary>막 두께: 3장면부터 자라기 시작해 점점 느려진다 (스스로 멈추는 성장).</summary>
        public static float Thickness(float t, SeiParams p)
        {
            t = Wrap(t);
            if (t <= Starts[2]) return 0f;
            return p.FinalThickness * (1f - Mathf.Exp(-(t - Starts[2]) / Tau));
        }

        /// <summary>그림 영역 안 세로 위치 (몸통 아래쪽).</summary>
        static float BodyY(float u) => Mathf.Lerp(BodyTop + 0.06f, 0.94f, u);

        /// <summary>흑연 층 사이 틈의 세로 위치 (k = 0 ~ 층 수 − 2).</summary>
        public static float GapY(int k) => BodyY((k + 1f) / GraphiteLayers);

        /// <summary>막 바깥 경계 (전해액 쪽 x).</summary>
        public static float BandOuter(SeiFrame f, int cell) => AnodeL - f.Band[cell] * BandUnit;

        public static int CellOf(float y) => Mathf.Clamp(Mathf.FloorToInt((y - BodyTop) / (1f - BodyTop) * BandCells), 0, BandCells - 1);

        public static SeiFrame Evaluate(float t, SeiParams p)
        {
            t = Wrap(t);
            var f = new SeiFrame { Scene = SceneAt(t) };
            float s0 = Starts[f.Scene - 1], s1 = Starts[f.Scene];
            f.SceneT = Mathf.Clamp01((t - s0) / (s1 - s0));
            f.Thickness = Thickness(t, p);

            // 막 띠: 고르지 않을수록 칸마다 두께가 들쭉날쭉, 틈 칸은 0
            f.Band = new float[BandCells];
            var cracks = new HashSet<int>();
            for (int i = 0; i < p.Cracks; i++) cracks.Add(3 + i * 6 + Mathf.FloorToInt(Hash(i + 40) * 3f));
            for (int j = 0; j < BandCells; j++)
            {
                float rough = 1f + (1f - p.Uniform) * (Hash(j + 7) * 1.4f - 0.5f);
                f.Band[j] = cracks.Contains(j) && t > Starts[3] ? 0f : f.Thickness * Mathf.Max(0.3f, rough);
            }

            float rate = Mathf.Clamp(p.Rate, 0.5f, 2f);

            // 리튬 이온: 양극 → 전해액 → 음극 표면 (일부는 막에 갇힘) → 5장면 흑연 층 사이로
            for (int i = 0; i < SeiParams.IonCount; i++)
            {
                bool trapped = i < p.Trapped;
                var start = new Vector2(0.04f + Hash(i) * (CathodeR - 0.08f), BodyY(Hash(i + 100)));
                float y = start.y;
                var front = new Vector2(AnodeL - 0.08f - Hash(i + 3) * 0.05f, y);
                float delay = Hash(i + 5) * 0.8f / rate;
                float go = Ease((t - Starts[1] - delay) / (1.6f / rate));
                Vector2 pos = Vector2.Lerp(start, front, go);
                var dot = new SeiDot { Alpha = 1f };
                if (trapped && t >= Starts[2])
                {
                    // 3장면에서 막 속으로 들어가 거기 남는다
                    int cell = CellOf(y);
                    float sink = Ease((t - Starts[2] - Hash(i + 9) * 1.5f) / 1f);
                    float inBand = AnodeL - Mathf.Max(f.Band[cell], 0.4f) * BandUnit * 0.5f;
                    pos = Vector2.Lerp(front, new Vector2(inBand, y), sink);
                    dot.Flag = sink > 0.5f;
                }
                else if (t >= Starts[4])
                {
                    // 5장면 막을 지나 가까운 흑연 층 틈으로
                    int k = Mathf.Clamp(Mathf.RoundToInt((y - BodyTop) / (1f - BodyTop) * GraphiteLayers) - 1, 0, GraphiteLayers - 2);
                    var gate = new Vector2(AnodeL + 0.01f, GapY(k));
                    var deep = new Vector2(AnodeL + 0.04f + Hash(i + 11) * 0.28f, GapY(k));
                    float u = (t - Starts[4] - Hash(i + 13) * 1.2f / rate) / (1.4f / rate);
                    pos = u < 0.5f ? Vector2.Lerp(front, gate, Ease(u * 2f)) : Vector2.Lerp(gate, deep, Ease(u * 2f - 1f));
                }
                else if (t >= Starts[2])
                {
                    // 막이 생기는 동안 표면 앞에서 기다림 (살짝 흔들림)
                    pos = front + new Vector2(0f, 0.008f * Mathf.Sin(t * 5f + i));
                }
                dot.Pos = pos;
                f.Ions.Add(dot);
            }

            // 전자: 2장면 바깥 전선으로 음극에 → 3장면 표면에서 전해액에 넘어가 사라짐 → 5장면 막에 막혀 튕김
            for (int i = 0; i < ElectronCount; i++)
            {
                float lane = BodyY((i + 0.5f) / ElectronCount);
                var dot = new SeiDot { Alpha = 1f };
                if (t < Starts[1]) { dot.Pos = new Vector2(0.12f, WireY); dot.Alpha = 0f; }
                else if (t < Starts[2] + 0.6f)
                {
                    // 전선 위를 따라 왼쪽 → 오른쪽, 그다음 음극 속으로 내려가 표면 쪽으로
                    float u = Mathf.Repeat((t - Starts[1]) * 0.45f * rate + i / (float)ElectronCount, 1f);
                    dot.Pos = u < 0.6f
                        ? new Vector2(Mathf.Lerp(0.12f, 0.86f, u / 0.6f), WireY)
                        : Vector2.Lerp(new Vector2(0.86f, WireY), new Vector2(AnodeL + 0.02f, lane), (u - 0.6f) / 0.4f);
                }
                else if (t < Starts[3])
                {
                    // 3장면 표면에서 분자에 옮겨 가며 사라짐 (반응에 쓰임)
                    float u = Mathf.Repeat((t - Starts[2]) * 0.6f + Hash(i + 20), 1f);
                    dot.Pos = Vector2.Lerp(new Vector2(0.86f, lane), new Vector2(AnodeL, lane), u);
                    dot.Alpha = 1f - Mathf.Clamp01((u - 0.8f) / 0.2f);
                }
                else if (t < Starts[4]) { dot.Pos = new Vector2(AnodeL + 0.1f + Hash(i + 21) * 0.2f, lane); dot.Alpha = 0.6f; }
                else
                {
                    // 5장면 막 쪽으로 갔다가 막 경계에서 되돌아감 (막을 넘지 않음)
                    float u = Mathf.PingPong((t - Starts[4]) * 0.9f * rate + Hash(i + 22), 1f);
                    dot.Pos = new Vector2(Mathf.Lerp(AnodeL + 0.2f, AnodeL + 0.012f, u), lane);
                    dot.Flag = u > 0.9f;
                }
                f.Electrons.Add(dot);
            }

            // 전해액 분자: 떠다니다 3장면에서 표면에 닿으면 깨져 막 조각·가스가 됨
            int reacting = 6;
            for (int i = 0; i < MoleculeCount; i++)
            {
                var home = new Vector2(Mathf.Lerp(CathodeR + 0.03f, AnodeL - 0.12f, Hash(i + 30)), BodyY(Hash(i + 31)));
                var dot = new SeiDot { Alpha = 1f, Pos = home + new Vector2(0.006f * Mathf.Sin(t * 1.3f + i), 0.006f * Mathf.Cos(t * 1.1f + i)) };
                if (i < reacting && t >= Starts[2] - 0.5f)
                {
                    float u = Ease((t - Starts[2] + 0.5f - i * 0.35f) / 1.2f);
                    dot.Pos = Vector2.Lerp(home, new Vector2(AnodeL - 0.02f, home.y), u);
                    dot.Flag = u > 0.8f;
                    dot.Alpha = t >= Starts[3] ? 0f : 1f - Mathf.Clamp01((u - 0.85f) / 0.15f);
                }
                f.Molecules.Add(dot);
            }

            // 가스 거품: 3장면에서 표면에 생겨 위로 떠오름
            for (int i = 0; i < p.Bubbles; i++)
            {
                float born = Starts[2] + 0.3f + Hash(i + 50) * 2.4f;
                if (t < born) continue;
                float age = t - born;
                float y0 = BodyY(Hash(i + 51));
                var pos = new Vector2(AnodeL - 0.03f - age * 0.02f - Hash(i + 52) * 0.03f, y0 - age * 0.09f);
                if (pos.y < BodyTop) continue;
                f.Bubbles.Add(new SeiDot { Pos = pos, Alpha = Mathf.Clamp01(1f - age / 7f) });
            }

            // 틈에서 다시 분해 (5장면, 틈이 있을 때만)
            if (t >= Starts[4])
                for (int j = 0; j < BandCells; j++)
                    if (f.Band[j] == 0f && Mathf.Repeat(t * 1.5f + j * 0.37f, 1f) < 0.45f)
                        f.Sparks.Add(new Vector2(AnodeL - 0.005f, BodyTop + (j + 0.5f) / BandCells * (1f - BodyTop)));
            return f;
        }

        /// <summary>장면 설명 (11.2 표). 난이도가 높을수록 앞 단계 설명에 덧붙인다.</summary>
        public static string Caption(int scene, string level)
        {
            string[] b =
            {
                "충전 전: 리튬 이온은 양극에 있고, 전해액이 사이를 채워요.",
                "충전하면 이온은 전해액을 지나고, 전자는 바깥 전선으로 음극에 가요.",
                "음극 표면에서 전해액이 조금 분해돼 얇은 막(SEI)과 가스가 생겨요.",
                "막이 표면을 다 덮으면 더 자라지 않아요.",
                "다 된 막은 이온만 지나가게 하고 전자는 막아서 배터리를 지켜요.",
            };
            string[] m =
            {
                "",
                "충전 속도가 빠를수록 이온이 빨리 움직여요.",
                "막을 만드느라 쓴 리튬은 돌아오지 않아요. 그래서 첫 효율(ICE)이 100%보다 낮아요.",
                "빠르게·뜨겁게 만들면 막이 고르지 않고 틈이 생겨요.",
                "막에 틈이 있으면 그 자리에서 전해액이 다시 분해돼요.",
            };
            string[] a =
            {
                "",
                "",
                "용매와 염이 전자를 받아 환원되며 무기·유기 성분 막과 가스가 생겨요 (an2016).",
                "막이 전자를 막기 때문에 반응이 스스로 느려져요.",
                "틈에서 사이클마다 리튬이 조금씩 더 쓰여 수명이 줄어요.",
            };
            int i = Mathf.Clamp(scene, 1, 5) - 1;
            string s = b[i];
            if (level != Levels.Beginner && m[i].Length > 0) s += " " + m[i];
            if (level == Levels.Advanced && a[i].Length > 0) s += " " + a[i];
            return s;
        }
    }
}
