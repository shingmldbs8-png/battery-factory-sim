// 작업물 화면(지금 만들어지는 물건)과 완성품 보기 화면 (docs/design/08_cell_build_view.md R-37·R-42).
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    /// <summary>작업물 무대 그림 + 그 위에 얹는 이름표.</summary>
    public sealed class WorkpieceImage : VisualElement
    {
        readonly Image image = new Image { scaleMode = ScaleMode.StretchToFill };
        readonly List<Label> labels = new List<Label>();

        public WorkpieceImage()
        {
            AddToClassList("work-image");
            pickingMode = PickingMode.Ignore;
            image.pickingMode = PickingMode.Ignore;
            image.AddToClassList("work-image-fill");
            Add(image);
        }

        /// <summary>칸 크기에 맞춰 그림 크기를 바꾸고 이름표를 자리에 놓는다.</summary>
        public void Sync(WorkpieceView view)
        {
            float w = resolvedStyle.width, h = resolvedStyle.height;
            if (float.IsNaN(w) || w < 8 || h < 8) return;
            float scale = panel == null ? 1f : panel.scaledPixelsPerPoint;
            view.Resize(Mathf.RoundToInt(w * scale), Mathf.RoundToInt(h * scale));
            if (image.image != view.Target) image.image = view.Target;
            image.MarkDirtyRepaint();
            while (labels.Count < view.Labels.Count)
            {
                var l = UiKit.Label("", "work-label");
                l.pickingMode = PickingMode.Ignore;
                labels.Add(l);
                Add(l);
            }
            var taken = new List<Rect>();
            for (int i = 0; i < labels.Count; i++)
            {
                bool on = i < view.Labels.Count;
                labels[i].style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
                if (!on) continue;
                var (text, pos) = view.Labels[i];
                if (labels[i].text != text) labels[i].text = text;
                var p = view.LabelViewport(pos);
                float lw = labels[i].resolvedStyle.width, lh = labels[i].resolvedStyle.height;
                if (float.IsNaN(lw)) lw = 80;
                if (float.IsNaN(lh)) lh = 24;
                var r = new Rect(Mathf.Clamp(view.LabelsOnRight ? p.x * w : p.x * w - lw * 0.5f, 4, Mathf.Max(4, w - lw - 4)),
                    Mathf.Clamp((1f - p.y) * h - lh, 4, Mathf.Max(4, h - lh - 4)), lw, lh);
                // 겹치면 위로 밀어 올린다
                for (int guard = 0; guard < 6 && taken.Any(q => q.Overlaps(r)); guard++) r.y -= lh + 2f;
                taken.Add(r);
                labels[i].style.left = r.x;
                labels[i].style.top = r.y;
            }
        }
    }

    /// <summary>제작 연출 중 오른쪽에 크게 보이는 작업물 화면.</summary>
    public sealed class WorkpiecePanel
    {
        public readonly VisualElement Root;
        public readonly WorkpieceImage Image = new WorkpieceImage();
        readonly Label name, readout;

        /// <summary>라인 화면에서 차지하는 폭 비율 (공정 상세·따라가기 / 전체 흐름).</summary>
        public const float WideFraction = 0.5f, NarrowFraction = 0.4f;
        public float Fraction { get; private set; } = WideFraction;

        public WorkpiecePanel()
        {
            Root = UiKit.Box("work-panel");
            Root.style.display = DisplayStyle.None;
            var head = UiKit.Box("work-head");
            head.Add(UiKit.Label("지금 만드는 것", "work-tag"));
            name = UiKit.Label("", "work-name");
            head.Add(name);
            Root.Add(Image);
            Root.Add(head);
            readout = UiKit.Label("", "work-readout");
            readout.pickingMode = PickingMode.Ignore;
            Root.Add(readout);
        }

        public bool Visible => Root.style.display == DisplayStyle.Flex;

        public void Show(bool on, bool wide)
        {
            Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            Fraction = wide ? WideFraction : NarrowFraction;
            Root.style.width = Length.Percent(Fraction * 100f);
        }

        public void Tick(WorkpieceView view, string title, string number, float bottom)
        {
            Root.style.bottom = bottom;
            if (name.text != title) name.text = title;
            if (readout.text != number) readout.text = number;
            readout.style.display = string.IsNullOrEmpty(number) ? DisplayStyle.None : DisplayStyle.Flex;
            Image.Sync(view);
        }
    }

    /// <summary>완성품 보기: 드래그로 돌리기, 휠로 확대, 분해, 사양표.</summary>
    public sealed class FinishedCellPanel
    {
        public readonly VisualElement Root;
        readonly WorkpieceImage image = new WorkpieceImage();
        readonly VisualElement table;
        readonly Button explodeBtn, closeBtn, replayBtn;
        WorkpieceSpec spec = new WorkpieceSpec();
        float explode, yaw = -35f, pitch = 35f, zoom = 1f, idle;
        bool exploded;

        public event Action CloseRequested;
        public event Action ReplayRequested;

        public bool Open { get; private set; }
        public bool Exploded => exploded;
        public float Explode => explode;
        public float Yaw => yaw;

        readonly Label title, note;
        const string PouchNote = "양극 탭과 음극 탭이 서로 반대쪽 끝으로 나와요. 가로·세로·두께는 실제 비율이고, 표의 가로는 양옆 실링을 접기 전 값이에요. 분해하면 층을 줄여서 사이를 벌려 보여줘요.";
        const string TabNote = "위쪽 캡이 ＋, 캔이 －예요. 지름과 높이는 실제 비율이고, 홈과 말린 끝은 잘 보이게 그렸어요. 분해하면 젤리롤을 실제보다 적게 감은 모습으로 꺼내 보여줘요.";
        const string TablessNote = "바닥 가운데 단자가 ＋, 캡과 캔이 －예요. 지름과 높이는 실제 비율이고, 홈과 말린 끝은 잘 보이게 그렸어요. 분해하면 젤리롤을 실제보다 적게 감은 모습으로 꺼내 보여줘요.";

        public FinishedCellPanel()
        {
            Root = UiKit.Box("finished");
            // 빈 곳의 드래그·휠은 InputRouter로 넘어가야 하므로 버튼·사양표만 입력을 받는다
            Root.pickingMode = PickingMode.Ignore;
            Root.style.display = DisplayStyle.None;
            Root.Add(image);

            var card = UiKit.Box("finished-card");
            title = UiKit.Label("", "finished-title");
            card.Add(title);
            table = UiKit.Box("finished-table");
            card.Add(table);
            card.Add(note = UiKit.Label(PouchNote, "prod-note"));
            Root.Add(card);

            var bar = UiKit.Box("finished-bar");
            explodeBtn = UiKit.Button("분해해서 보기", () => SetExploded(!exploded), "btn");
            bar.Add(explodeBtn);
            replayBtn = UiKit.Button("제작 과정 다시 보기", () => ReplayRequested?.Invoke(), "btn");
            bar.Add(replayBtn);
            var tip = UiKit.Label(DeviceProfile.FinishedHint, "finished-hint");
            tip.pickingMode = PickingMode.Ignore;
            bar.Add(tip);
            bar.Add(UiKit.Box("spacer"));
            closeBtn = UiKit.Button("결과 보기 »", () => CloseRequested?.Invoke(), "btn", "btn-primary");
            bar.Add(closeBtn);
            Root.Add(bar);
        }

        /// <summary>사양표에 넣을 값: 결과 화면과 같은 Metric 그대로 (IT-21).</summary>
        public static List<(string label, Metric m)> SpecRows(SimulateResponse r)
        {
            var list = new List<(string, Metric)>();
            if (r == null) return list;
            void Add(string label, Metric m) { if (m != null) list.Add((label, m)); }
            Metric Of(string step, string key)
            {
                var sr = r.Steps.FirstOrDefault(x => x.StepId == step);
                return sr != null && sr.Outputs.TryGetValue(key, out var m) ? m : null;
            }
            foreach (var key in new[] { "capacity_ah", "energy_wh", "wh_per_kg", "wh_per_l" })
                Add(SimLabels.Metric("perf." + key), r.Performance.Get(key));
            Add(SimLabels.Metric("pkg.cell_width_mm"), Of("pkg", "cell_width_mm"));
            Add(SimLabels.Metric("pkg.cell_length_mm"), Of("pkg", "cell_length_mm"));
            Add(SimLabels.Metric("pkg.cell_thickness_mm"), Of("pkg", "cell_thickness_mm"));
            foreach (var key in new[] { "cell_diameter_mm", "cell_height_mm" }) Add(SimLabels.Metric("can_assembly." + key), Of("can_assembly", key));
            foreach (var method in ProcessCatalog.CylinderMethods) Add(SimLabels.Metric(method + ".n_turns"), Of(method, "n_turns"));
            if (r.Design.TryGetValue("cell_mass_g", out var mass)) Add(SimLabels.Metric("design.cell_mass_g"), mass);
            return list;
        }

        public void Show(SimulateResponse r, WorkpieceSpec w, bool afterBuild)
        {
            Open = true;
            spec = w;
            SetExploded(false);
            explode = 0f;
            yaw = -35f;
            pitch = 35f;
            zoom = 1f;
            idle = 10f;
            closeBtn.text = afterBuild ? "결과 보기 »" : "닫기";
            note.text = !w.IsCylinder ? PouchNote : w.Tabless ? TablessNote : TabNote;
            string cathode = UiText.CathodeName(GameSession.LastResultRequest?.CathodeMaterial);
            title.text = w.IsCylinder ? $"완성된 {w.CanSize} · {cathode}" : $"완성된 셀 · {cathode} 양극";
            table.Clear();
            foreach (var (label, m) in SpecRows(r))
            {
                var row = UiKit.Box("finished-row");
                row.Add(UiKit.Label(label, "finished-label"));
                row.Add(UiKit.Label($"{UiText.Num(m.Value)} {m.Unit}".Trim(), "finished-value"));
                row.Add(UiKit.Badge(m.Confidence));
                table.Add(row);
            }
            Root.style.display = DisplayStyle.Flex;
        }

        public void Hide()
        {
            Open = false;
            Root.style.display = DisplayStyle.None;
        }

        public void SetExploded(bool on)
        {
            exploded = on;
            explodeBtn.text = on ? "다시 합치기" : "분해해서 보기";
        }

        public void Drag(Vector2 deltaPx)
        {
            yaw -= deltaPx.x * 0.35f;
            pitch = Mathf.Clamp(pitch - deltaPx.y * 0.3f, -75f, 85f);
            idle = 0f;
        }

        public void Zoom(float factor) => zoom = Mathf.Clamp(zoom * factor, 0.6f, 2.5f);

        public void Tick(WorkpieceView view, float dt)
        {
            if (!Open) return;
            idle += dt;
            if (idle > 2f) yaw += 14f * dt;   // 손을 떼면 천천히 돈다
            explode = Mathf.MoveTowards(explode, exploded ? 1f : 0f, dt * 0.8f);
            // 벌릴 때는 층이 보이도록 옆에서 본다
            float p = Mathf.Lerp(pitch, Mathf.Min(pitch, 18f), explode);
            view.ShowFinished(spec, CameraController.Ease(explode), yaw, p, zoom);
            image.Sync(view);
        }
    }
}
