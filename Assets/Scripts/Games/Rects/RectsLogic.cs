using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Rects
{
    /// <summary>
    /// Đề Rects (thể loại Shikaku): lưới vuông có các số; chia lưới thành các hình chữ nhật,
    /// mỗi hình chứa đúng một số và diện tích bằng số đó.
    /// </summary>
    [Serializable]
    public sealed class RectsLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Ô chứa số thứ k (sắp theo thứ tự ô).</summary>
        public int[] ClueCells;

        /// <summary>Giá trị số thứ k (= diện tích hình chữ nhật của nó).</summary>
        public int[] ClueValues;

        /// <summary>Lời giải: mỗi ô thuộc số thứ (giá trị - 1).</summary>
        public int[] Solution;

        [NonSerialized] private int[] _clueAt;

        /// <summary>Số thứ mấy nằm ở ô này (-1 nếu ô không có số).</summary>
        public int ClueAt(int cell)
        {
            if (_clueAt == null)
            {
                _clueAt = Enumerable.Repeat(-1, Size * Size).ToArray();
                for (var k = 0; k < ClueCells.Length; k++) _clueAt[ClueCells[k]] = k;
            }
            return _clueAt[cell];
        }
    }

    /// <summary>Hình chữ nhật trên lưới: hàng/cột góc trên trái, chiều cao, chiều rộng.</summary>
    public readonly struct GridRect : IEquatable<GridRect>
    {
        public readonly int Row, Col, Height, Width;

        public GridRect(int row, int col, int height, int width)
        {
            Row = row;
            Col = col;
            Height = height;
            Width = width;
        }

        public int Area => Height * Width;

        public static GridRect Between(int a, int b, int size)
        {
            int r1 = a / size, c1 = a % size, r2 = b / size, c2 = b % size;
            return new GridRect(Math.Min(r1, r2), Math.Min(c1, c2), Math.Abs(r1 - r2) + 1, Math.Abs(c1 - c2) + 1);
        }

        public bool Contains(int cell, int size)
        {
            int r = cell / size, c = cell % size;
            return r >= Row && r < Row + Height && c >= Col && c < Col + Width;
        }

        public IEnumerable<int> Cells(int size)
        {
            for (var r = Row; r < Row + Height; r++)
            for (var c = Col; c < Col + Width; c++)
                yield return r * size + c;
        }

        public bool Equals(GridRect other) => Row == other.Row && Col == other.Col && Height == other.Height && Width == other.Width;
        public override bool Equals(object obj) => obj is GridRect other && Equals(other);
        public override int GetHashCode() => ((Row * 31 + Col) * 31 + Height) * 31 + Width;
    }

    public static class RectsRules
    {
        /// <summary>Mọi hình chữ nhật diện tích <paramref name="area"/> chứa ô <paramref name="clueCell"/>, nằm trong lưới.</summary>
        public static IEnumerable<GridRect> RectsThrough(int size, int clueCell, int area)
        {
            int cr = clueCell / size, cc = clueCell % size;
            for (var h = 1; h <= Math.Min(area, size); h++)
            {
                if (area % h != 0) continue;
                var w = area / h;
                if (w > size) continue;
                for (var r = Math.Max(0, cr - h + 1); r <= Math.Min(cr, size - h); r++)
                for (var c = Math.Max(0, cc - w + 1); c <= Math.Min(cc, size - w); c++)
                    yield return new GridRect(r, c, h, w);
            }
        }

        /// <summary>
        /// Các cách đặt hợp lệ cho số k: chứa đúng một số (chính nó), không đè ô của hình khác,
        /// và chứa mọi ô đã được gán cho k (<paramref name="owner"/>[ô] = số thứ mấy + 1, 0 = chưa gán).
        /// </summary>
        public static List<GridRect> Candidates(RectsLevel level, int k, IReadOnlyList<int> owner)
        {
            var size = level.Size;
            var result = new List<GridRect>();
            var mine = new List<int>();
            for (var i = 0; i < owner.Count; i++)
                if (owner[i] == k + 1) mine.Add(i);

            foreach (var rect in RectsThrough(size, level.ClueCells[k], level.ClueValues[k]))
            {
                var ok = true;
                foreach (var cell in rect.Cells(size))
                {
                    if ((owner[cell] != 0 && owner[cell] != k + 1) || (cell != level.ClueCells[k] && level.ClueAt(cell) >= 0))
                    {
                        ok = false;
                        break;
                    }
                }
                if (!ok) continue;
                foreach (var cell in mine)
                    if (!rect.Contains(cell, size))
                    {
                        ok = false;
                        break;
                    }
                if (ok) result.Add(rect);
            }
            return result;
        }
    }

    /// <summary>Bộ giải tìm kiếm quay lui: mỗi bước đặt số có ít cách đặt nhất, cắt nhánh khi có ô không thể phủ.</summary>
    public static class RectsSolver
    {
        public static List<int[]> FindSolutions(RectsLevel level, int limit)
        {
            var size = level.Size;
            var clues = level.ClueCells.Length;
            var all = new List<GridRect>[clues];
            var empty = new int[size * size];
            for (var k = 0; k < clues; k++) all[k] = RectsRules.Candidates(level, k, empty);

            var owner = new int[size * size];
            var placed = new bool[clues];
            var solutions = new List<int[]>();
            Search();
            return solutions;

            void Search()
            {
                if (solutions.Count >= limit) return;

                var best = -1;
                List<GridRect> bestOptions = null;
                var coverable = new bool[owner.Length];
                for (var k = 0; k < clues; k++)
                {
                    if (placed[k]) continue;
                    var options = new List<GridRect>();
                    foreach (var rect in all[k])
                        if (Free(rect))
                        {
                            options.Add(rect);
                            foreach (var cell in rect.Cells(size)) coverable[cell] = true;
                        }
                    if (options.Count == 0) return;
                    if (bestOptions == null || options.Count < bestOptions.Count)
                    {
                        best = k;
                        bestOptions = options;
                    }
                }

                if (best < 0)
                {
                    if (owner.All(o => o != 0)) solutions.Add((int[])owner.Clone());
                    return;
                }

                for (var i = 0; i < owner.Length; i++)
                    if (owner[i] == 0 && !coverable[i]) return;

                placed[best] = true;
                foreach (var rect in bestOptions)
                {
                    foreach (var cell in rect.Cells(size)) owner[cell] = best + 1;
                    Search();
                    foreach (var cell in rect.Cells(size)) owner[cell] = 0;
                    if (solutions.Count >= limit) break;
                }
                placed[best] = false;
            }

            bool Free(GridRect rect)
            {
                foreach (var cell in rect.Cells(size))
                    if (owner[cell] != 0) return false;
                return true;
            }
        }
    }

    /// <summary>
    /// Sinh đề: chia lưới ngẫu nhiên thành các hình chữ nhật, đặt số ở một ô ngẫu nhiên trong mỗi hình.
    /// Nếu đề có nhiều lời giải thì dời số ở những hình khác nhau giữa hai lời giải cho tới khi chỉ còn một.
    /// </summary>
    public static class RectsGenerator
    {
        public static RectsLevel Generate(int size, int seed)
        {
            var rng = new SeededRandom(seed);
            var maxArea = Math.Max(4, size + size / 2);
            for (var attempt = 0; attempt < 60; attempt++)
            {
                var rects = Partition(size, maxArea, rng);
                var clueCells = rects.Select(r => PickCell(r, size, rng)).ToArray();
                for (var round = 0; round < 40; round++)
                {
                    var level = Build(size, seed, rects, clueCells);
                    var solutions = RectsSolver.FindSolutions(level, 2);
                    if (solutions.Count == 1) return level;
                    if (solutions.Count == 0) break;

                    // Hình nào trong lời giải lạ khác với hình dự định thì dời số của nó sang ô khác trong hình.
                    var other = solutions[0].SequenceEqual(level.Solution) ? solutions[1] : solutions[0];
                    var differing = new List<int>();
                    for (var k = 0; k < rects.Count; k++)
                        if (rects[k].Cells(size).Any(c => other[c] != level.Solution[c])) differing.Add(k);
                    if (differing.Count == 0) break;
                    var move = differing[rng.Next(differing.Count)];
                    clueCells[move] = PickCell(rects[move], size, rng);
                }
            }
            throw new InvalidOperationException($"Không sinh được đề Rects {size}x{size} với seed {seed}.");
        }

        private static int PickCell(GridRect rect, int size, SeededRandom rng)
        {
            var cells = rect.Cells(size).ToArray();
            return cells[rng.Next(cells.Length)];
        }

        /// <summary>Quét từ trên xuống, trái sang phải; mỗi ô trống là góc trên trái của một hình ngẫu nhiên.</summary>
        private static List<GridRect> Partition(int size, int maxArea, SeededRandom rng)
        {
            var used = new bool[size * size];
            var rects = new List<GridRect>();
            for (var cell = 0; cell < used.Length; cell++)
            {
                if (used[cell]) continue;
                int r = cell / size, c = cell % size;
                var options = new List<GridRect>();
                for (var h = 1; r + h <= size; h++)
                for (var w = 1; c + w <= size; w++)
                {
                    if (h * w > maxArea) break;
                    var rect = new GridRect(r, c, h, w);
                    if (rect.Cells(size).Any(i => used[i])) break;
                    options.Add(rect);
                }

                // Ưu tiên hình 2..maxArea ô; hình 1 ô chỉ dùng khi không còn chỗ.
                var bigger = options.Where(o => o.Area >= 2).ToList();
                var pick = bigger.Count > 0 ? bigger[rng.Next(bigger.Count)] : options[0];
                foreach (var i in pick.Cells(size)) used[i] = true;
                rects.Add(pick);
            }
            return rects;
        }

        private static RectsLevel Build(int size, int seed, List<GridRect> rects, int[] clueCells)
        {
            var order = Enumerable.Range(0, rects.Count).OrderBy(k => clueCells[k]).ToArray();
            var solution = new int[size * size];
            for (var n = 0; n < order.Length; n++)
                foreach (var cell in rects[order[n]].Cells(size))
                    solution[cell] = n + 1;
            return new RectsLevel
            {
                Size = size,
                Seed = seed,
                ClueCells = order.Select(k => clueCells[k]).ToArray(),
                ClueValues = order.Select(k => rects[k].Area).ToArray(),
                Solution = solution,
            };
        }
    }
}
