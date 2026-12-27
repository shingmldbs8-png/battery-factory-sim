// 라인 설비의 초록 신호등. 도구의 움직임은 창의 장면이 정하므로 여기서는 움직이지 않는다 (설계 20).
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>시간 → 켜짐 계산 (단위 테스트 대상).</summary>
    public static class MotionMath
    {
        /// <summary>켜짐(1)·꺼짐(0) 깜빡임. 주기의 앞 절반이 켜짐.</summary>
        public static float Blink01(float phase, float period) =>
            period <= 0f ? 1f : (Mathf.Repeat(phase, period) < period * 0.5f ? 1f : 0f);
    }

    public sealed class EquipmentAnimator : MonoBehaviour
    {
        /// <summary>평소 속도와 제작 중 속도 배율.</summary>
        public const float IdleSpeed = 0.35f, WorkSpeed = 1.2f;
        // 화면용 값
        const float Period = 1f;

        public float Speed = IdleSpeed;
        EquipmentNode node;
        Renderer lamp;
        Color off, on;
        float phase;
        bool lit = true;

        public Renderer Lamp => lamp;

        internal void AddBlink(Transform t, Color off, Color on)
        {
            node = GetComponent<EquipmentNode>();
            lamp = t.GetComponent<Renderer>();
            this.off = off;
            this.on = on;
        }

        public void Advance(float dt)
        {
            if (lamp == null) return;
            phase = Mathf.Repeat(phase + dt * Speed, Period);
            bool now = MotionMath.Blink01(phase, Period) > .5f;
            if (now == lit) return;
            lit = now;
            node.SetPartColor(lamp, lit ? on : off);
        }

        void Update() => Advance(Time.deltaTime);
    }
}
