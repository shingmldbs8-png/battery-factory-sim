// 와인더 정면의 무대 좌표. 배치와 처짐, 풀림 양은 모두 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public static class WinderLayout
    {
        public const float Hub = 1.15f, Height = 1.20f, Cut = .66f, GuideRadius = .055f;
        public static readonly Vector2 Axis = new Vector2(Hub, Height);
        public static readonly Vector2 Tape = new Vector2(1.66f, 1.80f);

        public readonly struct Roll
        {
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly int Side;
            public Roll(float x, float y, int side, float radius = GuideRadius)
            {
                Center = new Vector2(x, y);
                Side = side;
                Radius = radius;
            }
        }

        // 음극부터 위 분리막까지. 양수는 정면에서 반시계 방향이다.
        static readonly Roll[][] routes =
        {
            new[] { new Roll(-.75f, .42f, 1, .30f), new Roll(-.10f, .70f, 1), new Roll(.40f, 1.16f, -1) },
            new[] { new Roll(-1.95f, .76f, -1, .27f), new Roll(-1.32f, 1f, 1), new Roll(-1.17f, 1.34f, -1),
                new Roll(-1.02f, 1f, 1), new Roll(-.87f, 1.34f, -1), new Roll(-.72f, 1f, 1), new Roll(.30f, 1.36f, -1) },
            new[] { new Roll(-1.95f, 1.66f, -1, .30f), new Roll(-1.30f, 1.72f, 1), new Roll(.40f, 1.58f, -1) },
            new[] { new Roll(-1.05f, 2.28f, -1, .27f), new Roll(-.42f, 2.36f, -1), new Roll(-.27f, 1.98f, 1),
                new Roll(-.12f, 2.36f, -1), new Roll(.03f, 1.98f, 1), new Roll(.18f, 2.36f, -1), new Roll(.48f, 1.72f, 1) }
        };

        public static int Count(int layer) => routes[layer].Length;
        public static Roll At(int layer, int index) => routes[layer][index];
        public static float Layer(int i) => (i / 2) * .5f + ((i & 1) == 1 ? .43f : .18f);

        // 화면용 값. 작은 규격은 두 전극의 끝이 한 줄처럼 보이지 않게 간격을 넓힌다.
        public static CylinderPath Display(in CylinderPath shown, bool small)
        {
            if (!small || shown.Turns <= 8f) return shown;
            return new CylinderPath(shown.CoreRadius*2f, shown.OuterRadius*2f, (shown.OuterRadius-shown.CoreRadius)/8f);
        }

        // 첫 바퀴가 보이기 전에도 공급 띠와 나선이 같은 두께로 물린다.
        public static float Pack(in CylinderPath path, float u) =>
            Mathf.Max(path.Pitch*.12f, path.Radius(u)-path.CoreRadius)/(path.TurnsAt(u)+1f);

        // 풀린 길이에 비례해 단면적이 줄어든다. 각도는 길이 / 순간 반지름을 적분한다.
        public static float Radius(int i, float used) =>
            At(i, 0).Radius * Mathf.Sqrt(1f - .54f * Mathf.Clamp01(used));

        public static float Spin(int i, int j, float travel, float used)
        {
            var roll = At(i, j);
            float mean = j == 0 ? (roll.Radius + Radius(i, used)) * .5f : roll.Radius;
            return roll.Side * travel / mean * Mathf.Rad2Deg;
        }

        static float Tangent(Vector2 d, float delta) =>
            Mathf.Atan2(d.y, d.x) - Mathf.Asin(delta / d.magnitude);

        // 화면용 값. 칼이 닫힐 때만 네 겹을 한 줄로 누른다.
        public static float CutHeight(float outer, float pack) => Height + outer - .5f*pack - .05f;

        public static float BladeHeight(int side, float outer, float pack, float press) =>
            Mathf.Lerp(side < 0 ? 1.02f : 1.88f, CutHeight(outer, pack) + side*pack*.5f, press);

        // 칼 앞까지는 롤 사이의 공통 접선, 칼 뒤는 감기는 원에 닿는 접선이다.
        public static PathPoint Touch(Vector2 start, float radius)
        {
            float angle = Tangent(Axis-start, -radius);
            var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            return new PathPoint { Pos = Axis + new Vector2(-dir.y, dir.x)*radius, Dir = dir };
        }

        public readonly struct Run
        {
            public readonly WebPath Path;
            public readonly PathPoint Contact;
            public readonly float Length;
            public float Angle => -Mathf.Atan2(Contact.Dir.y, Contact.Dir.x);

            public Run(WebPath path, float radius)
            {
                Path = path;
                var start = path.At(path.Length).Pos;
                Contact = Touch(start, radius);
                Length = path.Length + Vector2.Distance(start, Contact.Pos);
            }

            public float AtX(float x) => x < Cut
                ? Path.Length + (x-Cut)/Path.At(Path.Length).Dir.x
                : Length + (x-Contact.Pos.x)/Contact.Dir.x;

            public float FeedEnd(float lead, float tail) => tail > 0f ? AtX(Cut-tail*.065f)
                : Mathf.Lerp(Path.Length, Length, 1f-lead/(Hub-Cut));

            // 앞뒤 정렬 오차는 마지막 안내 롤까지 나눠 준다. 칼과 심 사이에서는 일정하다.
            public float Shift(float s, float cone) => cone*Mathf.Clamp01(s/Path.StartOf(Path.Count-1));

            public int Stations(float end, float[] buffer)
            {
                int n = Path.Stations(0f, Mathf.Min(end, Path.Length), buffer, .155f, .044f);
                if (end > Path.Length) buffer[n++] = end;
                return n;
            }

            public PathPoint Sample(float s, float slack = 0f)
            {
                if (s > Path.Length)
                    return new PathPoint { Pos = Contact.Pos + (s-Length)*Contact.Dir, Dir = Contact.Dir };
                var p = Path.At(s);
                if (slack > 0f && s < Path.LengthOf(0))
                {
                    // 첫 자유 구간 양 끝의 기울기를 유지하고 무대 아래로만 처지게 한다.
                    bool bottom = Path.At(0).Pos.y < .42f;
                    float length = Path.LengthOf(0) * (bottom ? .50f : 1f);
                    float u = Mathf.Min(1f, s / length), a = u*(1f-u);
                    float sag = slack * (bottom ? .18f : .052f);
                    p.Pos.y -= 16f*sag*a*a;
                    p.Dir.y -= 32f*sag*a*(1f-2f*u)/length;
                    p.Dir.Normalize();
                }
                return p;
            }
        }

        public static Run Route(WebPath path, int i, float used, float half, float outer, float pack, float press)
        {
            var rolls = routes[i];
            var source = rolls[0];
            float radius = Radius(i, used) + half, guide = GuideRadius + half;
            float angle = Tangent(rolls[1].Center - source.Center, rolls[1].Side * guide - source.Side * radius);
            path.BeginOnRoll(source.Center, radius, source.Side, angle - source.Side * Mathf.PI * .5f);
            for (int j = 1; j < rolls.Length; j++)
                path.ToRoll(rolls[j].Center, guide, rolls[j].Side);

            var last = rolls[rolls.Length - 1];
            float layer = Layer(i), wound = outer - (1f-layer)*pack;
            float exit = Tangent(Axis-last.Center, -wound-last.Side*guide);
            float y = last.Center.y + (Cut-last.Center.x)*Mathf.Tan(exit) - last.Side*guide/Mathf.Cos(exit);
            float low = BladeHeight(-1, outer, pack, press) + layer*pack;
            float high = BladeHeight(1, outer, pack, press) - (1f-layer)*pack;
            var knife = new Vector2(Cut, Mathf.Clamp(y, low, high));
            path.ToRoll(knife, 0f, -1);
            return new Run(path, wound);
        }
    }
}
