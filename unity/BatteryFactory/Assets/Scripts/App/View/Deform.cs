// 잘린 조각·자투리가 떨어져 사라지는 연출 (docs/design/12_machine_motion.md 12.5 규칙).
// 공정마다 최대 MaxPieces개만 보이고, 넘으면 가장 오래된 조각을 다시 쓴다 (R-76).
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed class ScrapPool : MonoBehaviour
    {
        public const int MaxPieces = 12;
        /// <summary>떨어지는 시간 (초, 재생 배율 1 기준).</summary>
        public const float Life = 0.6f;
        static readonly Vector3 Gravity = new Vector3(0f, -6f, 0f);

        sealed class Piece
        {
            public Transform T;
            public Renderer R;
            public Vector3 From, Velocity, Spin, Size;
            public float Age = Life;
        }

        readonly Piece[] pieces = new Piece[MaxPieces];
        int next;
        MaterialPropertyBlock mpb;
        EquipmentAnimator anim;

        /// <summary>지금 보이는 조각 수 (ST-71).</summary>
        public int Active
        {
            get
            {
                int n = 0;
                foreach (var p in pieces) if (p != null && p.T.gameObject.activeSelf) n++;
                return n;
            }
        }

        /// <summary>조각 하나를 떨어뜨린다. pos·size는 이 물체 기준 좌표.</summary>
        public void Spawn(Vector3 pos, Vector3 size, Color color, Vector3 velocity, Vector3 spinDegPerSec)
        {
            var p = pieces[next];
            if (p == null)
            {
                var go = FactoryLine.Primitive(PrimitiveType.Cube);
                go.name = "자투리";
                FactoryLine.Kill(go.GetComponent<Collider>());
                go.transform.SetParent(transform, false);
                p = pieces[next] = new Piece { T = go.transform, R = go.GetComponent<Renderer>() };
            }
            next = (next + 1) % MaxPieces;
            p.From = pos; p.Velocity = velocity; p.Spin = spinDegPerSec; p.Size = size; p.Age = 0f;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            mpb.SetColor("_BaseColor", color);
            mpb.SetColor("_Color", color);
            p.R.SetPropertyBlock(mpb);
            p.T.gameObject.SetActive(true);
            Place(p);
        }

        static void Place(Piece p)
        {
            float a = p.Age;
            p.T.localPosition = p.From + p.Velocity * a + 0.5f * Gravity * a * a;
            p.T.localRotation = Quaternion.Euler(p.Spin * a);
            // 끝 무렵 작아지며 사라짐
            p.T.localScale = p.Size * (1f - WorkpieceTimeline.Phase(a, Life * 0.7f, Life));
        }

        public void Advance(float dt)
        {
            foreach (var p in pieces)
            {
                if (p == null || !p.T.gameObject.activeSelf) continue;
                p.Age += dt;
                if (p.Age >= Life) { p.T.gameObject.SetActive(false); continue; }
                Place(p);
            }
        }

        void Update()
        {
            if (anim == null) anim = GetComponentInParent<EquipmentAnimator>();
            // 설비 재생 속도를 따라감 (일시정지면 조각도 멈춤)
            float speed = anim == null ? 1f : anim.Speed <= 0f ? 0f : Mathf.Clamp(anim.Speed / EquipmentAnimator.WorkSpeed, 0.4f, 1.5f);
            Advance(Time.deltaTime * speed);
        }

        public static ScrapPool For(Component owner)
        {
            var pool = owner.GetComponentInChildren<ScrapPool>();
            if (pool != null) return pool;
            var go = new GameObject("자투리 묶음");
            go.transform.SetParent(owner.transform, false);
            return go.AddComponent<ScrapPool>();
        }
    }
}
