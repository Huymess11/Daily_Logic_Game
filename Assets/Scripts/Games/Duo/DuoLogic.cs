using DailyLogic.Core;
using System;
using System.Collections.Generic;

namespace DailyLogic.Games.Duo
{
    public enum DuoMark
    {
        Empty,
        Dot,
        Ring,
    }

    /// <summary>
    /// Một đề Duo (kiểu Takuzu/Binairo) trên lưới chẵn Size × Size.
    /// Luật: mỗi hàng/cột có số Chấm bằng số Vòng; không có 3 ô giống nhau liền nhau theo hàng/cột;
    /// không có hai hàng (hoặc hai cột) giống hệt nhau.
    /// </summary>
    [Serializable]
    public sealed class DuoLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Lời giải: 0 = Chấm, 1 = Vòng, theo hàng.</summary>
        public int[] Solution;

        /// <summary>Ô cho sẵn trong đề.</summary>
        public bool[] Givens;
    }

    public static class DuoRules
    {
        /// <summary>Đánh dấu các ô đang phạm luật để tô đỏ.</summary>
        public static bool[] FindConflicts(int n, IReadOnlyList<DuoMark> s)
        {
            var bad = new bool[n * n];
            for (var line = 0; line < n; line++)
            {
                CheckLine(n, s, bad, i => line * n + i);   // hàng
                CheckLine(n, s, bad, i => i * n + line);   // cột
            }
            MarkDuplicateLines(n, s, bad, (line, i) => line * n + i);
            MarkDuplicateLines(n, s, bad, (line, i) => i * n + line);
            return bad;
        }

        public static bool IsSolved(int n, IReadOnlyList<DuoMark> s)
        {
            foreach (var m in s)
                if (m == DuoMark.Empty) return false;
            foreach (var b in FindConflicts(n, s))
                if (b) return false;
            return true;
        }

        private static void CheckLine(int n, IReadOnlyList<DuoMark> s, bool[] bad, Func<int, int> at)
        {
            // Ba ô liền nhau giống nhau
            for (var i = 0; i + 2 < n; i++)
            {
                var m = s[at(i)];
                if (m != DuoMark.Empty && s[at(i + 1)] == m && s[at(i + 2)] == m)
                    bad[at(i)] = bad[at(i + 1)] = bad[at(i + 2)] = true;
            }

            // Quá nửa số ô là cùng một loại
            int dots = 0, rings = 0;
            for (var i = 0; i < n; i++)
            {
                if (s[at(i)] == DuoMark.Dot) dots++;
                else if (s[at(i)] == DuoMark.Ring) rings++;
            }
            for (var i = 0; i < n; i++)
            {
                var m = s[at(i)];
                if ((m == DuoMark.Dot && dots > n / 2) || (m == DuoMark.Ring && rings > n / 2))
                    bad[at(i)] = true;
            }
        }

        private static void MarkDuplicateLines(int n, IReadOnlyList<DuoMark> s, bool[] bad, Func<int, int, int> at)
        {
            for (var a = 0; a < n; a++)
            for (var b = a + 1; b < n; b++)
            {
                var same = true;
                for (var i = 0; i < n && same; i++)
                {
                    var m = s[at(a, i)];
                    same = m != DuoMark.Empty && m == s[at(b, i)];
                }
                if (!same) continue;
                for (var i = 0; i < n; i++) bad[at(a, i)] = bad[at(b, i)] = true;
            }
        }
    }

    /// <summary>
    /// Giải bằng quay lui từng ô theo thứ tự hàng, cắt nhánh sớm bằng 3 luật.
    /// Lưới: -1 = trống, 0 = Chấm, 1 = Vòng.
    /// </summary>
    public static class DuoSolver
    {
        public static List<int[]> FindSolutions(int n, int[] puzzle, int limit = 2, SeededRandom rng = null)
        {
            var grid = (int[])puzzle.Clone();
            var rowCount = new int[n, 2];
            var colCount = new int[n, 2];
            var results = new List<int[]>();

            for (var i = 0; i < grid.Length; i++)
            {
                if (grid[i] < 0) continue;
                rowCount[i / n, grid[i]]++;
                colCount[i % n, grid[i]]++;
            }

            Search(0);
            return results;

            void Search(int index)
            {
                if (results.Count >= limit) return;
                if (index == grid.Length)
                {
                    results.Add((int[])grid.Clone());
                    return;
                }
                if (puzzle[index] >= 0)
                {
                    if (Valid(index)) Search(index + 1);
                    return;
                }

                var first = rng != null && rng.Next(2) == 1 ? 1 : 0;
                for (var k = 0; k < 2; k++)
                {
                    var v = first ^ k;
                    int r = index / n, c = index % n;
                    if (rowCount[r, v] >= n / 2 || colCount[c, v] >= n / 2) continue;
                    grid[index] = v;
                    rowCount[r, v]++;
                    colCount[c, v]++;
                    if (Valid(index)) Search(index + 1);
                    rowCount[r, v]--;
                    colCount[c, v]--;
                    grid[index] = -1;
                }
            }

            // Kiểm tra các luật liên quan tới ô vừa điền. Ô phía sau có thể là ô cho sẵn nên xét cả hai phía.
            bool Valid(int index)
            {
                int r = index / n, c = index % n, v = grid[index];
                for (var start = -2; start <= 0; start++)
                {
                    if (Triple(r, c + start, 0, 1, v)) return false;
                    if (Triple(r + start, c, 1, 0, v)) return false;
                }
                if (c == n - 1 && DuplicateRow(r)) return false;
                if (r == n - 1 && DuplicateColumn(c)) return false;
                return true;
            }

            bool Triple(int r, int c, int dr, int dc, int v)
            {
                for (var k = 0; k < 3; k++)
                {
                    int rr = r + dr * k, cc = c + dc * k;
                    if (rr < 0 || cc < 0 || rr >= n || cc >= n || grid[rr * n + cc] != v) return false;
                }
                return true;
            }

            bool DuplicateRow(int r)
            {
                for (var other = 0; other < r; other++)
                {
                    var same = true;
                    for (var c = 0; c < n && same; c++) same = grid[other * n + c] == grid[r * n + c];
                    if (same) return true;
                }
                return false;
            }

            bool DuplicateColumn(int c)
            {
                for (var other = 0; other < c; other++)
                {
                    var same = true;
                    for (var r = 0; r < n && same; r++) same = grid[r * n + other] == grid[r * n + c];
                    if (same) return true;
                }
                return false;
            }
        }
    }

    /// <summary>
    /// Sinh đề: tạo một lưới đầy đủ hợp lệ ngẫu nhiên, rồi lần lượt xóa từng ô
    /// miễn là đề vẫn còn đúng một lời giải. Kết quả là đề "tối thiểu": bỏ thêm ô nào cũng mất tính duy nhất.
    /// </summary>
    public static class DuoGenerator
    {
        public static DuoLevel Generate(int size, int seed)
        {
            if (size < 4 || size % 2 != 0) throw new ArgumentOutOfRangeException(nameof(size), "Kích thước phải chẵn và ≥ 4.");
            var rng = new SeededRandom(seed);

            var empty = new int[size * size];
            for (var i = 0; i < empty.Length; i++) empty[i] = -1;
            var solution = DuoSolver.FindSolutions(size, empty, 1, rng)[0];

            var puzzle = (int[])solution.Clone();
            foreach (var cell in rng.Shuffled(puzzle.Length))
            {
                var kept = puzzle[cell];
                puzzle[cell] = -1;
                if (DuoSolver.FindSolutions(size, puzzle, 2).Count != 1) puzzle[cell] = kept;
            }

            var givens = new bool[puzzle.Length];
            for (var i = 0; i < puzzle.Length; i++) givens[i] = puzzle[i] >= 0;
            return new DuoLevel { Size = size, Seed = seed, Solution = solution, Givens = givens };
        }
    }

    /// <summary>Bàn Duo: ô cho sẵn bị khóa; chạm để đổi Trống → Chấm → Vòng → Trống.</summary>
    public sealed class DuoBoardModel : PuzzleBoard<DuoMark>
    {
        private readonly BoardOption[] _options;
        private bool _showErrors = true;

        public DuoLevel Level { get; }
        public int Size => Level.Size;

        /// <summary>Mục tiêu nhỏ: hàng / cột đã điền kín, đủ nửa Chấm nửa Vòng và không có ba ô liền giống nhau.</summary>
        public override int CompletedGoals
        {
            get
            {
                var count = 0;
                for (var line = 0; line < Size; line++)
                {
                    if (LineValid(line, true)) count++;
                    if (LineValid(line, false)) count++;
                }
                return count;
            }
        }

        private bool LineValid(int line, bool row)
        {
            int dots = 0, run = 0;
            var previous = DuoMark.Empty;
            for (var k = 0; k < Size; k++)
            {
                var mark = Cells[row ? line * Size + k : k * Size + line];
                if (mark == DuoMark.Empty) return false;
                if (mark == DuoMark.Dot) dots++;
                run = mark == previous ? run + 1 : 1;
                if (run >= 3) return false;
                previous = mark;
            }
            return dots * 2 == Size;
        }

        /// <summary>Tắt để chơi khó hơn: lỗi chỉ hiện khi đã điền kín bàn.</summary>
        public bool ShowErrors
        {
            get => _showErrors;
            set
            {
                _showErrors = value;
                Refresh();
            }
        }

        public override IReadOnlyList<BoardOption> Options => _options;

        public DuoBoardModel(DuoLevel level) : base(level.Size * level.Size)
        {
            Level = level;
            for (var i = 0; i < Cells.Length; i++)
                if (level.Givens[i])
                    SetInitial(i, level.Solution[i] == 0 ? DuoMark.Dot : DuoMark.Ring);
            _options = new[] { new BoardOption(Loc.T("Hiện lỗi ngay khi điền"), () => ShowErrors, v => ShowErrors = v) };
        }

        public override bool IsEditable(int index) => !Level.Givens[index];

        public static DuoMark Next(DuoMark mark) => mark switch
        {
            DuoMark.Empty => DuoMark.Dot,
            DuoMark.Dot => DuoMark.Ring,
            _ => DuoMark.Empty,
        };

        public void Tap(int index)
        {
            if (IsSolved || !IsEditable(index)) return;
            BeginAction();
            Set(index, Next(Cells[index]));
            EndAction();
        }

        /// <summary>Kéo: đổi ô không phải đề cho sẵn đang ở trạng thái <paramref name="from"/> thành <paramref name="to"/>. Gọi giữa BeginAction/EndAction.</summary>
        public void Paint(int index, DuoMark from, DuoMark to)
        {
            if (IsEditable(index) && Cells[index] == from) Set(index, to);
        }

        protected override bool[] FindConflicts()
        {
            var full = Array.IndexOf(Cells, DuoMark.Empty) < 0;
            return ShowErrors || full || StrictMistakes ? DuoRules.FindConflicts(Size, Cells) : new bool[Cells.Length];
        }

        protected override bool CheckSolved() => DuoRules.IsSolved(Size, Cells);

        protected override TacticHint FindGameTactic() => DuoTactics.Find(Size, Cells);

        protected override string DescribeState(DuoMark state) => state switch
        {
            DuoMark.Dot => Loc.T("Chấm"),
            DuoMark.Ring => Loc.T("Vòng"),
            _ => Loc.T("trống"),
        };

        private DuoMark SolutionAt(int index) => Level.Solution[index] == 0 ? DuoMark.Dot : DuoMark.Ring;

        protected override bool IsWrong(int index) => Cells[index] != DuoMark.Empty && Cells[index] != SolutionAt(index);

        /// <summary>Gợi ý ô trống nằm trên hàng + cột đã điền nhiều nhất (dễ suy ra nhất).</summary>
        protected override bool TryGetHintMove(out int index, out DuoMark value)
        {
            index = -1;
            var best = -1;
            for (var i = 0; i < Cells.Length; i++)
            {
                if (Cells[i] != DuoMark.Empty) continue;
                int row = i / Size, col = i % Size, filled = 0;
                for (var k = 0; k < Size; k++)
                {
                    if (Cells[row * Size + k] != DuoMark.Empty) filled++;
                    if (Cells[k * Size + col] != DuoMark.Empty) filled++;
                }
                if (filled <= best) continue;
                best = filled;
                index = i;
            }
            value = index >= 0 ? SolutionAt(index) : DuoMark.Empty;
            return index >= 0;
        }
    }
}
