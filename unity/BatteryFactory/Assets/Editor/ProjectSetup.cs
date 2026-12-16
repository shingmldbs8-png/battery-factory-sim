// 프로젝트 설정 자동화 (메뉴: BatteryFactory/프로젝트 설정).
// URP_PC·URP_Mobile 에셋과 Quality 레벨 2개, PanelSettings·테마, MainMenu·Factory 씬, 빌드 설정을 만든다.
// 몇 번 실행해도 같은 결과가 나오도록 작성 (이미 있는 에셋은 다시 설정만 함).
using System.IO;
using BatteryFactory.App;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

public static class ProjectSetup
{
    const string SettingsDir = "Assets/Settings";
    const string UiDir = "Assets/UI";
    const string ScenesDir = "Assets/Scenes";
    public const string Version = "0.1.0";

    [MenuItem("BatteryFactory/프로젝트 설정 (URP·품질·UI·씬)")]
    public static void RunAll()
    {
        var (pc, mobile) = SetupUrp();
        SetupQuality(pc, mobile);
        var panel = SetupPanelSettings();
        var bloom = SetupVolumeProfile();
        SetupWorkpieceMaterials();
        CreateMainMenuScene(panel);
        CreateFactoryScene(panel, bloom);
        SetupBuildAndPlayer();
        AssetDatabase.SaveAssets();
        Debug.Log("BatteryFactory 프로젝트 설정 완료");
    }

    // ── URP 프로필 (05_platform.md 5.6) ───────────────

    public static (UniversalRenderPipelineAsset pc, UniversalRenderPipelineAsset mobile) SetupUrp()
    {
        Directory.CreateDirectory(SettingsDir);
        var pc = MakeUrp("URP_PC", msaa: 4, hdr: true, shadowRes: 2048, soft: true, shadowDist: 80f, renderScale: 1f);
        var mobile = MakeUrp("URP_Mobile", msaa: 1, hdr: false, shadowRes: 1024, soft: false, shadowDist: 80f, renderScale: 1f);
        GraphicsSettings.defaultRenderPipeline = pc;
        return (pc, mobile);
    }

    static UniversalRenderPipelineAsset MakeUrp(string name, int msaa, bool hdr, int shadowRes, bool soft, float shadowDist, float renderScale)
    {
        var rendererPath = $"{SettingsDir}/{name}_Renderer.asset";
        var assetPath = $"{SettingsDir}/{name}.asset";
        var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
        if (renderer == null)
        {
            renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, rendererPath);
        }
        if (renderer.postProcessData == null)
        {
            // 블룸 등 후처리 셰이더 묶음 (URP 패키지 기본값)
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(renderer);
        }
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (asset == null)
        {
            asset = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(asset, assetPath);
        }
        var so = new SerializedObject(asset);
        Set(so, "m_MSAA", msaa);
        Set(so, "m_SupportsHDR", hdr);
        Set(so, "m_RenderScale", renderScale);
        Set(so, "m_ShadowDistance", shadowDist);
        Set(so, "m_MainLightShadowmapResolution", shadowRes);
        Set(so, "m_MainLightShadowsSupported", true);
        Set(so, "m_SoftShadowsSupported", soft);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
        return asset;
    }

    static void Set(SerializedObject so, string prop, object value)
    {
        var p = so.FindProperty(prop);
        if (p == null) { Debug.LogWarning($"URP 속성 없음: {prop}"); return; }
        switch (value)
        {
            case int i: p.intValue = i; break;
            case float f: p.floatValue = f; break;
            case bool b: p.boolValue = b; break;
        }
    }

    // ── Quality 레벨 2개 + 플랫폼별 기본값 ───────────

    public static void SetupQuality(RenderPipelineAsset pc, RenderPipelineAsset mobile)
    {
        var qsObj = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
        var so = new SerializedObject(qsObj);
        var arr = so.FindProperty("m_QualitySettings");
        if (arr.arraySize < 2) arr.arraySize = 2;
        arr.arraySize = 2;
        ConfigureLevel(arr.GetArrayElementAtIndex(0), "PC", pc, aa: 4, shadows: 2, shadowRes: 3, vsync: 1);
        ConfigureLevel(arr.GetArrayElementAtIndex(1), "Mobile", mobile, aa: 0, shadows: 1, shadowRes: 1, vsync: 0);
        so.FindProperty("m_CurrentQuality").intValue = 0;

        var per = so.FindProperty("m_PerPlatformDefaultQuality");
        per.ClearArray();
        foreach (var (platform, level) in new[] { ("Standalone", 0), ("Android", 1), ("WebGL", 1), ("iPhone", 1) })
        {
            per.InsertArrayElementAtIndex(per.arraySize);
            var e = per.GetArrayElementAtIndex(per.arraySize - 1);
            e.FindPropertyRelative("first").stringValue = platform;
            e.FindPropertyRelative("second").intValue = level;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        QualitySettings.SetQualityLevel(0, true);
    }

    static void ConfigureLevel(SerializedProperty e, string name, RenderPipelineAsset rp, int aa, int shadows, int shadowRes, int vsync)
    {
        e.FindPropertyRelative("name").stringValue = name;
        e.FindPropertyRelative("customRenderPipeline").objectReferenceValue = rp;
        e.FindPropertyRelative("antiAliasing").intValue = aa;
        e.FindPropertyRelative("shadows").intValue = shadows;
        e.FindPropertyRelative("shadowResolution").intValue = shadowRes;
        e.FindPropertyRelative("vSyncCount").intValue = vsync;
    }

    // ── UI Toolkit ───────────────────────────────────

    public static PanelSettings SetupPanelSettings()
    {
        var themePath = $"{UiDir}/BatteryTheme.tss";
        if (!File.Exists(themePath))
        {
            File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(themePath);
        }
        var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
        var path = $"{UiDir}/PanelSettings.asset";
        var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
        if (ps == null)
        {
            ps = ScriptableObject.CreateInstance<PanelSettings>();
            AssetDatabase.CreateAsset(ps, path);
        }
        ps.themeStyleSheet = theme;
        ps.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        ps.referenceResolution = new Vector2Int(1920, 1080);
        ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        ps.match = 0.5f;
        EditorUtility.SetDirty(ps);
        return ps;
    }

    // ── 작업물 재질 (08_cell_build_view): 반투명·양면 변형이 빌드에 남도록 에셋으로 만든다 ──

    [MenuItem("BatteryFactory/작업물 재질 만들기")]
    public static void SetupWorkpieceMaterials()
    {
        MakeLit("WorkSolid", transparent: false, twoSided: false);
        MakeLit("WorkGlass", transparent: true, twoSided: false);
        MakeLit("WorkFilm", transparent: false, twoSided: true);
        MakeLit("WorkFilmGlass", transparent: true, twoSided: true);
        AssetDatabase.SaveAssets();
    }

    static void MakeLit(string name, bool transparent, bool twoSided)
    {
        const string dir = "Assets/Resources/Materials";
        Directory.CreateDirectory(dir);
        var path = $"{dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetFloat("_Cull", twoSided ? 0f : 2f);
        m.doubleSidedGI = twoSided;
        m.SetFloat("_Surface", transparent ? 1f : 0f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
        m.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_SrcBlendAlpha", 1f);
        m.SetFloat("_DstBlendAlpha", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
        m.SetFloat("_ZWrite", transparent ? 0f : 1f);
        if (transparent) m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); else m.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", transparent ? "Transparent" : "Opaque");
        m.renderQueue = (int)(transparent ? RenderQueue.Transparent : RenderQueue.Geometry);
        EditorUtility.SetDirty(m);
    }

    static VolumeProfile SetupVolumeProfile()
    {
        var path = $"{SettingsDir}/Factory_Volume.asset";
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (profile == null)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, path);
        }
        if (!profile.TryGet<Bloom>(out var bloom))
        {
            bloom = profile.Add<Bloom>(true);
            AssetDatabase.AddObjectToAsset(bloom, profile);
        }
        bloom.intensity.Override(0.25f);
        bloom.threshold.Override(1.1f);
        if (!profile.TryGet<Tonemapping>(out var tone))
        {
            tone = profile.Add<Tonemapping>(true);
            AssetDatabase.AddObjectToAsset(tone, profile);
        }
        tone.mode.Override(TonemappingMode.Neutral);
        EditorUtility.SetDirty(profile);
        return profile;
    }

    // ── 씬 ───────────────────────────────────────────

    static GameObject UiObject(string name, PanelSettings panel, string uxml)
    {
        var go = new GameObject(name);
        var doc = go.AddComponent<UIDocument>();
        // 씬을 새로 열면 앞에서 받은 참조가 끊길 수 있어 경로로 다시 읽고, 직렬화 필드에 직접 넣는다
        panel = AssetDatabase.LoadAssetAtPath<PanelSettings>($"{UiDir}/PanelSettings.asset");
        var so = new SerializedObject(doc);
        so.FindProperty("m_PanelSettings").objectReferenceValue = panel;
        so.FindProperty("sourceAsset").objectReferenceValue = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{UiDir}/{uxml}.uxml");
        so.ApplyModifiedPropertiesWithoutUndo();
        if (doc.panelSettings == null) Debug.LogError($"{name}: PanelSettings 연결 실패");
        return go;
    }

    public static void CreateMainMenuScene(PanelSettings panel)
    {
        Directory.CreateDirectory(ScenesDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.09f, 0.11f, 0.14f);
        var ui = UiObject("UI", panel, "MainMenu");
        ui.AddComponent<MainMenuController>();
        EditorSceneManager.SaveScene(scene, $"{ScenesDir}/{MainMenuController.SceneName}.unity");
    }

    public static void CreateFactoryScene(PanelSettings panel, VolumeProfile profile)
    {
        Directory.CreateDirectory(ScenesDir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 10f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 200f;
        camGo.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
        var data = camGo.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        camGo.AddComponent<CameraController>();

        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.1f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.6f;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.62f);

        var volGo = new GameObject("Global Volume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;

        var ui = UiObject("UI", panel, "Factory");
        ui.AddComponent<FactoryController>();
        EditorSceneManager.SaveScene(scene, $"{ScenesDir}/{FactoryController.SceneName}.unity");
    }

    static void SetupBuildAndPlayer()
    {
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene($"{ScenesDir}/{MainMenuController.SceneName}.unity", true),
            new EditorBuildSettingsScene($"{ScenesDir}/{FactoryController.SceneName}.unity", true),
        };
        PlayerSettings.bundleVersion = Version;
        PlayerSettings.productName = "BatteryFactory";
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
    }
}
