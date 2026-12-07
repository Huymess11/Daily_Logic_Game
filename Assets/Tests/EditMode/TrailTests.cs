using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Trail;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TrailTests
    {
        /// <summary>10 màn đầu của mỗi bậc: đúng một đường đi, đường hợp lệ, làm theo gợi ý thì xong.</summary>
        [Test, Timeout(900000)]
        public void First_ten_levels_of_each_tier_are_unique_and_solvable()
        {
            var game = new TrailGame();
            var report = new System.Collections.Generic.List<string>();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            {
                var grades = new System.Collections.Generic.List<int>();
                for (var stage = 0; stage < 10; stage++)
                {
                    var level = game.LevelFor(LevelRequest.Training(tier, stage));
                    var n = level.Size * level.Size;
                    var solutions = TrailSolver.FindSolutions(level, 2);
                    Assert.AreEqual(1, solutions.Count, $"bậc {tier} màn {stage}: đúng một đường");
                    CollectionAssert.AreEqual(level.Solution, solutions[0]);
                    CollectionAssert.AreEquivalent(Enumerable.Range(1, n), level.Solution, "đi qua mọi ô đúng một lần");
                    for (var s = 1; s < n; s++)
                    {
                        int a = System.Array.IndexOf(level.Solution, s), b = System.Array.IndexOf(level.Solution, s + 1);
                        Assert.IsTrue(TrailRules.Neighbors(a, level.Size).Contains(b), "hai bước liên tiếp là hai ô kề");
                    }
                    Assert.AreEqual(1, level.Solution[level.CellOf(1)], "bắt đầu ở số 1");
                    Assert.AreEqual(n, level.Solution[level.CellOf(level.Last)], "kết thúc ở số lớn nhất");

                    var model = new TrailBoardModel(level);
                    grades.Add(PuzzleGrader.Grade(model));
                    Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: gợi ý giải hết");
                }
                report.Add($"{game.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }
            UnityEngine.Debug.Log("Độ khó Trail · " + string.Join(" | ", report));
        }

        [Test]
        public void Drawing_respects_number_order_and_can_be_cut_back()
        {
            var level = TrailGenerator.Generate(6, 3, 5);
            var model = new TrailBoardModel(level);
            var order = Enumerable.Range(1, 36).Select(s => System.Array.IndexOf(level.Solution, s)).ToArray();

            model.Press(order[1]);
            for (var s = 2; s < 10; s++) model.Over(order[s]);
            model.Release();
            Assert.AreEqual(10, model.Length, "kéo theo lời giải vẽ được 10 ô");

            // Không thể nhảy thẳng tới số cuối khi chưa đi hết.
            var last = level.CellOf(level.Last);
            if (TrailRules.Neighbors(model.End, 6).Contains(last)) Assert.IsFalse(model.CanExtend(last));

            model.Press(order[4]);
            model.Release();
            Assert.AreEqual(5, model.Length, "chạm ô đã đi thì cắt đường tới đó");
            model.Undo();
            Assert.AreEqual(10, model.Length, "hoàn tác được");
        }
    }
}
