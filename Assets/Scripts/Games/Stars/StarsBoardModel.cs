using DailyLogic.Core;
using System.Collections.Generic;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Bàn Stars. Phần trạng thái + hoàn tác nằm ở PuzzleBoard; lớp này chỉ thêm thao tác và luật riêng.
    /// </summary>
    public sealed class StarsBoardModel : PuzzleBoard<TileState>
    {
        private readonly BoardOption[] _options;

        public StarsLevel Level { get; }
        public bool AutoCross { get; set; }

        /// <summary>Mục tiêu nhỏ: hàng / cột / vùng màu đã có đúng một sao và sao đó không phạm luật.</summary>
        public override int CompletedGoals
        {
            get
            {
                var n = Level.Size;
                int[] rows = new int[n], cols = new int[n], regions = new int[n];
                var bad = Conflicts;
                for (var i = 0; i < Cells.Length; i++)
                {
                    if (Cells[i] != TileState.Star) continue;
                    // Sao phạm luật làm hỏng cả ba đơn vị chứa nó.
                    var w = bad != null && bad[i] ? 100 : 1;
                    rows[Level.Row(i)] += w;
                    cols[Level.Col(i)] += w;
                    if (Level.RegionAt(i) < n) regions[Level.RegionAt(i)] += w;
                }
                var count = 0;
                for (var k = 0; k < n; k++)
                    count += (rows[k] == 1 ? 1 : 0) + (cols[k] == 1 ? 1 : 0) + (regions[k] == 1 ? 1 : 0);
                return count;
            }
        }
        public override IReadOnlyList<BoardOption> Options => _options;

        public StarsBoardModel(StarsLevel level) : base(level.Size * level.Size)
        {
            Level = level;
            _options = new[] { new BoardOption(Loc.T("Tự đánh X khi đặt sao"), () => AutoCross, v => AutoCross = v) };
        }

        /// <summary>Chạm một ô: Trống → X → Sao → Trống.</summary>
        public void Tap(int index)
        {
            if (IsSolved) return;
            BeginAction();
            var next = Cells[index] switch
            {
                TileState.Empty => TileState.Cross,
                TileState.Cross => TileState.Star,
                _ => TileState.Empty,
            };
            Set(index, next);
            if (next == TileState.Star && AutoCross)
                foreach (var blocked in StarsRules.BlockedBy(Level, index))
                    if (Cells[blocked] == TileState.Empty)
                        Set(blocked, TileState.Cross);
            EndAction();
        }

        /// <summary>Tô khi kéo: chỉ đổi ô Trống thành X, hoặc xóa X thành Trống. Không bao giờ đè lên sao.</summary>
        public void Paint(int index, TileState target)
        {
            var state = Cells[index];
            var allowed = (target == TileState.Cross && state == TileState.Empty)
                          || (target == TileState.Empty && state == TileState.Cross);
            if (allowed) Set(index, target);
        }

        private bool IsSolutionStar(int index) => Level.SolutionColumns[Level.Row(index)] == Level.Col(index);

        /// <summary>Sai khi đặt sao ở chỗ không có sao, hoặc đánh X lên chỗ có sao.</summary>
        protected override bool IsWrong(int index) =>
            (Cells[index] == TileState.Star && !IsSolutionStar(index))
            || (Cells[index] == TileState.Cross && IsSolutionStar(index));

        /// <summary>
        /// Gợi ý ngôi sao ở vùng còn ít ô trống nhất: đó thường là vùng người chơi sắp suy ra được,
        /// nên gợi ý giống một bước suy luận tự nhiên hơn là một ô ngẫu nhiên.
        /// </summary>
        protected override bool TryGetHintMove(out int index, out TileState value)
        {
            index = -1;
            value = TileState.Star;
            var best = int.MaxValue;
            for (var row = 0; row < Level.Size; row++)
            {
                var cell = Level.Index(row, Level.SolutionColumns[row]);
                if (Cells[cell] == TileState.Star) continue;
                var openInRegion = 0;
                for (var i = 0; i < Cells.Length; i++)
                    if (Level.RegionAt(i) == Level.RegionAt(cell) && Cells[i] == TileState.Empty)
                        openInRegion++;
                if (openInRegion >= best) continue;
                best = openInRegion;
                index = cell;
            }
            return index >= 0;
        }

        protected override TacticHint FindGameTactic() => StarsTactics.Find(Level, Cells);

        protected override string DescribeState(TileState state) => state switch
        {
            TileState.Star => Loc.T("sao"),
            TileState.Cross => "X",
            _ => Loc.T("trống"),
        };

        protected override bool[] FindConflicts() => StarsRules.FindConflicts(Level, Cells);
        protected override bool CheckSolved() => StarsRules.IsSolved(Level, Cells);
    }
}
