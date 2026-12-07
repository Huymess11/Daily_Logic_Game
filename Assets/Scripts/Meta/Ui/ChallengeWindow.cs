using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Games;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>Thử thách hôm nay: mỗi loại thử thách × mỗi trò là một đề riêng, đổi mỗi ngày.</summary>
    public sealed class ChallengeWindow : UiWindow
    {
        private ChallengeFacade _challenges;
        private GameLauncher _launcher;
        private IReadOnlyList<IPuzzleGame> _games;
        private ITimeService _time;
        private EventBus _events;
        private IDisposable _subscription;

        private Text _summary;
        private readonly List<Row> _rows = new();

        private sealed class Row
        {
            public IPuzzleGame Game;
            public ChallengeDefinition Challenge;
            public Text Status;
            public Text PlayLabel;
        }

        [Inject]
        public void Construct(ChallengeFacade challenges, GameLauncher launcher, IReadOnlyList<IPuzzleGame> games,
            ITimeService time, EventBus events)
        {
            _challenges = challenges;
            _launcher = launcher;
            _games = games; // mỗi loại thử thách tự chọn trò nào có (ChallengeDefinition.Supports)
            _time = time;
            _events = events;
        }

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
            UiFactory.Stretch(Ui.Label("Title", top, Loc.T("Thử thách"), 56, ColorRole.TextPrimary, bold: true).rectTransform);

            // Cuộn được: mỗi trò thêm 2 hàng (một cho mỗi loại thử thách).
            var content = Ui.ScrollContent(Root, 250, new RectOffset(56, 56, 10, 80), 28);

            _summary = Ui.Label("Summary", content, "", 36, ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_summary, 100);

            foreach (var challenge in ChallengeDefinition.All)
            {
                var card = Ui.Panel(challenge.Name, content, ColorRole.Surface);
                UiFactory.Vertical(card.gameObject, 12, new RectOffset(48, 48, 36, 36));
                Ui.Size(Ui.Label("Name", card.transform, challenge.Name, 52, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true), 70);
                Ui.Size(Ui.Label("Description", card.transform, challenge.Description, 31, ColorRole.TextSecondary, TextAnchor.UpperLeft), 90);
                foreach (var game in _games)
                    if (challenge.Supports(game))
                        _rows.Add(CreateRow(card.transform, game, challenge));
            }

            _subscription = _events.Subscribe<ChallengeProgressEvent>(_ => Refresh());
        }

        private Row CreateRow(Transform parent, IPuzzleGame game, ChallengeDefinition challenge)
        {
            var row = UiFactory.Rect(game.DisplayName, parent);
            Ui.Size(row, 116);
            UiFactory.Horizontal(row.gameObject, 20).childForceExpandWidth = false;

            var name = Ui.Label("Game", row, game.DisplayName, 40, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true);
            Ui.Size(name, width: 170);
            var status = Ui.Label("Status", row, "", 32, ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(status, flexibleWidth: 1);
            var play = Ui.Button("Play", row, "", () => _launcher.StartChallenge(game, _time.Today, challenge), fontSize: 38);
            Ui.Size(play, width: 230);

            return new Row { Game = game, Challenge = challenge, Status = status, PlayLabel = play.GetComponentInChildren<Text>() };
        }

        protected override void OnShow() => Refresh();

        private void Refresh()
        {
            var today = _time.Today;
            var total = _rows.Count;
            _summary.text = Loc.F("Đề đổi mỗi ngày · hôm nay thắng {0}/{1} · ", _challenges.WinsOn(today), total) +
                            Loc.F("tổng cộng {0} lần thắng", _challenges.TotalWins);

            foreach (var row in _rows)
            {
                var record = _challenges.Get(row.Game.Id, today, row.Challenge.Type);
                var rule = RuleText(row.Game, row.Challenge, today);

                if (record == null) row.Status.text = Loc.F("{0} · chưa chơi", rule);
                else if (record.Won) row.Status.text = Loc.F("Thắng trong {0}", UiFactory.FormatTime(record.BestSeconds));
                else row.Status.text = Loc.F("{0} · thua {1} lần", rule, record.Attempts);

                row.PlayLabel.text = record is { Won: true } ? Loc.T("Chơi lại") : Loc.T("Chơi");
            }
        }

        /// <summary>Tóm tắt luật của một hàng: cỡ lưới và giới hạn (giờ, mạng, số đề).</summary>
        private static string RuleText(IPuzzleGame game, ChallengeDefinition challenge, DateId date)
        {
            switch (challenge.Type)
            {
                case ChallengeType.Race:
                    RaceSettings.TryGet(game.Id, out var race);
                    return Loc.F("{0} đề · +{1:0}s/đề", race.GoalFor(game.Id, date), race.SecondsPerLevel);
                case ChallengeType.Big:
                    return Loc.F("{0}×{1}", game.BigSize, game.BigSize);
            }
            var size = game.TrainingTiers[challenge.TierFor(game)].Size;
            return challenge.Type switch
            {
                ChallengeType.TimeAttack => Loc.F("{0}×{1} · {2}", size, size, UiFactory.FormatTime(TimeLimitCondition.LimitFor(size))),
                ChallengeType.ThreeLives => Loc.F("{0}×{1} · {2} mạng", size, size, LivesCondition.StartLives),
                _ => Loc.F("{0}×{1} · khó nhất", size, size),
            };
        }

        private void OnDestroy() => _subscription?.Dispose();
    }
}
