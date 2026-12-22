// 작업물 무대 — 원통형 전반 장면: 탭·노칭, 와인딩, 검사·이송, 집전판 (docs/design/14_cylindrical.md 14.4 장면표 1~3).
// 껍데기만 있는 상태. 설비와 띠는 prompts/10_codex_cylinder_scenes.md에 따라 채운다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        CanView cyRoll;

        void BuildCylinder(Transform g)
        {
            Box(g, Table).Put(new Vector3(0.2f, -0.1f, 0), new Vector3(6.4f, 0.2f, 4.6f));
            cyRoll = new CanView(g, "젤리롤");
        }

        void DrawCylinder(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v)
        {
            var look = CanLook.Of(s, w);
            look.Can = false;
            cyRoll.Draw(w, look, CanScale(w));
        }

        static Pose CylinderPose(string stepId, string tag, WorkpieceSpec w) => new Pose(0, 0.75f, 0, -18, 20, 6f);

        void DisposeCylinderScenes() => cyRoll?.Dispose();
    }
}
