using System.Diagnostics;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Games;
using DailyLogic.Games.Pixel;
using NUnit.Framework;

namespace DailyLogic.Tests
{
    public class PixelTests
    {
        private static PixelCell[] Line(string s) =>
            s.Select(ch => ch == '#' ? PixelCell.Fill : ch == 'x' ? PixelCell.Cross : PixelCell.Empty).ToArray();

        [Test]
        public void Line_overlap_finds_cells_that_are_always_filled()
        {
            // Hàng 6 ô, gợi ý 4: hai ô giữa luôn được tô.
            var count = PixelLine.Analyze(new[] { 4 }, Line("......"), out var fill, out var empty);
            Assert.AreEqual(3, count);
            CollectionAssert.AreEqual(new[] { false, false, true, true, false, false }, fill);
            Assert.IsFalse(empty.Any(e => e));

            // Gợi ý 3 1 trong 5 ô: chỉ có đúng một cách xếp.
            PixelLine.Analyze(new[] { 3, 1 }, Line("....."), out fill, out empty);
            CollectionAssert.AreEqual(new[] { true, true, true, false, true }, fill);
            Assert.IsTrue(empty[3]);
        }

        [Test]
        public void Line_uses_known_cells_and_detects_contradictions()
        {
            // Gợi ý 2 trong 5 ô, ô 4 đã tô → khối phải là ô 3-4, các ô 0-2 trống.
            PixelLine.Analyze(new[] { 2 }, Line("....#"), out var fill, out var empty);
            Assert.IsTrue(fill[3] && fill[4]);
            Assert.IsTrue(empty[0] && empty[1] && empty[2]);

            Assert.AreEqual(0, PixelLine.Analyze(new[] { 2 }, Line("#.#.."), out _, out _), "hai ô tô rời nhau không khớp một khối 2");
            Assert.AreEqual(1, PixelLine.Analyze(new int[0], Line("....."), out _, out empty));
            Assert.IsTrue(empty.All(e => e), "gợi ý 0: cả hàng trống");
        }

        [TestCase(5), TestCase(8), TestCase(10)]
        public void Generated_levels_are_solvable_line_by_line(int size)
        {
            for (var seed = 1; seed <= 10; seed++)
            {
                var level = PixelGenerator.Generate(size, seed);
                var cells = new PixelCell[size * size];
                Assert.IsTrue(PixelLine.Propagate(level, cells));
                for (var i = 0; i < cells.Length; i++)
                    Assert.AreEqual(level.Solution[i], cells[i] == PixelCell.Fill, $"seed {seed} ô {i}");
            }
        }

        [TestCase(6), TestCase(10)]
        public void Tactics_are_always_correct_and_solve_the_board(int size)
        {
            for (var seed = 1; seed <= 10; seed++)
            {
                var level = PixelGenerator.Generate(size, seed);
                var board = new PixelBoardModel(level);
                for (var step = 0; step < 300 && !board.IsSolved; step++)
                {
                    var tactic = board.FindTactic();
                    Assert.IsFalse(tactic.IsReveal, "đề Pixel luôn giải được bằng suy luận từng hàng");
                    foreach (var (index, value) in tactic.Moves)
                        Assert.AreEqual(level.Solution[index] ? PixelCell.Fill : PixelCell.Cross, (PixelCell)value);
                    board.ApplyTactic(tactic);
                }
                Assert.IsTrue(board.IsSolved);
            }
        }

        [Test]
        public void Strict_mode_rejects_moves_that_break_a_line()
        {
            // Hình 5×5 tự dựng: hàng 0 tô kín (gợi ý 5).
            var solution = new bool[25];
            for (var c = 0; c < 5; c++) solution[c] = true;
            solution[6] = solution[12] = solution[18] = solution[24] = true;
            var level = PixelGenerator.Build(5, 0, solution);
            var board = new PixelBoardModel(level);
            var lives = new LivesCondition(board);

            board.Tap(0);                                    // tô ô đầu hàng 0: hợp lệ
            Assert.AreEqual(PixelCell.Fill, board.States[0]);
            Assert.AreEqual(3, lives.Lives);

            board.Tap(0);                                    // đổi thành X: hàng gợi ý 5 không thể có X → phạm luật
            Assert.AreEqual(PixelCell.Fill, board.States[0], "nước đi phạm luật bị hủy");
            Assert.AreEqual(2, lives.Lives);
            lives.Dispose();
        }

        [Test]
        public void A_month_of_daily_levels_generates_quickly()
        {
            var game = new PixelGame();
            var watch = Stopwatch.StartNew();
            for (var i = 0; i < 30; i++) game.LevelFor(LevelRequest.Daily(new DateId(20261201).AddDays(i)));
            Assert.Less(watch.ElapsedMilliseconds, 10000);
        }
    }
}
