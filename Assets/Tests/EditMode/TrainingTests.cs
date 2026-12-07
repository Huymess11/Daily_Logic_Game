using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Isles;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Plumb;
using DailyLogic.Games.Rects;
using DailyLogic.Games.Stars;
using DailyLogic.Games.Tetra;
using DailyLogic.Meta.Training;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TrainingTests
    {
        private sealed class MemoryStorage : IStorage
        {
            private readonly Dictionary<string, string> _items = new();
            public T Load<T>(string key) where T : new() =>
                _items.TryGetValue(key, out var json) ? UnityEngine.JsonUtility.FromJson<T>(json) : new T();
            public void Save<T>(string key, T data) => _items[key] = UnityEngine.JsonUtility.ToJson(data);
            public bool Exists(string key) => _items.ContainsKey(key);
            public void Delete(string key) => _items.Remove(key);
            public void DeleteAll() => _items.Clear();
        }

        [Test]
        public void Stages_unlock_in_order_and_tiers_after_five_stages()
        {
            var training = new TrainingFacade(new MemoryStorage(), new EventBus());
            Assert.IsTrue(training.IsStageUnlocked("stars", 0, 0));
            Assert.IsFalse(training.IsStageUnlocked("stars", 0, 1));
            Assert.IsFalse(training.IsTierUnlocked("stars", 1));

            for (var s = 0; s < TrainingFacade.StagesToUnlockNextTier; s++)
            {
                Assert.IsTrue(training.IsStageUnlocked("stars", 0, s));
                training.RecordCompleted("stars", 0, s, 30);
            }
            Assert.IsTrue(training.IsTierUnlocked("stars", 1));
            Assert.IsFalse(training.IsTierUnlocked("duo", 1), "mỗi trò mở khóa riêng");
            Assert.AreEqual(5, training.NextStage("stars", 0));
        }

        [Test]
        public void Exp_is_awarded_once_and_levels_up()
        {
            var training = new TrainingFacade(new MemoryStorage(), new EventBus());
            var first = training.RecordCompleted("duo", 2, 0, 100);
            Assert.IsTrue(first.FirstTime);
            Assert.AreEqual(35, first.ExpGained);

            var again = training.RecordCompleted("duo", 2, 0, 80);
            Assert.IsFalse(again.FirstTime);
            Assert.AreEqual(0, again.ExpGained);
            Assert.IsTrue(training.TryGetBest("duo", 2, 0, out var best));
            Assert.AreEqual(80f, best);

            var reward = training.RecordCompleted("duo", 2, 1, 90); // 70 EXP ≥ 50 → cấp 1
            Assert.IsTrue(reward.LeveledUp);
            Assert.AreEqual(1, reward.After.Level);
            Assert.AreEqual(20, reward.After.ExpIntoLevel);
            Assert.AreEqual(100, reward.After.ExpForNextLevel);
        }

        [Test]
        public void Training_levels_are_deterministic()
        {
            var stars = new StarsGame();
            var a = stars.LevelFor(LevelRequest.Training(1, 3));
            var b = stars.LevelFor(LevelRequest.Training(1, 3));
            CollectionAssert.AreEqual(a.Regions, b.Regions);
            Assert.AreEqual(7, a.Size);
        }

        /// <summary>Đề luyện tập phải nằm đúng khoảng độ khó của bậc (độ khó đo bằng kỹ thuật khó nhất cần dùng).</summary>
        [Test]
        public void Training_levels_match_their_tier_grade()
        {
            var report = new List<string>();
            var misses = 0;
            var total = 0;

            var stars = new StarsGame();
            for (var tier = 0; tier < stars.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new StarsBoardModel(stars.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !stars.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Stars {stars.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var duo = new DuoGame();
            for (var tier = 0; tier < duo.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new DuoBoardModel(duo.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !duo.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Duo {duo.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var pixel = new PixelGame();
            for (var tier = 0; tier < pixel.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new PixelBoardModel(pixel.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !pixel.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Pixel {pixel.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var rects = new RectsGame();
            for (var tier = 0; tier < rects.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new RectsBoardModel(rects.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !rects.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Rects {rects.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var plumb = new PlumbGame();
            for (var tier = 0; tier < plumb.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new PlumbBoardModel(plumb.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !plumb.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Plumb {plumb.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var isles = new IslesGame();
            for (var tier = 0; tier < isles.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new IslesBoardModel(isles.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !isles.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Isles {isles.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            var tetra = new TetraGame();
            for (var tier = 0; tier < tetra.TrainingTiers.Count; tier++)
            {
                var grades = Enumerable.Range(0, 5)
                    .Select(stage => PuzzleGrader.Grade(new TetraBoardModel(tetra.LevelFor(LevelRequest.Training(tier, stage)))))
                    .ToList();
                misses += grades.Count(g => !tetra.TrainingTiers[tier].Accepts(g));
                total += grades.Count;
                report.Add($"Tetra {tetra.TrainingTiers[tier].Name}: {string.Join(",", grades)}");
            }

            UnityEngine.Debug.Log("Độ khó đề luyện tập · " + string.Join(" | ", report));
            Assert.LessOrEqual(misses, total / 10, string.Join("\n", report));
        }
    }
}
