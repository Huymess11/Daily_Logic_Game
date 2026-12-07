using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Isles
{
    /// <summary>Số cầu trên một đường nối: 0, 1 hoặc 2 (enum chỉ đặt tên giá trị 0).</summary>
    public enum IslesLink
    {
        None = 0,
    }

    /// <summary>
    /// Bàn Isles: mỗi "ô" của PuzzleBoard là một đường nối giữa hai đảo. Chạm vào khoảng giữa hai đảo
    /// để đổi số cầu 0 → 1 → 2 → 0; kéo từ đảo này sang đảo kia thì chỉ thêm cầu (tối đa 2).
    /// </summary>
    public sealed class IslesBoardModel : PuzzleBoard<IslesLink>
    {
        public IslesLevel Level { get; }

        public IslesBoardModel(IslesLevel level) : base(level.LinkCount) => Level = level;

        public int Bridges(int link) => (int)Cells[link];

        public int IslandSum(int island) => Level.LinksOf(island).Sum(k => (int)Cells[k]);

        public bool IsIslandSatisfied(int island) => IslandSum(island) == Level.Numbers[island];

        /// <summary>Mục tiêu nhỏ: đảo đã đủ số cầu.</summary>
        public override int CompletedGoals => Enumerable.Range(0, Level.Numbers.Length).Count(IsIslandSatisfied);

        public void Cycle(int link)
        {
            if (IsSolved || Frozen) return;
            BeginAction();
            Set(link, (IslesLink)(((int)Cells[link] + 1) % 3));
            EndAction();
        }

        /// <summary>
        /// Kéo từ đảo sang đảo: chỉ thêm cầu (0 → 1 → 2), không bao giờ xóa cầu.
        /// Trả về false nếu đường nối đã đủ 2 cầu (không làm gì) để view báo "chưa được".
        /// </summary>
        public bool AddBridge(int link)
        {
            if (IsSolved || Frozen) return true;
            if ((int)Cells[link] >= 2) return false;
            BeginAction();
            Set(link, (IslesLink)((int)Cells[link] + 1));
            EndAction();
            return true;
        }

        /// <summary>Đường nối giữa hai đảo (-1 nếu hai đảo không nhìn thấy nhau).</summary>
        public int LinkBetween(int a, int b)
        {
            foreach (var k in Level.LinksOf(a))
                if (Level.Other(k, a) == b) return k;
            return -1;
        }

        /// <summary>
        /// Lỗi chắc chắn: hai cầu cắt nhau, đảo có nhiều cầu hơn số, hoặc một nhóm đảo đã đủ số mà tách rời khỏi phần còn lại.
        /// </summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            for (var k = 0; k < Cells.Length; k++)
            {
                if (Cells[k] == IslesLink.None) continue;
                if (Level.Crossings(k).Any(x => Cells[x] != IslesLink.None)) bad[k] = true;
            }
            for (var island = 0; island < Level.Islands.Length; island++)
            {
                if (IslandSum(island) <= Level.Numbers[island]) continue;
                foreach (var k in Level.LinksOf(island))
                    if (Cells[k] != IslesLink.None) bad[k] = true;
            }
            foreach (var group in Groups())
            {
                if (group.Count == Level.Islands.Length || !group.All(IsIslandSatisfied)) continue;
                foreach (var island in group)
                foreach (var k in Level.LinksOf(island))
                    if (Cells[k] != IslesLink.None) bad[k] = true;
            }
            return bad;
        }

        /// <summary>Các nhóm đảo nối với nhau bằng cầu đã xây (đảo chưa có cầu không tạo nhóm).</summary>
        private IEnumerable<List<int>> Groups()
        {
            var seen = new bool[Level.Islands.Length];
            for (var start = 0; start < seen.Length; start++)
            {
                if (seen[start] || IslandSum(start) == 0) continue;
                var group = new List<int>();
                var stack = new Stack<int>();
                stack.Push(start);
                seen[start] = true;
                while (stack.Count > 0)
                {
                    var island = stack.Pop();
                    group.Add(island);
                    foreach (var k in Level.LinksOf(island))
                    {
                        if (Cells[k] == IslesLink.None) continue;
                        var other = Level.Other(k, island);
                        if (seen[other]) continue;
                        seen[other] = true;
                        stack.Push(other);
                    }
                }
                yield return group;
            }
        }

        protected override bool CheckSolved()
        {
            for (var k = 0; k < Cells.Length; k++)
                if ((int)Cells[k] != Level.Solution[k]) return false;
            return true;
        }

        /// <summary>Thừa cầu so với lời giải là sai; thiếu cầu chỉ là chưa xong.</summary>
        protected override bool IsWrong(int index) => (int)Cells[index] > Level.Solution[index];

        protected override bool TryGetHintMove(out int index, out IslesLink value)
        {
            for (index = 0; index < Cells.Length; index++)
            {
                if ((int)Cells[index] >= Level.Solution[index]) continue;
                value = (IslesLink)Level.Solution[index];
                return true;
            }
            value = IslesLink.None;
            return false;
        }

        protected override TacticHint FindGameTactic() =>
            IslesTactics.Find(Level, Enumerable.Range(0, Cells.Length).Select(k => (int)Cells[k]).ToArray());

        protected override string DescribeState(IslesLink state) =>
            state == IslesLink.None ? Loc.T("không có cầu") : Loc.F("{0} cầu", (int)state);
    }

    /// <summary>
    /// Gợi ý chiến thuật Isles: suy luận từ các cầu đã xây (coi là chặn dưới) theo bậc khó tăng dần,
    /// rồi chỉ ra những cầu chắc chắn phải có mà người chơi chưa xây, ở bậc dễ nhất và vòng suy luận sớm nhất.
    /// </summary>
    public static class IslesTactics
    {
        private const int MaxLinksPerHint = 4;

        public static TacticHint Find(IslesLevel level, int[] placed)
        {
            var (value, difficulty, round) = Deduce(level, placed);
            var pending = Enumerable.Range(0, placed.Length).Where(k => value[k] > placed[k]).ToList();
            if (pending.Count == 0) return null;

            var easiest = pending.Min(k => difficulty[k]);
            var earliest = pending.Where(k => difficulty[k] == easiest).Min(k => round[k]);
            var links = pending.Where(k => difficulty[k] == easiest && round[k] == earliest).Take(MaxLinksPerHint).ToList();
            var moves = links.Select(k => (k, value[k])).ToList();
            var focus = links.SelectMany(k => new[] { level.LinkA[k], level.LinkB[k] }).Distinct()
                .SelectMany(level.LinksOf).Distinct().ToList();

            var (title, text) = easiest switch
            {
                <= 1 => (Loc.T("Vừa khít chỗ"),
                    Loc.T("Có đảo chỉ còn vừa đủ chỗ cho số cầu đang thiếu: mỗi hướng còn nối được đều phải xây tối đa ") +
                    Loc.T("(tối đa 2 cầu mỗi hướng, và không vượt số cầu đảo bên kia còn thiếu). Các cầu hiện mờ là cầu cần xây.")),
                2 => (Loc.T("Ít nhất một cầu"),
                    Loc.T("Dù các hướng khác xây tối đa, đảo vẫn thiếu cầu nếu bỏ trống hướng có cầu hiện mờ. ") +
                    Loc.T("Vậy hướng đó chắc chắn có ít nhất số cầu như gợi ý.")),
                3 => (Loc.T("Không tạo nhóm tách rời"),
                    Loc.T("Nếu xây đủ cầu ở một số hướng, vài đảo sẽ đủ số mà thành một nhóm tách khỏi phần còn lại. ") +
                    Loc.T("Loại khả năng đó đi thì suy ra được các cầu hiện mờ.")),
                _ => (Loc.T("Thử và loại trừ"),
                    Loc.T("Thử từng số cầu có thể ở một hướng: số nào dẫn tới mâu thuẫn (đảo thừa hoặc thiếu cầu, cầu cắt nhau, ") +
                    Loc.T("hay các đảo bị chia thành nhiều nhóm) thì loại. Từ đó suy ra các cầu hiện mờ.")),
            };
            return new TacticHint(title, text, focus, moves, Math.Max(1, easiest));
        }

        /// <summary>
        /// Suy luận theo bậc: 1 vừa khít/không cắt/không vượt số, 2 ít nhất một cầu, 3 không tạo nhóm tách rời, 4 thử và loại trừ.
        /// Trả về số cầu chắc chắn có của mỗi đường nối, cùng bậc khó và vòng suy luận lúc biết được.
        /// </summary>
        public static (int[] value, int[] difficulty, int[] round) Deduce(IslesLevel level, int[] placed)
        {
            var bounds = IslesBounds.Initial(level, placed);
            var n = placed.Length;
            var value = (int[])placed.Clone();
            var difficulty = new int[n];
            var round = new int[n];
            var tag = 1;
            var sweep = 0;

            for (var guard = 0; guard < 2000; guard++)
            {
                if (!bounds.Basic(true, out var changed)) break;
                sweep++;
                Mark();
                if (bounds.IsComplete) break;
                if (changed) continue;
                if (bounds.Forced()) tag = Math.Max(tag, 2);
                else if (bounds.Isolation()) tag = Math.Max(tag, 3);
                else if (Trial(bounds)) tag = Math.Max(tag, 4);
                else break;
            }
            Mark();
            return (value, difficulty, round);

            void Mark()
            {
                for (var k = 0; k < n; k++)
                {
                    if (bounds.Lo[k] <= value[k] || value[k] > placed[k]) continue;
                    value[k] = bounds.Lo[k];
                    difficulty[k] = tag;
                    round[k] = sweep;
                }
            }
        }

        /// <summary>Thử từng số cầu của các đường nối chưa chắc; loại giá trị dẫn tới mâu thuẫn.</summary>
        private static bool Trial(IslesBounds bounds)
        {
            var order = Enumerable.Range(0, bounds.Lo.Length).Where(k => bounds.Lo[k] < bounds.Hi[k])
                .OrderBy(k => bounds.Hi[k] - bounds.Lo[k]);
            foreach (var k in order)
            {
                var possible = new List<int>();
                for (var v = bounds.Lo[k]; v <= bounds.Hi[k]; v++)
                {
                    var trial = bounds.Clone();
                    trial.Lo[k] = trial.Hi[k] = v;
                    if (trial.PropagateAll()) possible.Add(v);
                }
                if (possible.Count == 0) continue;
                var lo = possible.Min();
                var hi = possible.Max();
                if (lo == bounds.Lo[k] && hi == bounds.Hi[k]) continue;
                bounds.Lo[k] = lo;
                bounds.Hi[k] = hi;
                return true;
            }
            return false;
        }
    }
}
