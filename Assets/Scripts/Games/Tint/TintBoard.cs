using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Tint
{
    /// <summary>
    /// Giá trị một ô của bàn Tint: 0 = còn màu ban đầu, k + 1 = đã tô màu k.
    /// Ô cuối cùng (sau lưới) không hiển thị: lưu số lượt đã dùng, để hoàn tác/xóa hết/lưu ván đều đếm lượt đúng.
    /// </summary>
    public enum TintCell
    {
        Original = 0,
    }

    /// <summary>Bàn Tint: chọn màu rồi chạm một mảng để tô; hết lượt cho phép thì phải hoàn tác hoặc chơi lại.</summary>
    public sealed class TintBoardModel : PuzzleBoard<TintCell>
    {
        public TintLevel Level { get; }
        public int Size => Level.Size;
        private int MovesCell => Size * Size;

        public TintBoardModel(TintLevel level) : base(level.Size * level.Size + 1) => Level = level;

        public int ColorAt(int index) => Cells[index] == TintCell.Original ? Level.Start[index] : (int)Cells[index] - 1;
        public int MovesUsed => (int)Cells[MovesCell];
        public int MovesLeft => Level.Par - MovesUsed;
        public int[] Colors() => Enumerable.Range(0, Size * Size).Select(ColorAt).ToArray();

        /// <summary>Tô mảng chứa ô <paramref name="index"/> sang màu <paramref name="color"/> (một lượt).</summary>
        public bool Fill(int index, int color)
        {
            if (IsSolved || Frozen || MovesLeft <= 0 || ColorAt(index) == color) return false;
            BeginAction();
            foreach (var cell in TintSolver.Region(Colors(), Size, index)) Set(cell, (TintCell)(color + 1));
            Set(MovesCell, (TintCell)(MovesUsed + 1));
            EndAction();
            return true;
        }

        /// <summary>Không có ô "phạm luật": chỉ có hết lượt hay chưa.</summary>
        protected override bool[] FindConflicts() => new bool[Cells.Length];

        protected override bool CheckSolved()
        {
            var first = ColorAt(0);
            for (var i = 1; i < Size * Size; i++)
                if (ColorAt(i) != first) return false;
            return true;
        }

        protected override bool IsWrong(int index) => false;

        /// <summary>Không mở từng ô: mọi gợi ý đều là một lượt tô trọn mảng (FindGameTactic).</summary>
        protected override bool TryGetHintMove(out int index, out TintCell value)
        {
            index = -1;
            value = TintCell.Original;
            return false;
        }

        protected override TacticHint FindGameTactic()
        {
            var colors = Colors();
            var plan = MovesLeft > 0 ? TintSolver.Solve(colors, Size, MovesLeft) : null;
            if (plan == null)
                return new TacticHint(Loc.T("Không kịp nữa"),
                    Loc.F("Từ bảng hiện tại không còn cách đưa cả bảng về một màu trong {0} lượt còn lại. Hãy hoàn tác vài lượt hoặc xóa hết để làm lại.", Math.Max(0, MovesLeft)),
                    Array.Empty<int>(), Array.Empty<(int, int)>(), 1);

            var (cell, color) = plan[0];
            var region = TintSolver.Region(colors, Size, cell);
            var moves = region.Select(i => (i, color + 1)).ToList();
            moves.Add((MovesCell, MovesUsed + 1));
            return new TacticHint(Loc.T("Lượt đi tiếp theo"),
                Loc.F("Đổi mảng tô đậm sang màu {0}: nó nhập với các mảng cùng màu bên cạnh, ", color + 1) +
                Loc.F("và từ đó vẫn đưa được cả bảng về một màu trong {0} lượt (còn {1} lượt).", plan.Count, MovesLeft),
                region, moves, Math.Min(5, Math.Max(1, Level.Par - 1)));
        }

        protected override string DescribeState(TintCell state) =>
            state == TintCell.Original ? Loc.T("màu ban đầu") : Loc.F("màu {0}", (int)state);
    }
}
