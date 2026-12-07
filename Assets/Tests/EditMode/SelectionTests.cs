using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Selection;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class SelectionTests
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

        private static readonly IPuzzleGame[] Games = { new StarsGame(), new DuoGame(), new PixelGame() };

        [Test]
        public void All_games_are_selected_by_default_and_onboarding_runs_once()
        {
            var storage = new MemoryStorage();
            var selection = new SelectionFacade(storage, new EventBus(), Games);
            CollectionAssert.AreEqual(new[] { "stars", "duo", "pixel" }, selection.SelectedIds);
            Assert.IsFalse(selection.OnboardingDone);

            selection.CompleteOnboarding();
            Assert.IsTrue(new SelectionFacade(storage, new EventBus(), Games).OnboardingDone);
        }

        [Test]
        public void Toggling_persists_and_the_last_game_cannot_be_removed()
        {
            var storage = new MemoryStorage();
            var events = new EventBus();
            var changes = 0;
            events.Subscribe<SelectionChangedEvent>(_ => changes++);
            var selection = new SelectionFacade(storage, events, Games);

            Assert.IsTrue(selection.Toggle("duo"));
            Assert.IsTrue(selection.Toggle("pixel"));
            CollectionAssert.AreEqual(new[] { "stars" }, selection.SelectedIds);
            Assert.IsFalse(selection.Toggle("stars"), "không được bỏ trò cuối cùng");
            Assert.IsTrue(selection.IsSelected("stars"));
            Assert.AreEqual(2, changes);

            Assert.IsTrue(selection.Toggle("pixel"));
            var reloaded = new SelectionFacade(storage, new EventBus(), Games);
            CollectionAssert.AreEquivalent(new[] { "stars", "pixel" }, reloaded.SelectedIds);
            CollectionAssert.AreEqual(new[] { "stars", "pixel" }, reloaded.SelectedGames.Select(g => g.Id), "giữ thứ tự gốc của các trò");
        }
    }
}
