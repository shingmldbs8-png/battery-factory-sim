// 메인 메뉴: 난이도, 셀 형식(파우치·원통형), 새로 시작·이어하기, 버전 표시.
using System.Collections.Generic;
using BatteryFactory.Sim;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace BatteryFactory.App
{
    [RequireComponent(typeof(UIDocument))]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class MainMenuController : MonoBehaviour
    {
        public const string SceneName = "MainMenu";

        string level = Levels.Beginner;
        string cellType = "pouch";
        LayoutController layout;

        static readonly Dictionary<string, string> LevelDesc = new Dictionary<string, string>
        {
            [Levels.Beginner] = "추천 조건 세트로 시작하고, 결과를 ↑↓ 화살표와 한 줄 이유로 봐요.",
            [Levels.Intermediate] = "조건을 직접 조절하고 트레이드오프를 그래프로 확인해요.",
            [Levels.Advanced] = "모든 조건과 수식·출처를 보며 목표 스펙을 맞춰요.",
        };

        void Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            UiKit.ApplyKoreanFont(root);
            DeviceProfile.ApplyScale(GetComponent<UIDocument>());
            var app = root.Q("app");
            layout = new LayoutController(app);

            if (GameSession.HasSave)
            {
                GameSession.Load();
                level = GameSession.Level;
                cellType = GameSession.CellType;
            }

            var desc = root.Q<Label>("level-desc");
            desc.text = LevelDesc[level];
            root.Q("level-group").Add(UiKit.Segmented(new List<(string, string, bool)>
            {
                (Levels.Beginner, "초급", true), (Levels.Intermediate, "중급", true), (Levels.Advanced, "고급", true),
            }, level, id => { level = id; desc.text = LevelDesc[id]; }));

            root.Q("type-group").Add(UiKit.Segmented(new List<(string, string, bool)>
            {
                ("pouch", "파우치", true), ("prismatic", "각형 (준비 중)", false), ("cylindrical", "원통형", true),
            }, cellType, id => cellType = id));

            root.Q<Button>("btn-new").clicked += () =>
            {
                GameSession.NewGame(level, cellType);
                SceneManager.LoadScene(FactoryController.SceneName);
            };
            var cont = root.Q<Button>("btn-continue");
            var summary = GameSession.SaveSummary();
            cont.SetEnabled(summary != null);
            cont.text = summary != null ? $"이어하기  ({summary})" : "이어하기 (저장 없음)";
            cont.clicked += () =>
            {
                if (GameSession.Load()) SceneManager.LoadScene(FactoryController.SceneName);
            };
            root.Q<Button>("btn-quit").clicked += Application.Quit;

            string table = "?";
            try { table = GameSession.Backend.Initialize().Result.TableVersion; }
            catch (System.Exception e) { root.Q<Label>("error").text = "내장 데이터를 읽지 못했어요. 다시 설치해 주세요. (" + e.Message + ")"; }
            root.Q<Label>("version").text = $"v{Application.version} · API {SimEngine.ApiVersion} · 계산표 {table} · 오프라인";
        }

        void Update() => layout?.Tick();
    }
}
