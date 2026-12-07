using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;

namespace DailyLogic.Games.Plumb
{
    /// <summary>
    /// Giá trị một ô của bàn Plumb: 0..3 = số lần đã xoay 90° so với lúc bắt đầu; 4..7 = như vậy nhưng ô đã bị khóa
    /// (gợi ý đặt đúng hướng thì khóa lại, người chơi không xoay nhầm được nữa).
    /// "Xóa hết" đưa mọi ô về 0, tức hướng lúc bắt đầu.
    /// </summary>
    public enum PlumbCell
    {
        Start = 0,
    }

    /// <summary>Bàn Plumb: chạm một ô để xoay 90° theo chiều kim đồng hồ.</summary>
    public sealed class PlumbBoardModel : PuzzleBoard<PlumbCell>
    {
        public PlumbLevel Level { get; }
        public int Size => Level.Size;

        public PlumbBoardModel(PlumbLevel level) : base(level.Size * level.Size) => Level = level;

        public int Turns(int index) => (int)Cells[index] % 4;
        public bool IsLocked(int index) => (int)Cells[index] >= 4;
        public int MaskAt(int index) => Pipe.Rotate(Level.Start[index], Turns(index));

        public void Tap(int index)
        {
            if (IsSolved || Frozen || IsLocked(index)) return;
            BeginAction();
            Set(index, (PlumbCell)((Turns(index) + 1) % 4));
            EndAction();
        }

        /// <summary>Ô xoay đúng hướng lời giải thì coi như đã đạt, dù xoay bằng số lần khác (ống thẳng xoay 180° vẫn vậy).</summary>
        public override int ValueAt(int index) =>
            !IsLocked(index) && MaskAt(index) == Level.Solution[index] ? SolvedValue(index) : (int)Cells[index];

        /// <summary>Giá trị "đúng hướng và khóa" của ô.</summary>
        public int SolvedValue(int index) => 4 + Pipe.TurnsTo(Level.Start[index], Level.Solution[index]);

        /// <summary>Các ô có nước: đi từ ô nguồn theo những đoạn ống nối khớp hai đầu.</summary>
        /// <summary>Mục tiêu nhỏ: số ô đã có nước (mỗi lần mạng nước lan thêm là một tiếng "ting").</summary>
        public override int CompletedGoals => Flow().Count(w => w);

        public bool[] Flow()
        {
            var wet = new bool[Cells.Length];
            var stack = new Stack<int>();
            stack.Push(Level.Source);
            wet[Level.Source] = true;
            while (stack.Count > 0)
            {
                var a = stack.Pop();
                for (var dir = 0; dir < 4; dir++)
                {
                    var b = Pipe.Neighbor(a, dir, Size);
                    if (b < 0 || wet[b]) continue;
                    if ((MaskAt(a) & Pipe.Bit(dir)) == 0 || (MaskAt(b) & Pipe.Bit(Pipe.Opposite(dir))) == 0) continue;
                    wet[b] = true;
                    stack.Push(b);
                }
            }
            return wet;
        }

        /// <summary>Xoay tự do nên không có "ô phạm luật" tạm thời; tiến độ thể hiện bằng dòng nước.</summary>
        protected override bool[] FindConflicts() => new bool[Cells.Length];

        protected override bool CheckSolved()
        {
            for (var i = 0; i < Cells.Length; i++)
                if (MaskAt(i) != Level.Solution[i]) return false;
            return true;
        }

        /// <summary>Hướng xoay chưa phải là cam kết của người chơi, nên không có "ô sai" để sửa.</summary>
        protected override bool IsWrong(int index) => false;

        protected override bool TryGetHintMove(out int index, out PlumbCell value)
        {
            for (index = 0; index < Cells.Length; index++)
            {
                if (MaskAt(index) == Level.Solution[index]) continue;
                value = (PlumbCell)SolvedValue(index);
                return true;
            }
            value = PlumbCell.Start;
            return false;
        }

        protected override TacticHint FindGameTactic() =>
            PlumbTactics.Find(Level, Enumerable.Range(0, Cells.Length).Select(i => IsLocked(i) ? MaskAt(i) : -1).ToArray(), MaskAt);

        protected override string DescribeState(PlumbCell state) => Loc.F("xoay {0}°", (int)state % 4 * 90);
    }

    /// <summary>
    /// Gợi ý chiến thuật Plumb: suy luận từ đầu (chỉ tin các ô đã khóa) theo bậc khó tăng dần,
    /// rồi chỉ ra những ô đã suy ra được hướng mà người chơi đang xoay sai, ở bậc dễ nhất.
    /// </summary>
    public static class PlumbTactics
    {
        private const int MaxCellsPerHint = 6;

        public static TacticHint Find(PlumbLevel level, int[] lockedMasks, Func<int, int> currentMask)
        {
            var (known, difficulty, round) = Deduce(level, lockedMasks);
            var pending = Enumerable.Range(0, known.Length)
                .Where(i => lockedMasks[i] < 0 && known[i] >= 0 && known[i] != currentMask(i))
                .ToList();
            if (pending.Count == 0) return null;

            // Chỉ các ô suy ra được sớm nhất ở bậc dễ nhất (ví dụ ô ở góc trước, ô kế bên sau), tối đa vài ô một lần,
            // để mỗi gợi ý là một bước người chơi tự lặp lại được.
            var easiest = pending.Min(i => difficulty[i]);
            var earliest = pending.Where(i => difficulty[i] == easiest).Min(i => round[i]);
            var cells = pending.Where(i => difficulty[i] == easiest && round[i] == earliest).Take(MaxCellsPerHint).ToList();
            var moves = cells.Select(i => (i, 4 + Pipe.TurnsTo(level.Start[i], known[i]))).ToList();
            var (title, text) = easiest switch
            {
                <= 1 => (Loc.T("Khớp mép và ô bên cạnh"),
                    Loc.T("Không đầu ống nào được chĩa ra mép lưới, và hai ô cạnh nhau phải cùng nối hoặc cùng không nối vào nhau. ") +
                    Loc.T("Chỉ riêng điều đó đã đủ để biết hướng của các ô tô đậm.")),
                2 => (Loc.T("Không nối hai đầu cụt"),
                    Loc.T("Hai ô chỉ có một đầu ống mà nối vào nhau sẽ thành một cặp tách rời khỏi mạng. ") +
                    Loc.T("Loại các hướng đó thì biết được hướng của các ô tô đậm.")),
                3 => (Loc.T("Không khép vòng, không bỏ rơi cụm"),
                    Loc.T("Mạng không có vòng kín, và cụm ống nào cũng phải còn lối ra để nối vào phần còn lại. ") +
                    Loc.T("Loại các hướng vi phạm thì biết được hướng của các ô tô đậm.")),
                _ => (Loc.T("Thử và loại trừ"),
                    Loc.T("Thử từng hướng của một ô: hướng nào dẫn tới mâu thuẫn (vòng kín, cụm bị cô lập, hoặc ô không còn hướng nào) thì loại. ") +
                    Loc.T("Từ đó suy ra hướng của các ô tô đậm.")),
            };
            return new TacticHint(title, text, cells, moves, Math.Max(1, easiest));
        }

        /// <summary>
        /// Suy luận theo bậc: 1 khớp mép/ô cạnh, 2 đầu cụt, 3 vòng kín/cụm cô lập, 4 thử và loại trừ.
        /// Trả về hướng đã biết của từng ô (-1 nếu chưa biết) và bậc khó lúc biết được.
        /// </summary>
        public static (int[] known, int[] difficulty, int[] round) Deduce(PlumbLevel level, int[] lockedMasks)
        {
            var state = PlumbState.Initial(level, lockedMasks);
            var n = state.Options.Length;
            var difficulty = Enumerable.Repeat(int.MaxValue, n).ToArray();
            var round = new int[n];
            var sweep = 0;
            for (var i = 0; i < n; i++)
                if (lockedMasks[i] >= 0) difficulty[i] = 0;

            var tag = 1;
            for (var guard = 0; guard < 2000; guard++)
            {
                if (!state.PropagateBasic(true, out var changed)) break;
                sweep++;
                Mark();
                if (state.IsComplete) break;
                if (changed) continue; // quét tiếp từng lượt cho tới khi bậc 1 đứng yên
                if (state.RuleDeadEnds()) tag = Math.Max(tag, 2);
                else if (state.RuleLoopsAndClosedGroups()) tag = Math.Max(tag, 3);
                else if (Trial(state)) tag = Math.Max(tag, 4);
                else break;
            }
            Mark();

            var known = Enumerable.Range(0, n).Select(i => state.IsKnown(i) && state.Options[i] != 0 ? state.KnownMask(i) : -1).ToArray();
            return (known, difficulty, round);

            void Mark()
            {
                for (var i = 0; i < n; i++)
                {
                    if (difficulty[i] != int.MaxValue || !state.IsKnown(i) || state.Options[i] == 0) continue;
                    difficulty[i] = tag;
                    round[i] = sweep;
                }
            }
        }

        /// <summary>Thử từng hướng của các ô còn 2 hướng (rồi nhiều hơn); loại hướng dẫn tới mâu thuẫn.</summary>
        private static bool Trial(PlumbState state)
        {
            foreach (var cell in Enumerable.Range(0, state.Options.Length).Where(i => !state.IsKnown(i)).OrderBy(i => Bits(state.Options[i])))
            {
                var removed = false;
                for (var m = 0; m < 16; m++)
                {
                    if ((state.Options[cell] & (1 << m)) == 0) continue;
                    var trial = state.Clone();
                    trial.Options[cell] = 1 << m;
                    if (trial.PropagateFast()) continue; // bản rẻ: vẫn bắt được vòng kín và cụm cô lập trên toàn lưới
                    state.Options[cell] &= ~(1 << m);
                    removed = true;
                }
                if (removed) return true;
            }
            return false;
        }

        private static int Bits(int v)
        {
            var n = 0;
            for (; v != 0; v &= v - 1) n++;
            return n;
        }
    }
}
