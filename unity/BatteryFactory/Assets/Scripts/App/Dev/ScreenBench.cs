// 화면 점검 도구 (docs/design/13_visual_pilot.md ST-80~83). 명령줄에 -bench <폴더>를 줬을 때만 켜진다.
//   BatteryFactory.exe -screen-fullscreen 0 -screen-width 1600 -screen-height 1000 -bench C:/tmp/out [-benchsec 30] [-benchshots]
// 슬리팅 작동 과정 보기의 평균 fps를 bench.txt에 적고, -benchshots면 주요 화면을 모두 PNG로 남긴다.
//   [-benchsize 4680]  원통형 규격으로 점검한다 (없으면 파우치)
//   [-benchmethod azs]  파우치 적층 방식으로 점검한다 (lami_stack, stack_fold, azs)
//   [-benchstep cyl_wind]  평균 fps를 측정할 공정 (없으면 슬리팅, line이면 공장 전체 화면)
//   [-benchplay]  [제작]을 눌러 공정 상세를 4배속으로 끝까지 재생하고 결과·비교 화면을 찍는다 (14_cylindrical.md ST-90·91)
//   [-benchview overview]  제작 보기 방식 (overview, follow, detail. 없으면 detail)
//   [-benchmobile]  Windows에서 태블릿처럼 실행한다 (휴대용 화질, 큰 글자·버튼, 터치 안내 문구)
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
        bool shots, play;
        string size, step, method, view;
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
            string After(string key)
            {
                int k = Array.IndexOf(args, key);
                return k >= 0 && k + 1 < args.Length ? args[k + 1] : null;
            }
            b.size = After("-benchsize");
            b.step = After("-benchstep");
            b.method = After("-benchmethod");
            b.view = After("-benchview");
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
            if (play) yield return PlayAll(f);
            string slit = step ?? ProcessCatalog.Keys().Find(k => DetailCatalog.KindOf(k) == "slit");
            if (slit != "line")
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
            limit = t0 + 150f;
            while (f.Producing && Time.realtimeSinceStartup < limit)
            {
                yield return null;
                frames++;
                worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                if (d.Index >= 0 && d.Index < d.Segments.Count) seen.Add(d.Index);
            }
            float sec = Time.realtimeSinceStartup - t0;
            report.AppendLine($"전체 재생 {size ?? method ?? "파우치"}: {(f.Producing ? "시간 초과" : "완주")}, 단계 {seen.Count}/{d.Segments.Count}, {sec:F0}초, 평균 {frames / sec:F1} fps, 가장 느린 프레임 {worst * 1000f:F0} ms, 오류 {errors}개");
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
