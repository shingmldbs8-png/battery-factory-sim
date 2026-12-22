// 확대 무대를 같은 각도·같은 진행률로 찍는다 (docs/design/13_visual_pilot.md ST-80).
// 명령줄: Unity.exe -batchmode -quit -projectPath … -executeMethod StageCapture.Run -shotDir <폴더>
using System;
using System.IO;
using BatteryFactory.App;
using BatteryFactory.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StageCapture
{
    static readonly (string file, string step, string tag, float t, float wear)[] Shots =
    {
        ("slit", "cathode.slit", "slit", 0.75f, 0.2f),
        ("slit_burr", "cathode.slit", "slit", 1f, 0.8f),
        ("slit_anode", "anode.slit", "slit", 1f, 0.2f),
        ("rewind", "cathode.slit", "rewind", 0.6f, 0.2f),
        ("rewind_end", "cathode.slit", "rewind", 1f, 0.2f),
        ("press", "cathode.press", "press", 0.7f, 0.2f),
    };

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int a = Array.IndexOf(args, "-shotDir");
        string dir = a >= 0 ? args[a + 1] : "Temp/shots";
        Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
        QualitySettings.SetQualityLevel(0, true);
        // 에디터 명령줄에서는 화면이 한 번도 돌지 않아 반사 프로브가 늦게 등록된다. 같은 이미지를 기본 반사로 걸어 둔다
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Resources.Load<Cubemap>("Stage/studio_env");
        GameSession.Backend.Initialize();
        var chain = ProcessCatalog.Keys();
        Debug.Log("공정 키: " + string.Join(", ", chain));
        Capture(dir, chain);
        // 모델 없이 기본 도형으로도 찍는다 (단계 비교, 모델 파일이 빠졌을 때 모습 확인)
        WorkModels.ForcePrimitives = true;
        Capture(dir + "/primitives", chain);
        WorkModels.ForcePrimitives = false;
        Debug.Log("촬영 완료: " + dir);
    }

    /// <summary>에셋 설정을 다시 하고 찍는다 (무늬·모델·조명 값을 고칠 때).</summary>
    public static void SetupAndRun()
    {
        StageSetup.Run();
        Run();
    }

    static void Capture(string dir, System.Collections.Generic.List<string> chain)
    {
        Directory.CreateDirectory(dir);
        foreach (var s in Shots)
        {
            int si = chain.FindIndex(k => k.StartsWith(s.step.Split('.')[0]) && DetailCatalog.KindOf(k) == DetailCatalog.KindOf(s.step));
            if (si < 0) { Debug.LogError("공정 없음: " + s.step); continue; }
            string id = chain[si];
            int ki = Array.FindIndex(DetailCatalog.For(id), x => x.Tag == s.tag);
            var go = new GameObject("capture");
            var v = go.AddComponent<WorkpieceView>();
            v.Ensure();
            v.Resize(1600, 1000);
            v.Visible = true;
            var state = WorkpieceTimeline.At(chain, si, ki, s.t);
            var vp = new VisualParams { Wear = s.wear, RiskScore = s.wear > 0.6f ? 0.8 : 0.0, RiskId = s.wear > 0.6f ? "burr" : null };
            for (int i = 0; i < 40; i++) v.Show(state, new WorkpieceSpec(), id, s.tag, s.t, vp, 0.05f);
            v.Cam.Render();
            v.Cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = v.Target;
            var tex = new Texture2D(v.Target.width, v.Target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(dir, s.file + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
