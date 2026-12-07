using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Rects;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class RectsTests
    {
        [Test]
        public void Generated_levels_have_exactly_one_solution()
        {
            foreach (var size in new[] { 5, 6, 8, 10 })
            for (var seed = 1; seed <= 4; seed++)
            {
                var level = RectsGenerator.Generate(size, seed);
                Assert.AreEqual(level.ClueValues.Sum(), size * size, "tổng các số = số ô");
                var solutions = RectsSolver.FindSolutions(level, 2);
                Assert.AreEqual(1, solutions.Count, $"duy nhất, {size}x{size} seed {seed}");
                CollectionAssert.AreEqual(level.Solution, solutions[0]);
            }
        }

        [Test]
        public void Generator_is_deterministic()
        {
            var a = RectsGenerator.Generate(8, 123);
            var b = RectsGenerator.Generate(8, 123);
            CollectionAssert.AreEqual(a.ClueCells, b.ClueCells);
            CollectionAssert.AreEqual(a.ClueValues, b.ClueValues);
        }

        /// <summary>Bộ gợi ý tự giải hết đề, mỗi bước đều đúng với lời giải.</summary>
        [Test]
        public void Tactics_solve_levels_step_by_step()
        {
            foreach (var size in new[] { 5, 7, 10 })
            {
                var model = new RectsBoardModel(RectsGenerator.Generate(size, 9));
                for (var step = 0; step < 400 && !model.IsSolved; step++)
                {
                    var tactic = model.FindTactic();
                    Assert.IsNotNull(tactic, "luôn có bước tiếp theo");
                    foreach (var (index, value) in tactic.Moves)
                        Assert.AreEqual(model.Level.Solution[index], value, $"{tactic.Title}: ô {index}");
                    model.ApplyTactic(tactic);
                }
                Assert.IsTrue(model.IsSolved, $"giải xong {size}x{size}");
            }
        }

        [Test]
        public void Drawing_replaces_and_tapping_erases_rectangles()
        {
            var level = RectsGenerator.Generate(6, 3);
            var model = new RectsBoardModel(level);
            var k = Enumerable.Range(0, level.ClueCells.Length).First(i => level.ClueValues[i] >= 2);
            var cells = Enumerable.Range(0, level.Solution.Length).Where(i => level.Solution[i] == k + 1).ToList();

            Assert.IsTrue(model.DrawRect(cells.First(), cells.Last()), "vẽ đúng hình của số");
            Assert.IsTrue(cells.All(i => model.OwnerAt(i) == k + 1));
            Assert.IsTrue(model.IsClueSatisfied(k));

            Assert.IsFalse(model.DrawRect(0, level.Size * level.Size - 1), "hình chứa nhiều số thì không vẽ");
            Assert.IsTrue(cells.All(i => model.OwnerAt(i) == k + 1), "vẽ không hợp lệ thì không đổi gì");

            model.Tap(cells[0]);
            Assert.IsTrue(cells.All(i => model.OwnerAt(i) == 0), "chạm để xóa cả hình");
            model.Undo();
            Assert.IsTrue(cells.All(i => model.OwnerAt(i) == k + 1), "hoàn tác được");
        }

        [Test]
        public void Oversized_rectangle_is_marked_as_conflict()
        {
            var level = RectsGenerator.Generate(6, 5);
            var model = new RectsBoardModel(level);
            // Hình 1 hàng kéo dài từ ô có số tới hết hàng: nếu lớn hơn số thì phải báo lỗi.
            for (var k = 0; k < level.ClueCells.Length; k++)
            {
                var cell = level.ClueCells[k];
                int row = cell / level.Size, col = cell % level.Size;
                var end = row * level.Size + level.Size - 1;
                var width = level.Size - col;
                var others = Enumerable.Range(col + 1, width - 1).Any(c => level.ClueAt(row * level.Size + c) >= 0);
                if (others || width <= level.ClueValues[k]) continue;
                Assert.IsTrue(model.DrawRect(cell, end));
                Assert.IsTrue(model.Conflicts[cell], "hình lớn hơn số phải báo lỗi");
                return;
            }
            Assert.Inconclusive("Đề này không có số nào để thử hình quá lớn.");
        }
    }
}
