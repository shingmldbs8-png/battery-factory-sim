// 기기에 맞춘 설정: 화면 방향, 글자·버튼 크기, 조작 안내 문구 (docs/design/05_platform.md 5.3).
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public static class DeviceProfile
    {
        public const float TabletInches = 7f;
        /// <summary>태블릿은 화면이 작아 PC(1920x1080)보다 글자·버튼을 1.2배 크게 그린다.</summary>
        public static readonly Vector2Int TabletReference = new Vector2Int(1600, 900);

        /// <summary>손가락으로 조작하는 기기인지. Windows 터치 화면은 마우스로 바뀌어 들어오므로 제외한다.</summary>
        public static bool IsTouch { get; internal set; } = Application.isMobilePlatform;

        /// <summary>대각선 7인치 이상이면 태블릿. dpi를 모르면 짧은 변 해상도로 짐작한다.</summary>
        public static bool IsTablet(int width, int height, float dpi) =>
            dpi > 0f ? Mathf.Sqrt((float)width * width + (float)height * height) / dpi >= TabletInches : Mathf.Min(width, height) >= 1200;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SetupScreen()
        {
            if (!Application.isMobilePlatform) return;
            Application.targetFrameRate = 30;
            if (IsTablet(Screen.width, Screen.height, Screen.dpi))
            {
                Screen.autorotateToLandscapeLeft = Screen.autorotateToLandscapeRight = true;
                Screen.autorotateToPortrait = Screen.autorotateToPortraitUpsideDown = false;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
            else Screen.orientation = ScreenOrientation.Portrait;
        }

        public static void ApplyScale(UIDocument doc)
        {
            if (!IsTouch || doc.panelSettings == null) return;
            if (IsTablet(Screen.width, Screen.height, Screen.dpi)) doc.panelSettings.referenceResolution = TabletReference;
        }

        public static string ViewHint => IsTouch
            ? "두 손가락: 확대 · 한 손가락으로 끌기: 이동 · 빈 곳 두 번 누르기: 처음 시점"
            : "휠: 확대 · 오른쪽/빈 곳 드래그: 이동 · 빈 곳 더블클릭: 처음 시점";

        public static string ViewHintBeginner => "[셀 설계]에서 전압과 에너지를 정하고 [제작]을 눌러 보세요 · " + (IsTouch
            ? "두 손가락: 확대 · 끌기: 이동 · 빈 곳 두 번 누르기: 처음 시점"
            : "휠: 확대 · 드래그: 이동 · 빈 곳 더블클릭: 처음 시점");

        public static string FinishedHint => IsTouch ? "끌기: 돌리기 · 두 손가락: 확대" : "드래그: 돌리기 · 휠: 확대";
    }
}
