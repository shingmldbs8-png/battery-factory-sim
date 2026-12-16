using System.Collections.Generic;
using BatteryFactory.App;
using NUnit.Framework;
using UnityEngine;

namespace BatteryFactory.App.Tests
{
    /// <summary>터치 조작 (2단계 Android, 05_platform 5.5)과 기기 구분 (5.3).</summary>
    public class TouchTests
    {
        GestureClassifier one;
        TouchGesture touch;
        int taps, doubles;
        Vector2 drag;
        float zoom;
        static bool Ui(Vector2 p) => p.x > 1000f; // 오른쪽 패널

        [SetUp]
        public void SetUp()
        {
            one = new GestureClassifier(96f);
            touch = new TouchGesture();
            taps = doubles = 0; drag = Vector2.zero; zoom = 1f;
            one.Tap += _ => taps++;
            one.DoubleTap += _ => doubles++;
            one.Drag += d => drag += d;
        }

        static Finger F(int id, float x, float y, char phase) =>
            new Finger { Id = id, Pos = new Vector2(x, y), Began = phase == 'b', Ended = phase == 'e' };

        void Step(float t, params Finger[] f) => touch.Step(f, t, one, (z, _) => zoom *= z, Ui);

        [Test]
        public void OneFinger_TapDoubleTapAndDrag()
        {
            Step(0f, F(1, 100, 100, 'b')); Step(0.1f, F(1, 101, 100, 'e'));
            Assert.AreEqual(1, taps);
            Step(0.2f, F(2, 100, 100, 'b')); Step(0.3f, F(2, 100, 100, 'e'));
            Assert.AreEqual(1, doubles);
            Step(1f, F(3, 100, 100, 'b')); Step(1.1f, F(3, 160, 100, 'm')); Step(1.2f, F(3, 200, 100, 'e'));
            Assert.AreEqual(100f, drag.x, 0.01f);
            Assert.AreEqual(1, taps);
        }

        [Test]
        public void TwoFingers_ZoomWithoutTapOrDrag()
        {
            Step(0f, F(1, 100, 100, 'b'));
            Step(0.05f, F(1, 100, 100, 'm'), F(2, 200, 100, 'b'));
            Step(0.10f, F(1, 100, 100, 'm'), F(2, 300, 100, 'm'));
            Assert.AreEqual(2f, zoom, 0.001f);
            Step(0.15f, F(1, 100, 100, 'm'), F(2, 300, 100, 'e'));
            Step(0.20f, F(1, 400, 100, 'm')); // 남은 손가락이 움직여도 화면이 튀지 않는다
            Step(0.25f, F(1, 400, 100, 'e'));
            Assert.AreEqual(Vector2.zero, drag);
            Assert.AreEqual(0, taps);
            Step(1f, F(3, 100, 100, 'b')); Step(1.1f, F(3, 100, 100, 'e'));
            Assert.AreEqual(1, taps, "모두 뗀 뒤에는 다시 누를 수 있어야 함");
        }

        [Test]
        public void FingerStartedOnUi_IsIgnored()
        {
            Step(0f, F(1, 1100, 100, 'b')); Step(0.1f, F(1, 500, 100, 'm')); Step(0.2f, F(1, 500, 100, 'e'));
            Assert.AreEqual(Vector2.zero, drag);
            Assert.AreEqual(0, taps);
            // 한 손가락이 패널에 있을 때 다른 손가락은 화면을 끌 수 있고, 확대로 보지 않는다
            Step(1f, F(2, 1100, 100, 'b')); Step(1.1f, F(2, 1100, 100, 'm'), F(3, 100, 100, 'b')); Step(1.2f, F(2, 1200, 100, 'm'), F(3, 150, 100, 'm'));
            Assert.AreEqual(50f, drag.x, 0.01f);
            Assert.AreEqual(1f, zoom);
        }

        [Test]
        public void Tablet_IsSevenInchesOrMore()
        {
            Assert.IsTrue(DeviceProfile.IsTablet(2560, 1600, 274f), "11인치급 태블릿");
            Assert.IsTrue(DeviceProfile.IsTablet(1340, 800, 179f), "8.7인치급 태블릿");
            Assert.IsFalse(DeviceProfile.IsTablet(1080, 2340, 411f), "6인치급 폰");
            Assert.IsTrue(DeviceProfile.IsTablet(2560, 1600, 0f), "dpi를 모를 때");
            Assert.IsFalse(DeviceProfile.IsTablet(1080, 2340, 0f));
        }
    }
}
