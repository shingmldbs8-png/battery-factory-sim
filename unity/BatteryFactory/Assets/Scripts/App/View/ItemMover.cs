// 벨트를 따라 그 구간의 제품이 반복해서 흘러가는 애니메이션.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class ItemMover : MonoBehaviour
    {
        Vector3[] path;
        float[] cumulative;
        float length, speed, phase;
        Transform[] items;

        /// <summary>흐름 속도 배율 (평소 0.35, 제작 중 1 이상).</summary>
        public float SpeedScale = EquipmentAnimator.IdleSpeed * 2f;
        public LineGoods.Kind Kind { get; private set; }

        internal void Init(Vector3[] localPath, LineGoods.Kind kind, int count, float speed)
        {
            path = localPath;
            Kind = kind;
            this.speed = speed;
            cumulative = new float[path.Length];
            for (int i = 1; i < path.Length; i++) cumulative[i] = cumulative[i - 1] + Vector3.Distance(path[i - 1], path[i]);
            length = Mathf.Max(0.01f, cumulative[path.Length - 1]);
            items = new Transform[count];
            for (int i = 0; i < count; i++)
            {
                items[i] = new GameObject(kind.ToString()).transform;
                items[i].SetParent(transform, false);
            }
        }

        /// <summary>제품 모양을 바꿔 끼운다. 메시는 같은 제품끼리 함께 쓴다.</summary>
        internal void Fill(LineGoods goods)
        {
            foreach (var item in items)
            {
                for (int i = item.childCount - 1; i >= 0; i--) FactoryLine.Kill(item.GetChild(i).gameObject);
                goods.Put(Kind, item);
            }
            Place();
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

        void Place()
        {
            float t = phase * speed;
            for (int i = 0; i < items.Length; i++)
                items[i].localPosition = At(Mathf.Repeat(t + i * length / items.Length, length)) + Vector3.up * FactoryLine.BeltTop;
        }

        void Update()
        {
            if (items == null) return;
            phase += Time.deltaTime * SpeedScale;
            Place();
        }
    }
}
