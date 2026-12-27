// 전극의 두께와 색. 최소 두께, 적층 비율, 라인 두께와 고리 간격은 화면용 값이다.
using System.Collections.Generic;
using BatteryFactory.Sim;
using UnityEngine;

namespace BatteryFactory.App
{
    [ExecuteAlways]   // 편집기 테스트에서도 만든 메시를 지운다
    public sealed class FoilLook : MonoBehaviour
    {
        public const float UmToUnit = .0011f, SlitCoatScale = .6f;
        public const float WebScale = UmToUnit * SlitCoatScale;
        public const float Sheet = .008f, Line = .012f;
        public static float Stack(float layer) => layer * .10f;
        public static float Um(bool cat) => (float)Consts.Cell[cat ? "al_foil_um" : "cu_foil_um"];
        public static float Coating(bool cat) => Mathf.Max(Sheet, Um(cat) * WebScale);
        public static float Slit(bool cat) => Coating(cat);
        public static Color Bare(bool cat) => cat ? new Color(.64f,.68f,.73f) : new Color(.71f,.38f,.19f);
        public static Color Metal(bool cat) => cat ? new Color(.82f,.84f,.88f) : new Color(.86f,.52f,.30f);
        public static Color Dry(bool cat) => cat ? new Color(.13f,.14f,.18f) : new Color(.21f,.21f,.23f);
        public static Color Wet(bool cat) => Color.Lerp(Dry(cat), Color.black, .35f);

        // 무대와 라인이 사라질 때 직접 만든 메시와 무늬만 함께 정리한다.
        readonly List<Object> owned = new List<Object>();
        internal void Own(Object item) => owned.Add(item);
        void OnDestroy()
        {
            foreach (var m in owned) if (m != null) FactoryLine.Kill(m);
        }

        // 고리 양 끝을 롤 옆면보다 조금 앞으로 둔다. 심과 바깥쪽에는 검은 면을 남긴다.
        internal static BandMesh Rings(Transform parent, Material material, bool line = false)
        {
            int count = line ? 3 : 7;
            var rings = new BandMesh(parent, "foil_rings", material, count, false, line ? 16 : 48);
            rings.Shape(1, count, .49f, .49f/count, line ? .024f : .013f, -.5f, .5f, 0f, 0f);
            return rings;
        }

        internal static void Face(BandMesh rings, Vector3 center, float radius, float width, Color foil)
        {
            rings.T.localPosition = center;
            rings.T.localRotation = Quaternion.Euler(90,0,0);
            rings.T.localScale = new Vector3(radius, width+.004f, radius);
            rings.Paint(foil,.72f,1f);
        }
    }
}
