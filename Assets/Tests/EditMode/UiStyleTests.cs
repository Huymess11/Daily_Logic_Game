using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using NUnit.Framework;
using UnityEngine;

namespace DailyLogic.Tests
{
    public class UiStyleTests
    {
        private sealed class MemoryStorage : IStorage
        {
            private readonly Dictionary<string, string> _items = new();
            public T Load<T>(string key) where T : new() =>
                _items.TryGetValue(key, out var json) ? JsonUtility.FromJson<T>(json) : new T();
            public void Save<T>(string key, T data) => _items[key] = JsonUtility.ToJson(data);
            public bool Exists(string key) => _items.ContainsKey(key);
            public void Delete(string key) => _items.Remove(key);
            public void DeleteAll() => _items.Clear();
        }

        [Test]
        public void Every_style_defines_all_roles_and_readable_text()
        {
            var roles = System.Enum.GetValues(typeof(ColorRole)).Length;
            Assert.AreEqual(UiStyles.All.Count, UiStyles.All.Select(s => s.Id).Distinct().Count(), "id không trùng");
            var problems = new List<string>();
            foreach (var style in UiStyles.All)
            {
                Assert.AreEqual(roles, style.Light.Length, style.Id + " sáng");
                Assert.AreEqual(roles, style.Dark.Length, style.Id + " tối");
                Assert.GreaterOrEqual(style.Regions.Length, 9, style.Id + ": Stars 9×9 cần 9 màu vùng");
                Assert.IsFalse(string.IsNullOrEmpty(style.Name));

                foreach (var dark in new[] { false, true })
                {
                    // Chuẩn WCAG: chữ chính trên nền ≥ 4.5, chữ trên nút màu nhấn ≥ 3.
                    Check(style, dark, ColorRole.TextPrimary, ColorRole.Background, 4.5f, problems);
                    Check(style, dark, ColorRole.TextPrimary, ColorRole.Surface, 4.5f, problems);
                    Check(style, dark, ColorRole.TextSecondary, ColorRole.Surface, 3f, problems);
                    Check(style, dark, ColorRole.AccentText, ColorRole.Accent, 3f, problems);
                    Check(style, dark, ColorRole.AccentInk, ColorRole.Surface, 3f, problems);
                }
            }
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }

        [Test]
        public void Chosen_style_and_dark_mode_are_saved()
        {
            var storage = new MemoryStorage();
            var theme = new ThemeService(storage);
            Assert.AreEqual(UiStyles.DefaultId, theme.Style.Id);

            theme.SetStyle("sealife");
            theme.Toggle();

            var reloaded = new ThemeService(storage);
            Assert.AreEqual("sealife", reloaded.Style.Id);
            Assert.IsTrue(reloaded.IsDark.Value);
            Assert.AreEqual(ThemeService.Get(UiStyles.Find("sealife"), true, ColorRole.Accent), reloaded.Get(ColorRole.Accent));

            Assert.AreEqual(UiStyles.DefaultId, UiStyles.Find("không có").Id, "id lạ thì dùng kiểu mặc định");
            Assert.AreEqual(UiStyles.DefaultId, UiStyles.Find("notebook").Id, "theme cũ đã bỏ thì về Mèo");
            CollectionAssert.AreEqual(new[] { "cats", "woodland", "sealife" }, UiStyles.All.Select(s => s.Id).ToArray(), "chỉ 3 theme con vật");
        }

        private static void Check(UiStyle style, bool dark, ColorRole fg, ColorRole bg, float min, List<string> problems)
        {
            var ratio = Contrast(ThemeService.Get(style, dark, fg), ThemeService.Get(style, dark, bg));
            if (ratio < min) problems.Add($"{style.Id} {(dark ? "tối" : "sáng")}: {fg}/{bg} = {ratio:0.00} < {min}");
        }

        private static float Contrast(Color a, Color b)
        {
            var la = Luminance(a);
            var lb = Luminance(b);
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        private static float Luminance(Color c) =>
            0.2126f * Linear(c.r) + 0.7152f * Linear(c.g) + 0.0722f * Linear(c.b);

        private static float Linear(float v) => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
    }
}
