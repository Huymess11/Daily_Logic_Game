using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class FeedbackTests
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
        public void Every_sound_is_short_audible_and_never_clips()
        {
            foreach (FeedbackEvent sound in Enum.GetValues(typeof(FeedbackEvent)))
            {
                var samples = AudioService.Synthesize(sound);
                var seconds = (float)samples.Length / AudioService.SampleRate;
                var peak = samples.Max(Math.Abs);
                Assert.That(seconds, Is.InRange(0.02f, 0.8f), $"{sound}: {seconds:0.00}s");
                Assert.That(peak, Is.InRange(0.05f, 1f), $"{sound}: đỉnh {peak:0.00}");
                Assert.Less(Math.Abs(samples[^1]), 0.02f, $"{sound}: phải tắt dần, không bị cụt tiếng");
            }
            Assert.Greater(AudioService.Synthesize(FeedbackEvent.Win).Length,
                AudioService.Synthesize(FeedbackEvent.Tap).Length * 5, "âm thắng là một đoạn nhạc ngắn, dài hơn hẳn tiếng chạm");
        }

        [Test]
        public void Sound_setting_persists_and_muted_service_does_nothing()
        {
            var storage = new MemoryStorage();
            var settings = new SettingsService(storage);
            Assert.IsTrue(settings.SoundEnabled.Value);
            settings.SetSound(false);
            settings.SetHaptics(false);

            var reloaded = new SettingsService(storage);
            Assert.IsFalse(reloaded.SoundEnabled.Value);
            Assert.IsFalse(reloaded.HapticsEnabled.Value, "lưu cài đặt này không được làm mất cài đặt kia");

            // Tắt cả âm thanh lẫn rung: không tạo AudioSource, không lỗi.
            new FeedbackService(new AudioService(reloaded), new HapticsService(reloaded)).Play(FeedbackEvent.Win);
            Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<UnityEngine.AudioSource>());
        }
    }
}
