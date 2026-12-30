// 화면 점검 도구 (docs/design/13_visual_pilot.md ST-80~83). 명령줄에 -bench <폴더>를 줬을 때만 켜진다.
//   BatteryFactory.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 1000 -bench C:/tmp/out [-benchsec 30] [-benchshots]
// 슬리팅 작동 과정 보기의 평균 fps를 bench.txt에 적고, -benchshots면 주요 화면을 모두 PNG로 남긴다.
//   [-benchsize 4680]  원통형 규격으로 점검한다 (없으면 파우치)
//   [-benchmethod azs]  파우치 적층 방식으로 점검한다 (lami_stack, stack_fold, azs)
//   [-benchstep cyl_wind]  평균 fps를 측정할 공정 (없으면 슬리팅, line이면 공장 전체 화면)
//   [-benchplay]  [제작]을 눌러 공정 상세를 4배속으로 끝까지 재생하고 결과·비교 화면을 찍는다 (14_cylindrical.md ST-90·91)
//   [-benchview overview]  제작 보기 방식 (overview, follow, detail. 없으면 detail)
//   [-benchspec]  셀 설계 탭을 난이도·재료·한계별로 찍고, 막대를 움직일 때 반응 시간을 잰다 (21_cell_spec ST-161)
//   [-benchmobile]  Windows에서 태블릿처럼 실행한다 (휴대용 화질, 큰 글자·버튼, 터치 안내 문구)
//   [-benchtour activation]  제작 화면을 이 구간(electrode, assembly, activation)의 장면마다 멈춰 찍고, 이름표와 동작 이름 줄이 잘리는지 본다 (22_flow_match ST-164·166)
//   [-benchstep build]  제작을 1배속으로 재생하는 동안의 평균 fps를 잰다. -benchview로 보기, -benchtour로 시작 구간을 고른다 (ST-165)
// 저장(이어하기)은 건드리지 않는다.
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BatteryFactory.App
{
    public sealed class ScreenBench : MonoBehaviour
    {
        string dir;
        float seconds = 30f;
        bool shots, play, spec;
        string size, step, method, view, tour;
        int errors;
        readonly StringBuilder report = new StringBuilder();

        static bool WantMobile => !Application.isEditor && Array.IndexOf(Environment.GetCommandLineArgs(), "-benchmobile") >= 0;

        /// <summary>첫 화면이 글자 크기를 정하기 전에 켜야 한다.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ActAsTablet()
        {
            if (WantMobile) DeviceProfile.IsTouch = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            if (WantMobile) QualitySettings.SetQualityLevel(QualityChoice.Mobile, true);
            int i = Array.IndexOf(args, "-bench");
            if (i < 0 || i + 1 >= args.Length || Application.isEditor) return;
            var go = new GameObject("화면 점검");
            DontDestroyOnLoad(go);
            var b = go.AddComponent<ScreenBench>();
            b.dir = args[i + 1];
            b.shots = Array.IndexOf(args, "-benchshots") >= 0;
            b.play = Array.IndexOf(args, "-benchplay") >= 0;
            b.spec = Array.IndexOf(args, "-benchspec") >= 0;
            string After(string key)
            {
                int k = Array.IndexOf(args, key);
                return k >= 0 && k + 1 < args.Length ? args[k + 1] : null;
            }
            b.size = After("-benchsize");
            b.step = After("-benchstep");
            b.method = After("-benchmethod");
            b.view = After("-benchview");
            b.tour = After("-benchtour");
            GameSession.Persist = false;
            if (After("-benchsec") is string sec) float.TryParse(sec, NumberStyles.Float, CultureInfo.InvariantCulture, out b.seconds);
        }

        void OnEnable() => Application.logMessageReceived += OnLog;
        void OnDisable() => Application.logMessageReceived -= OnLog;

        void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Log || type == LogType.Warning) return;
            errors++;
            report.AppendLine("오류: " + text);
        }

        IEnumerator Start()
        {
            Directory.CreateDirectory(dir);
            yield return new WaitForSecondsRealtime(1.5f);
            if (shots) yield return Menu();
            if (GameSession.HasSave)
            {
                // 저장된 조건이 새 버전에서도 열리고 계산되는지 (읽기만 한다)
                bool ok = GameSession.Load();
                var r = GameSession.Backend.Simulate(GameSession.Clone(GameSession.Request)).Result;
                report.AppendLine($"저장 데이터: {(ok ? "열림" : "실패")}, {GameSession.CellType} {GameSession.Request.StackingMethod}, 용량 {r.Performance.Get("capacity_ah")?.Value:F2} Ah");
                GameSession.NewGame(Levels.Intermediate, "pouch");
            }
            if (size != null)
            {
                GameSession.NewGame(Levels.Intermediate, "cylindrical");
                GameSession.SetStacking(size.StartsWith("46") ? "winding_tabless" : "winding");
                GameSession.SetCanSize(size);
            }
            else if (method != null)
            {
                GameSession.NewGame(Levels.Intermediate, "pouch");
                GameSession.SetStacking(method);
            }
            SceneManager.LoadScene(FactoryController.SceneName);
            yield return null;
            yield return new WaitForSecondsRealtime(2f);
            var f = FindAnyObjectByType<FactoryController>();
            if (shots)
            {
                yield return Shot("01_factory");
                // 완성품 화면 (결과는 메모리에만 두고 저장하지 않는다)
                var req = GameSession.Clone(GameSession.Request);
                GameSession.LastResult = GameSession.Backend.Simulate(req).Result;
                GameSession.LastResultRequest = req;
                f.OpenFinished(false);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Shot("41_finished");
                f.CloseFinished(false);
                var keys = ProcessCatalog.Keys();
                for (int i = 0; i < keys.Count; i++)
                {
                    f.WatchStep(keys[i]);
                    yield return Settle(f, 0.65f);
                    yield return Shot($"{i + 2:00}_{keys[i].Replace('.', '_')}");
                }
                f.OpenSei();
                yield return new WaitForSecondsRealtime(2.5f);
                yield return Shot("40_sei");
            }
            if (spec) yield return SpecTour(f);
            if (play) yield return PlayAll(f);
            if (tour != null && step != "build") yield return Tour(f);
            string slit = step ?? ProcessCatalog.Keys().Find(k => DetailCatalog.KindOf(k) == "slit");
            if (slit == "build")
            {
                yield return Begin(f);
                f.Director.SetSpeed(1f);
                if (tour != null) f.Director.Jump(f.Director.Segments.FindIndex(s => ProcessCatalog.Find(s.StepId).Def.Zone == tour));
            }
            else if (slit != "line")
            {
                f.WatchStep(slit);
                f.Director.Paused = false;
            }
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(3f);
            int frames = 0;
            float t0 = Time.realtimeSinceStartup, worst = 0f;
            long tris = 0;
            while (Time.realtimeSinceStartup - t0 < seconds)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            }
            float sec = Time.realtimeSinceStartup - t0;
            if (slit == "line") yield return Shot("line");
            foreach (var mf in f.Workpiece.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh != null)
                    for (int k = 0; k < mf.sharedMesh.subMeshCount; k++) tris += mf.sharedMesh.GetIndexCount(k) / 3;
            var rt = f.Workpiece.Target;
            if (rt != null)
            {
                // 화면에 붙는 그림 그대로와, 같은 순간을 직접 한 번 그린 것 (효과가 빠졌는지 비교)
                Save(rt, "stage_live");
                f.Workpiece.Cam.Render();
                Save(rt, "stage_manual");
                var data = f.Workpiece.Cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
                report.AppendLine($"그림 표본 {rt.antiAliasing}, 형식 {rt.graphicsFormat}, 후처리 {data.renderPostProcessing}, MSAA 허용 {f.Workpiece.Cam.allowMSAA}, 품질 {QualitySettings.GetQualityLevel()}, 품질 MSAA {QualitySettings.antiAliasing}");
            }
            report.Insert(0, $"공정 {slit}\n평균 {frames / sec:F1} fps ({frames}프레임 / {sec:F1}초), 가장 느린 프레임 {worst * 1000f:F0} ms\n"
                + $"창 {Screen.width}x{Screen.height}, 작업물 그림 {(rt != null ? rt.width + "x" + rt.height : "없음")}, 무대 삼각형 {tris}\n"
                + $"{SystemInfo.graphicsDeviceName}, {SystemInfo.graphicsDeviceType}, 색 공간 {QualitySettings.activeColorSpace}\n오류 {errors}개\n");
            File.WriteAllText(Path.Combine(dir, "bench.txt"), report.ToString());
            Application.Quit();
        }

        /// <summary>셀 설계 탭: 경우마다 위에서 아래까지 넘기며 찍고, 막대 반응 시간을 잰다.</summary>
        IEnumerator SpecTour(FactoryController f)
        {
            bool cylinder = GameSession.CellType == "cylindrical";
            foreach (var level in new[] { Levels.Beginner, Levels.Intermediate, Levels.Advanced })
            {
                GameSession.SetLevel(level);
                GameSession.ResetSpec();
                yield return Pages($"60_{level}_base", level == Levels.Intermediate ? 1 : 0);
                f.SpecTab.Set("upper_v", 4.1);
                yield return Pages($"61_{level}_4.1V", 1);
                f.SpecTab.OpenAll(true);
                yield return Pages($"61_{level}_4.1V_open", 9);
                f.SpecTab.OpenAll(false);
            }
            GameSession.SetLevel(Levels.Intermediate);
            GameSession.ResetSpec();
            f.SpecTab.Set("upper_v", 4.0);
            f.SpecTab.Set("wh_l", GameSession.Design.Ranges.WhL[1]);
            f.SpecTab.Set("upper_v", 3.9);
            yield return Pages("62_limit", 2);
            GameSession.SetCathodeMaterial("lfp");
            yield return Pages("63_lfp", 1);
            GameSession.SetCathodeMaterial("nmc811");
            GameSession.ResetSpec();
            yield return null;

            // 막대를 끄는 동안: 계산 + 화면 다시 그리기까지 한 프레임에 걸린 시간
            string knob = cylinder ? "wh_l" : "wh";
            var r = cylinder ? GameSession.Design.Ranges.WhL : GameSession.Design.Ranges.Wh;
            double lo = r[0], hi = r[1];
            float worst = 0f, sum = 0f;
            const int n = 40;
            for (int i = 0; i < n; i++)
            {
                float t0 = Time.realtimeSinceStartup;
                f.SpecTab.Set(knob, lo + (hi - lo) * (i + 0.5) / n);
                yield return null;
                yield return new WaitForEndOfFrame();
                float ms = (Time.realtimeSinceStartup - t0) * 1000f;
                worst = Mathf.Max(worst, ms);
                sum += ms;
                yield return null;
            }
            report.AppendLine($"막대 반응 ({knob} {n}번): 평균 {sum / n:F0} ms, 최대 {worst:F0} ms, 오류 {errors}개");

            // 손으로 끄는 것처럼 매 프레임 막대를 움직이며 5초 동안의 프레임 (수직 동기 끔)
            var slider = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Slider>(f.SpecTab.Root, "knob-" + knob);
            int sync = QualitySettings.vSyncCount, cap = Application.targetFrameRate, frames = 0;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(1f);
            float start = Time.realtimeSinceStartup, slow = 0f;
            while (Time.realtimeSinceStartup - start < 5f)
            {
                slider.value = Mathf.Lerp(slider.lowValue, slider.highValue, Mathf.PingPong((Time.realtimeSinceStartup - start) / 2.5f, 1f));
                yield return null;
                frames++;
                slow = Mathf.Max(slow, Time.unscaledDeltaTime);
            }
            report.AppendLine($"막대를 계속 끄는 동안: 평균 {frames / (Time.realtimeSinceStartup - start):F1} fps, 가장 느린 프레임 {slow * 1000f:F0} ms");
            QualitySettings.vSyncCount = sync;
            Application.targetFrameRate = cap;
            GameSession.ResetSpec();
        }

        /// <summary>오른쪽 패널을 한 화면씩 내리며 찍는다 (max 장까지. 0이면 첫 화면만).</summary>
        IEnumerator Pages(string name, int max)
        {
            var root = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
            var scroll = UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.ScrollView>(root, "side-scroll");
            scroll.scrollOffset = Vector2.zero;
            yield return new WaitForSecondsRealtime(0.4f);
            for (int i = 0; ; i++)
            {
                yield return Shot($"{name}_{i + 1}");
                float page = scroll.contentViewport.layout.height * 0.92f, end = scroll.contentContainer.layout.height - scroll.contentViewport.layout.height;
                if (i >= max || scroll.scrollOffset.y >= end - 1f) break;
                scroll.scrollOffset = new Vector2(0f, Mathf.Min(end, scroll.scrollOffset.y + page));
                yield return new WaitForSecondsRealtime(0.25f);
            }
            scroll.scrollOffset = Vector2.zero;
        }

        IEnumerator Begin(FactoryController f)
        {
            GameSession.ViewMode = Enum.TryParse(view, true, out ViewMode mode) ? mode : ViewMode.Detail;
            f.Build();
            float limit = Time.realtimeSinceStartup + 10f;
            while (!f.Producing && Time.realtimeSinceStartup < limit) yield return null;
        }

        /// <summary>한 구간의 동작마다 멈춰 찍는다.</summary>
        IEnumerator Tour(FactoryController f)
        {
            yield return Begin(f);
            var d = f.Director;
            var root = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
            int cut = 0, count = 0;
            for (int k = 0; k < d.Segments.Count; k++)
            {
                var seg = d.Segments[k];
                if (ProcessCatalog.Find(seg.MoveTo ?? seg.StepId).Def.Zone != tour) continue;
                var stages = DetailCatalog.For(seg.StepId);
                int acts = seg.Parts == null ? 1 : seg.Parts.Length;
                for (int a = 0; a < acts; a++)
                {
                    float at = 0.55f;
                    if (seg.Parts != null)
                    {
                        float before = 0f;
                        for (int i = 0; i < a; i++) before += seg.Parts[i];
                        at = (before + seg.Parts[a] * 0.55f) / seg.Duration;
                    }
                    if (a == 0) d.Jump(k);
                    d.Paused = false;
                    d.SetSpeed(2f);
                    float guard = Time.realtimeSinceStartup + 12f;
                    while (d.Index == k && d.SegmentProgress < at && Time.realtimeSinceStartup < guard) yield return null;
                    d.Paused = true;
                    yield return new WaitForSecondsRealtime(0.75f);
                    string tag = seg.IsMove ? "move_" + seg.MoveTo : (seg.Stage ?? stages[a]).Tag;
                    string bad = Clipped(root);
                    if (bad != null) { cut++; report.AppendLine($"잘림 {seg.StepId}/{tag}: {bad}"); }
                    string wrong = f.SceneMismatch();
                    if (wrong != null) { cut++; report.AppendLine("설명과 다름 " + wrong); }
                    yield return Shot($"{count++:00}_{seg.StepId.Replace('.', '_')}_{tag}");
                }
            }
            report.AppendLine($"장면 {count}개, 잘리거나 다른 장면 {cut}개");
            d.Paused = false;
            d.Skip();
            yield return null;
            f.CloseFinished(false);
        }

        /// <summary>동작 이름 줄이 막대 밖으로 나가거나, 제작 중인 설비의 이름표가 화면이나 옆 창에 가리면 그 이름.</summary>
        static string Clipped(UnityEngine.UIElements.VisualElement root)
        {
            var hud = UnityEngine.UIElements.UQueryExtensions.Q(root, className: "prod-hud").worldBound;
            var line = UnityEngine.UIElements.UQueryExtensions.Q(root, "line-view").worldBound;
            foreach (var l in UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(root, className: "prod-action").ToList())
            {
                var b = l.worldBound;
                if (b.width < 1f || b.xMin < hud.xMin || b.xMax > hud.xMax || b.yMin < hud.yMin || b.yMax > hud.yMax) return "동작 이름 " + l.text;
            }
            var names = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Label>(root, className: "node-label").ToList();
            var now = names.Find(x => x.text.Contains(" · "));
            if (now == null) return null;
            var n = now.worldBound;
            if (n.xMin < line.xMin || n.xMax > line.xMax || n.yMin < line.yMin) return "이름표 화면 밖 " + now.text;
            if (n.Overlaps(hud)) return "이름표가 막대에 가림 " + now.text;
            foreach (var x in names)
                if (x != now && x.resolvedStyle.visibility == UnityEngine.UIElements.Visibility.Visible && x.worldBound.Overlaps(n)) return now.text + " 겹침 " + x.text;
            return null;
        }

        /// <summary>제작을 처음부터 끝까지 재생한다. 끝나면 완성품, 결과, 파우치와의 비교 화면을 찍는다.</summary>
        IEnumerator PlayAll(FactoryController f)
        {
            GameSession.ViewMode = Enum.TryParse(view, true, out ViewMode mode) ? mode : ViewMode.Detail;
            f.Build();
            float limit = Time.realtimeSinceStartup + 10f;
            while (!f.Producing && Time.realtimeSinceStartup < limit) yield return null;
            var d = f.Director;
            d.SetSpeed(4f);
            int frames = 0, last = d.Index;
            float t0 = Time.realtimeSinceStartup, worst = 0f;
            var seen = new System.Collections.Generic.HashSet<int> { last };
            var wrong = new System.Collections.Generic.HashSet<string>();
            limit = t0 + 150f;
            while (f.Producing && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (d.Index >= 0 && d.Index < d.Segments.Count) seen.Add(d.Index);
                string bad = f.SceneMismatch();
                if (bad != null) wrong.Add(bad);
            }
            float sec = Time.realtimeSinceStartup - t0;
            report.AppendLine($"전체 재생 {size ?? method ?? "파우치"}: {(f.Producing ? "시간 초과" : "완주")}, 단계 {seen.Count}/{d.Segments.Count}, {sec:F0}초, 평균 {frames / sec:F1} fps, 가장 느린 프레임 {worst * 1000f:F0} ms, 오류 {errors}개, 설명과 다른 순간 {wrong.Count}개");
            foreach (var x in wrong) report.AppendLine("  " + x);
            yield return new WaitForSecondsRealtime(2f);
            yield return Shot("50_built");
            f.CloseFinished(true);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("51_result");
            GameSession.PinnedA = new SimulateRequest { CellType = "pouch", Level = GameSession.Level, StackingMethod = ProcessCatalog.MethodsOf("pouch")[0] };
            f.ShowTab("compare");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("52_compare_pouch");
            GameSession.PinnedA = new SimulateRequest { CellType = "cylindrical", Level = GameSession.Level, StackingMethod = "winding" };
            f.ShowTab("compare");
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Shot("53_compare_21700");
            GameSession.PinnedA = null;
        }

        /// <summary>핵심 단계(가운데)까지 넘겨 진행률이 at이 되면 멈춘다. 전후 비교가 되게 늘 같은 순간에 찍는다.</summary>
        static IEnumerator Settle(FactoryController f, float at)
        {
            var d = f.Director;
            if (d == null) yield break;
            int k = d.Segments.Count / 2;
            if (k > 0) d.Jump(k);
            float guard = Time.realtimeSinceStartup + 12f;
            while (d.SegmentProgress < at && d.Index == k && Time.realtimeSinceStartup < guard) yield return null;
            d.Paused = true;
            yield return new WaitForSecondsRealtime(0.4f);
        }

        void Save(RenderTexture rt, string name)
        {
            var old = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Destroy(tex);
        }

        /// <summary>시작 화면에서 난이도와 셀 형식을 차례로 골라 보고, 버튼 자리가 움직이는지 잰다.</summary>
        IEnumerator Menu()
        {
            yield return Shot("00_menu");
            var root = FindAnyObjectByType<UnityEngine.UIElements.UIDocument>().rootVisualElement;
            var buttons = UnityEngine.UIElements.UQueryExtensions.Query<UnityEngine.UIElements.Button>(root, className: "seg-btn").ToList();
            var home = buttons.ConvertAll(b => b.worldBound);
            float moved = 0f;
            foreach (var b in buttons)
            {
                if (!b.enabledSelf) continue;
                using (var e = UnityEngine.UIElements.NavigationSubmitEvent.GetPooled()) { e.target = b; b.SendEvent(e); }
                yield return new WaitForSecondsRealtime(0.3f);
                for (int i = 0; i < buttons.Count; i++)
                    moved = Mathf.Max(moved, Mathf.Abs(buttons[i].worldBound.x - home[i].x), Mathf.Abs(buttons[i].worldBound.width - home[i].width));
                yield return Shot("00_menu_" + b.userData);
            }
            report.AppendLine($"시작 화면: 고를 때 버튼이 움직인 거리 최대 {moved:F2}px");
        }

        IEnumerator Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name + ".png"));
            yield return null;
            yield return null;
        }
    }
}
