using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Trio;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TrioTests
    {
        /// <summary>10 màn đầu của mỗi bậc: thẻ khác nhau, đúng số bộ ba ghi trong đề, làm theo gợi ý thì xong.</summary>
        [Test]
        public void First_ten_levels_of_each_tier_have_the_stated_trios()
        {
            var game = new TrioGame();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            for (var stage = 0; stage < 10; stage++)
            {
                var level = game.LevelFor(LevelRequest.Training(tier, stage));
                var n = level.Cards.Length;
                Assert.AreEqual(n, level.Cards.Distinct().Count(), "thẻ không trùng nhau");
                var all = 0;
                for (var a = 0; a < n; a++)
                for (var b = a + 1; b < n; b++)
                for (var c = b + 1; c < n; c++)
                    if (TrioLevel.IsSet(level.Cards[a], level.Cards[b], level.Cards[c])) all++;
                Assert.AreEqual(level.Sets, all, $"bậc {tier} màn {stage}: bàn có đúng số bộ ba");

                var model = new TrioBoardModel(level);
                PuzzleGrader.Grade(model);
                Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: gợi ý tìm hết");
            }
        }

        [Test]
        public void Picking_cards_finds_trios_and_misses_reset()
        {
            var level = TrioGenerator.Generate(11, 12, 3, false);
            var model = new TrioBoardModel(level);
            model.Tap(level.SetA[0]);
            model.Tap(level.SetB[0]);
            model.Tap(level.SetC[0]);
            Assert.IsTrue(model.IsFound(0), "chọn đúng ba thẻ thì ghi nhận bộ ba");
            Assert.AreEqual(0, Enumerable.Range(0, 12).Count(model.IsSelected), "chọn xong thì bỏ chọn");

            // Ba thẻ không thành bộ ba: bỏ chọn, không ghi nhận gì.
            var cards = Enumerable.Range(0, 12).ToArray();
            var miss = cards.SelectMany(a => cards.Where(b => b > a).SelectMany(b => cards.Where(c => c > b).Select(c => (a, b, c))))
                .First(t => level.SetIndex(t.a, t.b, t.c) < 0);
            var missed = 0;
            model.Missed += _ => missed++;
            model.Tap(miss.a);
            model.Tap(miss.b);
            model.Tap(miss.c);
            Assert.AreEqual(1, missed);
            Assert.AreEqual(1, model.FoundCount);
            Assert.AreEqual(0, Enumerable.Range(0, 12).Count(model.IsSelected));
        }
    }
}
