using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Pixel
{
    public enum PixelCell
    {
        Empty,
        Fill,
        Cross,
    }

    /// <summary>
    /// Một đề Pixel (kiểu Nonogram): tô các ô để hiện ra hình. Mỗi hàng/cột có một dãy số gợi ý:
    /// độ dài các khối ô tô liên tiếp, theo thứ tự, cách nhau ít nhất một ô trống.
    /// </summary>
    [Serializable]
    public sealed class PixelLevel
    {
        public int Size;
        public int Seed;
        public bool[] Solution;

        public int[][] RowClues;
        public int[][] ColClues;

        /// <summary>Màu hiện ra khi giải xong (chỉ có ở tranh trong bộ sưu tập; rỗng = giữ màu thường).</summary>
        public string Tint;

        public int[] RowCells(int row) => Enumerable.Range(0, Size).Select(c => row * Size + c).ToArray();
        public int[] ColCells(int col) => Enumerable.Range(0, Size).Select(r => r * Size + col).ToArray();

        public static int[] CluesOf(IReadOnlyList<bool> line)
        {
            var clues = new List<int>();
            var run = 0;
            foreach (var filled in line)
            {
                if (filled) run++;
                else if (run > 0)
                {
                    clues.Add(run);
                    run = 0;
                }
            }
            if (run > 0) clues.Add(run);
            return clues.ToArray();
        }
    }

    /// <summary>
    /// Giải một hàng (hoặc cột) độc lập: liệt kê mọi cách xếp các khối khớp với gợi ý và với các ô đã biết.
    /// Ô nào được tô trong mọi cách xếp thì chắc chắn tô; ô nào trống trong mọi cách thì chắc chắn trống.
    /// Đây là kỹ thuật cốt lõi của Nonogram và cũng là nội dung của gợi ý chiến thuật.
    /// </summary>
    public static class PixelLine
    {
        /// <summary>
        /// Trả về số cách xếp hợp lệ (0 = mâu thuẫn), và cho từng ô: luôn tô / luôn trống.
        /// </summary>
        public static int Analyze(int[] clues, IReadOnlyList<PixelCell> known, out bool[] alwaysFilled, out bool[] alwaysEmpty)
        {
            var n = known.Count;
            var filledCount = new int[n];
            var current = new bool[n];
            var count = 0;
            Place(0, 0);

            alwaysFilled = new bool[n];
            alwaysEmpty = new bool[n];
            for (var i = 0; i < n && count > 0; i++)
            {
                alwaysFilled[i] = filledCount[i] == count;
                alwaysEmpty[i] = filledCount[i] == 0;
            }
            return count;

            // Đặt khối thứ k bắt đầu từ vị trí start trở đi.
            void Place(int k, int start)
            {
                if (k == clues.Length)
                {
                    for (var i = start; i < n; i++)
                        if (known[i] == PixelCell.Fill) return;
                    count++;
                    for (var i = 0; i < n; i++)
                        if (current[i]) filledCount[i]++;
                    return;
                }

                var remaining = 0;
                for (var j = k + 1; j < clues.Length; j++) remaining += clues[j] + 1;
                var length = clues[k];

                for (var pos = start; pos + length + remaining <= n; pos++)
                {
                    // Các ô trước khối phải để trống được.
                    if (pos > start && known[pos - 1] == PixelCell.Fill) return;
                    var fits = true;
                    for (var i = pos; i < pos + length && fits; i++) fits = known[i] != PixelCell.Cross;
                    if (!fits) continue;
                    if (pos + length < n && known[pos + length] == PixelCell.Fill) continue;

                    for (var i = pos; i < pos + length; i++) current[i] = true;
                    Place(k + 1, Math.Min(n, pos + length + 1));
                    for (var i = pos; i < pos + length; i++) current[i] = false;
                }
            }
        }

        /// <summary>Lặp giải từng hàng/cột tới khi không suy thêm được. Trả về false nếu gặp mâu thuẫn.</summary>
        public static bool Propagate(PixelLevel level, PixelCell[] cells)
        {
            var changed = true;
            while (changed)
            {
                changed = false;
                for (var line = 0; line < level.Size * 2; line++)
                {
                    var indices = line < level.Size ? level.RowCells(line) : level.ColCells(line - level.Size);
                    var clues = line < level.Size ? level.RowClues[line] : level.ColClues[line - level.Size];
                    var known = indices.Select(i => cells[i]).ToArray();
                    if (Analyze(clues, known, out var fill, out var empty) == 0) return false;
                    for (var k = 0; k < indices.Length; k++)
                    {
                        if (known[k] != PixelCell.Empty) continue;
                        if (fill[k]) cells[indices[k]] = PixelCell.Fill;
                        else if (empty[k]) cells[indices[k]] = PixelCell.Cross;
                        else continue;
                        changed = true;
                    }
                }
            }
            return true;
        }
    }

    /// <summary>
    /// Sinh đề: tô ngẫu nhiên khoảng 55–60% số ô, tính gợi ý, rồi chỉ nhận đề nếu giải trọn được bằng cách
    /// suy luận từng hàng/cột. Đề như vậy luôn có đúng một lời giải và không bao giờ phải đoán.
    /// </summary>
    public static class PixelGenerator
    {
        public static PixelLevel Generate(int size, int seed, int maxAttempts = 400)
        {
            var rng = new SeededRandom(seed);
            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                var solution = new bool[size * size];
                var density = 55 + rng.Next(8);
                for (var i = 0; i < solution.Length; i++) solution[i] = rng.Next(100) < density;

                var level = Build(size, seed, solution);
                var cells = new PixelCell[solution.Length];
                if (PixelLine.Propagate(level, cells) && cells.All(c => c != PixelCell.Empty)) return level;
            }
            throw new InvalidOperationException($"Không sinh được đề Pixel {size}x{size} với seed {seed}.");
        }

        public static PixelLevel Build(int size, int seed, bool[] solution)
        {
            var level = new PixelLevel { Size = size, Seed = seed, Solution = solution };
            level.RowClues = Enumerable.Range(0, size).Select(r => PixelLevel.CluesOf(level.RowCells(r).Select(i => solution[i]).ToArray())).ToArray();
            level.ColClues = Enumerable.Range(0, size).Select(c => PixelLevel.CluesOf(level.ColCells(c).Select(i => solution[i]).ToArray())).ToArray();
            return level;
        }
    }
}
