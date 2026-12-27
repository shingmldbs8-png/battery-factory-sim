// 확대 무대를 같은 각도·같은 진행률로 찍는다 (docs/design/13_visual_pilot.md ST-80).
// 명령줄: Unity.exe -batchmode -quit -projectPath … -executeMethod StageCapture.Run -shotDir <폴더>
using System;
using System.IO;
using BatteryFactory.App;
using BatteryFactory.Sim;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class StageCapture
{
    static readonly (string file, string step, string tag, float t, float wear)[] Shots =
    {
        ("slit", "cathode.slit", "slit", 0.75f, 0.2f),
        ("slit_burr", "cathode.slit", "slit", 1f, 0.8f),
        ("slit_anode", "anode.slit", "slit", 1f, 0.2f),
        ("rewind", "cathode.slit", "rewind", 0.6f, 0.2f),
        ("rewind_end", "cathode.slit", "rewind", 1f, 0.2f),
        ("press", "cathode.press", "press", 0.7f, 0.2f),
    };

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        int a = Array.IndexOf(args, "-shotDir");
        string dir = a >= 0 ? args[a + 1] : "Temp/shots";
        Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
        QualitySettings.SetQualityLevel(0, true);
        // 에디터 명령줄에서는 화면이 한 번도 돌지 않아 반사 프로브가 늦게 등록된다. 같은 이미지를 기본 반사로 걸어 둔다
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Resources.Load<Cubemap>("Stage/studio_env");
        GameSession.Backend.Initialize();
        var chain = ProcessCatalog.Keys();
        Debug.Log("공정 키: " + string.Join(", ", chain));
        Capture(dir, chain);
        // 모델 없이 기본 도형으로도 찍는다 (단계 비교, 모델 파일이 빠졌을 때 모습 확인)
        WorkModels.ForcePrimitives = true;
        Capture(dir + "/primitives", chain);
        WorkModels.ForcePrimitives = false;
        Debug.Log("촬영 완료: " + dir);
    }

    /// <summary>에셋 설정을 다시 하고 찍는다 (무늬·모델·조명 값을 고칠 때).</summary>
    public static void SetupAndRun()
    {
        StageSetup.Run();
        Run();
    }

    /// <summary>
    /// 원통형 장면을 단계마다 찍는다 (docs/design/14_cylindrical.md). 이름표 자리는 같은 이름의 .txt에 남긴다.
    /// 명령줄: -executeMethod StageCapture.RunCylinder -shotDir &lt;폴더&gt; [-shotSize 21700,4680,lami_stack] [-shotStep cyl_wind,cyl_bead] [-shotT 0.15,0.6,1] [-shotSet nd/sheet_size/L,nd/notching_method/die] [-shotView 992x944]
    /// 단계 이름 대신 finished(완성품), line(공장 라인), machine(조립·활성화 설비를 한 대씩), electrode(전극 설비를 한 대씩), cathode.coating 같은 전극 공정도 쓸 수 있다.
    /// </summary>
    public static void RunCylinder()
    {
        var args = Environment.GetCommandLineArgs();
        string Arg(string name, string fallback)
        {
            int a = Array.IndexOf(args, name);
            return a >= 0 && a + 1 < args.Length ? args[a + 1] : fallback;
        }
        string dir = Arg("-shotDir", "Temp/cylinder");
        var only = Arg("-shotStep", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
        var times = Array.ConvertAll(Arg("-shotT", "0.6").Split(','), x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture));
        bool Want(string id) => only.Length == 0 || Array.IndexOf(only, id) >= 0;
        Directory.CreateDirectory(dir);
        EditorSceneManager.OpenScene("Assets/Scenes/Factory.unity");
        QualitySettings.SetQualityLevel(0, true);
        RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
        RenderSettings.customReflectionTexture = Resources.Load<Cubemap>("Stage/studio_env");
        GameSession.Backend.Initialize();
        GameSession.Persist = false;
        // 게임 속 작업물 창은 992x944(제작)와 494x559(작동 과정 보기)라 촬영 기본값보다 좌우가 좁다
        var view = Array.ConvertAll(Arg("-shotView", "960x600").Split('x'), int.Parse);
        int count = 0;
        foreach (var size in Arg("-shotSize", "21700,4680").Split(','))
        {
            bool pouch = !char.IsDigit(size[0]);   // 규격 대신 lami_stack, azs, stack_fold를 적으면 파우치
            string method = pouch ? size : size.StartsWith("46") ? "winding_tabless" : "winding";
            GameSession.CellType = pouch ? "pouch" : "cylindrical";
            var request = new SimulateRequest { CellType = GameSession.CellType, StackingMethod = method };
            GameSession.Request = pouch ? request : request.With(method, "can_size", size);
            // 조건 바꿔 찍기: 공정/입력/값
            foreach (var set in Arg("-shotSet", "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var part = set.Split('/');
                GameSession.Request = GameSession.Request.With(part[0], part[1], part[2]);
            }
            var spec = WorkpieceSpec.From(GameSession.Backend.Simulate(GameSession.Request).Result, GameSession.Request);
            var chain = ProcessCatalog.Keys();
            var go = new GameObject("capture");
            var v = go.AddComponent<WorkpieceView>();
            v.Ensure();
            v.Resize(view[0], view[1]);
            v.Visible = true;
            var shot = Array.IndexOf(args, "-shotMirror") >= 0 ? new MirrorShot(method, view[0], view[1]) : null;
            for (int i = 0; i < chain.Count; i++)
            {
                // 전극 공정은 이름을 직접 적었을 때만 찍는다
                if (chain[i].Contains(".") && only.Length == 0 || !Want(chain[i])) continue;
                var vp = VisualParams.Current(ProcessCatalog.Find(chain[i]).EngineId);
                var stages = DetailCatalog.For(chain[i]);
                for (int k = 0; k < stages.Length; k++)
                    foreach (float t in times)
                    {
                        var state = WorkpieceTimeline.At(chain, i, k, t);
                        for (int f = 0; f < 40; f++) v.Show(state, spec, chain[i], stages[k].Tag, t, vp, 0.05f);
                        string file = Path.Combine(dir, $"{size}_{i:00}_{chain[i]}_{k}{stages[k].Tag}_{t:0.00}");
                        Save(v, file);
                        shot?.Save(v, spec, chain[i], file + "_line.png");
                        count++;
                    }
            }
            if (Want("finished"))
                foreach (float e in new[] { 0f, 0.5f, 1f })
                {
                    for (int f = 0; f < 3; f++) v.ShowFinished(spec, e, -35f, e > 0f ? 18f : 25f, 1f);
                    Save(v, Path.Combine(dir, $"{size}_90_finished_{e:0.0}"));
                    count++;
                }
            shot?.Close();
            UnityEngine.Object.DestroyImmediate(go);
            if (Want("line")) { Line(spec, Path.Combine(dir, size + "_99_line.png")); count++; }
            if (Want("machine")) count += Machines(spec, dir, size, false);
            if (only.Length > 0 && Want("electrode")) count += Machines(spec, dir, size, true);
        }
        Debug.Log($"원통형 촬영 완료: {count}장 → {dir}");
    }

    /// <summary>창과 같은 순간의 라인 설비를 게임의 공정 상세 시점으로 찍는다 (-shotMirror, 설계 20).</summary>
    sealed class MirrorShot
    {
        readonly FactoryLine line;
        readonly Camera cam;
        readonly RenderTexture rt;

        public MirrorShot(string method, int w, int h)
        {
            line = new GameObject("line").AddComponent<FactoryLine>();
            line.Build(method);
            cam = new GameObject("cam").AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.17f, 0.20f, 0.25f);
            cam.farClipPlane = 200f;
            cam.transform.rotation = Quaternion.Euler(CameraController.Pitch, CameraController.Yaw, 0);
            rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            cam.targetTexture = rt;
        }

        public void Save(WorkpieceView v, WorkpieceSpec spec, string id, string path)
        {
            line.MirrorWorkpiece(v, spec, id);
            var n = line.Find(ProcessCatalog.Find(id).NodeId);
            var focus = LineMirror.Fit(n, id, spec).Focus;
            cam.orthographicSize = FactoryController.MachineSize(n, focus, (float)rt.width / rt.height, 1f);
            cam.transform.position = n.transform.TransformPoint(focus) - cam.transform.forward * 60f;
            cam.Render();
            cam.Render();
            Write(rt, path);
        }

        public void Close()
        {
            cam.targetTexture = null;
            UnityEngine.Object.DestroyImmediate(cam.gameObject);
            UnityEngine.Object.DestroyImmediate(line.gameObject);
            rt.Release();
        }
    }

    static void Save(WorkpieceView v, string path)
    {
        v.Cam.Render();
        v.Cam.Render();
        Write(v.Target, path + ".png");
        File.WriteAllLines(path + ".txt", v.Labels.ConvertAll(l =>
        {
            var p = v.LabelViewport(l.pos);
            return FormattableString.Invariant($"{p.x:F4}\t{p.y:F4}\t{l.text}");
        }));
    }

    static void Write(RenderTexture rt, string path)
    {
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
        RenderTexture.active = old;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
    }

    /// <summary>설비마다 쉬는 모습까지 채운 라인.</summary>
    static FactoryLine Resting(WorkpieceSpec spec, WorkpieceView view)
    {
        var line = new GameObject("line").AddComponent<FactoryLine>();
        line.Build(spec.Method);
        line.SetProduct("촬영", spec);
        while (!line.Resting.Ready) line.PrepareRest(view, id => VisualParams.Current(id));
        return line;
    }

    /// <summary>공장 라인 전체를 게임 시점(아이소메트릭)으로 찍는다.</summary>
    static void Line(WorkpieceSpec spec, string path)
    {
        var view = new GameObject("stage").AddComponent<WorkpieceView>();
        var line = Resting(spec, view);
        var go = line.gameObject;
        var cg = new GameObject("cam");
        var cam = cg.AddComponent<Camera>();
        cam.orthographic = true;
        cam.orthographicSize = 11f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.17f, 0.20f, 0.25f);
        cam.farClipPlane = 200f;
        cam.transform.rotation = Quaternion.Euler(CameraController.Pitch, 45f, 0);
        cam.transform.position = line.Center() - cam.transform.forward * 60f;
        var rt = new RenderTexture(1800, 1100, 24);
        cam.targetTexture = rt;
        cam.Render();
        cam.Render();
        Write(rt, path);
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(cg);
        UnityEngine.Object.DestroyImmediate(view.gameObject);
        UnityEngine.Object.DestroyImmediate(go);
        rt.Release();
    }

    /// <summary>라인 설비를 공정 확대 시점으로 한 대씩 찍는다: 쉬는 모습과 첫 공정의 첫 순간을 비춘 모습(둘이 같아야 한다).</summary>
    static int Machines(WorkpieceSpec spec, string dir, string size, bool electrode)
    {
        var view = new GameObject("stage").AddComponent<WorkpieceView>();
        var line = Resting(spec, view);
        var go = line.gameObject;
        view.Resize(320, 200);
        view.Visible = true;
        var chain = ProcessCatalog.Keys(spec.Method);
        var cg = new GameObject("cam");
        var cam = cg.AddComponent<Camera>();
        cam.orthographic = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.17f, 0.20f, 0.25f);
        cam.farClipPlane = 200f;
        cam.transform.rotation = Quaternion.Euler(CameraController.Pitch, 45f, 0);
        var rt = new RenderTexture(960, 600, 24) { antiAliasing = 4 };
        cam.targetTexture = rt;
        int count = 0;
        for (int i = 0; i < line.Nodes.Count; i++)
        {
            var n = line.Nodes[i];
            if (n.StepId.Contains(".") != electrode) continue;
            var box = n.LocalBox;
            cam.orthographicSize = CameraController.SizeForRadius(Mathf.Max(1.2f, box.extents.magnitude), 1.6f, 0f);
            cam.transform.position = n.transform.TransformPoint(box.center) - cam.transform.forward * 60f;
            foreach (bool open in new[] { false, true })
            {
                int at = chain.FindIndex(k => ProcessCatalog.Find(k).NodeId == n.StepId);
                if (open)
                {
                    view.Show(WorkpieceTimeline.At(chain, at, 0, 0), spec, chain[at], DetailCatalog.For(chain[at])[0].Tag, 0, VisualParams.Current(ProcessCatalog.Find(chain[at]).EngineId), 0);
                    line.MirrorWorkpiece(view, spec, chain[at]);
                }
                else line.StopMirror();
                cam.Render();
                cam.Render();
                Write(rt, Path.Combine(dir, $"{size}_98_{i:00}_{n.StepId}_{(open ? "work" : "idle")}.png"));
                count++;
            }
        }
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(cg);
        UnityEngine.Object.DestroyImmediate(view.gameObject);
        UnityEngine.Object.DestroyImmediate(go);
        rt.Release();
        return count;
    }

    static void Capture(string dir, System.Collections.Generic.List<string> chain)
    {
        Directory.CreateDirectory(dir);
        foreach (var s in Shots)
        {
            int si = chain.FindIndex(k => k.StartsWith(s.step.Split('.')[0]) && DetailCatalog.KindOf(k) == DetailCatalog.KindOf(s.step));
            if (si < 0) { Debug.LogError("공정 없음: " + s.step); continue; }
            string id = chain[si];
            int ki = Array.FindIndex(DetailCatalog.For(id), x => x.Tag == s.tag);
            var go = new GameObject("capture");
            var v = go.AddComponent<WorkpieceView>();
            v.Ensure();
            v.Resize(1600, 1000);
            v.Visible = true;
            var state = WorkpieceTimeline.At(chain, si, ki, s.t);
            var vp = new VisualParams { Wear = s.wear, RiskScore = s.wear > 0.6f ? 0.8 : 0.0, RiskId = s.wear > 0.6f ? "burr" : null };
            for (int i = 0; i < 40; i++) v.Show(state, new WorkpieceSpec(), id, s.tag, s.t, vp, 0.05f);
            v.Cam.Render();
            v.Cam.Render();
            var old = RenderTexture.active;
            RenderTexture.active = v.Target;
            var tex = new Texture2D(v.Target.width, v.Target.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
            RenderTexture.active = old;
            File.WriteAllBytes(Path.Combine(dir, s.file + ".png"), tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            UnityEngine.Object.DestroyImmediate(go);
        }
    }
}
