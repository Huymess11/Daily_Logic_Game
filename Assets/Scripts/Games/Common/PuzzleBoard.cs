using DailyLogic.Core;
using System;
using System.Collections.Generic;

namespace DailyLogic.Games
{
    /// <summary>Một tùy chọn bật/tắt của ván chơi (ví dụ "tự đánh X", "hiện lỗi"). GameWindow tự dựng nút cho nó.</summary>
    public sealed class BoardOption
    {
        public string Label { get; }
        public Func<bool> Get { get; }
        public Action<bool> Set { get; }

        public BoardOption(string label, Func<bool> get, Action<bool> set)
        {
            Label = label;
            Get = get;
            Set = set;
        }
    }

    /// <summary>
    /// Những gì phần meta cần biết về một bàn chơi, bất kể là trò gì.
    /// Tương ứng các interface IUndoableGame / IClearableGame trong bản phân tích.
    /// </summary>
    public interface IPuzzleBoard
    {
        bool IsSolved { get; }
        bool CanUndo { get; }
        int UndoCount { get; }
        IReadOnlyList<BoardOption> Options { get; }

        event Action Changed;
        event Action Solved;

        /// <summary>Một ô vừa đổi giá trị (người chơi đi, gợi ý, hoàn tác).</summary>
        event Action<int> TileChanged;

        void Undo();
        void Clear();

        /// <summary>Số lần đã dùng gợi ý trong ván.</summary>
        int HintCount { get; }

        /// <summary>
        /// Chế độ nghiêm ngặt (thử thách 3 mạng): nước đi phạm luật bị hủy ngay và phát MistakeMade.
        /// Không so với lời giải, vì nhiều thao tác phải đi qua trạng thái trung gian (X trước khi thành sao).
        /// </summary>
        bool StrictMistakes { get; set; }

        /// <summary>Khóa bàn (ví dụ khi thua): mọi thao tác bị bỏ qua.</summary>
        bool Frozen { get; set; }

        /// <summary>
        /// Chỉ cho người chơi sửa những ô được lọc (dùng trong hướng dẫn). null = không giới hạn.
        /// Gợi ý được áp dụng bằng ApplyTactic không bị lọc.
        /// </summary>
        Func<int, bool> InputFilter { get; set; }

        /// <summary>Giá trị hiện tại của một ô, dưới dạng số nguyên của enum trạng thái.</summary>
        int ValueAt(int index);

        event Action<int> MistakeMade;

        /// <summary>Người chơi chạm vào ô bị InputFilter chặn (ví dụ ô ngoài bước hướng dẫn).</summary>
        event Action<int> InputRejected { add { } remove { } }

        /// <summary>
        /// Số mục tiêu nhỏ đang hoàn thành (hàng/cột/vùng đủ, đảo đủ cầu, ô có nước...). Tăng lên sau một nước đi
        /// thì GameWindow phát tiếng "ting" thay cho tiếng chạm. -1 = trò không đếm (tự lo phản hồi riêng).
        /// </summary>
        int CompletedGoals => -1;

        /// <summary>
        /// Dùng một gợi ý: nếu có ô sai thì xóa ô đó, nếu không thì điền đúng một ô.
        /// Trả về kết quả để UI hiện thông báo và nhấn mạnh ô liên quan.
        /// </summary>
        HintResult UseHint();

        /// <summary>Tìm bước suy luận tiếp theo (hoặc null nếu đã giải xong). Chưa thay đổi bàn.</summary>
        TacticHint FindTactic();

        /// <summary>Đang xem trước một bước suy luận (null = không có). View dùng để tô sáng.</summary>
        TacticHint PreviewedTactic { get; }

        void PreviewTactic(TacticHint tactic);

        /// <summary>Thực hiện các nước đi của bước suy luận như một action (hoàn tác được).</summary>
        void ApplyTactic(TacticHint tactic);

        /// <summary>Trạng thái các ô dưới dạng số, để lưu ván đang chơi dở.</summary>
        int[] Snapshot();

        /// <summary>Khôi phục từ Snapshot. Không đi vào lịch sử hoàn tác.</summary>
        void Restore(int[] cells, int hintCount, int undoCount);
    }

    public enum HintKind
    {
        None,
        FixedMistake,
        RevealedCell,
    }

    public readonly struct HintResult
    {
        public readonly HintKind Kind;
        public readonly int Index;

        public HintResult(HintKind kind, int index)
        {
            Kind = kind;
            Index = index;
        }
    }

    /// <summary>
    /// Khung chung cho bàn chơi dạng lưới: trạng thái ô, action gom nhiều thay đổi, hoàn tác.
    /// Lớp con chỉ cần định nghĩa luật (ô nào lỗi, khi nào thắng).
    /// Quy ước: giá trị 0 của enum TState là "ô trống".
    /// </summary>
    public abstract class PuzzleBoard<TState> : IPuzzleBoard where TState : struct, Enum
    {
        private static readonly EqualityComparer<TState> Comparer = EqualityComparer<TState>.Default;

        protected readonly TState[] Cells;
        private readonly Stack<List<(int index, TState previous)>> _undo = new();
        private List<(int index, TState previous)> _current;

        public IReadOnlyList<TState> States => Cells;
        public bool[] Conflicts { get; private set; }
        public bool IsSolved { get; private set; }
        public bool CanUndo => _undo.Count > 0 && !IsSolved;
        public int UndoCount { get; private set; }
        public int HintCount { get; private set; }
        public bool StrictMistakes { get; set; }
        public bool Frozen { get; set; }
        public Func<int, bool> InputFilter { get; set; }
        private bool _bypassFilter;
        public virtual IReadOnlyList<BoardOption> Options => Array.Empty<BoardOption>();

        /// <summary>Ở chế độ nghiêm ngặt, người chơi vừa đi sai ô này (nước đi đã bị hủy).</summary>
        public event Action<int> MistakeMade;
        public event Action<int> InputRejected;

        /// <summary>Xem IPuzzleBoard.CompletedGoals; trò nào đếm được mục tiêu nhỏ thì override.</summary>
        public virtual int CompletedGoals => -1;
        private int _rejectedFrame = -1;

        /// <summary>Một ô đổi trạng thái (view chạy animation riêng ô đó).</summary>
        public event Action<int> TileChanged;
        public event Action Changed;
        public event Action Solved;

        protected PuzzleBoard(int cellCount)
        {
            Cells = new TState[cellCount];
            Conflicts = new bool[cellCount];
        }

        /// <summary>Ô người chơi được sửa hay không (ô đề cho sẵn thì không).</summary>
        public virtual bool IsEditable(int index) => true;

        protected abstract bool[] FindConflicts();
        protected abstract bool CheckSolved();

        /// <summary>Ô này đang mâu thuẫn với lời giải (người chơi đã điền sai).</summary>
        protected abstract bool IsWrong(int index);

        /// <summary>Chọn một ô để gợi ý và giá trị đúng của nó. Trả về false nếu không còn gì để gợi ý.</summary>
        protected abstract bool TryGetHintMove(out int index, out TState value);

        /// <summary>Báo view nhấn mạnh ô vừa được gợi ý.</summary>
        public event Action<int> Hinted;

        public HintResult UseHint()
        {
            if (IsSolved) return new HintResult(HintKind.None, -1);

            // Sửa lỗi trước: điền thêm ô đúng khi bàn còn ô sai chỉ làm người chơi rối hơn.
            for (var i = 0; i < Cells.Length; i++)
            {
                if (!IsEditable(i) || !IsWrong(i)) continue;
                return ApplyHint(HintKind.FixedMistake, i, default);
            }

            return TryGetHintMove(out var index, out var value)
                ? ApplyHint(HintKind.RevealedCell, index, value)
                : new HintResult(HintKind.None, -1);
        }

        private HintResult ApplyHint(HintKind kind, int index, TState value)
        {
            HintCount++;
            BeginAction();
            Set(index, value);
            EndAction();
            Hinted?.Invoke(index);
            return new HintResult(kind, index);
        }

        /// <summary>Báo view khi bước suy luận đang xem trước thay đổi.</summary>
        public event Action TacticPreviewChanged;

        public TacticHint PreviewedTactic { get; private set; }

        /// <summary>Suy luận riêng của từng trò; trả về null nếu không tìm được bước nào.</summary>
        protected abstract TacticHint FindGameTactic();

        /// <summary>Tên trạng thái ô để ghép vào câu giải thích (ví dụ "sao", "Chấm").</summary>
        protected abstract string DescribeState(TState state);

        public TacticHint FindTactic()
        {
            if (IsSolved) return null;

            for (var i = 0; i < Cells.Length; i++)
            {
                if (!IsEditable(i) || !IsWrong(i)) continue;
                return new TacticHint(Loc.T("Sửa ô sai"),
                    Loc.F("Ô được tô sáng đang là {0} nhưng không khớp với lời giải. ", DescribeState(Cells[i])) +
                    Loc.T("Hãy xóa nó trước, mọi suy luận dựa trên ô này đều sẽ sai theo."),
                    new[] { i }, new[] { (i, 0) }, difficulty: 0);
            }

            var tactic = FindGameTactic();
            if (tactic != null) return tactic;

            return TryGetHintMove(out var index, out var value)
                ? new TacticHint(Loc.T("Mở một ô"),
                    Loc.F("Không còn bước suy luận ngắn nào. Ô được tô sáng là {0}; ", DescribeState(value)) +
                    Loc.T("sau khi biết ô này, hãy thử tìm tiếp."),
                    new[] { index }, new[] { (index, Convert.ToInt32(value)) }, difficulty: 5, isReveal: true)
                : null;
        }

        public void PreviewTactic(TacticHint tactic)
        {
            PreviewedTactic = tactic;
            TacticPreviewChanged?.Invoke();
        }

        public void ApplyTactic(TacticHint tactic)
        {
            if (tactic == null || IsSolved) return;
            HintCount++;
            PreviewTactic(null);
            _bypassFilter = true;
            BeginAction();
            foreach (var (index, value) in tactic.Moves)
                if (IsEditable(index))
                    Set(index, (TState)Enum.ToObject(typeof(TState), value));
            EndAction();
            _bypassFilter = false;
            foreach (var (index, _) in tactic.Moves) Hinted?.Invoke(index);
        }

        /// <summary>Trò có thể ghi đè khi nhiều trạng thái được coi là như nhau (ví dụ ống thẳng xoay 180°).</summary>
        public virtual int ValueAt(int index) => Convert.ToInt32(Cells[index]);

        public int[] Snapshot()
        {
            var data = new int[Cells.Length];
            for (var i = 0; i < Cells.Length; i++) data[i] = Convert.ToInt32(Cells[i]);
            return data;
        }

        public void Restore(int[] cells, int hintCount, int undoCount)
        {
            if (cells == null || cells.Length != Cells.Length) return;
            HintCount = hintCount;
            UndoCount = undoCount;
            for (var i = 0; i < Cells.Length; i++)
                if (IsEditable(i))
                    Cells[i] = (TState)Enum.ToObject(typeof(TState), cells[i]);
            Refresh();
        }

        public void BeginAction() => _current ??= new List<(int, TState)>();

        public void EndAction()
        {
            if (_current == null) return;
            if (StrictMistakes && RejectMistake()) return;
            if (_current.Count > 0) _undo.Push(_current);
            _current = null;
            Refresh();
        }

        public void Undo()
        {
            if (!CanUndo) return;
            var action = _undo.Pop();
            for (var i = action.Count - 1; i >= 0; i--)
            {
                Cells[action[i].index] = action[i].previous;
                TileChanged?.Invoke(action[i].index);
            }
            UndoCount++;
            Refresh();
        }

        /// <summary>Xóa mọi ô người chơi đã điền; vẫn hoàn tác được.</summary>
        public void Clear()
        {
            if (IsSolved) return;
            BeginAction();
            for (var i = 0; i < Cells.Length; i++)
                if (IsEditable(i))
                    Set(i, default);
            EndAction();
        }

        /// <summary>Nếu action vừa rồi tạo ra ô phạm luật: trả mọi ô về như cũ, không ghi vào lịch sử hoàn tác.</summary>
        private bool RejectMistake()
        {
            var wrong = -1;
            var violations = FindConflicts();
            foreach (var (index, _) in _current)
                if (IsEditable(index) && !Comparer.Equals(Cells[index], default) && violations[index])
                {
                    wrong = index;
                    break;
                }
            if (wrong < 0) return false;

            var action = _current;
            _current = null;
            for (var i = action.Count - 1; i >= 0; i--)
            {
                Cells[action[i].index] = action[i].previous;
                TileChanged?.Invoke(action[i].index);
            }
            MistakeMade?.Invoke(wrong);
            Refresh();
            return true;
        }

        /// <summary>Đổi một ô bên trong một action. Gọi ngoài BeginAction/EndAction sẽ bị bỏ qua.</summary>
        protected void Set(int index, TState state)
        {
            if (_current == null || IsSolved || Frozen || Comparer.Equals(Cells[index], state)) return;
            if (InputFilter != null && !_bypassFilter && !InputFilter(index))
            {
                // Một nét kéo có thể chạm nhiều ô bị chặn: chỉ báo một lần mỗi khung hình.
                if (UnityEngine.Time.frameCount != _rejectedFrame)
                {
                    _rejectedFrame = UnityEngine.Time.frameCount;
                    InputRejected?.Invoke(index);
                }
                return;
            }
            _current.Add((index, Cells[index]));
            Cells[index] = state;
            TileChanged?.Invoke(index);
        }

        /// <summary>Gán trạng thái ban đầu (ô cho sẵn), không đi vào lịch sử hoàn tác.</summary>
        protected void SetInitial(int index, TState state) => Cells[index] = state;

        /// <summary>Báo cho view vẽ lại khi một tùy chọn hiển thị đổi (ví dụ bật/tắt hiện lỗi).</summary>
        protected void Refresh()
        {
            Conflicts = FindConflicts();
            if (!IsSolved && CheckSolved())
            {
                IsSolved = true;
                Changed?.Invoke();
                Solved?.Invoke();
                return;
            }
            Changed?.Invoke();
        }
    }
}
