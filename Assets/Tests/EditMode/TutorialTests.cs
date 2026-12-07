using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Stars;
using DailyLogic.Meta.Tutorials;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TutorialTests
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

        /// <summary>
        /// Giả lập người chơi làm theo hướng dẫn: bấm nút khi có nút, còn lại chạm đúng các ô được tô đậm.
        /// Hướng dẫn phải dẫn tới bàn giải xong, và bàn phải chặn chạm vào ô không được chỉ định.
        /// </summary>
        [Test]
        public void Stars_tutorial_can_be_followed_to_the_end()
        {
            var game = new StarsGame();
            var level = game.LevelFor(LevelRequest.Tutorial());
            Assert.AreEqual(5, level.Size);
            var board = new StarsBoardModel(level);
            FollowTutorial(game, board, (b, i) => ((StarsBoardModel)b).Tap(i));
        }

        [Test]
        public void Duo_tutorial_can_be_followed_to_the_end()
        {
            var game = new DuoGame();
            var board = new DuoBoardModel(game.LevelFor(LevelRequest.Tutorial()));
            FollowTutorial(game, board, (b, i) => ((DuoBoardModel)b).Tap(i));
        }

        [Test]
        public void Pixel_tutorial_can_be_followed_to_the_end()
        {
            var game = new PixelGame();
            var board = new PixelBoardModel(game.LevelFor(LevelRequest.Tutorial()));
            FollowTutorial(game, board, (b, i) => ((PixelBoardModel)b).Tap(i));
        }

        private static void FollowTutorial(IPuzzleGame game, IPuzzleBoard board, System.Action<IPuzzleBoard, int> tap)
        {
            var coach = new TutorialCoach(board, game);
            coach.Begin();
            Assert.AreEqual(game.TutorialIntro[0].title, coach.Title);

            var blockedChecked = false;
            for (var step = 0; step < 300 && coach.IsActive; step++)
            {
                if (coach.ButtonLabel != null)
                {
                    coach.Continue();
                    continue;
                }

                var tactic = board.PreviewedTactic;
                Assert.IsNotNull(tactic, "đang chờ người chơi thì phải có ô tô sáng");

                if (!blockedChecked)
                {
                    var other = Enumerable.Range(0, board.Snapshot().Length).First(i => !tactic.IsTarget(i));
                    var before = board.ValueAt(other);
                    tap(board, other);
                    Assert.AreEqual(before, board.ValueAt(other), "ô ngoài hướng dẫn phải bị khóa");
                    blockedChecked = true;
                }

                var (index, value) = tactic.Moves.First(m => board.ValueAt(m.index) != m.value);
                for (var t = 0; t < 3 && board.ValueAt(index) != value; t++) tap(board, index);
            }

            Assert.IsTrue(board.IsSolved);
            Assert.IsFalse(coach.IsActive);
            Assert.IsNull(board.InputFilter, "xong hướng dẫn thì mở khóa bàn");
            coach.Dispose();
        }

        [Test]
        public void Tutorial_completion_is_remembered_and_can_be_reset()
        {
            var storage = new MemoryStorage();
            var tutorials = new TutorialFacade(storage);
            Assert.IsFalse(tutorials.IsCompleted("stars"));
            tutorials.MarkCompleted("stars");
            Assert.IsTrue(new TutorialFacade(storage).IsCompleted("stars"));
            Assert.IsFalse(tutorials.IsCompleted("duo"));

            tutorials.ResetAll();
            Assert.IsFalse(new TutorialFacade(storage).IsCompleted("stars"));
        }
    }
}
