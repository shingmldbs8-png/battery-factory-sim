// 설비 하나 (공정 하나에 대응). 클릭하면 조건 패널이 이 공정을 보여준다.
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class EquipmentNode : MonoBehaviour
    {
        public string StepId;
        public string Title;

        /// <summary>설비 이름표를 띄울 높이 (로컬).</summary>
        public float LabelHeight = 2.5f;

        readonly List<(Renderer r, Color baseColor)> parts = new List<(Renderer, Color)>();
        static MaterialPropertyBlock mpb;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int ColorId = Shader.PropertyToID("_Color");

        // 외함을 먼저 조립한다. 그 뒤에 붙이는 도구와 제품은 켜진 상태를 따로 보존한다.
        int firstTool, firstChild;
        readonly List<Renderer> hidden = new List<Renderer>();
        readonly HashSet<Renderer> doors = new HashSet<Renderer>();
        public Bounds Interior { get; private set; }

        internal void BeginTools(float left, float right, float deck, float ceiling, float front, float back)
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(left,deck,front), new Vector3(right,ceiling,back));
            Interior = box;
            firstTool = parts.Count;
            firstChild = transform.childCount;
        }

        internal void KeepDoor(Transform door) => doors.Add(door.GetComponent<Renderer>());

        internal void ShowTools(bool show)
        {
            if (show)
            {
                foreach (var r in hidden) if (r != null) r.enabled = true;
                hidden.Clear();
                return;
            }
            for (int i = firstTool; i < parts.Count; i++)
            {
                var r = parts[i].r;
                if (r == null || !r.enabled || doors.Contains(r)) continue;
                hidden.Add(r);
                r.enabled = false;
            }
        }

        // 화면용 값. 전극 도구의 기존 좌표와 축 관계는 그대로 두고 묶음 전체를 줄인다.
        internal void FitTools(float left, float right, float floor, float top)
        {
            var root = new GameObject("Tools").transform;
            root.SetParent(transform,false);
            while (transform.GetChild(firstChild) != root)
                transform.GetChild(firstChild).SetParent(root,false);
            float scale = Mathf.Min(1, Mathf.Min(Interior.size.x/(right-left),Interior.size.y/(top-floor)));
            root.localScale = Vector3.one*scale;
            root.localPosition = new Vector3(Interior.center.x-scale*(left+right)/2,
                Interior.min.y-scale*floor, Interior.center.z);
        }

        public bool Selected { get; private set; }
        public Vector3 LabelAnchor => transform.position + Vector3.up * LabelHeight;

        public void Register(Renderer r, Color c)
        {
            parts.Add((r, c));
            Paint(r, c);
        }

        /// <summary>모든 부품을 감싸는 클릭 영역을 만든다.</summary>
        public void BuildCollider()
        {
            if (parts.Count == 0) return;
            // 설비가 라인과 함께 돌아가 있으므로 부품 메시 꼭짓점을 설비 로컬 좌표로 모아 상자를 만든다
            bool first = true;
            var local = new Bounds();
            foreach (var (r, _) in parts)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mb = mf.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = mb.center + Vector3.Scale(mb.extents,
                        new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    if (first) { local = new Bounds(p, Vector3.zero); first = false; }
                    else local.Encapsulate(p);
                }
            }
            var box = gameObject.GetComponent<BoxCollider>();
            if (box == null) box = gameObject.AddComponent<BoxCollider>();
            box.center = local.center;
            box.size = local.size + Vector3.one * 0.2f;
            LabelHeight = local.max.y + 0.6f;
        }

        public bool Dimmed { get; private set; }

        // ── 속 보기 (08_cell_build_view R-39): 덮개를 반투명하게 ──

        readonly Dictionary<Renderer, Material> covers = new Dictionary<Renderer, Material>();
        const float CoverAlpha = 0.22f;

        /// <summary>속을 볼 때 반투명해질 덮개 부품.</summary>
        public void AddCover(Transform t)
        {
            var r = t.GetComponent<Renderer>();
            covers[r] = r.sharedMaterial;
        }

        public int CoverCount => covers.Count;
        public bool Opened { get; private set; }

        /// <summary>제작 연출 중인 설비: 덮개를 반투명하게, 선택 노란색은 끄고 원래 색으로.</summary>
        public void SetOpened(bool on)
        {
            if (Opened == on) return;
            Opened = on;
            foreach (var kv in covers)
            {
                if (kv.Key == null) continue;
                var glass = WorkpieceView.Glass;
                kv.Key.sharedMaterial = on && glass != null ? glass : kv.Value;
                kv.Key.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
            }
            Repaint();
        }

        public void SetSelected(bool on)
        {
            Selected = on;
            Repaint();
        }

        /// <summary>공정 확대 중 다른 설비를 흐리게.</summary>
        public void SetDimmed(bool on)
        {
            if (Dimmed == on) return;
            Dimmed = on;
            Repaint();
        }

        /// <summary>조건에 따라 부품 기본색을 바꾼다 (히터 온도 등).</summary>
        public void SetPartColor(Renderer r, Color c)
        {
            for (int i = 0; i < parts.Count; i++)
                if (parts[i].r == r) parts[i] = (r, c);
            Paint(r, Tone(r, c));
        }

        static readonly Color DimColor = new Color(0.45f, 0.47f, 0.5f);

        Color Shade(Color c)
        {
            if (Selected && !Opened) c = Color.Lerp(c, new Color(1f, 0.85f, 0.3f), 0.55f);
            if (Dimmed) c = Color.Lerp(c, DimColor, 0.7f);
            return c;
        }

        Color Tone(Renderer r, Color c)
        {
            c = Shade(c);
            if (Opened && covers.ContainsKey(r)) c.a = CoverAlpha;
            return c;
        }

        void Repaint()
        {
            foreach (var (r, c) in parts)
                if (r != null) Paint(r, Tone(r, c));
        }

        /// <summary>클릭 영역 상자 (설비 로컬). 카메라 확대 크기 계산에 쓴다.</summary>
        public Bounds LocalBox
        {
            get
            {
                var box = GetComponent<BoxCollider>();
                return box == null ? new Bounds(Vector3.up, Vector3.one * 2f) : new Bounds(box.center, box.size);
            }
        }

        static void Paint(Renderer r, Color c)
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, c);
            mpb.SetColor(ColorId, c);
            r.SetPropertyBlock(mpb);
        }
    }
}
