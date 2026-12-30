// 제작 연출 막대 (라인 화면 아래): 진행 막대 · 공정 자막 · 값 카드 · 단면 확대 · 조작 버튼 (R-33·R-34).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class ProductionHud
    {
        public readonly VisualElement Root;
        readonly Label counter, title, caption, note, timeLeft, warn;
        readonly VisualElement values, fill, ticks, zones, modeHost, actions;
        readonly List<int> tickIndex = new List<int>();
        readonly CrossSectionView cross;
        readonly Button pauseBtn, skipBtn;
        readonly Dictionary<float, Button> speedBtns = new Dictionary<float, Button>();
        string tickKey;

        public event Action PauseToggled;
        public event Action<float> SpeedChanged;
        public event Action SkipRequested;
        public event Action<ViewMode> ModeChanged;
        /// <summary>구간 이름을 눌렀을 때 (전체 제작 중).</summary>
        public event Action<string> ZoneRequested;
        /// <summary>진행 막대 칸을 눌렀을 때 (공정 번호, 작동 과정 보기에선 단계 번호).</summary>
        public event Action<int> JumpRequested;

        public ProductionHud()
        {
            Root = UiKit.Box("prod-hud");
            Root.style.display = DisplayStyle.None;

            var top = UiKit.Box("prod-top");
            counter = UiKit.Label("", "prod-counter");
            title = UiKit.Label("", "prod-title");
            top.Add(counter);
            top.Add(title);
            top.Add(UiKit.Box("spacer"));
            modeHost = UiKit.Box("group");
            modeHost.Add(ModeSegment(ModeChangedInvoke));
            top.Add(modeHost);
            Root.Add(top);

            var body = UiKit.Box("prod-body");
            cross = new CrossSectionView();
            body.Add(cross);
            var right = UiKit.Box("prod-right");
            caption = UiKit.Label("", "prod-caption");
            warn = UiKit.Label("", "prod-warn");
            values = UiKit.Box("prod-values");
            right.Add(caption);
            actions = UiKit.Box("prod-actions");
            right.Add(actions);
            right.Add(warn);
            right.Add(values);
            body.Add(right);
            Root.Add(body);

            note = UiKit.Label("화면 속 움직임·두께는 이해를 돕기 위해 과장한 그림이에요. 실제 계산값은 값 카드에 있어요.", "prod-note");
            Root.Add(note);

            var bar = UiKit.Box("prod-bar");
            fill = UiKit.Box("prod-fill");
            bar.Add(fill);
            Root.Add(bar);
            zones = UiKit.Box("prod-zones");
            foreach (var z in ProcessCatalog.Zones)
            {
                string id = z.Id;
                var b = UiKit.Button(z.Name, () => ZoneRequested?.Invoke(id), "prod-zone");
                b.name = "zone-" + id;
                zones.Add(b);
            }
            Root.Add(zones);
            ticks = UiKit.Box("prod-ticks");
            Root.Add(ticks);

            var controls = UiKit.Box("prod-controls");
            pauseBtn = UiKit.Button("일시정지", () => PauseToggled?.Invoke(), "btn");
            controls.Add(pauseBtn);
            controls.Add(UiKit.Label("속도", "prod-time"));
            foreach (var s in ProductionDirector.Speeds)
            {
                float sp = s;
                var b = UiKit.Button($"{s:0.##}×", () => SpeedChanged?.Invoke(sp), "btn", "speed-btn");
                speedBtns[s] = b;
                controls.Add(b);
            }
            timeLeft = UiKit.Label("", "prod-time");
            controls.Add(timeLeft);
            controls.Add(UiKit.Box("spacer"));
            skipBtn = UiKit.Button("건너뛰고 완성품 보기 »", () => SkipRequested?.Invoke(), "btn", "btn-primary");
            controls.Add(skipBtn);
            Root.Add(controls);
        }

        /// <summary>장면 값 카드: 그 공정 결과의 대표값 그대로 (IT-17).</summary>
        /// <param name="key">화면 공정 이름표. 대표값은 공정마다, 라벨은 엔진 결과 이름에서.</param>
        public static List<(string label, string value, string confidence)> CardsFor(BatteryFactory.Sim.StepResult sr, string key)
        {
            var list = new List<(string, string, string)>();
            if (sr == null)
            {
                list.Add(("값", "[제작] 후에 나와요", "trend"));
                return list;
            }
            foreach (var output in DetailCatalog.KeyOutputs(key))
                if (sr.Outputs.TryGetValue(output, out var m))
                    list.Add((UiText.OutputLabel(sr.StepId, output), UiText.Value(m, output), m.Confidence));
            return list;
        }

        void ModeChangedInvoke(string id) => ModeChanged?.Invoke(ParseMode(id));

        public static ViewMode ParseMode(string id) =>
            id == "overview" ? ViewMode.Overview : id == "detail" ? ViewMode.Detail : ViewMode.Follow;

        public static string ModeId(ViewMode m) =>
            m == ViewMode.Overview ? "overview" : m == ViewMode.Detail ? "detail" : "follow";

        public static VisualElement ModeSegment(Action<string> onSelect) =>
            UiKit.Segmented(new List<(string, string, bool)>
            {
                ("overview", "전체 흐름", true), ("follow", "공정 따라가기", true), ("detail", "공정 상세", true),
            }, ModeId(GameSession.ViewMode), onSelect);

        /// <param name="watch">작동 과정 보기(반복 재생)면 true: 건너뛰기 대신 닫기.</param>
        /// <param name="zoneOnly">한 구간만 재생 중이면 true: 구간 줄을 감춘다.</param>
        public void Show(bool watch, bool zoneOnly)
        {
            Root.style.display = DisplayStyle.Flex;
            skipBtn.text = watch ? "닫기" : zoneOnly ? "구간 재생 끝내기" : "건너뛰고 완성품 보기 »";
            modeHost.style.display = watch ? DisplayStyle.None : DisplayStyle.Flex;
            actions.style.display = watch ? DisplayStyle.None : DisplayStyle.Flex;   // 작동 과정 보기는 아래 칸이 동작이다
            zones.style.display = watch || zoneOnly ? DisplayStyle.None : DisplayStyle.Flex;
            UiKit.SelectSegment(modeHost, ModeId(GameSession.ViewMode));
        }

        public void Hide() => Root.style.display = DisplayStyle.None;

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        /// <summary>진행 막대 칸: 지금 구간의 공정들 (작동 과정 보기에선 세부 단계들). index = 눌렀을 때 넘겨줄 번호.</summary>
        public void SetTicks(IList<(string name, int index)> items, string zoneId)
        {
            foreach (var z in zones.Children()) z.EnableInClassList("now", z.name == "zone-" + zoneId);
            var key = string.Join("|", items);
            if (key == tickKey) return;
            tickKey = key;
            ticks.Clear();
            tickIndex.Clear();
            foreach (var (name, i) in items)
            {
                int index = i;
                tickIndex.Add(i);
                ticks.Add(UiKit.Button(name.Replace(" (", "\n("), () => JumpRequested?.Invoke(index), "prod-tick"));
            }
        }

        readonly List<Label> actionLabels = new List<Label>();
        string actionKey;
        /// <summary>동작 이름 줄에서 지금 켜진 이름.</summary>
        public string ActionNow { get; private set; }

        /// <summary>동작 이름 줄 (세 보기 공통). "챔버 닫기 › 공기 빼기 › …"</summary>
        public void SetActions(IList<string> names)
        {
            string key = string.Join("|", names);
            if (key == actionKey) return;
            actionKey = key;
            actions.Clear();
            actionLabels.Clear();
            for (int i = 0; i < names.Count; i++)
            {
                if (i > 0) actions.Add(UiKit.Label("›", "prod-action-gap"));
                var l = UiKit.Label(names[i], "prod-action");
                actions.Add(l);
                actionLabels.Add(l);
            }
        }

        public void LightAction(int now)
        {
            ActionNow = now >= 0 && now < actionLabels.Count ? actionLabels[now].text : null;
            for (int i = 0; i < actionLabels.Count; i++)
            {
                actionLabels[i].EnableInClassList("done", i < now);
                actionLabels[i].EnableInClassList("now", i == now);
            }
        }

        /// <summary>장면이 바뀔 때.</summary>
        public void SetScene(string counterText, string titleText, string captionText,
            IList<(string label, string value, string confidence)> cards, bool showCross)
        {
            counter.text = counterText;
            title.text = titleText;
            caption.text = captionText;
            values.Clear();
            foreach (var (label, value, conf) in cards)
            {
                var card = UiKit.Box("prod-card");
                card.Add(UiKit.Label(label, "prod-card-label"));
                var row = UiKit.Box("row");
                row.Add(UiKit.Label(value, "prod-card-value"));
                row.Add(UiKit.Badge(conf));
                card.Add(row);
                values.Add(card);
            }
            cross.style.display = showCross ? DisplayStyle.Flex : DisplayStyle.None;
            note.style.display = showCross ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>매 프레임: 진행 막대·남은 시간·단면 그림.</summary>
        public void Tick(float progress, float remaining, bool paused, float speed, int currentStep,
            string crossKind, VisualParams p, float segT, string stageTag, string warning)
        {
            fill.style.width = Length.Percent(progress * 100f);
            timeLeft.text = remaining > 0 ? $"남은 시간 {Mathf.CeilToInt(remaining)}초" : "";
            pauseBtn.text = paused ? "▶ 계속" : "일시정지";
            foreach (var kv in speedBtns) kv.Value.EnableInClassList("selected", Mathf.Approximately(kv.Key, speed));
            int i = 0;
            foreach (var t in ticks.Children())
            {
                t.EnableInClassList("done", tickIndex[i] < currentStep);
                t.EnableInClassList("now", tickIndex[i] == currentStep);
                i++;
            }
            warn.text = warning ?? "";
            warn.style.display = string.IsNullOrEmpty(warning) ? DisplayStyle.None : DisplayStyle.Flex;
            if (cross.style.display == DisplayStyle.Flex)
            {
                cross.Set(crossKind, p, segT, stageTag);
                if (cross.SeiActive) caption.text = cross.SeiCaption;
            }
        }
    }
}
