// 롤을 따라 휘는 띠의 길 (docs/design/13_visual_pilot.md 13.4). 직선과 원호를 이어 붙인 순수 계산.
// 평면은 x(진행 방향)·y(높이). 회전 방향 side: +1 = 반시계(중심이 진행 방향 왼쪽), -1 = 시계.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>길 위의 한 점: 위치와 진행 방향. 법선은 진행 방향의 왼쪽.</summary>
    public struct PathPoint
    {
        public Vector2 Pos, Dir;
        public Vector2 Normal => new Vector2(-Dir.y, Dir.x);
    }

    public sealed class WebPath
    {
        struct Seg
        {
            public float Start, Length;
            public Vector2 A, Dir;        // 직선
            public Vector2 Center;        // 원호
            public float Radius, Angle0;
            public int Side;              // 0이면 직선
        }

        readonly List<Seg> segs = new List<Seg>(16);
        Vector2 end, endDir;
        // 마지막 롤 (다음 접선을 구할 때 쓴다)
        bool onRoll;
        Vector2 rollC;
        float rollR;
        int rollSide;

        public float Length { get; private set; }
        public int Count => segs.Count;
        /// <summary>i번째 조각이 시작하는 거리.</summary>
        public float StartOf(int i) => segs[i].Start;
        public bool IsArc(int i) => segs[i].Side != 0;
        public Vector2 CenterOf(int i) => segs[i].Center;
        public float RadiusOf(int i) => segs[i].Radius;
        public float LengthOf(int i) => segs[i].Length;

        public WebPath Begin(Vector2 pos, Vector2 dir)
        {
            segs.Clear();
            Length = 0f;
            end = pos;
            endDir = dir.normalized;
            onRoll = false;
            return this;
        }

        /// <summary>롤 표면의 한 점에서 시작한다 (풀림 롤). angle은 롤 중심에서 본 각도(라디안).</summary>
        public WebPath BeginOnRoll(Vector2 center, float radius, int side, float angle)
        {
            var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Begin(center + n * radius, new Vector2(-n.y, n.x) * side);
            onRoll = true;
            rollC = center;
            rollR = radius;
            rollSide = side;
            return this;
        }

        public WebPath Line(float length)
        {
            if (length <= 1e-6f) return this;
            segs.Add(new Seg { Start = Length, Length = length, A = end, Dir = endDir });
            Length += length;
            end += endDir * length;
            onRoll = false;
            return this;
        }

        /// <summary>지금 방향에서 이어지는 원호.</summary>
        public WebPath Arc(float radius, int side, float sweep)
        {
            if (sweep <= 1e-5f || radius <= 1e-5f) return this;
            var n = new Vector2(-endDir.y, endDir.x) * side;
            var c = end + n * radius;
            var from = end - c;
            float a0 = Mathf.Atan2(from.y, from.x), len = radius * sweep;
            segs.Add(new Seg { Start = Length, Length = len, Center = c, Radius = radius, Angle0 = a0, Side = side });
            Length += len;
            float a1 = a0 + side * sweep;
            var e = new Vector2(Mathf.Cos(a1), Mathf.Sin(a1));
            end = c + e * radius;
            endDir = new Vector2(-e.y, e.x) * side;
            onRoll = true;
            rollC = c;
            rollR = radius;
            rollSide = side;
            return this;
        }

        /// <summary>다음 롤로 접선을 따라 간다: 지금 롤에서 떨어지는 점까지 원호 → 직선 → 다음 롤에 닿음.</summary>
        public WebPath ToRoll(Vector2 center, float radius, int side)
        {
            if (!onRoll)
            {
                // 직선 위에 있으면 롤에 닿는 자리까지 똑바로 간다 (롤이 이 직선에 접해 있어야 한다)
                Line(Mathf.Max(0f, Vector2.Dot(center - end, endDir)));
            }
            else
            {
                var d = center - rollC;
                float k = Mathf.Clamp((side * radius - rollSide * rollR) / d.magnitude, -1f, 1f);
                float theta = Mathf.Atan2(d.y, d.x) - Mathf.Asin(k);
                float now = Mathf.Atan2(endDir.y, endDir.x);
                float sweep = Mathf.Repeat((theta - now) * rollSide, 2f * Mathf.PI);
                // 이미 접선 방향이면 한 바퀴 더 돌지 않는다
                if (sweep > 2f * Mathf.PI - 1e-3f) sweep = 0f;
                Arc(rollR, rollSide, sweep);
                Line(Mathf.Sqrt(Mathf.Max(0f, d.sqrMagnitude * (1f - k * k))));
            }
            onRoll = true;
            rollC = center;
            rollR = radius;
            rollSide = side;
            return this;
        }

        /// <summary>지금 닿아 있는 롤을 sweep(라디안)만큼 감는다.</summary>
        public WebPath Wrap(float sweep) => Arc(rollR, rollSide, sweep);

        public PathPoint At(float s)
        {
            if (segs.Count == 0) return new PathPoint { Pos = end, Dir = endDir };
            s = Mathf.Clamp(s, 0f, Length);
            int i = segs.Count - 1;
            while (i > 0 && segs[i].Start > s) i--;
            var g = segs[i];
            float u = s - g.Start;
            if (g.Side == 0) return new PathPoint { Pos = g.A + g.Dir * u, Dir = g.Dir };
            float a = g.Angle0 + g.Side * u / g.Radius;
            var e = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            return new PathPoint { Pos = g.Center + e * g.Radius, Dir = new Vector2(-e.y, e.x) * g.Side };
        }

        /// <summary>s0~s1을 그릴 점들의 거리를 buf에 채운다. 원호는 arcStep(라디안), 직선은 lineStep 간격. 점 수를 돌려준다.</summary>
        public int Stations(float s0, float s1, float[] buf, float arcStep = 0.14f, float lineStep = 0.25f)
        {
            s0 = Mathf.Clamp(s0, 0f, Length);
            s1 = Mathf.Clamp(s1, 0f, Length);
            if (s1 - s0 < 1e-4f) return 0;
            int n = 0;
            buf[n++] = s0;
            for (int i = 0; i < segs.Count && n < buf.Length - 1; i++)
            {
                var g = segs[i];
                float a = Mathf.Max(s0, g.Start), b = Mathf.Min(s1, g.Start + g.Length);
                if (b - a < 1e-5f) continue;
                float step = g.Side == 0 ? lineStep : g.Radius * arcStep;
                int k = Mathf.Max(1, Mathf.CeilToInt((b - a) / step));
                k = Mathf.Min(k, buf.Length - n);
                for (int j = 1; j <= k; j++) buf[n++] = a + (b - a) * j / k;
            }
            buf[n - 1] = s1;
            return n;
        }
    }

    /// <summary>롤프레스·슬리터 무대의 배치 (화면용 치수, 실제 설비 도면 아님).</summary>
    public static class SlitLayout
    {
        public const float WebY = 1.15f;
        public const float NipX = -0.6f, NipR = 0.45f;
        public const float BladeX = 0.95f, BladeR = 0.31f;
        public const float HalfWeb = 0.65f, HalfCoat = 0.57f;
        public static readonly float[] BladeZ = { -0.55f, 0f, 0.55f };
        public const float GuideR = 0.09f, GuideInX = -1.72f, GuideOutX = 1.62f;
        public const float CoreR = 0.16f, MaxRewindR = 0.46f, MaxUnwindR = 0.5f;
        public static readonly Vector2 Unwind = new Vector2(-2.72f, 0.60f);
        public static readonly Vector2 RewindUp = new Vector2(2.62f, WebY + 0.55f);
        public static readonly Vector2 RewindDown = new Vector2(2.62f, WebY - 0.55f);
        /// <summary>칼 축 높이. 위·아래 칼이 띠 아래면에서 살짝 겹친다.</summary>
        public const float KnifeUpY = WebY - 0.075f + BladeR, KnifeDownY = WebY - 0.045f - BladeR;

        /// <summary>온 폭 띠: 풀림 롤(거의 한 바퀴) → 입구 안내 롤 → 압착 롤 틈 → 칼.</summary>
        public static WebPath Main(WebPath p, float unwindR, float half)
        {
            p.BeginOnRoll(Unwind, unwindR - half, -1, Mathf.PI * 0.44f)
             .ToRoll(new Vector2(GuideInX, WebY - GuideR - half), GuideR + half, -1);
            // 안내 롤 위에서 수평이 될 때까지 감고 칼까지 똑바로
            var e = p.At(p.Length);
            return p.Wrap(Mathf.Max(0f, Mathf.Atan2(e.Dir.y, e.Dir.x))).Line(BladeX - GuideInX);
        }

        /// <summary>칼 뒤 띠 하나: 칼 → 출구 안내 롤 → 감김 롤 (up이면 위 축).</summary>
        public static WebPath Strip(WebPath p, bool up, float rewindR, float half, float wrap)
        {
            int side = up ? 1 : -1;
            return p.Begin(new Vector2(BladeX, WebY), Vector2.right)
                    .ToRoll(new Vector2(GuideOutX, WebY + side * (GuideR + half)), GuideR + half, side)
                    .ToRoll(up ? RewindUp : RewindDown, rewindR - half, side)
                    .Wrap(wrap);
        }

        /// <summary>가장자리 자투리: 칼을 지나 아래 통으로 늘어진다.</summary>
        public static WebPath Scrap(WebPath p) =>
            p.Begin(new Vector2(BladeX, WebY), Vector2.right).Line(0.06f).Arc(0.34f, -1, 1.38f).Line(0.7f);

        /// <summary>압착 롤 틈 앞뒤의 한 면 두께: 롤 표면을 따라 얇아진다.</summary>
        public static float CoatAt(float x, float before, float after) =>
            x >= NipX ? after : Mathf.Min(before, after + (NipX - x) * (NipX - x) / (2f * NipR));

        /// <summary>감긴 길이에 따른 감김 롤 바깥 반지름 (띠 반 두께 half만큼은 늘 심보다 크다).</summary>
        public static float RewindR(float slit, float rewind, float half) =>
            Mathf.Lerp(CoreR + 2f * half + 0.02f, MaxRewindR, Mathf.Clamp01(0.15f * Mathf.InverseLerp(0.6f, 1f, slit) + 0.85f * rewind));

        /// <summary>풀림 롤 바깥 반지름. gone은 되감기 때 띠가 다 빠져나간 정도(0~1).</summary>
        public static float UnwindR(float feed, float press, float slit, float gone, float half) =>
            Mathf.Lerp(CoreR + 2f * half + 0.01f, MaxUnwindR, (1f - 0.06f * (feed + press + slit)) * (1f - gone));

        /// <summary>감김 롤의 폭 방향 자리: 뒤 띠는 위 축, 앞 띠는 아래 축.</summary>
        public static float RewindZ(bool up) => (up ? 1f : -1f) * BladeZ[2] * 0.5f;

        /// <summary>롤이 띠와 같은 표면 속도로 돌 때의 각속도 (도/초).</summary>
        public static float SpinDeg(float webSpeed, float radius) => webSpeed / radius * Mathf.Rad2Deg;
    }
}
