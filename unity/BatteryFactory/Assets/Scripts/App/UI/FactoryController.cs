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

        SpecPanel specPanel;
        StepPanel step;
        ResultDashboard result;
        ComparePanel compare;
        LearnPanel learn;
        readonly Dictionary<string, (Button tab, SidePanel panel)> panels = new Dictionary<string, (Button, SidePanel)>();
        string activeTab;

        readonly Dictionary<EquipmentNode, Label> nodeLabels = new Dictionary<EquipmentNode, Label>();
        readonly List<(Label label, Vector3 world)> zoneLabels = new List<(Label, Vector3)>();
        EquipmentNode selected;
        bool dataOk = true;

        // 제작 과정 보기 (07_production_view)
        ProductionHud hud;
        ProductionDirector director;
        enum PlayKind { Build, Watch, Zone }
        PlayKind play;
        string playZone;
        bool watchMode => director != null && play == PlayKind.Watch;
        /// <summary>제작이 아니라 구경만 하는 재생 (작동 과정 보기 · 구간 재생).</summary>
        bool trial => director != null && play != PlayKind.Build;

        // 공정 구분 (10_process_map)
        ZoneBar zoneBar;
        VisualElement lineHead;
        string selectedKey, zoneFocus;
        int selectedNo;

        public ZoneBar Zones => zoneBar;
        public string SelectedKey => selectedKey;
        EquipmentNode focused;
        Button showAllBtn;
        VisualElement viewBar;
        float visualsTimer;

        // 셀이 만들어지는 과정 보기 (08_cell_build_view)
        WorkpieceView workpiece;
        WorkpiecePanel workPanel;
        FinishedCellPanel finished;
        WorkpieceSpec spec = new WorkpieceSpec();
        SimulateResponse watchResult;
        string watchKey;
        /// <summary>건너뛴 공정이라도 막대 칸을 눌러 왔으면 자세히 보여준다.</summary>
        string forcedDetail;
        /// <summary>마지막에 고른 배속. 다음 제작·작동 과정 보기에도 그대로 쓴다.</summary>
        float playSpeed = 1f;

        public WorkpieceView Workpiece => workpiece;
        public WorkpiecePanel WorkPanel => workPanel;
        public FinishedCellPanel Finished => finished;

        public ProductionDirector Director => director;
        public ProductionHud Hud => hud;
        public bool Producing => director != null && !director.Done;
        public EquipmentNode Focused => focused;
        public CameraController Cam => cam;
        float fittedAspect;

        public FactoryLine Line => line;
        public SpecPanel SpecTab => specPanel;
        public StepPanel StepTab => step;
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
            // PC 품질은 후처리(톤매핑)가 배경색을 어둡게 눌러서 그만큼 밝게 넣는다
            camComp.backgroundColor = QualitySettings.GetQualityLevel() == 0 ? new Color(1.00f, 1.02f, 1.04f) : UiKit.Backdrop;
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

            if (QualitySettings.GetQualityLevel() != 0)
            {
                // 휴대 기기는 후처리(톤매핑)가 없어 PC 조명을 그대로 쓰면 밝은 바닥이 하얗게 날아간다
                var sun = FindAnyObjectByType<Light>();
                sun.intensity = 0.65f;
                RenderSettings.ambientLight *= 0.8f;
            }

            line = new GameObject("FactoryLine").AddComponent<FactoryLine>();
            router = gameObject.AddComponent<InputRouter>();
            workpiece = new GameObject("Workpiece").AddComponent<WorkpieceView>();
        }

        void Start()
        {
            doc = GetComponent<UIDocument>();
            BuildUi();
            RebuildLine();
            cam.Bind(router);
            router.IsOverUi = p => UiKit.IsOverUi(doc.rootVisualElement?.panel, p);
            router.OnTap += TapWorld;
            router.OnResetView += () => { if (!Producing && !finished.Open) ExitFocus(false); };
            router.OnDrag += d => { if (finished.Open) finished.Drag(d); };
            router.OnZoom += (f, _) => { if (finished.Open) finished.Zoom(f); };
            GameSession.Changed += OnSessionChanged;
            GameSession.ValueChanged += SelectSize;
            SelectProcess(ProcessCatalog.Keys()[0], false);
            ShowTab("spec");
            if (!dataOk)
                status.text = "내장 데이터가 손상됐어요. 게임을 다시 설치해 주세요.";
        }

        void OnDestroy()
        {
            GameSession.Changed -= OnSessionChanged;
            GameSession.ValueChanged -= SelectSize;
            step?.Change.Dispose();
        }

        void OnSessionChanged()
        {
            if (finished.Open) CloseFinished(false);
            if (Producing)
            {
                StopDirector();
                if (GameSession.RevealPending) { GameSession.RevealPending = false; buildButton.SetEnabled(true); }
            }
            focused = null;
            if (showAllBtn != null) showAllBtn.style.display = DisplayStyle.None;
            UiKit.SelectSegment(doc.rootVisualElement.Q("level-group"), GameSession.Level);
            UiKit.SelectSegment(doc.rootVisualElement.Q("stack-group"), GameSession.Request.StackingMethod);
            BuildSizeGroup();
            RebuildLine();
            RefreshAll();
        }

        VisualElement sizeHost;
        string sizeMethod;

        void BuildSizeGroup()
        {
            string method = GameSession.Request.StackingMethod;
            bool on = ProcessCatalog.IsCylinder(method);
            sizeHost.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            if (on && sizeMethod != method && VisualParams.SpecsOf(method).TryGetValue("can_size", out var spec))
            {
                sizeMethod = method;
                sizeHost.Clear();
                sizeHost.Add(UiKit.Segmented(spec.Choices.ConvertAll(c => (c.ToString(), c.ToString(), true)), GameSession.CanSize, GameSession.SetCanSize));
            }
            else SelectSize();
        }

        void SelectSize() => UiKit.SelectSegment(sizeHost, GameSession.CanSize);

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
            RefreshLineProduct();
            RefreshNodeWarnings();
            selected = null;
            if (selectedKey == null) return;
            // 적층 방식이 바뀌어 없어진 공정이면 같은 자리의 공정으로
            var now = ProcessCatalog.Find(selectedKey)
                ?? ProcessCatalog.Steps().Find(x => x.No == selectedNo) ?? ProcessCatalog.Steps()[0];
            SelectProcess(now.Key, false);
            if (zoneFocus != null) AimZone(0f);
        }

        // ── UI ──────────────────────────────────────────

        void BuildUi()
        {
            var root = doc.rootVisualElement;
            UiKit.ApplyKoreanFont(root);
            DeviceProfile.ApplyScale(doc);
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
            stackHost.Add(UiKit.Segmented(GameSession.CellType == "cylindrical"
                ? new List<(string, string, bool)> { ("winding", "탭", true), ("winding_tabless", "탭리스", true) }
                : new List<(string, string, bool)> { ("lami_stack", "라미·스택", true), ("stack_fold", "라미·폴딩", true), ("azs", "Z폴딩", true) },
                GameSession.Request.StackingMethod, GameSession.SetStacking));
            // 원통형 규격: 방식마다 고를 수 있는 크기가 다르다 (14_cylindrical.md 14.2)
            sizeHost = UiKit.Box("group");
            sizeHost.name = "size-group";
            stackHost.parent.Insert(stackHost.parent.IndexOf(stackHost) + 1, sizeHost);
            BuildSizeGroup();

            specPanel = new SpecPanel();
            step = new StepPanel();
            result = new ResultDashboard();
            compare = new ComparePanel();
            learn = new LearnPanel();
            step.WatchRequested += WatchStep;
            step.SeiRequested += () => OpenSei();
            step.ProcessRequested += key => SelectProcess(key, true);
            result.FinishedRequested += () => OpenFinished(false);
            AddTab("spec", "셀 설계", specPanel);
            AddTab("process", "공정", step);
            AddTab("result", "결과", result);
            AddTab("compare", "비교", compare);
            AddTab("learn", "학습", learn);

            // 제작 보기 방식 + 전체 보기 (라인 왼쪽 위)
            var lineView = root.Q("line-view");
            lineHead = UiKit.Box("line-head");
            lineHead.pickingMode = PickingMode.Ignore;
            lineView.Add(lineHead);
            // 안내창 줄 수가 바뀌면(구간마다 다름) 카메라를 다시 맞춘다
            lineHead.RegisterCallback<GeometryChangedEvent>(_ => { if (zoneFocus != null && focused == null && !Producing) AimZone(0.4f); });
            zoneBar = new ZoneBar();
            zoneBar.ZoneSelected += SelectZone;
            zoneBar.ProcessSelected += key => SelectProcess(key, true);
            zoneBar.PlayRequested += PlayZone;
            lineHead.Add(zoneBar.Root);
            viewBar = UiKit.Box("view-bar");
            viewBar.Add(UiKit.Label("제작 보기", "view-bar-label"));
            var modeGroup = UiKit.Box("group");
            modeGroup.Add(ProductionHud.ModeSegment(id => SetViewMode(ProductionHud.ParseMode(id))));
            viewBar.Add(modeGroup);
            showAllBtn = UiKit.Button("전체 보기", () => ExitFocus(true), "btn-showall");
            showAllBtn.style.display = DisplayStyle.None;
            viewBar.Add(showAllBtn);
            lineHead.Add(viewBar);

            hud = new ProductionHud();
            hud.PauseToggled += () => { if (director != null) director.Paused = !director.Paused; };
            hud.SpeedChanged += sp => { playSpeed = sp; director?.SetSpeed(sp); };
            hud.SkipRequested += () => director?.Skip();
            hud.ModeChanged += SetViewMode;
            hud.JumpRequested += JumpTo;
            hud.ZoneRequested += z => JumpTo(ProcessCatalog.Steps().FindIndex(x => x.Def.Zone == z));
            workPanel = new WorkpiecePanel();
            lineView.Add(workPanel.Root);
            lineView.Add(hud.Root);
            finished = new FinishedCellPanel();
            finished.CloseRequested += () => CloseFinished(true);
            finished.ReplayRequested += Replay;
            lineView.Add(finished.Root);

            hint.text = GameSession.Level == Levels.Beginner
                ? DeviceProfile.ViewHintBeginner
                : DeviceProfile.ViewHint;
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
            var pin = panelHost.GetFirstAncestorOfType<ScrollView>().parent.Q("side-pin");
            pin.Clear();
            if (panels[id].panel.Pinned != null) pin.Add(panels[id].panel.Pinned);
            panels[id].panel.Refresh();
        }

        void RefreshAll()
        {
            hint.text = GameSession.Level == Levels.Beginner ? hint.text : DeviceProfile.ViewHint;
            if (activeTab != null) panels[activeTab].panel.Refresh();
        }

        public async void Build()
        {
            if (Producing) StopDirector();
            if (finished.Open) CloseFinished(false);
            buildButton.SetEnabled(false);
            status.text = "제작 중…";
            try
            {
                await GameSession.Simulate();
            }
            catch (SimError e)
            {
                status.text = "제작 실패: " + e.Message;
                buildButton.SetEnabled(true);
                return;
            }
            // 계산은 끝났지만 결과는 제작 과정을 본 뒤에 공개한다 (R-35)
            GameSession.RevealPending = true;
            RefreshAll();
            StartProduction(PlayKind.Build, null);
        }

        // ── 제작 과정 보기 ────────────────────────────────

        /// <summary>공정 상세로 볼 공정: 기본은 전부, 공정 탭에서 체크를 끈 공정만 짧게 (R-40).</summary>
        HashSet<string> DetailSet()
        {
            var set = new HashSet<string>(ProcessCatalog.Keys());
            set.RemoveWhere(id => GameSession.BriefSteps.Contains(id) && id != forcedDetail);
            return set;
        }

        /// <param name="target">작동 과정 보기면 공정 이름표, 구간 재생이면 구간 id.</param>
        void StartProduction(PlayKind kind, string target, int startStepIndex = 0)
        {
            var steps = ProcessCatalog.Steps();
            var chain = ProcessCatalog.Keys();
            bool watch = kind == PlayKind.Watch;
            List<Segment> segs;
            if (watch) segs = ProductionTimeline.SingleStep(target, Math.Max(0, chain.IndexOf(target)));
            else
            {
                HashSet<int> only = null;
                if (kind == PlayKind.Zone) only = new HashSet<int>(Enumerable.Range(0, steps.Count).Where(i => steps[i].Def.Zone == target));
                segs = ProductionTimeline.Build(chain, GameSession.ViewMode, DetailSet(), only);
            }
            play = kind;
            playZone = kind == PlayKind.Zone ? target : null;
            director = new ProductionDirector(segs, loop: watch);
            director.SegmentChanged += OnScene;
            director.Finished += OnProductionFinished;
            focused = null;
            showAllBtn.style.display = DisplayStyle.None;
            hint.style.display = DisplayStyle.None;
            zoneBar.Root.style.display = DisplayStyle.None;
            viewBar.style.display = DisplayStyle.None;
            hud.Show(watch, kind == PlayKind.Zone);
            if (kind != PlayKind.Build)
            {
                watchKey = null;
                RefreshWatchSpec();
            }
            else spec = WorkpieceSpec.From(GameSession.LastResult, GameSession.LastResultRequest);
            workPanel.Show(true, watch || GameSession.ViewMode != ViewMode.Overview);
            workpiece.Visible = true;
            line.SetAllSpeed(EquipmentAnimator.IdleSpeed);
            director.SetSpeed(playSpeed);
            // 전체 흐름은 공장 전체를 한 번 보여 준 뒤 구간으로 다가간다
            intro = kind == PlayKind.Build && GameSession.ViewMode == ViewMode.Overview && startStepIndex == 0;
            line.ParkCart();
            director.Start();
            if (startStepIndex > 0)
            {
                int k = segs.FindIndex(x => x.StepIndex >= startStepIndex);
                if (k > 0) director.Jump(k);
            }
            status.text = watch ? "작동 과정 보기" : kind == PlayKind.Zone ? ProcessCatalog.Zone(target).Name + " 구간 재생" : "제작 중…";
        }

        /// <summary>한 구간만 재생 (R-55). 앞 구간이 끝난 모습에서 시작하고, 제작 결과는 바꾸지 않는다.</summary>
        public void PlayZone(string zone)
        {
            if (zone == null || Producing && !trial) return;
            if (finished.Open) CloseFinished(false);
            if (Producing) StopDirector();
            StartProduction(PlayKind.Zone, zone);
        }

        /// <summary>[작동 과정 보기]: 공정 하나의 세부 단계를 반복 재생 (스펙을 바꾸면 바로 반영).</summary>
        SeiOverlay seiOverlay;
        public SeiOverlay SeiWindow => seiOverlay;

        /// <summary>SEI 애니메이션 따로 보기 창 (라인 위에 띄우고, 오른쪽 패널은 그대로 쓸 수 있다).</summary>
        public SeiOverlay OpenSei()
        {
            if (seiOverlay != null && seiOverlay.parent != null) return seiOverlay;
            seiOverlay = new SeiOverlay();
            seiOverlay.Closed += () => seiOverlay = null;
            app.Add(seiOverlay);
            return seiOverlay;
        }

        public void WatchStep(string stepId)
        {
            if (finished.Open) CloseFinished(false);
            if (Producing && !watchMode) return;
            if (Producing) StopDirector();
            if (DetailCatalog.For(stepId).Length == 0) return;
            StartProduction(PlayKind.Watch, stepId);
        }

        public void SetViewMode(ViewMode m)
        {
            GameSession.ViewMode = m;
            UiKit.SelectSegment(viewBar, ProductionHud.ModeId(m));
            // 연출 중에 바꾸면 지금 공정부터 새 방식으로 이어서
            if (Producing && !watchMode && director.Current != null)
            {
                // 옮기는 중이면 앞 공정은 끝났으니 다음 공정부터
                int stepIdx = director.Current.StepIndex + (director.Current.IsMove ? 1 : 0);
                float sp = director.Speed;
                director.SegmentChanged -= OnScene;
                director.Finished -= OnProductionFinished;
                StartProduction(play, playZone, stepIdx);
                director.SetSpeed(sp);
            }
        }

        /// <summary>진행 막대 칸: 그 공정의 상세 첫 단계로 (R-41). 작동 과정 보기에선 그 단계로.</summary>
        public void JumpTo(int index)
        {
            if (!Producing) return;
            if (watchMode) { director.Jump(index); return; }
            var chain = ProcessCatalog.Keys();
            if (index < 0 || index >= chain.Count) return;
            int k = director.Segments.FindIndex(x => x.StepIndex == index);
            if (GameSession.ViewMode == ViewMode.Detail && k >= 0 && director.Segments[k].Stage != null)
            {
                director.Jump(k);
                return;
            }
            float sp = director.Speed;
            GameSession.ViewMode = ViewMode.Detail;
            UiKit.SelectSegment(viewBar, ProductionHud.ModeId(ViewMode.Detail));
            forcedDetail = chain[index];
            director.SegmentChanged -= OnScene;
            director.Finished -= OnProductionFinished;
            StartProduction(play, playZone, index);
            director.SetSpeed(sp);
        }

        /// <summary>작동 과정 보기: 조건을 바꾸면 작업물 크기·두께·결함도 바로 바뀌도록 다시 계산 (내장 엔진 수십 ms).</summary>
        async void RefreshWatchSpec()
        {
            var key = Newtonsoft.Json.JsonConvert.SerializeObject(GameSession.Request);
            if (key == watchKey) return;
            watchKey = key;
            try
            {
                var req = GameSession.Clone(GameSession.Request);
                var r = await GameSession.Backend.Simulate(req);
                if (!trial || watchKey != key) return;
                watchResult = r;
                spec = WorkpieceSpec.From(r, req);
            }
            catch (SimError) { }
        }

        // ── 완성품 보기 (R-42) ──────────────────────────

        public void OpenFinished(bool afterBuild)
        {
            if (GameSession.LastResult == null || Producing) return;
            if (focused != null) ExitFocus(false);
            spec = WorkpieceSpec.From(GameSession.LastResult, GameSession.LastResultRequest);
            workpiece.Visible = true;
            cam.InputEnabled = false;
            lineHead.style.display = DisplayStyle.None;
            hint.style.display = DisplayStyle.None;
            finished.Show(GameSession.LastResult, spec, afterBuild);
            status.text = afterBuild ? "셀 완성!" : "완성품 보기";
        }

        /// <param name="showResult">결과 탭을 연다 (제작 직후 [결과 보기]).</param>
        public void CloseFinished(bool showResult)
        {
            if (!finished.Open) return;
            finished.Hide();
            workpiece.Visible = false;
            cam.InputEnabled = true;
            lineHead.style.display = DisplayStyle.Flex;
            hint.style.display = DisplayStyle.Flex;
            bool pending = GameSession.RevealPending;
            GameSession.RevealPending = false;
            buildButton.SetEnabled(true);
            var r = GameSession.LastResult;
            status.text = r != null ? $"제작 완료 · 계산 {r.ElapsedMs:F0} ms · 오프라인" : "내장 엔진 · 오프라인";
            if (showResult && (pending || activeTab != "result")) ShowTab("result");
            else if (pending && (activeTab == "result" || activeTab == "compare")) ShowTab(activeTab);
            RefreshNodeWarnings();
        }

        void Replay()
        {
            CloseFinished(false);
            GameSession.RevealPending = true;
            buildButton.SetEnabled(false);
            if (activeTab == "result" || activeTab == "compare") ShowTab(activeTab);
            StartProduction(PlayKind.Build, null);
        }

        // 화면용 값. 전체 흐름을 시작할 때 공장 전체를 보여 주는 시간
        const float IntroSeconds = 1.6f;
        bool intro;
        EquipmentNode nowNode;
        ProcessStep nowStep;

        void DrawWorkpiece(Segment seg, VisualParams vp, float hudHeight)
        {
            var (stage, t) = WorkpieceTimeline.Locate(seg, director.SegmentProgress);
            var stages = DetailCatalog.For(seg.StepId);
            string tag = stages[stage].Tag;
            var state = WorkpieceTimeline.At(ProcessCatalog.Keys(), seg.StepIndex, stage, t);
            float dt = director.Paused ? 0f : Time.deltaTime * director.Speed;
            workpiece.Show(state, spec, seg.StepId, tag, t, vp, dt);
            if (seg.IsMove)
            {
                // 옮기는 동안 셀은 대차나 벨트에만 있다. 설비 속은 쉬는 모습으로 돌아간다
                line.StopMirror();
                line.ShowMove(seg.StepId, seg.MoveTo, director.SegmentProgress, spec);
            }
            else
            {
                line.EndMove();
                line.MirrorWorkpiece(workpiece, spec, seg.StepId);
            }
            workPanel.Tick(workpiece, WorkpieceTimeline.NameOf(seg.StepId, tag), WorkpieceTimeline.Readout(state, spec, seg.StepId, tag), hudHeight + 20f);
            string nodeId = ProcessCatalog.Steps()[seg.StepIndex].NodeId;
            // 표시등은 기존 배속을 따른다.
            var anim = line.AnimatorOf(nodeId);
            if (anim != null) anim.Speed = director.Paused ? 0f : EquipmentAnimator.WorkSpeed * Mathf.Min(2f, director.Speed);
        }

        /// <summary>지금 화면에 보이는 것이 서로 맞는지 (점검용). 맞으면 null.</summary>
        public string SceneMismatch()
        {
            var seg = director?.Current;
            if (seg == null || watchMode) return null;
            string at = $"{seg.StepId}>{seg.MoveTo}#{seg.StageIndex}";
            var step = ProcessCatalog.Find(seg.StepId);
            string to = seg.IsMove ? ProcessCatalog.Find(seg.MoveTo).NodeId : step.NodeId;
            string want = seg.IsMove ? SceneGuide.MoveName : DetailCatalog.For(seg.StepId)[WorkpieceTimeline.Locate(seg, director.SegmentProgress).stage].Title;
            if (hud.ActionNow != want) return $"{at} 동작 이름 {hud.ActionNow} ≠ {want}";
            foreach (var n in line.Nodes)
            {
                if (n.Dimmed == (n.StepId == step.NodeId || n.StepId == to)) return at + " 불 켜진 설비 " + n.StepId;
                bool named = nodeLabels[n].text.Contains(" · " + step.Def.Name);
                if (named != (!seg.IsMove && n.StepId == step.NodeId)) return $"{at} 이름표 {nodeLabels[n].text}";
            }
            if (seg.IsMove != line.Moving) return at + " 옮기는 장면";
            bool inside = line.Mirror != null && line.Mirror.Root.gameObject.activeInHierarchy;
            return seg.IsMove && inside ? at + " 셀이 두 개로 보임" : null;
        }

        void StopDirector()
        {
            if (director == null) return;
            director.SegmentChanged -= OnScene;
            director.Finished -= OnProductionFinished;
            director = null;
            playZone = null;
            watchResult = null;
            forcedDetail = null;
            line.StopMirror();
            line.EndMove();
            nowNode = null;
            nowStep = null;
            RefreshNodeWarnings();
            workPanel.Show(false, true);
            workpiece.Visible = false;
            hud.Hide();
            hint.style.display = DisplayStyle.Flex;
            zoneBar.Root.style.display = DisplayStyle.Flex;
            viewBar.style.display = DisplayStyle.Flex;
            line.SetAllSpeed(EquipmentAnimator.IdleSpeed);
            foreach (var n in line.Nodes) n.SetDimmed(false);
        }

        void OnScene(int index)
        {
            var seg = director.Segments[index];
            var proc = ProcessCatalog.Steps()[seg.StepIndex];
            var node = line.Find(proc.NodeId);
            line.SetAllSpeed(EquipmentAnimator.IdleSpeed);
            var mode = watchMode ? ViewMode.Detail : GameSession.ViewMode;
            if (mode == ViewMode.Overview && seg.Stage == null)
                line.SetAllSpeed(EquipmentAnimator.WorkSpeed);   // 전체 흐름: 라인 전체를 보며 지금 공정만 밝게
            var next = seg.IsMove ? line.Find(ProcessCatalog.Find(seg.MoveTo).NodeId) : null;
            foreach (var n in line.Nodes) n.SetDimmed(node != null && n != node && n != next);
            nowNode = seg.IsMove ? null : node;
            nowStep = proc;
            RefreshNodeWarnings();
            if (node != null)
            {
                var a = node.GetComponent<EquipmentAnimator>();
                if (a != null) a.Speed = EquipmentAnimator.WorkSpeed;
            }
            AimScene(seg, 0.7f);
            if (selectedKey != proc.Key) SelectProcess(proc.Key, false);
            // 옮기는 동안에는 비어 있는 앞 설비에 고른 표시(노란색)를 하지 않는다. 경고처럼 보인다
            if (selected != null) selected.SetSelected(!seg.IsMove);

            var zone = ProcessCatalog.Zone(proc.Def.Zone);
            var inZone = ProcessCatalog.OfZone(zone.Id);
            string counterText = $"{zone.Name} {inZone.FindIndex(x => x.Key == proc.Key) + 1} / {inZone.Count}";
            var info = SceneGuide.For(seg, GameSession.Level, id => line.Find(id)?.Title ?? "");
            hud.SetActions(info.Actions);
            hud.LightAction(SceneGuide.ActionAt(seg, 0f));
            var shown = Shown(seg);
            if (shown.Stage != null) counterText += $" · 단계 {shown.StageIndex + 1}/{shown.StageCount}";
            hud.SetTicks(watchMode
                ? DetailCatalog.For(proc.Key).Select((x, i) => (x.Title, i)).ToList()
                : inZone.Select(x => (x.Name, ProcessCatalog.Keys().IndexOf(x.Key))).ToList(), zone.Id);
            hud.SetScene(counterText, info.Title, info.Caption, Cards(proc), shown.Stage?.Cross != null);
        }

        /// <summary>옮기는 장면에서는 값 카드와 단면 그림을 앞 장면 것으로 둔다. 막대 높이가 바뀌지 않는다.</summary>
        Segment Shown(Segment seg)
        {
            int i = director.Segments.IndexOf(seg);
            return seg.IsMove && i > 0 ? director.Segments[i - 1] : seg;
        }

        /// <summary>장면에 맞춰 카메라 이동 (전체 흐름은 라인 전체, 아니면 설비·세부 단계).</summary>
        void AimScene(Segment seg, float duration)
        {
            var node = line.Find(ProcessCatalog.Steps()[seg.StepIndex].NodeId);
            var mode = watchMode ? ViewMode.Detail : GameSession.ViewMode;
            if ((mode == ViewMode.Overview && seg.Stage == null) || node == null)
            {
                if (playZone != null) AimZone(duration, playZone);
                else if (intro) cam.ShowAll(duration);
                else AimZone(duration, ProcessCatalog.Find(seg.MoveTo ?? seg.StepId).Def.Zone);
            }
            else if (seg.IsMove) AimNodes(new HashSet<string> { node.StepId, ProcessCatalog.Find(seg.MoveTo).NodeId }, duration);
            else
            {
                // 창과 아래 막대를 뺀 칸에서 작업 장면을 가운데에 놓는다.
                var center = LineMirror.Fit(node,seg.StepId,spec).Focus;
                float width = Mathf.Max(.1f,camComp.aspect*(1-cam.RightInsetFraction));
                float height = Mathf.Max(.1f,1-cam.BottomInsetFraction);
                cam.FocusOn(node.transform.TransformPoint(center),MachineSize(node,center,width,height),duration);
            }
        }

        /// <summary>설비 전체와 이름표가 들어가는 화면 넓이. 앞에서 내려다본 설비의 네 끝에 여유를 둔다.</summary>
        public static float MachineSize(EquipmentNode node, Vector3 center, float width, float height)
        {
            // 화면용 값
            const float margin = 1.10f, labelSpace = .32f;
            var box = node.LocalBox;
            float pitch = CameraController.Pitch*Mathf.Deg2Rad;
            float Project(Vector3 p) => p.y*Mathf.Cos(pitch)+p.z*Mathf.Sin(pitch);
            float x = box.extents.x+Mathf.Abs(center.x-box.center.x);
            float y = Mathf.Max(Project(box.max-center),Project(center-box.min));
            y = Mathf.Max(y,Project(Vector3.up*node.LabelHeight-center)+labelSpace);
            return margin*Mathf.Max(x/width,y/height);
        }

        StepResult ResultOf(string stepId) => GameSession.LastResult?.Steps.FirstOrDefault(x => x.StepId == stepId);

        List<(string, string, string)> Cards(ProcessStep p) =>
            ProductionHud.CardsFor(trial && watchResult != null ? watchResult.Steps.FirstOrDefault(x => x.StepId == p.EngineId) : ResultOf(p.EngineId), p.Key);

        void OnProductionFinished()
        {
            bool wasTrial = trial;
            string zone = playZone;
            StopDirector();
            if (selected != null) FocusNodeState(null);
            if (zone != null) SelectZone(zone);
            else if (zoneFocus != null) AimZone(0.6f);
            else cam.ShowAll(0.6f);
            if (wasTrial)
            {
                status.text = "내장 엔진 · 오프라인";
                return;
            }
            // 결과는 완성품 화면의 [결과 보기]를 눌러야 열린다 (IT-22)
            OpenFinished(true);
        }

        /// <summary>리스크가 보통 이상인 공정 이름표를 노랗게 (결과 공개 뒤).</summary>
        void RefreshNodeWarnings()
        {
            foreach (var kv in nodeLabels)
            {
                var sr = GameSession.RevealPending ? null : ResultOf(ProcessCatalog.EngineOfNode(kv.Key.StepId));
                bool warn = sr != null && sr.Risks.Any(x => x.Score >= 0.33);
                kv.Value.EnableInClassList("warn", warn);
                string name = kv.Key == nowNode && nowStep != null ? SceneGuide.NodeLabel(kv.Key.Title, nowStep) : kv.Key.Title;
                kv.Value.text = warn ? "! " + name : name;
            }
        }

        /// <summary>설비 확대 크기: 클릭 상자 반지름 기준.</summary>
        void FocusCamera(EquipmentNode node, float duration)
        {
            var box = node.LocalBox;
            float radius = Mathf.Max(1.2f, box.extents.magnitude);
            cam.FocusOn(node.transform.TransformPoint(box.center),
                CameraController.SizeForRadius(radius, camComp.aspect, cam.RightInsetFraction, cam.BottomInsetFraction), duration);
        }

        /// <summary>공정 확대 (R-32): 카메라 접근 · 다른 설비 흐리게.</summary>
        public void FocusNode(EquipmentNode node, float duration = 0.6f)
        {
            if (node == null) return;
            FocusNodeState(node);
            FocusCamera(node, duration);
        }

        void FocusNodeState(EquipmentNode node)
        {
            focused = node;
            foreach (var n in line.Nodes) n.SetDimmed(node != null && n != node);
            showAllBtn.style.display = node != null ? DisplayStyle.Flex : DisplayStyle.None;
        }

        /// <summary>전체 보기로 돌아가기.</summary>
        public void ExitFocus(bool animate)
        {
            if (trial) StopDirector();
            FocusNodeState(null);
            zoneFocus = null;
            zoneBar.Show(null, selectedKey);
            if (animate) cam.ShowAll(0.6f);
        }

        // ── 설비 선택 ───────────────────────────────────

        void TapWorld(Vector2 screen)
        {
            if (Producing && !watchMode || finished.Open) return;
            var ray = camComp.ScreenPointToRay(screen);
            if (Physics.Raycast(ray, out var hit, 500f))
            {
                var node = hit.collider.GetComponentInParent<EquipmentNode>();
                if (node != null) SelectNode(node.StepId, true);
            }
        }

        /// <summary>설비를 눌렀을 때: 그 설비가 하는 공정 (이미 그 설비의 공정을 보는 중이면 그대로).</summary>
        public void SelectNode(string nodeId, bool openConditions)
        {
            var now = ProcessCatalog.Find(selectedKey);
            var p = now != null && now.NodeId == nodeId ? now : ProcessCatalog.FirstOfNode(nodeId);
            if (p != null) SelectProcess(p.Key, openConditions);
        }

        public void SelectProcess(string key, bool openConditions)
        {
            var p = ProcessCatalog.Find(key);
            if (p == null) return;
            if (openConditions && watchMode && key != selectedKey) StopDirector();
            selectedKey = key;
            selectedNo = p.No;
            var node = line.Find(p.NodeId);
            if (selected != null) selected.SetSelected(false);
            selected = node;
            if (node != null) node.SetSelected(true);
            foreach (var kv in nodeLabels) kv.Value.EnableInClassList("selected", kv.Key == node);
            step.ShowProcess(p);
            learn.StepId = p.EngineId;
            if (openConditions && activeTab != "process" && activeTab != "learn") ShowTab("process");
            else if (activeTab == "learn") learn.Refresh();
            if (openConditions) zoneFocus = p.Def.Zone;
            zoneBar.Show(zoneFocus, key);
            if (openConditions && !Producing && node != null) FocusNode(node);
        }

        /// <summary>구간 탭 (R-50): 그 구간 설비로 확대하고 공정을 순서대로 나열한다. null이면 전체.</summary>
        public void SelectZone(string zone)
        {
            if (zone == null) { ExitFocus(true); return; }
            zoneFocus = zone;
            var now = ProcessCatalog.Find(selectedKey);
            if (now == null || now.Def.Zone != zone) SelectProcess(ProcessCatalog.OfZone(zone)[0].Key, false);
            zoneBar.Show(zone, selectedKey);
            focused = null;
            var ids = new HashSet<string>(ProcessCatalog.OfZone(zone).Select(x => x.NodeId));
            foreach (var n in line.Nodes) n.SetDimmed(!ids.Contains(n.StepId));
            showAllBtn.style.display = DisplayStyle.Flex;
            AimZone(0.6f);
        }

        /// <summary>구간 설비가 모두 들어오게 카메라를 맞춘다.</summary>
        void AimZone(float duration, string zone = null) =>
            AimNodes(new HashSet<string>(ProcessCatalog.OfZone(zone ?? zoneFocus).Select(x => x.NodeId)), duration);

        /// <summary>이 설비들이 모두 들어오게 카메라를 맞춘다.</summary>
        void AimNodes(HashSet<string> ids, float duration)
        {
            Vector3 right = cam.transform.right, up = cam.transform.up;
            float x0 = float.MaxValue, x1 = float.MinValue, y0 = float.MaxValue, y1 = float.MinValue;
            foreach (var n in line.Nodes.Where(n => ids.Contains(n.StepId)))
            {
                var p = n.transform.TransformPoint(n.LocalBox.center);
                float r = n.LocalBox.extents.magnitude * 0.8f, x = Vector3.Dot(p, right), y = Vector3.Dot(p, up);
                x0 = Mathf.Min(x0, x - r); x1 = Mathf.Max(x1, x + r);
                y0 = Mathf.Min(y0, y - r); y1 = Mathf.Max(y1, y + r);
            }
            if (x1 < x0) return;
            // 재생 중이 아니면 위쪽 구간 안내창 높이만큼 비켜 준다
            float top = 0f, full = lineHead.parent.resolvedStyle.height;
            if (!Producing && full > 1f && lineHead.resolvedStyle.height > 1f) top = Mathf.Clamp(lineHead.layout.yMax / full, 0f, 0.4f);
            float size = Mathf.Max((y1 - y0) * 0.56f / Mathf.Max(0.3f, 1f - cam.BottomInsetFraction - top),
                (x1 - x0) * 0.54f / (Mathf.Max(0.1f, camComp.aspect) * Mathf.Max(0.2f, 1f - cam.RightInsetFraction)));
            cam.FocusOn(right * (x0 + x1) * 0.5f + up * ((y0 + y1) * 0.5f + top * size), size, duration);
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
                name.RegisterCallback<ClickEvent>(_ => SelectNode(node.StepId, true));
                overlay.Add(name);
                nodeLabels[n] = name;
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
            if (workPanel.Visible) inset += (1f - inset) * workPanel.Fraction;   // 작업물 화면이 가리는 폭
            float aspect = camComp.aspect;
            if (Mathf.Abs(inset - cam.RightInsetFraction) > 0.01f || Mathf.Abs(aspect - fittedAspect) > 0.01f)
            {
                // 패널 폭이나 창 비율이 바뀌면 라인 전체가 다시 보이게 맞춘다
                cam.RightInsetFraction = inset;
                fittedAspect = aspect;
                if (Producing && director.Current != null) AimScene(director.Current, 0f);
                else if (focused != null) FocusCamera(focused, 0f);
                else if (zoneFocus != null) AimZone(0f);
                else cam.ResetView();
            }
            // 연출 막대가 가리는 아래 영역만큼 초점을 위로
            float lineH = root.Q("line-view").resolvedStyle.height;
            float hudH = hud.Visible ? hud.Root.resolvedStyle.height : 0f;
            float bottom = hud.Visible && lineH > 0 && !float.IsNaN(hudH) ? Mathf.Clamp((hudH + 20f) / lineH, 0f, 0.6f) : 0f;
            if (Mathf.Abs(bottom - cam.BottomInsetFraction) > 0.02f)
            {
                cam.BottomInsetFraction = bottom;
                if (Producing && director.Current != null) AimScene(director.Current, 0.3f);
            }
            if (director != null)
            {
                director.Tick(Time.deltaTime);
                if (director != null && director.Current != null)
                {
                    var seg = director.Current;
                    if (intro && (director.Index > 0 || director.Elapsed > IntroSeconds))
                    {
                        intro = false;
                        AimScene(seg, 0.9f);
                    }
                    hud.LightAction(SceneGuide.ActionAt(seg, director.SegmentProgress));
                    var vp = VisualFor(ProcessCatalog.Steps()[seg.StepIndex].EngineId);
                    string warning = vp.ShowDefect
                        ? $"! {SimLabels.Risk(vp.RiskId)} 리스크 {UiText.RiskLevelName(Risk.LevelOf(vp.RiskScore))} (경향)"
                        : null;
                    var shown = Shown(seg);
                    hud.Tick(director.Progress, director.Remaining, director.Paused, director.Speed,
                        watchMode ? seg.StageIndex : seg.StepIndex, shown.Stage?.Cross, vp, seg.IsMove ? 1f : director.SegmentProgress, shown.Stage?.Tag, warning);
                    DrawWorkpiece(seg, vp, float.IsNaN(hudH) ? 0f : hudH);
                }
            }
            finished.Tick(workpiece, Time.deltaTime);
            visualsTimer -= Time.deltaTime;
            if (visualsTimer <= 0f)
            {
                visualsTimer = 0.25f;
                if (trial) RefreshWatchSpec();
                else if (!Producing && activeTab == "process") step.Change.Refresh(step.Process);
                RefreshLineProduct();
            }
            // 쉬는 설비의 속은 창이 꺼져 있을 때 한 프레임에 한 대씩 채운다
            if (!Producing) line.PrepareRest(workpiece, VisualFor);
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (Producing) director.Skip();
                else if (finished.Open) CloseFinished(true);
                else if (focused != null || zoneFocus != null) ExitFocus(true);
                else SceneManager.LoadScene(MainMenuController.SceneName);
            }
            if (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame && Producing)
                director.Paused = !director.Paused;
        }

        void LateUpdate()
        {
            var panel = doc?.rootVisualElement?.panel;
            if (panel == null) return;
            takenLabels.Clear();
            // 제작 중인 설비의 이름표가 먼저 자리를 잡는다. 다른 이름표가 비켜 가고, 화면 밖으로 나가지 않는다.
            foreach (var kv in nodeLabels.OrderBy(x => x.Key == nowNode ? 0 : 1))
            {
                var p = WorldToPanel(panel, kv.Key.LabelAnchor, out bool visible);
                if (visible && kv.Key == nowNode) p = KeepInside(p, kv.Value);
                if (visible) p.y -= LiftOverTaken(kv.Value, p);
                Place(kv.Value, p, visible, 0f);
                // 미리보기 상자는 이름표 바로 위에 (이름을 가리지 않게)
                float nameH = float.IsNaN(kv.Value.resolvedStyle.height) ? 24f : kv.Value.resolvedStyle.height;
            }
            foreach (var (label, world) in zoneLabels)
            {
                var p = WorldToPanel(panel, world, out bool visible);
                Place(label, p, visible, 0f);
            }
        }

        /// <summary>설비 화면 변수: 지금 조건 + (보여줘도 되는) 결과의 리스크.</summary>
        VisualParams VisualFor(string stepId)
        {
            StepResult sr = null;
            if (trial && watchResult != null) return VisualParams.Current(stepId, watchResult.Steps.FirstOrDefault(x => x.StepId == stepId));
            if (!GameSession.RevealPending) sr = ResultOf(stepId);
            else if (Producing && director.Current != null)
            {
                // 연출 중엔 지금까지 만든 공정의 결과만
                int idx = ProcessCatalog.Steps().FindIndex(x => x.EngineId == stepId);
                if (idx >= 0 && idx <= director.Current.StepIndex) sr = ResultOf(stepId);
            }
            return VisualParams.Current(stepId, sr);
        }

        string productKey;

        /// <summary>형식·적층 방식·캔 규격이 바뀌면 쉬는 설비와 벨트 위 제품을 그 규격으로 바꾼다.</summary>
        async void RefreshLineProduct()
        {
            string key = GameSession.Request.StackingMethod + "|" + GameSession.CanSize;
            if (line == null || key == productKey) return;
            productKey = key;
            var req = GameSession.Clone(GameSession.Request);
            WorkpieceSpec product;
            try { product = WorkpieceSpec.From(await GameSession.Backend.Simulate(req), req); }
            catch (SimError) { product = new WorkpieceSpec { Method = req.StackingMethod }; }   // 계산할 수 없는 조건이면 대표 크기로
            if (line != null && productKey == key) line.SetProduct(key, product);
        }

        /// <summary>이름표(아래 가운데가 p)가 라인이 보이는 칸 안에 들어오게 옮긴다. 오른쪽 작업물 창은 뺀다.</summary>
        Vector2 KeepInside(Vector2 p, VisualElement e)
        {
            float w = e.resolvedStyle.width, h = e.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h) || overlay == null) return p;
            var area = doc.rootVisualElement.Q("line-view").worldBound;   // overlay는 위 막대까지 덮는다
            if (workPanel.Visible && workPanel.Root.worldBound.width > 1f) area.xMax = Mathf.Min(area.xMax, workPanel.Root.worldBound.xMin);
            return ClampLabel(p, w, h, area, 4f);
        }

        public static Vector2 ClampLabel(Vector2 p, float w, float h, Rect area, float gap)
        {
            p.x = Mathf.Max(area.xMin + gap + w * 0.5f, Mathf.Min(p.x, area.xMax - gap - w * 0.5f));
            p.y = Mathf.Max(p.y, area.yMin + gap + h);
            return p;
        }

        Vector2 WorldToPanel(IPanel panel, Vector3 world, out bool visible)
        {
            var s = camComp.WorldToScreenPoint(world);
            visible = s.z > 0;
            return UiKit.ScreenToPanel(panel, new Vector2(s.x, s.y));
        }

        readonly List<Rect> takenLabels = new List<Rect>();

        /// <summary>설비가 가까이 있으면 이름표가 겹친다. 먼저 놓인 이름표 위로 올릴 높이를 돌려준다.</summary>
        float LiftOverTaken(VisualElement e, Vector2 p)
        {
            float w = e.resolvedStyle.width, h = e.resolvedStyle.height;
            if (float.IsNaN(w) || float.IsNaN(h)) return 0f;
            var r = new Rect(p.x - w * 0.5f, p.y - h, w, h);
            float lift = LabelLift(r, takenLabels);
            r.y -= lift;
            takenLabels.Add(r);
            return lift;
        }

        /// <summary>겹치면 위로 올린다. 이미 올라간 이름표의 아래쪽에 살짝(높이의 0.4배까지) 걸린 것이면
        /// 한 칸 더 올리지 않고 조금 내린다 (윗줄 설비를 가리지 않게). 내린 값은 음수다.</summary>
        public static float LabelLift(Rect label, List<Rect> taken)
        {
            var r = label;
            for (int guard = 0; guard < 4; guard++)
            {
                bool hit = false;
                foreach (var q in taken)
                {
                    if (!q.Overlaps(r)) continue;
                    float under = q.yMax + 2f;
                    bool slip = r.y <= label.y && under - label.y <= label.height * 0.4f;
                    r.y = slip ? under : q.yMin - r.height - 2f;
                    hit = true;
                }
                if (!hit) break;
            }
            return label.y - r.y;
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
