using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Rects
{
    /// <summary>
    /// Giá trị một ô của bàn Rects: 0 = chưa thuộc hình nào, k + 1 = thuộc hình của số thứ k.
    /// Enum chỉ đặt tên giá trị 0; các giá trị khác là số thứ tự của số (enum C# nhận mọi số nguyên).
    /// </summary>
    public enum RectsCell
    {
        Empty = 0,
    }

    /// <summary>
    /// Bàn Rects: kéo từ ô này tới ô kia để vẽ một hình chữ nhật. Hình phải chứa đúng một số;
    /// vẽ đè lên hình cũ thì hình cũ bị xóa. Chạm vào một hình để xóa nó.
    /// </summary>
    public sealed class RectsBoardModel : PuzzleBoard<RectsCell>
    {
        public RectsLevel Level { get; }
        public int Size => Level.Size;

        public RectsBoardModel(RectsLevel level) : base(level.Size * level.Size) => Level = level;

        public int OwnerAt(int index) => (int)Cells[index];

        /// <summary>Hình vẽ từ ô a tới ô b. Trả về false (không đổi gì) nếu hình không chứa đúng một số.</summary>
        public bool DrawRect(int a, int b)
        {
            if (IsSolved || Frozen) return false;
            var rect = GridRect.Between(a, b, Size);
            var clues = rect.Cells(Size).Select(Level.ClueAt).Where(k => k >= 0).ToList();
            if (clues.Count != 1) return false;
            var k = clues[0];

            BeginAction();
            // Hình cũ của chính số này và mọi hình bị vẽ đè đều bị xóa trước.
            var removed = new HashSet<int> { k + 1 };
            foreach (var cell in rect.Cells(Size))
                if (Cells[cell] != RectsCell.Empty) removed.Add((int)Cells[cell]);
            for (var i = 0; i < Cells.Length; i++)
                if (removed.Contains((int)Cells[i]) && !rect.Contains(i, Size))
                    Set(i, RectsCell.Empty);
            foreach (var cell in rect.Cells(Size)) Set(cell, (RectsCell)(k + 1));
            EndAction();
            return true;
        }

        /// <summary>Chạm: ô thuộc một hình thì xóa cả hình; ô có số 1 thì đặt hình 1 ô.</summary>
        public void Tap(int index)
        {
            if (IsSolved || Frozen) return;
            var owner = (int)Cells[index];
            if (owner != 0)
            {
                BeginAction();
                for (var i = 0; i < Cells.Length; i++)
                    if ((int)Cells[i] == owner) Set(i, RectsCell.Empty);
                EndAction();
                return;
            }
            var k = Level.ClueAt(index);
            if (k >= 0 && Level.ClueValues[k] == 1) DrawRect(index, index);
        }

        /// <summary>Số thứ k đã có hình đúng kích thước chứa nó (để làm mờ con số).</summary>
        public bool IsClueSatisfied(int k) => RectsTactics.IsPlaced(Level, OwnerList(), k);

        /// <summary>Mục tiêu nhỏ: số đã nằm trong đúng một hình chữ nhật đủ diện tích.</summary>
        public override int CompletedGoals => Enumerable.Range(0, Level.ClueCells.Length).Count(IsClueSatisfied);

        private int[] OwnerList()
        {
            var owner = new int[Cells.Length];
            for (var i = 0; i < owner.Length; i++) owner[i] = (int)Cells[i];
            return owner;
        }

        /// <summary>
        /// Ô lỗi: hình chứa số khác, hình lớn hơn số, hoặc hình đủ ô nhưng không phải chữ nhật.
        /// Hình còn thiếu ô không tính lỗi (gợi ý "Phần chung" cũng tạo ra hình dở như vậy);
        /// thay vào đó con số chỉ mờ đi khi đã có hình đúng kích thước.
        /// </summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            foreach (var group in Enumerable.Range(0, Cells.Length).Where(i => Cells[i] != RectsCell.Empty).GroupBy(i => (int)Cells[i]))
            {
                var k = group.Key - 1;
                var cells = group.ToList();
                var value = Level.ClueValues[k];
                int r0 = cells.Min(i => i / Size), r1 = cells.Max(i => i / Size);
                int c0 = cells.Min(i => i % Size), c1 = cells.Max(i => i % Size);
                var isRect = cells.Count == (r1 - r0 + 1) * (c1 - c0 + 1);
                var foreign = cells.Any(i => Level.ClueAt(i) >= 0 && Level.ClueAt(i) != k);
                var wrong = foreign || cells.Count > value || (cells.Count == value && !isRect);
                if (!wrong) continue;
                foreach (var i in cells) bad[i] = true;
            }
            return bad;
        }

        protected override bool CheckSolved()
        {
            for (var i = 0; i < Cells.Length; i++)
                if ((int)Cells[i] != Level.Solution[i]) return false;
            return true;
        }

        protected override bool IsWrong(int index) => Cells[index] != RectsCell.Empty && (int)Cells[index] != Level.Solution[index];

        protected override bool TryGetHintMove(out int index, out RectsCell value)
        {
            for (index = 0; index < Cells.Length; index++)
            {
                if ((int)Cells[index] == Level.Solution[index]) continue;
                value = (RectsCell)Level.Solution[index];
                return true;
            }
            value = RectsCell.Empty;
            return false;
        }

        protected override TacticHint FindGameTactic() => RectsTactics.Find(Level, OwnerList());

        protected override string DescribeState(RectsCell state) => state == RectsCell.Empty
            ? Loc.T("trống")
            : Loc.F("thuộc số {0}", Level.ClueValues[(int)state - 1]);
    }

    /// <summary>
    /// Gợi ý chiến thuật cho Rects, từ dễ tới khó:
    /// 1 Chỉ một cách đặt · 2 Phần chung của mọi cách đặt · 3 Ô chỉ một số với tới · 4 Thử và loại trừ.
    /// </summary>
    public static class RectsTactics
    {
        public static bool IsPlaced(RectsLevel level, IReadOnlyList<int> owner, int k)
        {
            var size = level.Size;
            var cells = new List<int>();
            for (var i = 0; i < owner.Count; i++)
                if (owner[i] == k + 1) cells.Add(i);
            if (cells.Count != level.ClueValues[k] || !cells.Contains(level.ClueCells[k])) return false;
            int r0 = cells.Min(i => i / size), r1 = cells.Max(i => i / size);
            int c0 = cells.Min(i => i % size), c1 = cells.Max(i => i % size);
            return cells.Count == (r1 - r0 + 1) * (c1 - c0 + 1);
        }

        public static TacticHint Find(RectsLevel level, int[] owner)
        {
            var size = level.Size;
            var clues = level.ClueCells.Length;
            var cands = new List<GridRect>[clues];
            for (var k = 0; k < clues; k++)
            {
                if (IsPlaced(level, owner, k)) continue;
                cands[k] = RectsRules.Candidates(level, k, owner);
                if (cands[k].Count == 0) return null; // bàn đang mâu thuẫn: để phần gợi ý chung (sửa ô sai, mở một ô) xử lý
            }

            // 1. Chỉ một cách đặt
            for (var k = 0; k < clues; k++)
            {
                if (cands[k] == null || cands[k].Count != 1) continue;
                var moves = Fill(cands[k][0].Cells(size), owner, k);
                if (moves.Count == 0) continue;
                return new TacticHint(Loc.T("Chỉ một cách đặt"),
                    Loc.F("Số {0} cần một hình chữ nhật {0} ô chứa nó, không chứa số nào khác và không đè lên hình đã có. ", level.ClueValues[k]) +
                    Loc.T("Chỉ còn đúng một cách đặt như vậy, chính là vùng tô đậm."),
                    new[] { level.ClueCells[k] }, moves, 1);
            }

            // 2. Phần chung: ô nằm trong mọi cách đặt của một số
            for (var k = 0; k < clues; k++)
            {
                if (cands[k] == null) continue;
                var moves = Fill(Common(cands[k], size), owner, k);
                if (moves.Count == 0) continue;
                return new TacticHint(Loc.T("Phần chung"),
                    Loc.F("Số {0} còn {1} cách đặt, nhưng cách nào cũng phủ các ô tô đậm. ", level.ClueValues[k], cands[k].Count) +
                    Loc.F("Vậy các ô đó chắc chắn thuộc hình của số {0}.", level.ClueValues[k]),
                    new[] { level.ClueCells[k] }, moves, 2);
            }

            // 3. Ô chỉ một số với tới
            for (var cell = 0; cell < owner.Length; cell++)
            {
                if (owner[cell] != 0) continue;
                var reach = Enumerable.Range(0, clues).Where(k => cands[k] != null && cands[k].Any(r => r.Contains(cell, size))).ToList();
                if (reach.Count == 0) return null;
                if (reach.Count != 1) continue;
                var k = reach[0];
                var through = cands[k].Where(r => r.Contains(cell, size)).ToList();
                var moves = Fill(Common(through, size), owner, k);
                if (moves.Count == 0) continue;
                return new TacticHint(Loc.T("Chỉ một số với tới"),
                    Loc.F("Ô viền đậm chỉ nằm trong các cách đặt của số {0}; không số nào khác với tới được. ", level.ClueValues[k]) +
                    Loc.F("Vậy nó thuộc hình của số {0}, cùng với các ô mà mọi cách đặt qua nó đều phủ.", level.ClueValues[k]),
                    new[] { level.ClueCells[k], cell }, moves, 3);
            }

            // 4. Thử và loại trừ
            foreach (var k in Enumerable.Range(0, clues).Where(k => cands[k] != null).OrderBy(k => cands[k].Count))
            {
                if (cands[k].Count > 8) break;
                var survivors = cands[k].Where(r => !Contradicts(level, With(owner, r, k, size))).ToList();
                if (survivors.Count == cands[k].Count || survivors.Count == 0) continue;
                var moves = Fill(Common(survivors, size), owner, k);
                if (moves.Count == 0) continue;
                return new TacticHint(Loc.T("Thử và loại trừ"),
                    Loc.F("Thử lần lượt {0} cách đặt số {1}: {2} cách dẫn tới mâu thuẫn ", cands[k].Count, level.ClueValues[k], cands[k].Count - survivors.Count) +
                    Loc.T("(có số không còn chỗ đặt, hoặc có ô không hình nào phủ được). Các ô tô đậm có trong mọi cách còn lại."),
                    new[] { level.ClueCells[k] }, moves, 4);
            }
            return null;
        }

        private static List<(int index, int value)> Fill(IEnumerable<int> cells, IReadOnlyList<int> owner, int k) =>
            cells.Where(i => owner[i] != k + 1).Select(i => (i, k + 1)).ToList();

        private static IEnumerable<int> Common(List<GridRect> rects, int size)
        {
            if (rects.Count == 0) return Enumerable.Empty<int>();
            IEnumerable<int> common = rects[0].Cells(size).ToList();
            foreach (var rect in rects.Skip(1)) common = common.Where(i => rect.Contains(i, size)).ToList();
            return common;
        }

        private static int[] With(int[] owner, GridRect rect, int k, int size)
        {
            var next = (int[])owner.Clone();
            foreach (var cell in rect.Cells(size)) next[cell] = k + 1;
            return next;
        }

        /// <summary>Lan truyền các suy luận đơn giản; trả về true nếu gặp số hết chỗ hoặc ô không thể phủ.</summary>
        private static bool Contradicts(RectsLevel level, int[] owner)
        {
            var size = level.Size;
            var clues = level.ClueCells.Length;
            for (var iteration = 0; iteration < 60; iteration++)
            {
                var changed = false;
                var coverable = new bool[owner.Length];
                for (var k = 0; k < clues; k++)
                {
                    if (IsPlaced(level, owner, k))
                    {
                        for (var i = 0; i < owner.Length; i++)
                            if (owner[i] == k + 1) coverable[i] = true;
                        continue;
                    }
                    var options = RectsRules.Candidates(level, k, owner);
                    if (options.Count == 0) return true;
                    foreach (var rect in options)
                    foreach (var cell in rect.Cells(size))
                        coverable[cell] = true;
                    foreach (var cell in Common(options, size))
                    {
                        if (owner[cell] == k + 1) continue;
                        owner[cell] = k + 1;
                        changed = true;
                    }
                }
                for (var i = 0; i < owner.Length; i++)
                    if (!coverable[i]) return true;
                if (!changed) return false;
            }
            return false;
        }
    }
}
