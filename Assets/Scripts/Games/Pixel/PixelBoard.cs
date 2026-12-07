using DailyLogic.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Pixel
{
    /// <summary>Bàn Pixel: chạm Trống → Tô → X → Trống. Giải xong khi các ô tô khớp hình (X là tùy chọn).</summary>
    public sealed class PixelBoardModel : PuzzleBoard<PixelCell>
    {
        public PixelLevel Level { get; }
        public int Size => Level.Size;

        public PixelBoardModel(PixelLevel level) : base(level.Size * level.Size) => Level = level;

        /// <summary>Mục tiêu nhỏ: hàng / cột đã khớp đúng số gợi ý.</summary>
        public override int CompletedGoals =>
            Enumerable.Range(0, Size).Count(k => IsLineComplete(true, k)) + Enumerable.Range(0, Size).Count(k => IsLineComplete(false, k));

        public static PixelCell Next(PixelCell cell) => cell switch
        {
            PixelCell.Empty => PixelCell.Fill,
            PixelCell.Fill => PixelCell.Cross,
            _ => PixelCell.Empty,
        };

        public void Tap(int index)
        {
            if (IsSolved) return;
            BeginAction();
            Set(index, Next(Cells[index]));
            EndAction();
        }

        /// <summary>Kéo: đổi các ô đang ở trạng thái <paramref name="from"/> thành <paramref name="to"/>.</summary>
        public void Paint(int index, PixelCell from, PixelCell to)
        {
            if (Cells[index] == from) Set(index, to);
        }

        /// <summary>Hàng/cột đã khớp đúng gợi ý (để làm mờ số gợi ý).</summary>
        public bool IsLineComplete(bool row, int line)
        {
            var cells = row ? Level.RowCells(line) : Level.ColCells(line);
            var clues = row ? Level.RowClues[line] : Level.ColClues[line];
            return PixelLevel.CluesOf(cells.Select(i => Cells[i] == PixelCell.Fill).ToArray()).SequenceEqual(clues);
        }

        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            for (var line = 0; line < Size * 2; line++)
            {
                var row = line < Size;
                var cells = row ? Level.RowCells(line) : Level.ColCells(line - Size);
                var clues = row ? Level.RowClues[line] : Level.ColClues[line - Size];
                if (PixelLine.Analyze(clues, cells.Select(i => Cells[i]).ToArray(), out _, out _) > 0) continue;
                foreach (var i in cells)
                    if (Cells[i] != PixelCell.Empty) bad[i] = true;
            }
            return bad;
        }

        protected override bool CheckSolved()
        {
            for (var i = 0; i < Cells.Length; i++)
                if ((Cells[i] == PixelCell.Fill) != Level.Solution[i]) return false;
            return true;
        }

        protected override bool IsWrong(int index) =>
            (Cells[index] == PixelCell.Fill && !Level.Solution[index])
            || (Cells[index] == PixelCell.Cross && Level.Solution[index]);

        protected override bool TryGetHintMove(out int index, out PixelCell value)
        {
            index = Array.IndexOf(Cells, PixelCell.Empty);
            value = index >= 0 && Level.Solution[index] ? PixelCell.Fill : PixelCell.Cross;
            return index >= 0;
        }

        protected override TacticHint FindGameTactic() => PixelTactics.Find(Level, Cells);

        protected override string DescribeState(PixelCell state) => state switch
        {
            PixelCell.Fill => Loc.T("ô tô"),
            PixelCell.Cross => "X",
            _ => Loc.T("trống"),
        };
    }

    /// <summary>
    /// Gợi ý chiến thuật cho Pixel: tìm một hàng/cột mà phép "thử mọi cách xếp" suy ra được ô mới.
    /// Ưu tiên hàng chưa có ô nào biết (chỉ cần gợi ý số, dễ nhất), rồi tới hàng suy ra được nhiều ô nhất.
    /// </summary>
    public static class PixelTactics
    {
        public static TacticHint Find(PixelLevel level, IReadOnlyList<PixelCell> cells)
        {
            TacticHint best = null;
            var bestKey = (difficulty: int.MaxValue, moves: 0);

            for (var line = 0; line < level.Size * 2; line++)
            {
                var row = line < level.Size;
                var index = row ? line : line - level.Size;
                var indices = row ? level.RowCells(index) : level.ColCells(index);
                var clues = row ? level.RowClues[index] : level.ColClues[index];
                var known = indices.Select(i => cells[i]).ToArray();
                if (PixelLine.Analyze(clues, known, out var fill, out var empty) == 0) continue;

                var moves = new List<(int, int)>();
                for (var k = 0; k < indices.Length; k++)
                {
                    if (known[k] != PixelCell.Empty) continue;
                    if (fill[k]) moves.Add((indices[k], (int)PixelCell.Fill));
                    else if (empty[k]) moves.Add((indices[k], (int)PixelCell.Cross));
                }
                if (moves.Count == 0) continue;

                var usesKnown = known.Any(c => c != PixelCell.Empty);
                var difficulty = usesKnown ? 2 : 1;
                if (difficulty > bestKey.difficulty || (difficulty == bestKey.difficulty && moves.Count <= bestKey.moves)) continue;

                bestKey = (difficulty, moves.Count);
                var name = (row ? Loc.T("Hàng ") : Loc.T("Cột ")) + (index + 1);
                var clueText = clues.Length == 0 ? "0" : string.Join(" ", clues);
                var fills = moves.Count(m => m.Item2 == (int)PixelCell.Fill);
                var crosses = moves.Count - fills;
                var result = fills > 0 && crosses > 0
                    ? Loc.F("{0} ô luôn được tô và {1} ô luôn trống", fills, crosses)
                    : fills > 0 ? Loc.F("{0} ô luôn được tô", fills) : Loc.F("{0} ô luôn trống", crosses);
                best = new TacticHint(usesKnown ? Loc.T("Xếp khối theo ô đã biết") : Loc.T("Chồng khối"),
                    Loc.F("{0} có gợi ý {1}. Thử mọi cách xếp các khối khớp gợi ý", name, clueText) +
                    (usesKnown ? Loc.T(" và các ô đã biết") : "") + $": {result}. " +
                    Loc.T("Các ô tô đậm được điền theo đó (ô trống thì đánh X)."),
                    indices, moves, difficulty);
            }
            return best;
        }
    }
}
