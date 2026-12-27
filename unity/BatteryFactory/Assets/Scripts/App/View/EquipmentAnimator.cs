// 설비의 움직이는 부품(회전·왕복·깜빡임·흐름)을 재생한다 (docs/design/07_production_view.md R-31).
// 화면 속 속도는 조건의 방향만 맞춘 과장 표현이고 실제 속도가 아니다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public enum MotionKind { Spin, Stroke, Blink, Slide, Cycle }

    /// <summary>부품 동작 계산. 같은 위상이면 같은 자세가 나오는 순수 함수 (UT-20).</summary>
    public static class MotionMath
    {
        /// <summary>회전 각도 (도). phase는 초 단위로 누적된 값.</summary>
        public static float SpinAngle(float phase, float degPerSec) => Mathf.Repeat(phase * degPerSec, 360f);

        /// <summary>0 → 1 → 0 으로 부드럽게 왕복 (주기 period초).</summary>
        public static float Stroke01(float phase, float period) =>
            period <= 0f ? 0f : 0.5f * (1f - Mathf.Cos(2f * Mathf.PI * Mathf.Repeat(phase, period) / period));

        /// <summary>켜짐(1)·꺼짐(0) 깜빡임. 주기의 앞 절반이 켜짐.</summary>
        public static float Blink01(float phase, float period) =>
            period <= 0f ? 1f : (Mathf.Repeat(phase, period) < period * 0.5f ? 1f : 0f);

        /// <summary>한 방향으로 흐르다 처음으로 돌아감 (0 ~ length).</summary>
        public static float Slide(float phase, float unitsPerSec, float length) =>
            length <= 0f ? 0f : Mathf.Repeat(phase * unitsPerSec, length);
    }

    public sealed class Motion
    {
        public Transform T;
        public MotionKind Kind;
        public Vector3 Axis = Vector3.up;
        /// <summary>Spin: 초당 각도 · Stroke: 이동 거리 · Slide: 초당 이동 거리.</summary>
        public float Amount = 180f;
        /// <summary>Stroke·Blink: 주기(초) · Slide: 흐르는 길이.</summary>
        public float Period = 1f;
        /// <summary>공정 상세 보기에서 이 부품이 속한 세부 단계 태그 (null이면 항상 같은 속도).</summary>
        public string Stage;
        public Renderer Renderer;
        public Color Off, On;

        /// <summary>Cycle: 사이클 시간표 이름 (MachineCycle) · 도구 번호 · 위상(0~1)과 사이클 번호를 받는 함수.</summary>
        public string CycleKey;
        public int Tool;
        public System.Action<float, int> OnCycle;

        public Vector3 BasePos;
        public Quaternion BaseRot;
        public float Phase;
    }

    public sealed class EquipmentAnimator : MonoBehaviour
    {
        public const float IdleSpeed = 0.35f;
        public const float WorkSpeed = 1.2f;

        /// <summary>전체 재생 배율 (평소 IdleSpeed, 제작 중 WorkSpeed).</summary>
        public float Speed = IdleSpeed;
        /// <summary>조건에서 나온 속도 배율 (VisualParams.Rate).</summary>
        public float Rate = 1f;
        /// <summary>지금 보여주는 세부 단계. 그 단계 부품은 빠르게, 나머지는 느리게.</summary>
        public string ActiveStage;

        public readonly List<Motion> Motions = new List<Motion>();
        static MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        public Motion Add(Transform t, MotionKind kind, Vector3 axis, float amount, float period = 1f, string stage = null)
        {
            var m = new Motion
            {
                T = t, Kind = kind, Axis = axis, Amount = amount, Period = period, Stage = stage,
                BasePos = t.localPosition, BaseRot = t.localRotation,
            };
            Motions.Add(m);
            return m;
        }

        public Motion AddBlink(Transform t, Color off, Color on, float period, string stage = null)
        {
            var m = Add(t, MotionKind.Blink, Vector3.zero, 0f, period, stage);
            m.Renderer = t.GetComponent<Renderer>();
            m.Off = off;
            m.On = on;
            return m;
        }

        /// <summary>
        /// 사이클 시간표를 따르는 부품 (docs/design/12_machine_motion.md). t가 null이면 움직이는 부품 없이 onCycle만 부른다.
        /// amount = 맨 아래까지 이동 거리, period = 한 사이클 초.
        /// </summary>
        public Motion AddCycle(Transform t, string key, Vector3 axis, float amount, float period, string stage = null, int tool = 0, System.Action<float, int> onCycle = null)
        {
            var m = new Motion
            {
                T = t, Kind = MotionKind.Cycle, Axis = axis, Amount = amount, Period = period, Stage = stage,
                CycleKey = key, Tool = tool, OnCycle = onCycle,
                BasePos = t != null ? t.localPosition : Vector3.zero, BaseRot = t != null ? t.localRotation : Quaternion.identity,
            };
            Motions.Add(m);
            return m;
        }

        /// <summary>세부 단계 강조 배율: 지금 단계 부품 ×1.8, 다른 단계 부품 ×0.3.</summary>
        public static float StageBoost(string activeStage, string motionStage)
        {
            if (string.IsNullOrEmpty(activeStage) || string.IsNullOrEmpty(motionStage)) return 1f;
            return activeStage == motionStage ? 1.8f : 0.3f;
        }

        // 라인의 도구는 처음 자세로 두고, 표시등의 시계만 돌린다.
        internal bool HoldTools;

        public void Advance(float dt)
        {
            foreach (var m in Motions)
            {
                if (HoldTools && m.Kind != MotionKind.Blink) continue;
                if (m.T == null && m.Kind != MotionKind.Cycle) continue;
                m.Phase += dt * Speed * Rate * StageBoost(ActiveStage, m.Stage);
                Apply(m);
            }
        }

        public static void Apply(Motion m)
        {
            switch (m.Kind)
            {
                case MotionKind.Spin:
                    m.T.localRotation = m.BaseRot * Quaternion.AngleAxis(MotionMath.SpinAngle(m.Phase, m.Amount), m.Axis);
                    break;
                case MotionKind.Stroke:
                    m.T.localPosition = m.BasePos + m.Axis * (m.Amount * MotionMath.Stroke01(m.Phase, m.Period));
                    break;
                case MotionKind.Slide:
                    m.T.localPosition = m.BasePos + m.Axis * MotionMath.Slide(m.Phase, m.Amount, m.Period);
                    break;
                case MotionKind.Cycle:
                {
                    float period = Mathf.Max(0.01f, m.Period);
                    float ph = Mathf.Repeat(m.Phase, period) / period;
                    int index = Mathf.FloorToInt(m.Phase / period);
                    if (m.T != null) m.T.localPosition = m.BasePos + m.Axis * (m.Amount * MachineCycle.Tool01(m.CycleKey, ph, m.Tool));
                    m.OnCycle?.Invoke(ph, index);
                    break;
                }
                case MotionKind.Blink:
                    if (m.Renderer == null) break;
                    if (mpb == null) mpb = new MaterialPropertyBlock();
                    var c = MotionMath.Blink01(m.Phase, m.Period) > 0.5f ? m.On : m.Off;
                    m.Renderer.GetPropertyBlock(mpb);
                    mpb.SetColor(BaseColorId, c);
                    mpb.SetColor(ColorId, c);
                    m.Renderer.SetPropertyBlock(mpb);
                    break;
            }
        }

        void Update() => Advance(Time.deltaTime);
    }
}
