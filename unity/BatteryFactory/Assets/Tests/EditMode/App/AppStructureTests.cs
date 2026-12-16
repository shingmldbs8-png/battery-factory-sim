// 화면 구조 EditMode 테스트.
// UT-13 LayoutController · UT-14 InputRouter(제스처 분류·휠/핀치 → 같은 Zoom) · UT-15 CameraController 클램프
// IT-12 배치 전환 후 모든 패널 유지 · IT-13 마우스·터치 시뮬레이션이 같은 이벤트
using System.Collections.Generic;
using System.Linq;
using BatteryFactory.App;
using BatteryFactory.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UIElements;

namespace BatteryFactory.App.Tests
{
    public class AppStructureTests
    {
        // ── UT-13 ──
        [Test]
        public void UT13_Layout_DecideByAspect()
        {
            Assert.AreEqual(ScreenLayout.Landscape, LayoutController.Decide(1920, 1080));
            Assert.AreEqual(ScreenLayout.Portrait, LayoutController.Decide(1080, 2340));
            Assert.AreEqual(ScreenLayout.Landscape, LayoutController.Decide(1000, 1000));
        }

        [Test]
        public void UT13_Layout_EventOncePerChange_AndClassSwap()
        {
            var root = new VisualElement();
            var lc = new LayoutController(root);
            int events = 0;
            lc.Changed += _ => events++;
            lc.Apply(1920, 1080);
            lc.Apply(1600, 900);
            Assert.AreEqual(1, events);
            Assert.IsTrue(root.ClassListContains(LayoutController.LandscapeClass));
            lc.Apply(900, 1600);
            lc.Apply(800, 1700);
            Assert.AreEqual(2, events);
            Assert.IsTrue(root.ClassListContains(LayoutController.PortraitClass));
            Assert.IsFalse(root.ClassListContains(LayoutController.LandscapeClass));
        }

        // ── UT-14 ──
        [Test]
        public void UT14_SmallMoveQuickRelease_IsTap()
        {
            var g = new GestureClassifier(96f);
            int taps = 0, drags = 0;
            g.Tap += _ => taps++;
            g.Drag += _ => drags++;
            g.Down(new Vector2(100, 100), 0f);
            g.Move(new Vector2(105, 103), 0.1f);
            g.Up(new Vector2(106, 104), 0.2f);
            Assert.AreEqual(1, taps);
            Assert.AreEqual(0, drags);
        }

        [Test]
        public void UT14_LargeMove_IsDrag_NotTap()
        {
            var g = new GestureClassifier(96f);
            int taps = 0;
            var total = Vector2.zero;
            g.Tap += _ => taps++;
            g.Drag += d => total += d;
            g.Down(new Vector2(100, 100), 0f);
            g.Move(new Vector2(130, 100), 0.1f);
            g.Move(new Vector2(160, 120), 0.15f);
            g.Up(new Vector2(160, 120), 0.2f);
            Assert.AreEqual(0, taps);
            Assert.Greater(total.magnitude, 20f);
        }

        [Test]
        public void UT14_SlowPress_IsNotTap_AndDoubleTap()
        {
            var g = new GestureClassifier(96f);
            int taps = 0, doubles = 0;
            g.Tap += _ => taps++;
            g.DoubleTap += _ => doubles++;
            g.Down(Vector2.zero, 0f);
            g.Up(Vector2.zero, 0.5f);
            Assert.AreEqual(0, taps, "0.3초 넘게 누르면 탭 아님");
            g.Down(Vector2.zero, 1f); g.Up(Vector2.zero, 1.1f);
            g.Down(Vector2.zero, 1.2f); g.Up(Vector2.zero, 1.3f);
            Assert.AreEqual(1, taps);
            Assert.AreEqual(1, doubles);
        }

        [Test]
        public void UT14_DpiScalesThreshold()
        {
            Assert.AreEqual(10f, new GestureClassifier(96f).TapDistance, 1e-4);
            Assert.AreEqual(40f, new GestureClassifier(384f).TapDistance, 1e-4);
            Assert.AreEqual(10f, new GestureClassifier(0f).TapDistance, 1e-4, "dpi 0이면 96으로");
        }

        [Test]
        public void UT14_IT13_WheelAndPinch_GiveSameZoomEvent()
        {
            var go = new GameObject("router");
            try
            {
                var r = go.AddComponent<InputRouter>();
                var got = new List<float>();
                r.OnZoom += (f, _) => got.Add(f);
                float wheel = InputRouter.WheelToZoom(120f);  // 휠 한 칸 (Windows 120 단위)
                float pinch = InputRouter.PinchToZoom(100f, 110f);
                r.EmitZoom(wheel, Vector2.zero);
                r.EmitZoom(pinch, Vector2.zero);
                Assert.AreEqual(2, got.Count);
                Assert.AreEqual(got[0], got[1], 1e-4, "휠 한 칸 = 손가락 10% 벌림 = 같은 확대 배율");
                Assert.AreEqual(InputRouter.WheelToZoom(1f), wheel, 1e-5, "120 단위와 1 단위 휠 같은 결과");
                Assert.Less(InputRouter.WheelToZoom(-120f), 1f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        // ── UT-15 ──
        [Test]
        public void UT15_Camera_ZoomAndFocusClamped()
        {
            Assert.AreEqual(3f, CameraController.ClampSize(0.5f, 3f, 16f));
            Assert.AreEqual(16f, CameraController.ClampSize(100f, 3f, 16f));
            var bounds = new Rect(-10, -5, 20, 10);
            var f = CameraController.ClampFocus(new Vector3(50, 3, -50), bounds);
            Assert.AreEqual(10f, f.x, 1e-5);
            Assert.AreEqual(-5f, f.z, 1e-5);
            Assert.AreEqual(0f, f.y, 1e-5);
        }

        [Test]
        public void UT15_Camera_PanAndZoomStayInBounds()
        {
            var go = new GameObject("cam", typeof(Camera));
            try
            {
                var cc = go.AddComponent<CameraController>();
                cc.Bounds = new Rect(-10, -5, 20, 10);
                cc.DefaultFocus = Vector3.zero;
                cc.ResetView();
                for (int i = 0; i < 50; i++) cc.Pan(new Vector2(500, 300));
                Assert.IsTrue(cc.Bounds.Contains(new Vector2(cc.Focus.x, cc.Focus.z)) ||
                              Mathf.Approximately(cc.Focus.x, cc.Bounds.xMin) || Mathf.Approximately(cc.Focus.x, cc.Bounds.xMax));
                Assert.That(cc.Focus.x, Is.InRange(cc.Bounds.xMin - 1e-4f, cc.Bounds.xMax + 1e-4f));
                Assert.That(cc.Focus.z, Is.InRange(cc.Bounds.yMin - 1e-4f, cc.Bounds.yMax + 1e-4f));
                for (int i = 0; i < 40; i++) cc.Zoom(1.5f, Vector2.zero);
                Assert.AreEqual(cc.MinSize, cc.Size, 1e-4);
                for (int i = 0; i < 40; i++) cc.Zoom(0.5f, Vector2.zero);
                Assert.AreEqual(cc.MaxSize, cc.Size, 1e-4);
                cc.ResetView();
                Assert.AreEqual(cc.DefaultSize, cc.Size, 1e-4);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Pan_FollowsDragDirection()
        {
            var rot = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
            // 오른쪽으로 끌면 초점은 화면 왼쪽(카메라 right 반대)으로 이동
            var d = CameraController.ScreenDeltaToGround(new Vector2(100, 0), 10f, 1000f, rot);
            var right = rot * Vector3.right; right.y = 0;
            Assert.Less(Vector3.Dot(d, right.normalized), 0f);
            Assert.AreEqual(0f, d.y, 1e-5);
        }

        // ── IT-12 ──
        [Test]
        public void IT12_LayoutSwitch_KeepsAllPanelsAndValues()
        {
            var app = new VisualElement();
            var host = new VisualElement();
            app.Add(host);
            var panels = new SidePanel[] { new ConditionPanel(), new ResultDashboard(), new ComparePanel(), new LearnPanel() };
            foreach (var p in panels) host.Add(p.Root);
            var slider = new Slider(0, 100) { value = 42 };
            panels[0].Root.Add(slider);

            var lc = new LayoutController(app);
            lc.Apply(1920, 1080);
            lc.Apply(1080, 1920);
            lc.Apply(1920, 1080);
            Assert.AreEqual(4, host.childCount);
            foreach (var p in panels) Assert.AreEqual(host, p.Root.parent);
            Assert.AreEqual(42f, slider.value);
        }

        // ── IT-13 설비 선택: 모든 설비가 화면에서 눌리는지 (아이소메트릭 카메라 레이캐스트) ──
        [Test]
        public void IT13_EveryEquipment_IsTappableFromIsoCamera()
        {
            var lineGo = new GameObject("line");
            var camGo = new GameObject("cam", typeof(Camera));
            try
            {
                var line = lineGo.AddComponent<FactoryLine>();
                foreach (var method in ProcessCatalog.Methods)
                {
                    line.Build(method);
                    Assert.AreEqual(15, line.Nodes.Count, method);
                    GameSession.Request = new SimulateRequest { StackingMethod = method };
                    CollectionAssert.AreEquivalent(ProcessCatalog.Steps().Select(x => x.NodeId).Distinct().ToList(), line.Nodes.Select(n => n.StepId).ToList(), "모든 공정에 설비가 있고 남는 설비가 없음");
                    var cam = camGo.GetComponent<Camera>();
                    var cc = camGo.GetComponent<CameraController>();
                    if (cc == null) cc = camGo.AddComponent<CameraController>();
                    camGo.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0f);
                    cam.orthographic = true;
                    cc.Bounds = line.WorldBounds();
                    cc.DefaultFocus = line.Center();
                    cc.FitWidth = FactoryLine.LineLength;
                    cc.ResetView();
                    Physics.SyncTransforms();
                    foreach (var n in line.Nodes)
                    {
                        var box = n.GetComponent<BoxCollider>();
                        Assert.IsNotNull(box, n.StepId);
                        Assert.Greater(Mathf.Min(box.size.x, box.size.z), 0.5f, n.StepId + " 클릭 상자가 너무 얇음");
                        var sp = cam.WorldToScreenPoint(n.transform.TransformPoint(box.center));
                        Assert.IsTrue(Physics.Raycast(cam.ScreenPointToRay(sp), out var hit, 500f), n.StepId + " 레이 빗나감");
                        Assert.AreEqual(n, hit.collider.GetComponentInParent<EquipmentNode>(), n.StepId);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(lineGo);
                Object.DestroyImmediate(camGo);
                GameSession.Request = new SimulateRequest();
            }
        }

        // ── 추천 세트: 초급에서 안 보이는 조건도 유지돼야 결과가 바뀜 ──
        [Test]
        public void Preset_KeepsHiddenConditions_InBeginner()
        {
            GameSession.Persist = false;
            try
            {
                GameSession.Level = Levels.Beginner;
                var preset = new Preset
                {
                    Id = "t", Name = "테스트",
                    Request = new SimulateRequest
                    {
                        Conditions = { ["cathode.mixing"] = new Dictionary<string, object> { ["conductive_pct"] = 2.0, ["binder_pct"] = 2.0 } },
                    },
                };
                GameSession.ApplyPreset(preset);
                Assert.AreEqual(2.0, GameSession.Request.Conditions["cathode.mixing"]["conductive_pct"]);
                Assert.AreEqual("t", GameSession.PresetId);
                GameSession.SetLevel(Levels.Intermediate);
                GameSession.SetLevel(Levels.Beginner);
                Assert.AreEqual(2.0, GameSession.Request.Conditions["cathode.mixing"]["binder_pct"], "난이도를 바꿔도 조건 유지");
                GameSession.SetValue("cathode.mixing", "mix_time_min", 90.0);
                Assert.IsNull(GameSession.PresetId, "직접 바꾸면 세트 표시 해제");
            }
            finally
            {
                GameSession.Request = new SimulateRequest();
                GameSession.PresetId = null;
                GameSession.Persist = true;
            }
        }

        // ── 양극재 선택: 조건 유지, 추천 세트를 눌러도 재료 유지, 저장 왕복 (R-49, UT-31) ──
        [Test]
        public void CathodeMaterial_KeptAcrossPresetLevelAndSave()
        {
            GameSession.Persist = false;
            var level = GameSession.Level;
            try
            {
                GameSession.Level = Levels.Advanced; // 충전 전압은 고급에서만 보인다
                var presets = GameSession.Backend.GetPresets("pouch").Result.Presets;
                GameSession.Request = new SimulateRequest { StackingMethod = "azs" }
                    .With("cathode.coating", "target_loading_mg_cm2", 24.0).With("formation", "cutoff_v", 4.15);
                GameSession.SetCathodeMaterial("lfp");
                Assert.AreEqual("lfp", GameSession.Cathode);
                Assert.AreEqual("azs", GameSession.Request.StackingMethod);
                Assert.AreEqual(24.0, GameSession.Request.Conditions["cathode.coating"]["target_loading_mg_cm2"]);
                Assert.IsFalse(GameSession.Request.Conditions.ContainsKey("formation"), "4.15 V는 LFP 범위 밖이라 기본값으로");
                var cut = GameSession.GetStepsSync().Steps.First(s => s.Id == "formation").Inputs.First(i => i.Name == "cutoff_v");
                Assert.AreEqual(3.6, cut.DefaultValue(), "조건 화면의 기본값도 LFP로");

                foreach (var p in presets)
                {
                    GameSession.ApplyPreset(p);
                    Assert.AreEqual("lfp", GameSession.Cathode, p.Id);
                    Assert.IsNotNull(GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result, p.Id);
                }
                // 세트를 쓰는 중에 재료를 되돌리면 같은 세트가 NMC811 값으로 다시 적용된다
                var last = presets.Last();
                GameSession.SetCathodeMaterial("nmc811");
                Assert.AreEqual(last.Id, GameSession.PresetId);
                Assert.IsNotNull(GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result);
            }
            finally
            {
                GameSession.Level = level;
                GameSession.Request = new SimulateRequest();
                GameSession.PresetId = null;
                GameSession.Persist = true;
            }
        }

        // ── 추천 세트를 눌러도 AZS가 라미·스택으로 돌아가지 않음 ──
        [Test]
        public void Preset_KeepsAzs_AndMovesSharedInputs()
        {
            GameSession.Persist = false;
            try
            {
                GameSession.Request = new SimulateRequest { StackingMethod = "azs" };
                var preset = new Preset
                {
                    Id = "t", Name = "테스트",
                    Request = new SimulateRequest
                    {
                        StackingMethod = "lami_stack",
                        Conditions = { ["lami_stack"] = new Dictionary<string, object> { ["n_layers"] = 24, ["lami_temp_c"] = 90.0 } },
                    },
                };
                GameSession.ApplyPreset(preset);
                Assert.AreEqual("azs", GameSession.Request.StackingMethod);
                Assert.IsFalse(GameSession.Request.Conditions.ContainsKey("lami_stack"));
                Assert.AreEqual(24, GameSession.Request.Conditions["azs"]["n_layers"]);
                Assert.IsFalse(GameSession.Request.Conditions["azs"].ContainsKey("lami_temp_c"), "라미 전용 조건은 옮기지 않음");
                var r = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                Assert.IsNotNull(r, "AZS + 세트 조건으로 제작 성공");
            }
            finally
            {
                GameSession.Request = new SimulateRequest();
                GameSession.PresetId = null;
                GameSession.Persist = true;
            }
        }

        // ── 화면 문구 ──
        [Test]
        public void UiText_ArrowsAndContentTopics()
        {
            Assert.AreEqual("↑", UiText.Arrow("up"));
            Assert.AreEqual("↓", UiText.Arrow("down"));
            Assert.AreEqual("→", UiText.Arrow("flat"));
            Assert.AreEqual("mixing", UiText.ContentTopic("anode.mixing"));
            Assert.AreEqual("rs", UiText.ContentTopic("cathode.rs"));
            Assert.AreEqual("formation_aging", UiText.ContentTopic("aging_degassing"));
            Assert.AreEqual("lami_stack", UiText.ContentTopic("lami_stack"));
            Assert.IsFalse(ResultDashboard.HigherIsBetter("perf.dcir_mohm"));
            Assert.IsFalse(ResultDashboard.HigherIsBetter("risk.leak"));
            Assert.IsTrue(ResultDashboard.HigherIsBetter("perf.wh_per_kg"));
            Assert.IsTrue(ResultDashboard.HigherIsBetter("perf.mean_voltage_v"));
        }

        [Test]
        public void ChainIds_FollowStackingMethod()
        {
            GameSession.Request = new SimulateRequest { StackingMethod = "azs" };
            var ids = GameSession.ChainIds();
            Assert.AreEqual(14, ids.Count);
            Assert.Contains("azs", ids);
            GameSession.Request = new SimulateRequest();
            Assert.Contains("lami_stack", GameSession.ChainIds());
        }
    }
}
