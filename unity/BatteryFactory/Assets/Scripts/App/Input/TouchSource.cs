// 터치 입력 (Android). 한 손가락 = 누르기·끌기, 두 손가락 = 확대 (docs/design/05_platform.md 5.5).
// TouchGesture는 장치와 무관한 순수 로직이라 테스트할 수 있고, TouchSource가 EnhancedTouch 값을 넣어 준다.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace BatteryFactory.App
{
    public struct Finger
    {
        public int Id;
        public Vector2 Pos;
        public bool Began, Ended;
    }

    /// <summary>UI 위에서 시작한 손가락은 끝까지 무시한다. 확대가 끝나고 남은 손가락은 화면을 밀지 않는다.</summary>
    public sealed class TouchGesture
    {
        readonly List<int> active = new List<int>(); // UI 밖에서 시작한 손가락
        readonly Dictionary<int, Vector2> pos = new Dictionary<int, Vector2>();
        bool pinched;
        float lastDistance;

        public void Step(IReadOnlyList<Finger> fingers, float time, GestureClassifier one, Action<float, Vector2> zoom, Func<Vector2, bool> isOverUi)
        {
            foreach (var f in fingers)
            {
                if (f.Began && !active.Contains(f.Id) && !isOverUi(f.Pos))
                {
                    active.Add(f.Id);
                    pos[f.Id] = f.Pos;
                    if (active.Count == 1 && !pinched) one.Down(f.Pos, time);
                    else if (active.Count >= 2)
                    {
                        one.Cancel(); // 두 번째 손가락이 닿으면 누르기·끌기는 없던 일로
                        pinched = true;
                        lastDistance = Distance();
                    }
                }
                else if (active.Contains(f.Id)) pos[f.Id] = f.Pos;
            }

            if (active.Count >= 2)
            {
                float d = Distance();
                if (lastDistance > 1f && d > 1f) zoom(InputRouter.PinchToZoom(lastDistance, d), (pos[active[0]] + pos[active[1]]) * 0.5f);
                lastDistance = d;
            }
            else if (active.Count == 1 && !pinched) one.Move(pos[active[0]], time);

            foreach (var f in fingers)
            {
                if (!f.Ended || !active.Remove(f.Id)) continue;
                if (active.Count == 0 && !pinched) one.Up(f.Pos, time);
                pos.Remove(f.Id);
                if (active.Count >= 2) lastDistance = Distance();
            }
            if (active.Count == 0) pinched = false;
        }

        /// <summary>앱이 가려졌다 돌아오면 떼기 신호가 빠질 수 있어 처음 상태로 되돌린다.</summary>
        public void Reset(GestureClassifier one)
        {
            active.Clear();
            pos.Clear();
            pinched = false;
            one.Cancel();
        }

        float Distance() => (pos[active[0]] - pos[active[1]]).magnitude;
    }

    public sealed class TouchSource : ITouchSource
    {
        readonly TouchGesture gesture = new TouchGesture();
        readonly List<Finger> fingers = new List<Finger>();
        bool had;

        public TouchSource()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        public void Poll(GestureClassifier classifier, Action<float, Vector2> zoom, Func<Vector2, bool> isOverUi)
        {
            fingers.Clear();
            foreach (var t in ETouch.activeTouches)
                fingers.Add(new Finger
                {
                    Id = t.touchId, Pos = t.screenPosition, Began = t.phase == TouchPhase.Began,
                    Ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled,
                });
            if (fingers.Count > 0) gesture.Step(fingers, Time.unscaledTime, classifier, zoom, isOverUi);
            else if (had) gesture.Reset(classifier);
            had = fingers.Count > 0;
        }
    }
}
