// 확대 무대 시범용 에셋 설정 (docs/design/13_visual_pilot.md). 메뉴: BatteryFactory/확대 무대 설정
// 색 공간, 무늬·반사 이미지 가져오기, 재질 4종, 틈새 그림자가 있는 전용 렌더러, 무대 화면 효과를 만든다.
// 몇 번 실행해도 같은 결과가 나온다.
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class StageSetup
{
    const string Art = "Assets/Art/Stage/";

    /// <summary>앱 전체 색 공간. 되돌리려면 이 값을 Gamma로 하고 다시 실행한다.</summary>
    [MenuItem("BatteryFactory/색 공간을 리니어로")]
    public static void SetLinear()
    {
        PlayerSettings.colorSpace = ColorSpace.Linear;
        AssetDatabase.SaveAssets();
        Debug.Log("색 공간: " + PlayerSettings.colorSpace);
    }

    [MenuItem("BatteryFactory/확대 무대 설정")]
    public static void Run()
    {
        ImportTextures();
        ImportModels();
        Directory.CreateDirectory("Assets/Resources/Materials");
        var steelN = Load("metal_brushed_n");
        MakeMaterial("StageSteel", null, steelN, 0.35f, new Vector2(1f, 1f));
        MakeMaterial("StagePaint", null, null, 0f, Vector2.one);
        MakeMaterial("StageCoat", Load("coating_grain"), Load("coating_grain_n"), 0.55f, new Vector2(1.6f, 1.6f));
        MakeMaterial("StageFoil", null, steelN, 0.12f, new Vector2(0.5f, 2f));
        MakeRenderer();
        MakeVolume();
        AssetDatabase.SaveAssets();
        Debug.Log("확대 무대 설정 완료");
    }

    static Texture2D Load(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + ".png");

    static void ImportTextures()
    {
        AssetDatabase.Refresh();
        foreach (var name in new[] { "metal_brushed_n", "coating_grain_n", "coating_grain" })
        {
            var ti = (TextureImporter)AssetImporter.GetAtPath(Art + name + ".png");
            ti.textureType = name.EndsWith("_n") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 8;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        var env = (TextureImporter)AssetImporter.GetAtPath("Assets/Resources/Stage/studio_env.hdr");
        env.textureShape = TextureImporterShape.TextureCube;
        env.generateCubemap = TextureImporterGenerateCubemap.Cylindrical;
        var s = new TextureImporterSettings();
        env.ReadTextureSettings(s);
        s.cubemapConvolution = TextureImporterCubemapConvolution.Specular;
        s.seamlessCubemap = true;
        env.SetTextureSettings(s);
        env.mipmapEnabled = true;
        env.maxTextureSize = 256;
        env.SaveAndReimport();
    }

    static void ImportModels()
    {
        if (!(AssetImporter.GetAtPath("Assets/Resources/Models/slitter.fbx") is ModelImporter mi)) return;
        mi.materialImportMode = ModelImporterMaterialImportMode.None;
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importCameras = mi.importLights = false;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.isReadable = false;
        mi.SaveAndReimport();
    }

    static void MakeMaterial(string name, Texture2D baseMap, Texture2D normal, float bump, Vector2 tiling)
    {
        var path = $"Assets/Resources/Materials/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetTexture("_BaseMap", baseMap);
        m.SetTexture("_BumpMap", normal);
        m.SetFloat("_BumpScale", bump);
        m.SetTextureScale("_BaseMap", tiling);
        if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        EditorUtility.SetDirty(m);
    }

    /// <summary>URP_PC에 두 번째 렌더러를 더한다. 공장 카메라는 첫 번째를 그대로 쓴다.</summary>
    static void MakeRenderer()
    {
        const string path = "Assets/Settings/URP_PC_Stage_Renderer.asset";
        var main = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/Settings/URP_PC_Renderer.asset");
        var r = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
        if (r == null)
        {
            r = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(r, path);
        }
        r.postProcessData = main.postProcessData;
        if (r.rendererFeatures.Count == 0)
        {
            var ao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
            ao.name = "틈새 그림자";
            AssetDatabase.AddObjectToAsset(ao, r);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ao, out _, out long id);
            var so = new SerializedObject(r);
            var list = so.FindProperty("m_RendererFeatures");
            list.arraySize = 1;
            list.GetArrayElementAtIndex(0).objectReferenceValue = ao;
            var map = so.FindProperty("m_RendererFeatureMap");
            map.arraySize = 1;
            map.GetArrayElementAtIndex(0).longValue = id;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        EditorUtility.SetDirty(r);
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/URP_PC.asset");
        var aso = new SerializedObject(asset);
        var data = aso.FindProperty("m_RendererDataList");
        if (data.arraySize < 2) data.arraySize = 2;
        data.GetArrayElementAtIndex(1).objectReferenceValue = r;
        aso.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    static void MakeVolume()
    {
        const string path = "Assets/Resources/Stage/StageVolume.asset";
        var p = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
        if (p == null)
        {
            p = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(p, path);
        }
        var ao = Get<ScreenSpaceAmbientOcclusionVolumeOverride>(p);
        SetParam(ao, "m_Intensity", 0.9f);
        SetParam(ao, "m_Radius", 0.35f);
        var bloom = Get<Bloom>(p);
        bloom.intensity.Override(0.18f);
        bloom.threshold.Override(1.2f);
        var color = Get<ColorAdjustments>(p);
        color.contrast.Override(8f);
        color.postExposure.Override(0.1f);
        EditorUtility.SetDirty(p);
    }

    static T Get<T>(VolumeProfile p) where T : VolumeComponent
    {
        if (p.TryGet<T>(out var c)) return c;
        c = p.Add<T>(true);
        // 바꾼 항목만 덮어쓰도록 나머지는 기본값을 따른다
        c.SetAllOverridesTo(false);
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    static void SetParam(VolumeComponent c, string field, float value)
    {
        var so = new SerializedObject(c);
        var f = so.FindProperty(field);
        if (f == null) { Debug.LogError("틈새 그림자 항목 없음: " + field); return; }
        f.FindPropertyRelative("m_OverrideState").boolValue = true;
        f.FindPropertyRelative("m_Value").floatValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
