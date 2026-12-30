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

        public Vector3 From => path[0];
        public Vector3 To => path[path.Length - 1];
        /// <summary>지금 만드는 제품 하나만 나르는 중인지.</summary>
        public bool Carrying { get; private set; }
        /// <summary>나르는 제품의 자리 (라인 좌표).</summary>
        public Vector3 Carried => items[0].localPosition;

        /// <summary>벨트 위에 제품 하나만 남기고 처음부터 끝까지 나른다 (t = 0 ~ 1).</summary>
        internal void Carry(float t)
        {
            if (!Carrying)
            {
                Carrying = true;
                for (int i = 1; i < items.Length; i++) items[i].gameObject.SetActive(false);
            }
            // 화면용 값. 앞 설비 안에서 나와 다음 설비 안으로 들어간다. 벨트가 짧아도 움직임이 보인다.
            const float inside = .6f;
            int n = path.Length;
            float d = Mathf.Lerp(-inside, length + inside, Mathf.Clamp01(t));
            var p = d < 0 ? path[0] + (path[0] - path[1]).normalized * -d
                : d > length ? path[n - 1] + (path[n - 1] - path[n - 2]).normalized * (d - length) : At(d);
            items[0].localPosition = p + Vector3.up * FactoryLine.BeltTop;
        }

        internal void Release()
        {
            if (!Carrying) return;
            Carrying = false;
            foreach (var item in items) item.gameObject.SetActive(true);
            Place();
        }

        /// <summary>제품 모양을 바꿔 끼운다. 메시는 같은 제품끼리 함께 쓴다.</summary>
        internal void Fill(LineGoods goods)
        {
            foreach (var item in items)
            {
                for (int i = item.childCount - 1; i >= 0; i--) FactoryLine.Kill(item.GetChild(i).gameObject);
                goods.Put(Kind, item);
            }
            if (!Carrying) Place();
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
            if (Carrying) return;
            phase += Time.deltaTime * SpeedScale;
            Place();
        }
    }
}
