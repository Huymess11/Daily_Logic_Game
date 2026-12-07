using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Games;
using DailyLogic.Meta.Training;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Chế độ luyện tập: chọn trò, xem cấp kỹ năng, chọn bậc (Dễ/Vừa/Khó/Chuyên gia) và chọn màn.
    /// Mỗi bậc có 300 màn nên lưới chia trang, mỗi trang 20 màn; mở cửa sổ thì nhảy tới trang có màn tiếp theo.
    /// </summary>
    public sealed class TrainingWindow : UiWindow
    {
        private const int MaxTiers = 4;
        private const int PageSize = 20;
        private int StageCount => Game.TrainingTiers[_tier].Stages;
        private int PageCount => (StageCount + PageSize - 1) / PageSize;

        private TrainingFacade _training;
        private GameLauncher _launcher;
        private List<IPuzzleGame> _games;
        private EventBus _events;
        private IDisposable _subscription;

        private int _gameIndex;
        private int _tier;
        private int _page;
        private Text _pageLabel;
        private Button _prevPage;
        private Button _nextPage;

        private readonly List<Button> _gameTabs = new();
        private readonly Button[] _tierTabs = new Button[MaxTiers];
        private readonly Button[] _stages = new Button[PageSize];
        private Text _skillLevel;
        private Text _skillExp;
        private RectTransform _expFill;
        private Text _tierInfo;
        private Text _continueLabel;
        private Button _continue;

        [Inject]
        public void Construct(TrainingFacade training, GameLauncher launcher, IReadOnlyList<IPuzzleGame> games, EventBus events)
        {
            _training = training;
            _launcher = launcher;
            _games = games.Where(g => g.InTraining).ToList();
            _events = events;
        }

        private IPuzzleGame Game => _games[_gameIndex];

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);

            var top = UiFactory.Rect("TopBar", Root);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-96, 130);
            top.anchoredPosition = new Vector2(0, -90);
            var back = Ui.Button("Back", top, Loc.T("Trở về"), () => Windows.Back(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 36);
            var backRt = (RectTransform)back.transform;
            backRt.anchorMin = new Vector2(0, 0);
            backRt.anchorMax = new Vector2(0.22f, 1);
            backRt.offsetMin = backRt.offsetMax = Vector2.zero;
            var title = Ui.Label("Title", top, Loc.T("Luyện tập"), 56, ColorRole.TextPrimary, bold: true);
            UiFactory.Stretch(title.rectTransform);

            var content = UiFactory.Stretch(UiFactory.Rect("Content", Root), 56, 260, 56, 60);
            UiFactory.Vertical(content.gameObject, 24);

            // Chọn trò
            // Nhiều trò thì xếp tab thành lưới 5 cột.
            var gameRow = UiFactory.Rect("Games", content);
            var tabRows = (_games.Count + 4) / 5;
            Ui.Size(gameRow, tabRows * 76 + (tabRows - 1) * 12);
            var tabGrid = gameRow.gameObject.AddComponent<GridLayoutGroup>();
            tabGrid.cellSize = new Vector2(184, 76);
            tabGrid.spacing = new Vector2(12, 12);
            tabGrid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            tabGrid.constraintCount = 5;
            tabGrid.childAlignment = TextAnchor.UpperCenter;
            for (var i = 0; i < _games.Count; i++)
            {
                var index = i;
                _gameTabs.Add(Ui.Button("Game", gameRow, _games[i].DisplayName, () => SelectGame(index), fontSize: 32));
            }

            // Cấp kỹ năng
            var skill = Ui.Panel("Skill", content, ColorRole.Surface);
            Ui.Size(skill, 200);
            _skillLevel = Ui.Label("Level", skill.transform, "", 52, ColorRole.TextPrimary, TextAnchor.UpperLeft, bold: true);
            UiFactory.Stretch(_skillLevel.rectTransform, 48, 32, 48, 90);
            _skillExp = Ui.Label("Exp", skill.transform, "", 32, ColorRole.TextSecondary, TextAnchor.UpperRight);
            UiFactory.Stretch(_skillExp.rectTransform, 48, 44, 48, 90);
            var bar = Ui.Panel("Bar", skill.transform, ColorRole.SurfaceAlt);
            UiFactory.Stretch(bar.rectTransform, 48, 130, 48, 40);
            var fill = Ui.Panel("Fill", bar.transform, ColorRole.Accent);
            _expFill = fill.rectTransform;
            _expFill.anchorMin = Vector2.zero;
            _expFill.anchorMax = new Vector2(0, 1);
            _expFill.offsetMin = _expFill.offsetMax = Vector2.zero;

            // Chọn bậc
            var tierRow = UiFactory.Rect("Tiers", content);
            Ui.Size(tierRow, 110);
            UiFactory.Horizontal(tierRow.gameObject, 20);
            for (var t = 0; t < MaxTiers; t++)
            {
                var tier = t;
                _tierTabs[t] = Ui.Button("Tier", tierRow, "", () => SelectTier(tier), fontSize: 34);
            }

            _tierInfo = Ui.Label("TierInfo", content, "", 32, ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_tierInfo, 96);

            // Chuyển trang màn
            var pageRow = UiFactory.Rect("Pages", content);
            Ui.Size(pageRow, 90);
            UiFactory.Horizontal(pageRow.gameObject, 20).childForceExpandWidth = false;
            _prevPage = Ui.Button("Prev", pageRow, "<", () => ChangePage(-1), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 44);
            Ui.Size(_prevPage, 90, 160);
            _pageLabel = Ui.Label("Page", pageRow, "", 36, ColorRole.TextPrimary, bold: true);
            Ui.Size(_pageLabel, 90, 520);
            _nextPage = Ui.Button("Next", pageRow, ">", () => ChangePage(1), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 44);
            Ui.Size(_nextPage, 90, 160);

            // Lưới màn
            var grid = UiFactory.Rect("Stages", content);
            Ui.Size(grid, 4 * 140 + 3 * 20);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(170, 140);
            layout.spacing = new Vector2(22, 20);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 5;
            layout.childAlignment = TextAnchor.UpperCenter;
            for (var s = 0; s < _stages.Length; s++)
            {
                var stage = s;
                _stages[s] = Ui.Button("Stage", grid, "", () => Play(_page * PageSize + stage),
                    ColorRole.Surface, ColorRole.TextPrimary, 44);
            }

            _continue = Ui.Button("Continue", content, "", () => Play(_training.NextStage(Game.Id, _tier, StageCount)), fontSize: 44);
            Ui.Size(_continue, 124);
            _continueLabel = _continue.GetComponentInChildren<Text>();

            _subscription = _events.Subscribe<TrainingProgressEvent>(_ => Refresh());
        }

        protected override void OnShow()
        {
            JumpToNextStage();
            Refresh();
        }

        private void JumpToNextStage() => _page = _training.NextStage(Game.Id, _tier, StageCount) / PageSize;

        private void ChangePage(int delta)
        {
            _page = Mathf.Clamp(_page + delta, 0, PageCount - 1);
            Refresh();
        }

        /// <summary>Mở thẳng vào danh sách màn của một trò (bấm số màn trên thẻ trò ở trang chủ).</summary>
        public void ShowGame(string gameId)
        {
            var index = _games.FindIndex(g => g.Id == gameId);
            if (index >= 0) SelectGame(index);
        }

        private void SelectGame(int index)
        {
            _gameIndex = index;
            _tier = 0;
            JumpToNextStage();
            Refresh();
        }

        private void SelectTier(int tier)
        {
            if (!_training.IsTierUnlocked(Game.Id, tier)) return;
            _tier = tier;
            JumpToNextStage();
            Refresh();
        }

        private void Play(int stage)
        {
            if (!_training.IsStageUnlocked(Game.Id, _tier, stage)) return;
            _launcher.StartTraining(Game, _tier, stage);
        }

        private void Refresh()
        {
            var game = Game;
            var tiers = game.TrainingTiers;

            for (var i = 0; i < _gameTabs.Count; i++)
            {
                var selected = i == _gameIndex;
                Ui.SetRole(_gameTabs[i].targetGraphic, selected ? ColorRole.Accent : ColorRole.SurfaceAlt);
                Ui.SetRole(_gameTabs[i].GetComponentInChildren<Text>(), selected ? ColorRole.AccentText : ColorRole.TextPrimary);
            }

            var skill = _training.Skill(game.Id);
            _skillLevel.text = Loc.F("{0} · cấp kỹ năng {1}", game.DisplayName, skill.Level);
            _skillExp.text = $"{skill.ExpIntoLevel}/{skill.ExpForNextLevel} EXP";
            _expFill.anchorMax = new Vector2(Mathf.Clamp01((float)skill.ExpIntoLevel / skill.ExpForNextLevel), 1);

            for (var t = 0; t < MaxTiers; t++)
            {
                var tab = _tierTabs[t];
                tab.gameObject.SetActive(t < tiers.Count);
                if (t >= tiers.Count) continue;
                var unlocked = _training.IsTierUnlocked(game.Id, t);
                var selected = t == _tier;
                tab.GetComponentInChildren<Text>().text = tiers[t].Name;
                Ui.SetRole(tab.targetGraphic, selected ? ColorRole.Accent : ColorRole.SurfaceAlt);
                Ui.SetRole(tab.GetComponentInChildren<Text>(),
                    selected ? ColorRole.AccentText : unlocked ? ColorRole.TextPrimary : ColorRole.TextSecondary);
            }

            var tierInfo = tiers[_tier];
            var done = _training.CompletedCount(game.Id, _tier);
            var nextTierHint = _tier + 1 < tiers.Count && !_training.IsTierUnlocked(game.Id, _tier + 1)
                ? Loc.F(" · xong {0} màn để mở bậc {1}", TrainingFacade.StagesToUnlockNextTier, tiers[_tier + 1].Name)
                : "";
            _tierInfo.text = Loc.F("{0}. Mỗi màn +{1} EXP.\n", tierInfo.Description, TrainingFacade.ExpFor(_tier)) +
                             Loc.F("Đã xong {0}/{1} màn{2}", done, StageCount, nextTierHint);

            var first = _page * PageSize;
            _pageLabel.text = Loc.F("Màn {0}–{1}", first + 1, Mathf.Min(first + PageSize, StageCount));
            _prevPage.interactable = _page > 0;
            _nextPage.interactable = _page < PageCount - 1;
            for (var s = 0; s < _stages.Length; s++)
            {
                var stage = first + s;
                var button = _stages[s];
                button.gameObject.SetActive(stage < StageCount);
                if (stage >= StageCount) continue;
                button.GetComponentInChildren<Text>().text = (stage + 1).ToString();
                var completed = _training.IsCompleted(game.Id, _tier, stage);
                var unlocked = _training.IsStageUnlocked(game.Id, _tier, stage);
                button.interactable = unlocked;
                Ui.SetRole(button.targetGraphic, completed ? ColorRole.Accent : unlocked ? ColorRole.Surface : ColorRole.SurfaceAlt);
                Ui.SetRole(button.GetComponentInChildren<Text>(),
                    completed ? ColorRole.AccentText : unlocked ? ColorRole.TextPrimary : ColorRole.TextSecondary);
            }

            var next = _training.NextStage(game.Id, _tier, StageCount);
            var allDone = done >= StageCount;
            _continueLabel.text = allDone ? Loc.T("Đã xong cả bậc · chơi lại màn cuối") : Loc.F("Chơi màn {0}", next + 1);
        }

        private void OnDestroy() => _subscription?.Dispose();
    }
}
