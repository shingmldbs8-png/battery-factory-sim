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
        public string StepId;
        /// <summary>세부 단계 (없으면 공정 전체 장면).</summary>
        public DetailStage Stage;
        public int StageIndex = -1;
        public int StageCount;
        public float Duration;
        /// <summary>공정 순서 (진행 막대 칸).</summary>
        public int StepIndex;
    }

    public static class DetailCatalog
    {
        public const float StageSeconds = 2.5f;
        /// <summary>변화가 핵심인 단계(혼련·건조·압착·쌓기·함침·충전)는 더 길게.</summary>
        public const float KeyStageSeconds = 4f;

        static readonly HashSet<string> keyStages = new HashSet<string>
        {
            "mixing/stir", "coating/dry", "rs/press", "lami_stack/stack", "azs/stack", "filling/wet", "formation/charge",
        };

        public static float SecondsOf(string stepId, string tag) =>
            keyStages.Contains(KindOf(stepId) + "/" + tag) ? KeyStageSeconds : StageSeconds;

        /// <summary>공정 id에서 양극/음극 접두어를 뗀 종류 (mixing, coating …).</summary>
        public static string KindOf(string stepId) =>
            stepId != null && stepId.Contains(".") ? stepId.Substring(stepId.IndexOf('.') + 1) : stepId;

        /// <summary>진행 막대 칸에 넣을 짧은 이름.</summary>
        public static string ShortName(string stepId)
        {
            string p = stepId.StartsWith("cathode") ? "양극 " : stepId.StartsWith("anode") ? "음극 " : "";
            switch (KindOf(stepId))
            {
                case "mixing": return p + "믹싱";
                case "coating": return p + "코팅";
                case "rs": return p + "압착";
                case "nd": return "노칭";
                case "lami_stack": return "적층";
                case "azs": return "AZS";
                case "pkg": return "실링";
                case "filling": return "주액";
                case "formation": return "충방전";
                case "aging_degassing": return "에이징";
            }
            return stepId;
        }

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
            ["rs"] = new[]
            {
                new DetailStage("feed", "시트 진입", "코팅된 전극 롤을 풀어 프레스로 보내요", new Vector3(-1.8f, 1.2f, 0), 2.0f, "press"),
                new DetailStage("press", "롤 압착", "두 롤 사이로 눌러 입자 사이 빈틈(공극)을 줄여요. 세게 누를수록 얇고 빽빽해져요", new Vector3(-0.6f, 1.6f, 0), 1.8f, "press"),
                new DetailStage("slit", "슬리팅", "원판 칼날로 정해진 폭으로 잘라요. 칼날이 닳으면 가장자리에 버가 생겨요", new Vector3(1.3f, 1.0f, 0), 1.6f, "notch"),
                new DetailStage("rewind", "되감기", "자른 전극을 감아 다음 공정으로 보내요", new Vector3(2.3f, 0.8f, 0), 1.8f, "press"),
            },
            ["nd"] = new[]
            {
                new DetailStage("feed", "시트 공급", "전극 롤을 노칭기로 보내요", new Vector3(-0.8f, 1.0f, 0), 2.0f, "notch"),
                new DetailStage("notch", "노칭", "레이저나 금형으로 탭 모양을 따내요", new Vector3(0, 1.6f, 0), 1.8f, "notch"),
                new DetailStage("transfer", "낱장 이송", "잘린 전극 낱장을 집어 옮겨요", new Vector3(0.8f, 1.2f, 0), 2.0f, "notch"),
                new DetailStage("dry", "진공 건조", "진공 챔버에서 남은 수분을 빼요. 수분은 전해액과 만나 가스를 만들어요", new Vector3(0, 0.8f, -2.2f), 2.0f, "wetting"),
            },
            ["lami_stack"] = new[]
            {
                new DetailStage("lami", "라미네이션", "분리막과 전극을 열과 압력으로 붙여요", new Vector3(-1.5f, 1.2f, 0), 1.8f, "stack"),
                new DetailStage("stack", "쌓기", "양극 → 분리막 → 음극 순서로 한 장씩 쌓아요. 정렬이 흔들리면 층이 어긋나요", new Vector3(0, 1.4f, 0), 1.8f, "stack"),
                new DetailStage("tab", "탭 정렬", "양극 탭은 한쪽 끝, 음극 탭은 반대쪽 끝에 모이도록 맞춰요 (양방향 셀)", new Vector3(0, 1.2f, 0.8f), 1.6f, "stack"),
            },
            ["azs"] = new[]
            {
                new DetailStage("fold", "Z 접기", "분리막을 Z자로 접으며 그 사이에 양극·음극을 번갈아 넣어요", new Vector3(0, 1.8f, 0), 2.0f, "stack"),
                new DetailStage("stack", "쌓기", "접을 때마다 한 층씩 쌓여요. 분리막이 느슨하면 주름이 생겨요", new Vector3(0, 1.3f, 0), 1.8f, "stack"),
                new DetailStage("press", "히트프레스", "쌓은 스택을 데우고 눌러 층을 붙여요", new Vector3(1.6f, 1.0f, 0), 1.8f, "stack"),
                new DetailStage("tab", "탭 정렬", "양극 탭은 한쪽 끝, 음극 탭은 반대쪽 끝에 모이도록 맞춰요 (양방향 셀)", new Vector3(0, 1.2f, 0.8f), 1.6f, "stack"),
            },
            ["pkg"] = new[]
            {
                new DetailStage("form", "파우치 성형", "알루미늄 파우치 필름을 컵 모양으로 눌러 만들어요", new Vector3(0, 1.1f, 0), 1.8f, "seal"),
                new DetailStage("insert", "스택 넣기", "전극 스택을 파우치 안에 넣어요", new Vector3(0, 1.2f, 0), 1.8f, "seal"),
                new DetailStage("seal", "3면 실링", "뜨거운 실링 바로 눌러 세 변을 붙여요. 온도·시간이 모자라면 새요", new Vector3(0, 1.6f, 0), 1.8f, "seal"),
            },
            ["filling"] = new[]
            {
                new DetailStage("vacuum", "진공", "셀 안 공기를 빼서 전해액이 잘 들어가게 해요", new Vector3(0.5f, 1.7f, 0.5f), 1.8f, "wetting"),
                new DetailStage("inject", "주입", "노즐이 내려와 정해진 양의 전해액을 넣어요", new Vector3(-0.2f, 1.4f, -0.2f), 1.6f, "wetting"),
                new DetailStage("wet", "함침", "전해액이 전극 구멍 속으로 스며들 때까지 기다려요", new Vector3(-0.2f, 1.0f, -0.2f), 1.6f, "wetting"),
            },
            ["formation"] = new[]
            {
                new DetailStage("load", "트레이 장착", "셀을 트레이에 꽂아 충방전기에 넣어요", new Vector3(0, 0.8f, -0.8f), 2.0f, "sei"),
                new DetailStage("charge", "첫 충전", "처음 충전할 때 음극 표면에 얇은 보호막(SEI)이 생겨요", new Vector3(0, 1.4f, -0.8f), 2.0f, "sei"),
                new DetailStage("discharge", "방전·측정", "방전하며 실제 용량을 재요. 보호막을 만드느라 쓴 만큼 용량이 줄어요", new Vector3(0, 2.0f, -0.8f), 2.0f, "sei"),
            },
            ["aging_degassing"] = new[]
            {
                new DetailStage("age", "에이징", "정해진 온도에서 며칠 보관하며 전해액이 고루 스미고 불량을 걸러요", new Vector3(0, 1.2f, -1.0f), 2.2f, "gas"),
                new DetailStage("degas", "디개싱", "포메이션 때 생긴 가스 주머니를 뚫어 가스를 빼요", new Vector3(1.6f, 0.6f, 0.4f), 1.8f, "gas"),
                new DetailStage("reseal", "재실링", "가스를 뺀 자리를 다시 붙이고 주머니를 잘라내요", new Vector3(0.8f, 1.0f, 0), 2.0f, "seal"),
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
                case "rs": return new[] { "porosity", "thickness_um" };
                case "nd": return new[] { "residual_moisture_ppm", "sheet_width_mm" };
                case "lami_stack":
                case "azs": return new[] { "n_layers", "overhang_margin_mm" };
                case "pkg": return new[] { "cell_thickness_mm", "seal_strength_idx" };
                case "filling": return new[] { "electrolyte_g", "wetting_idx" };
                case "formation": return new[] { "ice_pct", "sei_quality_idx" };
                case "aging_degassing": return new[] { "aging_capacity_factor_pct", "residual_gas_idx" };
            }
            return Array.Empty<string>();
        }
    }

    public static class ProductionTimeline
    {
        /// <summary>공정 따라가기: 공정 하나당 1배속 초.</summary>
        public const float FollowSeconds = 3f;
        /// <summary>전체 흐름: 라인 전체 1배속 초.</summary>
        public const float OverviewSeconds = 20f;

        /// <param name="detailSteps">공정 상세에서 세부 단계로 볼 공정. null이면 전부 (R-40).</param>
        public static List<Segment> Build(IList<string> chain, ViewMode mode, ICollection<string> detailSteps = null)
        {
            var list = new List<Segment>();
            for (int i = 0; i < chain.Count; i++)
            {
                var id = chain[i];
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
                list.Add(new Segment
                {
                    StepId = id, StepIndex = i,
                    Duration = mode == ViewMode.Overview ? OverviewSeconds / Math.Max(1, chain.Count) : FollowSeconds,
                });
            }
            return list;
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
