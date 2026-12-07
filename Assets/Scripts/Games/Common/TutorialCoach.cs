using DailyLogic.Core;
using System;
using System.Collections.Generic;
using System.Linq;

namespace DailyLogic.Games
{
    /// <summary>
    /// "Huấn luyện viên" của một ván: một bảng hướng dẫn đi kèm bàn chơi.
    /// Ván thường không có (NoCoach); ván hướng dẫn dùng TutorialCoach.
    /// </summary>
    public interface ISessionCoach
    {
        bool IsActive { get; }
        string Title { get; }
        string Text { get; }

        /// <summary>Nhãn nút tiếp tục; null nghĩa là đang chờ người chơi tự thao tác trên bàn.</summary>
        string ButtonLabel { get; }

        event Action Changed;

        /// <summary>Các ô bàn tay hướng dẫn đang chỉ (rỗng = không chỉ ô nào trên bàn).</summary>
        IReadOnlyList<int> PointerTargets => Array.Empty<int>();

        void Begin();
        void Continue();
    }

    public sealed class NoCoach : ISessionCoach
    {
        public bool IsActive => false;
        public string Title => "";
        public string Text => "";
        public string ButtonLabel => null;
        public event Action Changed { add { } remove { } }
        public void Begin() { }
        public void Continue() { }
    }

    /// <summary>
    /// Hướng dẫn tương tác dựng trên gợi ý chiến thuật:
    /// 1. Vài màn giới thiệu luật và cách thao tác (bàn bị khóa).
    /// 2. Lặp: tìm bước suy luận tiếp theo, tô sáng, giải thích; người chơi tự chạm vào đúng các ô tô đậm
    ///    (chỉ những ô đó được phép sửa). Bước có nhiều ô (ví dụ đánh X cả hàng) thì có nút "Áp dụng" cho đỡ mệt.
    /// 3. Bàn giải xong thì ván kết thúc như bình thường, bridge của chế độ hướng dẫn lo phần còn lại.
    /// Không cần soạn tay từng bước cho từng trò: thêm trò mới là có hướng dẫn ngay.
    /// </summary>
    public sealed class TutorialCoach : ISessionCoach, IDisposable
    {
        /// <summary>Bước có nhiều ô hơn số này thì cho bấm "Áp dụng" thay vì chạm từng ô.</summary>
        public const int AutoApplyThreshold = 3;

        private enum Phase
        {
            Intro,
            WaitPlayer,
            WaitButton,
            Done,
        }

        private readonly IPuzzleBoard _board;
        private readonly IPuzzleGame _game;
        private readonly IReadOnlyList<(string title, string text)> _intro;
        private Phase _phase;
        private int _introIndex;
        private TacticHint _tactic;

        public bool IsActive => _phase != Phase.Done;
        public string Title { get; private set; } = "";
        public string Text { get; private set; } = "";
        public string ButtonLabel { get; private set; }
        public int GuidedSteps { get; private set; }

        /// <summary>Đang chờ người chơi tự thao tác: các ô của bước này chưa đúng giá trị (theo thứ tự nước đi).</summary>
        public IReadOnlyList<int> PointerTargets => _phase == Phase.WaitPlayer && _tactic != null
            ? _game.TutorialPointerTargets(_board, _tactic)
              ?? _tactic.Moves.Where(m => _board.ValueAt(m.index) != m.value).Select(m => m.index).Distinct().ToList()
            : Array.Empty<int>();

        public event Action Changed;

        public TutorialCoach(IPuzzleBoard board, IPuzzleGame game)
        {
            _board = board;
            _game = game;
            _intro = game.TutorialIntro;
            _board.InputFilter = _ => false;
            _board.Changed += HandleBoardChanged;
        }

        public void Begin()
        {
            _introIndex = 0;
            ShowIntro();
        }

        public void Continue()
        {
            switch (_phase)
            {
                case Phase.Intro:
                    _introIndex++;
                    if (_introIndex < _intro.Count) ShowIntro();
                    else NextTactic();
                    break;
                case Phase.WaitButton:
                    var tactic = _tactic;
                    _phase = Phase.Intro; // tạm thời bỏ qua sự kiện Changed do ApplyTactic phát ra
                    _board.ApplyTactic(tactic);
                    NextTactic();
                    break;
            }
        }

        private void ShowIntro()
        {
            _phase = Phase.Intro;
            var (title, text) = _intro[_introIndex];
            Title = title;
            Text = text;
            ButtonLabel = _introIndex + 1 < _intro.Count ? Loc.T("Tiếp") : Loc.T("Bắt đầu");
            _board.InputFilter = _ => false;
            Changed?.Invoke();
        }

        private void NextTactic()
        {
            if (_board.IsSolved)
            {
                Finish();
                return;
            }

            _tactic = _board.FindTactic();
            if (_tactic == null)
            {
                Finish();
                return;
            }

            GuidedSteps++;
            _board.PreviewTactic(_tactic);
            Title = Loc.F("Bước {0}: {1}", GuidedSteps, _tactic.Title);

            if (_tactic.Moves.Count > _game.TutorialHandsOnMoves)
            {
                _phase = Phase.WaitButton;
                _board.InputFilter = _ => false;
                Text = Loc.T("Bấm Áp dụng, các ô tô đậm sẽ được điền giúp bạn.") + "\n\n" + _tactic.Explanation;
                ButtonLabel = Loc.T("Áp dụng");
            }
            else
            {
                _phase = Phase.WaitPlayer;
                var targets = new HashSet<int>(_tactic.Moves.Select(m => m.index));
                _board.InputFilter = targets.Contains;
                var actions = string.Join(", ", _tactic.Moves.Select(m => _game.TutorialMoveHint(m.value)).Distinct());
                // Câu hành động ngắn lên đầu (theo bàn tay chỉ), lý do suy luận để sau.
                Text = Loc.F("Hãy {0} ở ô bàn tay đang chỉ.", actions) + "\n\n" + _tactic.Explanation;
                ButtonLabel = null;
            }
            Changed?.Invoke();
        }

        private void HandleBoardChanged()
        {
            if (_phase != Phase.WaitPlayer || _tactic == null) return;
            if (_tactic.Moves.All(m => _board.ValueAt(m.index) == m.value)) NextTactic();
        }

        private void Finish()
        {
            _phase = Phase.Done;
            _board.InputFilter = null;
            _board.PreviewTactic(null);
            Title = "";
            Text = "";
            ButtonLabel = null;
            Changed?.Invoke();
        }

        public void Dispose() => _board.Changed -= HandleBoardChanged;
    }
}
