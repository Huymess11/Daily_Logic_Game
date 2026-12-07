using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core.Storage;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Stars;
using DailyLogic.Games.Tint;
using DailyLogic.Games.Trio;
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

        /// <summary>
        /// Trio: mỗi bước (ba thẻ + cờ "đã tìm") phải để người chơi tự chạm, không thành nút Áp dụng,
        /// và bàn tay phải chỉ vào thẻ chứ không chỉ vào cờ.
        /// </summary>
        [Test]
        public void Trio_tutorial_is_hands_on()
        {
            var game = new TrioGame();
            var board = new TrioBoardModel(game.LevelFor(LevelRequest.Tutorial()));
            FollowHandsOn(game, board, (b, i) => ((TrioBoardModel)b).Tap(i), board.CardCount);
        }

        /// <summary>Tint: một chạm tô cả mảng, nên bước hướng dẫn luôn để người chơi tự chạm.</summary>
        [Test]
        public void Tint_tutorial_is_hands_on()
        {
            var game = new TintGame();
            var board = new TintBoardModel(game.LevelFor(LevelRequest.Tutorial()));
            // Như view: màu của gợi ý được chọn sẵn, người chơi chỉ chạm mảng.
            FollowHandsOn(game, board, (b, i) =>
            {
                var color = b.PreviewedTactic.Moves.First(m => m.index == i).value - 1;
                ((TintBoardModel)b).Fill(i, color);
            }, board.Size * board.Size);
        }

        private static void FollowHandsOn(IPuzzleGame game, IPuzzleBoard board, System.Action<IPuzzleBoard, int> tap, int cellCount)
        {
            var coach = new TutorialCoach(board, game);
            coach.Begin();
            var introPages = 0;
            var guided = 0;
            for (var step = 0; step < 300 && coach.IsActive; step++)
            {
                if (coach.ButtonLabel != null)
                {
                    Assert.AreEqual(0, guided, "sau phần giới thiệu không được có bước Áp dụng: " + coach.Title);
                    introPages++;
                    coach.Continue();
                    continue;
                }
                var targets = coach.PointerTargets;
                Assert.IsNotEmpty(targets, "bàn tay phải có chỗ để chỉ: " + coach.Title);
                Assert.IsTrue(targets.All(i => i < cellCount), "bàn tay chỉ vào ô/thẻ thật trên bàn");
                guided++;
                tap(board, targets[0]);
            }
            Assert.AreEqual(game.TutorialIntro.Count, introPages);
            Assert.Greater(guided, 0);
            Assert.IsTrue(board.IsSolved);
            coach.Dispose();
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
