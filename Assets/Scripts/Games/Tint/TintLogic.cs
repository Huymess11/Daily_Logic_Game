using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Tint
{
    /// <summary>
    /// Đề Tint (thể loại tô loang): lưới các mảng màu. Mỗi lượt chọn một màu và chạm một mảng: cả mảng đổi màu,
    /// nhập với các mảng cùng màu bên cạnh. Đưa cả lưới về một màu trong <see cref="Par"/> lượt.
    /// </summary>
    [Serializable]
    public sealed class TintLevel
    {
        public int Size;
        public int Seed;
        public int Colors;

        /// <summary>Màu ban đầu của từng ô (0..Colors-1).</summary>
        public int[] Start;

        /// <summary>Số lượt cho phép = số lượt ít nhất để giải (tìm bằng bộ giải).</summary>
        public int Par;
    }

    /// <summary>
    /// Bộ giải trên đồ thị mảng màu: tìm sâu dần (giới hạn số lượt tăng dần), chặn dưới = số màu còn lại - 1,
    /// ghi nhớ trạng thái đã xét. Trả về dãy lượt đi ngắn nhất (ô bất kỳ trong mảng, màu mới).
    /// </summary>
    public static class TintSolver
    {
        public static List<(int cell, int color)> Solve(int[] colors, int size, int maxMoves)
        {
            // Gom ô thành mảng (vùng liền cùng màu).
            var n = colors.Length;
            var region = Enumerable.Repeat(-1, n).ToArray();
            var cellOf = new List<int>();
            for (var i = 0; i < n; i++)
            {
                if (region[i] >= 0) continue;
                var id = cellOf.Count;
                cellOf.Add(i);
                var stack = new Stack<int>();
                stack.Push(i);
                region[i] = id;
                while (stack.Count > 0)
                    foreach (var b in Neighbors(stack.Pop(), size))
                        if (region[b] < 0 && colors[b] == colors[i])
                        {
                            region[b] = id;
                            stack.Push(b);
                        }
            }
            var count = cellOf.Count;
            if (count > 16) return null; // trạng thái nén 4 bit mỗi mảng
            var adjacent = new ulong[count];
            for (var i = 0; i < n; i++)
            foreach (var b in Neighbors(i, size))
                if (region[b] != region[i]) adjacent[region[i]] |= 1UL << region[b];
            var start = cellOf.Select(c => colors[c]).ToArray();

            var path = new List<(int, int)>();
            var seen = new Dictionary<ulong, int>();
            var lower = start.Distinct().Count() - 1;
            for (var depth = lower; depth <= maxMoves; depth++)
            {
                seen.Clear();
                if (Search(start, depth)) return path.Select(p => (cellOf[p.Item1], p.Item2)).ToList();
            }
            return null;

            bool Search(int[] state, int depth)
            {
                var distinct = state.Distinct().Count();
                if (distinct == 1) return true;
                if (distinct - 1 > depth) return false;
                var key = Pack(state);
                if (seen.TryGetValue(key, out var explored) && explored >= depth) return false;
                seen[key] = depth;

                // Các nhóm mảng đang liền cùng màu; ưu tiên nhóm có nhiều láng giềng (thường ở giữa).
                var groups = Groups(state).OrderByDescending(g => BitCount(g.neighbors)).ToList();
                foreach (var (members, neighbors) in groups)
                {
                    var current = state[Lowest(members)];
                    var options = new HashSet<int>();
                    for (var r = 0; r < count; r++)
                        if ((neighbors & (1UL << r)) != 0) options.Add(state[r]);
                    foreach (var color in options)
                    {
                        if (color == current) continue;
                        var next = (int[])state.Clone();
                        for (var r = 0; r < count; r++)
                            if ((members & (1UL << r)) != 0) next[r] = color;
                        path.Add((Lowest(members), color));
                        if (Search(next, depth - 1)) return true;
                        path.RemoveAt(path.Count - 1);
                    }
                }
                return false;
            }

            IEnumerable<(ulong members, ulong neighbors)> Groups(int[] state)
            {
                var done = 0UL;
                for (var r = 0; r < count; r++)
                {
                    if ((done & (1UL << r)) != 0) continue;
                    var members = 1UL << r;
                    var frontier = new Stack<int>();
                    frontier.Push(r);
                    while (frontier.Count > 0)
                    {
                        var a = frontier.Pop();
                        for (var b = 0; b < count; b++)
                            if ((adjacent[a] & (1UL << b)) != 0 && (members & (1UL << b)) == 0 && state[b] == state[r])
                            {
                                members |= 1UL << b;
                                frontier.Push(b);
                            }
                    }
                    done |= members;
                    var neighbors = 0UL;
                    for (var a = 0; a < count; a++)
                        if ((members & (1UL << a)) != 0) neighbors |= adjacent[a];
                    yield return (members, neighbors & ~members);
                }
            }
        }

        private static ulong Pack(int[] state)
        {
            ulong key = 0;
            for (var i = 0; i < state.Length; i++) key |= (ulong)state[i] << (4 * i);
            return key;
        }

        private static int Lowest(ulong bits)
        {
            for (var i = 0; i < 64; i++)
                if ((bits & (1UL << i)) != 0) return i;
            return -1;
        }

        private static int BitCount(ulong v)
        {
            var n = 0;
            for (; v != 0; v &= v - 1) n++;
            return n;
        }

        public static IEnumerable<int> Neighbors(int cell, int size)
        {
            int r = cell / size, c = cell % size;
            if (r > 0) yield return cell - size;
            if (r < size - 1) yield return cell + size;
            if (c > 0) yield return cell - 1;
            if (c < size - 1) yield return cell + 1;
        }

        /// <summary>Các ô liền cùng màu với ô <paramref name="cell"/>.</summary>
        public static List<int> Region(IReadOnlyList<int> colors, int size, int cell)
        {
            var result = new List<int> { cell };
            var seen = new HashSet<int> { cell };
            for (var k = 0; k < result.Count; k++)
                foreach (var b in Neighbors(result[k], size))
                    if (colors[b] == colors[cell] && seen.Add(b)) result.Add(b);
            return result;
        }
    }

    /// <summary>
    /// Sinh đề: rải hạt giống, mọc thành các mảng ngẫu nhiên, tô màu sao cho hai mảng cạnh nhau khác màu khi có thể,
    /// rồi tìm số lượt ít nhất bằng bộ giải và đặt làm số lượt cho phép.
    /// </summary>
    public static class TintGenerator
    {
        public static int RegionsFor(int size) => size * 2 - 3;
        public static int ColorsFor(int size) => size <= 6 ? 3 : 4;

        public static TintLevel Generate(int size, int seed)
        {
            var rng = new SeededRandom(seed);
            var regions = Math.Min(16, RegionsFor(size));
            var colors = ColorsFor(size);
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var start = Paint(size, regions, colors, rng);
                if (start.Distinct().Count() < colors) continue;
                var solution = TintSolver.Solve(start, size, 9);
                if (solution == null || solution.Count < 2) continue;
                return new TintLevel { Size = size, Seed = seed, Colors = colors, Start = start, Par = solution.Count };
            }
            throw new InvalidOperationException($"Không sinh được đề Tint {size}x{size} với seed {seed}.");
        }

        private static int[] Paint(int size, int regions, int colors, SeededRandom rng)
        {
            var n = size * size;
            var blob = Enumerable.Repeat(-1, n).ToArray();
            var seeds = rng.Shuffled(n).Take(regions).ToArray();
            for (var k = 0; k < seeds.Length; k++) blob[seeds[k]] = k;
            while (true)
            {
                var frontier = new List<(int cell, int blob)>();
                for (var i = 0; i < n; i++)
                {
                    if (blob[i] >= 0) continue;
                    foreach (var b in TintSolver.Neighbors(i, size))
                        if (blob[b] >= 0) frontier.Add((i, blob[b]));
                }
                if (frontier.Count == 0) break;
                var (cell, owner) = frontier[rng.Next(frontier.Count)];
                blob[cell] = owner;
            }

            // Tô màu tham lam: tránh màu của các mảng kề đã tô.
            var color = Enumerable.Repeat(-1, regions).ToArray();
            foreach (var k in rng.Shuffled(regions))
            {
                var used = new HashSet<int>();
                for (var i = 0; i < n; i++)
                {
                    if (blob[i] != k) continue;
                    foreach (var b in TintSolver.Neighbors(i, size))
                        if (blob[b] != k && color[blob[b]] >= 0) used.Add(color[blob[b]]);
                }
                var free = Enumerable.Range(0, colors).Where(c => !used.Contains(c)).ToList();
                color[k] = free.Count > 0 ? free[rng.Next(free.Count)] : rng.Next(colors);
            }
            return blob.Select(b => color[b]).ToArray();
        }
    }
}
