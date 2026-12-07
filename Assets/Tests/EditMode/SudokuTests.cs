using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Sudoku;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class SudokuTests
    {
        /// <summary>10 màn đầu của mỗi bậc (gói 1 chỉ có 5): đề hợp lệ, đúng một lời giải, bộ gợi ý giải hết.</summary>
        [Test]
        public void First_ten_levels_of_each_tier_are_valid_and_solvable()
        {
            var game = new SudokuGame();
            var report = new System.Collections.Generic.List<string>();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            {
                var grades = new System.Collections.Generic.List<int>();
                for (var stage = 0; stage < System.Math.Min(10, game.TrainingTiers[tier].Stages); stage++)
                {
                    var level = game.LevelFor(LevelRequest.Training(tier, stage));
                    var solution = new int[81];
                    Assert.AreEqual(1, SudokuSolver.CountSolutions(level.Givens, 2, solution), $"bậc {tier} màn {stage}: đúng một lời giải");
                    CollectionAssert.AreEqual(level.Solution, solution);
                    foreach (var unit in SudokuRules.Units)
                        CollectionAssert.AreEquivalent(Enumerable.Range(1, 9), unit.Select(i => level.Solution[i]), "lời giải hợp lệ");
                    for (var i = 0; i < 81; i++)
                        Assert.IsTrue(level.Givens[i] == 0 || level.Givens[i] == level.Solution[i], "số cho sẵn khớp lời giải");

                    var model = new SudokuBoardModel(level);
                    grades.Add(PuzzleGrader.Grade(model));
                    Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: gợi ý giải hết");
                }
                report.Add($"{game.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }
            UnityEngine.Debug.Log("Độ khó Sudoku · " + string.Join(" | ", report));
        }

        [Test]
        public void Placing_digits_conflicts_and_givens_are_locked()
        {
            var level = SudokuGenerator.Generate(5, 30);
            var model = new SudokuBoardModel(level);
            var given = System.Array.FindIndex(level.Givens, v => v != 0);
            model.Place(given, (level.Givens[given] % 9) + 1);
            Assert.AreEqual(level.Givens[given], model.DigitAt(given), "ô cho sẵn không sửa được");

            var empty = System.Array.FindIndex(level.Givens, v => v == 0);
            var peer = SudokuRules.Peers[empty].First(p => level.Givens[p] != 0);
            model.Place(empty, level.Givens[peer]);
            Assert.IsTrue(model.Conflicts[empty] && model.Conflicts[peer], "trùng số trong cùng nhóm là lỗi");
            model.Place(empty, level.Givens[peer]);
            Assert.AreEqual(0, model.DigitAt(empty), "chạm lại cùng số thì xóa");
        }
    }
}
