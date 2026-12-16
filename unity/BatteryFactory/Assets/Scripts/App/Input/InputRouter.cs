// 모든 월드 입력을 Tap·Drag·Zoom·ResetView 이벤트로 바꿔 내보낸다 (docs/design/05_platform.md 5.5).
// 마우스는 여기서, 터치는 TouchSource(휴대 기기에서만)가 처리한다.
using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BatteryFactory.App
{
    /// <summary>누르기 → 이동 → 떼기를 Tap 또는 Drag로 나눈다. 입력 장치와 무관한 순수 로직 (UT-14).</summary>
    public sealed class GestureClassifier
    {
        public const float TapMaxDistancePx = 10f;
        public const float TapMaxSeconds = 0.3f;
        public const float DoubleTapSeconds = 0.35f;

        readonly float dpiScale;
        Vector2 downPos, lastPos;
        float downTime, lastTapTime = -10f;
        bool pressed, dragging;

        public event Action<Vector2> Tap;
        public event Action<Vector2> DoubleTap;
        public event Action<Vector2> Drag;

        /// <param name="dpi">기기 dpi. 0이면 96으로 본다 (임계값을 dpi로 보정).</param>
        public GestureClassifier(float dpi = 96f) => dpiScale = Mathf.Max(1f, (dpi <= 0 ? 96f : dpi) / 96f);

        public float TapDistance => TapMaxDistancePx * dpiScale;
        public bool IsPressed => pressed;

        public void Down(Vector2 pos, float time)
        {
            pressed = true;
            dragging = false;
            downPos = lastPos = pos;
            downTime = time;
        }

        public void Move(Vector2 pos, float time)
        {
            if (!pressed) return;
            if (!dragging && (pos - downPos).magnitude > TapDistance) dragging = true;
            if (dragging)
            {
                var delta = pos - lastPos;
                if (delta != Vector2.zero) Drag?.Invoke(delta);
            }
            lastPos = pos;
        }

        public void Up(Vector2 pos, float time)
        {
            if (!pressed) return;
            Move(pos, time);
            pressed = false;
            if (dragging || time - downTime > TapMaxSeconds) return;
            if (time - lastTapTime <= DoubleTapSeconds)
            {
                lastTapTime = -10f;
                DoubleTap?.Invoke(pos);
            }
            else
            {
                lastTapTime = time;
                Tap?.Invoke(pos);
            }
        }

        public void Cancel() => pressed = dragging = false;
    }

    /// <summary>터치 입력 원천 (구현: TouchSource).</summary>
    public interface ITouchSource
    {
        /// <summary>프레임마다 호출. 한 손가락은 classifier로, 두 손가락 핀치는 zoom(배율, 중심)으로 넘긴다.</summary>
        void Poll(GestureClassifier classifier, Action<float, Vector2> zoom, Func<Vector2, bool> isOverUi);
    }

    public sealed class InputRouter : MonoBehaviour
    {
        /// <summary>휠 한 칸(120) 당 확대 배율.</summary>
        public const float WheelStep = 1.1f;

        public event Action<Vector2> OnTap;
        public event Action<Vector2> OnDrag;
        public event Action<float, Vector2> OnZoom;
        public event Action OnResetView;

        /// <summary>화면 좌표(왼쪽 아래 원점)가 UI 위인지. UI 위 입력은 월드로 넘기지 않는다.</summary>
        public Func<Vector2, bool> IsOverUi = _ => false;

        public ITouchSource Touch;

        GestureClassifier left;
        Vector2 panLast;
        bool panning;

        void Awake()
        {
            left = new GestureClassifier(Screen.dpi);
            left.Tap += p => OnTap?.Invoke(p);
            left.DoubleTap += _ => OnResetView?.Invoke();
            left.Drag += d => OnDrag?.Invoke(d);
            if (DeviceProfile.IsTouch) Touch = new TouchSource();
        }

        /// <summary>휠 값(한 칸 = 120 또는 1)을 확대 배율로. 위로 굴리면 확대(배율 > 1).</summary>
        public static float WheelToZoom(float scrollY)
        {
            if (Mathf.Approximately(scrollY, 0f)) return 1f;
            float notches = Mathf.Abs(scrollY) >= 10f ? scrollY / 120f : scrollY;
            return Mathf.Pow(WheelStep, notches);
        }

        /// <summary>두 손가락 거리 변화를 확대 배율로 (휠과 같은 Zoom 이벤트).</summary>
        public static float PinchToZoom(float prevDistance, float distance) =>
            prevDistance <= 0f ? 1f : distance / prevDistance;

        public void EmitZoom(float factor, Vector2 pivot)
        {
            if (!Mathf.Approximately(factor, 1f)) OnZoom?.Invoke(factor, pivot);
        }

        void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null) PollMouse(mouse);
            Touch?.Poll(left, EmitZoom, IsOverUi);
        }

        void PollMouse(Mouse mouse)
        {
            var pos = mouse.position.ReadValue();
            float t = Time.unscaledTime;

            // 왼쪽 버튼: 탭 또는 빈 곳 드래그
            if (mouse.leftButton.wasPressedThisFrame && !IsOverUi(pos)) left.Down(pos, t);
            else if (left.IsPressed && mouse.leftButton.isPressed) left.Move(pos, t);
            if (mouse.leftButton.wasReleasedThisFrame) left.Up(pos, t);

            // 오른쪽·가운데 버튼: 항상 드래그
            bool panPressed = mouse.rightButton.wasPressedThisFrame || mouse.middleButton.wasPressedThisFrame;
            if (panPressed && !IsOverUi(pos))
            {
                panning = true;
                panLast = pos;
            }
            if (panning)
            {
                if (mouse.rightButton.isPressed || mouse.middleButton.isPressed)
                {
                    var d = pos - panLast;
                    if (d != Vector2.zero) OnDrag?.Invoke(d);
                    panLast = pos;
                }
                else panning = false;
            }

            // 휠: 확대·축소
            float scroll = mouse.scroll.ReadValue().y;
            if (!Mathf.Approximately(scroll, 0f) && !IsOverUi(pos)) EmitZoom(WheelToZoom(scroll), pos);
        }
    }
}
