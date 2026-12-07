using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Sudoku
{
    /// <summary>Giá trị ô: 0 = trống, 1..9 = số (enum chỉ đặt tên giá trị 0).</summary>
    public enum SudokuCell
    {
        Empty = 0,
    }

    /// <summary>Bàn Sudoku: chọn ô rồi chạm số để điền; ô cho sẵn không sửa được.</summary>
    public sealed class SudokuBoardModel : PuzzleBoard<SudokuCell>
    {
        public SudokuLevel Level { get; }

        public SudokuBoardModel(SudokuLevel level) : base(81)
        {
            Level = level;
            for (var i = 0; i < 81; i++)
                if (level.Givens[i] != 0) SetInitial(i, (SudokuCell)level.Givens[i]);
        }

        public int DigitAt(int index) => (int)Cells[index];

        /// <summary>Mục tiêu nhỏ: hàng / cột / khối 3×3 đã điền đủ 1-9 không trùng (chỉ theo luật, không lộ đáp án).</summary>
        public override int CompletedGoals
        {
            get
            {
                var count = 0;
                for (var u = 0; u < 9; u++)
                {
                    if (UnitComplete(Enumerable.Range(0, 9).Select(k => u * 9 + k))) count++;
                    if (UnitComplete(Enumerable.Range(0, 9).Select(k => k * 9 + u))) count++;
                    if (UnitComplete(Enumerable.Range(0, 9).Select(k => (u / 3 * 3 + k / 3) * 9 + u % 3 * 3 + k % 3))) count++;
                }
                return count;
            }
        }

        private bool UnitComplete(IEnumerable<int> cells)
        {
            var seen = 0;
            foreach (var i in cells)
            {
                var d = DigitAt(i);
                if (d == 0 || (seen & (1 << d)) != 0) return false;
                seen |= 1 << d;
            }
            return true;
        }

        public override bool IsEditable(int index) => Level.Givens[index] == 0;

        /// <summary>Điền số vào ô (0 = xóa). Điền lại đúng số đang có thì xóa.</summary>
        public void Place(int index, int digit)
        {
            if (IsSolved || Frozen || !IsEditable(index)) return;
            if (digit != 0 && DigitAt(index) == digit) digit = 0;
            BeginAction();
            Set(index, (SudokuCell)digit);
            EndAction();
        }

        /// <summary>Lỗi chắc chắn: một số xuất hiện hai lần trong cùng hàng, cột hoặc khối.</summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[81];
            foreach (var unit in SudokuRules.Units)
            for (var a = 0; a < unit.Length; a++)
            for (var b = a + 1; b < unit.Length; b++)
            {
                var d = DigitAt(unit[a]);
                if (d == 0 || d != DigitAt(unit[b])) continue;
                bad[unit[a]] = bad[unit[b]] = true;
            }
            return bad;
        }

        protected override bool CheckSolved()
        {
            for (var i = 0; i < 81; i++)
                if (DigitAt(i) != Level.Solution[i]) return false;
            return true;
        }

        protected override bool IsWrong(int index) => DigitAt(index) != 0 && DigitAt(index) != Level.Solution[index];

        protected override bool TryGetHintMove(out int index, out SudokuCell value)
        {
            for (index = 0; index < 81; index++)
            {
                if (DigitAt(index) != 0) continue;
                value = (SudokuCell)Level.Solution[index];
                return true;
            }
            value = SudokuCell.Empty;
            return false;
        }

        protected override TacticHint FindGameTactic() => SudokuTactics.Find(Enumerable.Range(0, 81).Select(DigitAt).ToArray());

        protected override string DescribeState(SudokuCell state) =>
            state == SudokuCell.Empty ? Loc.T("trống") : Loc.F("số {0}", (int)state);
    }

    /// <summary>
    /// Gợi ý chiến thuật Sudoku, mỗi lần một ô: 1 ô chỉ còn một số, 2 chỉ một chỗ cho số trong hàng/cột/khối,
    /// 3 loại trừ theo cặp và theo khối rồi mới thấy ô, 4 thử và loại trừ.
    /// </summary>
    public static class SudokuTactics
    {
        public static TacticHint Find(int[] grid)
        {
            var cand = Enumerable.Range(0, 81).Select(i => SudokuRules.Candidates(grid, i)).ToArray();
            for (var i = 0; i < 81; i++)
                if (grid[i] == 0 && cand[i] == 0) return null;

            var single = FindSingle(grid, cand);
            if (single != null)
            {
                var (cell, digit, unit) = single.Value;
                return unit < 0
                    ? new TacticHint(Loc.T("Ô chỉ còn một số"),
                        Loc.F("Hàng, cột và khối 3×3 của ô tô đậm đã có mọi số trừ {0}, nên ô đó là {0}.", digit),
                        SudokuRules.Peers[cell], new[] { (cell, digit) }, 1)
                    : new TacticHint(Loc.T("Chỉ một chỗ cho số"),
                        Loc.F("Trong {0} được tô nhạt, số {1} chỉ còn đặt được ở ô tô đậm.", UnitName(unit), digit),
                        SudokuRules.Units[unit], new[] { (cell, digit) }, 2);
            }

            // Loại trừ theo khối (số trong khối chỉ nằm trên một hàng/cột) và theo cặp (hai ô cùng chỉ còn hai số).
            var reduced = (int[])cand.Clone();
            while (Eliminate(grid, reduced))
            {
                var found = FindSingle(grid, reduced);
                if (found == null) continue;
                var (cell, digit, _) = found.Value;
                return new TacticHint(Loc.T("Loại trừ theo cặp và khối"),
                    Loc.T("Khi một số trong khối chỉ còn nằm trên một hàng (hoặc cột), hàng đó ngoài khối không thể có số ấy; ") +
                    Loc.F("khi hai ô cùng nhóm chỉ còn đúng hai số giống nhau, các ô khác trong nhóm không có hai số đó. Loại trừ như vậy thì ô tô đậm chỉ còn số {0}.", digit),
                    SudokuRules.Peers[cell], new[] { (cell, digit) }, 3);
            }

            // Thử và loại trừ: ô còn hai số, thử một số dẫn tới mâu thuẫn thì là số kia.
            for (var i = 0; i < 81; i++)
            {
                if (grid[i] != 0 || SudokuRules.BitCount(cand[i]) != 2) continue;
                var digits = Enumerable.Range(1, 9).Where(d => (cand[i] & (1 << d)) != 0).ToArray();
                for (var k = 0; k < 2; k++)
                {
                    var trial = (int[])grid.Clone();
                    trial[i] = digits[k];
                    if (!Contradicts(trial)) continue;
                    var other = digits[1 - k];
                    return new TacticHint(Loc.T("Thử và loại trừ"),
                        Loc.F("Ô tô đậm chỉ có thể là {0} hoặc {1}. Thử {0} thì điền tiếp các ô chắc chắn sẽ gặp mâu thuẫn, nên ô đó là {1}.", digits[k], other),
                        SudokuRules.Peers[i], new[] { (i, other) }, 4);
                }
            }
            return null;
        }

        private static string UnitName(int unit) => unit < 9
            ? Loc.F("hàng {0}", unit + 1)
            : unit < 18 ? Loc.F("cột {0}", unit - 8) : Loc.F("khối {0}", unit - 17);

        /// <summary>Ô chỉ còn một số (unit = -1) hoặc số chỉ còn một chỗ trong một nhóm.</summary>
        private static (int cell, int digit, int unit)? FindSingle(int[] grid, int[] cand)
        {
            for (var i = 0; i < 81; i++)
                if (grid[i] == 0 && SudokuRules.BitCount(cand[i]) == 1)
                    return (i, SudokuRules.OnlyDigit(cand[i]), -1);
            for (var u = 0; u < SudokuRules.Units.Length; u++)
            for (var d = 1; d <= 9; d++)
            {
                var place = -1;
                var count = 0;
                foreach (var cell in SudokuRules.Units[u])
                {
                    if (grid[cell] == d) count = 99;
                    else if (grid[cell] == 0 && (cand[cell] & (1 << d)) != 0)
                    {
                        place = cell;
                        count++;
                    }
                }
                if (count == 1) return (place, d, u);
            }
            return null;
        }

        private static bool Eliminate(int[] grid, int[] cand)
        {
            var changed = false;
            // Theo khối: số d trong khối chỉ nằm trên một hàng/cột → bỏ d ở phần còn lại của hàng/cột đó.
            for (var b = 18; b < 27; b++)
            for (var d = 1; d <= 9; d++)
            {
                var cells = SudokuRules.Units[b].Where(c => grid[c] == 0 && (cand[c] & (1 << d)) != 0).ToList();
                if (cells.Count < 2) continue;
                foreach (var line in new Func<int, int>[] { SudokuRules.Row, SudokuRules.Col })
                {
                    if (cells.Select(line).Distinct().Count() != 1) continue;
                    var index = line(cells[0]);
                    for (var other = 0; other < 81; other++)
                        if (line(other) == index && SudokuRules.Box(other) != b - 18 && (cand[other] & (1 << d)) != 0 && grid[other] == 0)
                        {
                            cand[other] &= ~(1 << d);
                            changed = true;
                        }
                }
            }
            // Theo cặp: hai ô cùng nhóm cùng chỉ còn đúng hai số → bỏ hai số đó ở các ô khác trong nhóm.
            foreach (var unit in SudokuRules.Units)
            for (var a = 0; a < 9; a++)
            for (var b = a + 1; b < 9; b++)
            {
                int ca = unit[a], cb = unit[b];
                if (grid[ca] != 0 || grid[cb] != 0 || cand[ca] != cand[cb] || SudokuRules.BitCount(cand[ca]) != 2) continue;
                foreach (var other in unit)
                {
                    if (other == ca || other == cb || grid[other] != 0 || (cand[other] & cand[ca]) == 0) continue;
                    cand[other] &= ~cand[ca];
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>Điền liên tiếp các ô chắc chắn (một số / một chỗ); gặp ô không còn số nào thì là mâu thuẫn.</summary>
        private static bool Contradicts(int[] grid)
        {
            for (var guard = 0; guard < 81; guard++)
            {
                var cand = Enumerable.Range(0, 81).Select(i => SudokuRules.Candidates(grid, i)).ToArray();
                for (var i = 0; i < 81; i++)
                    if (grid[i] == 0 && cand[i] == 0) return true;
                foreach (var unit in SudokuRules.Units)
                for (var d = 1; d <= 9; d++)
                    if (unit.All(c => grid[c] != d && (grid[c] != 0 || (cand[c] & (1 << d)) == 0))) return true;
                var single = FindSingle(grid, cand);
                if (single == null) return false;
                grid[single.Value.cell] = single.Value.digit;
            }
            return false;
        }
    }
}
