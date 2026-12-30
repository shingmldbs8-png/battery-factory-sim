// 장면마다 화면에 쓸 글: 동작 이름 줄, 제목, 설명 (docs/design/22_flow_match.md 22.4).
// 영상과 같은 동작 목록(DetailCatalog)을 읽어 설명과 영상이 어긋나지 않는다.
using System;
using System.Collections.Generic;
using System.Linq;

namespace BatteryFactory.App
{
    public sealed class SceneInfo
    {
        public string Title, Caption;
        /// <summary>동작 이름 줄. 옮기는 장면은 앞 설비, 옮기기, 다음 설비.</summary>
        public List<string> Actions;
    }

    public static class SceneGuide
    {
        public const string MoveName = "옮기는 중";

        /// <param name="machine">설비 id → 라인의 설비 이름.</param>
        public static SceneInfo For(Segment seg, string level, Func<string, string> machine)
        {
            var step = ProcessCatalog.Find(seg.StepId);
            if (seg.IsMove)
            {
                var next = ProcessCatalog.Find(seg.MoveTo);
                string from = Short(machine(step.NodeId)), to = Short(machine(next.NodeId));
                return new SceneInfo
                {
                    Title = "다음 설비로 옮기기",
                    Caption = MoveCaption(seg),
                    Actions = new List<string> { from, MoveName, to },
                };
            }
            var info = new SceneInfo
            {
                Title = $"{step.No}. {step.Name}",
                Caption = ProcessCatalog.Text(step.Def.What, level),
                Actions = DetailCatalog.For(seg.StepId).Select(x => x.Title).ToList(),
            };
            if (seg.Stage != null)
            {
                info.Title += $" — {seg.Stage.Title}";
                info.Caption = seg.Stage.Caption;
            }
            return info;
        }

        /// <summary>동작 이름 줄에서 켤 칸.</summary>
        public static int ActionAt(Segment seg, float progress) => seg.IsMove ? 1 : WorkpieceTimeline.Locate(seg, progress).stage;

        /// <summary>제작 중인 설비의 이름표: "에이징실 · 고온 에이징".</summary>
        public static string NodeLabel(string title, ProcessStep step) => $"{Short(title)} · {step.Def.Name}";

        /// <summary>활성화 구역으로 들어가거나 그 안에서 옮기면 운반 대차, 나머지는 벨트.</summary>
        public static bool ByCart(string to) => ProcessCatalog.Find(to)?.Def.Zone == "activation";

        static string Short(string title)
        {
            int k = title.IndexOf(" (", StringComparison.Ordinal);
            return k > 0 ? title.Substring(0, k) : title;
        }

        static string MoveCaption(Segment seg)
        {
            if (ByCart(seg.MoveTo)) return "셀을 운반 대차에 실어 다음 설비로 옮겨요";
            switch (DetailCatalog.KindOf(seg.StepId))
            {
                case "mixing": return "다 섞은 슬러리를 코터로 보내요";
                case "coating": return "마른 전극 롤을 다음 설비로 보내요";
                case "press":
                case "slit": return "폭대로 자른 전극 롤을 조립 라인으로 보내요";
                case "notching":
                case "vacuum_dry": return "잘 마른 전극을 쌓는 설비로 보내요";
                case "cyl_tab":
                case "cyl_notch": return "탭을 만든 전극을 감는 설비로 보내요";
                case "cyl_wind":
                case "cyl_move":
                case "cyl_disc": return "젤리롤을 벨트에 실어 다음 설비로 보내요";
                case "lami":
                case "stack":
                case "fold":
                case "zfold":
                case "hotpress":
                case "tab_weld": return "쌓은 전극을 벨트에 실어 다음 설비로 보내요";
            }
            return "셀을 벨트에 실어 다음 설비로 보내요";
        }
    }
}
