// 조건 패널: 선택한 공정의 입력을 슬라이더 + 단위 + 추천 범위로 보여준다.
// 값을 바꾸면 Preview로 영향 지표를 ↑↓→ 와 한 줄 이유로 표시한다 (docs/design/04_detail.md 시퀀스).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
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
        public abstract void Refresh();
    }

    public sealed class ConditionPanel : SidePanel
    {
        /// <summary>지금 보는 화면 공정 (공정표의 한 줄).</summary>
        public ProcessStep Process { get; private set; }
        /// <summary>그 공정을 계산하는 엔진 공정 id.</summary>
        public string StepId => Process?.EngineId;

        /// <summary>전 → 후 그림.</summary>
        public readonly BeforeAfterCard Change = new BeforeAfterCard();

        /// <summary>[이전] [다음]으로 다른 공정을 고를 때 (공정 이름표).</summary>
        public event Action<string> ProcessRequested;

        /// <summary>미리보기 결과가 바뀔 때 (공정 id, 영향 목록). 라인 위 설비 옆 표시용.</summary>
        public event Action<string, List<PreviewEffect>> PreviewUpdated;

        /// <summary>[작동 과정 보기]를 눌렀을 때 (공정 이름표).</summary>
        public event Action<string> WatchRequested;

        /// <summary>[SEI 생기는 모습 보기]를 눌렀을 때 (포메이션 카드, 11_sei_animation).</summary>
        public event Action SeiRequested;

        /// <summary>"제작 때 자세히 보기" 체크가 바뀌었을 때.</summary>
        public event Action DetailStepsChanged;

        readonly VisualElement header, watch, material, presets, inputs, effects;
        readonly Dictionary<string, VisualElement> inputRows = new Dictionary<string, VisualElement>();
        SimulateRequest previewBase;
        string previewInput;
        IVisualElementScheduledItem pending;

        public ConditionPanel() : base("condition-panel")
        {
            header = UiKit.Box("cond-header");
            watch = UiKit.Box("watch");
            material = UiKit.Box("material");
            presets = UiKit.Box("presets");
            inputs = UiKit.Box("inputs");
            effects = UiKit.Box("effects");
            Root.Add(header);
            Root.Add(Change.Root);
            Root.Add(watch);
            Root.Add(material);
            Root.Add(presets);
            Root.Add(inputs);
            Root.Add(effects);
        }

        public void ShowProcess(ProcessStep process)
        {
            if (Process?.Key != process?.Key)
            {
                previewBase = null;
                previewInput = null;
                effects.Clear();
            }
            Process = process;
            Refresh();
        }

        public override void Refresh()
        {
            header.Clear();
            watch.Clear();
            material.Clear();
            presets.Clear();
            inputs.Clear();
            inputRows.Clear();
            var steps = GameSession.GetStepsSync();
            if (Process?.Key == "cathode.mixing" && steps != null) BuildMaterial();
            if (GameSession.Level == Levels.Beginner) BuildPresets();

            var step = steps?.Steps.FirstOrDefault(s => s.Id == StepId);
            if (step == null)
            {
                Change.Refresh(null);
                header.Add(UiKit.Label("공정을 고르세요", "panel-title"));
                header.Add(UiKit.Label("왼쪽 라인에서 설비를 누르면 그 공정의 설명과 조건이 여기에 나와요.", "muted"));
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
                    DetailStepsChanged?.Invoke();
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

            var mine = InputsOf(Process, step);
            if (mine.Count == 0) inputs.Add(UiKit.Label(NoInputText(Process), "muted"));
            foreach (var spec in mine) inputs.Add(BuildInput(step.Id, spec));
            if (effects.childCount == 0)
                effects.Add(UiKit.Label("조건을 바꾸면 어떤 결과가 오르내리는지 여기에 미리 보여줘요.", "muted"));
        }

        /// <summary>이 공정에서 정하는 조건만 (엔진 공정 하나가 여러 화면 공정에 나뉜다, IT-29).</summary>
        public static List<InputSpec> InputsOf(ProcessStep p, StepInfo step) =>
            step.Inputs.Where(i => p.Def.Inputs.Contains(i.Name)).ToList();

        static string NoInputText(ProcessStep p)
        {
            if (p.Def.Inputs.Count > 0) return $"{UiText.LevelName(GameSession.Level)}에서는 이 공정의 조건이 자동(기본값)으로 정해져요.";
            if (p.Def.Id == "vacuum_seal") return "실링 온도와 시간은 11번 삽입·1차 실링에서 정한 값을 같이 써요.";
            switch (p.Def.Id)
            {
                case "cyl_bottom":
                    return $"용접 세기는 {NoOf("cyl_tab")}에서 정한 값을 같이 써요.";
                case "cyl_terminal":
                    return $"용접 세기는 {NoOf("cyl_disc")}에서 정한 값을 같이 써요.";
                case "cyl_move":
                    return "감은 상태를 확인하고 옮기는 공정이라 따로 정할 조건이 없어요.";
                case "cyl_insert":
                    return $"캔 크기는 {NoOf("cyl_wind")}에서 고른 규격을 따라가요.";
            }
            if (p.EngineId == "grading") return "조건을 정하는 공정이 아니라 결과를 확인하는 공정이에요.";
            return "이 공정에는 따로 정할 조건이 없어요.";
        }

        /// <summary>"5번 탭 부착"처럼 번호와 이름.</summary>
        static string NoOf(string key) => ProcessCatalog.Find(key) is { } p ? $"{p.No}번 {p.Name}" : key;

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

        /// <summary>양극재 고르기 (R-44). 양극 믹싱 맨 위, 모든 난이도.</summary>
        void BuildMaterial()
        {
            material.Add(UiKit.Section("양극재"));
            var items = Consts.Cathodes.Select(kv => (kv.Key, kv.Value.Label, true)).ToList();
            material.Add(UiKit.Segmented(items, GameSession.Cathode, OnMaterial));
            material.Add(UiKit.Label(Consts.Cathode(GameSession.Cathode).Summary, "muted"));
        }

        /// <summary>양극재 변경: 바뀐 조건과 결과 ↑↓, 한 줄 이유를 보여준다 (R-46).</summary>
        async void OnMaterial(string cathode)
        {
            if (cathode == GameSession.Cathode) return;
            var before = GameSession.Clone(GameSession.Request);
            pending?.Pause();
            previewBase = null;
            previewInput = null;
            GameSession.SetCathodeMaterial(cathode); // Changed 이벤트로 패널이 새로 그려진다
            Refresh();
            PreviewUpdated?.Invoke(null, new List<PreviewEffect>());
            CompareResponse cmp;
            try { cmp = await GameSession.Backend.Compare(before, GameSession.Clone(GameSession.Request)); }
            catch (SimError e)
            {
                effects.Clear();
                effects.Add(UiKit.Label("양극재 비교 오류: " + e.Message, "error"));
                return;
            }
            effects.Clear();
            effects.Add(UiKit.Section($"양극재 {UiText.CathodeName(before.CathodeMaterial)} → {UiText.CathodeName(cathode)}"));
            foreach (var t in Consts.Cathode(cathode).SwitchTrends)
            {
                var d = cmp.Diff.FirstOrDefault(x => x.Metric == t.Metric);
                if (d == null) continue;
                var row = UiKit.Box("effect-row");
                row.Add(UiKit.Arrow(d.Direction));
                var text = UiKit.Box("effect-text");
                var title = UiKit.Box("effect-title");
                title.Add(UiKit.Label(d.Label, "effect-label"));
                title.Add(UiKit.Label(GameSession.Level == Levels.Beginner && d.DeltaPct.HasValue
                    ? UiText.Signed(d.DeltaPct.Value, "%")
                    : $"{UiText.NumOf(d.Metric, d.A)} → {UiText.NumOf(d.Metric, d.B)} {UiText.UnitOf(d.Metric, d.Unit)}", "effect-values"));
                title.Add(UiKit.Badge(d.Confidence));
                text.Add(title);
                text.Add(UiKit.Label(t.Reason, "effect-reason"));
                row.Add(text);
                effects.Add(row);
            }
            var adjusted = cmp.ChangedInputs.Where(c => c.Step != "cell").ToList();
            if (adjusted.Count > 0)
            {
                effects.Add(UiKit.Label("재료에 맞춰 함께 바뀐 조건 (나머지는 그대로예요)", "muted"));
                foreach (var c in adjusted) effects.Add(UiKit.Label("· " + UiText.ChangedInput(c), "muted"));
            }
            effects.Add(UiKit.Label("[제작]을 누르면 이 재료로 셀을 만들어요.", "muted"));
        }

        void BuildPresets()
        {
            var resp = GameSession.Backend.GetPresets(GameSession.CellType);
            if (!resp.IsCompleted || resp.Result == null) return;
            presets.Add(UiKit.Section("추천 조건 세트"));
            var row = UiKit.Box("preset-row");
            Preset current = null;
            foreach (var p in resp.Result.Presets)
            {
                var b = UiKit.Button(p.Name, () => OnPreset(p), "preset-btn");
                b.tooltip = p.Description;
                b.EnableInClassList("selected", p.Id == GameSession.PresetId);
                if (p.Id == GameSession.PresetId) current = p;
                row.Add(b);
            }
            presets.Add(row);
            presets.Add(UiKit.Label(current != null
                ? $"지금: {current.Name} — {current.Description}"
                : "세트를 누르면 여러 공정 조건이 한 번에 바뀌고, 결과가 어떻게 달라지는지 아래에 보여줘요.", "muted"));
        }

        /// <summary>추천 세트 적용: 이전 조건과 비교해 바뀐 결과를 ↑↓로 보여준다.</summary>
        async void OnPreset(Preset p)
        {
            var before = GameSession.Clone(GameSession.Request);
            GameSession.ApplyPreset(p);
            previewBase = null;
            Refresh();
            PreviewUpdated?.Invoke(null, new List<PreviewEffect>());
            effects.Clear();
            effects.Add(UiKit.Label("계산 중…", "muted"));
            CompareResponse cmp;
            try { cmp = await GameSession.Backend.Compare(before, GameSession.Clone(GameSession.Request)); }
            catch (SimError e)
            {
                effects.Clear();
                effects.Add(UiKit.Label("세트 비교 오류: " + e.Message, "error"));
                return;
            }
            effects.Clear();
            effects.Add(UiKit.Section($"{p.Name} 적용 · 바뀐 조건 {cmp.ChangedInputs.Count}개"));
            var rows = cmp.Diff.Where(d => d.Direction != "flat" && !d.Metric.StartsWith("design."))
                // 성능 지표를 먼저 (리스크는 기준값이 작아 %가 과장되므로 뒤로, 변화량 순)
                .OrderBy(d => d.Metric.StartsWith("risk.") ? 1 : 0)
                .ThenByDescending(d => d.Metric.StartsWith("risk.") ? Math.Abs(d.Delta) : Math.Abs(d.DeltaPct ?? 0)).Take(GameSession.Level == Levels.Beginner ? 6 : 12).ToList();
            if (rows.Count == 0) effects.Add(UiKit.Label("이미 같은 조건이라 결과가 그대로예요.", "muted"));
            foreach (var d in rows)
            {
                var row = UiKit.Box("effect-row");
                row.Add(UiKit.Arrow(d.Direction));
                var text = UiKit.Box("effect-text");
                var title = UiKit.Box("effect-title");
                title.Add(UiKit.Label(d.Label, "effect-label"));
                title.Add(UiKit.Label(d.DeltaPct.HasValue ? UiText.Signed(d.DeltaPct.Value, "%") : UiText.Signed(d.Delta), "effect-values"));
                title.Add(UiKit.Badge(d.Confidence));
                text.Add(title);
                row.Add(text);
                effects.Add(row);
            }
            effects.Add(UiKit.Label("[제작]을 누르면 이 조건으로 셀을 만들어요.", "muted"));
        }

        VisualElement BuildInput(string stepId, InputSpec spec)
        {
            var row = UiKit.Box("input-row");
            inputRows[spec.Name] = row;
            var top = UiKit.Box("input-top");
            top.Add(UiKit.Label(spec.Label, "input-label"));
            var valueLabel = UiKit.Label("", "input-value");
            top.Add(valueLabel);
            row.Add(top);
            if (!string.IsNullOrEmpty(spec.Description) && GameSession.Level != Levels.Beginner)
                row.Add(UiKit.Label(spec.Description, "input-desc"));

            object current = GameSession.ValueOf(stepId, spec);

            if (spec.Kind == "choice" && spec.Choices != null)
            {
                var items = spec.Choices.Select(c => (c, ChoiceName(c), true)).ToList();
                row.Add(UiKit.Segmented(items, Convert.ToString(current, CultureInfo.InvariantCulture),
                    v => OnValue(stepId, spec, v)));
                valueLabel.text = ChoiceName(Convert.ToString(current, CultureInfo.InvariantCulture));
                return row;
            }

            double min = spec.Min ?? 0, max = spec.Max ?? 1;
            double val = current == null ? (spec.RecMin ?? min) : Convert.ToDouble(current, CultureInfo.InvariantCulture);
            void ShowValue(double v)
            {
                valueLabel.text = $"{Fmt(v, spec)} {spec.Unit}";
                bool outOfRec = (spec.RecMin.HasValue && v < spec.RecMin.Value - 1e-9) || (spec.RecMax.HasValue && v > spec.RecMax.Value + 1e-9);
                row.EnableInClassList("out-of-rec", outOfRec);
            }

            if (spec.Kind == "int")
            {
                var s = new SliderInt((int)min, (int)max) { value = (int)Math.Round(val) };
                s.AddToClassList("slider");
                s.RegisterValueChangedCallback(e => { ShowValue(e.newValue); OnValue(stepId, spec, (double)e.newValue); });
                row.Add(s);
            }
            else
            {
                var s = new Slider((float)min, (float)max) { value = (float)val };
                s.AddToClassList("slider");
                s.RegisterValueChangedCallback(e =>
                {
                    double v = Snap(e.newValue, spec);
                    ShowValue(v);
                    OnValue(stepId, spec, v);
                });
                row.Add(s);
            }
            row.Add(RecBand(spec, min, max));
            ShowValue(val);
            return row;
        }

        /// <summary>슬라이더 아래 추천 범위 띠 + 숫자.</summary>
        static VisualElement RecBand(InputSpec spec, double min, double max)
        {
            var wrap = UiKit.Box("rec");
            var track = UiKit.Box("rec-track");
            if (spec.RecMin.HasValue && spec.RecMax.HasValue && max > min)
            {
                var band = UiKit.Box("rec-band");
                band.style.left = Length.Percent((float)((spec.RecMin.Value - min) / (max - min) * 100));
                band.style.width = Length.Percent((float)((spec.RecMax.Value - spec.RecMin.Value) / (max - min) * 100));
                track.Add(band);
            }
            wrap.Add(track);
            var text = spec.RecMin.HasValue
                ? $"추천 {Fmt(spec.RecMin.Value, spec)}~{Fmt(spec.RecMax ?? max, spec)} {spec.Unit}   (가능 {Fmt(min, spec)}~{Fmt(max, spec)})"
                : $"가능 {Fmt(min, spec)}~{Fmt(max, spec)} {spec.Unit}";
            wrap.Add(UiKit.Label(text, "rec-text"));
            return wrap;
        }

        static double Snap(double v, InputSpec spec)
        {
            double range = (spec.Max ?? 1) - (spec.Min ?? 0);
            double step = range >= 500 ? 10 : range >= 50 ? 1 : range >= 5 ? 0.1 : range >= 0.5 ? 0.01 : 0.001;
            return Math.Round(v / step) * step;
        }

        static string Fmt(double v, InputSpec spec)
        {
            double range = (spec.Max ?? 1) - (spec.Min ?? 0);
            string f = spec.Kind == "int" || range >= 50 ? "F0" : range >= 5 ? "F1" : range >= 0.5 ? "F2" : "F3";
            return v.ToString(f, CultureInfo.InvariantCulture);
        }

        static string ChoiceName(string c) => UiText.ChoiceName(c);

        void OnValue(string stepId, InputSpec spec, object value)
        {
            // 같은 입력을 계속 끄는 동안은 처음 값 기준으로 비교
            if (previewBase == null || previewInput != spec.Name) previewBase = GameSession.Clone(GameSession.Request);
            previewInput = spec.Name;
            GameSession.SetValue(stepId, spec.Name, value);

            pending?.Pause();
            var baseReq = previewBase;
            pending = Root.schedule.Execute(() => RunPreview(baseReq, stepId, spec, value)).StartingIn(120);
        }

        async void RunPreview(SimulateRequest baseReq, string stepId, InputSpec spec, object value)
        {
            PreviewResponse resp;
            try
            {
                resp = await GameSession.Backend.Preview(new PreviewRequest
                {
                    Base = baseReq, Change = new PreviewChange { Step = stepId, Input = spec.Name, Value = value },
                });
            }
            catch (SimError e)
            {
                effects.Clear();
                effects.Add(UiKit.Label("미리보기 오류: " + e.Message, "error"));
                return;
            }
            ShowEffects(spec, baseReq, value, resp);
            PreviewUpdated?.Invoke(stepId, resp.Effects);
        }

        void ShowEffects(InputSpec spec, SimulateRequest baseReq, object value, PreviewResponse resp)
        {
            effects.Clear();
            object before = null;
            if (baseReq.Conditions.TryGetValue(StepId, out var d) && d != null) d.TryGetValue(spec.Name, out before);
            before = before ?? spec.DefaultValue();
            effects.Add(UiKit.Section($"미리보기 · {spec.Label} {FmtObj(before, spec)} → {FmtObj(value, spec)}"));
            int max = GameSession.Level == Levels.Beginner ? 5 : 12;
            if (resp.Effects.Count == 0) effects.Add(UiKit.Label("눈에 띄는 변화가 없어요.", "muted"));
            foreach (var e in resp.Effects.Take(max))
            {
                var row = UiKit.Box("effect-row");
                row.Add(UiKit.Arrow(e.Direction));
                var text = UiKit.Box("effect-text");
                var title = UiKit.Box("effect-title");
                title.Add(UiKit.Label(e.Label, "effect-label"));
                if (GameSession.Level != Levels.Beginner)
                    title.Add(UiKit.Label($"{UiText.NumOf(e.Metric, e.Base)} → {UiText.NumOf(e.Metric, e.Value)} {UiText.UnitOf(e.Metric, "")}".Trim(), "effect-values"));
                title.Add(UiKit.Badge(e.Confidence));
                text.Add(title);
                text.Add(UiKit.Label(e.Reason, "effect-reason"));
                row.Add(text);
                var bar = UiKit.Box("mag-bar");
                bar.style.width = Length.Percent((float)(e.Magnitude * 100));
                var barWrap = UiKit.Box("mag-wrap");
                barWrap.Add(bar);
                row.Add(barWrap);
                effects.Add(row);
            }
            effects.Add(UiKit.Label($"미리보기 계산 {resp.ElapsedMs:F0} ms · 내장 엔진", "muted"));
        }

        static string FmtObj(object v, InputSpec spec)
        {
            if (v == null) return "-";
            if (spec.Kind == "choice") return ChoiceName(Convert.ToString(v, CultureInfo.InvariantCulture));
            return Fmt(Convert.ToDouble(v, CultureInfo.InvariantCulture), spec);
        }
    }
}
