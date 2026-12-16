// 화면 글꼴 만들기 (메뉴: BatteryFactory/한글 글꼴 만들기).
// 게임을 켤 때 OS 글꼴로 글자를 즉석에서 만들면 글자가 깨지는 일이 있어, 쓰는 글자를 모두 미리 그려 에셋으로 저장한다.
// 새 글자를 쓰면 다시 실행해야 한다 (빠진 글자는 FontTests가 잡는다).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

public static class FontBuilder
{
    const string Source = "Assets/Fonts/NotoSansKR-Regular.ttf";
    const string Target = "Assets/Resources/Fonts/KoreanUI.asset";

    /// <summary>코드·화면 정의·데이터에 나오는 모든 글자 + 영문·숫자·기호.</summary>
    public static string UsedCharacters()
    {
        var set = new HashSet<char>(Enumerable.Range(0x20, 0x5F).Select(i => (char)i)) { '\u00A0' };
        foreach (var (dir, ext) in new[] { ("Assets/Scripts", "*.cs"), ("Assets/UI", "*.uxml"), ("Assets/Resources", "*.json") })
            foreach (var f in Directory.GetFiles(dir, ext, SearchOption.AllDirectories))
                foreach (var c in File.ReadAllText(f))
                    if (!char.IsControl(c) && c != '\uFEFF') set.Add(c);
        return new string(set.OrderBy(c => c).ToArray());
    }

    /// <summary>한글을 글자 중간이 아니라 띄어쓰기에서 줄바꿈하게 한다 (마침표만 다음 줄로 떨어지는 것 방지).</summary>
    static void SetupTextSettings(FontAsset font)
    {
        const string path = "Assets/UI/KoreanTextSettings.asset";
        var ts = AssetDatabase.LoadAssetAtPath<PanelTextSettings>(path);
        if (ts == null)
        {
            ts = ScriptableObject.CreateInstance<PanelTextSettings>();
            AssetDatabase.CreateAsset(ts, path);
        }
        var so = new SerializedObject(ts);
        var hangul = so.FindProperty("m_UnicodeLineBreakingRules.m_UseModernHangulLineBreakingRules");
        if (hangul == null) Debug.LogError("한글 글꼴: 줄바꿈 설정 속성을 찾지 못함");
        else hangul.boolValue = true;
        so.FindProperty("m_DefaultFontAsset").objectReferenceValue = font;
        so.ApplyModifiedPropertiesWithoutUndo();
        var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/UI/PanelSettings.asset");
        panel.textSettings = ts;
        EditorUtility.SetDirty(panel);
    }

    [MenuItem("BatteryFactory/한글 글꼴 만들기")]
    public static void Build()
    {
        var font = AssetDatabase.LoadAssetAtPath<Font>(Source);
        var fa = FontAsset.CreateFontAsset(font, 54, 6, GlyphRenderMode.SDFAA, 2048, 2048, AtlasPopulationMode.Dynamic, false);
        bool ok = fa.TryAddCharacters(UsedCharacters(), out string missing);
        if (!ok) Debug.LogError("글꼴에 넣지 못한 글자: " + missing);
        fa.atlasPopulationMode = AtlasPopulationMode.Static;
        fa.name = "KoreanUI";
        Directory.CreateDirectory(Path.GetDirectoryName(Target));
        AssetDatabase.DeleteAsset(Target);
        AssetDatabase.CreateAsset(fa, Target);
        fa.atlasTexture.name = "KoreanUI Atlas";
        fa.material.name = "KoreanUI Material";
        AssetDatabase.AddObjectToAsset(fa.atlasTexture, fa);
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        EditorUtility.SetDirty(fa);
        SetupTextSettings(fa);
        AssetDatabase.SaveAssets();
        Debug.Log($"한글 글꼴 {(ok ? "완료" : "실패")}: 글자 {fa.characterTable.Count}개, 그림 {fa.atlasTexture.width}x{fa.atlasTexture.height}, {fa.atlasPopulationMode}");
        if (!ok && Application.isBatchMode) EditorApplication.Exit(1);
    }
}
