// 학습 패널: content의 카드·퀴즈를 난이도별로 보여준다.
// 콘텐츠가 아직 없으면(03_content 전) 공정 설명과 방향표(조건 → 결과 ↑↓)를 대신 보여준다.
using System.Linq;
using BatteryFactory.Sim;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    public sealed class LearnPanel : SidePanel
    {
        public string StepId;

        public LearnPanel() : base("learn-panel") { }

        public override void Refresh() => Build();

        async void Build()
        {
            Root.Clear();
            var topic = UiText.ContentTopic(StepId);
            var step = GameSession.GetStepsSync()?.Steps.FirstOrDefault(s => s.Id == StepId);
            Root.Add(UiKit.Label("학습 · " + (step?.Name ?? "재료와 셀 기초"), "panel-title"));
            Root.Add(UiKit.Label(UiText.LevelName(GameSession.Level) + " 단계", "muted"));

            ContentResponse content = null;
            try { content = await GameSession.Backend.GetContent(topic, GameSession.Level); }
            catch (SimError e) when (e.Code == "content_not_ready") { }
            catch (SimError e) { Root.Add(UiKit.Label("콘텐츠 오류: " + e.Message, "error")); }

            if (content != null && (content.Cards.Count > 0 || content.Quizzes.Count > 0))
            {
                foreach (var c in content.Cards) Root.Add(Card(c));
                if (content.Quizzes.Count > 0) Root.Add(UiKit.Section("퀴즈"));
                foreach (var q in content.Quizzes) Root.Add(Quiz(q));
                return;
            }

            Root.Add(UiKit.Label("학습 카드·퀴즈는 준비 중이에요 (콘텐츠 단계에서 추가). 지금은 공정 설명과 방향표를 보여줘요.", "notice"));
            if (step == null)
            {
                Root.Add(UiKit.Label("라인에서 설비를 고르면 그 공정의 설명이 나와요.", "muted"));
                return;
            }
            if (!string.IsNullOrEmpty(step.Explain)) Root.Add(UiKit.Label(step.Explain, "explain"));

            Root.Add(UiKit.Section("이 공정의 원리: 값이 커지면? (방향표)"));
            bool advanced = GameSession.Level == Levels.Advanced;
            foreach (var t in step.Trends)
            {
                var spec = step.Inputs.FirstOrDefault(i => i.Name == t.Input);
                var row = UiKit.Box("trend-row");
                var title = UiKit.Box("effect-title");
                title.Add(UiKit.Label((spec?.Label ?? t.Input) + " ↑", "trend-input"));
                title.Add(UiKit.Arrow(t.Direction));
                title.Add(UiKit.Label(SimLabels.Metric(t.Metric), "trend-metric"));
                row.Add(title);
                row.Add(UiKit.Label(t.Reason, "effect-reason"));
                if (advanced && t.Sources.Count > 0) row.Add(UiKit.Label("출처: " + SourceCatalog.Join(t.Sources), "source"));
                Root.Add(row);
            }
        }

        static VisualElement Card(ContentCard c)
        {
            var card = UiKit.Box("learn-card");
            card.Add(UiKit.Label(c.Title, "card-title"));
            card.Add(UiKit.Label(c.Body, "card-body"));
            if (c.Sources.Count > 0) card.Add(UiKit.Label("출처: " + SourceCatalog.Join(c.Sources), "source"));
            return card;
        }

        static VisualElement Quiz(ContentQuiz q)
        {
            var box = UiKit.Box("quiz");
            box.Add(UiKit.Label(q.Question, "quiz-q"));
            var feedback = UiKit.Label("", "quiz-feedback");
            for (int i = 0; i < q.Choices.Count; i++)
            {
                int idx = i;
                Button b = null;
                b = UiKit.Button(q.Choices[i], () =>
                {
                    bool ok = idx == q.AnswerIndex;
                    foreach (var child in box.Query<Button>().ToList()) child.RemoveFromClassList("wrong");
                    b.AddToClassList(ok ? "right" : "wrong");
                    feedback.text = (ok ? "정답! " : "아쉬워요. ") + q.Explanation;
                }, "quiz-choice");
                box.Add(b);
            }
            box.Add(feedback);
            return box;
        }
    }
}
