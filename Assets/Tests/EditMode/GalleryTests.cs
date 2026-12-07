using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games.Pixel;
using DailyLogic.Meta.Gallery;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class GalleryTests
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

        /// <summary>Tranh vẽ tay không qua bộ sinh đề, nên phải tự kiểm tra: vuông, id không trùng, và giải được không cần đoán.</summary>
        [Test]
        public void Every_picture_is_square_unique_and_solvable_by_deduction()
        {
            var pictures = PixelPictures.All;
            Assert.AreEqual(pictures.Count, pictures.Select(p => p.Id).Distinct().Count());
            foreach (var picture in pictures)
            {
                Assert.IsTrue(picture.Rows.All(r => r.Length == picture.Size), $"{picture.Id}: hàng phải dài {picture.Size}");
                Assert.IsTrue(UnityEngine.ColorUtility.TryParseHtmlString("#" + picture.Tint, out _), picture.Id);

                var level = picture.ToLevel();
                var cells = new PixelCell[level.Size * level.Size];
                Assert.IsTrue(PixelLine.Propagate(level, cells), picture.Id);
                for (var i = 0; i < cells.Length; i++)
                    Assert.AreEqual(level.Solution[i], cells[i] == PixelCell.Fill, $"{picture.Id}: ô {i} không suy ra được");

                var board = new PixelBoardModel(level);
                while (!board.IsSolved)
                {
                    var tactic = board.FindTactic();
                    Assert.IsFalse(tactic.IsReveal, $"{picture.Id}: gợi ý không được phải mở ô");
                    board.ApplyTactic(tactic);
                }
            }
        }

        [Test]
        public void Pictures_unlock_one_after_another()
        {
            var storage = new MemoryStorage();
            var gallery = new GalleryFacade(storage, new EventBus());
            var ids = gallery.Pictures.Select(p => p.Id).ToArray();
            Assert.IsTrue(gallery.IsUnlocked(0));
            Assert.IsFalse(gallery.IsUnlocked(1));

            gallery.RecordCompleted(ids[0], 90);
            Assert.IsTrue(gallery.IsUnlocked(1));
            Assert.IsFalse(gallery.IsUnlocked(2));

            gallery.RecordCompleted(ids[0], 60);
            var reloaded = new GalleryFacade(storage, new EventBus());
            Assert.AreEqual(1, reloaded.CompletedCount, "giải lại không tính thêm bức");
            Assert.IsTrue(reloaded.TryGetTime(ids[0], out var best));
            Assert.AreEqual(60f, best);
        }
    }
}
