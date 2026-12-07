using System.Collections.Generic;

namespace DailyLogic.Games
{
    /// <summary>
    /// Một bước suy luận có giải thích: vì sao (các ô <see cref="Focus"/>) thì suy ra gì (các <see cref="Moves"/>).
    /// Khác gợi ý thường ở chỗ người chơi hiểu được lý do và tự áp dụng lại được lần sau.
    /// </summary>
    public sealed class TacticHint
    {
        public string Title { get; }
        public string Explanation { get; }

        /// <summary>Các ô là "lý do" của bước suy luận, được tô nhẹ trên bàn.</summary>
        public IReadOnlyList<int> Focus { get; }

        /// <summary>Các ô sẽ đổi và giá trị mới (số nguyên của enum trạng thái ô).</summary>
        public IReadOnlyList<(int index, int value)> Moves { get; }

        /// <summary>Không tìm được suy luận, đây là đáp án trực tiếp.</summary>
        public bool IsReveal { get; }

        /// <summary>
        /// Độ khó của kỹ thuật: 1 = cơ bản, 2-4 = nâng cao dần, 5 = phải mở ô. Dùng để chấm độ khó cả đề.
        /// </summary>
        public int Difficulty { get; }

        public TacticHint(string title, string explanation, IReadOnlyList<int> focus,
            IReadOnlyList<(int index, int value)> moves, int difficulty, bool isReveal = false)
        {
            Difficulty = difficulty;
            Title = title;
            Explanation = explanation;
            Focus = focus;
            Moves = moves;
            IsReveal = isReveal;
        }

        public bool IsTarget(int index)
        {
            foreach (var m in Moves)
                if (m.index == index) return true;
            return false;
        }

        public bool IsFocus(int index)
        {
            foreach (var f in Focus)
                if (f == index) return true;
            return false;
        }
    }
}
