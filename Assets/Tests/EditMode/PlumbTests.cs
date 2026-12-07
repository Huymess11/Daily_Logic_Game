using System.Diagnostics;
using System.Linq;
using DailyLogic.Games.Plumb;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class PlumbTests
    {
        [Test]
        public void Generated_levels_have_exactly_one_solution_and_form_a_tree()
        {
            var timer = Stopwatch.StartNew();
            foreach (var size in new[] { 4, 5, 6, 7, 8 })
            for (var seed = 1; seed <= 3; seed++)
            {
                var level = PlumbGenerator.Generate(size, seed);
                var solutions = PlumbSolver.FindSolutions(level, 2);
                Assert.AreEqual(1, solutions.Count, $"duy nhất, {size}x{size} seed {seed}");
                CollectionAssert.AreEqual(level.Solution, solutions[0]);

                // Lời giải là cây khung: n*n - 1 cạnh và mọi đầu ống đều khớp.
                var ends = level.Solution.Sum(Pipe.Degree);
                Assert.AreEqual(2 * (size * size - 1), ends, "số đầu ống = 2 × số cạnh của cây");
                var model = new PlumbBoardModel(level);
                Assert.IsFalse(model.IsSolved, "đề không được giải sẵn");
            }
            UnityEngine.Debug.Log($"Sinh 15 đề Plumb mất {timer.ElapsedMilliseconds} ms");
        }

        /// <summary>Bộ gợi ý giải hết đề; mỗi ô gợi ý đều đúng hướng lời giải và bị khóa.</summary>
        [Test]
        public void Tactics_solve_levels_step_by_step()
        {
            foreach (var size in new[] { 4, 6, 8 })
            {
                var model = new PlumbBoardModel(PlumbGenerator.Generate(size, 7));
                for (var step = 0; step < 200 && !model.IsSolved; step++)
                {
                    var tactic = model.FindTactic();
                    Assert.IsNotNull(tactic, "luôn có bước tiếp theo");
                    model.ApplyTactic(tactic);
                    foreach (var (index, _) in tactic.Moves)
                    {
                        Assert.AreEqual(model.Level.Solution[index], model.MaskAt(index), $"{tactic.Title}: ô {index}");
                        Assert.IsTrue(model.IsLocked(index), "ô được gợi ý bị khóa");
                    }
                }
                Assert.IsTrue(model.IsSolved, $"giải xong {size}x{size}");
                Assert.IsTrue(model.Flow().All(w => w), "giải xong thì nước chảy khắp lưới");
            }
        }

        [Test]
        public void Tapping_rotates_locked_cells_stay_and_equivalent_turns_count_as_solved()
        {
            var level = PlumbGenerator.Generate(5, 3);
            var model = new PlumbBoardModel(level);
            var cell = Enumerable.Range(0, level.Start.Length).First(i => Pipe.Orientations(level.Start[i]).Length == 4);

            var before = model.MaskAt(cell);
            model.Tap(cell);
            Assert.AreEqual(Pipe.Rotate(before, 1), model.MaskAt(cell), "chạm xoay 90° theo chiều kim đồng hồ");
            for (var t = 0; t < 3; t++) model.Tap(cell);
            Assert.AreEqual(before, model.MaskAt(cell), "xoay 4 lần về như cũ");

            // Ống thẳng: xoay 180° vẫn là cùng hướng, ValueAt coi như đã đạt.
            var straight = Enumerable.Range(0, level.Start.Length).FirstOrDefault(i => Pipe.Orientations(level.Start[i]).Length == 2);
            if (Pipe.Orientations(level.Start[straight]).Length == 2)
            {
                while (model.MaskAt(straight) != level.Solution[straight]) model.Tap(straight);
                Assert.AreEqual(model.SolvedValue(straight), model.ValueAt(straight));
                model.Tap(straight);
                model.Tap(straight);
                Assert.AreEqual(model.SolvedValue(straight), model.ValueAt(straight), "xoay thêm 180° vẫn đúng hướng");
            }

            // Ô đã khóa (do gợi ý) không xoay được nữa.
            var tactic = model.FindTactic();
            model.ApplyTactic(tactic);
            var locked = tactic.Moves[0].index;
            var mask = model.MaskAt(locked);
            model.Tap(locked);
            Assert.AreEqual(mask, model.MaskAt(locked), "ô đã khóa không xoay");
        }
    }
}
