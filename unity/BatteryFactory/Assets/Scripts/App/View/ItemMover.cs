// 경로를 따라 전극 시트·셀이 반복해서 흘러가는 애니메이션.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class ItemMover : MonoBehaviour
    {
        Vector3[] path;
        float[] cumulative;
        float length, speed;
        Transform[] items;
        float phase, lift = 0.2f;

        /// <summary>흐름 속도 배율 (평소 0.35, 제작 중 1 이상).</summary>
        public float SpeedScale = EquipmentAnimator.IdleSpeed * 2f;

        /// <summary>플레이 중엔 Destroy, 에디터(테스트)에선 DestroyImmediate.</summary>
        static void Kill(Object o) => FactoryLine.Kill(o);

        public void Init(Vector3[] localPath, Color color, int count, float speed, bool sheet, bool round = false)
        {
            path = localPath;
            if (round) lift = 0.36f;   // 세워서 옮기므로 가운데가 더 높다
            this.speed = speed;
            cumulative = new float[path.Length];
            for (int i = 1; i < path.Length; i++) cumulative[i] = cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            length = Mathf.Max(0.01f, cumulative[path.Length - 1]);
            items = new Transform[count];
            var mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            for (int i = 0; i < count; i++)
            {
                var go = FactoryLine.Primitive(round ? PrimitiveType.Cylinder : PrimitiveType.Cube);
                go.name = sheet ? "전극 시트" : "셀";
                Kill(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                go.transform.localScale = round ? new Vector3(0.24f, 0.22f, 0.24f) : sheet ? new Vector3(0.5f, 0.04f, 0.6f) : new Vector3(0.45f, 0.12f, 0.6f);
                go.GetComponent<Renderer>().SetPropertyBlock(mpb);
                items[i] = go.transform;
            }
        }

        Vector3 At(float d)
        {
            for (int i = 1; i < path.Length; i++)
            {
                if (d <= cumulative[i])
                {
                    float seg = cumulative[i] - cumulative[i - 1];
                    float t = seg <= 0 ? 0 : (d - cumulative[i - 1]) / seg;
                    return Vector3.Lerp(path[i - 1], path[i], t);
                }
            }
            return path[path.Length - 1];
        }

        void Update()
        {
            if (items == null) return;
            phase += Time.deltaTime * SpeedScale;
            float t = phase * speed;
            for (int i = 0; i < items.Length; i++)
            {
                float d = Mathf.Repeat(t + i * length / items.Length, length);
                items[i].localPosition = At(d) + Vector3.up * lift;
            }
        }
    }
}
