// 공정 구분 화면 부품 (docs/design/10_process_map.md R-50·R-51·R-54):
// 구간 탭 + 공정 목록(ZoneBar), 전 → 후 카드(BeforeAfterCard).
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    /// <summary>라인 화면 왼쪽 위: [전체] [전극 4] [조립 9] [활성화 9] + 그 구간의 공정 목록.</summary>
    public sealed class ZoneBar
    {
        public const string AllId = "all";

        public readonly VisualElement Root;
        readonly VisualElement zones, chips;
        readonly Label note;
        readonly Button play;
        readonly List<(string key, Button button)> chipButtons = new List<(string, Button)>();

        /// <summary>지금 고른 구간 (null = 전체).</summary>
        public string Zone { get; private set; }

        public event Action<string> ZoneSelected;
        public event Action<string> ProcessSelected;
        public event Action<string> PlayRequested;

        public ZoneBar()
        {
            Root = UiKit.Box("zone-bar");
            var top = UiKit.Box("zone-top");
            zones = UiKit.Box("group");
            var items = new List<(string, string, bool)> { (AllId, "전체", true) };
            foreach (var z in ProcessCatalog.Zones) items.Add((z.Id, $"{z.Name} {ProcessCatalog.CountOf(z.Id)}", true));
            zones.Add(UiKit.Segmented(items, AllId, id => ZoneSelected?.Invoke(id == AllId ? null : id)));
            top.Add(zones);
            play = UiKit.Button("▶ 이 구간만 재생", () => PlayRequested?.Invoke(Zone), "btn", "btn-primary");
            top.Add(play);
            Root.Add(top);
            chips = UiKit.Box("zone-chips");
            Root.Add(chips);
            note = UiKit.Label("", "zone-note");
            Root.Add(note);
            Show(null, null);
        }

        public IReadOnlyList<string> ChipKeys => chipButtons.Select(c => c.key).ToList();

        /// <summary>구간과 고른 공정을 화면에 반영한다.</summary>
        public void Show(string zone, string selectedKey)
        {
            Zone = zone;
            UiKit.SelectSegment(zones, zone ?? AllId);
            play.style.display = zone == null ? DisplayStyle.None : DisplayStyle.Flex;
            chips.Clear();
            chipButtons.Clear();
            chips.style.display = zone == null ? DisplayStyle.None : DisplayStyle.Flex;
            note.style.display = zone == null ? DisplayStyle.None : DisplayStyle.Flex;
            if (zone == null) return;
            VisualElement row = null;
            bool? anode = null;
            foreach (var p in ProcessCatalog.OfZone(zone))
            {
                if (row == null || p.Def.Polar && anode != p.IsAnode)
                {
                    row = UiKit.Box("zone-row");
                    chips.Add(row);
                    anode = p.IsAnode;
                    if (p.Def.Polar) row.Add(UiKit.Label(p.IsAnode ? "음극" : "양극", "zone-row-label"));
                }
                string key = p.Key;
                var b = UiKit.Button($"{p.No} {p.Def.Name}", () => ProcessSelected?.Invoke(key), "chip");
                b.EnableInClassList("selected", key == selectedKey);
                chipButtons.Add((key, b));
                row.Add(b);
            }
            var def = ProcessCatalog.Zone(zone);
            note.text = $"{def.Summary} · {def.Note}";
        }
    }

    /// <summary>공정 전 → 후: 같은 각도에서 찍은 그림 두 장과 바뀐 값 (R-54).</summary>
    public sealed class BeforeAfterCard
    {
        public const int ImageW = 480, ImageH = 340;
        const string Porosity = "공극률";

        public readonly VisualElement Root;
        readonly Image before, after;
        readonly VisualElement rows;
        RenderTexture rtBefore, rtAfter;
        WorkpieceView stage;
        string shown;

        public BeforeAfterCard()
        {
            Root = UiKit.Box("ba-card");
            var pics = UiKit.Box("ba-pics");
            before = Pic(pics, "전", "ba-before");
            pics.Add(UiKit.Label("→", "ba-arrow"));
            after = Pic(pics, "후", "ba-after");
            Root.Add(pics);
            rows = UiKit.Box("ba-rows");
            Root.Add(rows);
        }

        static Image Pic(VisualElement host, string title, string cls)
        {
            var box = UiKit.Box("ba-pic", cls);
            var img = new Image { scaleMode = ScaleMode.ScaleToFit };
            img.AddToClassList("ba-img");
            box.Add(img);
            box.Add(UiKit.Label(title, "ba-tag"));
            host.Add(box);
            return img;
        }

        /// <summary>
        /// 바뀐 값: 계산 결과가 있는 항목만, 신뢰도와 함께. before가 null이면 이 공정에서 처음 정해지는 값.
        /// 가스 주머니 크기는 모델에 없으므로 숫자를 붙이지 않는다.
        /// </summary>
        public static List<(string label, string before, Metric after)> Changes(SimulateResponse r, ProcessStep p)
        {
            var list = new List<(string, string, Metric)>();
            if (r == null || p == null) return list;
            string pol = p.IsAnode ? "anode" : "cathode";
            Metric Out(string step, string key) =>
                r.Steps.FirstOrDefault(x => x.StepId == step)?.Outputs is { } o && o.TryGetValue(key, out var m) ? m : null;
            string Val(Metric m, string key = null) => m == null ? null : UiText.Value(m, key);
            void Add(string label, string from, Metric to) { if (to != null) list.Add((label, from, to)); }
            switch (p.Def.Id)
            {
                case "coating":
                    Add("코팅 두께 (한 면)", Val(Out(pol + ".coating", "wet_thickness_um")), Out(pol + ".coating", "dry_thickness_um"));
                    Add(SimLabels.Metric("coating.loading_mg_cm2"), null, Out(pol + ".coating", "loading_mg_cm2"));
                    return list;
                case "press":
                    Add("코팅 두께 (한 면)", Val(Out(pol + ".coating", "dry_thickness_um")), Out(pol + ".rs", "thickness_um"));
                    Add(Porosity, UiText.Value(new Metric(Consts.Materials[pol].CoatPorosityDry, "", "medium", new string[0]), "porosity"), Out(pol + ".rs", "porosity"));
                    return list;
                case "filling":
                case "cyl_fill":
                case "cyl_fill_hole":
                    Add("전해액", "0 g", Out("filling", "electrolyte_g"));
                    return list;
                case "wetting":
                    Add("함침도", "0", Out("filling", "wetting_idx"));
                    return list;
                case "hot_aging":
                    Add("함침도 (에이징을 모두 마친 값)", Val(Out("filling", "wetting_idx")), Out("aging_degassing", "wetting_final_idx"));
                    return list;
                case "rt_aging":
                    Add("용량 보정 (고온 + 상온)", "100 %", Out("aging_degassing", "aging_capacity_factor_pct"));
                    Add(SimLabels.Metric("aging.ocv_screen_idx"), null, Out("aging_degassing", "ocv_screen_idx"));
                    return list;
                case "stack":
                case "fold":
                case "zfold":
                    Add("양극 장 수", "0", Out(p.EngineId, "n_layers"));
                    return list;
                case "cyl_wind":
                    Add("감은 수", "0", Out(p.EngineId, "n_turns"));
                    Add("젤리롤 지름", null, Out(p.EngineId, "roll_diameter_mm"));
                    return list;
            }
            foreach (var key in DetailCatalog.KeyOutputs(p.Key))
                Add(UiText.OutputLabel(p.EngineId, key), null, Out(p.EngineId, key));
            return list;
        }

        static RenderTexture Target(ref RenderTexture rt, string name)
        {
            if (rt != null) return rt;
            return rt = new RenderTexture(ImageW, ImageH, 24) { antiAliasing = QualitySettings.GetQualityLevel() == 0 ? 4 : 1, name = name };
        }

        /// <summary>고른 공정이나 조건이 바뀌었을 때만 다시 계산하고 찍는다.</summary>
        public async void Refresh(ProcessStep p)
        {
            if (p == null) { Root.style.display = DisplayStyle.None; return; }
            var key = p.Key + Newtonsoft.Json.JsonConvert.SerializeObject(GameSession.Request);
            if (key == shown) return;
            shown = key;
            Root.style.display = DisplayStyle.Flex;
            var req = GameSession.Clone(GameSession.Request);
            SimulateResponse r;
            try { r = await GameSession.Backend.Simulate(req); }
            catch (SimError) { return; }
            if (shown != key) return;
            Draw(p, r, req);
        }

        public void Draw(ProcessStep p, SimulateResponse r, SimulateRequest req)
        {
            if (stage == null)
            {
                stage = new GameObject("전후 무대").AddComponent<WorkpieceView>();
                stage.Stage = WorkpieceView.StagePosition + new Vector3(0, 0, -200f);
            }
            var spec = WorkpieceSpec.From(r, req);
            var v = VisualParams.Current(p.EngineId, r.Steps.FirstOrDefault(x => x.StepId == p.EngineId));
            var chain = ProcessCatalog.Keys(req.StackingMethod);
            int index = chain.IndexOf(p.Key);
            var stages = DetailCatalog.For(p.Key);
            var (a, b) = DetailCatalog.Moments(p.Key);
            string pose = stages[b.stage].Tag;
            stage.Capture(Target(ref rtBefore, "전"), WorkpieceTimeline.At(chain, index, a.stage, a.t), spec, p.Key, stages[a.stage].Tag, a.t, pose, v);
            stage.Capture(Target(ref rtAfter, "후"), WorkpieceTimeline.At(chain, index, b.stage, b.t), spec, p.Key, pose, b.t, pose, v);
            before.image = rtBefore;
            after.image = rtAfter;
            before.MarkDirtyRepaint();
            after.MarkDirtyRepaint();

            rows.Clear();
            foreach (var (label, from, m) in Changes(r, p))
            {
                var row = UiKit.Box("ba-row");
                row.Add(UiKit.Label(label, "ba-label"));
                if (from != null) row.Add(UiKit.Label(from + "  →", "ba-from"));
                row.Add(UiKit.Label(UiText.Value(m, label == "등급" ? "grade" : label == Porosity ? "porosity" : null), "ba-to"));
                row.Add(UiKit.Badge(m.Confidence));
                rows.Add(row);
            }
            if (p.Def.Zone == "activation" && p.EngineId == "grading")
                rows.Add(UiKit.Label("등급·합격 경계는 배우기 위해 정한 값이에요 (업체 기준 아님).", "source"));
        }

        /// <summary>그려진 두 그림의 픽셀 (테스트·기록용).</summary>
        public (Color32[] before, Color32[] after) ReadPictures() => (Read(rtBefore), Read(rtAfter));

        static Color32[] Read(RenderTexture rt)
        {
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = keep;
            var px = tex.GetPixels32();
            FactoryLine.Kill(tex);
            return px;
        }

        public void Dispose()
        {
            foreach (var rt in new[] { rtBefore, rtAfter })
                if (rt != null) { rt.Release(); FactoryLine.Kill(rt); }
            rtBefore = rtAfter = null;
            if (stage != null) FactoryLine.Kill(stage.gameObject);
        }
    }
}
