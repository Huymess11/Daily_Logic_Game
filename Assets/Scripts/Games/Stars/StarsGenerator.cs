using System;
using System.Collections.Generic;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Sinh đề có đúng một lời giải, tất định theo seed (cùng seed → cùng đề trên mọi máy).
    /// Các bước:
    /// 1. Đặt ngẫu nhiên Size ngôi sao hợp lệ (mỗi hàng/cột một sao, không chạm nhau) — đây là lời giải.
    /// 2. Mỗi sao làm "hạt giống" của một vùng; các vùng lan dần ra cho tới khi phủ kín lưới.
    /// 3. Nếu solver tìm ra lời giải thứ hai, chuyển một ô của lời giải đó sang vùng bên cạnh
    ///    để phá nó, lặp lại tới khi lời giải là duy nhất.
    /// </summary>
    public static class StarsGenerator
    {
        public static StarsLevel Generate(int size, int seed, int maxAttempts = 500)
        {
            if (size < 5) throw new ArgumentOutOfRangeException(nameof(size), "Lưới nhỏ hơn 5 không có lời giải.");
            var rng = new SeededRandom(seed);
            for (var attempt = 0; attempt < maxAttempts; attempt++)
            {
                var cols = PlaceStars(size, rng);
                var regions = GrowRegions(size, cols, rng);
                if (MakeUnique(size, cols, regions, rng))
                    return new StarsLevel { Size = size, Seed = seed, Regions = regions, SolutionColumns = cols };
            }
            throw new InvalidOperationException($"Không sinh được đề {size}x{size} với seed {seed}.");
        }

        private static int[] PlaceStars(int size, SeededRandom rng)
        {
            var cols = new int[size];
            var used = new bool[size];
            if (!Place(0)) throw new InvalidOperationException("Không đặt được sao.");
            return cols;

            bool Place(int row)
            {
                if (row == size) return true;
                foreach (var c in rng.Shuffled(size))
                {
                    if (used[c] || (row > 0 && Math.Abs(c - cols[row - 1]) <= 1)) continue;
                    used[c] = true;
                    cols[row] = c;
                    if (Place(row + 1)) return true;
                    used[c] = false;
                }
                return false;
            }
        }

        private static int[] GrowRegions(int size, int[] cols, SeededRandom rng)
        {
            var regions = new int[size * size];
            for (var i = 0; i < regions.Length; i++) regions[i] = -1;

            var growable = new List<int>();
            for (var r = 0; r < size; r++)
            {
                var cell = r * size + cols[r];
                regions[cell] = r;
                growable.Add(cell);
            }

            var remaining = size * size - size;
            var neighbours = new List<int>(4);
            while (remaining > 0)
            {
                var k = rng.Next(growable.Count);
                var cell = growable[k];
                neighbours.Clear();
                foreach (var n in Neighbours(size, cell))
                    if (regions[n] < 0) neighbours.Add(n);

                if (neighbours.Count == 0)
                {
                    // Ô này không lan được nữa: bỏ khỏi danh sách (đổi chỗ với phần tử cuối cho nhanh).
                    growable[k] = growable[^1];
                    growable.RemoveAt(growable.Count - 1);
                    continue;
                }

                var target = neighbours[rng.Next(neighbours.Count)];
                regions[target] = regions[cell];
                growable.Add(target);
                remaining--;
            }
            return regions;
        }

        private static bool MakeUnique(int size, int[] cols, int[] regions, SeededRandom rng)
        {
            for (var iteration = 0; iteration < size * size * 2; iteration++)
            {
                var solutions = StarsSolver.FindSolutions(size, regions, 2);
                if (solutions.Count == 1) return true;

                var other = Same(solutions[0], cols) ? solutions[1] : solutions[0];
                var moved = false;
                foreach (var row in rng.Shuffled(size))
                {
                    if (other[row] == cols[row]) continue;
                    // Ô này là sao của lời giải "lạ" nhưng không phải sao của lời giải gốc,
                    // nên đổi vùng của nó không làm hỏng lời giải gốc.
                    if (TryMoveToNeighbourRegion(size, regions, row * size + other[row], rng))
                    {
                        moved = true;
                        break;
                    }
                }
                if (!moved) return false;
            }
            return false;
        }

        private static bool TryMoveToNeighbourRegion(int size, int[] regions, int cell, SeededRandom rng)
        {
            var original = regions[cell];
            var candidates = new List<int>();
            foreach (var n in Neighbours(size, cell))
                if (regions[n] != original && !candidates.Contains(regions[n]))
                    candidates.Add(regions[n]);

            foreach (var i in rng.Shuffled(candidates.Count))
            {
                regions[cell] = candidates[i];
                if (IsConnected(size, regions, original)) return true;
            }
            regions[cell] = original;
            return false;
        }

        /// <summary>Vùng còn liền một khối (đi 4 hướng) hay đã bị cắt đôi.</summary>
        private static bool IsConnected(int size, int[] regions, int region)
        {
            var start = Array.IndexOf(regions, region);
            if (start < 0) return false;
            var total = 0;
            foreach (var r in regions)
                if (r == region) total++;

            var seen = new HashSet<int> { start };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
                foreach (var n in Neighbours(size, queue.Dequeue()))
                    if (regions[n] == region && seen.Add(n))
                        queue.Enqueue(n);
            return seen.Count == total;
        }

        private static IEnumerable<int> Neighbours(int size, int cell)
        {
            int r = cell / size, c = cell % size;
            if (r > 0) yield return cell - size;
            if (r < size - 1) yield return cell + size;
            if (c > 0) yield return cell - 1;
            if (c < size - 1) yield return cell + 1;
        }

        private static bool Same(int[] a, int[] b)
        {
            for (var i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }
    }
}
