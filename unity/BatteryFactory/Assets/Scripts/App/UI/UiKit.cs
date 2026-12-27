// UI Toolkit 공통 부품: 신뢰도 배지, 방향 화살표, 제목, 세그먼트 버튼, 한글 글꼴, 출처 목록.
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.TextCore.Text;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class UiKit
    {
        /// <summary>완성품 화면과 휴대 기기 공장 화면의 밝은 배경. Common.uss의 --page와 어울리는 색.</summary>
        public static readonly Color Backdrop = new Color(0.86f, 0.89f, 0.91f);

        public static Label Label(string text, params string[] classes)
        {
            var l = new Label(text);
            foreach (var c in classes) l.AddToClassList(c);
            return l;
        }

        public static VisualElement Box(params string[] classes)
        {
            var v = new VisualElement();
            foreach (var c in classes) v.AddToClassList(c);
            return v;
        }

        public static Button Button(string text, Action onClick, params string[] classes)
        {
            var b = new Button(onClick) { text = text };
            b.AddToClassList("btn");
            foreach (var c in classes) b.AddToClassList(c);
            return b;
        }

        public static Label Section(string text) => Label(text, "section-title");

        /// <summary>신뢰도 배지 (high·medium·trend). 모든 결과 값 옆에 붙인다 (AT-5).</summary>
        public static Label Badge(string confidence)
        {
            var c = string.IsNullOrEmpty(confidence) ? "trend" : confidence;
            var l = Label(UiText.ConfidenceName(c), "badge", "badge-" + c);
            l.tooltip = c == "high" ? "PyBaMM 전기화학 계산 (계산표 보간)"
                : c == "medium" ? "공정 조건 → 물성 경험식, 또는 계산표 보간 오차가 기준보다 큰 영역"
                : "정성적 경향 (방향만 믿을 것)";
            return l;
        }

        public static Label Arrow(string direction, bool goodWhenUp = true)
        {
            var l = Label(UiText.Arrow(direction), "arrow", "arrow-" + (direction ?? "flat"));
            return l;
        }

        /// <summary>여러 버튼 중 하나만 켜지는 묶음.</summary>
        public static VisualElement Segmented(IList<(string id, string text, bool enabled)> items, string selected,
            Action<string> onSelect)
        {
            var row = Box("seg");
            foreach (var (id, text, enabled) in items)
            {
                var b = Button(text, null, "seg-btn");
                b.userData = id;
                b.SetEnabled(enabled);
                b.EnableInClassList("selected", id == selected);
                b.clicked += () =>
                {
                    foreach (var child in row.Children()) child.EnableInClassList("selected", child == b);
                    onSelect(id);
                };
                row.Add(b);
            }
            return row;
        }

        /// <summary>코드에서 값이 바뀌었을 때 세그먼트 버튼 표시만 맞춘다.</summary>
        public static void SelectSegment(VisualElement host, string id)
        {
            if (host == null) return;
            foreach (var b in host.Query<Button>(className: "seg-btn").ToList())
                b.EnableInClassList("selected", (string)b.userData == id);
        }

        // ── 한글 글꼴 ──────────────────────────────────

        static FontAsset korean;

        /// <summary>
        /// 미리 그려 둔 글꼴 에셋 (Resources/Fonts/KoreanUI, 메뉴 BatteryFactory/한글 글꼴 만들기).
        /// OS 글꼴로 실행 중에 글자를 만들면 PC에서 글자가 깨진 일이 있어 쓰지 않는다.
        /// </summary>
        public static FontAsset KoreanFont => korean != null ? korean : (korean = Resources.Load<FontAsset>("Fonts/KoreanUI"));

        public static void ApplyKoreanFont(VisualElement root)
        {
            if (KoreanFont == null) { Debug.LogError("Resources/Fonts/KoreanUI 없음. 메뉴 BatteryFactory/한글 글꼴 만들기를 실행하세요"); return; }
            root.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromSDFFont(KoreanFont));
        }

        /// <summary>화면 좌표(왼쪽 아래 원점) → 패널 좌표.</summary>
        public static Vector2 ScreenToPanel(IPanel panel, Vector2 screen) =>
            RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screen.x, Screen.height - screen.y));

        /// <summary>그 위치에 입력을 받는 UI가 있는지 (picking-mode Ignore 요소는 제외됨).</summary>
        public static bool IsOverUi(IPanel panel, Vector2 screen)
        {
            if (panel == null) return false;
            var picked = panel.Pick(ScreenToPanel(panel, screen));
            return picked != null;
        }
    }

    /// <summary>content/sources.json 출처 목록 (id → 짧은 표기).</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SourceCatalog
    {
        static Dictionary<string, (string shortName, string title)> map;

        static void Load()
        {
            map = new Dictionary<string, (string, string)>();
            var asset = Resources.Load<UnityEngine.TextAsset>("SimData/content/sources");
            if (asset == null) return;
            foreach (var s in JObject.Parse(asset.text)["sources"] ?? new JArray())
            {
                var id = (string)s["id"];
                if (id == null) continue;
                string authors = s["authors"]?.ToString() ?? "";
                int cut = authors.IndexOfAny(new[] { ';', ',' });
                if (cut >= 0) authors = authors.Substring(0, cut);
                authors = authors.Trim();
                string year = s["year"]?.ToString() ?? "";
                string shortName = authors.Length == 0 ? id : (authors + " " + year).Trim();
                map[id] = (shortName, (string)s["title"] ?? id);
            }
        }

        public static string Short(string id)
        {
            if (map == null) Load();
            return id != null && map.TryGetValue(id, out var v) ? v.shortName : id;
        }

        public static string Title(string id)
        {
            if (map == null) Load();
            return id != null && map.TryGetValue(id, out var v) ? v.title : id;
        }

        /// <summary>출처 id 목록을 "Chen 2020, ..." 한 줄로.</summary>
        public static string Join(IEnumerable<string> ids) =>
            string.Join(", ", (ids ?? Enumerable.Empty<string>()).Distinct().Select(Short));
    }
}
