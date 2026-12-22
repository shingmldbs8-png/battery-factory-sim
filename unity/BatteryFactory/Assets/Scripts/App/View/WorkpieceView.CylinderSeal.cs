// 작업물 무대 — 원통형 후반 장면: 캔 삽입, 바닥 용접, 비딩, 건조·주액, 크림핑, 튜브·구멍 막기 (docs/design/14_cylindrical.md 14.4 장면표 4~9).
// 껍데기만 있는 상태. 설비는 prompts/10_codex_cylinder_scenes.md에 따라 채운다.
using UnityEngine;

namespace BatteryFactory.App
{
    public sealed partial class WorkpieceView
    {
        CanView cySealCell;

        void BuildCylinderSeal(Transform g)
        {
            Box(g, Table).Put(new Vector3(0.2f, -0.1f, 0), new Vector3(6.4f, 0.2f, 4.6f));
            cySealCell = new CanView(g, "캔");
        }

        void DrawCylinderSeal(WorkpieceState s, WorkpieceSpec w, string stepId, string tag, float t, VisualParams v)
        {
            var look = CanLook.Of(s, w);
            look.Can = true;
            look.Cut = stepId == "cyl_sleeve" || stepId == "cyl_plug" ? 0f : 110f;
            look.RollLift = w.HeightMm * (1f - Ease(s[Cy.Insert]));
            look.CapLift = w.HeightMm * 0.4f * (1f - Ease(s[Cy.Cap]));
            cySealCell.Draw(w, look, CanScale(w));
        }

        static Pose CylinderSealPose(string stepId, string tag, WorkpieceSpec w) => new Pose(0, 0.85f, 0, -14, 20, 6f);

        void DisposeCylinderSealScenes() => cySealCell?.Dispose();
    }
}
