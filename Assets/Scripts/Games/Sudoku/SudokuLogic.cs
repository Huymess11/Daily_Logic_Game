using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Sudoku
{
    /// <summary>Đề Sudoku 9×9: Givens[i] = số cho sẵn (0 = ô trống), Solution[i] = số đúng.</summary>
    [Serializable]
    public sealed class SudokuLevel
    {
        public const int Size = 9;
        public int Seed;
        public int[] Givens;
        public int[] Solution;

        public int ClueCount => Givens.Count(v => v != 0);
    }

    public static class SudokuRules
    {
        /// <summary>20 ô cùng hàng, cùng cột hoặc cùng khối 3×3 với một ô.</summary>
        public static readonly int[][] Peers = Enumerable.Range(0, 81).Select(i =>
            Enumerable.Range(0, 81).Where(j => j != i && (Row(i) == Row(j) || Col(i) == Col(j) || Box(i) == Box(j))).ToArray()).ToArray();

        /// <summary>27 nhóm: 9 hàng, 9 cột, 9 khối.</summary>
        public static readonly int[][] Units = Enumerable.Range(0, 9).Select(r => Enumerable.Range(0, 9).Select(c => r * 9 + c).ToArray())
            .Concat(Enumerable.Range(0, 9).Select(c => Enumerable.Range(0, 9).Select(r => r * 9 + c).ToArray()))
            .Concat(Enumerable.Range(0, 9).Select(b => Enumerable.Range(0, 81).Where(i => Box(i) == b).ToArray()))
            .ToArray();

        public static int Row(int i) => i / 9;
        public static int Col(int i) => i % 9;
        public static int Box(int i) => i / 27 * 3 + i % 9 / 3;

        /// <summary>Các số còn đặt được ở ô (bitmask bit 1..9), theo các số đã có.</summary>
        public static int Candidates(IReadOnlyList<int> grid, int cell)
        {
            if (grid[cell] != 0) return 0;
            var mask = 0x3FE;
            foreach (var p in Peers[cell])
                if (grid[p] != 0) mask &= ~(1 << grid[p]);
            return mask;
        }

        public static int BitCount(int v)
        {
            var n = 0;
            for (; v != 0; v &= v - 1) n++;
            return n;
        }

        public static int OnlyDigit(int mask)
        {
            for (var d = 1; d <= 9; d++)
                if (mask == 1 << d) return d;
            return 0;
        }
    }

    /// <summary>Bộ giải quay lui chọn ô ít khả năng nhất; đếm tối đa <c>limit</c> lời giải.</summary>
    public static class SudokuSolver
    {
        public static int CountSolutions(int[] grid, int limit, int[] firstSolution = null)
        {
            var work = (int[])grid.Clone();
            var count = 0;
            Search();
            return count;

            void Search()
            {
                if (count >= limit) return;
                var best = -1;
                var bestMask = 0;
                var bestCount = 10;
                for (var i = 0; i < 81; i++)
                {
                    if (work[i] != 0) continue;
                    var mask = SudokuRules.Candidates(work, i);
                    var n = SudokuRules.BitCount(mask);
                    if (n == 0) return;
                    if (n >= bestCount) continue;
                    best = i;
                    bestMask = mask;
                    bestCount = n;
                    if (n == 1) break;
                }
                if (best < 0)
                {
                    if (count == 0 && firstSolution != null) Array.Copy(work, firstSolution, 81);
                    count++;
                    return;
                }
                for (var d = 1; d <= 9 && count < limit; d++)
                {
                    if ((bestMask & (1 << d)) == 0) continue;
                    work[best] = d;
                    Search();
                    work[best] = 0;
                }
            }
        }
    }

    /// <summary>
    /// Sinh đề: điền ngẫu nhiên một lưới đầy đủ hợp lệ, rồi bỏ dần từng cặp ô đối xứng qua tâm
    /// miễn đề vẫn có đúng một lời giải, tới khi còn khoảng <c>targetClues</c> số.
    /// </summary>
    public static class SudokuGenerator
    {
        public static SudokuLevel Generate(int seed, int targetClues)
        {
            var rng = new SeededRandom(seed);
            var solution = new int[81];
            Fill(solution, 0, rng);
            var givens = (int[])solution.Clone();

            var clues = 81;
            foreach (var cell in rng.Shuffled(81))
            {
                if (clues <= targetClues) break;
                var mirror = 80 - cell;
                if (givens[cell] == 0) continue;
                var saved = (givens[cell], givens[mirror]);
                givens[cell] = givens[mirror] = 0;
                if (SudokuSolver.CountSolutions(givens, 2) == 1)
                {
                    clues -= cell == mirror ? 1 : 2;
                    continue;
                }
                (givens[cell], givens[mirror]) = saved;
            }
            return new SudokuLevel { Seed = seed, Givens = givens, Solution = solution };
        }

        private static bool Fill(int[] grid, int cell, SeededRandom rng)
        {
            if (cell == 81) return true;
            var mask = SudokuRules.Candidates(grid, cell);
            foreach (var k in rng.Shuffled(9))
            {
                var d = k + 1;
                if ((mask & (1 << d)) == 0) continue;
                grid[cell] = d;
                if (Fill(grid, cell + 1, rng)) return true;
            }
            grid[cell] = 0;
            return false;
        }
    }
}
