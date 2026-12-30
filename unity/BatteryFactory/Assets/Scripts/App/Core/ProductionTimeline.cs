// 제작 연출 시간표와 재생기 (docs/design/07_production_view.md 7.3·7.6, UT-19·UT-22).
// 입력 장치·화면과 무관한 순수 로직: 시간이 흐르면 몇 번째 장면인지만 계산한다.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace BatteryFactory.App
{
    public enum ViewMode { Overview, Follow, Detail }

    /// <summary>공정 하나의 세부 단계 (공정 상세 보기).</summary>
    public sealed class DetailStage
    {
        public string Tag;
        public string Title;
        public string Caption;
        /// <summary>설비 로컬 좌표에서 카메라가 볼 지점.</summary>
        public Vector3 Focus;
        /// <summary>정사영 크기 (작을수록 크게 보임).</summary>
        public float Size;
        /// <summary>단면 확대 그림 종류 (CrossSectionView).</summary>
        public string Cross;

        public DetailStage(string tag, string title, string caption, Vector3 focus, float size, string cross)
        {
            Tag = tag; Title = title; Caption = caption; Focus = focus; Size = size; Cross = cross;
        }
    }

    /// <summary>연출 한 장면.</summary>
    public sealed class Segment
    {
        /// <summary>화면 공정 이름표 (ProcessStep.Key).</summary>
        public string StepId;
        /// <summary>세부 단계 (없으면 공정 전체 장면).</summary>
        public DetailStage Stage;
        public int StageIndex = -1;
        public int StageCount;
        public float Duration;
        /// <summary>공정 순서 (진행 막대 칸).</summary>
        public int StepIndex;
        /// <summary>공정 하나를 한 장면으로 볼 때 동작마다의 초. 세부 단계 장면이면 null.</summary>
        public float[] Parts;
        /// <summary>옮기기 장면이면 다음 공정의 이름표. StepId는 방금 끝난 공정이다.</summary>
        public string MoveTo;
        public bool IsMove => MoveTo != null;
    }

    public static class DetailCatalog
    {
        public const float StageSeconds = 2.5f;
        /// <summary>변화가 핵심인 단계(혼련·건조·압착·쌓기·함침·충전)는 더 길게.</summary>
        public const float KeyStageSeconds = 4f;

        static readonly HashSet<string> keyStages = new HashSet<string>
        {
            "mixing/stir", "coating/dry", "press/press", "stack/stack", "fold/fold", "zfold/stack", "tab_weld/lead",
            "wetting/wet", "formation/charge", "cycling/discharge", "inspection/check",
            "cyl_notch/notch", "cyl_disc/fold", "cyl_disc/weld", "cyl_insert/insert", "cyl_bead/bead",
            "cyl_fill/inject", "cyl_fill_hole/inject", "cyl_crimp/crimp", "cyl_crimp_hole/crimp",
        };

        /// <summary>첫 충전은 SEI 2~5장면을 보여주므로 더 길게 (11_sei_animation).</summary>
        public const float SeiStageSeconds = 8f;
        /// <summary>와인딩은 원통형에서 가장 중요한 장면이라 길게 (14_cylindrical).</summary>
        public const float WindSeconds = 8f;

        public static float SecondsOf(string stepId, string tag)
        {
            string k = KindOf(stepId) + "/" + tag;
            if (k == "formation/charge") return SeiStageSeconds;
            if (k == "cyl_wind/wind") return WindSeconds;
            return keyStages.Contains(k) ? KeyStageSeconds : StageSeconds;
        }

        /// <summary>보기마다 동작 하나의 1배속 초 (22_flow_match 22.4).</summary>
        public static float ActionSeconds(ViewMode mode, string stepId, string tag)
        {
            if (mode == ViewMode.Detail) return SecondsOf(stepId, tag);
            string k = KindOf(stepId) + "/" + tag;
            bool key = keyStages.Contains(k) || k == "formation/charge" || k == "cyl_wind/wind";
            return mode == ViewMode.Overview ? key ? 1.8f : 1.2f : key ? 2.6f : 1.6f;
        }

        /// <summary>설비에서 설비로 옮기는 장면의 1배속 초.</summary>
        public static float MoveSeconds(ViewMode mode) => mode == ViewMode.Detail ? 1.2f : 0.8f;

        /// <summary>공정 id에서 양극/음극 접두어를 뗀 종류 (mixing, coating …).</summary>
        public static string KindOf(string stepId) =>
            stepId != null && stepId.Contains(".") ? stepId.Substring(stepId.IndexOf('.') + 1) : stepId;

        static readonly Dictionary<string, DetailStage[]> stages = new Dictionary<string, DetailStage[]>
        {
            ["mixing"] = new[]
            {
                new DetailStage("feed", "분말 투입", "활물질·도전재·바인더 가루를 정해진 무게만큼 넣어요", new Vector3(0.6f, 2.6f, 0), 2.2f, "mixing"),
                new DetailStage("solvent", "용매 투입", "가루를 녹이고 퍼뜨릴 용매를 부어요 (고형분이 높을수록 적게)", new Vector3(-0.6f, 2.0f, 0), 2.2f, "mixing"),
                new DetailStage("stir", "분산·혼련", "날개가 처음엔 천천히, 다음엔 빠르게 돌며 뭉친 가루를 풀어요", new Vector3(0, 2.0f, 0), 2.4f, "mixing"),
                new DetailStage("degas", "탈포", "진공으로 슬러리 속 기포를 빼요. 기포가 남으면 코팅에 구멍이 생겨요", new Vector3(0, 2.3f, 0), 2.4f, "mixing"),
                new DetailStage("discharge", "배출", "완성된 슬러리를 코터로 보내요", new Vector3(1.0f, 0.6f, 0), 2.2f, "mixing"),
            },
            ["coating"] = new[]
            {
                new DetailStage("unwind", "호일 풀림", "집전체 호일(양극 알루미늄·음극 구리)을 롤에서 풀어 보내요", new Vector3(-3.0f, 0.9f, 0), 2.0f, "coating"),
                new DetailStage("die", "슬롯 다이 도포", "좁은 틈으로 슬러리를 밀어내 일정한 두께로 발라요", new Vector3(-2.1f, 1.0f, 0), 1.8f, "coating"),
                new DetailStage("dry", "건조로 1~3구역", "뜨거운 바람으로 용매를 날려요. 너무 뜨거우면 바인더가 위로 몰리고 갈라져요", new Vector3(0.6f, 1.0f, 0), 3.0f, "coating"),
                new DetailStage("gauge", "두께 측정", "센서가 폭 방향으로 오가며 로딩이 고른지 재요", new Vector3(2.6f, 1.4f, 0), 1.8f, "coating"),
                new DetailStage("rewind", "되감기", "다 마른 전극을 다시 롤로 감아요", new Vector3(3.4f, 0.9f, 0), 2.0f, "coating"),
            },
            ["press"] = new[]
            {
                new DetailStage("feed", "시트 진입", "코팅된 전극 롤을 풀어 프레스로 보내요", new Vector3(-1.8f, 1.2f, 0), 2.0f, "press"),
                new DetailStage("press", "롤 압착", "두 롤 사이로 눌러 입자 사이 빈틈(공극)을 줄여요. 세게 누를수록 얇고 빽빽해져요", new Vector3(-0.6f, 1.6f, 0), 1.8f, "press"),
            },
            ["slit"] = new[]
            {
                new DetailStage("slit", "길게 자르기", "원판 칼날로 정해진 폭으로 잘라요. 칼날이 닳으면 가장자리에 버가 생겨요", new Vector3(1.3f, 1.0f, 0), 1.6f, "notch"),
                new DetailStage("rewind", "되감기", "자른 전극을 좁은 롤로 감아 조립 공정으로 보내요", new Vector3(2.3f, 0.8f, 0), 1.8f, "press"),
            },
            ["notching"] = new[]
            {
                new DetailStage("feed", "시트 공급", "전극 롤을 노칭기로 보내요", new Vector3(-0.8f, 1.0f, 0), 2.0f, "notch"),
                new DetailStage("notch", "노칭", "레이저나 금형으로 탭 모양을 따내요", new Vector3(0, 1.6f, 0), 1.8f, "notch"),
                new DetailStage("cut", "낱장 자르기", "칼날 네 개가 한 번에 내려와 이어진 띠를 낱장으로 잘라요", new Vector3(0, 1.6f, 0), 1.8f, "notch"),
                new DetailStage("transfer", "낱장 이송", "잘린 전극 낱장을 집어 옮겨요", new Vector3(0.8f, 1.2f, 0), 2.0f, "notch"),
            },
            ["vacuum_dry"] = new[]
            {
                new DetailStage("dry", "진공 건조", "진공 챔버에서 남은 수분을 빼요. 수분은 전해액과 만나 가스를 만들어요", new Vector3(0, 0.8f, -2.2f), 2.0f, "wetting"),
            },
            ["lami"] = new[]
            {
                new DetailStage("lami", "라미네이션", "분리막과 전극을 열과 압력으로 붙여 단위 셀을 만들어요", new Vector3(-1.5f, 1.2f, 0), 1.8f, "stack"),
            },
            ["stack"] = new[]
            {
                new DetailStage("stack", "쌓기", "단위 셀을 한 층씩 쌓아요. 정렬이 흔들리면 층이 어긋나요", new Vector3(0, 1.4f, 0), 1.8f, "stack"),
            },
            ["fold"] = new[]
            {
                new DetailStage("lay", "띠에 올리기", "단위 셀을 긴 분리막 띠 위에 일정한 간격으로 올려요", new Vector3(-0.6f, 1.4f, 0), 2.0f, "stack"),
                new DetailStage("fold", "말아 접기", "띠째로 말아 접어 한 덩어리로 만들어요. 간격이 어긋나면 층이 틀어져요", new Vector3(0, 1.4f, 0), 1.8f, "stack"),
            },
            ["zfold"] = new[]
            {
                new DetailStage("fold", "Z 접기", "분리막을 Z자로 접으며 그 사이에 양극·음극을 번갈아 넣어요", new Vector3(0, 1.8f, 0), 2.0f, "stack"),
                new DetailStage("stack", "쌓기", "접을 때마다 한 층씩 쌓여요. 분리막이 느슨하면 주름이 생겨요", new Vector3(0, 1.3f, 0), 1.8f, "stack"),
            },
            ["hotpress"] = new[]
            {
                new DetailStage("press", "열 압착", "쌓은 스택을 데우고 눌러 층을 붙여요", new Vector3(1.6f, 1.0f, 0), 1.8f, "stack"),
            },
            ["tab_weld"] = new[]
            {
                new DetailStage("gather", "탭 모으기", "층마다 나온 탭을 한 묶음으로 모아요. 양극 탭과 음극 탭은 서로 반대쪽 끝이에요", new Vector3(0, 1.2f, 0), 2.0f, "weld"),
                new DetailStage("lead", "리드 용접", "모은 탭에 두꺼운 리드를 겹치고 초음파 진동으로 붙여요", new Vector3(0, 1.4f, 0), 1.8f, "weld"),
            },
            ["forming"] = new[]
            {
                new DetailStage("form", "파우치 성형", "알루미늄 파우치 필름을 컵 모양으로 눌러 만들어요", new Vector3(0, 1.1f, 0), 1.8f, "seal"),
            },
            ["insert_seal"] = new[]
            {
                new DetailStage("insert", "스택 넣기", "전극 스택을 파우치 안에 넣고 필름을 덮어요", new Vector3(0, 1.2f, 0), 1.8f, "seal"),
                new DetailStage("seal", "세 변 실링", "뜨거운 실링 바로 눌러 세 변을 붙여요. 온도·시간이 모자라면 새요", new Vector3(0, 1.6f, 0), 1.8f, "seal"),
            },
            ["filling"] = new[]
            {
                new DetailStage("vacuum", "진공", "셀 안 공기를 빼서 전해액이 잘 들어가게 해요", new Vector3(0.5f, 1.7f, 0.5f), 1.8f, "wetting"),
                new DetailStage("inject", "주입", "노즐이 내려와 정해진 양의 전해액을 넣어요", new Vector3(-0.2f, 1.4f, -0.2f), 1.6f, "wetting"),
            },
            ["vacuum_seal"] = new[]
            {
                new DetailStage("evacuate", "공기 빼기", "진공 챔버에서 남은 공기를 빼면 파우치가 스택에 달라붙어요", new Vector3(0, 1.2f, 0), 1.8f, "seal"),
                new DetailStage("close", "마지막 변 실링", "열려 있던 한 변을 붙여 완전히 닫아요", new Vector3(0, 1.4f, 0), 1.8f, "seal"),
            },
            // ── 원통형 조립 (14_cylindrical.md 14.4 장면표). 순서는 회사마다 다르고 여기서는 대표 순서로 보여준다
            ["cyl_tab"] = new[]
            {
                new DetailStage("weld", "탭 용접", "코팅이 없는 자리에 양극 알루미늄 탭과 음극 탭을 눌러 붙여요", new Vector3(0, 1.4f, 0), 1.8f, "weld"),
                new DetailStage("tape", "테이프 덮기", "탭 가장자리가 분리막을 찌르지 않게 테이프로 덮어요", new Vector3(0.5f, 1.3f, 0), 1.8f, null),
            },
            ["cyl_notch"] = new[]
            {
                new DetailStage("notch", "끝단 노칭", "레이저가 지나가며 코팅 없는 끝단을 여러 조각 탭으로 잘라요", new Vector3(0, 1.4f, 0), 1.8f, "notch"),
            },
            ["cyl_wind"] = new[]
            {
                new DetailStage("thread", "심에 물리기", "양극 · 분리막 · 음극 · 분리막 네 겹의 끝을 가운데 심에 물려요", new Vector3(0.6f, 1.5f, 0), 2.2f, null),
                new DetailStage("wind", "감기", "심이 돌며 네 겹을 팽팽하게 감아요. 감길수록 굵어져요", new Vector3(0.6f, 1.5f, 0), 2.0f, null),
                new DetailStage("finish", "자르고 고정", "띠를 자르고 끝을 테이프로 붙여 풀리지 않게 해요", new Vector3(0.6f, 1.5f, 0), 1.8f, null),
            },
            ["cyl_move"] = new[]
            {
                new DetailStage("scan", "돌려서 검사", "붉은 빛 아래에서 한 바퀴 돌리며 감긴 모양을 확인해요", new Vector3(1.4f, 1.3f, 0), 1.8f, null),
                new DetailStage("pick", "집어 옮기기", "한 줄로 늘어선 집게가 젤리롤 여러 개를 한꺼번에 옮겨요", new Vector3(1.4f, 1.6f, 0), 2.0f, null),
            },
            ["cyl_disc"] = new[]
            {
                new DetailStage("fold", "끝단 눕히기", "조각난 끝단을 안쪽으로 눕혀 평평한 면을 만들어요", new Vector3(0, 1.3f, 0), 1.8f, null),
                new DetailStage("weld", "집전판 용접", "평평해진 양 끝에 동그란 집전판을 놓고 레이저로 붙여요", new Vector3(0, 1.5f, 0), 1.8f, null),
                new DetailStage("pick", "집어 옮기기", "집게가 젤리롤을 들어 캔 삽입기로 옮겨요", new Vector3(0.4f, 1.6f, 0), 2.0f, null),
            },
            ["cyl_insert"] = new[]
            {
                new DetailStage("insert", "캔에 넣기", "회전판이 돌며 젤리롤을 빈 캔에 하나씩 넣어요", new Vector3(0, 1.4f, 0), 2.0f, null),
            },
            ["cyl_bottom"] = new[]
            {
                new DetailStage("weld", "바닥 용접", "가운데 빈 곳으로 용접봉을 넣어 음극 탭을 캔 바닥에 붙여요", new Vector3(0.9f, 1.4f, 0), 1.8f, null),
            },
            ["cyl_terminal"] = new[]
            {
                new DetailStage("weld", "단자 용접", "양극 집전판의 탭을 바닥 가운데 단자에 붙여요. 절연판이 캔과 닿지 않게 막아요", new Vector3(0.9f, 1.4f, 0), 1.8f, null),
            },
            ["cyl_bead"] = new[]
            {
                new DetailStage("bead", "목 만들기", "캔을 돌리며 옆에서 롤러로 눌러 목에 홈을 파요. 홈이 젤리롤을 잡고 캡을 받쳐요", new Vector3(-0.5f, 1.4f, 0), 1.8f, null),
            },
            ["cyl_crimp_hole"] = new[]
            {
                new DetailStage("cap", "캡 덮기", "가운데 구멍이 있는 캡을 홈 위에 올려요", new Vector3(0.6f, 1.6f, 0), 1.8f, null),
                new DetailStage("crimp", "끝 말아 닫기", "금형이 내려와 캔 끝을 안으로 말아 캡을 꽉 물어요. 음극 집전판도 함께 눌려 캔과 이어져요", new Vector3(0.6f, 1.6f, 0), 1.8f, null),
            },
            ["cyl_dry"] = new[]
            {
                new DetailStage("dry", "진공 건조", "셀을 데우고 공기를 빼서 남은 수분을 날려요. 수분은 전해액과 만나 가스를 만들어요", new Vector3(0, 1.2f, 0), 2.0f, "wetting"),
            },
            ["cyl_dry_hole"] = new[]
            {
                new DetailStage("dry", "진공 건조", "셀을 데우고 공기를 빼서 남은 수분을 날려요. 수분은 전해액과 만나 가스를 만들어요", new Vector3(0, 1.2f, 0), 2.0f, "wetting"),
            },
            ["cyl_fill"] = new[]
            {
                new DetailStage("vacuum", "진공", "캔 속 공기를 빼서 전해액이 잘 들어가게 해요", new Vector3(0, 1.5f, 0), 1.8f, "wetting"),
                new DetailStage("inject", "주입", "노즐이 한 줄로 내려와 정해진 양의 전해액을 넣어요", new Vector3(0, 1.4f, 0), 1.8f, "wetting"),
            },
            ["cyl_fill_hole"] = new[]
            {
                new DetailStage("vacuum", "진공", "캔 속 공기를 빼서 전해액이 잘 들어가게 해요", new Vector3(0, 1.5f, 0), 1.8f, "wetting"),
                new DetailStage("inject", "주입", "노즐이 한 줄로 내려와 캡 가운데 구멍으로 정해진 양의 전해액을 넣어요", new Vector3(0, 1.4f, 0), 1.8f, "wetting"),
            },
            ["cyl_crimp"] = new[]
            {
                new DetailStage("cap", "캡 용접·덮기", "양극 탭을 캡에 붙이고 홈 위에 캡을 올려요", new Vector3(-0.6f, 1.6f, 0), 1.8f, null),
                new DetailStage("crimp", "끝 말아 닫기", "금형이 내려와 캔 끝을 안으로 말아 닫아요. 고무 고리가 전기와 전해액을 막아요", new Vector3(-0.6f, 1.6f, 0), 1.8f, null),
            },
            ["cyl_sleeve"] = new[]
            {
                new DetailStage("sleeve", "튜브 씌우기", "얇은 튜브를 씌우고 데워 줄이면 캔 겉면이 절연돼요", new Vector3(0.7f, 1.4f, 0), 1.8f, null),
                new DetailStage("out", "다음 공정으로", "회전판과 S자 통로를 지나 활성화 공정으로 가요", new Vector3(1.2f, 1.2f, 0), 2.0f, null),
            },
            ["cyl_plug"] = new[]
            {
                new DetailStage("plug", "구멍 막기", "주액 구멍을 금속 마개로 막아 완전히 닫아요", new Vector3(0, 1.5f, 0), 1.8f, null),
                new DetailStage("out", "다음 공정으로", "회전판과 S자 통로를 지나 활성화 공정으로 가요", new Vector3(1.0f, 1.2f, 0), 2.0f, null),
            },
            ["wetting"] = new[]
            {
                new DetailStage("shelve", "트레이 넣기", "셀을 트레이에 담아 에이징실 선반에 올려요", new Vector3(0, 1.2f, -1.0f), 2.2f, "wetting"),
                new DetailStage("wet", "함침", "전해액이 전극 구멍 속으로 스며들 때까지 상온에서 기다려요", new Vector3(0, 1.2f, -1.0f), 2.2f, "wetting"),
            },
            ["formation"] = new[]
            {
                new DetailStage("load", "트레이 장착", "셀을 트레이에 꽂아 충방전기에 넣어요", new Vector3(0, 0.8f, -0.8f), 2.0f, "sei"),
                new DetailStage("charge", "첫 충전", "처음 충전할 때 음극 표면에 얇은 보호막(SEI)이 생기고 가스가 나와요", new Vector3(0, 1.4f, -0.8f), 2.0f, "sei"),
            },
            ["hot_aging"] = new[]
            {
                new DetailStage("shelve", "트레이 넣기", "첫 충전을 마친 셀을 따뜻한 방에 넣고 문을 닫아요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
                new DetailStage("hot", "고온 보관", "따뜻한 방에 두어 함침과 보호막 안정을 앞당겨요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
            },
            ["rt_aging"] = new[]
            {
                new DetailStage("move", "상온 선반으로", "따뜻한 방에서 꺼낸 셀을 상온 선반으로 옮겨요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
                new DetailStage("age", "상온 보관", "상온에 며칠 두고 전압이 안정되는지 지켜보며 불량을 걸러요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
                new DetailStage("leave", "꺼내기", "다 쉰 셀을 선반에서 꺼내 다음 설비로 보내요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
            },
            ["degassing"] = new[]
            {
                new DetailStage("shut", "챔버 닫기", "셀을 넣고 앞 창을 내려 챔버를 닫아요", new Vector3(0.8f, 1.0f, 0), 2.0f, "gas"),
                new DetailStage("pump", "공기 빼기", "챔버의 공기를 빼 진공으로 만들어요. 바깥 압력이 줄어 가스 주머니가 더 부풀어요", new Vector3(0.8f, 1.0f, 0), 2.0f, "gas"),
                new DetailStage("degas", "디개싱", "진공 속에서 바늘로 가스 주머니를 뚫어 가스를 빼요", new Vector3(1.6f, 0.6f, 0.4f), 1.8f, "gas"),
                new DetailStage("reseal", "재실링", "진공인 채로 셀 본체 쪽을 다시 붙여요. 공기가 되돌아 들어가지 않아요", new Vector3(0.8f, 1.0f, 0), 2.0f, "seal"),
                new DetailStage("open", "챔버 열기", "공기를 다시 채우고 앞 창을 올려요", new Vector3(0.8f, 1.0f, 0), 2.0f, "seal"),
            },
            ["trimming"] = new[]
            {
                new DetailStage("trim", "주머니 자르기", "할 일을 마친 가스 주머니를 잘라내요", new Vector3(0.8f, 1.0f, 0), 2.0f, "seal"),
                new DetailStage("edge", "가장자리 접기", "양옆 실링 부분을 접어 셀 폭을 줄여요", new Vector3(0.8f, 1.0f, 0), 1.8f, "seal"),
                new DetailStage("exit", "내보내기", "크기가 정해진 셀을 벨트에 실어 내보내요", new Vector3(0.8f, 1.0f, 0), 1.8f, "seal"),
            },
            ["cycling"] = new[]
            {
                new DetailStage("discharge", "방전하며 측정", "일정한 전류로 방전하며 나온 전기의 양(용량)을 재요", new Vector3(0, 2.0f, -0.8f), 2.0f, "sei"),
                new DetailStage("recharge", "다시 충전", "다시 충전하며 들어가는 양과 전압도 확인해요", new Vector3(0, 1.4f, -0.8f), 2.0f, "sei"),
            },
            ["grading"] = new[]
            {
                new DetailStage("grade", "등급 매기기", "잰 용량과 저항으로 등급을 매겨 붙여요 (학습용 기준)", new Vector3(0, 1.3f, 0), 2.0f, null),
            },
            ["inspection"] = new[]
            {
                new DetailStage("check", "다섯 가지 확인", "전압 · 저항 · 두께 · 외관 · 누액을 차례로 확인해요", new Vector3(0, 1.3f, 0), 2.0f, null),
            },
        };

        public static DetailStage[] For(string stepId) =>
            stages.TryGetValue(KindOf(stepId), out var s) ? s : Array.Empty<DetailStage>();

        /// <summary>장면에 보여줄 대표 결과값 키 (StepResult.outputs).</summary>
        public static string[] KeyOutputs(string stepId)
        {
            switch (KindOf(stepId))
            {
                case "mixing": return new[] { "slurry_viscosity_rel", "dispersion_idx" };
                case "coating": return new[] { "loading_mg_cm2", "dry_thickness_um" };
                case "press": return new[] { "porosity", "thickness_um" };
                case "slit": return new[] { "density_g_cc", "thickness_um" };
                case "notching": return new[] { "sheet_width_mm", "sheet_height_mm" };
                case "vacuum_dry": return new[] { "residual_moisture_ppm" };
                case "lami":
                case "hotpress": return new[] { "adhesion_idx" };
                case "stack":
                case "fold":
                case "zfold": return new[] { "n_layers", "overhang_margin_mm" };
                case "tab_weld": return new[] { "weld_area_idx", "weld_resistance_rel" };
                case "forming": return new[] { "cell_width_mm", "cell_length_mm" };
                case "insert_seal": return new[] { "cell_thickness_mm", "seal_strength_idx" };
                case "filling": return new[] { "electrolyte_g", "fill_ratio" };
                case "vacuum_seal": return new[] { "seal_strength_idx" };
                case "wetting": return new[] { "wetting_idx" };
                case "formation": return new[] { "ice_pct", "sei_quality_idx" };
                case "hot_aging": return new[] { "wetting_final_idx" };
                case "rt_aging": return new[] { "ocv_screen_idx", "aging_capacity_factor_pct" };
                case "degassing":
                case "trimming": return new[] { "residual_gas_idx" };
                case "cycling": return new[] { "measured_capacity_ah", "capacity_ratio_pct" };
                case "grading": return new[] { "grade", "capacity_ratio_pct" };
                case "inspection": return new[] { "qc_pass_count" };
                case "cyl_tab":
                case "cyl_disc":
                case "cyl_bottom":
                case "cyl_terminal": return new[] { "weld_area_idx", "weld_resistance_rel" };
                case "cyl_notch": return new[] { "foil_resistance_mohm" };
                case "cyl_wind": return new[] { "n_turns", "roll_diameter_mm" };
                case "cyl_move": return new[] { "roll_diameter_mm", "overhang_margin_mm" };
                case "cyl_insert": return new[] { "cell_diameter_mm", "cell_height_mm" };
                case "cyl_bead": return new[] { "bead_hold_idx" };
                case "cyl_dry":
                case "cyl_dry_hole": return new[] { "residual_moisture_ppm" };
                case "cyl_fill":
                case "cyl_fill_hole": return new[] { "electrolyte_g", "fill_ratio" };
                case "cyl_crimp":
                case "cyl_crimp_hole": return new[] { "seal_strength_idx" };
                case "cyl_sleeve":
                case "cyl_plug": return new[] { "cell_volume_cm3" };
            }
            return Array.Empty<string>();
        }

        /// <summary>쉬는 설비에 보여 줄 단계. 에이징실은 트레이가 선반에 들어간 모습이다.</summary>
        public static int RestStage(string key) => KindOf(key) == "wetting" ? 1 : 0;

        /// <summary>전 → 후 그림에 쓸 두 순간: (단계 번호, 진행률). 변화가 잘 보이는 때를 고른다 (R-54).</summary>
        public static ((int stage, float t) before, (int stage, float t) after) Moments(string key)
        {
            int last = For(key).Length - 1;
            switch (KindOf(key))
            {
                case "mixing": return ((0, 1f), (3, 1f));      // 가루 → 기포를 뺀 슬러리
                case "coating": return ((0, 1f), (2, 1f));     // 맨 호일 → 마른 코팅
                case "press": return ((0, 1f), (1, 1f));
                case "notching": return ((0, 1f), (3, 1f));
                case "fold": return ((0, 1f), (1, 1f));
                case "zfold": return ((0, 0.3f), (1, 1f));
                case "formation": return ((1, 0f), (1, 1f));
                case "wetting": return ((1, 0f), (1, 1f));
                case "hot_aging":
                case "rt_aging": return ((1, 0f), (1, 0.9f));
                case "degassing": return ((0, 0f), (4, 1f));
                case "trimming": return ((0, 0f), (1, 1f));
                case "cycling": return ((0, 0f), (0, 1f));
                case "cyl_wind": return ((0, 1f), (2, 1f));     // 심에 물린 띠 → 다 감은 젤리롤
                case "cyl_disc": return ((0, 0f), (1, 1f));     // 선 끝단 → 집전판을 붙인 끝
                case "cyl_sleeve":
                case "cyl_plug": return ((0, 0f), (0, 1f));
            }
            return ((0, 0f), (last, 1f));
        }
    }

    public static class ProductionTimeline
    {
        /// <param name="detailSteps">공정 상세에서 세부 단계로 볼 공정. null이면 전부 (R-40).</param>
        /// <param name="only">이 번호의 공정만 (구간 재생 R-55). null이면 전부. StepIndex는 전체 순서 번호 그대로.</param>
        public static List<Segment> Build(IList<string> chain, ViewMode mode, ICollection<string> detailSteps = null, ICollection<int> only = null)
        {
            var list = new List<Segment>();
            for (int i = 0; i < chain.Count; i++)
            {
                if (only != null && !only.Contains(i)) continue;
                var id = chain[i];
                if (i > 0 && (only == null || only.Contains(i - 1)) && NeedsMove(chain[i - 1], id))
                    list.Add(new Segment
                    {
                        StepId = chain[i - 1], StepIndex = i - 1, MoveTo = id, Duration = DetailCatalog.MoveSeconds(mode),
                    });
                var stages = DetailCatalog.For(id);
                if (mode == ViewMode.Detail && (detailSteps == null || detailSteps.Contains(id)) && stages.Length > 0)
                {
                    for (int k = 0; k < stages.Length; k++)
                        list.Add(new Segment
                        {
                            StepId = id, StepIndex = i, Stage = stages[k], StageIndex = k, StageCount = stages.Length,
                            Duration = DetailCatalog.SecondsOf(id, stages[k].Tag),
                        });
                    continue;
                }
                // 공정 상세에서 짧게 볼 공정은 따라가기 시간을 쓴다
                var parts = new float[stages.Length];
                float total = 0f;
                for (int k = 0; k < parts.Length; k++)
                    total += parts[k] = DetailCatalog.ActionSeconds(mode == ViewMode.Detail ? ViewMode.Follow : mode, id, stages[k].Tag);
                list.Add(new Segment { StepId = id, StepIndex = i, Parts = parts, Duration = Math.Max(1f, total) });
            }
            return list;
        }

        /// <summary>두 공정의 설비가 다르면 옮긴다. 양극 라인에서 음극 라인으로 넘어갈 때는 옮기는 물건이 없다.</summary>
        public static bool NeedsMove(string from, string to)
        {
            if (from.StartsWith("cathode.") && to.StartsWith("anode.")) return false;
            var a = ProcessCatalog.Find(from);
            var b = ProcessCatalog.Find(to);
            return a != null && b != null && a.NodeId != b.NodeId;
        }

        /// <summary>공정 하나만 세부 단계로 (작동 과정 보기).</summary>
        public static List<Segment> SingleStep(string stepId, int stepIndex)
        {
            var stages = DetailCatalog.For(stepId);
            var list = new List<Segment>();
            for (int k = 0; k < stages.Length; k++)
                list.Add(new Segment
                {
                    StepId = stepId, StepIndex = stepIndex, Stage = stages[k], StageIndex = k, StageCount = stages.Length,
                    Duration = DetailCatalog.SecondsOf(stepId, stages[k].Tag),
                });
            return list;
        }

        public static float TotalSeconds(IEnumerable<Segment> segs)
        {
            float t = 0f;
            foreach (var s in segs) t += s.Duration;
            return t;
        }
    }

    /// <summary>연출 재생기: 배속·일시정지·건너뛰기·반복 (UT-19).</summary>
    public sealed class ProductionDirector
    {
        public readonly List<Segment> Segments;
        public readonly bool Loop;
        public float Speed { get; private set; } = 1f;
        public bool Paused;
        public int Index { get; private set; }
        /// <summary>지금 장면 안에서 흐른 시간 (1배속 기준 초).</summary>
        public float Elapsed { get; private set; }
        public bool Done { get; private set; }

        public event Action<int> SegmentChanged;
        public event Action Finished;

        public ProductionDirector(List<Segment> segments, bool loop = false)
        {
            Segments = segments ?? new List<Segment>();
            Loop = loop;
            if (Segments.Count == 0) Done = true;
        }

        public Segment Current => Done || Index >= Segments.Count ? null : Segments[Index];

        /// <summary>지금 장면 진행률 (0 ~ 1).</summary>
        public float SegmentProgress => Current == null ? 1f : Mathf.Clamp01(Elapsed / Mathf.Max(0.001f, Current.Duration));

        /// <summary>전체 진행률 (0 ~ 1).</summary>
        public float Progress
        {
            get
            {
                if (Done) return 1f;
                float total = ProductionTimeline.TotalSeconds(Segments), before = 0f;
                for (int i = 0; i < Index; i++) before += Segments[i].Duration;
                return total <= 0f ? 1f : Mathf.Clamp01((before + Elapsed) / total);
            }
        }

        /// <summary>남은 시간 (현재 배속 기준 초).</summary>
        public float Remaining
        {
            get
            {
                if (Done) return 0f;
                float left = -Elapsed;
                for (int i = Index; i < Segments.Count; i++) left += Segments[i].Duration;
                return Mathf.Max(0f, left) / Speed;
            }
        }

        /// <summary>고를 수 있는 배속. 1보다 작으면 천천히 보기.</summary>
        public static float[] Speeds => new[] { 0.25f, 0.5f, 1f, 2f, 4f };

        public void SetSpeed(float s) => Speed = Array.IndexOf(Speeds, s) >= 0 ? s : 1f;

        public void Start()
        {
            Index = 0;
            Elapsed = 0f;
            Done = Segments.Count == 0;
            if (!Done) SegmentChanged?.Invoke(0);
            else Finished?.Invoke();
        }

        public void Tick(float dt)
        {
            if (Done || Paused || dt <= 0f) return;
            Elapsed += dt * Speed;
            while (!Done && Elapsed >= Segments[Index].Duration)
            {
                Elapsed -= Segments[Index].Duration;
                if (Index + 1 < Segments.Count)
                {
                    Index++;
                    SegmentChanged?.Invoke(Index);
                }
                else if (Loop)
                {
                    Index = 0;
                    SegmentChanged?.Invoke(0);
                }
                else
                {
                    Elapsed = 0f;
                    Done = true;
                    Finished?.Invoke();
                }
            }
        }

        /// <summary>건너뛰기: 바로 끝 (반복 재생이면 멈춤).</summary>
        public void Skip()
        {
            if (Done) return;
            Done = true;
            Elapsed = 0f;
            Finished?.Invoke();
        }

        /// <summary>장면 하나 앞으로 / 뒤로.</summary>
        public void Jump(int index)
        {
            if (Segments.Count == 0) return;
            Index = Mathf.Clamp(index, 0, Segments.Count - 1);
            Elapsed = 0f;
            Done = false;
            SegmentChanged?.Invoke(Index);
        }
    }
}
