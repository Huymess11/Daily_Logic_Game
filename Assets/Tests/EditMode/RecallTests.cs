using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Recall;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class RecallTests
    {
        /// <summary>10 màn đầu của mỗi bậc: dãy cần tìm luôn đủ thẻ để chạm, làm theo gợi ý thì xong.</summary>
        [Test]
        public void First_ten_levels_of_each_tier_are_completable()
        {
            var game = new RecallGame();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            for (var stage = 0; stage < 10; stage++)
            {
                var level = game.LevelFor(LevelRequest.Training(tier, stage));
                foreach (var kind in level.Goal.Distinct())
                    Assert.GreaterOrEqual(level.Symbols.Count(s => s == kind), level.Goal.Count(g => g == kind), "đủ thẻ cho mỗi hình cần tìm");
                var model = new RecallBoardModel(level);
                PuzzleGrader.Grade(model);
                Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: gợi ý tìm hết");
            }
        }

        [Test]
        public void Wrong_card_does_not_count_and_strict_mode_costs_a_life()
        {
            var level = RecallGenerator.Generate(3, 4, 4, 5, 5, 5f);
            var model = new RecallBoardModel(level);
            var wrong = Enumerable.Range(0, level.Count).First(i => level.Symbols[i] != model.NextSymbol);
            var misses = 0;
            model.Missed += _ => misses++;
            model.Tap(wrong);
            Assert.AreEqual(0, model.Found);
            Assert.AreEqual(1, misses);

            var mistakes = 0;
            model.MistakeMade += _ => mistakes++;
            model.StrictMistakes = true;
            model.Tap(wrong);
            Assert.AreEqual(0, model.Found);
            Assert.AreEqual(1, mistakes, "chế độ Ba mạng: chạm sai là một lần sai");

            var right = Enumerable.Range(0, level.Count).First(i => level.Symbols[i] == model.NextSymbol);
            model.Tap(right);
            Assert.AreEqual(1, model.Found);
        }
    }
}
