using System;
using System.Collections.Generic;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Giải bằng quay lui theo từng hàng. Vì mỗi hàng chỉ có 1 sao,
    /// điều kiện "không chạm" chỉ cần so với sao của hàng ngay trên.
    /// </summary>
    public static class StarsSolver
    {
        /// <summary>Tìm tối đa <paramref name="limit"/> lời giải (đủ để biết đề có duy nhất một lời giải hay không).</summary>
        public static List<int[]> FindSolutions(int size, int[] regions, int limit = 2)
        {
            if (size > 31) throw new ArgumentOutOfRangeException(nameof(size));
            var results = new List<int[]>();
            var cols = new int[size];
            Search(0, 0, 0, -10);
            return results;

            void Search(int row, int usedCols, int usedRegions, int prevCol)
            {
                if (results.Count >= limit) return;
                if (row == size)
                {
                    results.Add((int[])cols.Clone());
                    return;
                }
                for (var c = 0; c < size; c++)
                {
                    if ((usedCols & (1 << c)) != 0) continue;
                    if (Math.Abs(c - prevCol) <= 1) continue;
                    var region = regions[row * size + c];
                    if ((usedRegions & (1 << region)) != 0) continue;
                    cols[row] = c;
                    Search(row + 1, usedCols | (1 << c), usedRegions | (1 << region), c);
                }
            }
        }

        public static int CountSolutions(int size, int[] regions, int limit = 2) =>
            FindSolutions(size, regions, limit).Count;
    }
}
