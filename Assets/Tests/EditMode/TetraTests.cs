using System.Diagnostics;
using System.Linq;
using DailyLogic.Games.Tetra;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TetraTests
    {
        [Test]
        public void Shapes_are_classified_correctly()
        {
            Assert.AreEqual(18, Tetromino.Fixed.Count, "19 khối cố định trừ khối vuông");
            Assert.AreEqual(TetraShape.I, Tetromino.Classify(new[] { (0, 0), (0, 1), (0, 2), (0, 3) }));
            Assert.AreEqual(TetraShape.L, Tetromino.Classify(new[] { (0, 0), (1, 0), (2, 0), (2, 1) }));
            Assert.AreEqual(TetraShape.T, Tetromino.Classify(new[] { (0, 0), (0, 1), (0, 2), (1, 1) }));
            Assert.AreEqual(TetraShape.S, Tetromino.Classify(new[] { (0, 1), (0, 2), (1, 0), (1, 1) }));
            Assert.IsNull(Tetromino.Classify(new[] { (0, 0), (0, 1), (1, 0), (1, 1) }));
        }

        [Test]
        public void Generated_levels_have_exactly_one_valid_solution()
        {
            var timer = Stopwatch.StartNew();
            foreach (var size in new[] { 5, 6, 7 })
            for (var seed = 1; seed <= 3; seed++)
            {
                var level = TetraGenerator.Generate(size, seed);
                var solutions = TetraSolver.FindSolutions(level, 2);
                Assert.AreEqual(1, solutions.Count, $"duy nhất, {size}x{size} seed {seed}");
                CollectionAssert.AreEqual(level.Solution, solutions[0]);

                // Lời giải hợp lệ: mỗi vùng đúng 4 ô tô, không ô 2×2, các ô tô liền nhau.
                for (var r = 0; r < level.RegionCount; r++)
                    Assert.AreEqual(4, level.CellsOf(r).Count(i => level.Solution[i]), $"vùng {r} có đúng 4 ô tô");
                Assert.IsFalse(Tetromino.HasSquare(i => level.Solution[i], size), "không có ô 2×2 tô kín");
                Assert.IsTrue(TetraSolver.Connected(level, level.Solution, null), "các ô tô liền một khối");
            }
            UnityEngine.Debug.Log($"Sinh 9 đề Tetra mất {timer.ElapsedMilliseconds} ms");
        }

        [Test]
        public void Tactics_solve_levels_step_by_step()
        {
            foreach (var size in new[] { 5, 6, 7 })
            {
                var model = new TetraBoardModel(TetraGenerator.Generate(size, 5));
                for (var step = 0; step < 300 && !model.IsSolved; step++)
                {
                    var tactic = model.FindTactic();
                    Assert.IsNotNull(tactic, "luôn có bước tiếp theo");
                    foreach (var (index, value) in tactic.Moves)
                        Assert.AreEqual(model.Level.Solution[index], value == (int)TetraCell.Shaded, $"{tactic.Title}: ô {index}");
                    model.ApplyTactic(tactic);
                }
                Assert.IsTrue(model.IsSolved, $"giải xong {size}x{size}");
            }
        }

        [Test]
        public void Square_and_matching_shapes_are_conflicts()
        {
            var level = TetraGenerator.Generate(7, 2);
            var model = new TetraBoardModel(level);
            // Tô một ô vuông 2×2 ở góc: phải báo lỗi.
            model.BeginAction();
            foreach (var i in new[] { 0, 1, level.Size, level.Size + 1 }) model.Paint(i, TetraCell.Empty, TetraCell.Shaded);
            model.EndAction();
            Assert.IsTrue(model.Conflicts[0], "ô 2×2 tô kín là lỗi");
            model.Undo();
            Assert.IsFalse(model.Conflicts.Any(c => c));

            // Tô đúng lời giải: không có lỗi nào và giải xong.
            model.BeginAction();
            for (var i = 0; i < level.Solution.Length; i++)
                if (level.Solution[i]) model.Paint(i, TetraCell.Empty, TetraCell.Shaded);
            model.EndAction();
            Assert.IsFalse(model.Conflicts.Any(c => c));
            Assert.IsTrue(model.IsSolved);
        }
    }
}
