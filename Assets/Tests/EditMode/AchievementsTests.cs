using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Achievements;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Gallery;
using DailyLogic.Meta.Praise;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Training;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class PraiseAndAchievementsTests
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

        private sealed class FixedTime : ITimeService
        {
            public DateId Today { get; set; }
        }

        [Test]
        public void Praise_context_follows_time_record_and_hints()
        {
            const int cells = 64; // thời gian chuẩn 160 giây
            Assert.AreEqual(PraiseContext.Blazing, PraiseService.Resolve(cells, 70, null, 0, 3));
            Assert.AreEqual(PraiseContext.NewRecord, PraiseService.Resolve(cells, 120, 150, 2, 0));
            Assert.AreEqual(PraiseContext.Flawless, PraiseService.Resolve(cells, 120, null, 0, 0));
            Assert.AreEqual(PraiseContext.NoHints, PraiseService.Resolve(cells, 120, null, 0, 4));
            Assert.AreEqual(PraiseContext.LongStruggle, PraiseService.Resolve(cells, 400, null, 3, 0));
            Assert.AreEqual(PraiseContext.Normal, PraiseService.Resolve(cells, 200, 100, 1, 0));
        }

        [Test]
        public void Praise_does_not_repeat_the_same_title_twice_in_a_row()
        {
            var praise = new PraiseService(new MemoryStorage());
            var first = praise.For(36, 300, null, 2, 0);
            var second = praise.For(36, 300, null, 2, 0);
            Assert.AreEqual(first.Context, second.Context);
            Assert.AreNotEqual(first.Title, second.Title);
            StringAssert.DoesNotContain("{par}", first.Statement + second.Statement);
        }

        [Test]
        public void Achievements_unlock_once_and_are_reported_once()
        {
            var storage = new MemoryStorage();
            var time = new FixedTime { Today = new DateId(20261201) };
            var events = new EventBus();
            var progress = new ProgressFacade(storage, time, events);
            var games = new IPuzzleGame[] { new StarsGame(), new DuoGame(), new PixelGame() };
            var achievements = new AchievementsFacade(storage, events, time, progress,
                new TrainingFacade(storage, events), new ChallengeFacade(storage, events), games, new GalleryFacade(storage, events));
            var system = new AchievementsSystem(achievements, events);
            system.Start();
            Assert.AreEqual(0, achievements.UnlockedCount);

            progress.RecordSolved("stars", time.Today, 45, hints: 0, undos: 0);
            var recent = achievements.TakeRecent().Select(a => a.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "first_solve", "lightning" }, recent);
            Assert.IsEmpty(achievements.TakeRecent(), "đã lấy thì không báo lại");

            progress.RecordSolved("duo", time.Today, 100);
            progress.RecordSolved("pixel", time.Today, 100);
            recent = achievements.TakeRecent().Select(a => a.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "all_games", "full_day" }, recent);

            // Đọc lại từ storage: vẫn nhớ, và không mở lại lần nữa.
            var reloaded = new AchievementsFacade(storage, events, time, progress,
                new TrainingFacade(storage, events), new ChallengeFacade(storage, events), games, new GalleryFacade(storage, events));
            Assert.AreEqual(4, reloaded.UnlockedCount);
            Assert.IsEmpty(reloaded.Evaluate());
            Assert.IsTrue(reloaded.TryGetUnlocked("full_day", out var date));
            Assert.AreEqual(time.Today, date);
            system.Dispose();
        }

        [Test]
        public void Streak_achievement_needs_consecutive_days()
        {
            var storage = new MemoryStorage();
            var time = new FixedTime();
            var events = new EventBus();
            var progress = new ProgressFacade(storage, time, events);
            var achievements = new AchievementsFacade(storage, events, time, progress,
                new TrainingFacade(storage, events), new ChallengeFacade(storage, events), new IPuzzleGame[] { new StarsGame() }, new GalleryFacade(storage, events));

            foreach (var day in new[] { 1, 2, 4 })
            {
                time.Today = new DateId(20261200 + day);
                progress.RecordSolved("stars", time.Today, 100, hints: 1);
                achievements.Evaluate();
            }
            Assert.IsFalse(achievements.TryGetUnlocked("streak_3", out _), "1-2 rồi bỏ ngày 3: chưa đủ chuỗi 3");

            time.Today = new DateId(20261205);
            progress.RecordSolved("stars", time.Today, 100, hints: 1);
            time.Today = new DateId(20261206);
            progress.RecordSolved("stars", time.Today, 100, hints: 1);
            achievements.Evaluate();
            Assert.IsTrue(achievements.TryGetUnlocked("streak_3", out _), "4-5-6: đủ chuỗi 3");
        }
    }
}
