// 네 겹을 한 번에 감는 아르키메데스 나선. 지름과 한 바퀴 두께의 단위를 맞춰 넣는다.
using System;

namespace BatteryFactory.App
{
    public readonly struct CylinderPath
    {
        public readonly float CoreRadius, OuterRadius, Pitch;
        public readonly float Length, Turns;

        public CylinderPath(float coreDiameter, float rollDiameter, float pitch)
        {
            CoreRadius = Math.Max(0f, coreDiameter * 0.5f);
            OuterRadius = Math.Max(CoreRadius, rollDiameter * 0.5f);
            Pitch = pitch;
            Turns = pitch > 0f ? (OuterRadius - CoreRadius) / pitch : 0f;
            Length = (float)Math.PI * (OuterRadius + CoreRadius) * Turns;
        }

        // 실제 경로와 화면 경로는 지름이 같고 한 바퀴 두께만 다르다.
        public static CylinderPath Shown(WorkpieceSpec w, float scale) =>
            new CylinderPath(w.CoreMm * scale, w.RollMm * scale, (w.RollMm - w.CoreMm) * scale / (2f * w.ShownTurns));

        public float Radius(float fraction) => (float)Math.Sqrt(CoreRadius * CoreRadius +
            Math.Max(0f, Math.Min(1f, fraction)) * (OuterRadius * OuterRadius - CoreRadius * CoreRadius));

        public float TurnsAt(float fraction) => Pitch > 0f ? (Radius(fraction) - CoreRadius) / Pitch : 0f;
        public float Angle(float fraction) => 2f * (float)Math.PI * TurnsAt(fraction);

        // 단계 시간은 일정하다. 속도가 높으면 초반에 빨리 감고 남은 길이에 맞춰 감속한다.
        public static float Feed(float fraction, float speedPct)
        {
            float u = Math.Max(0f, Math.Min(1f, fraction)), rate = Math.Max(0.01f, speedPct / 100f);
            return u * rate / (1f - u + u * rate);
        }
    }
}
