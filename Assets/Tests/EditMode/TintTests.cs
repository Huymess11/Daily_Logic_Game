using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Tint;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TintTests
    {
        /// <summary>10 màn đầu của mỗi bậc: giải được đúng trong số lượt cho phép, không ít hơn, bằng gợi ý.</summary>
        [Test]
        public void First_ten_levels_of_each_tier_are_solvable_within_par()
        {
            var game = new TintGame();
            var report = new System.Collections.Generic.List<string>();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            {
                var pars = new System.Collections.Generic.List<int>();
                for (var stage = 0; stage < 10; stage++)
                {
                    var level = game.LevelFor(LevelRequest.Training(tier, stage));
                    Assert.IsNotNull(TintSolver.Solve(level.Start, level.Size, level.Par), "giải được trong số lượt cho phép");
                    Assert.IsNull(TintSolver.Solve(level.Start, level.Size, level.Par - 1), "số lượt cho phép là ít nhất");

                    var model = new TintBoardModel(level);
                    for (var step = 0; step < level.Par && !model.IsSolved; step++) model.ApplyTactic(model.FindTactic());
                    Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: làm theo gợi ý thì xong");
                    Assert.AreEqual(level.Par, model.MovesUsed, "mỗi gợi ý tốn đúng một lượt");
                    pars.Add(level.Par);
                }
                report.Add($"{game.TrainingTiers[tier].Name}: {string.Join(",", pars)}");
            }
            UnityEngine.Debug.Log("Số lượt Tint · " + string.Join(" | ", report));
        }

        [Test]
        public void Fill_counts_moves_undo_restores_and_moves_run_out()
        {
            var level = TintGenerator.Generate(6, 4);
            var model = new TintBoardModel(level);
            var other = Enumerable.Range(0, level.Colors).First(c => c != model.ColorAt(0));
            Assert.IsTrue(model.Fill(0, other));
            Assert.AreEqual(1, model.MovesUsed);
            Assert.AreEqual(other, model.ColorAt(0));
            model.Undo();
            Assert.AreEqual(0, model.MovesUsed, "hoàn tác trả lại lượt");
            Assert.AreEqual(level.Start[0], model.ColorAt(0));

            // Dùng hết lượt bằng cách đổi qua lại một ô góc; sau đó không tô được nữa.
            for (var k = 0; k < level.Par; k++)
                model.Fill(0, Enumerable.Range(0, level.Colors).First(c => c != model.ColorAt(0)));
            Assert.AreEqual(0, model.MovesLeft);
            Assert.IsFalse(model.Fill(0, Enumerable.Range(0, level.Colors).First(c => c != model.ColorAt(0))), "hết lượt thì không tô được");
            model.Clear();
            Assert.AreEqual(0, model.MovesUsed, "xóa hết thì về lại đầu");
            Assert.IsTrue(Enumerable.Range(0, 36).All(i => model.ColorAt(i) == level.Start[i]));
        }
    }
}
