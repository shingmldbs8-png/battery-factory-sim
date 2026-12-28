// 공정 패널: 고른 공정의 설명, 전 → 후 그림, 작동 과정 보기 (docs/design/21_cell_spec.md R-160).
// 장비 조건은 여기서 바꾸지 않는다. 셀은 SpecPanel(셀 설계 탭)에서 전압과 에너지로 정한다.
using System;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    /// <summary>사이드 패널(탭 하나)의 공통 틀. 패널끼리는 서로 모르고 GameSession만 본다.</summary>
    public abstract class SidePanel
    {
        public readonly VisualElement Root;
        protected SidePanel(string cls)
        {
            Root = new VisualElement();
            Root.AddToClassList("side-panel");
            Root.AddToClassList(cls);
        }
        /// <summary>스크롤해도 늘 보이는 위쪽 줄 (없으면 null).</summary>
        public virtual VisualElement Pinned => null;
        public abstract void Refresh();
    }

    public sealed class StepPanel : SidePanel
    {
        /// <summary>지금 보는 화면 공정 (공정표의 한 줄).</summary>
        public ProcessStep Process { get; private set; }

        /// <summary>전 → 후 그림.</summary>
        public readonly BeforeAfterCard Change = new BeforeAfterCard();

        /// <summary>[이전] [다음]으로 다른 공정을 고를 때 (공정 이름표).</summary>
        public event Action<string> ProcessRequested;

        /// <summary>[작동 과정 보기]를 눌렀을 때 (공정 이름표).</summary>
        public event Action<string> WatchRequested;

        /// <summary>[SEI 생기는 모습 보기]를 눌렀을 때 (포메이션 카드, 11_sei_animation).</summary>
        public event Action SeiRequested;

        readonly VisualElement header, watch;

        public StepPanel() : base("step-panel")
        {
            header = UiKit.Box("cond-header");
            watch = UiKit.Box("watch");
            Root.Add(header);
            Root.Add(Change.Root);
            Root.Add(watch);
        }

        public void ShowProcess(ProcessStep process)
        {
            Process = process;
            Refresh();
        }

        public override void Refresh()
        {
            header.Clear();
            watch.Clear();
            if (Process == null)
            {
                Change.Refresh(null);
                header.Add(UiKit.Label("공정을 고르세요", "panel-title"));
                header.Add(UiKit.Label("왼쪽 라인에서 설비를 누르면 그 공정의 설명이 여기에 나와요.", "muted"));
                return;
            }
            BuildCard();
            Change.Refresh(Process);
            // 작동 과정 보기 + 제작 때 자세히 보기 (07_production_view 7.6)
            if (DetailCatalog.For(Process.Key).Length > 0)
            {
                var row = UiKit.Box("row", "watch-row");
                var id = Process.Key;
                row.Add(UiKit.Button("▶ 작동 과정 보기", () => WatchRequested?.Invoke(id), "btn-watch"));
                var toggle = new Toggle("제작 때 이 공정 자세히 보기") { value = !GameSession.BriefSteps.Contains(id) };
                toggle.AddToClassList("detail-toggle");
                toggle.RegisterValueChangedCallback(e =>
                {
                    if (e.newValue) GameSession.BriefSteps.Remove(id); else GameSession.BriefSteps.Add(id);
                });
                row.Add(toggle);
                watch.Add(row);
                if (Process.Def.Id == "formation")
                {
                    var sei = UiKit.Button("▶ SEI(보호막) 생기는 모습 보기", () => SeiRequested?.Invoke(), "btn-watch", "btn-sei");
                    sei.name = "btn-sei";
                    watch.Add(sei);
                }
            }
            watch.Add(UiKit.Label("장비 설정은 앱이 알아서 맞춰요. 셀을 바꾸려면 [셀 설계] 탭에서 전압과 에너지를 정하세요.", "muted"));
        }

        /// <summary>공정 카드: 구간 · 번호 · 이름 · 설명 네 줄 (R-51).</summary>
        void BuildCard()
        {
            var all = ProcessCatalog.Steps();
            int at = all.FindIndex(x => x.Key == Process.Key);
            var zone = ProcessCatalog.Zone(Process.Def.Zone);
            var inZone = ProcessCatalog.OfZone(zone.Id).Select(x => x.No).Distinct().ToList();
            var nav = UiKit.Box("card-nav");
            nav.Add(UiKit.Label($"{zone.Name} {inZone.IndexOf(Process.No) + 1} / {inZone.Count}", "card-zone", "card-zone-" + zone.Id));
            nav.Add(UiKit.Box("spacer"));
            var prev = UiKit.Button("‹ 이전", () => ProcessRequested?.Invoke(all[at - 1].Key), "btn", "btn-nav");
            prev.SetEnabled(at > 0);
            var next = UiKit.Button("다음 ›", () => ProcessRequested?.Invoke(all[at + 1].Key), "btn", "btn-nav");
            next.SetEnabled(at >= 0 && at < all.Count - 1);
            nav.Add(prev);
            nav.Add(next);
            header.Add(nav);
            header.Add(UiKit.Label($"{Process.No}. {Process.Name}", "panel-title"));
            foreach (var (title, text) in ProcessCatalog.Lines(Process.Def, GameSession.Level))
            {
                var row = UiKit.Box("card-line");
                row.Add(UiKit.Label(title, "card-line-title"));
                row.Add(UiKit.Label(text, "card-line-text"));
                header.Add(row);
            }
        }
    }
}
