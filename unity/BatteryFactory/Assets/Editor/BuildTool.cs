// Windows 실행 파일 빌드 (메뉴: BatteryFactory/Windows 빌드).
// 명령줄: Unity.exe -batchmode -quit -projectPath … -buildTarget Win64 -executeMethod BuildTool.BuildWindows
// 결과는 Builds/Windows/ (git에 올리지 않음). 폴더째로 옮겨야 실행된다.
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildTool
{
    public const string WindowsDir = "Builds/Windows";

    [MenuItem("BatteryFactory/Windows 빌드")]
    public static void BuildWindows()
    {
        Directory.CreateDirectory(WindowsDir);
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
            locationPathName = WindowsDir + "/BatteryFactory.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None,
        });
        var sum = report.summary;
        Debug.Log($"Windows 빌드 {sum.result}: {sum.totalSize / 1048576f:F0} MB, {sum.totalTime.TotalSeconds:F0}초, 오류 {sum.totalErrors}");
        if (sum.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
