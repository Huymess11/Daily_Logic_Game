using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Games;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Cửa sổ chơi dùng chung cho mọi trò: thanh trên (thoát, tiêu đề, đồng hồ), bàn chơi vuông ở giữa,
    /// nút công cụ và tùy chọn ở dưới. Cửa sổ chỉ biết IPuzzleBoard; bàn cụ thể do IBoardViewFactory dựng.
    /// </summary>
    public sealed class GameWindow : UiWindow<GameSession>
    {
        private Text _title;
        private Text _timer;
        private Text _hint;
        private Button _undo;
        private Button _clear;
        private RectTransform _boardHolder;
        private RectTransform _optionsRow;
        private readonly List<(BoardOption option, Text label)> _optionLabels = new();
        private GameSession _session;

        /// <summary>Ván đang hiển thị (dùng cho test tự động chơi thử).</summary>
        public GameSession CurrentSession => _session;
        private float _elapsed;
        private SessionSaveService _saves;
        private GameObject _tacticPanel;
        private Text _tacticTitle;
        private Text _tacticText;
        private Text _tacticApplyLabel;
        private TacticHint _tactic;
        private GameObject _hintButton;
        private GameObject _tools;
        private GameObject _coachPanel;
        private TutorialHand _hand;
        private System.Collections.Generic.Dictionary<int, RectTransform> _cells;
        private Text _coachTitle;
        private Text _coachText;
        private GameObject _coachButton;
        private Text _coachButtonLabel;
        private Coroutine _mistakeFlash;
        private RectTransform _boardFrame;
        private MascotBounce _mascot;
        private FxLayer _fx;
        private int _burstFrame, _burstCount;

        /// <summary>Chuỗi nước đi sát nhau: mỗi nước cao hơn một bậc gam trưởng, nghe "lên dần" như đang vào nhịp.</summary>
        private int _streak;
        private float _lastMoveAt = -10f;
        private static readonly int[] StreakSteps = { 0, 2, 4, 5, 7, 9, 11, 12 };
        private const float StreakWindow = 1.6f;

        /// <summary>Số mục tiêu nhỏ đã xong ở lần đổi trước (IPuzzleBoard.CompletedGoals); -1 = trò không đếm.</summary>
        private int _goals = -1;
        private Image _boardRing;
        private readonly HashSet<RectTransform> _edged = new();

        private const int BoardCorner = 34;
        private static Sprite _boardMask, _boardRingSprite;
        private Image _clipImage;
        private Mask _clipMask;
        private static Sprite BoardMaskSprite => _boardMask ??= Raster.RoundedRect(BoardCorner, 0f);

        /// <summary>Viền bo tròn dày 7px, cùng bán kính góc với khung cắt bàn chơi.</summary>
        private static Sprite BoardRingSprite => _boardRingSprite ??= CreateRing(BoardCorner, 7f);

        private static Sprite CreateRing(int radius, float thickness)
        {
            var size = radius * 2 + 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                var a = Mathf.Clamp01(radius - d + 0.5f) * Mathf.Clamp01(d - (radius - thickness) + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
        }

        /// <summary>Trò có lưới phủ kín bàn: vẽ viền mực bo tròn quanh mép lưới.</summary>
        private static readonly HashSet<string> RingedGames = new() { "stars", "duo", "rects", "plumb", "tetra", "trail", "slide" };

        [Inject]
        public void Construct(SessionSaveService saves, FeedbackService feedback)
        {
            _saves = saves;
            _feedback = feedback;
        }

        /// <summary>Âm thanh + rung cho từng sự kiện của ván.</summary>
        private FeedbackService _feedback;

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);

            // Thanh trên
            var top = UiFactory.Rect("TopBar", Root);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-96, 130);
            top.anchoredPosition = new Vector2(0, -90);

            var back = Ui.Button("Back", top, Loc.T("Thoát"), () => _session?.Bridge.Quit(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 36);
            Anchor((RectTransform)back.transform, 0, 0.2f);
            _title = Ui.Label("Title", top, "", 40, ColorRole.TextPrimary, bold: true);
            Anchor(_title.rectTransform, 0.22f, 0.72f);
            _title.resizeTextForBestFit = true;
            _title.resizeTextMinSize = 26;
            _title.resizeTextMaxSize = 40;
            _timer = Ui.Label("Timer", top, "00:00", 48, ColorRole.TextPrimary, TextAnchor.MiddleRight, bold: true);
            Anchor(_timer.rectTransform, 0.72f, 1f);
            // "Mạng 2/3" dài hơn "03:04": cho chữ tự co thay vì xuống dòng.
            _timer.horizontalOverflow = HorizontalWrapMode.Overflow;
            _timer.resizeTextForBestFit = true;
            _timer.resizeTextMinSize = 28;
            _timer.resizeTextMaxSize = 48;

            // Vùng bàn chơi: luôn vuông, co theo khoảng trống còn lại
            var peek = Ui.MascotPeek;
            var area = UiFactory.Stretch(UiFactory.Rect("BoardArea", Root), 56, peek != null ? 330 : 280, 56, 560);
            var boardFrame = UiFactory.Rect("BoardFrame", area);
            _boardFrame = boardFrame;
            var fitter = boardFrame.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fitter.aspectRatio = 1f;
            // Khung thẻ chung cho mọi trò: cùng bo góc, bóng đổ và khoảng đệm, bàn chơi nằm gọn bên trong.
            var card = Ui.Panel("BoardCard", boardFrame, ColorRole.SurfaceAlt); // khác màu ô (Surface) để ô trống vẫn thấy rõ
            UiFactory.Stretch(card.rectTransform);
            card.raycastTarget = false;
            _boardHolder = UiFactory.Stretch(UiFactory.Rect("BoardHolder", boardFrame), 22, 22, 22, 22);
            // Bo tròn góc bàn chơi của mọi trò (lưới ô vuông cũng có góc tròn, nhìn mềm và béo hơn).
            var roundClip = _boardHolder.gameObject.AddComponent<Image>();
            roundClip.sprite = BoardMaskSprite;
            roundClip.type = Image.Type.Sliced;
            roundClip.raycastTarget = false;
            _clipImage = roundClip;
            _clipMask = _boardHolder.gameObject.AddComponent<Mask>();
            _clipMask.showMaskGraphic = false;
            // Viền mực bo tròn vẽ đè mép bàn lưới (khung lưới của trò bị góc tròn cắt mỏng đi).
            _boardRing = UiFactory.Stretch(UiFactory.Rect("BoardRing", boardFrame), 22, 22, 22, 22).gameObject.AddComponent<Image>();
            _boardRing.sprite = BoardRingSprite;
            _boardRing.type = Image.Type.Sliced;
            _boardRing.raycastTarget = false;
            if (peek != null)
            {
                // Con vật nằm sau thẻ bàn chơi, chỉ phần đầu và chân trước nhô lên khỏi mép trên.
                // Khung cắt ngay mép trên bàn: con vật nhảy lên cao cũng không lộ phần dưới bị cắt của ảnh.
                var clip = UiFactory.Rect("MascotClip", boardFrame);
                clip.SetAsFirstSibling();
                clip.anchorMin = clip.anchorMax = new Vector2(1, 1);
                clip.pivot = new Vector2(1, 0);
                clip.sizeDelta = new Vector2(320, 300);
                clip.anchoredPosition = new Vector2(0, -6);
                clip.gameObject.AddComponent<RectMask2D>();
                var mascot = UiFactory.Rect("Mascot", clip);
                mascot.anchorMin = mascot.anchorMax = new Vector2(1, 0);
                mascot.pivot = new Vector2(1, 0);
                mascot.sizeDelta = new Vector2(210, 105);
                mascot.anchoredPosition = new Vector2(-36, -16);
                var image = mascot.gameObject.AddComponent<Image>();
                image.sprite = peek;
                image.preserveAspect = true;
                image.raycastTarget = false;
                _mascot = mascot.gameObject.AddComponent<MascotBounce>();
            }

            _hint = Ui.Label("Hint", Root, "", 32, ColorRole.TextSecondary);
            AnchorBottom(_hint.rectTransform, 470, 60);

            var tools = UiFactory.Rect("Tools", Root);
            _tools = tools.gameObject;
            AnchorBottom(tools, 300, 130);
            UiFactory.Horizontal(tools.gameObject, 24);
            _undo = Ui.Button("Undo", tools, Loc.T("Hoàn tác"), () =>
            {
                _lastMoveAt = -10f; // hoàn tác thì chuỗi cao độ bắt đầu lại từ nốt gốc
                _session?.Board.Undo();
            }, ColorRole.Surface, ColorRole.TextPrimary, 36);
            _clear = Ui.Button("Clear", tools, Loc.T("Xóa hết"), () => _session?.Board.Clear(), ColorRole.Surface, ColorRole.TextPrimary, 36);
            _hintButton = Ui.Button("Hint", tools, Loc.T("Gợi ý"), ShowTactic, ColorRole.Surface, ColorRole.TextPrimary, 36).gameObject;
            Ui.Button("Rules", tools, Loc.T("Luật chơi"), () => Windows.Open<RulesWindow, IPuzzleGame>(_session.Game),
                ColorRole.Surface, ColorRole.TextPrimary, 36);

            _optionsRow = UiFactory.Rect("Options", Root);
            AnchorBottom(_optionsRow, 140, 120);
            UiFactory.Horizontal(_optionsRow.gameObject, 24);

            BuildTacticPanel();
            BuildCoachPanel();
            _fx = FxLayer.Create(Root);
            _hand = TutorialHand.Create(Root);
        }

        /// <summary>Bảng hướng dẫn (chỉ hiện ở ván hướng dẫn): thay cho hàng công cụ ở phía dưới.</summary>
        private void BuildCoachPanel()
        {
            var panel = Ui.Panel("CoachPanel", Root, ColorRole.Surface);
            AnchorBottom(panel.rectTransform, 40, 520);
            UiFactory.Vertical(panel.gameObject, 16, new RectOffset(48, 48, 36, 36));
            _coachTitle = Ui.Label("Title", panel.transform, "", 42, ColorRole.AccentInk, TextAnchor.MiddleLeft, bold: true);
            Ui.Size(_coachTitle, 60);
            _coachText = Ui.Label("Text", panel.transform, "", 33, ColorRole.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_coachText, 236);
            _coachText.resizeTextForBestFit = true;
            _coachText.resizeTextMinSize = 24;
            _coachText.resizeTextMaxSize = _coachText.fontSize;
            _coachText.lineSpacing = 0.95f;

            var buttons = UiFactory.Rect("Buttons", panel.transform);
            Ui.Size(buttons, 120);
            UiFactory.Horizontal(buttons.gameObject, 24);
            var next = Ui.Button("Next", buttons, "", () => _session?.Coach.Continue(), fontSize: 38);
            _coachButton = next.gameObject;
            _coachButtonLabel = next.GetComponentInChildren<Text>();
            Ui.Button("Skip", buttons, Loc.T("Bỏ qua hướng dẫn"), () => _session?.Bridge.Quit(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 34);

            _coachPanel = panel.gameObject;
            _coachPanel.SetActive(false);
        }

        private void RefreshCoach()
        {
            var coach = _session.Coach;
            var active = coach.IsActive;
            _coachPanel.SetActive(active);
            _tools.SetActive(!active);
            _optionsRow.gameObject.SetActive(!active);
            _hint.gameObject.SetActive(!active);
            if (!active) return;

            _coachPanel.transform.SetAsLastSibling();
            _coachTitle.text = coach.Title;
            _coachText.text = coach.Text;
            _coachButton.SetActive(coach.ButtonLabel != null);
            _coachButtonLabel.text = coach.ButtonLabel ?? "";
        }

        /// <summary>Bảng giải thích gợi ý chiến thuật, đè lên vùng công cụ; bàn chơi vẫn nhìn thấy để xem ô được tô.</summary>
        private void BuildTacticPanel()
        {
            var panel = Ui.Panel("TacticPanel", Root, ColorRole.Surface);
            AnchorBottom(panel.rectTransform, 50, 500);
            UiFactory.Vertical(panel.gameObject, 18, new RectOffset(48, 48, 36, 36));
            _tacticTitle = Ui.Label("Title", panel.transform, "", 42, ColorRole.AccentInk, TextAnchor.MiddleLeft, bold: true);
            Ui.Size(_tacticTitle, 60);
            _tacticText = Ui.Label("Text", panel.transform, "", 33, ColorRole.TextPrimary, TextAnchor.UpperLeft);
            Ui.Size(_tacticText, 212);

            var buttons = UiFactory.Rect("Buttons", panel.transform);
            Ui.Size(buttons, 120);
            UiFactory.Horizontal(buttons.gameObject, 24);
            var apply = Ui.Button("Apply", buttons, "", ApplyTactic, fontSize: 38);
            _tacticApplyLabel = apply.GetComponentInChildren<Text>();
            Ui.Button("Close", buttons, Loc.T("Đóng"), CloseTactic, ColorRole.SurfaceAlt, ColorRole.TextPrimary, 38);

            _tacticPanel = panel.gameObject;
            _tacticPanel.SetActive(false);
        }

        protected override void OnShow()
        {
            if (_session == Params) return; // quay lại từ popup: giữ nguyên ván
            Unbind();
            _session = Params;
            _elapsed = _session.ElapsedAtStart;
            _timer.text = UiFactory.FormatTime(_elapsed);
            _title.text = _session.Bridge.Title;
            _hint.text = _session.Game.ControlsHint;
            CloseTactic();

            // Tách bàn cũ ra khỏi khung ngay (Destroy chỉ chạy cuối khung hình), để dò ô bên dưới không nhặt nhầm ô của bàn cũ.
            var old = new List<Transform>();
            foreach (Transform child in _boardHolder) old.Add(child);
            foreach (var child in old)
            {
                child.gameObject.SetActive(false);
                child.SetParent(null, false);
                Destroy(child.gameObject);
            }
            _session.ViewFactory.Create(Ui, _boardHolder);
            // Chỉ bàn lưới kín mép mới cần cắt góc tròn; trò có quân bay nhảy (Stack, Trio, Recall...) không bị cắt.
            var ringed = RingedGames.Contains(_session.Game.Id);
            _boardRing.gameObject.SetActive(ringed);
            _clipMask.enabled = ringed;
            _clipImage.enabled = ringed;
            _boardRing.color = Ui.Theme.Ink;
            _cells = TutorialHand.IndexCells(_boardHolder);
            // Bàn lưới: mỗi ô tự mang viền mảnh nằm đúng trong khe giữa các ô, nên ô nảy to lên vẫn có viền.
            _edged.Clear();
            if (_session.Game.Id is not ("slide" or "isles"))
                foreach (var cell in _cells.Values)
                    if (GridEdge.Attach(cell, Ui.Theme)) _edged.Add(cell);
            _hand.Hide();
            BuildOptions();

            _hintButton.SetActive(_session.Rules.HintsAllowed);
            _session.Board.Changed += HandleBoardChanged;
            _session.Board.Solved += HandleSolved;
            _session.Board.MistakeMade += HandleMistake;
            _session.Board.InputRejected += HandleInputRejected;
            _session.Board.TileChanged += HandleTile;
            _streak = 0;
            _goals = _session.Board.CompletedGoals;
            _session.LoseCondition.Changed += HandleLoseConditionChanged;
            _session.LoseCondition.Lost += HandleLost;
            _session.Coach.Changed += RefreshCoach;
            RefreshCoach();
            if (_session.Coach.IsActive) _session.Coach.Begin();
            Ui.SetRole(_timer, ColorRole.TextPrimary);
            RefreshTools();
            RefreshHud();
        }

        /// <summary>Thanh trên: đồng hồ đếm ngược / số mạng nếu có điều kiện thua, nếu không thì thời gian đã chơi.</summary>
        private void RefreshHud()
        {
            var lose = _session.LoseCondition;
            _timer.text = lose.IsActive ? lose.HudText : UiFactory.FormatTime(_elapsed);
        }

        private void HandleLoseConditionChanged()
        {
            RefreshHud();
            // Được cứu (thêm giờ, thêm mạng): mở khóa bàn để chơi tiếp.
            if (!_session.LoseCondition.IsLost && _session.Board.Frozen) _session.Board.Frozen = false;
        }

        private void HandleLost()
        {
            _feedback.Play(FeedbackEvent.Lose);
            _session.Board.Frozen = true;
            CloseTactic();
            var session = _session;
            session.Bridge.Lose(new GameResult(session.Game.Id, _elapsed, session.Board.UndoCount, session.Board.HintCount,
                session.Board.Snapshot().Length),
                session.LoseCondition);
        }

        /// <summary>Đi sai ở chế độ ba mạng: chữ số mạng nháy đỏ.</summary>
        private void HandleMistake(int index)
        {
            _feedback.Play(FeedbackEvent.Mistake);
            Wobble.Play(_boardFrame, 2.5f);
            if (_mistakeFlash != null) StopCoroutine(_mistakeFlash);
            _mistakeFlash = StartCoroutine(FlashMistake());
        }

        /// <summary>Chạm vào ô đang bị khóa (ngoài bước hướng dẫn): "bụp" nhẹ và ô lắc, thay vì im lặng.</summary>
        private void HandleInputRejected(int index)
        {
            _feedback.Play(FeedbackEvent.Nope);
            _streak = 0;
            if (_cells != null && _cells.TryGetValue(index, out var cell) && cell != null) Wobble.Play(cell, 6f);
        }

        private IEnumerator FlashMistake()
        {
            Ui.SetRole(_timer, ColorRole.Error);
            yield return Tween.Pop(_timer.transform, 1.25f, 0.3f);
            yield return new WaitForSecondsRealtime(0.4f);
            Ui.SetRole(_timer, ColorRole.TextPrimary);
            _mistakeFlash = null;
        }

        protected override void OnHide()
        {
            CloseTactic();
            SaveProgress();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveProgress();
        }

        private void HandleBoardChanged()
        {
            // Bàn đổi (người chơi tự đi, hoặc vừa áp dụng gợi ý) thì gợi ý đang xem không còn đúng nữa.
            CloseTactic();
            if (!_session.Board.IsSolved)
            {
                var now = Time.unscaledTime;
                _streak = now - _lastMoveAt <= StreakWindow ? Mathf.Min(_streak + 1, StreakSteps.Length - 1) : 0;
                _lastMoveAt = now;
                var goals = _session.Board.CompletedGoals;
                var reached = _goals >= 0 && goals > _goals;
                _goals = goals;
                // Xong thêm một mục tiêu nhỏ (hàng, vùng, đảo...): tiếng "ting" + con vật nhảy cao hơn, thay cho tiếng chạm.
                _feedback.Play(reached ? FeedbackEvent.Goal : FeedbackEvent.Tap, StreakSteps[_streak]);
                if (_mascot != null)
                {
                    if (reached) _mascot.Hop(30f, 1, 0.34f);
                    else _mascot.Hop(16f, 1, 0.28f);
                }
                if (reached) Punch.Play(_boardFrame, 0.025f, 0.25f);
            }
            RefreshTools();
            SaveProgress();
        }

        /// <summary>Lưu sau mỗi nước đi, khi thoát và khi app vào nền. Ván đã giải thì xóa save.</summary>
        private void SaveProgress()
        {
            if (_session == null || !_session.Rules.SaveProgress) return;
            _saves.Save(_session.Game.Id, _session.Request, _session.Board, _elapsed);
        }

        private void ShowTactic()
        {
            if (_session == null || _session.Board.IsSolved) return;
            _tactic = _session.Board.FindTactic();
            if (_tactic == null) return;
            _tacticTitle.text = _tactic.Title;
            _tacticText.text = _tactic.Explanation;
            _tacticApplyLabel.text = _tactic.IsReveal ? Loc.T("Điền ô này") : Loc.T("Áp dụng");
            _tacticPanel.SetActive(true);
            _tacticPanel.transform.SetAsLastSibling();
            _session.Board.PreviewTactic(_tactic);
        }

        private void ApplyTactic()
        {
            var tactic = _tactic;
            CloseTactic();
            _session?.Board.ApplyTactic(tactic);
            _feedback.Play(FeedbackEvent.Hint);
        }

        private void CloseTactic()
        {
            if (_tacticPanel != null) _tacticPanel.SetActive(false);
            if (_tactic != null) _session?.Board.PreviewTactic(null);
            _tactic = null;
        }

        private void BuildOptions()
        {
            foreach (Transform child in _optionsRow) Destroy(child.gameObject);
            _optionLabels.Clear();
            foreach (var option in _session.Board.Options)
            {
                var button = Ui.Button("Option", _optionsRow, "", () =>
                {
                    option.Set(!option.Get());
                    RefreshTools();
                }, ColorRole.SurfaceAlt, ColorRole.TextPrimary, 34);
                _optionLabels.Add((option, button.GetComponentInChildren<Text>()));
            }
        }

        private void Update()
        {
            UpdateHand();
            // Gợn sóng ở chỗ ngón tay chạm lên bàn chơi.
            if (_fx != null && _session != null && !_session.Board.IsSolved && Windows.Current == this && Input.GetMouseButtonDown(0)
                && RectTransformUtility.RectangleContainsScreenPoint(_boardFrame, Input.mousePosition, null))
            {
                var accent = Ui.Theme.Get(ColorRole.Accent);
                _fx.Ripple(_fx.ScreenToLocal(Input.mousePosition), Ui.Ring, new Color(accent.r, accent.g, accent.b, 0.6f), 90f);
            }
            if (_session == null || _session.Board.IsSolved || _session.Board.Frozen || Windows.Current != this) return;
            _elapsed += Time.unscaledDeltaTime;
            _session.LoseCondition.Tick(Time.unscaledDeltaTime);
            if (_session != null) RefreshHud();
        }

        /// <summary>Hướng dẫn: bàn tay chỉ vào ô cần thao tác; không có ô thì chỉ vào nút tiếp tục của bảng hướng dẫn.</summary>
        private void UpdateHand()
        {
            if (_hand == null) return;
            var coach = _session?.Coach;
            if (coach == null || !coach.IsActive || Windows.Current != this)
            {
                if (_hand.gameObject.activeSelf) _hand.Hide();
                return;
            }
            var targets = new System.Collections.Generic.List<RectTransform>();
            foreach (var index in coach.PointerTargets)
                if (_cells != null && _cells.TryGetValue(index, out var cell) && cell != null) targets.Add(cell);
            if (targets.Count > 0)
            {
                var game = _session.Game;
                if (!game.TutorialDrag) targets = targets.GetRange(0, 1);
                else if (game.TutorialDragCorners && targets.Count > 2) targets = new System.Collections.Generic.List<RectTransform> { targets[0], targets[targets.Count - 1] };
                _hand.Point(targets, game.TutorialDrag);
                return;
            }
            if (coach.ButtonLabel != null && _coachButton.activeInHierarchy)
            {
                _hand.Point(new[] { (RectTransform)_coachButton.transform }, false, new Vector2(0.3f, 0.2f), fromAbove: true);
                return;
            }
            _hand.Hide();
        }

        private void RefreshTools()
        {
            var board = _session.Board;
            _undo.interactable = board.CanUndo;
            _clear.interactable = !board.IsSolved;
            foreach (var (option, label) in _optionLabels)
                label.text = $"{option.Label}: {(option.Get() ? Loc.T("Bật") : Loc.T("Tắt"))}";
        }

        private void HandleSolved()
        {
            _feedback.Play(FeedbackEvent.Win);
            Celebrate();
            StartCoroutine(FinishAfterCelebration());
        }

        /// <summary>Một ô vừa đổi: ô nảy dẻo và bắn vài hạt màu quanh nó.</summary>
        private void HandleTile(int index)
        {
            if (_session != null && _session.Game.OwnTileFx) return;
            if (_fx == null || _cells == null || !_cells.TryGetValue(index, out var cell) || cell == null || !cell.gameObject.activeInHierarchy) return;
            if (Time.frameCount != _burstFrame)
            {
                _burstFrame = Time.frameCount;
                _burstCount = 0;
            }
            if (++_burstCount > 3) return; // xóa hết / hoàn tác nhiều ô một lúc: không bắn hạt hàng loạt
            RaiseAmongCells(cell);
            Punch.Play(cell, 0.14f, 0.3f);
            var theme = Ui.Theme;
            var size = Mathf.Min(cell.rect.width, cell.rect.height);
            _fx.Burst(_fx.LocalOf(cell), Ui.Circle,
                new[] { FxLayer.Vivid(theme.Get(ColorRole.Accent)), FxLayer.Vivid(theme.Region(index)), FxLayer.Vivid(theme.Region(index + 3)) },
                7, Mathf.Clamp(size * 3.5f, 260f, 520f), Mathf.Clamp(size * 0.16f, 10f, 22f), 0.45f, -1200f);
        }

        /// <summary>
        /// Ô lưới đang nảy được vẽ sau mọi ô cùng lưới (nhưng vẫn trước đường đi, số... nằm sau các ô),
        /// nên ô phóng to đè lên ô bên cạnh và viền của nó hiện đủ bốn cạnh.
        /// </summary>
        private void RaiseAmongCells(RectTransform cell)
        {
            if (!_edged.Contains(cell)) return;
            var parent = cell.parent;
            var last = -1;
            foreach (var other in _edged)
                if (other != null && other.parent == parent) last = Mathf.Max(last, other.GetSiblingIndex());
            if (last > cell.GetSiblingIndex()) cell.SetSiblingIndex(last);
        }

        /// <summary>Thắng: pháo giấy bắn tung, các ô nảy lần lượt từ tâm ra như gợn sóng, con vật nhảy cẫng.</summary>
        private void Celebrate()
        {
            if (_mascot != null) _mascot.Hop(48f, 3, 0.36f);
            Punch.Play(_boardFrame, 0.05f, 0.45f);
            if (_fx == null) return;
            var theme = Ui.Theme;
            var colors = new List<Color> { FxLayer.Vivid(theme.Get(ColorRole.Accent)), theme.Get(ColorRole.SymbolA), theme.Get(ColorRole.SymbolB) };
            for (var r = 0; r < 6; r++) colors.Add(FxLayer.Vivid(theme.Region(r)));
            _fx.Confetti(_boardFrame, colors, 80);
            if (_cells == null) return;
            var center = _fx.LocalOf(_boardFrame);
            var far = 1f;
            foreach (var c in _cells.Values)
                if (c != null) far = Mathf.Max(far, Vector2.Distance(_fx.LocalOf(c), center));
            foreach (var c in new HashSet<RectTransform>(_cells.Values))
                if (c != null) Punch.Play(c, 0.2f, 0.34f, Vector2.Distance(_fx.LocalOf(c), center) / far * 0.5f);
        }

        private IEnumerator FinishAfterCelebration()
        {
            Windows.Lock();
            yield return new WaitForSecondsRealtime(1.3f);
            Windows.Unlock();
            var session = _session;
            session.Bridge.Finish(new GameResult(session.Game.Id, _elapsed, session.Board.UndoCount, session.Board.HintCount,
                session.Board.Snapshot().Length));
        }

        private void Unbind()
        {
            if (_session == null) return;
            _session.Board.Changed -= HandleBoardChanged;
            _session.Board.Solved -= HandleSolved;
            _session.Board.MistakeMade -= HandleMistake;
            _session.Board.InputRejected -= HandleInputRejected;
            _session.Board.TileChanged -= HandleTile;
            _session.LoseCondition.Changed -= HandleLoseConditionChanged;
            _session.LoseCondition.Lost -= HandleLost;
            _session.Coach.Changed -= RefreshCoach;
        }

        private static void Anchor(RectTransform rt, float minX, float maxX)
        {
            rt.anchorMin = new Vector2(minX, 0);
            rt.anchorMax = new Vector2(maxX, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void AnchorBottom(RectTransform rt, float bottom, float height)
        {
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(-112, height);
            rt.anchoredPosition = new Vector2(0, bottom);
        }
    }
}
