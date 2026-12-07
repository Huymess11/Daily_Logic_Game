using System.Diagnostics;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Isles;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Plumb;
using DailyLogic.Games.Recall;
using DailyLogic.Games.Rects;
using DailyLogic.Games.Slide;
using DailyLogic.Games.Stack;
using DailyLogic.Games.Stars;
using DailyLogic.Games.Sudoku;
using DailyLogic.Games.Tetra;
using DailyLogic.Games.Tint;
using DailyLogic.Games.Trail;
using DailyLogic.Games.Trio;
using DailyLogic.Meta.Challenges;
using NUnit.Framework;
using VContainer;

namespace DailyLogic.Tests
{
    /// <summary>Thử thách Đua, Bất khả, Khổng lồ theo cách game gốc phân bổ cho từng trò.</summary>
    public class ChallengeModesTests
    {
        private static IPuzzleGame[] AllGames() => new IPuzzleGame[]
        {
            new StarsGame(), new DuoGame(), new PixelGame(), new RectsGame(), new PlumbGame(), new IslesGame(),
            new TetraGame(), new SudokuGame(), new TintGame(), new TrailGame(), new SlideGame(), new TrioGame(),
            new RecallGame(), new StackGame(),
        };

        private static ChallengeDefinition Def(ChallengeType type) => ChallengeDefinition.All.First(c => c.Type == type);

        private static string[] Supported(ChallengeType type) =>
            AllGames().Where(g => Def(type).Supports(g)).Select(g => g.Id).OrderBy(id => id).ToArray();

        [Test]
        public void Each_mode_is_offered_for_the_same_games_as_the_original()
        {
            // Race: Tango, Sets, Shikaku, Kami, LITS, Bridges, Zip
            CollectionAssert.AreEqual(new[] { "duo", "isles", "rects", "tetra", "tint", "trail", "trio" }, Supported(ChallengeType.Race));
            // Impossible: Tango, Queens, Sets, Shikaku, Pipes, LITS, Bridges
            CollectionAssert.AreEqual(new[] { "duo", "isles", "plumb", "rects", "stars", "tetra", "trio" }, Supported(ChallengeType.Impossible));
            // Big: chỉ Pipes
            CollectionAssert.AreEqual(new[] { "plumb" }, Supported(ChallengeType.Big));
            // Trò chỉ có đề ngày không có thử thách nào
            var stack = new StackGame();
            Assert.IsFalse(ChallengeDefinition.All.Any(c => c.Supports(stack)));
        }

        [Test]
        public void Race_goal_is_in_range_and_stable_for_a_day()
        {
            foreach (var id in new[] { "duo", "trio", "rects", "tint", "tetra", "isles", "trail" })
            {
                Assert.IsTrue(RaceSettings.TryGet(id, out var race));
                for (var day = 1; day <= 28; day++)
                {
                    var date = new DateId(20261100 + day);
                    var goal = race.GoalFor(id, date);
                    Assert.That(goal, Is.InRange(race.MinGoal, race.MaxGoal), id);
                    Assert.AreEqual(goal, race.GoalFor(id, date));
                }
            }
        }

        [Test]
        public void Race_clock_carries_over_levels_and_revives_once()
        {
            var run = new RaceRun(3, 18f);
            var clock = new RaceCondition(run, RaceSettings.ReviveSeconds);
            var lost = 0;
            clock.Lost += () => lost++;

            clock.Tick(10f);
            Assert.AreEqual(8f, run.Remaining, 0.001f);
            Assert.AreEqual("00:08", clock.HudText);

            run.LevelSolved(10f); // đề 1 xong: còn 8 giây + 18 giây của đề 2
            Assert.AreEqual(26f, run.Remaining, 0.001f);
            clock = new RaceCondition(run, RaceSettings.ReviveSeconds); // ván mới dùng chung RaceRun
            clock.Lost += () => lost++;
            Assert.AreEqual("00:26", clock.HudText);

            clock.Tick(30f);
            Assert.IsTrue(clock.IsLost);
            Assert.AreEqual(1, lost);
            Assert.IsTrue(clock.CanRevive);
            clock.Revive();
            Assert.IsFalse(clock.IsLost);
            Assert.AreEqual(RaceSettings.ReviveSeconds, run.Remaining, 0.001f);
            Assert.IsFalse(clock.CanRevive, "chỉ được cứu một lần cho cả lượt");

            run.LevelSolved(5f);
            Assert.IsFalse(run.IsComplete);
            run.LevelSolved(5f);
            Assert.IsTrue(run.IsComplete);
            Assert.AreEqual(20f, run.Elapsed, 0.001f);
        }

        /// <summary>Đề Đua (bậc dễ, mỗi đề một seed riêng) và đề Bất khả (bậc cao nhất) đều sinh được và tự giải được.</summary>
        [Test, Timeout(600000)]
        public void Race_and_impossible_levels_are_distinct_and_solvable()
        {
            var date = new DateId(20261202);
            foreach (var game in AllGames())
            {
                foreach (var type in new[] { ChallengeType.Race, ChallengeType.Impossible })
                {
                    var challenge = Def(type);
                    if (!challenge.Supports(game)) continue;
                    var tier = challenge.TierFor(game);
                    var signatures = new System.Collections.Generic.HashSet<string>();
                    for (var i = 0; i < 3; i++)
                    {
                        var stage = (type == ChallengeType.Race ? 100 : 200) + i;
                        var watch = Stopwatch.StartNew();
                        var board = Build(game, LevelRequest.Challenge(date, stage, tier));
                        var path = new System.Text.StringBuilder();
                        for (var step = 0; step < 3000 && !board.IsSolved; step++)
                        {
                            var tactic = board.FindTactic();
                            Assert.IsNotNull(tactic, $"{game.Id} {type} #{i}: hết gợi ý khi chưa giải xong");
                            foreach (var move in tactic.Moves) path.Append(move.index).Append('=').Append(move.value).Append(';');
                            board.ApplyTactic(tactic);
                        }
                        Assert.IsTrue(board.IsSolved, $"{game.Id} {type} #{i} không giải được");
                        Assert.IsTrue(signatures.Add(path.ToString()), $"{game.Id} {type}: hai đề giống nhau");
                        UnityEngine.Debug.Log($"[Challenge] {game.Id} {type} #{i}: {watch.ElapsedMilliseconds} ms");
                    }
                }
            }
        }

        [Test, Timeout(300000)]
        public void Big_plumb_is_twelve_by_twelve_and_solvable()
        {
            var game = new PlumbGame();
            var watch = Stopwatch.StartNew();
            var level = game.LevelFor(LevelRequest.Big(new DateId(20261202)));
            UnityEngine.Debug.Log($"[Challenge] Big plumb: {watch.ElapsedMilliseconds} ms");
            Assert.AreEqual(12, level.Size);
            Assert.AreEqual(1, PlumbSolver.FindSolutions(level, 2).Count, "đề Khổng lồ phải có đúng một lời giải");

            var board = new PlumbBoardModel(level);
            var (_, steps) = PuzzleGrader.Measure(board);
            Assert.IsTrue(board.IsSolved, $"tự giải không xong sau {steps} bước");
            Assert.AreNotEqual(LevelRequest.Big(new DateId(20261202)).Key, LevelRequest.Big(new DateId(20261203)).Key);
        }

        private static IPuzzleBoard Build(IPuzzleGame game, LevelRequest request)
        {
            var builder = new ContainerBuilder();
            game.ConfigureSession(builder, request);
            return builder.Build().Resolve<IPuzzleBoard>();
        }
    }
}
