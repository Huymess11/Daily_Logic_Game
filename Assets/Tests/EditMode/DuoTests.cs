using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games.Duo;
using DailyLogic.Meta.Progress;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class DuoTests
    {
        [TestCase(6), TestCase(8)]
        public void Generated_levels_are_valid_unique_and_have_empty_cells(int size)
        {
            for (var seed = 1; seed <= 10; seed++)
            {
                var level = DuoGenerator.Generate(size, seed);
                var solved = level.Solution.Select(v => v == 0 ? DuoMark.Dot : DuoMark.Ring).ToArray();
                Assert.IsTrue(DuoRules.IsSolved(size, solved), $"lời giải phải hợp lệ, seed {seed}");

                var puzzle = Enumerable.Range(0, size * size).Select(i => level.Givens[i] ? level.Solution[i] : -1).ToArray();
                Assert.AreEqual(1, DuoSolver.FindSolutions(size, puzzle, 2).Count, $"duy nhất, seed {seed}");
                Assert.Greater(level.Givens.Count(g => !g), size * size / 3, "đề phải còn nhiều ô trống");
            }
        }

        [Test]
        public void Rules_flag_triples_overfull_lines_and_duplicate_rows()
        {
            const int n = 4;
            var s = new DuoMark[n * n];
            s[0] = s[1] = s[2] = DuoMark.Dot; // 3 chấm liền nhau ở hàng 0
            var bad = DuoRules.FindConflicts(n, s);
            Assert.IsTrue(bad[0] && bad[1] && bad[2]);
            Assert.IsFalse(bad[3]);

            // Hai hàng đầy đủ giống hệt nhau
            var dup = new DuoMark[n * n];
            var row = new[] { DuoMark.Dot, DuoMark.Ring, DuoMark.Ring, DuoMark.Dot };
            for (var c = 0; c < n; c++) dup[c] = dup[n + c] = row[c];
            Assert.IsTrue(DuoRules.FindConflicts(n, dup).Take(2 * n).All(b => b));
        }

        [Test]
        public void Givens_are_locked_and_clear_keeps_them()
        {
            var level = DuoGenerator.Generate(6, 3);
            var model = new DuoBoardModel(level);
            var given = System.Array.IndexOf(level.Givens, true);
            var free = System.Array.IndexOf(level.Givens, false);
            var before = model.States[given];

            model.Tap(given);
            Assert.AreEqual(before, model.States[given]);

            model.Tap(free);
            Assert.AreEqual(DuoMark.Dot, model.States[free]);
            model.Clear();
            Assert.AreEqual(DuoMark.Empty, model.States[free]);
            Assert.AreEqual(before, model.States[given]);
        }

        [Test]
        public void Filling_the_solution_solves_the_board()
        {
            var level = DuoGenerator.Generate(6, 5);
            var model = new DuoBoardModel(level) { ShowErrors = false };
            var solvedEvents = 0;
            model.Solved += () => solvedEvents++;

            for (var i = 0; i < level.Solution.Length; i++)
            {
                if (level.Givens[i]) continue;
                model.Tap(i);                              // Chấm
                if (level.Solution[i] == 1) model.Tap(i);  // Vòng
            }
            Assert.IsTrue(model.IsSolved);
            Assert.AreEqual(1, solvedEvents);
        }

        [Test]
        public void A_month_of_daily_levels_generates_quickly()
        {
            var game = new DuoGame();
            var watch = Stopwatch.StartNew();
            var day = new DateId(20261201);
            for (var i = 0; i < 30; i++)
            {
                var date = day.AddDays(i);
                DuoGame.ForDate(date, game.SizeFor(date));
            }
            Assert.Less(watch.ElapsedMilliseconds, 10000, "30 đề phải sinh xong dưới 10 giây");
        }
    }

    public class AllGamesStreakTests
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

        [Test]
        public void Day_counts_only_when_every_game_is_solved()
        {
            var time = new FixedTime { Today = new DateId(20261201) };
            var progress = new ProgressFacade(new MemoryStorage(), time, new EventBus());
            var ids = new[] { "stars", "duo" };

            progress.RecordSolved("stars", time.Today, 50);
            Assert.AreEqual(0, progress.CurrentAllGamesStreak(ids));
            Assert.IsFalse(progress.IsDayComplete(ids, time.Today));

            progress.RecordSolved("duo", time.Today, 70);
            Assert.AreEqual(1, progress.CurrentAllGamesStreak(ids));
            Assert.IsTrue(progress.IsDayComplete(ids, time.Today));
        }
    }
}
