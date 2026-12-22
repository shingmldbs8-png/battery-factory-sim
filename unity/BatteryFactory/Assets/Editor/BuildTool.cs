// 실행 파일·앱 빌드 (메뉴: BatteryFactory/Windows 빌드, BatteryFactory/Android 빌드).
// 명령줄: Unity.exe -batchmode -quit -projectPath … -buildTarget Win64 -executeMethod BuildTool.BuildWindows
// 결과는 Builds/Windows/ (git에 올리지 않음). 폴더째로 옮겨야 실행된다.
// Android: -buildTarget Android -executeMethod BuildTool.BuildAndroid → Builds/Android/BatteryFactory.apk
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildTool
{
    public const string WindowsDir = "Builds/Windows";
    public const string AndroidApk = "Builds/Android/BatteryFactory.apk";
    /// <summary>앱 고유 이름. 바꾸면 업데이트가 아니라 다른 앱으로 설치되고 저장 내용도 이어지지 않는다.</summary>
    public const string AndroidId = "com.batteryfactory.sim";

    [MenuItem("BatteryFactory/Windows 빌드")]
    public static void BuildWindows()
    {
        // -buildDir <폴더>를 주면 평소 배포 폴더를 건드리지 않고 다른 곳에 만든다 (전후 비교용)
        var args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-buildDir");
        Build("Windows", BuildTarget.StandaloneWindows64, (i >= 0 ? args[i + 1] : WindowsDir) + "/BatteryFactory.exe");
    }

    /// <summary>태블릿·폰에 직접 설치하는 APK. 빌드할 때마다 버전 코드를 1 올려 설치된 앱 위에 업데이트되게 한다.</summary>
    [MenuItem("BatteryFactory/Android 빌드")]
    public static void BuildAndroid()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
        {
            Debug.LogError("Android 빌드 도구가 없습니다. Unity Hub > 설치 > 모듈 추가에서 Android Build Support를 설치하세요");
            if (Application.isBatchMode) EditorApplication.Exit(1);
            return;
        }
        var android = NamedBuildTarget.Android;
        PlayerSettings.SetApplicationIdentifier(android, AndroidId);
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetManagedStrippingLevel(android, ManagedStrippingLevel.Minimal);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.renderOutsideSafeArea = false;
        PlayerSettings.Android.bundleVersionCode++;
        EditorUserBuildSettings.buildAppBundle = false;
        Build("Android", BuildTarget.Android, AndroidApk);
        AssetDatabase.SaveAssets();
    }

    static void Build(string label, BuildTarget target, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = path,
            target = target,
            options = BuildOptions.None,
        });
        var sum = report.summary;
        Debug.Log($"{label} 빌드 {sum.result}: {sum.totalSize / 1048576f:F0} MB, {sum.totalTime.TotalSeconds:F0}초, 오류 {sum.totalErrors}");
        if (sum.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
