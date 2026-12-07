using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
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
using DailyLogic.Meta.Progress;
using NUnit.Framework;
using VContainer;

namespace DailyLogic.Tests
{
    /// <summary>Game gốc có 4 đề mỗi ngày cho mỗi trò (Sudoku và Arrows 1 đề).</summary>
    public class DailyPuzzlesTests
    {
        private sealed class MemoryStorage : IStorage
        {
            private readonly Dictionary<string, string> _items = new();
            public T Load<T>(string key) where T : new() =>
                _items.TryGetValue(key, out var json) ? UnityEngine.JsonUtility.FromJson<T>(json) : new T();
            public void Save<T>(string key, T data) => _items[key] = UnityEngine.JsonUtility.ToJson(data);
            public bool Exists(string key) => _items.ContainsKey(key);
            public void Delete(string key) => _items.Remove(key);
            public void DeleteAll() => _items.Clear();
        }

        private sealed class FixedTime : ITimeService
        {
            public DateId Today { get; set; }
        }

        private static IPuzzleGame[] AllGames() => new IPuzzleGame[]
        {
            new StarsGame(), new DuoGame(), new PixelGame(), new RectsGame(), new PlumbGame(), new IslesGame(),
            new TetraGame(), new SudokuGame(), new TintGame(), new TrailGame(), new SlideGame(), new TrioGame(),
            new RecallGame(), new StackGame(),
        };

        [Test]
        public void Puzzle_counts_match_the_original()
        {
            foreach (var game in AllGames())
            {
                var expected = game is SlideGame || game is SudokuGame ? 1 : 4;
                Assert.AreEqual(expected, game.DailyPuzzles, game.Id);
            }
        }

        /// <summary>Ngoài đề ngày, mỗi trò có hàng trăm màn luyện tập; màn đầu và màn cuối mỗi bậc đều khác nhau và giải được.</summary>
        [Test, Timeout(600000)]
        public void Every_game_has_hundreds_of_solvable_training_levels()
        {
            foreach (var game in AllGames())
            {
                Assert.IsTrue(game.InTraining, game.Id);
                Assert.GreaterOrEqual(game.TrainingTiers.Sum(t => t.Stages), 300, game.Id);
                var boards = new List<string>();
                for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
                foreach (var stage in new[] { 0, 1, game.TrainingTiers[tier].Stages - 1 })
                {
                    var builder = new ContainerBuilder();
                    game.ConfigureSession(builder, LevelRequest.Training(tier, stage));
                    using var container = builder.Build();
                    var board = container.Resolve<IPuzzleBoard>();
                    var path = new System.Text.StringBuilder();
                    for (var step = 0; step < 2000 && !board.IsSolved; step++)
                    {
                        var tactic = board.FindTactic();
                        Assert.IsNotNull(tactic, $"{game.Id} bậc {tier} màn {stage + 1}: hết gợi ý khi chưa giải xong");
                        foreach (var move in tactic.Moves) path.Append(move.index).Append('=').Append(move.value).Append(';');
                        board.ApplyTactic(tactic);
                    }
                    Assert.IsTrue(board.IsSolved, $"{game.Id} bậc {tier} màn {stage + 1} không giải được");
                    boards.Add(path.ToString());
                }
                Assert.AreEqual(boards.Count, boards.Distinct().Count(), $"{game.Id}: có hai màn giống nhau");
            }
        }

        /// <summary>Mọi đề trong ngày đều khác nhau, có key lưu riêng và tự giải được tới cuối bằng gợi ý.</summary>
        [Test, Timeout(600000)]
        public void Every_daily_puzzle_is_distinct_and_solvable([Values(20261202, 20261206)] int day)
        {
            var date = new DateId(day);
            foreach (var game in AllGames())
            {
                var keys = new HashSet<string>();
                var boards = new List<string>();
                for (var index = 0; index < game.DailyPuzzles; index++)
                {
                    var request = LevelRequest.Daily(date, index, game.DailyTier(index));
                    Assert.AreEqual(index, request.DailyIndex);
                    Assert.IsTrue(keys.Add(request.Key), $"{game.Id} đề {index + 1}: trùng key");

                    var builder = new ContainerBuilder();
                    game.ConfigureSession(builder, request);
                    using var container = builder.Build();
                    var board = container.Resolve<IPuzzleBoard>();
                    var path = new System.Text.StringBuilder();

                    for (var step = 0; step < 2000 && !board.IsSolved; step++)
                    {
                        var tactic = board.FindTactic();
                        Assert.IsNotNull(tactic, $"{game.Id} đề {index + 1}: hết gợi ý khi chưa giải xong");
                        foreach (var move in tactic.Moves) path.Append(move.index).Append('=').Append(move.value).Append(';');
                        board.ApplyTactic(tactic);
                    }
                    boards.Add(path.ToString());
                    Assert.IsTrue(board.IsSolved, $"{game.Id} đề {index + 1} ({date.Value}) không giải được");
                }
                Assert.AreEqual(boards.Count, boards.Distinct().Count(), $"{game.Id}: có hai đề giống nhau");
            }
        }

        [Test]
        public void Extra_puzzles_are_recorded_without_touching_the_streak()
        {
            var time = new FixedTime { Today = new DateId(20261202) };
            var progress = new ProgressFacade(new MemoryStorage(), time, new EventBus());

            progress.RecordDailySolved("rects", time.Today, 2, 40f);
            Assert.IsTrue(progress.IsDailySolved("rects", time.Today, 2));
            Assert.IsFalse(progress.IsDailySolved("rects", time.Today, 0));
            Assert.AreEqual(0, progress.CurrentStreak("rects"), "đề phụ không tính vào chuỗi");
            Assert.AreEqual(0, progress.TotalSolved());

            progress.RecordDailySolved("rects", time.Today, 0, 50f);
            progress.RecordDailySolved("rects", time.Today, 2, 30f);
            Assert.AreEqual(1, progress.CurrentStreak("rects"));
            Assert.AreEqual(2, progress.DailySolvedCount("rects", time.Today, 4));
            Assert.IsFalse(progress.IsDailySolved("rects", time.Today.AddDays(-1), 2));
        }
    }
}
