using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Tetra
{
    /// <summary>
    /// Đề Tetra (thể loại LITS): lưới chia vùng; mỗi vùng tô đúng một khối 4 ô liền (hình L, I, T hoặc S).
    /// Mọi ô tô liền thành một khối, không có ô vuông 2×2 tô kín, và hai khối cùng hình không được sát cạnh nhau.
    /// </summary>
    [Serializable]
    public sealed class TetraLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Vùng của từng ô (0..số vùng - 1).</summary>
        public int[] Regions;

        /// <summary>Lời giải: ô nào được tô.</summary>
        public bool[] Solution;

        public int RegionCount => _regionCount ??= Regions.Max() + 1;

        [NonSerialized] private int? _regionCount;

        [NonSerialized] private List<int>[] _cells;

        public IReadOnlyList<int> CellsOf(int region)
        {
            if (_cells == null)
            {
                _cells = Enumerable.Range(0, RegionCount).Select(_ => new List<int>()).ToArray();
                for (var i = 0; i < Regions.Length; i++) _cells[Regions[i]].Add(i);
            }
            return _cells[region];
        }
    }

    public enum TetraCell
    {
        Empty = 0,
        Shaded = 1,
        Cross = 2,
    }

    public enum TetraShape
    {
        L,
        I,
        T,
        S,
    }

    /// <summary>Một cách đặt khối 4 ô: các ô (đã sắp) và loại hình (xoay/lật vẫn tính cùng loại).</summary>
    public sealed class Placement
    {
        public readonly int[] Cells;
        public readonly TetraShape Shape;

        public Placement(int[] cells, TetraShape shape)
        {
            Cells = cells;
            Shape = shape;
        }

        public bool Contains(int cell) => Array.IndexOf(Cells, cell) >= 0;
    }

    public static class Tetromino
    {
        /// <summary>18 khối 4 ô cố định (đã xoay/lật, bỏ khối vuông O vì nó luôn tạo ô 2×2).</summary>
        public static readonly IReadOnlyList<(int dr, int dc)[]> Fixed = BuildFixed();

        private static List<(int dr, int dc)[]> BuildFixed()
        {
            var shapes = new HashSet<string>();
            var result = new List<(int, int)[]>();
            var frontier = new List<List<(int r, int c)>> { new() { (0, 0) } };
            for (var size = 1; size < 4; size++)
            {
                var next = new List<List<(int r, int c)>>();
                foreach (var piece in frontier)
                foreach (var (r, c) in piece)
                foreach (var (dr, dc) in new[] { (0, 1), (1, 0), (0, -1), (-1, 0) })
                {
                    var cell = (r + dr, c + dc);
                    if (piece.Contains(cell)) continue;
                    var grown = new List<(int r, int c)>(piece) { cell };
                    next.Add(grown);
                }
                frontier = next;
            }
            foreach (var piece in frontier)
            {
                int minR = piece.Min(p => p.r), minC = piece.Min(p => p.c);
                var norm = piece.Select(p => (p.r - minR, p.c - minC)).OrderBy(p => p).ToArray();
                var key = string.Join(";", norm);
                if (!shapes.Add(key)) continue;
                if (Classify(norm) == null) continue; // khối vuông O
                result.Add(norm);
            }
            return result;
        }

        /// <summary>Loại hình của khối (null nếu là khối vuông O).</summary>
        public static TetraShape? Classify(IReadOnlyList<(int r, int c)> cells)
        {
            var rows = cells.Select(p => p.r).Distinct().Count();
            var cols = cells.Select(p => p.c).Distinct().Count();
            if (rows == 1 || cols == 1) return TetraShape.I;
            if (rows == 2 && cols == 2) return null;
            var degrees = cells.Select(p => cells.Count(q => Math.Abs(q.r - p.r) + Math.Abs(q.c - p.c) == 1)).ToList();
            if (degrees.Contains(3)) return TetraShape.T;
            // L có 3 ô thẳng hàng; S thì không.
            var line3 = cells.GroupBy(p => p.r).Any(g => g.Count() == 3) || cells.GroupBy(p => p.c).Any(g => g.Count() == 3);
            return line3 ? TetraShape.L : TetraShape.S;
        }

        /// <summary>Mọi cách đặt khối 4 ô nằm trọn trong vùng.</summary>
        public static List<Placement> PlacementsIn(TetraLevel level, int region, bool includeUnassigned = false)
        {
            var size = level.Size;
            var regionCells = includeUnassigned || level.Regions.Contains(-1)
                ? Enumerable.Range(0, level.Regions.Length).Where(i => level.Regions[i] == region).ToList()
                : level.CellsOf(region).ToList();
            var inRegion = new HashSet<int>(regionCells);
            var seen = new HashSet<int>();
            var result = new List<Placement>();
            // Góc khung bao của khối có thể nằm ngoài vùng (ví dụ hình S), nên dời khung qua mọi vị trí phủ được vùng.
            foreach (var anchor in regionCells)
            foreach (var shape in Fixed)
            foreach (var pivot in shape)
            {
                int r0 = anchor / size - pivot.dr, c0 = anchor % size - pivot.dc;
                var cells = new int[4];
                var ok = true;
                for (var k = 0; k < 4 && ok; k++)
                {
                    int r = r0 + shape[k].dr, c = c0 + shape[k].dc;
                    ok = r >= 0 && r < size && c >= 0 && c < size && inRegion.Contains(r * size + c);
                    if (ok) cells[k] = r * size + c;
                }
                if (!ok) continue;
                Array.Sort(cells);
                if (!seen.Add(cells[0] | cells[1] << 8 | cells[2] << 16 | cells[3] << 24)) continue; // ô < 256
                result.Add(new Placement(cells, Classify(shape.Select(p => (p.dr, p.dc)).ToArray()).Value));
            }
            return result;
        }

        public static bool Adjacent(int a, int b, int size) =>
            (a / size == b / size && Math.Abs(a - b) == 1) || Math.Abs(a - b) == size;

        /// <summary>Ô (r, c) là góc trên trái của một ô vuông 2×2 tô kín.</summary>
        public static bool HasSquare(Func<int, bool> shaded, int size)
        {
            for (var r = 0; r < size - 1; r++)
            for (var c = 0; c < size - 1; c++)
            {
                var i = r * size + c;
                if (shaded(i) && shaded(i + 1) && shaded(i + size) && shaded(i + size + 1)) return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Bộ giải: mỗi vùng chọn một cách đặt; kiểm tra ô 2×2, khối cùng hình sát nhau, và còn khả năng liền khối.
    /// </summary>
    public static class TetraSolver
    {
        /// <summary>
        /// Đếm lời giải (tối đa <paramref name="limit"/>): ở mỗi nút lan truyền bằng bộ suy luận bậc 1-3,
        /// rồi rẽ nhánh ở vùng còn ít cách đặt nhất. Lá được kiểm tra đủ luật.
        /// </summary>
        public static List<bool[]> FindSolutions(TetraLevel level, int limit)
        {
            var solutions = new List<bool[]>();
            var root = new TetraDeduction.Knowledge
            {
                Level = level,
                Cells = new TetraCell[level.Size * level.Size],
                Alive = Enumerable.Range(0, level.RegionCount).Select(r => Tetromino.PlacementsIn(level, r)).ToArray(),
            };
            Search(root);
            return solutions;

            void Search(TetraDeduction.Knowledge k)
            {
                if (solutions.Count >= limit || !k.PropagateAll()) return;
                var branch = -1;
                for (var r = 0; r < k.Alive.Length; r++)
                    if (k.Alive[r].Count > 1 && (branch < 0 || k.Alive[r].Count < k.Alive[branch].Count)) branch = r;
                if (branch < 0)
                {
                    var shaded = new bool[k.Cells.Length];
                    for (var r = 0; r < k.Alive.Length; r++)
                        foreach (var cell in k.Alive[r][0].Cells) shaded[cell] = true;
                    if (IsValid(level, shaded, k.Alive.Select(a => a[0]).ToArray())) solutions.Add(shaded);
                    return;
                }
                foreach (var p in k.Alive[branch].ToList())
                {
                    var next = k.Clone();
                    next.Alive[branch] = new List<Placement> { p };
                    Search(next);
                    if (solutions.Count >= limit) return;
                }
            }
        }

        /// <summary>Kiểm tra đủ luật cho một cách chọn khối ở mọi vùng.</summary>
        private static bool IsValid(TetraLevel level, bool[] shaded, Placement[] chosen)
        {
            var size = level.Size;
            if (Tetromino.HasSquare(i => shaded[i], size) || !Connected(level, shaded, null)) return false;
            for (var i = 0; i < shaded.Length; i++)
            {
                if (!shaded[i]) continue;
                foreach (var n in Neighbors(i, size))
                {
                    int a = level.Regions[i], b = level.Regions[n];
                    if (a != b && shaded[n] && chosen[a].Shape == chosen[b].Shape) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Các ô tô có liền một khối không. Nếu có <paramref name="blocked"/>, được đi qua mọi ô không bị chặn
        /// (kiểm tra "còn có thể liền").
        /// </summary>
        public static bool Connected(TetraLevel level, bool[] shaded, bool[] blocked)
        {
            var size = level.Size;
            var start = Array.IndexOf(shaded, true);
            if (start < 0) return true;
            var seen = new bool[shaded.Length];
            var stack = new Stack<int>();
            stack.Push(start);
            seen[start] = true;
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                foreach (var b in Neighbors(a, size))
                {
                    if (seen[b]) continue;
                    var passable = blocked == null ? shaded[b] : !blocked[b];
                    if (!passable) continue;
                    seen[b] = true;
                    stack.Push(b);
                }
            }
            for (var i = 0; i < shaded.Length; i++)
                if (shaded[i] && !seen[i]) return false;
            return true;
        }

        public static IEnumerable<int> Neighbors(int cell, int size)
        {
            int r = cell / size, c = cell % size;
            if (r > 0) yield return cell - size;
            if (r < size - 1) yield return cell + size;
            if (c > 0) yield return cell - 1;
            if (c < size - 1) yield return cell + 1;
        }
    }

    /// <summary>
    /// Sinh đề: đặt dần các khối 4 ô nối vào khối đã có (không tạo ô 2×2, không để hai khối cùng hình sát nhau),
    /// mỗi khối là hạt giống của một vùng; các ô trống còn lại được chia cho các vùng bằng cách mọc ngẫu nhiên.
    /// Đề nhiều lời giải thì chia vùng lại; vẫn không được thì đặt khối lại từ đầu.
    /// </summary>
    public static class TetraGenerator
    {
        /// <summary>Độ lỏng khi chia vùng: mỗi đề chọn ngẫu nhiên một mức, tạo ra đủ loại độ khó cho các bậc.</summary>
        private static readonly float[] Slacks = { 0f, 0.15f, 0.3f, 0.5f };

        public static TetraLevel Generate(int size, int seed)
        {
            // Một seed hiếm khi không cho đề một lời giải; khi đó chuyển sang seed phụ (vẫn tất định theo seed gốc).
            for (var round = 0; round < 40; round++)
            {
                var level = TryGenerate(size, seed, new SeededRandom(unchecked(seed + round * 7919)));
                if (level != null) return level;
            }
            throw new InvalidOperationException($"Không sinh được đề Tetra {size}x{size} với seed {seed}.");
        }

        private static TetraLevel TryGenerate(int size, int seed, SeededRandom rng)
        {
            // Đề LITS thường tô khoảng 55-60% lưới: mỗi vùng chỉ thêm vài ô trống quanh khối, nên ít cách đặt.
            var pieceCount = Math.Max(3, (int)Math.Round(size * size * 0.145));
            for (var attempt = 0; attempt < 12; attempt++)
            {
                var pieces = PlacePieces(size, pieceCount, rng);
                if (pieces == null) continue;
                var shaded = new bool[size * size];
                foreach (var p in pieces)
                foreach (var cell in p.cells)
                    shaded[cell] = true;

                for (var layout = 0; layout < 2; layout++)
                {
                    var regions = GrowRegions(size, pieces, rng, Slacks[rng.Next(Slacks.Length)]);
                    // Có lời giải lạ thì chuyển một ô mà lời giải lạ tô (lời giải dự định để trống) sang vùng kề bên.
                    for (var repair = 0; repair < 60; repair++)
                    {
                        var level = new TetraLevel { Size = size, Seed = seed, Regions = (int[])regions.Clone(), Solution = shaded };
                        var solutions = TetraSolver.FindSolutions(level, 2);
                        if (solutions.Count == 1) return level;
                        if (solutions.Count == 0) break;
                        var other = solutions.First(x => !x.SequenceEqual(shaded));
                        var moves = Moves(size, regions, Enumerable.Range(0, other.Length).Where(i => other[i] && !shaded[i]).ToList(), rng).Take(1).ToList();
                        if (moves.Count == 0) break;
                        regions[moves[0].cell] = moves[0].target;
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// Đặt lần lượt các khối: mỗi bước liệt kê mọi vị trí hợp lệ (chạm khối đã có, không đè, không tạo ô 2×2,
        /// không sát khối cùng hình) rồi chọn ngẫu nhiên. Ưu tiên vị trí chạm ít ô tô, để mạng khối lan rộng thay vì dồn cục.
        /// </summary>
        private static List<(int[] cells, TetraShape shape)> PlacePieces(int size, int count, SeededRandom rng)
        {
            var shaded = new bool[size * size];
            var owner = Enumerable.Repeat(-1, size * size).ToArray();
            var pieces = new List<(int[] cells, TetraShape shape)>();

            while (pieces.Count < count)
            {
                var options = new List<(int[] cells, TetraShape shape, int touch)>();
                var anchors = pieces.Count == 0
                    ? new List<int> { rng.Next(size * size) }
                    : Enumerable.Range(0, size * size).Where(i => !shaded[i] && TetraSolver.Neighbors(i, size).Any(n => shaded[n])).ToList();
                var seen = new HashSet<int>();
                foreach (var anchor in anchors)
                foreach (var shape in Tetromino.Fixed)
                foreach (var pivot in shape)
                {
                    var cells = new int[4];
                    var ok = true;
                    for (var k = 0; k < 4 && ok; k++)
                    {
                        int r = anchor / size + shape[k].dr - pivot.dr, c = anchor % size + shape[k].dc - pivot.dc;
                        ok = r >= 0 && r < size && c >= 0 && c < size && !shaded[r * size + c];
                        if (ok) cells[k] = r * size + c;
                    }
                    if (!ok) continue;
                    Array.Sort(cells);
                    if (!seen.Add(cells[0] | cells[1] << 8 | cells[2] << 16 | cells[3] << 24)) continue; // ô < 256
                    var kind = Tetromino.Classify(shape).Value;
                    if (cells.Any(cell => TetraSolver.Neighbors(cell, size).Any(n => owner[n] >= 0 && pieces[owner[n]].shape == kind))) continue;
                    if (MakesSquare(shaded, cells, size)) continue;
                    var touch = cells.Sum(cell => TetraSolver.Neighbors(cell, size).Count(n => shaded[n]));
                    options.Add((cells, kind, touch));
                }
                if (options.Count == 0) return null;

                var fewest = options.Min(o => o.touch);
                var pool = options.Where(o => o.touch <= fewest + 1).ToList();
                var pick = pool[rng.Next(pool.Count)];
                foreach (var cell in pick.cells)
                {
                    shaded[cell] = true;
                    owner[cell] = pieces.Count;
                }
                pieces.Add((pick.cells, pick.shape));
            }
            return pieces;
        }

        private static bool MakesSquare(bool[] shaded, int[] cells, int size)
        {
            foreach (var cell in cells)
            {
                int r = cell / size, c = cell % size;
                for (var dr = -1; dr <= 0; dr++)
                for (var dc = -1; dc <= 0; dc++)
                {
                    int rr = r + dr, cc = c + dc;
                    if (rr < 0 || cc < 0 || rr >= size - 1 || cc >= size - 1) continue;
                    var top = rr * size + cc;
                    bool F(int i) => shaded[i] || Array.IndexOf(cells, i) >= 0;
                    if (F(top) && F(top + 1) && F(top + size) && F(top + size + 1)) return true;
                }
            }
            return false;
        }

        /// <summary>Các ô chưa suy ra được khi suy luận (bậc 1-3) từ bàn trống.</summary>
        private static List<int> Unknown(int size, int seed, int[] regions, bool[] shaded)
        {
            var level = new TetraLevel { Size = size, Seed = seed, Regions = regions, Solution = shaded };
            var (value, _, _) = TetraDeduction.Deduce(level, new TetraCell[size * size], allowTrial: false);
            return Enumerable.Range(0, value.Length).Where(i => value[i] == TetraCell.Empty).ToList();
        }

        /// <summary>
        /// Cách bớt mơ hồ: chuyển một ô (trống trong lời giải dự định) sang vùng kề bên. Lời giải dự định vẫn đúng
        /// vì ô đó vẫn trống; vùng cũ phải còn liền và còn đủ 4 ô.
        /// </summary>
        private static IEnumerable<(int cell, int target)> Moves(int size, int[] regions, List<int> cells, SeededRandom rng)
        {
            foreach (var k in rng.Shuffled(cells.Count))
            {
                var cell = cells[k];
                var from = regions[cell];
                var rest = Enumerable.Range(0, regions.Length).Where(i => regions[i] == from && i != cell).ToList();
                if (rest.Count < 4 || !ConnectedCells(rest, size)) continue;
                foreach (var target in TetraSolver.Neighbors(cell, size).Select(n => regions[n]).Where(r => r != from).Distinct())
                    yield return (cell, target);
            }
        }

        private static bool ConnectedCells(List<int> cells, int size)
        {
            var set = new HashSet<int>(cells);
            var seen = new HashSet<int> { cells[0] };
            var stack = new Stack<int>();
            stack.Push(cells[0]);
            while (stack.Count > 0)
                foreach (var n in TetraSolver.Neighbors(stack.Pop(), size))
                    if (set.Contains(n) && seen.Add(n)) stack.Push(n);
            return seen.Count == cells.Count;
        }

        /// <summary>
        /// Chia các ô trống cho các vùng. Mỗi bước, với xác suất <paramref name="slack"/> chọn ngẫu nhiên; còn lại gán ô
        /// cho vùng mà sau khi nhận ô vẫn có ít cách đặt khối nhất — đề vì thế gần như chỉ có một lời giải ngay từ đầu.
        /// slack lớn thì vùng lỏng hơn, đề khó hơn.
        /// </summary>
        private static int[] GrowRegions(int size, List<(int[] cells, TetraShape shape)> pieces, SeededRandom rng, float slack)
        {
            var region = Enumerable.Repeat(-1, size * size).ToArray();
            for (var p = 0; p < pieces.Count; p++)
                foreach (var cell in pieces[p].cells)
                    region[cell] = p;
            while (true)
            {
                var frontier = new List<(int cell, int region)>();
                for (var i = 0; i < region.Length; i++)
                {
                    if (region[i] >= 0) continue;
                    foreach (var n in TetraSolver.Neighbors(i, size))
                        if (region[n] >= 0) frontier.Add((i, region[n]));
                }
                if (frontier.Count == 0) break;
                if (rng.Next(1000) < slack * 1000)
                {
                    var (any, anyOwner) = frontier[rng.Next(frontier.Count)];
                    region[any] = anyOwner;
                    continue;
                }
                var best = (cell: -1, owner: -1);
                var bestCount = int.MaxValue;
                foreach (var k in rng.Shuffled(frontier.Count))
                {
                    var (cell, owner) = frontier[k];
                    region[cell] = owner;
                    var count = Tetromino.PlacementsIn(new TetraLevel { Size = size, Regions = region }, owner, includeUnassigned: false).Count;
                    region[cell] = -1;
                    if (count >= bestCount) continue;
                    best = (cell, owner);
                    bestCount = count;
                }
                region[best.cell] = best.owner;
            }
            return region;
        }
    }

    /// <summary>
    /// Suy luận Tetra theo bậc (không phụ thuộc Unity, dùng chung cho gợi ý và bộ sinh đề):
    /// 1 phần chung/ngoài mọi cách đặt, 2 không 2×2 và không trùng hình, 3 phải liền một khối, 4 thử và loại trừ.
    /// Suy luận xác định được mọi ô từ bàn trống nghĩa là đề có đúng một lời giải và giải được bằng logic.
    /// </summary>
    public static class TetraDeduction
    {
        /// <summary>Trạng thái suy luận: các cách đặt còn khả dĩ của từng vùng và ô đã biết.</summary>
        public sealed class Knowledge
        {
            public TetraLevel Level;
            public TetraCell[] Cells;
            public List<Placement>[] Alive;

            public Knowledge Clone() => new()
            {
                Level = Level,
                Cells = (TetraCell[])Cells.Clone(),
                Alive = Alive.Select(a => new List<Placement>(a)).ToArray(),
            };

            /// <summary>Bỏ cách đặt mâu thuẫn ô đã biết, rồi tô/đánh X theo phần chung. false = có vùng hết cách đặt.</summary>
            public bool Basic(out bool changed)
            {
                changed = false;
                for (var r = 0; r < Alive.Length; r++)
                {
                    var before = Alive[r].Count;
                    var region = Level.CellsOf(r);
                    Alive[r].RemoveAll(p => region.Any(i => (Cells[i] == TetraCell.Shaded) != p.Contains(i) && Cells[i] != TetraCell.Empty));
                    if (Alive[r].Count == 0) return false;
                    changed |= Alive[r].Count != before;
                    foreach (var i in region)
                    {
                        if (Cells[i] != TetraCell.Empty) continue;
                        var inAll = Alive[r].All(p => p.Contains(i));
                        var inNone = Alive[r].All(p => !p.Contains(i));
                        if (!inAll && !inNone) continue;
                        Cells[i] = inAll ? TetraCell.Shaded : TetraCell.Cross;
                        changed = true;
                    }
                }
                return true;
            }

            /// <summary>Bỏ cách đặt tạo ô 2×2 với ô đã tô, hoặc sát một khối cùng hình đã chắc chắn ở vùng khác.</summary>
            public bool SquaresAndShapes()
            {
                var size = Level.Size;
                var changed = false;
                for (var r = 0; r < Alive.Length; r++)
                {
                    var removed = Alive[r].RemoveAll(p =>
                    {
                        if (MakesSquare(p, size)) return true;
                        foreach (var cell in p.Cells)
                        foreach (var n in TetraSolver.Neighbors(cell, size))
                        {
                            var other = Level.Regions[n];
                            if (other == r || Cells[n] != TetraCell.Shaded) continue;
                            if (Alive[other].All(q => q.Shape == p.Shape)) return true;
                        }
                        return false;
                    });
                    changed |= removed > 0;
                }
                return changed;
            }

            /// <summary>Khối này cùng các ô đã tô có tạo ô vuông 2×2 không (chỉ xét các ô vuông chứa ô của khối).</summary>
            private bool MakesSquare(Placement p, int size)
            {
                foreach (var cell in p.Cells)
                {
                    int r = cell / size, c = cell % size;
                    for (var dr = -1; dr <= 0; dr++)
                    for (var dc = -1; dc <= 0; dc++)
                    {
                        int rr = r + dr, cc = c + dc;
                        if (rr < 0 || cc < 0 || rr >= size - 1 || cc >= size - 1) continue;
                        var top = rr * size + cc;
                        if (Filled(top) && Filled(top + 1) && Filled(top + size) && Filled(top + size + 1)) return true;
                    }
                }
                return false;

                bool Filled(int i) => Cells[i] == TetraCell.Shaded || p.Contains(i);
            }

            private bool[] _shaded, _blocked;
            private int[] _stack;

            /// <summary>Bỏ cách đặt làm các ô tô (đã biết + khối này) không thể nối liền qua các ô chưa chắc trống.</summary>
            public bool Connectivity()
            {
                var n = Cells.Length;
                _shaded ??= new bool[n];
                _blocked ??= new bool[n];
                _stack ??= new int[n];
                var changed = false;
                for (var r = 0; r < Alive.Length; r++)
                {
                    if (Alive[r].Count <= 1) continue;
                    var removed = Alive[r].RemoveAll(p =>
                    {
                        for (var i = 0; i < n; i++)
                        {
                            var inP = p.Contains(i);
                            _shaded[i] = Cells[i] == TetraCell.Shaded || inP;
                            _blocked[i] = Cells[i] == TetraCell.Cross || (Level.Regions[i] == r && !inP);
                        }
                        return !Reachable();
                    });
                    changed |= removed > 0;
                }
                return changed;
            }

            /// <summary>Mọi ô tô đi tới nhau được qua các ô không bị chặn.</summary>
            private bool Reachable()
            {
                var size = Level.Size;
                var n = Cells.Length;
                var start = Array.IndexOf(_shaded, true);
                if (start < 0) return true;
                var seen = new bool[n];
                var top = 0;
                _stack[top++] = start;
                seen[start] = true;
                while (top > 0)
                {
                    var a = _stack[--top];
                    int r = a / size, c = a % size;
                    if (r > 0) Visit(a - size);
                    if (r < size - 1) Visit(a + size);
                    if (c > 0) Visit(a - 1);
                    if (c < size - 1) Visit(a + 1);
                }
                for (var i = 0; i < n; i++)
                    if (_shaded[i] && !seen[i]) return false;
                return true;

                void Visit(int b)
                {
                    if (seen[b] || _blocked[b]) return;
                    seen[b] = true;
                    _stack[top++] = b;
                }
            }

            public bool PropagateAll()
            {
                for (var guard = 0; guard < 200; guard++)
                {
                    if (!Basic(out var changed)) return false;
                    if (changed) continue;
                    if (SquaresAndShapes()) continue;
                    if (Connectivity()) continue;
                    return Alive.All(a => a.Count > 0);
                }
                return true;
            }
        }

        /// <param name="allowTrial">false = bỏ bậc 4 (thử và loại trừ), nhanh hơn nhiều; bộ sinh đề dùng chế độ này.</param>
        public static (TetraCell[] value, int[] difficulty, int[] round) Deduce(TetraLevel level, TetraCell[] cells, bool allowTrial = true)
        {
            var k = new Knowledge
            {
                Level = level,
                Cells = (TetraCell[])cells.Clone(),
                Alive = Enumerable.Range(0, level.RegionCount).Select(r => Tetromino.PlacementsIn(level, r)).ToArray(),
            };
            var n = cells.Length;
            var value = new TetraCell[n];
            var difficulty = new int[n];
            var round = new int[n];
            var tag = 1;
            var sweep = 0;

            for (var guard = 0; guard < 1000; guard++)
            {
                if (!k.Basic(out var changed)) break;
                sweep++;
                Mark();
                if (k.Cells.All(c => c != TetraCell.Empty)) break;
                if (changed) continue;
                if (k.SquaresAndShapes()) tag = Math.Max(tag, 2);
                else if (k.Connectivity()) tag = Math.Max(tag, 3);
                else if (allowTrial && Trial(k)) tag = Math.Max(tag, 4);
                else break;
            }
            Mark();
            return (value, difficulty, round);

            void Mark()
            {
                for (var i = 0; i < n; i++)
                {
                    if (cells[i] != TetraCell.Empty || value[i] != TetraCell.Empty || k.Cells[i] == TetraCell.Empty) continue;
                    value[i] = k.Cells[i];
                    difficulty[i] = tag;
                    round[i] = sweep;
                }
            }
        }

        private static bool Trial(Knowledge k)
        {
            foreach (var r in Enumerable.Range(0, k.Alive.Length).Where(r => k.Alive[r].Count > 1).OrderBy(r => k.Alive[r].Count))
            {
                if (k.Alive[r].Count > 12) break;
                var survivors = k.Alive[r].Where(p =>
                {
                    var trial = k.Clone();
                    trial.Alive[r] = new List<Placement> { p };
                    return trial.PropagateAll();
                }).ToList();
                if (survivors.Count == k.Alive[r].Count || survivors.Count == 0) continue;
                k.Alive[r] = survivors;
                return true;
            }
            return false;
        }
    }
}
