using System.Linq;
using DailyLogic.Core;
using DailyLogic.Games;
using DailyLogic.Games.Stack;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class StackTests
    {
        /// <summary>10 đề ngày liên tiếp (trò này chỉ có đề ngày): mỗi hình đủ bộ ba, thứ tự đi kèm dọn sạch được, gợi ý dọn sạch.</summary>
        [Test]
        public void Ten_daily_levels_are_clearable()
        {
            var game = new StackGame();
            Assert.AreEqual(4, game.TrainingTiers.Count, "4 bậc luyện tập, mỗi bậc 300 màn");
            for (var day = 1; day <= 10; day++)
            {
                var level = game.LevelFor(LevelRequest.Daily(new DateId(20261200 + day)));
                Assert.AreEqual(0, level.Count % 3);
                foreach (var g in level.Kind.GroupBy(k => k)) Assert.AreEqual(0, g.Count() % 3, "mỗi hình đủ bộ ba");

                var model = new StackBoardModel(level);
                foreach (var tile in level.Order)
                {
                    Assert.IsTrue(model.IsOpen(tile), $"ngày {day}: ô {tile} không bị che đúng lượt");
                    model.Tap(tile);
                    Assert.Less(model.Tray().Count, StackLevel.TraySize, "khay không đầy");
                }
                Assert.IsTrue(model.IsSolved, $"ngày {day}: thứ tự đi kèm dọn sạch bảng");

                var hinted = new StackBoardModel(level);
                PuzzleGrader.Grade(hinted);
                Assert.IsTrue(hinted.IsSolved, $"ngày {day}: gợi ý dọn sạch bảng");
            }
        }
    }
}
