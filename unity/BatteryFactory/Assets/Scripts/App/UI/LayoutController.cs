// 화면 비율로 가로(landscape)·세로(portrait) USS 클래스만 바꾼다 (패널 배치는 USS가 결정).
// 1단계는 가로 배치 완성, 세로 USS는 빈 틀 (docs/design/05_platform.md 5.4).
using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public enum ScreenLayout { Landscape, Portrait }

    public sealed class LayoutController
    {
        public const string LandscapeClass = "landscape";
        public const string PortraitClass = "portrait";

        readonly VisualElement root;
        bool hasLayout;

        public ScreenLayout Current { get; private set; }
        public event Action<ScreenLayout> Changed;

        public LayoutController(VisualElement root) => this.root = root;

        /// <summary>폭 > 높이면 가로. 정사각형은 가로로 본다.</summary>
        public static ScreenLayout Decide(float width, float height) =>
            width >= height ? ScreenLayout.Landscape : ScreenLayout.Portrait;

        /// <summary>화면 크기를 넣으면 배치가 바뀌었을 때만 클래스 교체 + 이벤트 1회 (UT-13).</summary>
        public bool Apply(float width, float height)
        {
            var next = Decide(width, height);
            if (hasLayout && next == Current) return false;
            hasLayout = true;
            Current = next;
            if (root != null)
            {
                root.EnableInClassList(LandscapeClass, next == ScreenLayout.Landscape);
                root.EnableInClassList(PortraitClass, next == ScreenLayout.Portrait);
            }
            Changed?.Invoke(next);
            return true;
        }

        public void Tick() => Apply(Screen.width, Screen.height);
    }
}
