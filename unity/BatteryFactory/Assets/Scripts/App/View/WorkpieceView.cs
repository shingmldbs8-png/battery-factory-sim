// 지금 만들어지는 물건(작업물)을 3D로 크게 보여주는 무대 (docs/design/08_cell_build_view.md R-37·R-38).
// 라인에서 멀리 떨어진 곳에 두고 전용 카메라로 RenderTexture에 그린다. 모습은 WorkpieceState 값으로 정해진다.
// 이 파일: 공통 부품·카메라. 전극 장면은 WorkpieceView.Electrode.cs, 조립·활성화·완성품은 WorkpieceView.Cell.cs
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed partial class WorkpieceView : MonoBehaviour
    {
        public static readonly Vector3 StagePosition = new Vector3(-500f, 0f, -500f);
        /// <summary>무대를 둘 자리 (전 → 후 그림용 무대는 따로 둔다).</summary>
        public Vector3 Stage = StagePosition;

        // ── 부품 도우미 ──────────────────────────────────

        /// <summary>모양·색을 매 프레임 바꿀 수 있는 부품 하나.</summary>
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        internal sealed class P
        {
            public Transform T;
            public Renderer R;
            static MaterialPropertyBlock mpb;

            public bool On
            {
                get => T.gameObject.activeSelf;
                set { if (T.gameObject.activeSelf != value) T.gameObject.SetActive(value); }
            }

            /// <summary>가운데 위치와 크기. 크기가 0에 가까우면 숨긴다.</summary>
            public P Put(Vector3 center, Vector3 size)
            {
                bool show = Mathf.Min(size.x, Mathf.Min(size.y, size.z)) > 0.0005f;
                On = show;
                if (!show) return this;
                T.localPosition = center;
                T.localScale = size;
                return this;
            }

            /// <summary>x0 ~ x1 구간에 바닥 높이 y, 두께 h, 폭 d인 판.</summary>
            public P Span(float x0, float x1, float y, float h, float z, float d) =>
                Put(new Vector3((x0 + x1) * 0.5f, y + h * 0.5f, z), new Vector3(x1 - x0, h, d));

            public P Rot(float x, float y, float z) { T.localRotation = Quaternion.Euler(x, y, z); return this; }

            public P Paint(Color c, float smooth = 0.25f, float metal = 0f)
            {
                if (mpb == null) mpb = new MaterialPropertyBlock();
                R.GetPropertyBlock(mpb);
                mpb.SetColor("_BaseColor", c);
                mpb.SetColor("_Color", c);
                mpb.SetFloat("_Smoothness", smooth);
                mpb.SetFloat("_Metallic", metal);
                R.SetPropertyBlock(mpb);
                return this;
            }

            public void Hide() => On = false;
        }

        static Material solid, glass, film, filmGlass;

        /// <summary>Resources/Materials의 재질 (ProjectSetup이 만든다). 빌드에서 반투명 셰이더가 빠지지 않게 에셋으로 둔다.</summary>
        public static Material Glass => glass != null ? glass : (glass = Resources.Load<Material>("Materials/WorkGlass"));
        public static Material Solid => solid != null ? solid : (solid = Resources.Load<Material>("Materials/WorkSolid"));
        static Material Film => film != null ? film : (film = Resources.Load<Material>("Materials/WorkFilm"));
        static Material FilmGlass => filmGlass != null ? filmGlass : (filmGlass = Resources.Load<Material>("Materials/WorkFilmGlass"));

        static P Make(Transform parent, PrimitiveType type, Color c, float smooth = 0.25f, float metal = 0f, bool transparent = false, int order = 0)
        {
            var go = GameObject.CreatePrimitive(type);
            FactoryLine.Kill(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            var p = new P { T = go.transform, R = go.GetComponent<Renderer>() };
            var mat = transparent ? Glass : Solid;
            if (mat != null) p.R.sharedMaterial = mat;
            p.R.sortingOrder = order;
            if (transparent) p.R.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            p.Paint(c, smooth, metal);
            return p;
        }

        static P Box(Transform t, Color c, float smooth = 0.25f, float metal = 0f) => Make(t, PrimitiveType.Cube, c, smooth, metal);
        static P Cyl(Transform t, Color c, float smooth = 0.25f, float metal = 0f) => Make(t, PrimitiveType.Cylinder, c, smooth, metal);
        static P Ball(Transform t, Color c, float smooth = 0.25f) => Make(t, PrimitiveType.Sphere, c, smooth);
        static P GlassBox(Transform t, Color c, int order = 10) => Make(t, PrimitiveType.Cube, c, 0.8f, 0f, true, order);
        static P GlassCyl(Transform t, Color c, int order = 10) => Make(t, PrimitiveType.Cylinder, c, 0.8f, 0f, true, order);

        static P[] Many(int n, System.Func<P> make)
        {
            var a = new P[n];
            for (int i = 0; i < n; i++) a[i] = make();
            return a;
        }

        static float Hash(float i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 4.1f) * 43758.5453f, 1f);
        static float Ease(float t) => CameraController.Ease(t);
        static float Phase(float t, float a, float b) => WorkpieceTimeline.Phase(t, a, b);
        /// <summary>0 → 1 → 0 (단계가 끝나면 도구가 물러난다).</summary>
        static float Bell(float t) => Mathf.Sin(Mathf.PI * Mathf.Clamp01(t));
        /// <summary>조건이 참일 때만 크기를 살린다.</summary>
        static Vector3 If(bool on, Vector3 size) => on ? size : Vector3.zero;

        // ── 색 ───────────────────────────────────────────

        static readonly Color Steel = new Color(0.62f, 0.66f, 0.70f);
        static readonly Color DarkSteel = new Color(0.26f, 0.29f, 0.33f);
        static readonly Color Table = new Color(0.36f, 0.40f, 0.46f);
        internal static readonly Color Alu = new Color(0.82f, 0.84f, 0.88f);
        internal static readonly Color Copper = new Color(0.86f, 0.52f, 0.30f);
        internal static readonly Color CathodeBlack = new Color(0.13f, 0.14f, 0.18f);
        internal static readonly Color AnodeGray = new Color(0.25f, 0.25f, 0.27f);
        static readonly Color CarbonBlack = new Color(0.03f, 0.03f, 0.04f);
        static readonly Color Binder = new Color(0.93f, 0.88f, 0.70f);
        static readonly Color Solvent = new Color(0.55f, 0.78f, 0.95f);
        static readonly Color Liquid = new Color(0.25f, 0.60f, 1.00f);
        internal static readonly Color Separator = new Color(0.95f, 0.95f, 0.97f);
        static readonly Color Gold = new Color(0.90f, 0.68f, 0.22f);
        internal static readonly Color PouchSilver = new Color(0.74f, 0.76f, 0.80f);
        static readonly Color Warn = new Color(1f, 0.75f, 0.15f);
        static readonly Color GlassTint = new Color(0.75f, 0.88f, 1f, 0.16f);
        static readonly Color ToolBlue = new Color(0.20f, 0.50f, 0.85f);

        static Color FoilOf(bool cat) => cat ? Alu : Copper;
        static Color CoatOf(bool cat) => cat ? CathodeBlack : AnodeGray;
        static Color WithAlpha(Color c, float a) => new Color(c.r, c.g, c.b, a);

        // ── 무대 ─────────────────────────────────────────

        Camera cam;
        RenderTexture target;
        Transform root;
        readonly Dictionary<string, Transform> groups = new Dictionary<string, Transform>();
        readonly Dictionary<string, System.Action<Transform>> lazy = new Dictionary<string, System.Action<Transform>>();
        string shownGroup, lastStep;
        bool built;

        /// <summary>작업물 시계 (일시정지하면 멈추고 배속을 따른다). 소용돌이·김처럼 반복되는 움직임에 쓴다.</summary>
        public float Clock { get; private set; }

        // 비추기는 이 묶음만 읽는다. 완성품과 꺼진 무대는 제외한다.
        public Transform ActiveGroup => Visible && shownGroup != null &&
            shownGroup != "finished" && shownGroup != "cylFinished" ? groups[shownGroup] : null;

        /// <summary>마지막에 그린 묶음. 창이 꺼져 있어도 읽을 수 있다 (쉬는 설비를 만들 때).</summary>
        public Transform ShownGroup => shownGroup != null ? groups[shownGroup] : null;

        public Camera Cam => cam;
        public RenderTexture Target => target;
        public WorkpieceState State { get; private set; }

        /// <summary>화면에 붙일 이름표 (무대 로컬 좌표).</summary>
        public readonly List<(string text, Vector3 pos)> Labels = new List<(string, Vector3)>();

        public bool Visible
        {
            get => root != null && root.gameObject.activeSelf;
            set
            {
                Ensure();
                root.gameObject.SetActive(value);
                cam.enabled = value && target != null;
            }
        }

        Transform Group(string name)
        {
            var g = new GameObject(name).transform;
            g.SetParent(root, false);
            groups[name] = g;
            g.gameObject.SetActive(false);
            return g;
        }

        /// <summary>확대 장면의 배경. 빈 배경을 재는 도구와 장면 조명이 이 색에 맞춰져 있다.</summary>
        static readonly Color StageBackdrop = new Color(0.17f, 0.20f, 0.25f);

        public void Ensure()
        {
            if (built) return;
            built = true;
            transform.position = Stage;
            root = new GameObject("작업물 무대").transform;
            root.SetParent(transform, false);
            var camGo = new GameObject("작업물 카메라");
            camGo.transform.SetParent(transform, false);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = StageBackdrop;
            cam.fieldOfView = 30f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 60f;
            cam.enabled = false;
            camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;

            // 원통형 묶음은 처음 보여줄 때 만든다 (파우치만 볼 때는 비용이 없게)
            lazy["cylinder"] = BuildCylinder;
            lazy["cylinderSeal"] = BuildCylinderSeal;
            lazy["cylCell"] = g => { EnsureCellShared(); BuildCylinderCell(g); };
            lazy["cylFinished"] = BuildCylinderFinished;

            BuildMixing(Group("mixing"));
            BuildCoating(Group("coating"));
            BuildPress(Group("rs"));
            lazy["nd"] = BuildNotch;
            lazy["stack"] = BuildStack;
            lazy["fold"] = BuildFold;
            lazy["cell"] = g => { EnsureCellShared(); BuildCell(g); };
            BuildFinished(Group("finished"));
            root.gameObject.SetActive(false);
        }

        /// <summary>화면 칸 크기에 맞춘 그림 (픽셀).</summary>
        public void Resize(int w, int h)
        {
            Ensure();
            w = Mathf.Clamp(w, 64, 2048);
            h = Mathf.Clamp(h, 64, 2048);
            if (target != null && target.width == w && target.height == h) return;
            ReleaseTarget();
            target = new RenderTexture(w, h, 24) { antiAliasing = QualitySettings.GetQualityLevel() == 0 ? 4 : 1, name = "작업물" };
            cam.targetTexture = target;
            cam.aspect = (float)w / h;
            cam.enabled = root.gameObject.activeSelf;
        }

        void ReleaseTarget()
        {
            if (target == null) return;
            if (cam != null) cam.targetTexture = null;
            target.Release();
            FactoryLine.Kill(target);
            target = null;
        }

        void OnDestroy()
        {
            ReleaseTarget();
            foreach (var m in new[] { upper, lower, bagUp, bagLow, fUp, fLow }) m?.Dispose();
            store?.Dispose();
            DisposePress();
            DisposeCylinder();
            DisposeCylinderScenes();
            DisposeCylinderSealScenes();
        }

        static string GroupOf(string stepId, bool cylinder)
        {
            switch (stepId)
            {
                case "cyl_tab":
                case "cyl_notch":
                case "cyl_wind":
                case "cyl_move":
                case "cyl_disc": return "cylinder";
            }
            if (CylinderTimeline.Owns(stepId)) return "cylinderSeal";
            switch (DetailCatalog.KindOf(stepId))
            {
                case "press":
                case "slit": return "rs";
                case "notching":
                case "vacuum_dry": return "nd";
                case "lami":
                case "stack":
                case "zfold":
                case "hotpress":
                case "tab_weld": return "stack";
                case "fold": return "fold";
                case "mixing":
                case "coating": return DetailCatalog.KindOf(stepId);
                default: return cylinder ? "cylCell" : "cell";
            }
        }

        /// <summary>무대용 빛과 반사를 쓰는 묶음 (13_visual_pilot.md, 원통형은 14_cylindrical.md).</summary>
        static bool StageLit(string group) => group == "mixing" || group == "coating" || group == "rs" ||
            group == "nd" || group == "stack" || group == "fold" || group == "cell" || group.StartsWith("cyl");

        bool Switch(string group)
        {
            if (shownGroup == group) return false;
            if (lazy.TryGetValue(group, out var build))
            {
                lazy.Remove(group);
                var g = Group(group);
                build(g);
                StageLook.BuildLights(g);
                StageLook.BindReflection(root, g);
            }
            foreach (var kv in groups) kv.Value.gameObject.SetActive(kv.Key == group);
            shownGroup = group;
            StageLook.Apply(cam, StageLit(group));
            return true;
        }

        /// <summary>장면을 그린다. dt는 배속·일시정지가 반영된 시간.</summary>
        /// <param name="poseTag">카메라 자세를 다른 단계 것으로 쓸 때 (전 → 후를 같은 각도로 비교).</param>
        public void Show(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v, float dt, string poseTag = null)
        {
            LabelsOnRight = false;
            Ensure();
            cam.backgroundColor = StageBackdrop;
            State = s;
            Clock += dt;
            Labels.Clear();
            string group = GroupOf(stepId, w.IsCylinder);
            bool cut = Switch(group);
            bool cat = !stepId.StartsWith("anode");
            string scene = group + (cat ? "" : "/anode");
            if (lastStep != scene) { cut = true; lastStep = scene; }
            switch (group)
            {
                case "mixing": DrawMixing(s.Electrode(cat), cat, tag, t, v); break;
                case "coating": DrawCoating(s.Electrode(cat), w, cat, tag, v); break;
                case "rs": DrawPress(s.Electrode(cat), w, cat, tag, v); break;
                case "nd": DrawNotch(s, w, tag, t, v); break;
                case "stack": DrawStack(s, w, w.Azs, tag, t, v); break;
                case "fold": DrawFold(s, w, tag); break;
                case "cylinder": DrawCylinder(s, w, stepId, tag, t, v); break;
                case "cylinderSeal": DrawCylinderSeal(s, w, stepId, tag, t, v); break;
                case "cylCell": DrawCylinderCell(s, w, DetailCatalog.KindOf(stepId), tag, t, v); break;
                default: DrawCell(s, w, DetailCatalog.KindOf(stepId), tag, t, v); break;
            }
            Aim(PoseOf(stepId, poseTag ?? tag, w), cut, Time.unscaledDeltaTime);
        }

        // ── 카메라 ───────────────────────────────────────

        internal struct Pose
        {
            public Vector3 Target;
            /// <summary>Wide: 이 가로세로 비율보다 칸이 좁으면 뒤로 물러난다. 옆으로 긴 장면은 크게 둔다.</summary>
            public float Yaw, Pitch, Dist, Wide;
            public Pose(float x, float y, float z, float yaw, float pitch, float dist, float wide = 1.2f)
            {
                Target = new Vector3(x, y, z);
                Yaw = yaw;
                Pitch = pitch;
                Dist = dist;
                Wide = wide;
            }
        }

        Pose pose;

        static Pose PoseOf(string stepId, string tag, WorkpieceSpec w)
        {
            switch (GroupOf(stepId, w.IsCylinder))
            {
                case "cylinder": return CylinderPose(stepId, tag, w);
                case "cylinderSeal": return CylinderSealPose(stepId, tag, w);
                case "cylCell": return CylinderCellPose(DetailCatalog.KindOf(stepId), tag);
            }
            float len = w.CellL * CellScale;
            float sheet = SheetLen(w) * 0.6f;
            switch (DetailCatalog.KindOf(stepId) + "/" + tag)
            {
                case "mixing/feed": return new Pose(.04f,1.91f,0,-16,12,7.45f);
                case "mixing/solvent":
                case "mixing/stir": return new Pose(0,1.96f,0,-14,11,7.1f);
                case "mixing/degas": return new Pose(-.12f,2.01f,0,-9,12,7.0f);
                case "mixing/discharge": return new Pose(.53f,1.69f,0,-12,12,7.8f);
                case "coating/unwind": return new Pose(0, 1.33f, 0, -10, 15, 8.55f);
                case "coating/die": return new Pose(-1.73f, 1.47f, 0, -24, 18, 4.65f);
                case "coating/dry": return new Pose(.12f, 1.4f, 0, -12, 13, 4.90f);
                case "coating/gauge": return new Pose(1.78f, 1.26f, 0, -13, 19, 4.5f);
                case "coating/rewind": return new Pose(1.5f, 1.19f, 0, -10, 17, 5.66f);
                case "press/feed": return new Pose(-.09f,1.28f,0,-14,17,8.55f);
                case "press/press": return new Pose(-.015f,1.32f,0,-10,8,8.42f);
                case "slit/slit": return new Pose(.19f,1.13f,0,-18,29,8.52f);
                case "slit/rewind": return new Pose(.01f,1.23f,0,11,21,8.62f);
                case "notching/feed": return new Pose(-1.92f,.04f,0,-12,32,4.70f+2.15f*sheet);
                case "notching/notch": return new Pose(-.72f,.31f,.07f,-12,30,4.61f+2.13f*sheet);
                case "notching/cut": return new Pose(-.7f,.52f,.07f,-20,27,6.3f+2.2f*sheet,1.3f);
                case "notching/transfer": return new Pose(.36f,.34f,.07f,-10,34,6.2f+1.53f*sheet,1.4f);
                case "vacuum_dry/dry": return new Pose(2.21f,.59f,.07f,-9,18,4.29f+1.53f*sheet);
                case "lami/lami": return new Pose(0,.24f,-.15f,-58,16,3.62f+1.45f*sheet);
                case "fold/lay":
                case "fold/fold":
                    float reach = (FoldUnits(w) - 1) * FoldPitch(w);
                    return new Pose(-reach*.5f,.43f,0,-12,25,3.25f+reach*.96f+sheet*.88f);
                case "hotpress/press": return new Pose(0,.42f+.064f*w.ShownCathodes,0,-18,10,3.48f+1.47f*sheet);
                case "tab_weld/gather":
                case "tab_weld/lead": return new Pose(0,.67f,0,-82,20,3.91f+1.59f*sheet);
                case "stack/stack": return new Pose(0,.98f,0,-18,14,4.66f+1.25f*sheet);
                case "zfold/fold":
                case "zfold/stack": return new Pose(0,1.09f,0,-16,12,5.44f+sheet);
                // 화면용 값. 앞쪽 탭과 주머니를 포함한 거리다.
                case "forming/form": return new Pose(-.17f,.39f,0,-36,16,3.34f+1.15f*len);
                case "insert_seal/insert": return new Pose(.12f,.67f,0,-31,32,3.48f+1.19f*len);
                case "insert_seal/seal": return new Pose(.13f,.33f,0,-27,44,2.86f+1.35f*len);
                case "filling/vacuum":
                case "filling/inject": return new Pose(.53f,.45f,-.04f,24,38,3.66f+1.19f*len);
                case "vacuum_seal/evacuate":
                case "vacuum_seal/close": return new Pose(.36f,.43f,0,22,42,3.37f+1.24f*len);
                case "wetting/shelve": return new Pose(-.55f*w.CellW*CellScale,-.10f,-.42f*len,-24,27,5.9f+1.9f*len,1.3f);
                case "wetting/wet": return new Pose(.24f,.16f,0,8,62,1.85f+1.69f*len);
                case "formation/load":
                    float rise = Mathf.Clamp01((CellThick(w)-.22f)/.38f);
                    return new Pose(.12f,.19f+.19f*rise,-.23f,-23,35+14*rise,3.45f+1.35f*len+.5f*rise);
                case "formation/charge": return new Pose(.06f,.81f,0,-7,18,7.56f,1.45f);
                case "cycling/discharge":
                case "cycling/recharge": return new Pose(.06f,1.45f,0,-6,12,7.94f,1.45f);
                case "hot_aging/shelve": return new Pose(-.45f*w.CellW*CellScale,.05f,-.42f*len,-24,22,6.0f+1.9f*len,1.3f);
                case "hot_aging/hot": return new Pose(-.45f*w.CellW*CellScale,.38f,0,-20,13,5.3f+1.05f*len,1.3f);
                case "rt_aging/move": return new Pose(.35f*w.CellW*CellScale,.25f,-.36f*len,-16,24,7.3f+1.9f*len,1.45f);
                case "rt_aging/age": return new Pose(-.3f*w.CellW*CellScale,.95f,0,-14,12,7.2f+.81f*len,1.35f);
                case "rt_aging/leave": return new Pose(-.3f*w.CellW*CellScale,.45f,-.36f*len,-18,21,6.9f+1.75f*len,1.35f);
                case "degassing/shut":
                case "degassing/open": return new Pose(.30f,1.02f,0,24,18,6.1f+1.0f*len);
                case "degassing/pump": return new Pose(.30f,.72f,0,26,22,4.7f+1.1f*len);
                case "degassing/degas":
                case "degassing/reseal": return new Pose(.32f,.43f,0,30,31,3.14f+1.19f*len);
                case "trimming/trim": return new Pose(.62f,.29f,0,26,34,3.31f+1.18f*len);
                case "trimming/edge": return new Pose(0,.20f,0,3,28,2.22f+1.08f*len);
                case "trimming/exit": return new Pose(-.55f*w.CellW*CellScale,.10f,0,8,34,3.6f+1.2f*len,1.3f);
                case "grading/grade": return new Pose(.08f,.29f,0,-23,37,2.82f+1.35f*len);
                case "inspection/check": return new Pose(.17f,.36f,-.07f,-16,41,3.24f+1.31f*len);
                default: return new Pose(0.35f, 0.3f, 0, 20, 36, 4.6f + len);
            }
        }

        void Aim(Pose p, bool snap, float dt)
        {
            float k = snap ? 1f : 1f - Mathf.Exp(-3.5f * Mathf.Min(dt, 0.1f));
            pose.Target = Vector3.Lerp(pose.Target, p.Target, k);
            pose.Yaw = Mathf.LerpAngle(pose.Yaw, p.Yaw, k);
            pose.Pitch = Mathf.Lerp(pose.Pitch, p.Pitch, k);
            pose.Dist = Mathf.Lerp(pose.Dist, p.Dist, k);
            pose.Wide = Mathf.Lerp(pose.Wide, p.Wide, k);
            // 칸이 세로로 길면 좌우가 잘리지 않게 물러난다
            float dist = pose.Dist * Mathf.Max(1f, pose.Wide / Mathf.Max(0.3f, cam.aspect));
            var rot = Quaternion.Euler(pose.Pitch, pose.Yaw + Mathf.Sin(Clock * 0.35f) * 3f, 0f);
            cam.transform.localRotation = rot;
            cam.transform.localPosition = pose.Target - rot * Vector3.forward * dist;
        }

        /// <summary>이름표 자리 (그림 안 0~1 좌표, 왼쪽 아래 원점).</summary>
        public Vector3 LabelViewport(Vector3 localPos) => cam.WorldToViewportPoint(transform.TransformPoint(localPos));
    }
}
