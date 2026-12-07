using System.Linq;
using DailyLogic.Games;
using DailyLogic.Games.Slide;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class SlideTests
    {
        /// <summary>10 màn đầu của mỗi bậc: mũi tên không chồng nhau, thứ tự rút đi kèm hợp lệ, làm theo gợi ý thì xong.</summary>
        [Test]
        public void First_ten_levels_of_each_tier_are_valid_and_solvable()
        {
            var game = new SlideGame();
            var report = new System.Collections.Generic.List<string>();
            for (var tier = 0; tier < game.TrainingTiers.Count; tier++)
            {
                var counts = new System.Collections.Generic.List<int>();
                for (var stage = 0; stage < 10; stage++)
                {
                    var level = game.LevelFor(LevelRequest.Training(tier, stage));
                    var n = level.Size * level.Size;
                    Assert.AreEqual(level.Cells.Length, level.Cells.Distinct().Count(), "mũi tên không chồng nhau");
                    Assert.GreaterOrEqual(level.Cells.Length, n / 2, "mũi tên phủ phần lớn bảng");
                    for (var k = 0; k < level.Count; k++)
                    {
                        var cells = level.CellsOf(k).ToList();
                        Assert.GreaterOrEqual(cells.Count, 2, "mũi tên dài ít nhất 2 ô");
                        for (var s = 1; s < cells.Count; s++)
                        {
                            var d = System.Math.Abs(cells[s] - cells[s - 1]);
                            Assert.IsTrue(d == 1 || d == level.Size, "các ô mũi tên liền nhau");
                        }
                    }

                    // Thứ tự rút đi kèm hợp lệ.
                    var owner = SlideRules.Owners(level);
                    var removed = new bool[level.Count];
                    foreach (var k in level.Order)
                    {
                        Assert.IsTrue(SlideRules.IsFree(level, k, owner, removed), $"bậc {tier} màn {stage}: mũi tên {k} thoáng đúng lượt");
                        removed[k] = true;
                    }

                    var model = new SlideBoardModel(level);
                    PuzzleGrader.Grade(model);
                    Assert.IsTrue(model.IsSolved, $"bậc {tier} màn {stage}: gợi ý rút hết");
                    counts.Add(level.Count);
                }
                report.Add($"{game.TrainingTiers[tier].Name}: {string.Join(",", counts)}");
            }
            UnityEngine.Debug.Log("Số mũi tên Slide · " + string.Join(" | ", report));
        }

        [Test]
        public void Blocked_arrow_stays_and_strict_mode_counts_a_mistake()
        {
            var level = SlideGenerator.Generate(6, 7, 4);
            var model = new SlideBoardModel(level);
            var blocked = Enumerable.Range(0, level.Count).First(k => !model.IsFree(k));
            var bumps = 0;
            model.Bumped += _ => bumps++;
            model.Tap(blocked);
            Assert.IsFalse(model.IsRemoved(blocked), "mũi tên bị chặn không rút được");
            Assert.AreEqual(1, bumps);

            var mistakes = 0;
            model.MistakeMade += _ => mistakes++;
            model.StrictMistakes = true;
            model.Tap(blocked);
            Assert.IsFalse(model.IsRemoved(blocked));
            Assert.AreEqual(1, mistakes, "chế độ Ba mạng: chạm mũi tên bị chặn là một lần sai");

            var free = Enumerable.Range(0, level.Count).First(k => model.IsFree(k));
            model.Tap(free);
            Assert.IsTrue(model.IsRemoved(free));
            model.Undo();
            Assert.IsFalse(model.IsRemoved(free), "hoàn tác được");
        }
    }
}
