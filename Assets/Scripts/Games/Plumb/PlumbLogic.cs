using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Plumb
{
    /// <summary>
    /// Đề Plumb (thể loại Net): mỗi ô là một đoạn ống; xoay các ô để mọi đầu ống nối khớp nhau,
    /// không đầu nào chĩa ra mép hay vào chỗ trống, tạo thành một mạng liền không có vòng kín.
    /// Hướng nối lưu dạng bit: Bắc = 1, Đông = 2, Nam = 4, Tây = 8.
    /// </summary>
    [Serializable]
    public sealed class PlumbLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Hướng các đầu ống của từng ô khi bắt đầu (đã bị xoay xáo trộn).</summary>
        public int[] Start;

        /// <summary>Hướng các đầu ống của từng ô trong lời giải.</summary>
        public int[] Solution;

        /// <summary>Ô nguồn nước (ở giữa lưới): nước chảy từ đây theo các ống đã nối khớp.</summary>
        public int Source;
    }

    public static class Pipe
    {
        public const int North = 1, East = 2, South = 4, West = 8;

        /// <summary>Xoay theo chiều kim đồng hồ 90° × turns.</summary>
        public static int Rotate(int mask, int turns)
        {
            for (var t = 0; t < (turns % 4 + 4) % 4; t++) mask = ((mask << 1) | (mask >> 3)) & 15;
            return mask;
        }

        /// <summary>Số lần xoay ít nhất để <paramref name="from"/> thành <paramref name="to"/> (-1 nếu không được).</summary>
        public static int TurnsTo(int from, int to)
        {
            for (var t = 0; t < 4; t++)
                if (Rotate(from, t) == to) return t;
            return -1;
        }

        public static int Degree(int mask)
        {
            var d = 0;
            for (var m = mask; m != 0; m &= m - 1) d++;
            return d;
        }

        /// <summary>Các hướng khác nhau có được khi xoay (ống thẳng chỉ có 2, chữ thập chỉ có 1).</summary>
        public static int[] Orientations(int mask) => Enumerable.Range(0, 4).Select(t => Rotate(mask, t)).Distinct().ToArray();

        /// <summary>Ô bên cạnh theo hướng dir (0 Bắc, 1 Đông, 2 Nam, 3 Tây); -1 nếu ra ngoài lưới.</summary>
        public static int Neighbor(int cell, int dir, int size)
        {
            int r = cell / size, c = cell % size;
            switch (dir)
            {
                case 0: return r > 0 ? cell - size : -1;
                case 1: return c < size - 1 ? cell + 1 : -1;
                case 2: return r < size - 1 ? cell + size : -1;
                default: return c > 0 ? cell - 1 : -1;
            }
        }

        public static int Bit(int dir) => 1 << dir;
        public static int Opposite(int dir) => (dir + 2) % 4;
    }

    /// <summary>
    /// Suy luận trên tập hướng còn khả dĩ của mỗi ô (bitset 16 bit: bit m bật = hướng m còn khả dĩ).
    /// Dùng chung cho bộ giải (đếm lời giải) và gợi ý chiến thuật (suy luận theo bậc khó).
    /// </summary>
    public sealed class PlumbState
    {
        public readonly int Size;
        public readonly int[] Options;

        public PlumbState(int size, int[] options)
        {
            Size = size;
            Options = options;
        }

        public PlumbState Clone() => new(Size, (int[])Options.Clone());

        public static PlumbState Initial(PlumbLevel level, IReadOnlyList<int> fixedMasks = null)
        {
            var options = new int[level.Start.Length];
            for (var i = 0; i < options.Length; i++)
            {
                if (fixedMasks != null && fixedMasks[i] >= 0) options[i] = 1 << fixedMasks[i];
                else foreach (var m in Pipe.Orientations(level.Start[i])) options[i] |= 1 << m;
            }
            return new PlumbState(level.Size, options);
        }

        public bool IsKnown(int cell) => (Options[cell] & (Options[cell] - 1)) == 0;

        public int KnownMask(int cell)
        {
            for (var m = 0; m < 16; m++)
                if (Options[cell] == 1 << m) return m;
            return -1;
        }

        /// <summary>Mọi hướng còn lại của ô đều nối (1), đều không nối (0) hay chưa biết (-1) theo hướng dir.</summary>
        public int EdgeState(int cell, int dir)
        {
            bool any = false, all = true;
            for (var m = 0; m < 16; m++)
            {
                if ((Options[cell] & (1 << m)) == 0) continue;
                if ((m & Pipe.Bit(dir)) != 0) any = true;
                else all = false;
            }
            return all && any ? 1 : !any ? 0 : -1;
        }

        /// <summary>Giữ lại các hướng thỏa điều kiện; trả về true nếu có thay đổi.</summary>
        public bool Keep(int cell, Func<int, bool> allowed)
        {
            var before = Options[cell];
            for (var m = 0; m < 16; m++)
                if ((Options[cell] & (1 << m)) != 0 && !allowed(m))
                    Options[cell] &= ~(1 << m);
            return Options[cell] != before;
        }

        /// <summary>
        /// Bậc 1: không chĩa ra mép, và hai ô cạnh nhau phải thống nhất có nối với nhau hay không.
        /// Trả về false nếu có ô hết hướng (mâu thuẫn).
        /// </summary>
        public bool PropagateBasic() => PropagateBasic(false, out _);

        /// <summary>Như trên; <paramref name="singleSweep"/> = chỉ quét một lượt (để gợi ý biết ô nào suy ra được trước).</summary>
        public bool PropagateBasic(bool singleSweep, out bool anyChange)
        {
            anyChange = false;
            var changed = true;
            while (changed)
            {
                changed = false;
                for (var cell = 0; cell < Options.Length; cell++)
                for (var dir = 0; dir < 4; dir++)
                {
                    var bit = Pipe.Bit(dir);
                    var neighbor = Pipe.Neighbor(cell, dir, Size);
                    if (neighbor < 0)
                    {
                        changed |= Keep(cell, m => (m & bit) == 0);
                        continue;
                    }
                    var state = EdgeState(cell, dir);
                    if (state < 0) continue;
                    var back = Pipe.Bit(Pipe.Opposite(dir));
                    changed |= Keep(neighbor, m => ((m & back) != 0) == (state == 1));
                }
                anyChange |= changed;
                if (Options.Any(o => o == 0)) return false;
                if (singleSweep) break;
            }
            return true;
        }

        /// <summary>Bậc 2: hai ô đầu cụt (chỉ một đầu ống) không được nối thẳng vào nhau — chúng sẽ bị tách khỏi mạng.</summary>
        public bool RuleDeadEnds()
        {
            if (Options.Length <= 2) return false;
            var changed = false;
            for (var cell = 0; cell < Options.Length; cell++)
            {
                if (!AllDegree(cell, 1)) continue;
                for (var dir = 0; dir < 4; dir++)
                {
                    var neighbor = Pipe.Neighbor(cell, dir, Size);
                    if (neighbor < 0 || !AllDegree(neighbor, 1)) continue;
                    var bit = Pipe.Bit(dir);
                    changed |= Keep(cell, m => (m & bit) == 0);
                }
            }
            return changed;
        }

        private bool AllDegree(int cell, int degree)
        {
            for (var m = 0; m < 16; m++)
                if ((Options[cell] & (1 << m)) != 0 && Pipe.Degree(m) != degree) return false;
            return true;
        }

        /// <summary>
        /// Bậc 3: bỏ hướng làm khép một vòng kín với các ống đã chắc chắn nối,
        /// hoặc khép kín một cụm ống nhỏ hơn cả lưới (cụm đó không còn lối ra để nối vào mạng).
        /// </summary>
        public bool RuleLoopsAndClosedGroups()
        {
            var changed = false;
            for (var cell = 0; cell < Options.Length; cell++)
            {
                if (IsKnown(cell)) continue;
                changed |= Keep(cell, m => !ClosesLoopOrGroup(cell, m));
            }
            return changed;
        }

        private bool ClosesLoopOrGroup(int cell, int mask)
        {
            var trial = Clone();
            trial.Options[cell] = 1 << mask;
            var parent = Enumerable.Range(0, Options.Length).ToArray();
            int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);

            // Nối các cạnh chắc chắn (sau khi gán thử), phát hiện vòng.
            for (var a = 0; a < Options.Length; a++)
            for (var dir = 1; dir <= 2; dir++) // chỉ xét Đông và Nam để mỗi cạnh một lần
            {
                var b = Pipe.Neighbor(a, dir, Size);
                if (b < 0) continue;
                var sa = trial.EdgeState(a, dir);
                var sb = trial.EdgeState(b, Pipe.Opposite(dir));
                if (sa != 1 || sb != 1) continue;
                int ra = Find(a), rb = Find(b);
                if (ra == rb) return true;
                parent[ra] = rb;
            }

            // Cụm chứa ô đang thử: nếu không còn lối ra nào và nhỏ hơn cả lưới thì bị cô lập.
            var root = Find(cell);
            var members = Enumerable.Range(0, Options.Length).Where(i => Find(i) == root).ToList();
            if (members.Count == Options.Length) return false;
            foreach (var a in members)
            for (var dir = 0; dir < 4; dir++)
            {
                var b = Pipe.Neighbor(a, dir, Size);
                if (b < 0 || Find(b) == root) continue;
                if (trial.EdgeState(a, dir) != 0) return false; // còn khả năng nối ra ngoài
            }
            return true;
        }

        /// <summary>Lan truyền bậc 1 tới bậc 3 tới khi đứng yên; false nếu gặp mâu thuẫn.</summary>
        public bool PropagateAll()
        {
            while (true)
            {
                if (!PropagateBasic()) return false;
                if (RuleDeadEnds()) continue;
                if (RuleLoopsAndClosedGroups()) continue;
                return Options.All(o => o != 0) && GlobalCheck();
            }
        }

        /// <summary>Lan truyền rẻ dùng cho bộ giải: bậc 1, đầu cụt, rồi kiểm tra vòng/cụm cô lập toàn lưới.</summary>
        public bool PropagateFast()
        {
            while (true)
            {
                if (!PropagateBasic()) return false;
                if (RuleDeadEnds()) continue;
                return GlobalCheck();
            }
        }

        /// <summary>
        /// Nối mọi cạnh chắc chắn: có vòng thì sai; cụm nào không còn lối ra mà nhỏ hơn cả lưới thì sai
        /// (cụm đó không bao giờ nối được vào phần còn lại).
        /// </summary>
        public bool GlobalCheck()
        {
            var n = Options.Length;
            var parent = Enumerable.Range(0, n).ToArray();
            int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);
            for (var a = 0; a < n; a++)
            for (var dir = 1; dir <= 2; dir++)
            {
                var b = Pipe.Neighbor(a, dir, Size);
                if (b < 0 || EdgeState(a, dir) != 1) continue;
                int ra = Find(a), rb = Find(b);
                if (ra == rb) return false;
                parent[ra] = rb;
            }

            var size = new int[n];
            var open = new bool[n];
            for (var a = 0; a < n; a++)
            {
                var root = Find(a);
                size[root]++;
                for (var dir = 0; dir < 4; dir++)
                {
                    var b = Pipe.Neighbor(a, dir, Size);
                    if (b >= 0 && Find(b) != root && EdgeState(a, dir) != 0) open[root] = true;
                }
            }
            for (var a = 0; a < n; a++)
                if (Find(a) == a && !open[a] && size[a] < n) return false;
            return true;
        }

        public bool IsComplete => Options.All(o => (o & (o - 1)) == 0);
    }

    /// <summary>Đếm lời giải bằng lan truyền + quay lui (chọn ô còn ít hướng nhất).</summary>
    public static class PlumbSolver
    {
        public static List<int[]> FindSolutions(PlumbLevel level, int limit)
        {
            var solutions = new List<int[]>();
            Search(PlumbState.Initial(level));
            return solutions;

            void Search(PlumbState state)
            {
                if (solutions.Count >= limit || !state.PropagateFast()) return;
                if (state.IsComplete)
                {
                    solutions.Add(Enumerable.Range(0, state.Options.Length).Select(state.KnownMask).ToArray());
                    return;
                }
                var best = -1;
                var bestCount = int.MaxValue;
                for (var i = 0; i < state.Options.Length; i++)
                {
                    if (state.IsKnown(i)) continue;
                    var count = Count(state.Options[i]);
                    if (count >= bestCount) continue;
                    best = i;
                    bestCount = count;
                }
                for (var m = 0; m < 16 && solutions.Count < limit; m++)
                {
                    if ((state.Options[best] & (1 << m)) == 0) continue;
                    var next = state.Clone();
                    next.Options[best] = 1 << m;
                    Search(next);
                }
            }
        }

        private static int Count(int bits)
        {
            var n = 0;
            for (; bits != 0; bits &= bits - 1) n++;
            return n;
        }
    }

    /// <summary>
    /// Sinh đề: cây khung ngẫu nhiên phủ mọi ô (Kruskal với thứ tự cạnh ngẫu nhiên), rồi xoay xáo trộn từng ô.
    /// Đề có nhiều lời giải thì đổi một cạnh của cây gần chỗ hai lời giải khác nhau, thử lại tới khi duy nhất.
    /// </summary>
    public static class PlumbGenerator
    {
        public static PlumbLevel Generate(int size, int seed)
        {
            var rng = new SeededRandom(seed);
            for (var attempt = 0; attempt < 30; attempt++)
            {
                var edges = RandomTree(size, rng);
                for (var round = 0; round < 120; round++)
                {
                    var solution = Masks(size, edges);
                    var level = new PlumbLevel
                    {
                        Size = size,
                        Seed = seed,
                        Solution = solution,
                        Start = solution.Select(m => Pipe.Rotate(m, rng.Next(4))).ToArray(),
                        Source = size / 2 * size + size / 2,
                    };
                    var solutions = PlumbSolver.FindSolutions(level, 2);
                    if (solutions.Count == 1)
                    {
                        Scramble(level, rng);
                        return level;
                    }
                    if (solutions.Count == 0) break;
                    var other = solutions.First(s => !s.SequenceEqual(solution));
                    var differing = Enumerable.Range(0, solution.Length).Where(i => other[i] != solution[i]).ToList();
                    Tweak(size, edges, differing[rng.Next(differing.Count)], rng);
                }
            }
            throw new InvalidOperationException($"Không sinh được đề Plumb {size}x{size} với seed {seed}.");
        }

        /// <summary>Đảm bảo đề không vô tình đã giải sẵn: ô nào đang đúng hướng (và xoay được) thì xoay thêm.</summary>
        private static void Scramble(PlumbLevel level, SeededRandom rng)
        {
            for (var i = 0; i < level.Start.Length; i++)
            {
                var turns = Pipe.Orientations(level.Solution[i]).Length;
                if (turns > 1 && level.Start[i] == level.Solution[i])
                    level.Start[i] = Pipe.Rotate(level.Solution[i], 1 + rng.Next(turns - 1));
            }
        }

        private static HashSet<(int, int)> RandomTree(int size, SeededRandom rng)
        {
            var all = new List<(int, int)>();
            for (var cell = 0; cell < size * size; cell++)
            {
                if (cell % size < size - 1) all.Add((cell, cell + 1));
                if (cell / size < size - 1) all.Add((cell, cell + size));
            }
            var order = rng.Shuffled(all.Count);
            var parent = Enumerable.Range(0, size * size).ToArray();
            int Find(int x) => parent[x] == x ? x : parent[x] = Find(parent[x]);
            var tree = new HashSet<(int, int)>();
            foreach (var k in order)
            {
                var (a, b) = all[k];
                int ra = Find(a), rb = Find(b);
                if (ra == rb) continue;
                parent[ra] = rb;
                tree.Add((a, b));
            }
            return tree;
        }

        /// <summary>Bỏ một cạnh của cây gần ô <paramref name="cell"/>, nối lại hai nửa bằng một cạnh khác.</summary>
        private static void Tweak(int size, HashSet<(int, int)> tree, int cell, SeededRandom rng)
        {
            var incident = tree.Where(e => e.Item1 == cell || e.Item2 == cell).ToList();
            if (incident.Count == 0) return;
            var removed = incident[rng.Next(incident.Count)];
            tree.Remove(removed);

            // Đánh dấu nửa chứa đầu thứ nhất của cạnh vừa bỏ.
            var side = new bool[size * size];
            var stack = new Stack<int>();
            stack.Push(removed.Item1);
            side[removed.Item1] = true;
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                foreach (var (x, y) in tree)
                {
                    var b = x == a ? y : y == a ? x : -1;
                    if (b < 0 || side[b]) continue;
                    side[b] = true;
                    stack.Push(b);
                }
            }

            var bridges = new List<(int, int)>();
            for (var a = 0; a < size * size; a++)
            {
                if (a % size < size - 1 && side[a] != side[a + 1]) bridges.Add((a, a + 1));
                if (a / size < size - 1 && side[a] != side[a + size]) bridges.Add((a, a + size));
            }
            var options = bridges.Where(e => e != removed).ToList();
            tree.Add(options.Count > 0 ? options[rng.Next(options.Count)] : removed);
        }

        private static int[] Masks(int size, HashSet<(int, int)> tree)
        {
            var masks = new int[size * size];
            foreach (var (a, b) in tree)
            {
                if (b == a + 1)
                {
                    masks[a] |= Pipe.East;
                    masks[b] |= Pipe.West;
                }
                else
                {
                    masks[a] |= Pipe.South;
                    masks[b] |= Pipe.North;
                }
            }
            return masks;
        }
    }
}
