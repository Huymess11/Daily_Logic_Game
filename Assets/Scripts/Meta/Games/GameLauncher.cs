using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Gallery;
using DailyLogic.Games.Pixel;
using DailyLogic.Meta.Praise;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Training;
using DailyLogic.Meta.Tutorials;
using DailyLogic.Meta.Ui;
using VContainer;

namespace DailyLogic.Meta.Games
{
    public readonly struct GameResult
    {
        public readonly string GameId;
        public readonly float Seconds;
        public readonly int Undos;
        public readonly int Hints;

        /// <summary>Số ô của bàn, để tính thời gian chuẩn khi khen.</summary>
        public readonly int Cells;

        public GameResult(string gameId, float seconds, int undos, int hints, int cells)
        {
            Cells = cells;
            GameId = gameId;
            Seconds = seconds;
            Undos = undos;
            Hints = hints;
        }

        public string DetailsText
        {
            get
            {
                var undo = Undos == 0 ? Loc.T("không hoàn tác") : Loc.F("hoàn tác {0} lần", Undos);
                var hints = Hints == 0 ? Loc.T("không dùng gợi ý") : Loc.F("{0} gợi ý", Hints);
                return $"{undo} · {hints}";
            }
        }
    }

    /// <summary>
    /// Cổng duy nhất mà ván chơi nói chuyện với phần meta. Ván chơi không biết mình đang ở chế độ nào:
    /// mỗi chế độ (hằng ngày, luyện tập...) là một bridge riêng.
    /// </summary>
    public interface IGameBridge
    {
        string Title { get; }
        void Finish(GameResult result);

        /// <summary>Ván bị thua theo điều kiện thua (hết giờ, hết mạng). Chế độ không có điều kiện thua thì bỏ qua.</summary>
        void Lose(GameResult result, ILoseCondition condition);

        void Quit();
    }

    /// <summary>Luật riêng của chế độ cho một ván: có gợi ý không, có lưu ván dở không.</summary>
    public sealed class SessionRules
    {
        public bool HintsAllowed { get; }
        public bool SaveProgress { get; }

        public SessionRules(bool hintsAllowed, bool saveProgress)
        {
            HintsAllowed = hintsAllowed;
            SaveProgress = saveProgress;
        }

        public static readonly SessionRules Relaxed = new(true, true);
        public static readonly SessionRules Challenge = new(false, false);
    }

    /// <summary>Đề hằng ngày: lưu tiến độ ngày, tính streak, mở kết quả.</summary>
    public sealed class DailyGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly DateId _date;
        private readonly ProgressFacade _progress;
        private readonly UiService _ui;
        private readonly GameLauncher _launcher;
        private readonly ITimeService _time;
        private readonly PraiseService _praise;

        private readonly int _index;

        public DailyGameBridge(IPuzzleGame game, DateId date, int index, ProgressFacade progress, UiService ui,
            GameLauncher launcher, ITimeService time, PraiseService praise)
        {
            _index = index;
            _praise = praise;
            _game = game;
            _date = date;
            _progress = progress;
            _ui = ui;
            _launcher = launcher;
            _time = time;
        }

        public string Title => _game.DailyPuzzles > 1
            ? Loc.F("{0} · {1} · đề {2}/{3}", _game.DisplayName, _date.ToDateTime().ToString("dd/MM"), _index + 1, _game.DailyPuzzles)
            : $"{_game.DisplayName} · {_date.ToDateTime().ToString("dd/MM")}";

        public void Finish(GameResult result)
        {
            if (_index > 0)
            {
                FinishExtra(result);
                return;
            }
            var previousBest = _progress.BestTime(result.GameId);
            _progress.RecordSolved(result.GameId, _date, result.Seconds, result.Hints, result.Undos);
            var praise = _praise.For(result.Cells, result.Seconds, previousBest, result.Hints, result.Undos);
            var details = previousBest.HasValue && result.Seconds >= previousBest.Value
                ? Loc.F("Tốt nhất {0} · {1}", UiFactory.FormatTime(previousBest.Value), result.DetailsText)
                : result.DetailsText;

            var streak = _date == _time.Today
                ? Loc.F("{0} ngày liền giải trò này", _progress.CurrentStreak(result.GameId))
                : Loc.F("Đề ngày {0} · không tính vào chuỗi", _date.ToDisplayString());

            OpenResult(praise.Title, result, praise.Statement, streak, details);
        }

        /// <summary>Đề phụ: chỉ lưu đã giải + thời gian, không tính vào chuỗi ngày.</summary>
        private void FinishExtra(GameResult result)
        {
            _progress.RecordDailySolved(result.GameId, _date, _index, result.Seconds);
            var praise = _praise.For(result.Cells, result.Seconds, null, result.Hints, result.Undos);
            var solved = _progress.DailySolvedCount(result.GameId, _date, _game.DailyPuzzles);
            var statement = solved < _game.DailyPuzzles
                ? Loc.F("Còn {0} đề nữa trong ngày.", _game.DailyPuzzles - solved)
                : praise.Statement;
            OpenResult(praise.Title, result, statement,
                Loc.F("Đã giải {0}/{1} đề của ngày {2}", solved, _game.DailyPuzzles, _date.ToDisplayString()),
                result.DetailsText);
        }

        private void OpenResult(string title, GameResult result, string statement, string streak, string details)
        {
            void Home()
            {
                _launcher.EndSession();
                _ui.BackToRoot();
            }

            var next = _index + 1;
            var info = next < _game.DailyPuzzles
                ? new ResultInfo(title, result.Seconds, statement, streak, details, Loc.T("Về trang chủ"), Home,
                    Loc.F("Đề {0} tiếp theo", next + 1), () =>
                    {
                        _ui.Back(); // đóng popup kết quả
                        _launcher.StartDaily(_game, _date, next);
                    })
                : new ResultInfo(title, result.Seconds, statement, streak, details, Loc.T("Về trang chủ"), Home);
            _ui.Open<ResultWindow, ResultInfo>(info);
        }

        public void Lose(GameResult result, ILoseCondition condition) { }

        public void Quit()
        {
            _launcher.EndSession();
            _ui.Back();
        }
    }

    /// <summary>Luyện tập: cộng EXP, mở màn kế tiếp, nút "Màn tiếp theo" ngay trong kết quả.</summary>
    public sealed class TrainingGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly int _tier;
        private readonly int _stage;
        private readonly TrainingFacade _training;
        private readonly UiService _ui;
        private readonly GameLauncher _launcher;

        public TrainingGameBridge(IPuzzleGame game, int tier, int stage, TrainingFacade training, UiService ui,
            GameLauncher launcher)
        {
            _game = game;
            _tier = tier;
            _stage = stage;
            _training = training;
            _ui = ui;
            _launcher = launcher;
        }

        public string Title => Loc.F("{0} · {1} · màn {2}", _game.DisplayName, _game.TrainingTiers[_tier].Name, _stage + 1);

        public void Finish(GameResult result)
        {
            var reward = _training.RecordCompleted(_game.Id, _tier, _stage, result.Seconds);
            var expLine = reward.FirstTime ? $"+{reward.ExpGained} EXP" : Loc.T("Đã xong màn này trước đó · không cộng EXP");
            var skill = reward.After;
            var levelLine = Loc.F("Cấp kỹ năng {0} · {1}/{2} EXP", skill.Level, skill.ExpIntoLevel, skill.ExpForNextLevel);
            if (reward.LeveledUp) levelLine = Loc.T("Lên cấp! ") + levelLine;

            var hasNext = _stage + 1 < _game.TrainingTiers[_tier].Stages;
            var info = hasNext
                ? new ResultInfo(Loc.F("Xong màn {0}", _stage + 1), result.Seconds, expLine, levelLine, result.DetailsText,
                    Loc.T("Màn tiếp theo"), () =>
                    {
                        _ui.Back(); // đóng popup kết quả
                        _launcher.StartTraining(_game, _tier, _stage + 1);
                    },
                    Loc.T("Về danh sách"), BackToList)
                : new ResultInfo(Loc.F("Xong bậc {0}!", _game.TrainingTiers[_tier].Name), result.Seconds, expLine, levelLine,
                    result.DetailsText, Loc.T("Về danh sách"), BackToList);
            _ui.Open<ResultWindow, ResultInfo>(info);
        }

        public void Lose(GameResult result, ILoseCondition condition) { }

        public void Quit()
        {
            _launcher.EndSession();
            _ui.Back();
        }

        private void BackToList()
        {
            _launcher.EndSession();
            _ui.BackTo<TrainingWindow>();
        }
    }

    /// <summary>Thử thách: không gợi ý, có điều kiện thua; thua thì được cứu một lần hoặc chơi lại.</summary>
    public sealed class ChallengeGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly DateId _date;
        private readonly ChallengeDefinition _challenge;
        private readonly ChallengeFacade _challenges;
        private readonly UiService _ui;
        private readonly GameLauncher _launcher;

        public ChallengeGameBridge(IPuzzleGame game, DateId date, ChallengeDefinition challenge, ChallengeFacade challenges,
            UiService ui, GameLauncher launcher)
        {
            _game = game;
            _date = date;
            _challenge = challenge;
            _challenges = challenges;
            _ui = ui;
            _launcher = launcher;
        }

        public string Title => $"{_game.DisplayName} · {_challenge.Name}";

        public void Finish(GameResult result)
        {
            _challenges.RecordWin(_game.Id, _date, _challenge.Type, result.Seconds);
            _ui.Open<ResultWindow, ResultInfo>(new ResultInfo(Loc.T("Thắng thử thách!"), result.Seconds,
                $"{_challenge.Name} · {_game.DisplayName}",
                Loc.F("Đã thắng {0} thử thách", _challenges.TotalWins),
                result.DetailsText, Loc.T("Về thử thách"), BackToList));
        }

        public void Lose(GameResult result, ILoseCondition condition)
        {
            _challenges.RecordLoss(_game.Id, _date, _challenge.Type);
            var info = condition.CanRevive
                ? new ResultInfo(condition.LostTitle, result.Seconds, Loc.T("Ván này chưa xong"),
                    Loc.T("Được cứu một lần trong mỗi lượt chơi"), result.DetailsText,
                    condition.ReviveLabel, () =>
                    {
                        condition.Revive();
                        _ui.Back();
                    },
                    Loc.T("Thoát"), BackToList)
                : new ResultInfo(condition.LostTitle, result.Seconds, Loc.T("Ván này chưa xong"),
                    Loc.T("Đã dùng lượt cứu · thử lại từ đầu nhé"), result.DetailsText,
                    Loc.T("Chơi lại"), () =>
                    {
                        _ui.Back();
                        _launcher.StartChallenge(_game, _date, _challenge);
                    },
                    Loc.T("Thoát"), BackToList);
            _ui.Open<ResultWindow, ResultInfo>(info);
        }

        public void Quit()
        {
            _launcher.EndSession();
            _ui.Back();
        }

        private void BackToList()
        {
            _launcher.EndSession();
            _ui.BackTo<ChallengeWindow>();
        }
    }

    /// <summary>
    /// Thử thách Đua: xong một đề thì sang ngay đề kế tiếp (đồng hồ chạy tiếp, được cộng giờ);
    /// đủ số đề là thắng. Hết giờ được cứu một lần cho cả lượt.
    /// </summary>
    public sealed class RaceGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly DateId _date;
        private readonly ChallengeDefinition _challenge;
        private readonly RaceRun _run;
        private readonly ChallengeFacade _challenges;
        private readonly UiService _ui;
        private readonly GameLauncher _launcher;

        public RaceGameBridge(IPuzzleGame game, DateId date, ChallengeDefinition challenge, RaceRun run,
            ChallengeFacade challenges, UiService ui, GameLauncher launcher)
        {
            _game = game;
            _date = date;
            _challenge = challenge;
            _run = run;
            _challenges = challenges;
            _ui = ui;
            _launcher = launcher;
        }

        public string Title => Loc.F("{0} · {1} · đề {2}/{3}", _game.DisplayName, _challenge.Name, _run.Solved + 1, _run.Goal);

        public void Finish(GameResult result)
        {
            _run.LevelSolved(result.Seconds);
            if (!_run.IsComplete)
            {
                _launcher.StartRaceLevel(_game, _date, _challenge, _run);
                return;
            }
            _challenges.RecordWin(_game.Id, _date, _challenge.Type, _run.Elapsed);
            _ui.Open<ResultWindow, ResultInfo>(new ResultInfo(Loc.T("Thắng thử thách!"), _run.Elapsed,
                Loc.F("{0} · {1} · {2} đề liên tiếp", _challenge.Name, _game.DisplayName, _run.Goal),
                Loc.F("Đã thắng {0} thử thách", _challenges.TotalWins),
                Loc.F("Còn dư {0:0} giây", _run.Remaining), Loc.T("Về thử thách"), BackToList));
        }

        public void Lose(GameResult result, ILoseCondition condition)
        {
            _challenges.RecordLoss(_game.Id, _date, _challenge.Type);
            var line = Loc.F("Đã giải {0}/{1} đề", _run.Solved, _run.Goal);
            var info = condition.CanRevive
                ? new ResultInfo(condition.LostTitle, _run.Elapsed + result.Seconds, line,
                    Loc.T("Được cứu một lần trong mỗi lượt chơi"), result.DetailsText,
                    condition.ReviveLabel, () =>
                    {
                        condition.Revive();
                        _ui.Back();
                    },
                    Loc.T("Thoát"), BackToList)
                : new ResultInfo(condition.LostTitle, _run.Elapsed + result.Seconds, line,
                    Loc.T("Đã dùng lượt cứu · thử lại từ đầu nhé"), result.DetailsText,
                    Loc.T("Chơi lại"), () =>
                    {
                        _ui.Back();
                        _launcher.StartChallenge(_game, _date, _challenge);
                    },
                    Loc.T("Thoát"), BackToList);
            _ui.Open<ResultWindow, ResultInfo>(info);
        }

        public void Quit()
        {
            _launcher.EndSession();
            _ui.Back();
        }

        private void BackToList()
        {
            _launcher.EndSession();
            _ui.BackTo<ChallengeWindow>();
        }
    }

    /// <summary>
    /// Hướng dẫn lần đầu: xong (hoặc bỏ qua) thì ghi nhớ và chạy tiếp đúng ván người chơi định mở.
    /// </summary>
    public sealed class TutorialGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly TutorialFacade _tutorials;
        private readonly UiService _ui;
        private readonly System.Action _then;

        public TutorialGameBridge(IPuzzleGame game, TutorialFacade tutorials, UiService ui, System.Action then)
        {
            _game = game;
            _tutorials = tutorials;
            _ui = ui;
            _then = then;
        }

        public string Title => Loc.F("Hướng dẫn {0}", _game.DisplayName);

        public void Finish(GameResult result)
        {
            _tutorials.MarkCompleted(_game.Id);
            _ui.Open<ResultWindow, ResultInfo>(new ResultInfo(Loc.T("Xong hướng dẫn!"), result.Seconds,
                Loc.T("Bạn đã nắm luật và vài kỹ thuật đầu tiên"),
                Loc.T("Khi bí, bấm Gợi ý để xem bước suy luận tiếp theo"), "",
                Loc.T("Bắt đầu chơi"), () =>
                {
                    _ui.Back();
                    _then();
                }));
        }

        public void Lose(GameResult result, ILoseCondition condition) { }

        /// <summary>Thoát giữa chừng = bỏ qua hướng dẫn, vào thẳng ván định chơi.</summary>
        public void Quit()
        {
            _tutorials.MarkCompleted(_game.Id);
            _then();
        }
    }

    /// <summary>Bộ sưu tập: giải xong một bức thì lưu lại và mời chơi bức tiếp theo.</summary>
    public sealed class GalleryGameBridge : IGameBridge
    {
        private readonly IPuzzleGame _game;
        private readonly int _index;
        private readonly GalleryFacade _gallery;
        private readonly UiService _ui;
        private readonly GameLauncher _launcher;

        public GalleryGameBridge(IPuzzleGame game, int index, GalleryFacade gallery, UiService ui, GameLauncher launcher)
        {
            _game = game;
            _index = index;
            _gallery = gallery;
            _ui = ui;
            _launcher = launcher;
        }

        private PixelPicture Picture => _gallery.Pictures[_index];

        public string Title => Loc.F("Tranh {0}/{1}", _index + 1, _gallery.Pictures.Count);

        public void Finish(GameResult result)
        {
            _gallery.RecordCompleted(Picture.Id, result.Seconds);
            var hasNext = _index + 1 < _gallery.Pictures.Count;
            var title = Loc.F("Bức tranh: {0}", Picture.Name);
            var line1 = Loc.F("Đã sưu tầm {0}/{1} bức", _gallery.CompletedCount, _gallery.Pictures.Count);
            _ui.Open<ResultWindow, ResultInfo>(hasNext
                ? new ResultInfo(title, result.Seconds, line1, "", result.DetailsText, Loc.T("Bức tiếp theo"), () =>
                {
                    _ui.Back();
                    _launcher.StartGallery(_game, _index + 1);
                }, Loc.T("Về bộ sưu tập"), BackToGallery)
                : new ResultInfo(title, result.Seconds, line1, Loc.T("Bạn đã sưu tầm đủ bộ tranh!"), result.DetailsText,
                    Loc.T("Về bộ sưu tập"), BackToGallery));
        }

        public void Lose(GameResult result, ILoseCondition condition) { }

        public void Quit()
        {
            _launcher.EndSession();
            _ui.Back();
        }

        private void BackToGallery()
        {
            _launcher.EndSession();
            _ui.BackTo<GalleryWindow>();
        }
    }

    /// <summary>Một ván đang chơi, resolve từ scope con của ván.</summary>
    public sealed class GameSession
    {
        public IPuzzleGame Game { get; }
        public IPuzzleBoard Board { get; }
        public IBoardViewFactory ViewFactory { get; }
        public IGameBridge Bridge { get; }
        public LevelRequest Request { get; }
        public SessionRules Rules { get; }
        public ILoseCondition LoseCondition { get; }
        public ISessionCoach Coach { get; }

        /// <summary>Thời gian đã chơi trước đó nếu ván được khôi phục từ save.</summary>
        public float ElapsedAtStart { get; set; }

        public GameSession(IPuzzleGame game, IPuzzleBoard board, IBoardViewFactory viewFactory, IGameBridge bridge,
            LevelRequest request, SessionRules rules, ILoseCondition loseCondition, ISessionCoach coach)
        {
            Coach = coach;
            Rules = rules;
            LoseCondition = loseCondition;
            Game = game;
            Board = board;
            ViewFactory = viewFactory;
            Bridge = bridge;
            Request = request;
        }
    }

    /// <summary>
    /// Tạo "GameScope" (tầng 3) cho mỗi ván: một scope con do chính trò chơi cấu hình (level, model, view),
    /// cộng thêm bridge của chế độ. Hủy khi ván kết thúc để không rò rỉ trạng thái sang ván sau.
    /// </summary>
    public sealed class GameLauncher
    {
        private readonly IObjectResolver _resolver;
        private readonly UiService _ui;
        private readonly ProgressFacade _progress;
        private readonly TrainingFacade _training;
        private readonly ChallengeFacade _challenges;
        private readonly TutorialFacade _tutorials;
        private readonly GalleryFacade _gallery;
        private readonly ITimeService _time;
        private readonly SessionSaveService _saves;
        private readonly PraiseService _praise;
        private IScopedObjectResolver _session;

        public GameLauncher(IObjectResolver resolver, UiService ui, ProgressFacade progress, TrainingFacade training,
            ChallengeFacade challenges, TutorialFacade tutorials, ITimeService time, SessionSaveService saves,
            PraiseService praise, GalleryFacade gallery)
        {
            _gallery = gallery;
            _praise = praise;
            _tutorials = tutorials;
            _challenges = challenges;
            _resolver = resolver;
            _ui = ui;
            _progress = progress;
            _training = training;
            _time = time;
            _saves = saves;
        }

        public void StartDaily(IPuzzleGame game, DateId date, int index = 0)
        {
            if (NeedsTutorial(game, () => StartDaily(game, date, index))) return;
            var request = LevelRequest.Daily(date, index, game.DailyTier(index));
            Start(game, request, new DailyGameBridge(game, date, index, _progress, _ui, this, _time, _praise),
                SessionRules.Relaxed, RegisterNoLoseCondition);
        }

        /// <summary>Đề đầu tiên chưa giải của ngày; giải hết rồi thì đề chính.</summary>
        public int NextDailyIndex(IPuzzleGame game, DateId date)
        {
            for (var i = 0; i < game.DailyPuzzles; i++)
                if (!_progress.IsDailySolved(game.Id, date, i)) return i;
            return 0;
        }

        public void StartTraining(IPuzzleGame game, int tier, int stage)
        {
            if (NeedsTutorial(game, () => StartTraining(game, tier, stage))) return;
            Start(game, LevelRequest.Training(tier, stage), new TrainingGameBridge(game, tier, stage, _training, _ui, this),
                SessionRules.Relaxed, RegisterNoLoseCondition);
        }

        public void StartChallenge(IPuzzleGame game, DateId date, ChallengeDefinition challenge)
        {
            if (NeedsTutorial(game, () => StartChallenge(game, date, challenge))) return;
            switch (challenge.Type)
            {
                case ChallengeType.Race:
                    RaceSettings.TryGet(game.Id, out var race);
                    StartRaceLevel(game, date, challenge, new RaceRun(race.GoalFor(game.Id, date), race.SecondsPerLevel));
                    return;
                case ChallengeType.Big:
                    Start(game, LevelRequest.Big(date), new ChallengeGameBridge(game, date, challenge, _challenges, _ui, this),
                        SessionRules.Challenge, RegisterNoLoseCondition);
                    return;
                case ChallengeType.Impossible:
                    var tier = challenge.TierFor(game);
                    var hardest = LevelRequest.Challenge(date, HardestStage(game, date, tier), tier);
                    Start(game, hardest, new ChallengeGameBridge(game, date, challenge, _challenges, _ui, this),
                        SessionRules.Challenge, RegisterNoLoseCondition);
                    return;
            }

            var request = LevelRequest.Challenge(date, (int)challenge.Type, challenge.Tier);
            var bridge = new ChallengeGameBridge(game, date, challenge, _challenges, _ui, this);
            var size = game.TrainingTiers[challenge.Tier].Size;
            Start(game, request, bridge, SessionRules.Challenge, builder =>
            {
                // Điều kiện thua là một thành phần đăng ký vào scope của ván, trò chơi không cần biết.
                if (challenge.Type == ChallengeType.TimeAttack)
                    builder.RegisterInstance<ILoseCondition>(new TimeLimitCondition(TimeLimitCondition.LimitFor(size)));
                else
                    builder.Register<LivesCondition>(Lifetime.Scoped).As<ILoseCondition>();
            });
        }

        /// <summary>Một đề của lượt Đua: đề dễ, đồng hồ dùng chung cả lượt (RaceRun).</summary>
        internal void StartRaceLevel(IPuzzleGame game, DateId date, ChallengeDefinition challenge, RaceRun run)
        {
            var request = LevelRequest.Challenge(date, RaceStageBase + run.Solved, challenge.TierFor(game));
            Start(game, request, new RaceGameBridge(game, date, challenge, run, _challenges, _ui, this), SessionRules.Challenge,
                builder => builder.RegisterInstance<ILoseCondition>(new RaceCondition(run, RaceSettings.ReviveSeconds)));
        }

        private const int RaceStageBase = 100;
        private const int ImpossibleStageBase = 200;
        public const int ImpossibleCandidates = 3;
        private const long CandidateBudgetMs = 1500;
        private readonly Dictionary<string, int> _hardest = new();

        /// <summary>
        /// Thử thách Bất khả: sinh vài đề ở bậc cao nhất, tự giải bằng gợi ý và chọn đề cần kỹ thuật khó nhất,
        /// hòa thì chọn đề cần nhiều bước hơn. Tất định theo ngày; nhớ kết quả để mở lại không phải tính lại.
        /// </summary>
        public int HardestStage(IPuzzleGame game, DateId date, int tier)
        {
            var key = $"{game.Id}_{date.Value}_{tier}";
            if (_hardest.TryGetValue(key, out var cached)) return cached;
            var best = ImpossibleStageBase;
            (int grade, int steps) bestScore = (-1, -1);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (var i = 0; i < ImpossibleCandidates; i++)
            {
                // Trò sinh đề chậm (Tetra 7×7 mất vài giây mỗi đề) thì không dò thêm, để người chơi khỏi phải chờ lâu.
                if (i > 0 && watch.ElapsedMilliseconds > CandidateBudgetMs) break;
                var stage = ImpossibleStageBase + i;
                var request = LevelRequest.Challenge(date, stage, tier);
                using var scope = _resolver.CreateScope(builder => game.ConfigureSession(builder, request));
                var score = PuzzleGrader.Measure(scope.Resolve<IPuzzleBoard>());
                if (score.grade < bestScore.grade || (score.grade == bestScore.grade && score.steps <= bestScore.steps)) continue;
                bestScore = score;
                best = stage;
            }
            _hardest[key] = best;
            return best;
        }

        /// <summary>Tranh trong bộ sưu tập (chỉ trò Pixel): có gợi ý và lưu ván dở như đề thường.</summary>
        public void StartGallery(IPuzzleGame pixel, int index)
        {
            if (NeedsTutorial(pixel, () => StartGallery(pixel, index))) return;
            Start(pixel, LevelRequest.Gallery(index), new GalleryGameBridge(pixel, index, _gallery, _ui, this),
                SessionRules.Relaxed, RegisterNoLoseCondition);
        }

        /// <summary>
        /// Lần đầu mở một trò (ở bất kỳ chế độ nào) thì chạy hướng dẫn trước; xong hướng dẫn mới chạy <paramref name="then"/>.
        /// </summary>
        private bool NeedsTutorial(IPuzzleGame game, System.Action then)
        {
            _restart = (game, then);
            if (_tutorials.IsCompleted(game.Id)) return false;
            StartTutorial(game, then);
            return true;
        }

        /// <summary>Ván đang chơi gần nhất và cách mở lại nó (ván có lưu tiến độ thì mở lại đúng chỗ đang dở).</summary>
        private (IPuzzleGame game, System.Action start) _restart;

        /// <summary>
        /// Xem lại hướng dẫn của một trò (nút trong popup Luật chơi). Xong hoặc thoát hướng dẫn thì quay lại
        /// đúng ván đang chơi trước đó.
        /// </summary>
        public void ReplayTutorial(IPuzzleGame game)
        {
            var back = _restart.game == game ? _restart.start : null;
            StartTutorial(game, back ?? (() =>
            {
                EndSession();
                _ui.Back();
            }));
        }

        private void StartTutorial(IPuzzleGame game, System.Action then)
        {
            var bridge = new TutorialGameBridge(game, _tutorials, _ui, then);
            Start(game, LevelRequest.Tutorial(), bridge, SessionRules.Challenge, builder =>
            {
                RegisterNoLoseCondition(builder);
                builder.Register<TutorialCoach>(Lifetime.Scoped).As<ISessionCoach>();
            }, withCoach: true);
        }

        private static void RegisterNoLoseCondition(IContainerBuilder builder) =>
            builder.Register<NoLoseCondition>(Lifetime.Scoped).As<ILoseCondition>();

        private void Start(IPuzzleGame game, LevelRequest request, IGameBridge bridge, SessionRules rules,
            System.Action<IContainerBuilder> registerLoseCondition, bool withCoach = false)
        {
            // Vào trò từ các màn menu thì qua màn tải ngắn; đổi ván ngay trong bàn chơi (đề kế, Đua, hết hướng dẫn) thì không.
            if (!_ui.IsOpen<GameWindow>())
            {
                _ui.OpenBehindLoading(game.DisplayName, () => StartNow(game, request, bridge, rules, registerLoseCondition, withCoach));
                return;
            }
            StartNow(game, request, bridge, rules, registerLoseCondition, withCoach);
        }

        private void StartNow(IPuzzleGame game, LevelRequest request, IGameBridge bridge, SessionRules rules,
            System.Action<IContainerBuilder> registerLoseCondition, bool withCoach)
        {
            EndSession();
            _session = _resolver.CreateScope(builder =>
            {
                builder.RegisterInstance(game);
                builder.RegisterInstance(request);
                builder.RegisterInstance(bridge);
                builder.RegisterInstance(rules);
                game.ConfigureSession(builder, request);
                registerLoseCondition(builder);
                if (!withCoach) builder.Register<NoCoach>(Lifetime.Scoped).As<ISessionCoach>();
                builder.Register<GameSession>(Lifetime.Scoped);
            });

            var session = _session.Resolve<GameSession>();
            if (rules.SaveProgress && _saves.TryLoad(game.Id, request, out var saved))
            {
                session.Board.Restore(saved.Cells, saved.Hints, saved.Undos);
                session.ElapsedAtStart = saved.Elapsed;
            }
            _ui.Open<GameWindow, GameSession>(session);
        }

        public void EndSession()
        {
            _session?.Dispose();
            _session = null;
        }
    }
}
