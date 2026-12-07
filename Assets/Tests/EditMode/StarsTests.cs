using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Progress;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class StarsGeneratorTests
    {
        [TestCase(6), TestCase(7), TestCase(8)]
        public void Generated_levels_have_exactly_one_solution(int size)
        {
            for (var seed = 1; seed <= 25; seed++)
            {
                var level = StarsGenerator.Generate(size, seed);
                var solutions = StarsSolver.FindSolutions(size, level.Regions, 2);
                Assert.AreEqual(1, solutions.Count, $"size {size} seed {seed}");
                CollectionAssert.AreEqual(level.SolutionColumns, solutions[0]);
            }
        }

        [TestCase(6), TestCase(8)]
        public void Regions_are_contiguous_and_contain_one_star_each(int size)
        {
            var level = StarsGenerator.Generate(size, 42);
            Assert.AreEqual(size, level.Regions.Distinct().Count());
            for (var region = 0; region < size; region++)
                Assert.IsTrue(IsContiguous(level, region), $"region {region}");

            var starRegions = Enumerable.Range(0, size).Select(r => level.RegionAt(level.Index(r, level.SolutionColumns[r])));
            CollectionAssert.AreEquivalent(Enumerable.Range(0, size), starRegions);
        }

        [Test]
        public void Same_seed_gives_same_level()
        {
            var a = StarsGenerator.Generate(7, 20261201);
            var b = StarsGenerator.Generate(7, 20261201);
            CollectionAssert.AreEqual(a.Regions, b.Regions);
            CollectionAssert.AreEqual(a.SolutionColumns, b.SolutionColumns);
        }

        [Test]
        public void A_month_of_daily_levels_generates_quickly()
        {
            var watch = Stopwatch.StartNew();
            var day = new DateId(20261201);
            for (var i = 0; i < 30; i++) StarsDaily.ForDate(day.AddDays(i));
            Assert.Less(watch.ElapsedMilliseconds, 5000, "30 đề phải sinh xong dưới 5 giây");
        }

        private static bool IsContiguous(StarsLevel level, int region)
        {
            var n = level.Size;
            var cells = Enumerable.Range(0, n * n).Where(i => level.Regions[i] == region).ToList();
            var seen = new HashSet<int> { cells[0] };
            var stack = new Stack<int>(seen);
            while (stack.Count > 0)
            {
                var c = stack.Pop();
                foreach (var nb in new[] { c - n, c + n, c % n > 0 ? c - 1 : -1, c % n < n - 1 ? c + 1 : -1 })
                    if (nb >= 0 && nb < n * n && level.Regions[nb] == region && seen.Add(nb))
                        stack.Push(nb);
            }
            return seen.Count == cells.Count;
        }
    }

    public class StarsRulesAndModelTests
    {
        private StarsLevel _level;

        [SetUp]
        public void SetUp() => _level = StarsGenerator.Generate(6, 7);

        [Test]
        public void Solution_is_accepted_and_touching_stars_conflict()
        {
            var states = new TileState[36];
            for (var r = 0; r < 6; r++) states[_level.Index(r, _level.SolutionColumns[r])] = TileState.Star;
            Assert.IsTrue(StarsRules.IsSolved(_level, states));

            var touching = new TileState[36];
            touching[_level.Index(0, 0)] = TileState.Star;
            touching[_level.Index(1, 1)] = TileState.Star;
            var conflicts = StarsRules.FindConflicts(_level, touching);
            Assert.IsTrue(conflicts[_level.Index(0, 0)] && conflicts[_level.Index(1, 1)]);
        }

        [Test]
        public void Tap_cycles_empty_cross_star_empty()
        {
            var model = new StarsBoardModel(_level);
            model.Tap(0);
            Assert.AreEqual(TileState.Cross, model.States[0]);
            model.Tap(0);
            Assert.AreEqual(TileState.Star, model.States[0]);
            model.Tap(0);
            Assert.AreEqual(TileState.Empty, model.States[0]);
        }

        [Test]
        public void Drag_paint_is_undone_in_one_step()
        {
            var model = new StarsBoardModel(_level);
            model.BeginAction();
            for (var i = 0; i < 6; i++) model.Paint(i, TileState.Cross);
            model.EndAction();
            Assert.IsTrue(Enumerable.Range(0, 6).All(i => model.States[i] == TileState.Cross));

            model.Undo();
            Assert.IsTrue(model.States.All(s => s == TileState.Empty));
            Assert.AreEqual(1, model.UndoCount);
        }

        [Test]
        public void Auto_cross_marks_blocked_cells_and_solving_fires_once()
        {
            var model = new StarsBoardModel(_level) { AutoCross = true };
            var solvedCount = 0;
            model.Solved += () => solvedCount++;

            var first = _level.Index(0, _level.SolutionColumns[0]);
            model.Tap(first);
            model.Tap(first);
            Assert.AreEqual(TileState.Star, model.States[first]);
            foreach (var blocked in StarsRules.BlockedBy(_level, first))
                Assert.AreNotEqual(TileState.Empty, model.States[blocked]);

            for (var r = 1; r < 6; r++)
            {
                var cell = _level.Index(r, _level.SolutionColumns[r]);
                // Ô lời giải không bao giờ bị tự đánh X, nên chỉ cần chạm 2 lần.
                model.Tap(cell);
                model.Tap(cell);
            }
            Assert.IsTrue(model.IsSolved);
            Assert.AreEqual(1, solvedCount);
            Assert.IsFalse(model.CanUndo);
        }
    }

    public class ProgressTests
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
        public void Streak_counts_consecutive_on_time_days()
        {
            var time = new FixedTime { Today = new DateId(20261201) };
            var progress = new ProgressFacade(new MemoryStorage(), time, new EventBus());

            progress.RecordSolved("stars", time.Today, 90);
            Assert.AreEqual(1, progress.CurrentStreak("stars"));

            time.Today = new DateId(20261202);
            Assert.AreEqual(1, progress.CurrentStreak("stars"), "hôm nay chưa chơi vẫn giữ chuỗi");
            progress.RecordSolved("stars", time.Today, 60);
            Assert.AreEqual(2, progress.CurrentStreak("stars"));

            time.Today = new DateId(20261204);
            Assert.AreEqual(0, progress.CurrentStreak("stars"), "bỏ một ngày là mất chuỗi");

            progress.RecordSolved("stars", new DateId(20261203), 30);
            Assert.AreEqual(0, progress.CurrentStreak("stars"), "giải bù ngày cũ không cứu chuỗi");
            Assert.AreEqual(30f, progress.BestTime("stars"));
        }
    }
}
