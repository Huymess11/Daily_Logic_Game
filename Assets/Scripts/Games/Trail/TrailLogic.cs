using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Trail
{
    /// <summary>
    /// Đề Trail (thể loại Zip): vẽ một đường đi qua mọi ô đúng một lần, đi ngang/dọc,
    /// bắt đầu ở số 1, đi qua các số theo thứ tự tăng dần và kết thúc ở số lớn nhất.
    /// </summary>
    [Serializable]
    public sealed class TrailLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Số trên ô (1..K), 0 = ô không có số.</summary>
        public int[] Numbers;

        /// <summary>Lời giải: thứ tự ô trên đường (1..Size²).</summary>
        public int[] Solution;

        public int Last => Numbers.Max();
        public int CellOf(int number) => Array.IndexOf(Numbers, number);
    }

    public static class TrailRules
    {
        public static IEnumerable<int> Neighbors(int cell, int size)
        {
            int r = cell / size, c = cell % size;
            if (r > 0) yield return cell - size;
            if (r < size - 1) yield return cell + size;
            if (c > 0) yield return cell - 1;
            if (c < size - 1) yield return cell + 1;
        }

        /// <summary>
        /// Kiểm tra nhanh (không đầy đủ) xem đường hiện tại còn có thể đi hết không:
        /// các ô chưa đi phải liền nhau và nối được với đầu đường; ô "ngõ cụt" (chỉ còn ≤ 1 lối vào)
        /// chỉ được phép là ô có số cuối cùng. Trả về false nếu chắc chắn bế tắc.
        /// </summary>
        public static bool StillPossible(TrailLevel level, ulong visited, int end)
        {
            var size = level.Size;
            var n = size * size;
            var last = level.CellOf(level.Last);
            var free = 0;
            var start = -1;
            for (var i = 0; i < n; i++)
            {
                if ((visited & (1UL << i)) != 0) continue;
                free++;
                if (start < 0) start = i;
                var exits = 0;
                foreach (var b in Neighbors(i, size))
                    if ((visited & (1UL << b)) == 0 || b == end) exits++;
                if (exits == 0) return false;
                if (exits == 1 && i != last) return false;
            }
            if (free == 0) return true;

            // Ô chưa đi liền một khối và chạm đầu đường.
            var seen = 1UL << start;
            var stack = new Stack<int>();
            stack.Push(start);
            var count = 1;
            var touchesEnd = false;
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                foreach (var b in Neighbors(a, size))
                {
                    if (b == end) touchesEnd = true;
                    if ((visited & (1UL << b)) != 0 || (seen & (1UL << b)) != 0) continue;
                    seen |= 1UL << b;
                    count++;
                    stack.Push(b);
                }
            }
            return count == free && touchesEnd;
        }

        /// <summary>Đi tiếp từ <paramref name="end"/> sang <paramref name="next"/> có đúng luật số thứ tự không.</summary>
        public static bool StepAllowed(TrailLevel level, int nextNumber, int length, int end, int next)
        {
            if (level.Numbers[end] == level.Last) return false; // tới số cuối là phải dừng
            var number = level.Numbers[next];
            if (number == 0) return true;
            if (number != nextNumber) return false;
            return number != level.Last || length + 1 == level.Size * level.Size;
        }
    }

    /// <summary>Đếm đường đi hợp lệ bằng tìm kiếm quay lui có cắt nhánh (ngõ cụt, chia đôi lưới).</summary>
    public static class TrailSolver
    {
        public static List<int[]> FindSolutions(TrailLevel level, int limit, int[] prefix = null)
        {
            var size = level.Size;
            var n = size * size;
            var order = new int[n];
            var visited = 0UL;
            var length = 0;
            var nextNumber = 1;
            var end = -1;
            var path = prefix ?? new[] { level.CellOf(1) };
            foreach (var cell in path)
            {
                order[cell] = ++length;
                visited |= 1UL << cell;
                if (level.Numbers[cell] == nextNumber) nextNumber++;
                end = cell;
            }
            var solutions = new List<int[]>();
            if (TrailRules.StillPossible(level, visited, end)) Search();
            return solutions;

            void Search()
            {
                if (solutions.Count >= limit) return;
                if (length == n)
                {
                    solutions.Add((int[])order.Clone());
                    return;
                }
                foreach (var next in TrailRules.Neighbors(end, size))
                {
                    if ((visited & (1UL << next)) != 0) continue;
                    if (!TrailRules.StepAllowed(level, nextNumber, length, end, next)) continue;
                    var previousEnd = end;
                    var passed = level.Numbers[next] == nextNumber;
                    order[next] = ++length;
                    visited |= 1UL << next;
                    if (passed) nextNumber++;
                    end = next;
                    if (TrailRules.StillPossible(level, visited, end)) Search();
                    end = previousEnd;
                    if (passed) nextNumber--;
                    visited &= ~(1UL << next);
                    order[next] = 0;
                    length--;
                    if (solutions.Count >= limit) return;
                }
            }
        }
    }

    /// <summary>
    /// Sinh đề: đường rắn bò ngoằn ngoèo, xáo trộn bằng phép "cắn lưng" (backbite) nhiều lần để thành một đường
    /// ngẫu nhiên đi qua mọi ô; đặt số ở đầu, cuối và rải dọc đường; còn nhiều cách đi thì thêm số ở chỗ hai cách khác nhau.
    /// </summary>
    public static class TrailGenerator
    {
        /// <summary><paramref name="spacing"/> = khoảng cách trung bình giữa hai số lúc đầu (nhỏ = nhiều số, dễ hơn).</summary>
        public static TrailLevel Generate(int size, int seed, int spacing)
        {
            var rng = new SeededRandom(seed);
            var path = RandomPath(size, rng);
            var n = size * size;
            var marks = new SortedSet<int> { 0, n - 1 };
            for (var k = spacing + rng.Next(Math.Max(1, spacing)); k < n - 1; k += spacing + rng.Next(Math.Max(1, spacing)))
                marks.Add(k);

            for (var round = 0; round < n; round++)
            {
                var level = Build(size, seed, path, marks);
                var solutions = TrailSolver.FindSolutions(level, 2);
                if (solutions.Count == 1) return level;
                // Thêm số ở vị trí đầu tiên mà cách đi lạ rẽ khác đường dự định.
                var other = solutions.First(s => !s.SequenceEqual(level.Solution));
                var diverge = Enumerable.Range(0, n).First(step => other[path[step]] != step + 1);
                // Đánh số cả ô đường dự định đi tới lẫn ô cách đi lạ rẽ vào ở bước đó: cách đi lạ không còn đúng thứ tự.
                marks.Add(diverge);
                var stray = Array.IndexOf(other, diverge + 1);
                marks.Add(Array.IndexOf(path, stray));
            }
            return Build(size, seed, path, Enumerable.Range(0, n).ToHashSet());
        }

        private static TrailLevel Build(int size, int seed, int[] path, IEnumerable<int> marks)
        {
            var n = size * size;
            var numbers = new int[n];
            var k = 0;
            foreach (var step in marks.OrderBy(s => s)) numbers[path[step]] = ++k;
            var solution = new int[n];
            for (var s = 0; s < n; s++) solution[path[s]] = s + 1;
            return new TrailLevel { Size = size, Seed = seed, Numbers = numbers, Solution = solution };
        }

        /// <summary>Đường Hamilton ngẫu nhiên: bắt đầu từ đường rắn bò, áp dụng backbite nhiều lần.</summary>
        private static int[] RandomPath(int size, SeededRandom rng)
        {
            var n = size * size;
            var path = new List<int>(n);
            for (var r = 0; r < size; r++)
            for (var c = 0; c < size; c++)
                path.Add(r * size + (r % 2 == 0 ? c : size - 1 - c));

            for (var step = 0; step < n * 30; step++)
            {
                // Backbite: chọn một đầu, nối nó với một ô kề (đang ở giữa đường), đảo đoạn giữa.
                if (rng.Next(2) == 0) path.Reverse();
                var head = path[path.Count - 1];
                var options = TrailRules.Neighbors(head, size).Where(b => b != path[path.Count - 2]).ToList();
                if (options.Count == 0) continue;
                var pick = options[rng.Next(options.Count)];
                var at = path.IndexOf(pick);
                path.Reverse(at + 1, path.Count - at - 1);
            }
            return path.ToArray();
        }
    }
}
