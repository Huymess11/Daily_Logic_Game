using DailyLogic.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Các bước suy luận cho Stars, xếp từ dễ tới khó. Trả về bước đầu tiên tìm được.
    /// Mọi bước chỉ dựa vào luật và những gì đã có trên bàn, không nhìn lời giải.
    /// </summary>
    public static class StarsTactics
    {
        private const int Cross = (int)TileState.Cross;
        private const int Star = (int)TileState.Star;

        private sealed class Unit
        {
            public string Name;
            public int Kind;   // 0 = hàng, 1 = cột, 2 = vùng
            public int Key;
            public int[] Cells;
        }

        // Thuộc tính (không phải static readonly) để đổi ngôn ngữ thì chữ đổi theo.
        private static string[] KindSingular => new[] { Loc.T("hàng"), Loc.T("cột"), Loc.T("vùng") };

        public static TacticHint Find(StarsLevel level, IReadOnlyList<TileState> s)
        {
            var stars = Enumerable.Range(0, s.Count).Where(i => s[i] == TileState.Star).ToList();
            var units = BuildUnits(level);

            bool HasStar(Unit u) => u.Cells.Any(i => s[i] == TileState.Star);
            bool IsOpen(int i) => s[i] == TileState.Empty && !stars.Any(st => StarsRules.Clash(level, st, i));
            int[] Open(Unit u) => u.Cells.Where(IsOpen).ToArray();
            int KeyOf(int cell, int kind) => kind == 0 ? level.Row(cell) : kind == 1 ? level.Col(cell) : level.RegionAt(cell);

            // 1. Quanh một ngôi sao: mọi ô bị sao chặn là X.
            foreach (var star in stars)
            {
                var blocked = StarsRules.BlockedBy(level, star).Where(i => s[i] == TileState.Empty).ToArray();
                if (blocked.Length == 0) continue;
                return new TacticHint(Loc.T("Quanh một ngôi sao"),
                    Loc.T("Mỗi hàng, cột và vùng chỉ có một sao, và hai sao không được chạm nhau. ") +
                    Loc.T("Vì vậy mọi ô cùng hàng, cùng cột, cùng vùng hoặc kề bên ngôi sao được tô sáng đều là X."),
                    new[] { star }, Moves(blocked, Cross), difficulty: 1);
            }

            var free = units.Where(u => !HasStar(u)).ToList();

            // 2. Chỉ còn một chỗ trong một hàng/cột/vùng.
            foreach (var u in free.OrderByDescending(u => u.Kind))
            {
                var open = Open(u);
                if (open.Length != 1) continue;
                return new TacticHint(Loc.T("Chỉ còn một chỗ"),
                    Capitalize(Loc.F("{0} được tô sáng chỉ còn đúng một ô có thể đặt sao, nên sao phải ở đó.", u.Name)),
                    u.Cells, Moves(open, Star), difficulty: 1);
            }

            // 3. Nhóm bị giam: k vùng chỉ còn chỗ trong k hàng (hoặc ngược lại) → phần còn lại của k hàng là X.
            var pairs = new[] { (2, 0), (2, 1), (0, 2), (1, 2) };
            for (var k = 1; k <= 3; k++)
            foreach (var (kindA, kindB) in pairs)
            {
                var candidates = free.Where(u => u.Kind == kindA && Open(u).Length > 0).ToList();
                foreach (var group in Combinations(candidates, k))
                {
                    var groupCells = new HashSet<int>(group.SelectMany(u => u.Cells));
                    var keysB = group.SelectMany(Open).Select(c => KeyOf(c, kindB)).Distinct().ToList();
                    if (keysB.Count != k) continue;

                    var targets = Enumerable.Range(0, s.Count)
                        .Where(c => keysB.Contains(KeyOf(c, kindB)) && !groupCells.Contains(c) && IsOpen(c))
                        .ToArray();
                    if (targets.Length == 0) continue;

                    var namesB = string.Join(", ", keysB.OrderBy(x => x).Select(key => UnitName(kindB, key)));
                    var text = k == 1
                        ? Loc.F("Mọi ô còn trống của {0} được tô sáng đều nằm trong {1}. ", group[0].Name, namesB) +
                          Loc.F("Sao của {0} vì vậy phải nằm trong {1}, nên các ô khác của {2} là X.", group[0].Name, namesB, namesB)
                        : Loc.F("{0} {1} được tô sáng chỉ còn chỗ trong {2} {3} ({4}). ", k, KindSingular[kindA], k, KindSingular[kindB], namesB) +
                          Loc.F("Chúng cần đúng {0} sao và sẽ lấp đủ {1} {2} đó, nên các ô khác trong {3} là X.", k, k, KindSingular[kindB], namesB);
                    return new TacticHint(k == 1 ? Loc.T("Bị giam trong một đường") : Loc.F("Nhóm {0} bị giam", k), text,
                        groupCells.ToArray(), Moves(targets, Cross), difficulty: k + 1);
                }
            }

            // 4. Thử đặt sao: nếu sao ở ô này làm một hàng/cột/vùng khác hết chỗ thì ô này là X.
            for (var c = 0; c < s.Count; c++)
            {
                if (!IsOpen(c)) continue;
                foreach (var u in free)
                {
                    if (u.Cells.Contains(c)) continue;
                    var open = Open(u);
                    if (open.Length == 0 || !open.All(o => StarsRules.Clash(level, c, o))) continue;
                    return new TacticHint(Loc.T("Thử đặt sao"),
                        Loc.F("Nếu đặt sao vào ô tô đậm, {0} tô nhạt sẽ không còn ô nào cho sao (mọi ô còn lại của nó đều bị ngôi sao đó chặn). Vì vậy ô tô đậm là X.", u.Name),
                        u.Cells, Moves(new[] { c }, Cross), difficulty: 3);
                }
            }

            return null;
        }

        private static List<Unit> BuildUnits(StarsLevel level)
        {
            var n = level.Size;
            var units = new List<Unit>();
            for (var r = 0; r < n; r++)
                units.Add(new Unit { Kind = 0, Key = r, Name = UnitName(0, r), Cells = Enumerable.Range(0, n).Select(c => level.Index(r, c)).ToArray() });
            for (var c = 0; c < n; c++)
                units.Add(new Unit { Kind = 1, Key = c, Name = UnitName(1, c), Cells = Enumerable.Range(0, n).Select(r => level.Index(r, c)).ToArray() });
            for (var g = 0; g < n; g++)
            {
                var region = g;
                units.Add(new Unit { Kind = 2, Key = g, Name = Loc.T("vùng màu"), Cells = Enumerable.Range(0, n * n).Where(i => level.RegionAt(i) == region).ToArray() });
            }
            return units;
        }

        private static string UnitName(int kind, int key) => kind == 2 ? Loc.T("vùng màu") : $"{KindSingular[kind]} {key + 1}";

        private static (int, int)[] Moves(IEnumerable<int> cells, int value) => cells.Select(c => (c, value)).ToArray();

        private static string Capitalize(string s) => char.ToUpper(s[0]) + s.Substring(1);

        private static IEnumerable<List<T>> Combinations<T>(IReadOnlyList<T> items, int k, int start = 0)
        {
            if (k == 0)
            {
                yield return new List<T>();
                yield break;
            }
            for (var i = start; i <= items.Count - k; i++)
            foreach (var rest in Combinations(items, k - 1, i + 1))
            {
                rest.Insert(0, items[i]);
                yield return rest;
            }
        }
    }
}
