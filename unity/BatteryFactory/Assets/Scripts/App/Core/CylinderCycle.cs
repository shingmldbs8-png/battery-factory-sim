// 원통형 한 단계의 접근 → 접촉 작업 → 복귀. 위상 구간은 모두 화면용 값이다.
using UnityEngine;

namespace BatteryFactory.App
{
    public readonly struct CylinderCycle
    {
        public readonly float Touch, End, Release;
        public readonly float Approach, Return, Change;
        public float Reach => Approach - Return;
        public bool Working => Change > 0f && Change < 1f;

        static float Phase(float t, float a, float b) => WorkpieceTimeline.Phase(t, a, b);
        static float Ease(float u) => u * u * (3f - 2f * u);

        CylinderCycle(float t, float touch, float end, float release, bool steady = false)
        {
            Touch = touch;
            End = end;
            Release = release;
            Approach = touch > 0f ? Ease(Phase(t, 0f, touch)) : 1f;
            Return = release < 1f ? Ease(Phase(t, release, 1f)) : 0f;
            float u = t >= end ? 1f : Phase(t, touch, end);   // 끝에서는 계산 오차 없이 정확히 1
            Change = steady ? u : Ease(u);
        }

        public static CylinderCycle At(Cy channel, float t)
        {
            switch (channel)
            {
                case Cy.Tab: return new CylinderCycle(t, 0.42f, 0.66f, 0.72f);
                case Cy.Tape: return new CylinderCycle(t, 0.20f, 0.80f, 0.82f, true);
                case Cy.Notch: return new CylinderCycle(t, 0.10f, 0.90f, 0.90f, true);
                case Cy.Thread: return new CylinderCycle(t, 0f, 0.90f, 1f);
                case Cy.Wind:
                case Cy.Scan:
                case Cy.Out: return new CylinderCycle(t, 0f, 1f, 1f, true);
                case Cy.Finish: return new CylinderCycle(t, 0.22f, 0.92f, 0.92f, true);
                case Cy.Pick: return new CylinderCycle(t, 0.20f, 0.86f, 0.86f);
                case Cy.Fold: return new CylinderCycle(t, 0.14f, 0.82f, 0.86f, true);
                case Cy.Disc: return new CylinderCycle(t, 0.32f, 0.93f, 0.93f, true);
                case Cy.Insert: return new CylinderCycle(t, 0.23f, 0.85f, 0.87f);
                case Cy.Joint: return new CylinderCycle(t, 0.42f, 0.64f, 0.68f);
                case Cy.Bead:
                case Cy.Crimp: return new CylinderCycle(t, 0.21f, 0.78f, 0.82f);
                case Cy.Dried:
                case Cy.Vacuum: return new CylinderCycle(t, 0.13f, 0.91f, 0.91f, true);
                case Cy.Fill: return new CylinderCycle(t, 0.24f, 0.85f, 0.86f, true);
                case Cy.Cap: return new CylinderCycle(t, 0.12f, 0.80f, 0.85f);
                case Cy.Sleeve: return new CylinderCycle(t, 0.51f, 0.94f, 1f);
                case Cy.Plug: return new CylinderCycle(t, 0.46f, 0.87f, 0.90f, true);
                default: return new CylinderCycle(t, 0f, 1f, 1f);
            }
        }

        // 복합 작업도 같은 위상을 다시 나눈다. 먼저 칼이 통과하고 꼬리를 감은 뒤 고정한다.
        public float Blade => Reach * (1f - Ease(Phase(Change, 0.12f, 0.33f)));
        public float Tail => Ease(Phase(Change, 0.12f, 0.56f));
        public float TapePress => Ease(Phase(Change, 0.36f, 0.56f)) - Return;
        public float Fasten => Phase(Change, 0.56f, 1f);
        public float Lift => Ease(Phase(Change, 0f, 0.24f)) - Ease(Phase(Change, 0.76f, 1f));
        public float Carry => Ease(Phase(Change, 0.24f, 0.76f));
        public float TabDrop => Ease(Phase(Approach, 0f, 0.65f));
        public float CapWeld => Phase(Change, 0f, 0.26f);
        public float CapDrop => Ease(Phase(Change, 0.26f, 1f));
    }
}
