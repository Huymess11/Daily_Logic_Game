using DailyLogic.Core;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Duo
{
    /// <summary>
    /// Các bước suy luận cho Duo, xếp từ dễ tới khó. Chỉ dựa vào luật và các ô đã điền, không nhìn lời giải.
    /// </summary>
    public static class DuoTactics
    {
        private sealed class Line
        {
            public string Name;
            public int[] Cells;
        }

        public static TacticHint Find(int n, IReadOnlyList<DuoMark> s)
        {
            var lines = BuildLines(n);
            return FindBasic(n, s, lines) ?? FindDuplicate(n, s, lines) ?? FindByContradiction(n, s, lines);
        }

        /// <summary>Ba kỹ thuật cơ bản: cặp, kẹp giữa, đủ một nửa.</summary>
        private static TacticHint FindBasic(int n, IReadOnlyList<DuoMark> s, List<Line> lines)
        {
            // Cặp giống nhau → hai đầu là loại kia
            foreach (var line in lines)
            for (var i = 0; i + 1 < n; i++)
            {
                var m = s[line.Cells[i]];
                if (m == DuoMark.Empty || s[line.Cells[i + 1]] != m) continue;
                var ends = new List<int>();
                if (i > 0 && s[line.Cells[i - 1]] == DuoMark.Empty) ends.Add(line.Cells[i - 1]);
                if (i + 2 < n && s[line.Cells[i + 2]] == DuoMark.Empty) ends.Add(line.Cells[i + 2]);
                if (ends.Count == 0) continue;
                return new TacticHint(Loc.T("Cặp giống nhau"),
                    Loc.F("Hai {0} đứng cạnh nhau trong {1}. Thêm một {2} nữa sẽ thành 3 ô liền nhau, ", Name(m), line.Name, Name(m)) +
                    Loc.F("nên ô ở đầu cặp là {0}.", Name(Other(m))),
                    new[] { line.Cells[i], line.Cells[i + 1] }, Moves(ends, Other(m)), difficulty: 1);
            }

            // Kẹp giữa hai ô giống nhau → ô giữa là loại kia
            foreach (var line in lines)
            for (var i = 0; i + 2 < n; i++)
            {
                var m = s[line.Cells[i]];
                var mid = line.Cells[i + 1];
                if (m == DuoMark.Empty || s[line.Cells[i + 2]] != m || s[mid] != DuoMark.Empty) continue;
                return new TacticHint(Loc.T("Kẹp giữa"),
                    Loc.F("Ô nằm giữa hai {0} trong {1} phải là {2}, nếu không sẽ thành 3 {3} liền nhau.", Name(m), line.Name, Name(Other(m)), Name(m)),
                    new[] { line.Cells[i], line.Cells[i + 2] }, Moves(new[] { mid }, Other(m)), difficulty: 1);
            }

            // Một hàng/cột đã đủ một nửa là một loại → các ô trống còn lại là loại kia
            foreach (var line in lines)
            foreach (var m in new[] { DuoMark.Dot, DuoMark.Ring })
            {
                if (line.Cells.Count(c => s[c] == m) != n / 2) continue;
                var empty = line.Cells.Where(c => s[c] == DuoMark.Empty).ToArray();
                if (empty.Length == 0) continue;
                return new TacticHint(Loc.T("Đã đủ một nửa"),
                    Capitalize(Loc.F("{0} đã có đủ {1} {2}, nên mọi ô còn trống là {3}.", line.Name, n / 2, Name(m), Name(Other(m)))),
                    line.Cells, Moves(empty, Other(m)), difficulty: 1);
            }
            return null;
        }

        /// <summary>
        /// Hàng còn 2 ô trống, phần đã điền giống hệt một hàng đã đầy: nếu điền giống hàng kia thì hai hàng trùng nhau,
        /// nên phải điền ngược lại.
        /// </summary>
        private static TacticHint FindDuplicate(int n, IReadOnlyList<DuoMark> s, List<Line> lines)
        {
            foreach (var line in lines)
            {
                var empty = line.Cells.Where(c => s[c] == DuoMark.Empty).ToArray();
                if (empty.Length != 2) continue;
                foreach (var other in lines)
                {
                    if (other == line || other.Cells.Length != n || IsRow(other, n) != IsRow(line, n)) continue;
                    if (other.Cells.Any(c => s[c] == DuoMark.Empty)) continue;
                    var matches = true;
                    for (var k = 0; k < n && matches; k++)
                        if (s[line.Cells[k]] != DuoMark.Empty) matches = s[line.Cells[k]] == s[other.Cells[k]];
                    if (!matches) continue;

                    var moves = new List<(int, int)>();
                    for (var k = 0; k < n; k++)
                        if (s[line.Cells[k]] == DuoMark.Empty)
                            moves.Add((line.Cells[k], (int)Other(s[other.Cells[k]])));
                    return new TacticHint(Loc.T("Không được trùng"),
                        Loc.F("Phần đã điền của {0} giống hệt {1}. Nếu hai ô trống điền giống {2}, ", line.Name, other.Name, other.Name) +
                        Loc.T("hai đường sẽ trùng nhau, nên phải điền ngược lại."),
                        line.Cells.Concat(other.Cells).ToArray(), moves, difficulty: 2);
                }
            }
            return null;
        }

        /// <summary>
        /// Thử một giá trị cho một ô, áp dụng liên tiếp các kỹ thuật cơ bản; nếu dẫn tới phạm luật thì ô đó là loại kia.
        /// </summary>
        private static TacticHint FindByContradiction(int n, IReadOnlyList<DuoMark> s, List<Line> lines)
        {
            for (var cell = 0; cell < s.Count; cell++)
            {
                if (s[cell] != DuoMark.Empty) continue;
                foreach (var guess in new[] { DuoMark.Dot, DuoMark.Ring })
                {
                    var grid = s.ToArray();
                    grid[cell] = guess;
                    if (!LeadsToContradiction(n, grid, lines)) continue;
                    return new TacticHint(Loc.T("Thử và loại trừ"),
                        Loc.F("Thử đặt {0} vào ô tô đậm rồi suy tiếp bằng các kỹ thuật cơ bản (cặp, kẹp giữa, đủ một nửa) ", Name(guess)) +
                        Loc.F("thì sẽ phạm luật. Vậy ô đó là {0}.", Name(Other(guess))),
                        new[] { cell }, Moves(new[] { cell }, Other(guess)), difficulty: 3);
                }
            }
            return null;
        }

        private static bool LeadsToContradiction(int n, DuoMark[] grid, List<Line> lines)
        {
            for (var step = 0; step < grid.Length; step++)
            {
                if (DuoRules.FindConflicts(n, grid).Any(b => b)) return true;
                var next = FindBasic(n, grid, lines);
                if (next == null) return false;
                foreach (var (index, value) in next.Moves) grid[index] = (DuoMark)value;
            }
            return DuoRules.FindConflicts(n, grid).Any(b => b);
        }

        private static List<Line> BuildLines(int n)
        {
            var lines = new List<Line>();
            for (var r = 0; r < n; r++)
                lines.Add(new Line { Name = Loc.F("hàng {0}", r + 1), Cells = Enumerable.Range(0, n).Select(c => r * n + c).ToArray() });
            for (var c = 0; c < n; c++)
                lines.Add(new Line { Name = Loc.F("cột {0}", c + 1), Cells = Enumerable.Range(0, n).Select(r => r * n + c).ToArray() });
            return lines;
        }

        private static bool IsRow(Line line, int n) => line.Cells[1] - line.Cells[0] == 1;
        private static DuoMark Other(DuoMark m) => m == DuoMark.Dot ? DuoMark.Ring : DuoMark.Dot;
        private static string Name(DuoMark m) => m == DuoMark.Dot ? Loc.T("Chấm") : Loc.T("Vòng");
        private static string Capitalize(string s) => char.ToUpper(s[0]) + s.Substring(1);
        private static (int, int)[] Moves(IEnumerable<int> cells, DuoMark value) => cells.Select(c => (c, (int)value)).ToArray();
    }
}
