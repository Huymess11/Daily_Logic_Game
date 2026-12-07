using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Games;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class HintTests
    {
        [Test]
        public void Stars_hint_fixes_a_wrong_star_before_revealing()
        {
            var level = StarsGenerator.Generate(6, 11);
            var model = new StarsBoardModel(level);
            var wrong = level.Index(0, (level.SolutionColumns[0] + 3) % 6);
            model.Tap(wrong);
            model.Tap(wrong); // đặt sao sai chỗ

            var first = model.UseHint();
            Assert.AreEqual(HintKind.FixedMistake, first.Kind);
            Assert.AreEqual(wrong, first.Index);
            Assert.AreEqual(TileState.Empty, model.States[wrong]);

            var second = model.UseHint();
            Assert.AreEqual(HintKind.RevealedCell, second.Kind);
            Assert.AreEqual(TileState.Star, model.States[second.Index]);
            Assert.AreEqual(2, model.HintCount);
        }

        [TestCase(6), TestCase(8)]
        public void Only_hints_solve_a_board(int size)
        {
            IPuzzleBoard stars = new StarsBoardModel(StarsGenerator.Generate(size, 3));
            IPuzzleBoard duo = new DuoBoardModel(DuoGenerator.Generate(size, 3));
            foreach (var board in new[] { stars, duo })
            {
                for (var i = 0; i < size * size && !board.IsSolved; i++) board.UseHint();
                Assert.IsTrue(board.IsSolved, board.GetType().Name);
                Assert.AreEqual(HintKind.None, board.UseHint().Kind);
            }
        }

        [Test]
        public void Hint_can_be_undone()
        {
            var model = new DuoBoardModel(DuoGenerator.Generate(6, 2));
            var hint = model.UseHint();
            Assert.AreNotEqual(DuoMark.Empty, model.States[hint.Index]);
            model.Undo();
            Assert.AreEqual(DuoMark.Empty, model.States[hint.Index]);
        }
    }

    public class SessionSaveTests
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
        public void Progress_round_trips_and_is_deleted_when_solved()
        {
            var saves = new SessionSaveService(new MemoryStorage());
            var date = LevelRequest.Daily(new DateId(20261201));
            var level = DuoGenerator.Generate(6, 9);
            var board = new DuoBoardModel(level);
            var free = System.Array.IndexOf(level.Givens, false);
            board.Tap(free);
            board.UseHint();

            saves.Save(DuoGame.GameId, date, board, 42.5f);
            Assert.IsTrue(saves.TryLoad(DuoGame.GameId, date, out var saved));
            Assert.AreEqual(42.5f, saved.Elapsed);

            var restored = new DuoBoardModel(level);
            restored.Restore(saved.Cells, saved.Hints, saved.Undos);
            CollectionAssert.AreEqual(board.States, restored.States);
            Assert.AreEqual(1, restored.HintCount);
            Assert.IsFalse(restored.CanUndo, "khôi phục không tạo lịch sử hoàn tác");

            while (!restored.IsSolved) restored.UseHint();
            saves.Save(DuoGame.GameId, date, restored, 60f);
            Assert.IsFalse(saves.Has(DuoGame.GameId, date));
        }
    }
}
