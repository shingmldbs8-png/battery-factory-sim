// 공장 라인 씬의 조립자: 카메라·조명·라인·입력·UI를 묶는다.
// 패널은 독립 컴포넌트(SidePanel)이고, 여기서는 탭 전환과 설비 선택만 연결한다.
using System;
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class FactoryController : MonoBehaviour
    {
        public const string SceneName = "Factory";

        UIDocument doc;
        VisualElement app, side, overlay, tabs, panelHost;
        Label status, hint;
        Button buildButton;
        LayoutController layout;
        CameraController cam;
        InputRouter router;
        FactoryLine line;
        Camera camComp;

        ConditionPanel condition;
        ResultDashboard result;
        ComparePanel compare;
        LearnPanel learn;
        readonly Dictionary<string, (Button tab, SidePanel panel)> panels = new Dictionary<string, (Button, SidePanel)>();
        string activeTab;

        readonly Dictionary<EquipmentNode, (Label name, Label preview)> nodeLabels = new Dictionary<EquipmentNode, (Label, Label)>();
        readonly List<(Label label, Vector3 world)> zoneLabels = new List<(Label, Vector3)>();
        EquipmentNode selected;
        bool dataOk = true;
        float fittedAspect;

        public FactoryLine Line => line;
        public ConditionPanel Condition => condition;
        public LayoutController Layout => layout;
        public string ActiveTab => activeTab;

        void Awake()
        {
            Application.targetFrameRate = QualitySettings.GetQualityLevel() == 0 ? 60 : 30;
            try { GameSession.Backend.Initialize(); }
            catch (Exception e)
            {
                dataOk = false;
                Debug.LogError("내장 데이터 로드 실패: " + e.Message);
            }

            // 카메라·조명
            camComp = Camera.main;
            if (camComp == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                camComp = go.AddComponent<Camera>();
            }
            camComp.clearFlags = CameraClearFlags.SolidColor;
            camComp.backgroundColor = new Color(0.16f, 0.18f, 0.21f);
            // 후처리는 PC 품질에서만 (URP_Mobile은 끔, 05_platform 5.6)
            var camData = camComp.GetComponent<UniversalAdditionalCameraData>();
            if (camData != null) camData.renderPostProcessing = QualitySettings.GetQualityLevel() == 0;
            cam = camComp.GetComponent<CameraController>();
            if (cam == null) cam = camComp.gameObject.AddComponent<CameraController>();
            if (FindAnyObjectByType<Light>() == null)
            {
                var l = new GameObject("Directional Light").AddComponent<Light>();
                l.type = LightType.Directional;
                l.shadows = LightShadows.Soft;
                l.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            }

            line = new GameObject("FactoryLine").AddComponent<FactoryLine>();
            router = gameObject.AddComponent<InputRouter>();
        }

        void Start()
        {
            doc = GetComponent<UIDocument>();
            BuildUi();
            RebuildLine();
            cam.Bind(router);
            router.IsOverUi = p => UiKit.IsOverUi(doc.rootVisualElement?.panel, p);
            router.OnTap += TapWorld;
            GameSession.Changed += OnSessionChanged;
            SelectStep(GameSession.ChainIds()[0], false);
            ShowTab("condition");
            if (!dataOk)
                status.text = "내장 데이터가 손상됐어요. 게임을 다시 설치해 주세요.";
        }

        void OnDestroy() => GameSession.Changed -= OnSessionChanged;

        void OnSessionChanged()
        {
            UiKit.SelectSegment(doc.rootVisualElement.Q("level-group"), GameSession.Level);
            UiKit.SelectSegment(doc.rootVisualElement.Q("stack-group"), GameSession.Request.StackingMethod);
            RebuildLine();
            RefreshAll();
        }

        void RebuildLine()
        {
            line.Build(GameSession.Request.StackingMethod);
            cam.Bounds = line.WorldBounds();
            cam.DefaultFocus = line.Center();
            cam.FitWidth = FactoryLine.LineLength;
            // 바닥 깊이는 화면에서 sin(기울기)만큼 줄고, 설비 높이만큼 여유를 더한다
            cam.FitHeight = FactoryLine.LineDepth * Mathf.Sin(CameraController.Pitch * Mathf.Deg2Rad) + 4f;
            cam.ResetView();
            RebuildNodeLabels();
            if (selected == null || selected.StepId == null) return;
            var again = line.Find(selected.StepId);
            if (again == null && (selected.StepId == "lami_stack" || selected.StepId == "azs"))
                again = line.Find(GameSession.Request.StackingMethod == "azs" ? "azs" : "lami_stack");
            selected = null;
            if (again != null) SelectStep(again.StepId, false);
        }

        // ── UI ──────────────────────────────────────────

        void BuildUi()
        {
            var root = doc.rootVisualElement;
            UiKit.ApplyKoreanFont(root);
            app = root.Q("app");
            side = root.Q("side");
            overlay = root.Q("overlay");
            tabs = root.Q("tabs");
            panelHost = root.Q("panel-host");
            status = root.Q<Label>("status");
            hint = root.Q<Label>("hint");
            buildButton = root.Q<Button>("btn-build");
            layout = new LayoutController(app);

            root.Q<Label>("title").text = $"배터리 공장 · {UiText.CellTypeName(GameSession.CellType)}";
            root.Q<Button>("btn-menu").clicked += () => SceneManager.LoadScene(MainMenuController.SceneName);
            buildButton.clicked += Build;

            var levelHost = root.Q("level-group");
            levelHost.Add(UiKit.Segmented(new List<(string, string, bool)>
            {
                (Levels.Beginner, "초급", true), (Levels.Intermediate, "중급", true), (Levels.Advanced, "고급", true),
            }, GameSession.Level, GameSession.SetLevel));
            var stackHost = root.Q("stack-group");
            stackHost.Add(UiKit.Segmented(new List<(string, string, bool)>
            {
                ("lami_stack", "라미·스택", true), ("azs", "AZS", true),
            }, GameSession.Request.StackingMethod, GameSession.SetStacking));

            condition = new ConditionPanel();
            result = new ResultDashboard();
            compare = new ComparePanel();
            learn = new LearnPanel();
            condition.PreviewUpdated += ShowPreviewOnLine;
            AddTab("condition", "조건", condition);
            AddTab("result", "결과", result);
            AddTab("compare", "비교", compare);
            AddTab("learn", "학습", learn);

            hint.text = GameSession.Level == Levels.Beginner
                ? "설비를 눌러 조건을 바꾸고, [제작]으로 셀을 만들어 보세요 · 휠: 확대 · 드래그: 이동 · 빈 곳 더블클릭: 처음 시점"
                : "휠: 확대 · 오른쪽/빈 곳 드래그: 이동 · 빈 곳 더블클릭: 처음 시점";
            status.text = "내장 엔진 · 오프라인";
        }

        void AddTab(string id, string text, SidePanel panel)
        {
            var b = UiKit.Button(text, () => ShowTab(id), "tab");
            tabs.Add(b);
            panel.Root.style.display = DisplayStyle.None;
            panelHost.Add(panel.Root);
            panels[id] = (b, panel);
        }

        public void ShowTab(string id)
        {
            activeTab = id;
            foreach (var kv in panels)
            {
                bool on = kv.Key == id;
                kv.Value.tab.EnableInClassList("selected", on);
                kv.Value.panel.Root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
            panels[id].panel.Refresh();
        }

        void RefreshAll()
        {
            hint.text = GameSession.Level == Levels.Beginner ? hint.text : "휠: 확대 · 오른쪽/빈 곳 드래그: 이동 · 빈 곳 더블클릭: 처음 시점";
            if (activeTab != null) panels[activeTab].panel.Refresh();
        }

        public async void Build()
        {
            buildButton.SetEnabled(false);
            status.text = "제작 중…";
            try
            {
                var r = await GameSession.Simulate();
                status.text = $"제작 완료 · {r.ElapsedMs:F0} ms · 오프라인";
                ShowTab("result");
            }
            catch (SimError e)
            {
                status.text = "제작 실패: " + e.Message;
            }
            finally
            {
                buildButton.SetEnabled(true);
            }
        }

        // ── 설비 선택 ───────────────────────────────────

        void TapWorld(Vector2 screen)
        {
            var ray = camComp.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 500f))
            {
                var node = hit.collider.GetComponentInParent<EquipmentNode>();
                if (node != null) SelectStep(node.StepId, true);
            }
        }

        public void SelectStep(string stepId, bool openConditions)
        {
            var node = line.Find(stepId);
            if (selected != null) selected.SetSelected(false);
            selected = node;
            if (node != null) node.SetSelected(true);
            foreach (var kv in nodeLabels) kv.Value.name.EnableInClassList("selected", kv.Key == node);
            condition.ShowStep(stepId);
            learn.StepId = stepId;
            if (openConditions && activeTab != "condition" && activeTab != "learn") ShowTab("condition");
            else if (activeTab == "learn") learn.Refresh();
        }

        void ShowPreviewOnLine(string stepId, List<PreviewEffect> effects)
        {
            foreach (var kv in nodeLabels) kv.Value.preview.style.display = DisplayStyle.None;
            var node = line.Find(stepId);
            if (node == null || !nodeLabels.TryGetValue(node, out var l)) return;
            var top = effects.Take(3).Select(e => $"{UiText.Arrow(e.Direction)} {e.Label}");
            l.preview.text = string.Join("\n", top);
            l.preview.style.display = effects.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        void RebuildNodeLabels()
        {
            if (overlay == null) return;
            overlay.Clear();
            nodeLabels.Clear();
            zoneLabels.Clear();
            foreach (var (text, world, cls) in line.ZoneLabels)
            {
                var z = UiKit.Label(text, "zone-label", cls);
                z.pickingMode = PickingMode.Ignore;
                overlay.Add(z);
                zoneLabels.Add((z, world));
            }
            foreach (var n in line.Nodes)
            {
                var name = UiKit.Label(n.Title, "node-label");
                var node = n;
                name.RegisterCallback<ClickEvent>(_ => SelectStep(node.StepId, true));
                var preview = UiKit.Label("", "node-preview");
                preview.pickingMode = PickingMode.Ignore;
                preview.style.display = DisplayStyle.None;
                overlay.Add(name);
                overlay.Add(preview);
                nodeLabels[n] = (name, preview);
            }
        }

        void Update()
        {
            if (layout == null) return;
            layout.Tick();
            var root = doc.rootVisualElement;
            float w = root.resolvedStyle.width;
            float sw = side.resolvedStyle.width;
            float inset = layout.Current == ScreenLayout.Landscape && w > 0 && !float.IsNaN(sw) ? Mathf.Clamp01(sw / w) : 0f;
            float aspect = camComp.aspect;
            if (Mathf.Abs(inset - cam.RightInsetFraction) > 0.01f || Mathf.Abs(aspect - fittedAspect) > 0.01f)
            {
                // 패널 폭이나 창 비율이 바뀌면 라인 전체가 다시 보이게 맞춘다
                cam.RightInsetFraction = inset;
                fittedAspect = aspect;
                cam.ResetView();
            }
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SceneManager.LoadScene(MainMenuController.SceneName);
        }

        void LateUpdate()
        {
            var panel = doc?.rootVisualElement?.panel;
            if (panel == null) return;
            foreach (var kv in nodeLabels)
            {
                var p = WorldToPanel(panel, kv.Key.LabelAnchor, out bool visible);
                Place(kv.Value.name, p, visible, 0f);
                // 미리보기 상자는 이름표 바로 위에 (이름을 가리지 않게)
                float nameH = float.IsNaN(kv.Value.name.resolvedStyle.height) ? 24f : kv.Value.name.resolvedStyle.height;
                Place(kv.Value.preview, p, visible && kv.Value.preview.style.display == DisplayStyle.Flex, -nameH - 4f);
            }
            foreach (var (label, world) in zoneLabels)
            {
                var p = WorldToPanel(panel, world, out bool visible);
                Place(label, p, visible, 0f);
            }
        }

        Vector2 WorldToPanel(IPanel panel, Vector3 world, out bool visible)
        {
            var s = camComp.WorldToScreenPoint(world);
            visible = s.z > 0;
            return UiKit.ScreenToPanel(panel, new Vector2(s.x, s.y));
        }

        static void Place(VisualElement e, Vector2 p, bool visible, float dy)
        {
            if (!visible) { e.style.visibility = Visibility.Hidden; return; }
            e.style.visibility = Visibility.Visible;
            float w = float.IsNaN(e.resolvedStyle.width) ? 0 : e.resolvedStyle.width;
            float h = float.IsNaN(e.resolvedStyle.height) ? 0 : e.resolvedStyle.height;
            e.style.left = p.x - w * 0.5f;
            e.style.top = p.y - h + dy;
        }
    }
}
