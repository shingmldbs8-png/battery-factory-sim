// 원통형 캔의 단면 곡선 (반지름 r, 높이 y). 비딩으로 홈이 파이고 크림핑으로 끝이 안쪽으로 말린다 (14_cylindrical.md 14.4).
// 지름과 높이는 규격 그대로, 홈·말림의 위치와 폭은 잘 보이게 정한 "화면용 값"이다. Unity 화면과 무관한 순수 계산.
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>캔 하나의 치수 (모두 mm). 화면 배율은 그리는 쪽에서 곱한다.</summary>
    public struct CanShape
    {
        public float Dia, Height;
        /// <summary>그려지는 벽·바닥 두께 (얇아서 안 보이므로 화면용으로 두껍게).</summary>
        public float Wall, Base;
        /// <summary>홈 가운데 높이, 홈 반폭, 추천 조건(100%)의 홈 깊이.</summary>
        public float GrooveY, GrooveHalf, GrooveDepth;
        /// <summary>말리는 끝의 길이와 굽힘 반지름.</summary>
        public float Lip, Bend;

        public float R => Dia * 0.5f;
        // 4695와 46120은 4680과 같은 구조로 그린 대표 구성.
        public float StudDiameter => Dia * (16f / 46f);
        public float StudRise => 1f;
        public float Insulator => 0.65f;
        public float BandWidth => 10f;
        // 화면용 값. 아래 판은 절연판 위에서 젤리롤 바닥까지 채운다.
        public float LowerPlate => RollBottom - Base - Insulator;
        public float UpperPlate => Dia * .018f;
        public float InnerR => R - Wall;
        /// <summary>젤리롤이 놓이는 바닥과 꼭대기 (홈 바로 아래까지).</summary>
        public float RollBottom => Base + Dia * 0.02f;
        public float RollTop => GrooveY - GrooveHalf - Dia * 0.02f;
        /// <summary>캡이 놓이는 높이 (홈 바로 위).</summary>
        public float Seat => GrooveY + GrooveHalf * 0.7f;
        /// <summary>말기 전의 캔 높이.</summary>
        public float OpenHeight => Height - Bend + Lip + Bend * Mathf.PI * 0.5f;
    }

    public static class CanProfile
    {
        public const int Points = 41;
        const int Groove = 21, Arc = 12;

        public static CanShape Of(float diaMm, float heightMm, float wallMm, float baseMm) => new CanShape
        {
            Dia = diaMm, Height = heightMm,
            Wall = Mathf.Max(wallMm, diaMm * 0.028f), Base = Mathf.Max(baseMm, diaMm * 0.03f),
            GrooveY = heightMm - (3.5f + 0.1f * diaMm), GrooveHalf = 0.8f + 0.022f * diaMm, GrooveDepth = 1.0f + 0.025f * diaMm,
            Lip = 0.8f + 0.08f * diaMm, Bend = 0.5f + 0.012f * diaMm,
        };

        public static CanShape Of(WorkpieceSpec w) => Of(w.DiaMm, w.HeightMm, w.WallMm, w.BaseMm);

        /// <summary>높이 y에서 홈이 파인 깊이 (mm). bead = 1이면 추천 깊이.</summary>
        public static float GrooveAt(in CanShape c, float y, float bead)
        {
            float u = Mathf.Abs(y - c.GrooveY) / Mathf.Max(1e-4f, c.GrooveHalf);
            return u >= 1f ? 0f : c.GrooveDepth * bead * 0.5f * (1f + Mathf.Cos(Mathf.PI * u));
        }

        /// <summary>
        /// 바깥 면과 안쪽 면을 아래 가운데 → 위 끝 순서로 채운다. 두 배열의 같은 번호끼리 마주 본다. 점 수(Points)를 돌려준다.
        /// bead: 홈 깊이 배율, crimp: 0 곧게 선 끝 ~ 1 안쪽으로 눕힌 끝.
        /// </summary>
        public static int Fill(in CanShape c, float bead, float crimp, Vector2[] outer, Vector2[] inner)
        {
            int n = 0;
            float R = c.R, ri = c.InnerR;
            void Add(float ro, float yo, float rn, float yn, Vector2[] a, Vector2[] b)
            {
                a[n] = new Vector2(ro, yo);
                b[n] = new Vector2(rn, yn);
                n++;
            }
            float corner = c.Base * 0.8f;
            Add(0f, 0f, 0f, c.Base, outer, inner);
            Add(R - corner, 0f, ri - corner * 0.5f, c.Base, outer, inner);
            Add(R - corner * 0.3f, corner * 0.3f, ri - corner * 0.15f, c.Base + corner * 0.15f, outer, inner);
            Add(R, corner, ri, c.Base + corner * 0.5f, outer, inner);
            for (int i = 0; i < Groove; i++)
            {
                float y = c.GrooveY + c.GrooveHalf * (2f * i / (Groove - 1) - 1f), d = GrooveAt(c, y, bead);
                Add(R - d, y, ri - d, y, outer, inner);
            }
            // 끝부분: 어깨 높이에서 반지름 Bend로 굽어 안쪽으로 눕는다
            float shoulder = c.Height - c.Bend, full = c.Bend * Mathf.PI * 0.5f, angle = Mathf.Clamp01(crimp) * Mathf.PI * 0.5f;
            Add(R, shoulder, ri, shoulder, outer, inner);
            for (int i = 1; i <= Arc; i++)
            {
                float s = full * i / Arc, a = angle * i / Arc;
                Vector2 p = Curl(s, a, angle, full), nrm = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var o = new Vector2(R + p.x, shoulder + p.y);
                Add(o.x, o.y, o.x - nrm.x * c.Wall, o.y - nrm.y * c.Wall, outer, inner);
            }
            var end = Curl(full, angle, angle, full);
            Vector2 dir = new Vector2(-Mathf.Sin(angle), Mathf.Cos(angle)), side = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            int left = Points - n;
            for (int i = 1; i <= left; i++)
            {
                var o = new Vector2(R + end.x, shoulder + end.y) + dir * (c.Lip * i / left);
                Add(o.x, o.y, o.x - side.x * c.Wall, o.y - side.y * c.Wall, outer, inner);
            }
            return n;
        }

        /// <summary>길이 s만큼 간 굽은 끝의 자리 (어깨 기준). 전체 각도 angle, 지금까지 돈 각도 a.</summary>
        static Vector2 Curl(float s, float a, float angle, float full)
        {
            if (angle < 1e-3f) return new Vector2(0f, s);
            float r = full / angle;   // 많이 말릴수록 작은 반지름
            return new Vector2(-r * (1f - Mathf.Cos(a)), r * Mathf.Sin(a));
        }
    }
}
