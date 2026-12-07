using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games.Slide
{
    /// <summary>
    /// Đề Slide (thể loại "rút mũi tên"): lưới có các mũi tên (mỗi mũi tên là một dải ô liền, đầu ở ô cuối).
    /// Chạm một mũi tên để nó trượt ra khỏi lưới theo hướng đầu, chỉ khi đường thẳng phía trước đầu không vướng mũi tên khác.
    /// Mục tiêu: rút hết mũi tên.
    /// </summary>
    [Serializable]
    public sealed class SlideLevel
    {
        public int Size;
        public int Seed;

        /// <summary>Ô của mọi mũi tên nối liền nhau; mũi tên k chiếm Cells[Start[k] .. Start[k+1]-1], ô cuối là đầu.</summary>
        public int[] Cells;
        public int[] Start;

        /// <summary>Hướng đầu mũi tên: 0 lên, 1 phải, 2 xuống, 3 trái.</summary>
        public int[] Direction;

        /// <summary>Một thứ tự rút hợp lệ (để kiểm tra và gợi ý dự phòng).</summary>
        public int[] Order;

        public int Count => Direction.Length;

        public IEnumerable<int> CellsOf(int arrow)
        {
            var end = arrow + 1 < Count ? Start[arrow + 1] : Cells.Length;
            for (var i = Start[arrow]; i < end; i++) yield return Cells[i];
        }

        public int Head(int arrow) => (arrow + 1 < Count ? Cells[Start[arrow + 1] - 1] : Cells[Cells.Length - 1]);

        /// <summary>Các ô trên đường thẳng từ đầu mũi tên ra tới mép lưới.</summary>
        public IEnumerable<int> Ray(int arrow)
        {
            var cell = Head(arrow);
            while (true)
            {
                cell = SlideRules.Step(cell, Direction[arrow], Size);
                if (cell < 0) yield break;
                yield return cell;
            }
        }
    }

    public static class SlideRules
    {
        public static int Step(int cell, int dir, int size)
        {
            int r = cell / size, c = cell % size;
            return dir switch
            {
                0 => r > 0 ? cell - size : -1,
                1 => c < size - 1 ? cell + 1 : -1,
                2 => r < size - 1 ? cell + size : -1,
                _ => c > 0 ? cell - 1 : -1,
            };
        }

        /// <summary>Mũi tên rút được: các ô phía trước đầu không thuộc mũi tên nào còn trên bảng.</summary>
        public static bool IsFree(SlideLevel level, int arrow, int[] owner, bool[] removed) =>
            level.Ray(arrow).All(cell => owner[cell] < 0 || removed[owner[cell]]);

        public static int[] Owners(SlideLevel level)
        {
            var owner = Enumerable.Repeat(-1, level.Size * level.Size).ToArray();
            for (var k = 0; k < level.Count; k++)
                foreach (var cell in level.CellsOf(k))
                    owner[cell] = k;
            return owner;
        }
    }

    /// <summary>
    /// Sinh đề theo thứ tự ngược: mũi tên đặt sau là mũi tên rút trước, nên đường trước đầu của nó chỉ cần
    /// tránh các mũi tên đã đặt. Mỗi mũi tên là một dải ô ngẫu nhiên (thẳng hoặc gấp khúc), đầu theo hướng đoạn cuối.
    /// </summary>
    public static class SlideGenerator
    {
        public static SlideLevel Generate(int size, int seed, int maxLength)
        {
            var rng = new SeededRandom(seed);
            var n = size * size;
            var owner = Enumerable.Repeat(-1, n).ToArray();
            var arrows = new List<(List<int> cells, int dir)>();

            for (var tries = 0; tries < n * 40 && owner.Count(o => o < 0) > n / 8; tries++)
            {
                var free = Enumerable.Range(0, n).Where(i => owner[i] < 0).ToList();
                var cells = new List<int> { free[rng.Next(free.Count)] };
                var length = 2 + rng.Next(Math.Max(1, maxLength - 1));
                var lastDir = -1;
                while (cells.Count < length)
                {
                    // Ưu tiên đi thẳng tiếp để mũi tên không quá rối.
                    var dirs = Enumerable.Range(0, 4).OrderBy(d => d == lastDir && rng.Next(3) > 0 ? -1 : rng.Next(4)).ToList();
                    var moved = false;
                    foreach (var d in dirs)
                    {
                        var next = SlideRules.Step(cells[cells.Count - 1], d, size);
                        if (next < 0 || owner[next] >= 0 || cells.Contains(next)) continue;
                        cells.Add(next);
                        lastDir = d;
                        moved = true;
                        break;
                    }
                    if (!moved) break;
                }
                if (cells.Count < 2) continue;

                // Đầu theo hướng đoạn cuối; đường trước đầu không được vướng mũi tên đã đặt (cũng không vướng chính nó).
                var dir = lastDir;
                var head = cells[cells.Count - 1];
                var clear = true;
                for (var cell = SlideRules.Step(head, dir, size); cell >= 0 && clear; cell = SlideRules.Step(cell, dir, size))
                    if (owner[cell] >= 0 || cells.Contains(cell)) clear = false;
                if (!clear) continue;

                foreach (var cell in cells) owner[cell] = arrows.Count;
                arrows.Add((cells, dir));
            }

            // Mũi tên đặt sau rút trước: đảo thứ tự để thứ tự rút hợp lệ là 0, 1, 2, ...
            arrows.Reverse();
            var level = new SlideLevel
            {
                Size = size,
                Seed = seed,
                Cells = arrows.SelectMany(a => a.cells).ToArray(),
                Start = new int[arrows.Count],
                Direction = arrows.Select(a => a.dir).ToArray(),
                Order = Enumerable.Range(0, arrows.Count).ToArray(),
            };
            var offset = 0;
            for (var k = 0; k < arrows.Count; k++)
            {
                level.Start[k] = offset;
                offset += arrows[k].cells.Count;
            }
            return level;
        }
    }
}
