using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Training;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Thống kê theo từng trò: chỉ số đề hằng ngày, biểu đồ 14 ngày gần nhất, luyện tập và thử thách.
    /// Nội dung được dựng lại mỗi lần mở hoặc đổi trò, vì dữ liệu ít và đơn giản hơn việc cập nhật từng phần.
    /// </summary>
    public sealed class StatisticsWindow : UiWindow
    {
        private const int ChartDays = 14;

        private ProgressFacade _progress;
        private TrainingFacade _training;
        private ChallengeFacade _challenges;
        private IReadOnlyList<IPuzzleGame> _games;
        private ITimeService _time;

        private int _gameIndex;
        private readonly List<Button> _tabs = new();
        private RectTransform _content;

        [Inject]
        public void Construct(ProgressFacade progress, TrainingFacade training, ChallengeFacade challenges,
            IReadOnlyList<IPuzzleGame> games, ITimeService time)
        {
            _progress = progress;
            _training = training;
            _challenges = challenges;
            _games = games;
            _time = time;
        }

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);
            BuildTopBar(Loc.T("Thống kê"));

            var tabs = UiFactory.Rect("Tabs", Root);
            tabs.anchorMin = new Vector2(0, 1);
            tabs.anchorMax = new Vector2(1, 1);
            tabs.pivot = new Vector2(0.5f, 1);
            var rows = (_games.Count + 3) / 4;
            var tabsHeight = rows * 84 + (rows - 1) * 12;
            tabs.sizeDelta = new Vector2(-112, tabsHeight);
            tabs.anchoredPosition = new Vector2(0, -250);
            var grid = tabs.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(233, 84);
            grid.spacing = new Vector2(12, 12);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            grid.childAlignment = TextAnchor.UpperCenter;
            for (var i = 0; i < _games.Count; i++)
            {
                var index = i;
                _tabs.Add(Ui.Button("Tab", tabs, _games[i].DisplayName, () =>
                {
                    _gameIndex = index;
                    Refresh();
                }, fontSize: 32));
            }

            _content = Ui.ScrollContent(Root, 250 + tabsHeight + 24, new RectOffset(56, 56, 10, 80), 28);
        }

        private void BuildTopBar(string titleText)
        {
            var top = UiFactory.Rect("TopBar", Root);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-96, 130);
            top.anchoredPosition = new Vector2(0, -90);
            var back = Ui.Button("Back", top, Loc.T("Trở về"), () => Windows.Back(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 36);
            var rt = (RectTransform)back.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0.22f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            UiFactory.Stretch(Ui.Label("Title", top, titleText, 56, ColorRole.TextPrimary, bold: true).rectTransform);
        }

        protected override void OnShow() => Refresh();

        private void Refresh()
        {
            for (var i = 0; i < _tabs.Count; i++)
            {
                var selected = i == _gameIndex;
                Ui.SetRole(_tabs[i].targetGraphic, selected ? ColorRole.Accent : ColorRole.SurfaceAlt);
                Ui.SetRole(_tabs[i].GetComponentInChildren<Text>(), selected ? ColorRole.AccentText : ColorRole.TextPrimary);
            }

            foreach (Transform child in _content) Destroy(child.gameObject);
            var game = _games[_gameIndex];

            Section(Loc.T("Đề hằng ngày"));
            var best = _progress.BestTime(game.Id);
            var average = _progress.AverageTime(game.Id);
            TileGrid(
                (Loc.T("Đã giải"), _progress.SolvedCount(game.Id).ToString()),
                (Loc.T("Chuỗi hiện tại"), _progress.CurrentStreak(game.Id).ToString()),
                (Loc.T("Chuỗi dài nhất"), _progress.BestStreak(game.Id).ToString()),
                (Loc.T("Nhanh nhất"), best.HasValue ? UiFactory.FormatTime(best.Value) : "–"),
                (Loc.T("Trung bình"), average.HasValue ? UiFactory.FormatTime(average.Value) : "–"),
                (Loc.T("30 ngày qua"), $"{_progress.OnTimeDaysInLast(game.Id, 30)}/30"));

            Chart(game);

            Section(Loc.T("Luyện tập"));
            var skill = _training.Skill(game.Id);
            var tiers = string.Join(" · ", game.TrainingTiers.Select((tier, i) =>
                $"{tier.Name} {_training.CompletedCount(game.Id, i)}/{tier.Stages}"));
            Line(Loc.F("Cấp kỹ năng {0} ({1}/{2} EXP)\n{3}", skill.Level, skill.ExpIntoLevel, skill.ExpForNextLevel, tiers));

            Section(Loc.T("Thử thách"));
            Line(string.Join(" · ", ChallengeDefinition.All.Select(c => Loc.F("{0}: thắng {1} lần", c.Name, _challenges.WinsFor(game.Id, c.Type)))));
        }

        private void Section(string title) =>
            Ui.Size(Ui.Label("Section", _content, title, 44, ColorRole.TextPrimary, TextAnchor.LowerLeft, bold: true), 80);

        private void Line(string text) =>
            Ui.Size(Ui.Label("Line", _content, text, 34, ColorRole.TextSecondary, TextAnchor.UpperLeft), 100);

        private void TileGrid(params (string caption, string value)[] tiles)
        {
            var grid = UiFactory.Rect("Tiles", _content);
            Ui.Size(grid, 2 * 180 + 20);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(305, 180);
            layout.spacing = new Vector2(20, 20);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 3;
            foreach (var (caption, value) in tiles)
            {
                var tile = Ui.Panel("Tile", grid, ColorRole.Surface);
                var v = Ui.Label("Value", tile.transform, value, 60, ColorRole.AccentInk, bold: true);
                UiFactory.Stretch(v.rectTransform, 12, 24, 12, 70);
                var c = Ui.Label("Caption", tile.transform, caption, 28, ColorRole.TextSecondary);
                UiFactory.Stretch(c.rectTransform, 12, 116, 12, 20);
            }
        }

        /// <summary>
        /// Biểu đồ cột 14 ngày: chiều cao = thời gian giải (so với ngày lâu nhất), cột đậm = giải đúng ngày,
        /// cột nhạt = giải bù sau, vạch mỏng = chưa giải.
        /// </summary>
        private void Chart(IPuzzleGame game)
        {
            var card = Ui.Panel("Chart", _content, ColorRole.Surface);
            Ui.Size(card, 520);
            var title = Ui.Label("Title", card.transform, Loc.F("{0} ngày gần nhất · thời gian giải", ChartDays), 32,
                ColorRole.TextSecondary, TextAnchor.UpperLeft);
            UiFactory.Stretch(title.rectTransform, 40, 28, 40, 440);

            var area = UiFactory.Stretch(UiFactory.Rect("Bars", card.transform), 40, 100, 40, 120);
            var today = _time.Today;
            var records = new DayRecord[ChartDays];
            var max = 60f;
            for (var i = 0; i < ChartDays; i++)
            {
                _progress.TryGetDay(game.Id, today.AddDays(-(ChartDays - 1 - i)), out records[i]);
                if (records[i] != null) max = Mathf.Max(max, records[i].Seconds);
            }

            var accent = Ui.Theme.Get(ColorRole.Accent);
            for (var i = 0; i < ChartDays; i++)
            {
                var slot = UiFactory.Rect("Day", area);
                slot.anchorMin = new Vector2((float)i / ChartDays, 0);
                slot.anchorMax = new Vector2((i + 1f) / ChartDays, 1);
                slot.offsetMin = new Vector2(6, 0);
                slot.offsetMax = new Vector2(-6, 0);

                var bar = Ui.Panel("Bar", slot, ColorRole.Accent, rounded: false);
                var record = records[i];
                var height = record == null ? 0.015f : Mathf.Clamp(record.Seconds / max, 0.06f, 1f);
                bar.rectTransform.anchorMin = Vector2.zero;
                bar.rectTransform.anchorMax = new Vector2(1, height);
                bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
                if (record == null) Ui.SetRole(bar, ColorRole.Border);
                else if (!record.OnTime) bar.color = new Color(accent.r, accent.g, accent.b, 0.4f);

                var day = today.AddDays(-(ChartDays - 1 - i)).ToDateTime().Day;
                var label = Ui.Label("Label", slot, day.ToString(), 22, ColorRole.TextSecondary);
                label.rectTransform.anchorMin = new Vector2(0, 0);
                label.rectTransform.anchorMax = new Vector2(1, 0);
                label.rectTransform.sizeDelta = new Vector2(20, 40);
                label.rectTransform.anchoredPosition = new Vector2(0, -34);
            }

            var legend = Ui.Label("Legend", card.transform, Loc.T("Cột đậm: giải đúng ngày · cột nhạt: giải bù · vạch mỏng: chưa giải"),
                24, ColorRole.TextSecondary, TextAnchor.LowerLeft);
            UiFactory.Stretch(legend.rectTransform, 40, 470, 40, 14);
        }
    }
}
