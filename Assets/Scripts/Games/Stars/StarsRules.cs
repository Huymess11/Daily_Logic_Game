using System;
using System.Collections.Generic;

namespace DailyLogic.Games.Stars
{
    /// <summary>Kiểm tra luật trên trạng thái người chơi đang có. C# thuần, không phụ thuộc Unity.</summary>
    public static class StarsRules
    {
        /// <summary>Trả về mảng đánh dấu các ô sao đang vi phạm luật.</summary>
        public static bool[] FindConflicts(StarsLevel level, IReadOnlyList<TileState> states)
        {
            var conflicts = new bool[states.Count];
            var stars = new List<int>();
            for (var i = 0; i < states.Count; i++)
                if (states[i] == TileState.Star) stars.Add(i);

            for (var a = 0; a < stars.Count; a++)
            for (var b = a + 1; b < stars.Count; b++)
            {
                if (!Clash(level, stars[a], stars[b])) continue;
                conflicts[stars[a]] = true;
                conflicts[stars[b]] = true;
            }
            return conflicts;
        }

        /// <summary>Hai ngôi sao có phạm luật với nhau không.</summary>
        public static bool Clash(StarsLevel level, int a, int b)
        {
            int ra = level.Row(a), ca = level.Col(a), rb = level.Row(b), cb = level.Col(b);
            return ra == rb
                   || ca == cb
                   || level.RegionAt(a) == level.RegionAt(b)
                   || (Math.Abs(ra - rb) <= 1 && Math.Abs(ca - cb) <= 1);
        }

        /// <summary>Đã giải xong: đủ Size ngôi sao và không cặp nào phạm luật.</summary>
        public static bool IsSolved(StarsLevel level, IReadOnlyList<TileState> states)
        {
            var count = 0;
            foreach (var s in states)
                if (s == TileState.Star) count++;
            if (count != level.Size) return false;

            foreach (var c in FindConflicts(level, states))
                if (c) return false;
            return true;
        }

        /// <summary>Các ô bị một ngôi sao "chặn": cùng hàng, cột, vùng hoặc kề bên. Dùng cho tự đánh X.</summary>
        public static IEnumerable<int> BlockedBy(StarsLevel level, int star)
        {
            for (var i = 0; i < level.Size * level.Size; i++)
                if (i != star && Clash(level, star, i))
                    yield return i;
        }
    }
}
