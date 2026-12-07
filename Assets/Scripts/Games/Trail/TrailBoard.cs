using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Trail
{
    /// <summary>Giá trị ô: 0 = chưa đi qua, k = ô thứ k trên đường (ô số 1 luôn là 1).</summary>
    public enum TrailCell
    {
        Empty = 0,
    }

    /// <summary>
    /// Bàn Trail: đường bắt đầu ở số 1. Kéo từ đầu đường sang ô kề để vẽ tiếp, kéo lùi để xóa,
    /// chạm một ô đã đi để cắt đường tới đó. Bước sai thứ tự số thì không đi được.
    /// </summary>
    public sealed class TrailBoardModel : PuzzleBoard<TrailCell>
    {
        public TrailLevel Level { get; }
        public int Size => Level.Size;

        public TrailBoardModel(TrailLevel level) : base(level.Size * level.Size)
        {
            Level = level;
            SetInitial(level.CellOf(1), (TrailCell)1);
        }

        public int OrderAt(int index) => (int)Cells[index];

        public override bool IsEditable(int index) => index != Level.CellOf(1);

        /// <summary>Độ dài đoạn liền từ số 1 (ô có thứ tự lớn hơn mà bị đứt quãng thì không tính).</summary>
        public int Length
        {
            get
            {
                var present = new bool[Cells.Length + 2];
                foreach (var v in Cells)
                    if ((int)v > 0 && (int)v <= Cells.Length) present[(int)v] = true;
                var length = 0;
                while (present[length + 1]) length++;
                return length;
            }
        }

        public int End => Array.IndexOf(Cells, (TrailCell)Length);

        public int NextNumber
        {
            get
            {
                var length = Length;
                return Enumerable.Range(0, Cells.Length).Count(i => Level.Numbers[i] > 0 && OrderAt(i) >= 1 && OrderAt(i) <= length) + 1;
            }
        }

        public bool CanExtend(int cell)
        {
            if (IsSolved || Frozen) return false;
            var length = Length;
            var end = End;
            if (!TrailRules.Neighbors(end, Size).Contains(cell)) return false;
            if (OrderAt(cell) >= 1 && OrderAt(cell) <= length) return false;
            return TrailRules.StepAllowed(Level, NextNumber, length, end, cell);
        }

        /// <summary>Đi tiếp sang ô kề (gọi giữa BeginAction/EndAction). Đoạn đứt quãng phía sau bị xóa trước.</summary>
        public bool Extend(int cell)
        {
            if (!CanExtend(cell)) return false;
            var length = Length;
            for (var i = 0; i < Cells.Length; i++)
                if (OrderAt(i) > length) Set(i, TrailCell.Empty);
            Set(cell, (TrailCell)(length + 1));
            return true;
        }

        /// <summary>Cắt đường còn tới ô <paramref name="cell"/> (ô đó vẫn giữ).</summary>
        public void TruncateTo(int cell)
        {
            var keep = OrderAt(cell);
            if (keep < 1) return;
            for (var i = 0; i < Cells.Length; i++)
                if (OrderAt(i) > keep) Set(i, TrailCell.Empty);
        }

        /// <summary>Bắt đầu một lần chạm/kéo: chạm ô đã đi thì cắt tới đó, chạm ô kề đầu đường thì đi tiếp.</summary>
        public void Press(int cell)
        {
            BeginAction();
            if (OrderAt(cell) >= 1 && OrderAt(cell) <= Length) TruncateTo(cell);
            else Extend(cell);
        }

        /// <summary>Rê ngón tay vào ô: lùi lại một ô nếu là ô ngay trước đầu đường, còn không thì đi tiếp.</summary>
        public void Over(int cell)
        {
            var length = Length;
            if (length > 1 && OrderAt(cell) == length - 1) Set(End, TrailCell.Empty);
            else if (!Extend(cell)) ExtendInLine(cell);
        }

        /// <summary>
        /// Kéo nhanh làm ngón tay "nhảy cóc" qua vài ô cùng hàng/cột: đi lần lượt qua các ô ở giữa
        /// (dừng ở ô đầu tiên không đi được), để đường không bị đứt vì vuốt nhanh.
        /// </summary>
        private void ExtendInLine(int cell)
        {
            var end = End;
            int er = end / Size, ec = end % Size, r = cell / Size, c = cell % Size;
            if (er != r && ec != c) return;
            int dr = Math.Sign(r - er), dc = Math.Sign(c - ec);
            for (int rr = er + dr, cc = ec + dc; ; rr += dr, cc += dc)
            {
                if (!Extend(rr * Size + cc)) return;
                if (rr == r && cc == c) return;
            }
        }

        public void Release() => EndAction();

        /// <summary>Không có ô "phạm luật": bước sai thứ tự bị chặn ngay khi vẽ.</summary>
        protected override bool[] FindConflicts() => new bool[Cells.Length];

        protected override bool CheckSolved()
        {
            for (var i = 0; i < Cells.Length; i++)
                if (OrderAt(i) != Level.Solution[i]) return false;
            return true;
        }

        /// <summary>Đường duy nhất: ô đã đi mà khác thứ tự trong lời giải là sai.</summary>
        protected override bool IsWrong(int index) => OrderAt(index) != 0 && OrderAt(index) != Level.Solution[index];

        protected override bool TryGetHintMove(out int index, out TrailCell value)
        {
            var next = Length + 1;
            index = Array.IndexOf(Level.Solution, next);
            value = (TrailCell)next;
            return index >= 0;
        }

        protected override TacticHint FindGameTactic() => TrailTactics.Find(this);

        protected override string DescribeState(TrailCell state) =>
            state == TrailCell.Empty ? Loc.T("chưa đi qua") : Loc.F("bước {0}", (int)state);
    }

    /// <summary>
    /// Gợi ý Trail: từ đầu đường, xét các ô kề đi tiếp được. 1 chỉ còn một lối đi, 2 các lối khác dẫn tới ngõ cụt
    /// hoặc chia đôi phần còn lại, 3 phải thử đi sâu mới loại được. Gộp thêm các bước sau chừng nào chỉ còn một lối.
    /// </summary>
    public static class TrailTactics
    {
        private const int MaxSteps = 6;

        public static TacticHint Find(TrailBoardModel model)
        {
            var level = model.Level;
            var size = level.Size;
            var length = model.Length;
            if (length >= size * size) return null;

            var path = Enumerable.Range(0, size * size).Where(i => model.OrderAt(i) >= 1 && model.OrderAt(i) <= length)
                .OrderBy(model.OrderAt).ToList();
            var moves = new List<(int, int)>();
            var difficulty = 0;
            for (var step = 0; step < MaxSteps && path.Count < size * size; step++)
            {
                var end = path[path.Count - 1];
                var target = Array.IndexOf(level.Solution, path.Count + 1);
                var visited = path.Aggregate(0UL, (m, c) => m | 1UL << c);
                var nextNumber = path.Count(c => level.Numbers[c] > 0) + 1;
                var options = TrailRules.Neighbors(end, size)
                    .Where(c => (visited & (1UL << c)) == 0 && TrailRules.StepAllowed(level, nextNumber, path.Count, end, c)).ToList();
                var level1 = options.Count == 1;
                var level2 = options.Where(c => c != target).All(c => !TrailRules.StillPossible(level, visited | 1UL << c, c));
                var stepDifficulty = level1 ? 1 : level2 ? 2 : 3;
                if (step > 0 && stepDifficulty > 1) break; // các bước sau chỉ gộp khi chỉ còn một lối
                difficulty = Math.Max(difficulty, stepDifficulty);
                moves.Add((target, path.Count + 1));
                path.Add(target);
            }

            var cells = moves.Select(m => m.Item1).ToList();
            var (title, text) = difficulty switch
            {
                1 => (Loc.T("Chỉ một lối đi"),
                    Loc.T("Từ đầu đường chỉ còn một ô đi tiếp được mà không sai thứ tự số; đi tiếp như vậy tới các ô tô đậm.")),
                2 => (Loc.T("Tránh ngõ cụt"),
                    Loc.T("Rẽ hướng khác sẽ bỏ lại một ô không còn lối vào (ngõ cụt) hoặc chia phần còn lại thành hai mảnh không đi hết được. Vậy đường phải đi qua ô tô đậm.")),
                _ => (Loc.T("Thử và loại trừ"),
                    Loc.T("Thử từng hướng đi tiếp: chỉ hướng tô đậm còn đi được qua mọi ô và gặp các số đúng thứ tự.")),
            };
            return new TacticHint(title, text, new[] { model.End }, moves, difficulty);
        }
    }
}
