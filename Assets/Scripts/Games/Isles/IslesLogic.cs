using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Isles
{
    /// <summary>
    /// Đề Isles (thể loại Hashi): các đảo có số trên lưới. Xây cầu ngang/dọc giữa hai đảo nhìn thấy nhau,
    /// tối đa 2 cầu mỗi cặp, cầu không cắt nhau; số trên đảo = tổng số cầu nối vào; mọi đảo liền thành một nhóm.
    /// Mỗi "đường nối" (Link) là một cặp đảo có thể xây cầu; trạng thái bàn chơi là số cầu trên từng đường nối.
    /// </summary>
    [Serializable]
    public sealed class IslesLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Ô của từng đảo và số trên đảo.</summary>
        public int[] Islands;
        public int[] Numbers;

        /// <summary>Đường nối thứ k nối đảo LinkA[k] với đảo LinkB[k] (A ở trên/bên trái B).</summary>
        public int[] LinkA;
        public int[] LinkB;

        /// <summary>Số cầu của từng đường nối trong lời giải.</summary>
        public int[] Solution;

        [NonSerialized] private List<int>[] _crossings;
        [NonSerialized] private List<int>[] _islandLinks;

        public int LinkCount => LinkA.Length;

        public bool IsHorizontal(int link) => Islands[LinkA[link]] / Size == Islands[LinkB[link]] / Size;

        /// <summary>Các ô nằm giữa hai đảo của đường nối (không gồm hai đảo).</summary>
        public IEnumerable<int> PathCells(int link)
        {
            int a = Islands[LinkA[link]], b = Islands[LinkB[link]];
            var step = IsHorizontal(link) ? 1 : Size;
            for (var cell = a + step; cell < b; cell += step) yield return cell;
        }

        /// <summary>Các đường nối cắt ngang đường nối này (không được cùng có cầu).</summary>
        public IReadOnlyList<int> Crossings(int link)
        {
            if (_crossings == null)
            {
                _crossings = Enumerable.Range(0, LinkCount).Select(_ => new List<int>()).ToArray();
                var cells = Enumerable.Range(0, LinkCount).Select(k => new HashSet<int>(PathCells(k))).ToArray();
                for (var x = 0; x < LinkCount; x++)
                for (var y = x + 1; y < LinkCount; y++)
                {
                    if (IsHorizontal(x) == IsHorizontal(y) || !cells[x].Overlaps(cells[y])) continue;
                    _crossings[x].Add(y);
                    _crossings[y].Add(x);
                }
            }
            return _crossings[link];
        }

        /// <summary>Các đường nối đi ra từ đảo i.</summary>
        public IReadOnlyList<int> LinksOf(int island)
        {
            if (_islandLinks == null)
            {
                _islandLinks = Enumerable.Range(0, Islands.Length).Select(_ => new List<int>()).ToArray();
                for (var k = 0; k < LinkCount; k++)
                {
                    _islandLinks[LinkA[k]].Add(k);
                    _islandLinks[LinkB[k]].Add(k);
                }
            }
            return _islandLinks[island];
        }

        public int Other(int link, int island) => LinkA[link] == island ? LinkB[link] : LinkA[link];

        /// <summary>Tính mọi đường nối: từ mỗi đảo nhìn sang phải và xuống dưới, đảo đầu tiên gặp được.</summary>
        public static (int[] a, int[] b) FindLinks(int size, int[] islands)
        {
            var at = new Dictionary<int, int>();
            for (var i = 0; i < islands.Length; i++) at[islands[i]] = i;
            var a = new List<int>();
            var b = new List<int>();
            for (var i = 0; i < islands.Length; i++)
            {
                int r = islands[i] / size, c = islands[i] % size;
                for (var cc = c + 1; cc < size; cc++)
                    if (at.TryGetValue(r * size + cc, out var j))
                    {
                        a.Add(i);
                        b.Add(j);
                        break;
                    }
                for (var rr = r + 1; rr < size; rr++)
                    if (at.TryGetValue(rr * size + c, out var j))
                    {
                        a.Add(i);
                        b.Add(j);
                        break;
                    }
            }
            return (a.ToArray(), b.ToArray());
        }
    }

    /// <summary>
    /// Khoảng số cầu còn khả dĩ cho từng đường nối: Lo ≤ số cầu ≤ Hi.
    /// Các luật suy luận chỉ thu hẹp khoảng; dùng chung cho bộ giải và gợi ý.
    /// </summary>
    public sealed class IslesBounds
    {
        public readonly IslesLevel Level;
        public readonly int[] Lo;
        public readonly int[] Hi;

        public IslesBounds(IslesLevel level, int[] lo, int[] hi)
        {
            Level = level;
            Lo = lo;
            Hi = hi;
        }

        public static IslesBounds Initial(IslesLevel level, IReadOnlyList<int> placed = null)
        {
            var lo = new int[level.LinkCount];
            var hi = Enumerable.Repeat(2, level.LinkCount).ToArray();
            if (placed != null)
                for (var k = 0; k < lo.Length; k++) lo[k] = Math.Min(2, placed[k]);
            return new IslesBounds(level, lo, hi);
        }

        public IslesBounds Clone() => new(Level, (int[])Lo.Clone(), (int[])Hi.Clone());

        public bool IsComplete
        {
            get
            {
                for (var k = 0; k < Lo.Length; k++)
                    if (Lo[k] != Hi[k]) return false;
                return true;
            }
        }

        /// <summary>Số cầu đảo còn thiếu nếu tính theo chặn dưới.</summary>
        public int Need(int island) => Level.Numbers[island] - Level.LinksOf(island).Sum(k => Lo[k]);

        /// <summary>
        /// Bậc 1: cầu cắt ngang cầu đã có thì không xây được; mỗi hướng không vượt số cầu còn thiếu;
        /// đảo còn vừa khít chỗ thì mọi hướng phải xây tối đa. false = mâu thuẫn.
        /// </summary>
        public bool Basic(bool singleSweep, out bool anyChange)
        {
            anyChange = false;
            var changed = true;
            while (changed)
            {
                changed = false;
                for (var k = 0; k < Lo.Length; k++)
                    foreach (var x in Level.Crossings(k))
                        if (Lo[x] > 0 && Hi[k] > 0)
                        {
                            if (Lo[k] > 0) return false;
                            Hi[k] = 0;
                            changed = true;
                        }

                for (var island = 0; island < Level.Islands.Length; island++)
                {
                    var need = Need(island);
                    if (need < 0) return false;
                    var links = Level.LinksOf(island);
                    foreach (var k in links)
                        if (Hi[k] > Lo[k] + need)
                        {
                            Hi[k] = Lo[k] + need;
                            changed = true;
                        }
                    var room = links.Sum(k => Hi[k] - Lo[k]);
                    if (room < need) return false;
                    if (room == need && need > 0)
                        foreach (var k in links)
                            if (Lo[k] < Hi[k])
                            {
                                Lo[k] = Hi[k];
                                changed = true;
                            }
                }
                anyChange |= changed;
                if (singleSweep) break;
            }
            return true;
        }

        /// <summary>Bậc 2: các hướng khác dù xây tối đa vẫn không đủ thì hướng này buộc phải có ít nhất phần còn thiếu.</summary>
        public bool Forced()
        {
            var changed = false;
            for (var island = 0; island < Level.Islands.Length; island++)
            {
                var need = Need(island);
                var links = Level.LinksOf(island);
                var room = links.Sum(k => Hi[k] - Lo[k]);
                foreach (var k in links)
                {
                    var forced = need - (room - (Hi[k] - Lo[k]));
                    if (forced <= 0) continue;
                    Lo[k] += forced;
                    room -= forced;
                    need -= forced;
                    changed = true;
                }
            }
            return changed;
        }

        /// <summary>
        /// Bậc 3: không xây thêm cầu nếu việc đó khép kín một nhóm đảo (mọi đảo trong nhóm đã đủ số)
        /// nhỏ hơn toàn bộ đề — nhóm đó sẽ tách rời khỏi phần còn lại.
        /// </summary>
        public bool Isolation()
        {
            var changed = false;
            for (var k = 0; k < Lo.Length; k++)
            {
                if (Hi[k] <= Lo[k]) continue;
                var trial = Clone();
                trial.Lo[k] = Hi[k];
                if (!trial.ClosesGroup(k)) continue;
                Hi[k]--;
                changed = true;
            }
            return changed;
        }

        private bool ClosesGroup(int link)
        {
            var start = Level.LinkA[link];
            var group = Group(start, k => Lo[k] > 0);
            if (group.Count == Level.Islands.Length) return false;
            foreach (var island in group)
                if (Need(island) != 0) return false;
            return true;
        }

        private HashSet<int> Group(int start, Func<int, bool> usable)
        {
            var seen = new HashSet<int> { start };
            var stack = new Stack<int>();
            stack.Push(start);
            while (stack.Count > 0)
            {
                var island = stack.Pop();
                foreach (var k in Level.LinksOf(island))
                {
                    if (!usable(k)) continue;
                    var other = Level.Other(k, island);
                    if (seen.Add(other)) stack.Push(other);
                }
            }
            return seen;
        }

        /// <summary>Mọi đảo còn có thể nối liền với nhau (qua các đường nối còn xây được cầu).</summary>
        public bool CanStillConnect() => Group(0, k => Hi[k] > 0).Count == Level.Islands.Length;

        public bool PropagateAll()
        {
            for (var guard = 0; guard < 200; guard++)
            {
                if (!Basic(false, out _)) return false;
                if (Forced()) continue;
                if (Isolation()) continue;
                return CanStillConnect();
            }
            return CanStillConnect();
        }

        public bool IsConnectedSolution() => Group(0, k => Lo[k] > 0).Count == Level.Islands.Length;
    }

    public static class IslesSolver
    {
        public static List<int[]> FindSolutions(IslesLevel level, int limit)
        {
            var solutions = new List<int[]>();
            Search(IslesBounds.Initial(level));
            return solutions;

            void Search(IslesBounds bounds)
            {
                if (solutions.Count >= limit || !bounds.PropagateAll()) return;
                if (bounds.IsComplete)
                {
                    if (bounds.IsConnectedSolution()) solutions.Add((int[])bounds.Lo.Clone());
                    return;
                }
                var link = -1;
                for (var k = 0; k < bounds.Lo.Length; k++)
                    if (bounds.Lo[k] < bounds.Hi[k] && (link < 0 || bounds.Hi[k] - bounds.Lo[k] < bounds.Hi[link] - bounds.Lo[link]))
                        link = k;
                for (var v = bounds.Hi[link]; v >= bounds.Lo[link] && solutions.Count < limit; v--)
                {
                    var next = bounds.Clone();
                    next.Lo[link] = next.Hi[link] = v;
                    Search(next);
                }
            }
        }
    }

    /// <summary>
    /// Sinh đề: bắt đầu từ một đảo, lần lượt mọc đảo mới theo một hướng ngẫu nhiên và nối bằng 1-2 cầu
    /// (cầu không cắt cầu cũ, đảo không sát đảo khác); thêm vài cầu phụ để có vòng; số trên đảo = tổng cầu.
    /// Chỉ giữ đề có đúng một lời giải.
    /// </summary>
    public static class IslesGenerator
    {
        public static IslesLevel Generate(int size, int seed)
        {
            var rng = new SeededRandom(seed);
            var target = Math.Max(4, size * size / 4);
            for (var attempt = 0; attempt < 400; attempt++)
            {
                var level = TryBuild(size, seed, target, rng);
                if (level == null) continue;
                if (IslesSolver.FindSolutions(level, 2).Count == 1) return level;
            }
            throw new InvalidOperationException($"Không sinh được đề Isles {size}x{size} với seed {seed}.");
        }

        private static IslesLevel TryBuild(int size, int seed, int target, SeededRandom rng)
        {
            var kind = new int[size * size]; // 0 trống, 1 đảo, 2 đường cầu
            var islands = new List<int>();
            var bridges = new Dictionary<(int, int), int>();
            var first = rng.Next(size * size);
            kind[first] = 1;
            islands.Add(first);

            for (var tries = 0; tries < target * 60 && islands.Count < target; tries++)
            {
                var from = islands[rng.Next(islands.Count)];
                var dir = rng.Next(4);
                var length = 2 + rng.Next(Math.Max(1, size - 2));
                int dr = dir == 0 ? -1 : dir == 2 ? 1 : 0, dc = dir == 1 ? 1 : dir == 3 ? -1 : 0;
                int r = from / size + dr * length, c = from % size + dc * length;
                if (r < 0 || r >= size || c < 0 || c >= size) continue;
                var to = r * size + c;
                if (kind[to] != 0 || TouchesIsland(kind, to, size)) continue;

                var path = new List<int>();
                var clear = true;
                for (var s = 1; s < length && clear; s++)
                {
                    var cell = (from / size + dr * s) * size + from % size + dc * s;
                    if (kind[cell] != 0) clear = false;
                    path.Add(cell);
                }
                if (!clear) continue;

                kind[to] = 1;
                foreach (var cell in path) kind[cell] = 2;
                islands.Add(to);
                bridges[(Math.Min(from, to), Math.Max(from, to))] = rng.Next(3) == 0 ? 2 : 1;
            }
            if (islands.Count < Math.Max(3, target * 2 / 3)) return null;

            islands.Sort();
            var (linkA, linkB) = IslesLevel.FindLinks(size, islands.ToArray());
            var level = new IslesLevel
            {
                Size = size,
                Seed = seed,
                Islands = islands.ToArray(),
                LinkA = linkA,
                LinkB = linkB,
            };
            var solution = new int[level.LinkCount];
            for (var k = 0; k < level.LinkCount; k++)
            {
                var key = (level.Islands[linkA[k]], level.Islands[linkB[k]]);
                if (bridges.TryGetValue(key, out var count)) solution[k] = count;
            }
            if (solution.Count(v => v > 0) != bridges.Count) return null; // cầu dự định không nằm trên đường nối (không nên xảy ra)

            // Cầu phụ: thêm ở vài đường nối chưa có cầu và không cắt cầu nào, tạo vòng cho đề thêm thú vị.
            foreach (var k in rng.Shuffled(level.LinkCount))
            {
                if (solution[k] > 0 || rng.Next(3) != 0) continue;
                if (level.Crossings(k).Any(x => solution[x] > 0)) continue;
                solution[k] = 1 + rng.Next(2);
            }

            level.Solution = solution;
            level.Numbers = new int[level.Islands.Length];
            for (var k = 0; k < solution.Length; k++)
            {
                level.Numbers[linkA[k]] += solution[k];
                level.Numbers[linkB[k]] += solution[k];
            }
            return level;
        }

        private static bool TouchesIsland(int[] kind, int cell, int size)
        {
            int r = cell / size, c = cell % size;
            return (r > 0 && kind[cell - size] == 1) || (r < size - 1 && kind[cell + size] == 1)
                   || (c > 0 && kind[cell - 1] == 1) || (c < size - 1 && kind[cell + 1] == 1);
        }
    }
}
