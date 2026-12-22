// 기기에 맞는 품질 단계를 시작할 때 정한다 (05_platform.md 5.6: PC = 0, 휴대 기기·웹 = 1).
// 유니티는 마지막에 쓴 품질을 PC에 저장해 두고 프로젝트 기본값보다 먼저 쓴다. 그 값이 휴대 기기용으로 남아 있으면
// Windows에서도 모서리 다듬기·후처리가 꺼진 채 돌아가므로, 저장된 값에 기대지 않는다.
using UnityEngine;

namespace BatteryFactory.App
{
    public static class QualityChoice
    {
        public const int Pc = 0, Mobile = 1;

        public static int For(RuntimePlatform p) =>
            p == RuntimePlatform.Android || p == RuntimePlatform.IPhonePlayer || p == RuntimePlatform.WebGLPlayer ? Mobile : Pc;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Apply()
        {
            if (Application.isEditor) return;   // 에디터에서는 고른 품질로 확인할 수 있게 둔다
            int want = For(Application.platform);
            if (QualitySettings.GetQualityLevel() != want) QualitySettings.SetQualityLevel(want, true);
        }
    }
}
