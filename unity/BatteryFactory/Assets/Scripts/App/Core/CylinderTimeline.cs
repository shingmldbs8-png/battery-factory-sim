// 원통형 작업물의 상태: (화면 공정, 세부 단계, 진행률) → 0~1 값 (docs/design/14_cylindrical.md 14.4 장면표, UT-97).
// 파우치의 WorkpieceTimeline과 같은 규칙: 앞 공정의 값이 그대로 쌓이므로 장면이 바뀌어도 모습이 이어진다.
using UnityEngine;

namespace BatteryFactory.App
{
    /// <summary>원통형 조립(탭·노칭 ~ 튜브·구멍 막기)의 변화. 모두 0 → 1.</summary>
    public enum Cy
    {
        /// <summary>탭 붙음 · 테이프로 덮음 (탭 방식).</summary>
        Tab, Tape,
        /// <summary>끝단 노칭 진행 (탭리스).</summary>
        Notch,
        /// <summary>심에 물림 · 감은 길이 비율 · 자르고 고정.</summary>
        Thread, Wind, Finish,
        /// <summary>검사 회전 · 집게가 들어 옮김.</summary>
        Scan, Pick,
        /// <summary>끝단 눕히기 · 집전판 용접 (탭리스).</summary>
        Fold, Disc,
        /// <summary>캔에 들어감 · 바닥(단자) 용접 · 홈 깊이.</summary>
        Insert, Joint, Bead,
        /// <summary>수분 빠짐 · 공기 빠짐 · 전해액 참.</summary>
        Dried, Vacuum, Fill,
        /// <summary>캡 놓임 · 캔 끝 말림.</summary>
        Cap, Crimp,
        /// <summary>튜브 씌움(탭) · 구멍 막음(탭리스) · 다음 공정으로 이동.</summary>
        Sleeve, Plug, Out,
        Count,
    }

    public static class CylinderTimeline
    {
        /// <summary>원통형 조립 공정인지 (화면 공정 id).</summary>
        public static bool Owns(string stepId) => stepId != null && stepId.StartsWith("cyl_");

        /// <summary>그 단계가 바꾸는 값. 없으면 Count.</summary>
        public static Cy Channel(string stepId, string tag)
        {
            switch ((stepId, tag))
            {
                case ("cyl_tab", "weld"): return Cy.Tab;
                case ("cyl_tab", "tape"): return Cy.Tape;
                case ("cyl_notch", "notch"): return Cy.Notch;
                case ("cyl_wind", "thread"): return Cy.Thread;
                case ("cyl_wind", "wind"): return Cy.Wind;
                case ("cyl_wind", "finish"): return Cy.Finish;
                case ("cyl_move", "scan"): return Cy.Scan;
                case ("cyl_move", "pick"):
                case ("cyl_disc", "pick"): return Cy.Pick;
                case ("cyl_disc", "fold"): return Cy.Fold;
                case ("cyl_disc", "weld"): return Cy.Disc;
                case ("cyl_insert", "insert"): return Cy.Insert;
                case ("cyl_bottom", "weld"):
                case ("cyl_terminal", "weld"): return Cy.Joint;
                case ("cyl_bead", "bead"): return Cy.Bead;
                case ("cyl_dry", "dry"):
                case ("cyl_dry_hole", "dry"): return Cy.Dried;
                case ("cyl_fill", "vacuum"):
                case ("cyl_fill_hole", "vacuum"): return Cy.Vacuum;
                case ("cyl_fill", "inject"):
                case ("cyl_fill_hole", "inject"): return Cy.Fill;
                case ("cyl_crimp", "cap"):
                case ("cyl_crimp_hole", "cap"): return Cy.Cap;
                case ("cyl_crimp", "crimp"):
                case ("cyl_crimp_hole", "crimp"): return Cy.Crimp;
                case ("cyl_sleeve", "sleeve"): return Cy.Sleeve;
                case ("cyl_plug", "plug"): return Cy.Plug;
                case ("cyl_sleeve", "out"):
                case ("cyl_plug", "out"): return Cy.Out;
            }
            return Cy.Count;
        }

        /// <summary>장면 하나의 변화를 더한다. t = 0이면 그대로, t = 1이면 그 단계가 끝난 모습.</summary>
        public static void Apply(WorkpieceState s, string stepId, string tag, float t)
        {
            var k = Channel(stepId, tag);
            if (k != Cy.Count) s.Cylinder[(int)k] = Mathf.Lerp(s.Cylinder[(int)k], 1f, CylinderCycle.At(k, t).Change);
        }

        public static string NameOf(string stepId, string tag)
        {
            switch ((stepId, tag))
            {
                case ("cyl_tab", "weld"): return "탭을 붙이는 전극 띠";
                case ("cyl_tab", "tape"): return "테이프로 덮은 탭";
                case ("cyl_notch", "notch"): return "끝단을 조각낸 전극 띠";
                case ("cyl_wind", "thread"): return "심에 물린 네 겹 띠";
                case ("cyl_wind", "wind"): return "굵어지는 젤리롤";
                case ("cyl_wind", "finish"): return "다 감은 젤리롤";
                case ("cyl_move", "scan"): return "검사 중인 젤리롤";
                case ("cyl_move", "pick"):
                case ("cyl_disc", "pick"): return "옮겨지는 젤리롤";
                case ("cyl_disc", "fold"): return "끝단을 눕힌 젤리롤";
                case ("cyl_disc", "weld"): return "집전판을 붙인 젤리롤";
                case ("cyl_insert", "insert"): return "캔에 들어가는 젤리롤";
                case ("cyl_bottom", "weld"): return "캔 바닥에 붙인 음극 탭";
                case ("cyl_terminal", "weld"): return "단자에 붙인 양극 탭";
                case ("cyl_bead", "bead"): return "목에 홈을 판 캔";
                case ("cyl_dry", "dry"):
                case ("cyl_dry_hole", "dry"): return "수분을 빼는 셀";
                case ("cyl_fill", "vacuum"):
                case ("cyl_fill_hole", "vacuum"): return "공기를 뺀 셀";
                case ("cyl_fill", "inject"):
                case ("cyl_fill_hole", "inject"): return "전해액을 넣는 셀";
                case ("cyl_crimp", "cap"):
                case ("cyl_crimp_hole", "cap"): return "캡을 덮은 캔";
                case ("cyl_crimp", "crimp"):
                case ("cyl_crimp_hole", "crimp"): return "끝을 말아 닫은 캔";
                case ("cyl_sleeve", "sleeve"): return "튜브를 씌운 셀";
                case ("cyl_plug", "plug"): return "구멍을 막은 셀";
                case ("cyl_sleeve", "out"):
                case ("cyl_plug", "out"): return "다음 공정으로 가는 셀";
            }
            return "작업물";
        }

        /// <summary>감은 길이 비율(0~1)일 때 감은 수. 바깥 반지름은 r = √(심 반지름² + 길이 × t / π)로 커진다.</summary>
        public static float TurnsAt(WorkpieceSpec w, float wound)
        {
            var path = new CylinderPath(w.CoreMm, w.RollMm, (w.RollMm - w.CoreMm) / (2f * Mathf.Max(1f, w.Turns)));
            return path.TurnsAt(wound);
        }

        /// <summary>크게 보여줄 숫자 한 줄. 계산값과 사용자가 정한 조건만 쓴다.</summary>
        public static string Readout(WorkpieceState s, WorkpieceSpec w, string stepId, string tag)
        {
            switch ((stepId, tag))
            {
                case ("cyl_tab", "weld"):
                case ("cyl_disc", "weld"):
                case ("cyl_bottom", "weld"):
                case ("cyl_terminal", "weld"): return $"접합 저항 {w.WeldRel:0.00}배 (추천 용접 = 1)";
                case ("cyl_notch", "notch"): return $"노칭 구간 {s[Cy.Notch] * w.NotchShare * 100f:0} / {w.NotchShare * 100f:0} %";
                case ("cyl_wind", "wind"): return $"감은 수 {TurnsAt(w, CylinderPath.Feed(s[Cy.Wind], w.SpeedPct)):0.0} / {w.Turns:0.0}바퀴 (그림은 실제보다 적게 감았어요)";
                case ("cyl_wind", "finish"):
                case ("cyl_move", "scan"): return $"젤리롤 지름 {w.RollMm:0.0} mm";
                case ("cyl_insert", "insert"): return $"캔 {w.DiaMm:0} × {w.HeightMm:0} mm";
                case ("cyl_bead", "bead"): return $"홈 깊이 추천의 {w.BeadPct:0} %";
                case ("cyl_dry", "dry"):
                case ("cyl_dry_hole", "dry"): return $"{w.DryTempC:0} °C · {s[Cy.Dried] * w.DryHours:0} / {w.DryHours:0}시간";
                case ("cyl_fill", "inject"):
                case ("cyl_fill_hole", "inject"): return $"전해액 {s[Cy.Fill] * w.ElectrolyteG:0.0} / {w.ElectrolyteG:0.0} g";
                case ("cyl_crimp", "crimp"):
                case ("cyl_crimp_hole", "crimp"): return $"누르는 힘 추천의 {w.CrimpPct:0} %";
            }
            return "";
        }
    }
}
