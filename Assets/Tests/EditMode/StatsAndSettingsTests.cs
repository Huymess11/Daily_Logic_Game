using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Meta.Challenges;
using DailyLogic.Meta.Progress;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class StatsAndSettingsTests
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
        public void Best_streak_average_and_recent_counts()
        {
            var time = new FixedTime();
            var progress = new ProgressFacade(new MemoryStorage(), time, new EventBus());

            // Giải đúng ngày 1-3/12 (chuỗi 3), bỏ 4/12, giải đúng 5-6/12 (chuỗi 2)
            foreach (var (day, seconds) in new[] { (1, 60f), (2, 120f), (3, 90f), (5, 30f), (6, 100f) })
            {
                time.Today = new DateId(20261200 + day);
                progress.RecordSolved("stars", time.Today, seconds);
            }

            Assert.AreEqual(3, progress.BestStreak("stars"));
            Assert.AreEqual(2, progress.CurrentStreak("stars"));
            Assert.AreEqual(80f, progress.AverageTime("stars"));
            Assert.AreEqual(5, progress.OnTimeDaysInLast("stars", 30));
            Assert.AreEqual(2, progress.OnTimeDaysInLast("stars", 3));
            Assert.IsNull(progress.AverageTime("duo"));
        }

        [Test]
        public void Wins_are_counted_per_game_and_type()
        {
            var challenges = new ChallengeFacade(new MemoryStorage(), new EventBus());
            challenges.RecordWin("stars", new DateId(20261201), ChallengeType.TimeAttack, 100);
            challenges.RecordWin("stars", new DateId(20261202), ChallengeType.TimeAttack, 100);
            challenges.RecordLoss("stars", new DateId(20261203), ChallengeType.TimeAttack);
            challenges.RecordWin("duo", new DateId(20261201), ChallengeType.ThreeLives, 100);

            Assert.AreEqual(2, challenges.WinsFor("stars", ChallengeType.TimeAttack));
            Assert.AreEqual(0, challenges.WinsFor("stars", ChallengeType.ThreeLives));
            Assert.AreEqual(1, challenges.WinsFor("duo", ChallengeType.ThreeLives));
        }

        [Test]
        public void Haptics_setting_persists_and_reset_clears_everything()
        {
            var storage = new MemoryStorage();
            var settings = new SettingsService(storage);
            Assert.IsTrue(settings.HapticsEnabled.Value, "mặc định bật rung");
            settings.SetHaptics(false);
            Assert.IsFalse(new SettingsService(storage).HapticsEnabled.Value);

            new HapticsService(settings).Play(HapticStyle.Success); // tắt rung: không làm gì, không lỗi

            storage.DeleteAll();
            Assert.IsTrue(new SettingsService(storage).HapticsEnabled.Value);
        }
    }
}
