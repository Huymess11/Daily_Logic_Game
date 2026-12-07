using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Tetra
{
    /// <summary>Bàn Tetra: chạm Trống → Tô → X → Trống; kéo để tô (hoặc đánh X) nhiều ô liền.</summary>
    public sealed class TetraBoardModel : PuzzleBoard<TetraCell>
    {
        public TetraLevel Level { get; }
        public int Size => Level.Size;

        public TetraBoardModel(TetraLevel level) : base(level.Size * level.Size) => Level = level;

        public static TetraCell Next(TetraCell cell) => cell switch
        {
            TetraCell.Empty => TetraCell.Shaded,
            TetraCell.Shaded => TetraCell.Cross,
            _ => TetraCell.Empty,
        };

        public void Tap(int index)
        {
            if (IsSolved) return;
            BeginAction();
            Set(index, Next(Cells[index]));
            EndAction();
        }

        /// <summary>Kéo: đổi các ô đang ở trạng thái <paramref name="from"/> thành <paramref name="to"/> (gọi giữa BeginAction/EndAction).</summary>
        public void Paint(int index, TetraCell from, TetraCell to)
        {
            if (Cells[index] == from) Set(index, to);
        }

        /// <summary>Loại hình của khối đã tô đủ 4 ô trong vùng (null nếu chưa đủ hoặc không phải khối hợp lệ).</summary>
        /// <summary>Mục tiêu nhỏ: vùng đã tô thành một khối L/I/T/S hợp lệ.</summary>
        public override int CompletedGoals => Enumerable.Range(0, Level.RegionCount).Count(r => ShapeOf(r) != null);

        public TetraShape? ShapeOf(int region)
        {
            var cells = Level.CellsOf(region).Where(i => Cells[i] == TetraCell.Shaded).ToList();
            if (cells.Count != 4) return null;
            var points = cells.Select(i => (i / Size, i % Size)).ToList();
            if (!TetraSolver.Connected(Level, Enumerable.Range(0, Cells.Length).Select(i => cells.Contains(i)).ToArray(), null)) return null;
            return Tetromino.Classify(points);
        }

        /// <summary>
        /// Lỗi chắc chắn: vùng tô quá 4 ô, vùng đủ 4 ô nhưng không thành khối L/I/T/S, ô vuông 2×2 tô kín,
        /// hai khối cùng hình sát cạnh nhau.
        /// </summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            var shapes = new TetraShape?[Level.RegionCount];
            for (var r = 0; r < shapes.Length; r++)
            {
                var shaded = Level.CellsOf(r).Where(i => Cells[i] == TetraCell.Shaded).ToList();
                shapes[r] = ShapeOf(r);
                if (shaded.Count > 4 || (shaded.Count == 4 && shapes[r] == null))
                    foreach (var i in shaded) bad[i] = true;
            }
            for (var r = 0; r < Size - 1; r++)
            for (var c = 0; c < Size - 1; c++)
            {
                var i = r * Size + c;
                var square = new[] { i, i + 1, i + Size, i + Size + 1 };
                if (square.All(x => Cells[x] == TetraCell.Shaded))
                    foreach (var x in square) bad[x] = true;
            }
            for (var i = 0; i < Cells.Length; i++)
            {
                if (Cells[i] != TetraCell.Shaded) continue;
                foreach (var n in TetraSolver.Neighbors(i, Size))
                {
                    int ra = Level.Regions[i], rb = Level.Regions[n];
                    if (ra == rb || Cells[n] != TetraCell.Shaded || shapes[ra] == null || shapes[ra] != shapes[rb]) continue;
                    bad[i] = bad[n] = true;
                }
            }
            return bad;
        }

        protected override bool CheckSolved()
        {
            for (var i = 0; i < Cells.Length; i++)
                if ((Cells[i] == TetraCell.Shaded) != Level.Solution[i]) return false;
            return true;
        }

        protected override bool IsWrong(int index) =>
            (Cells[index] == TetraCell.Shaded && !Level.Solution[index]) || (Cells[index] == TetraCell.Cross && Level.Solution[index]);

        protected override bool TryGetHintMove(out int index, out TetraCell value)
        {
            index = Array.IndexOf(Cells, TetraCell.Empty);
            value = index >= 0 && Level.Solution[index] ? TetraCell.Shaded : TetraCell.Cross;
            return index >= 0;
        }

        protected override TacticHint FindGameTactic() => TetraTactics.Find(Level, Cells.ToArray());

        protected override string DescribeState(TetraCell state) => state switch
        {
            TetraCell.Shaded => Loc.T("ô tô"),
            TetraCell.Cross => "X",
            _ => Loc.T("trống"),
        };
    }

    /// <summary>
    /// Gợi ý chiến thuật Tetra: mỗi vùng giữ danh sách cách đặt khối còn khả dĩ; suy luận theo bậc:
    /// 1 phần chung/ngoài mọi cách đặt, 2 không 2×2 và không trùng hình, 3 phải liền một khối, 4 thử và loại trừ.
    /// </summary>
    public static class TetraTactics
    {
        private const int MaxCellsPerHint = 6;

        public static TacticHint Find(TetraLevel level, TetraCell[] cells)
        {
            var (value, difficulty, round) = TetraDeduction.Deduce(level, cells);
            var pending = Enumerable.Range(0, cells.Length).Where(i => cells[i] == TetraCell.Empty && value[i] != TetraCell.Empty).ToList();
            if (pending.Count == 0) return null;

            var easiest = pending.Min(i => difficulty[i]);
            var earliest = pending.Where(i => difficulty[i] == easiest).Min(i => round[i]);
            // Gom theo vùng để mỗi gợi ý nói về một vùng.
            var region = pending.Where(i => difficulty[i] == easiest && round[i] == earliest).Select(i => level.Regions[i]).First();
            var targets = pending.Where(i => difficulty[i] == easiest && round[i] == earliest && level.Regions[i] == region)
                .Take(MaxCellsPerHint).ToList();
            var moves = targets.Select(i => (i, (int)value[i])).ToList();
            var focus = level.CellsOf(region).ToList();

            var shades = moves.Count(m => m.Item2 == (int)TetraCell.Shaded);
            var result = shades > 0 && shades < moves.Count
                ? Loc.F("{0} ô phải tô và {1} ô chắc chắn trống", shades, moves.Count - shades)
                : shades > 0 ? Loc.F("{0} ô phải tô", shades) : Loc.F("{0} ô chắc chắn trống (đánh X)", moves.Count);
            var (title, text) = easiest switch
            {
                <= 1 => (Loc.T("Phần chung trong vùng"),
                    Loc.T("Thử mọi cách đặt một khối 4 ô vào vùng tô nhạt (khớp các ô đã biết): ")),
                2 => (Loc.T("Không 2×2, không trùng hình"),
                    Loc.T("Bỏ các cách đặt tạo ô vuông 2×2 tô kín, hoặc đặt khối sát một khối cùng hình ở vùng bên cạnh: ")),
                3 => (Loc.T("Phải liền một khối"),
                    Loc.T("Bỏ các cách đặt khiến các ô tô không còn đường nối liền với nhau: ")),
                _ => (Loc.T("Thử và loại trừ"),
                    Loc.T("Thử lần lượt từng cách đặt; cách nào dẫn tới mâu thuẫn (vùng không còn chỗ, ô 2×2, khối cùng hình sát nhau, hay các ô tô bị tách rời) thì bỏ. Với các cách còn lại: ")),
            };
            return new TacticHint(title, text + result + ".", focus, moves, Math.Max(1, easiest));
        }
    }
}
