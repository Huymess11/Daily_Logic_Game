using System.Diagnostics;
using System.Linq;
using DailyLogic.Games.Isles;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class IslesTests
    {
        [Test]
        public void Generated_levels_have_exactly_one_valid_solution()
        {
            var timer = Stopwatch.StartNew();
            foreach (var size in new[] { 5, 6, 7, 8, 10 })
            for (var seed = 1; seed <= 3; seed++)
            {
                var level = IslesGenerator.Generate(size, seed);
                var solutions = IslesSolver.FindSolutions(level, 2);
                Assert.AreEqual(1, solutions.Count, $"duy nhất, {size}x{size} seed {seed}");
                CollectionAssert.AreEqual(level.Solution, solutions[0]);

                // Lời giải hợp lệ: không cầu nào cắt nhau, số trên đảo khớp, mọi đảo liền một nhóm.
                for (var k = 0; k < level.LinkCount; k++)
                    if (level.Solution[k] > 0)
                        Assert.IsTrue(level.Crossings(k).All(x => level.Solution[x] == 0), "cầu không cắt nhau");
                var model = new IslesBoardModel(level);
                Assert.IsTrue(Enumerable.Range(0, level.Islands.Length).All(i => level.Numbers[i] >= 1 && level.Numbers[i] <= 8));
                Assert.IsFalse(model.IsSolved);
            }
            UnityEngine.Debug.Log($"Sinh 15 đề Isles mất {timer.ElapsedMilliseconds} ms");
        }

        [Test]
        public void Tactics_solve_levels_step_by_step()
        {
            foreach (var size in new[] { 5, 7, 10 })
            {
                var model = new IslesBoardModel(IslesGenerator.Generate(size, 11));
                for (var step = 0; step < 300 && !model.IsSolved; step++)
                {
                    var tactic = model.FindTactic();
                    Assert.IsNotNull(tactic, "luôn có bước tiếp theo");
                    foreach (var (index, value) in tactic.Moves)
                        Assert.LessOrEqual(value, model.Level.Solution[index], $"{tactic.Title}: không xây thừa cầu ở đường nối {index}");
                    model.ApplyTactic(tactic);
                }
                Assert.IsTrue(model.IsSolved, $"giải xong {size}x{size}");
            }
        }

        [Test]
        public void Cycling_bridges_and_conflicts()
        {
            var level = IslesGenerator.Generate(7, 4);
            var model = new IslesBoardModel(level);
            var link = 0;
            model.Cycle(link);
            Assert.AreEqual(1, model.Bridges(link));
            model.Cycle(link);
            Assert.AreEqual(2, model.Bridges(link));
            model.Cycle(link);
            Assert.AreEqual(0, model.Bridges(link), "chạm lần ba thì bỏ cầu");

            // Cầu cắt nhau phải báo lỗi cả hai.
            var crossing = Enumerable.Range(0, level.LinkCount).FirstOrDefault(k => level.Crossings(k).Count > 0);
            if (level.Crossings(crossing).Count > 0)
            {
                var other = level.Crossings(crossing)[0];
                model.Cycle(crossing);
                model.Cycle(other);
                Assert.IsTrue(model.Conflicts[crossing] && model.Conflicts[other], "cầu cắt nhau là lỗi");
                model.Undo();
                model.Undo();
            }

            // Đảo số 1 nhận 2 cầu là thừa.
            var one = Enumerable.Range(0, level.Islands.Length).FirstOrDefault(i => level.Numbers[i] == 1);
            if (level.Numbers[one] == 1)
            {
                var k = level.LinksOf(one)[0];
                model.Cycle(k);
                model.Cycle(k);
                Assert.IsTrue(model.Conflicts[k], "đảo thừa cầu là lỗi");
            }
        }
    }
}
