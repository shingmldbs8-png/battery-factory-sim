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
        readonly VisualElement values, fill, ticks, modeHost;
        readonly CrossSectionView cross;
        readonly Button pauseBtn, skipBtn;
        readonly Dictionary<float, Button> speedBtns = new Dictionary<float, Button>();
        int tickCount = -1;

        public event Action PauseToggled;
        public event Action<float> SpeedChanged;
        public event Action SkipRequested;
        public event Action<ViewMode> ModeChanged;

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
            right.Add(warn);
            right.Add(values);
            body.Add(right);
            Root.Add(body);

            note = UiKit.Label("화면 속 움직임·두께는 이해를 돕기 위해 과장한 그림이에요. 실제 계산값은 값 카드에 있어요.", "prod-note");
            Root.Add(note);

            var bar = UiKit.Box("prod-bar");
            fill = UiKit.Box("prod-fill");
            ticks = UiKit.Box("prod-ticks");
            ticks.pickingMode = PickingMode.Ignore;
            bar.Add(fill);
            bar.Add(ticks);
            Root.Add(bar);

            var controls = UiKit.Box("prod-controls");
            pauseBtn = UiKit.Button("일시정지", () => PauseToggled?.Invoke(), "btn");
            controls.Add(pauseBtn);
            foreach (var s in new[] { 1f, 2f, 4f })
            {
                float sp = s;
                var b = UiKit.Button($"{s:0}×", () => SpeedChanged?.Invoke(sp), "btn", "speed-btn");
                speedBtns[s] = b;
                controls.Add(b);
            }
            timeLeft = UiKit.Label("", "prod-time");
            controls.Add(timeLeft);
            controls.Add(UiKit.Box("spacer"));
            skipBtn = UiKit.Button("건너뛰고 결과 보기 »", () => SkipRequested?.Invoke(), "btn", "btn-primary");
            controls.Add(skipBtn);
            Root.Add(controls);
        }

        /// <summary>장면 값 카드: 그 공정 결과의 대표값 그대로 (IT-17).</summary>
        public static List<(string label, string value, string confidence)> CardsFor(BatteryFactory.Sim.StepResult sr, string stepId)
        {
            var list = new List<(string, string, string)>();
            if (sr == null)
            {
                list.Add(("값", "[제작] 후에 나와요", "trend"));
                return list;
            }
            foreach (var key in DetailCatalog.KeyOutputs(stepId))
                if (sr.Outputs.TryGetValue(key, out var m))
                    list.Add((BatteryFactory.Sim.SimLabels.Metric(stepId + "." + key), $"{UiText.Num(m.Value)} {m.Unit}".Trim(), m.Confidence));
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
        public void Show(bool watch, int stepCount)
        {
            Root.style.display = DisplayStyle.Flex;
            skipBtn.text = watch ? "닫기" : "건너뛰고 결과 보기 »";
            modeHost.style.display = watch ? DisplayStyle.None : DisplayStyle.Flex;
            UiKit.SelectSegment(modeHost, ModeId(GameSession.ViewMode));
            BuildTicks(stepCount);
        }

        public void Hide() => Root.style.display = DisplayStyle.None;

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        void BuildTicks(int n)
        {
            if (n == tickCount) return;
            tickCount = n;
            ticks.Clear();
            for (int i = 0; i < n; i++)
            {
                var t = UiKit.Box("prod-tick");
                t.pickingMode = PickingMode.Ignore;
                ticks.Add(t);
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
                t.EnableInClassList("done", i < currentStep);
                t.EnableInClassList("now", i == currentStep);
                i++;
            }
            warn.text = warning ?? "";
            warn.style.display = string.IsNullOrEmpty(warning) ? DisplayStyle.None : DisplayStyle.Flex;
            if (cross.style.display == DisplayStyle.Flex) cross.Set(crossKind, p, segT, stageTag);
        }
    }
}
