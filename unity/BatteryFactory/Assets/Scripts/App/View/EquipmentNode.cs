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

        /// <summary>외함의 안쪽. 장면은 이 상자에 맞춰 넣는다.</summary>
        public Bounds Interior { get; private set; }

        internal void SetInterior(float left, float right, float deck, float ceiling, float front, float back)
        {
            var box = new Bounds();
            box.SetMinMax(new Vector3(left,deck,front), new Vector3(right,ceiling,back));
            Interior = box;
        }

        /// <summary>쉬는 동안 보이는 속. 자기 차례가 되면 숨기고 창의 장면을 비춘다.</summary>
        public Transform Rest { get; private set; }

        internal void SetRest(Transform rest)
        {
            if (Rest != null)
            {
                var old = Rest;
                parts.RemoveAll(p => p.r == null || p.r.transform.IsChildOf(old));
                FactoryLine.Kill(old.gameObject);
            }
            Rest = rest;
            if (rest != null) Repaint();
        }

        internal void ShowRest(bool show)
        {
            if (Rest != null) Rest.gameObject.SetActive(show);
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
            float alpha = c.a;   // 유리는 흐리게 해도 속이 보인다
            if (Selected && !Opened) c = Color.Lerp(c, new Color(1f, 0.85f, 0.3f), 0.55f);
            if (Dimmed) c = Color.Lerp(c, DimColor, 0.7f);
            c.a = alpha;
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
