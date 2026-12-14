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

        public void SetSelected(bool on)
        {
            Selected = on;
            foreach (var (r, c) in parts)
                Paint(r, on ? Color.Lerp(c, new Color(1f, 0.85f, 0.3f), 0.55f) : c);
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
