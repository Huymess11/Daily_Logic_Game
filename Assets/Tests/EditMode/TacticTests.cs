using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Stars;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class TacticTests
    {
        /// <summary>
        /// Giải hết bàn chỉ bằng gợi ý chiến thuật, kiểm tra mọi nước suy ra đều khớp lời giải.
        /// Đây là test quan trọng nhất: một suy luận sai sẽ dạy người chơi điều sai.
        /// </summary>
        [TestCase(6), TestCase(7), TestCase(8)]
        public void Stars_tactics_are_always_correct(int size)
        {
            var reveals = 0;
            for (var seed = 1; seed <= 15; seed++)
            {
                var level = StarsGenerator.Generate(size, seed);
                var board = new StarsBoardModel(level);
                for (var step = 0; step < 500 && !board.IsSolved; step++)
                {
                    var tactic = board.FindTactic();
                    Assert.IsNotNull(tactic);
                    if (tactic.IsReveal) reveals++;
                    foreach (var (index, value) in tactic.Moves)
                    {
                        var isStar = level.SolutionColumns[level.Row(index)] == level.Col(index);
                        var expected = isStar ? TileState.Star : TileState.Cross;
                        Assert.AreEqual(expected, (TileState)value, $"seed {seed} · {tactic.Title} · ô {index}");
                    }
                    board.ApplyTactic(tactic);
                }
                Assert.IsTrue(board.IsSolved, $"seed {seed}");
            }
            UnityEngine.Debug.Log($"Stars {size}x{size}: {reveals} lần phải mở ô trên 15 đề");
        }

        [TestCase(6), TestCase(8)]
        public void Duo_tactics_are_always_correct(int size)
        {
            var reveals = 0;
            for (var seed = 1; seed <= 15; seed++)
            {
                var level = DuoGenerator.Generate(size, seed);
                var board = new DuoBoardModel(level);
                for (var step = 0; step < 500 && !board.IsSolved; step++)
                {
                    var tactic = board.FindTactic();
                    Assert.IsNotNull(tactic);
                    if (tactic.IsReveal) reveals++;
                    foreach (var (index, value) in tactic.Moves)
                    {
                        var expected = level.Solution[index] == 0 ? DuoMark.Dot : DuoMark.Ring;
                        Assert.AreEqual(expected, (DuoMark)value, $"seed {seed} · {tactic.Title} · ô {index}");
                    }
                    board.ApplyTactic(tactic);
                }
                Assert.IsTrue(board.IsSolved, $"seed {seed}");
            }
            UnityEngine.Debug.Log($"Duo {size}x{size}: {reveals} lần phải mở ô trên 15 đề");
        }

        [Test]
        public void Mistakes_are_fixed_first_and_preview_does_not_change_the_board()
        {
            var level = StarsGenerator.Generate(6, 4);
            var board = new StarsBoardModel(level);
            var wrong = level.Index(2, (level.SolutionColumns[2] + 2) % 6);
            board.Tap(wrong);
            board.Tap(wrong);

            var previews = 0;
            board.TacticPreviewChanged += () => previews++;
            var tactic = board.FindTactic();
            Assert.AreEqual("Sửa ô sai", tactic.Title);

            board.PreviewTactic(tactic);
            Assert.AreEqual(TileState.Star, board.States[wrong]);
            Assert.AreSame(tactic, board.PreviewedTactic);

            board.ApplyTactic(tactic);
            Assert.AreEqual(TileState.Empty, board.States[wrong]);
            Assert.IsNull(board.PreviewedTactic);
            Assert.AreEqual(2, previews);
            Assert.AreEqual(1, board.HintCount);
        }

        [Test]
        public void Duo_basic_tactics_have_expected_names()
        {
            const int n = 6;
            var level = new DuoLevel { Size = n, Solution = new int[n * n], Givens = new bool[n * n] };
            var s = new DuoMark[n * n];
            s[0] = s[1] = DuoMark.Dot;
            Assert.AreEqual("Cặp giống nhau", DuoTactics.Find(n, s).Title);

            s = new DuoMark[n * n];
            s[0] = s[2] = DuoMark.Ring;
            var sandwich = DuoTactics.Find(n, s);
            Assert.AreEqual("Kẹp giữa", sandwich.Title);
            Assert.AreEqual((1, (int)DuoMark.Dot), sandwich.Moves[0]);
            Assert.IsNotNull(level);
        }
    }
}
