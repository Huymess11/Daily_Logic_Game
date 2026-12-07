using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Sudoku
{
    /// <summary>
    /// Sudoku 9×9. Như game gốc, Sudoku không có Journey mà có đề ngày (1 đề mỗi ngày) và 3 gói đề 5 / 20 / 20 đề;
    /// ở đây 3 gói đề nằm trong chế độ luyện tập dưới dạng 3 bậc.
    /// </summary>
    public sealed class SudokuGame : IPuzzleGame
    {
        public const string GameId = "sudoku";

        public string Id => GameId;
        public string DisplayName => "Sudoku";

        public string Summary => Loc.T("Điền số 1 tới 9 để mỗi hàng, mỗi cột và mỗi khối 3×3 có đủ chín số, không lặp lại.");

        public string Rules =>
            Loc.T("1. Mỗi hàng có đủ các số từ 1 tới 9, không lặp lại.\n") +
            Loc.T("2. Mỗi cột có đủ các số từ 1 tới 9, không lặp lại.\n") +
            Loc.T("3. Mỗi khối 3×3 viền đậm có đủ các số từ 1 tới 9, không lặp lại.\n\n") +
            Loc.T("Mẹo: tìm ô mà hàng, cột và khối của nó đã có tám số khác nhau.");

        public string ControlsHint => Loc.T("Chạm một ô rồi chạm số ở dưới để điền. Chạm lại số đó hoặc nút X để xóa.");

        public int SizeFor(DateId date) => SudokuLevel.Size;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Sudoku"), Loc.T("Mục tiêu: điền số 1 tới 9 vào các ô trống.")),
            (Loc.T("Luật"), Loc.T("Mỗi hàng, mỗi cột và mỗi khối 3×3 viền đậm phải có đủ chín số, không số nào lặp lại.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô trống để chọn, rồi chạm số ở hàng phím bên dưới. Chạm lại số đó hoặc nút X để xóa.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, ô tô đậm là ô bạn cần điền.")),
        };

        public string TutorialMoveHint(int value) => Loc.F("chọn ô rồi chạm số {0}", value);

        /// <summary>Game gốc chỉ có 1 đề Sudoku mỗi ngày.</summary>
        public int DailyPuzzles => 1;

        /// <summary>Mỗi bậc 300 màn sinh tự động; 3 gói đề (màn Gói đề) cũng lấy độ khó theo 3 bậc này.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Khởi động"), Loc.T("Chỉ cần tìm ô còn một số"), SudokuLevel.Size, 1, 1, 300),
            new TrainingTier(Loc.T("Vừa sức"), Loc.T("Cần tìm chỗ duy nhất cho một số"), SudokuLevel.Size, 1, 2, 300),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Cần loại trừ theo cặp, theo khối và thử"), SudokuLevel.Size, 3, 5, 300),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", SudokuLevel.Size, 1, 1);

        /// <summary>Số ô cho sẵn mục tiêu theo độ khó: càng ít số cho sẵn càng cần suy luận sâu.</summary>
        private static int CluesFor(TrainingTier tier) => tier.MinGrade switch { >= 3 => 22, 2 => 28, _ => 38 };

        public SudokuLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return SudokuGenerator.Generate(request.Date.Value * 73 + 29, 30);
            if (request.Mode == PlayMode.Tutorial) return SudokuGenerator.Generate(2026, 62);
            var tier = TrainingTiers[request.Tier];
            return PuzzleGrader.FindLevel(tier, PuzzleGrader.SeedFor(Id, request),
                s => SudokuGenerator.Generate(s, CluesFor(tier)), level => new SudokuBoardModel(level), maxAttempts: 30);
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<SudokuBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<SudokuViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class SudokuViewFactory : IBoardViewFactory
    {
        private readonly SudokuBoardModel _model;

        public SudokuViewFactory(SudokuBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("SudokuBoard", parent), 4, 4, 4, 4);
            rt.gameObject.AddComponent<SudokuBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Sudoku: lưới 9×9 ở trên (viền đậm mỗi khối 3×3), hàng phím 1-9 và X ở dưới cùng vùng vuông.
    /// Ô chọn tô màu nhấn; các ô cùng số với ô chọn tô nhạt để dễ dò.
    /// </summary>
    public sealed class SudokuBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private SudokuBoardModel _model;
        private SudokuTileView[] _tiles;
        private IDisposable _themeSubscription;
        private int _selected = -1;

        public void Build(UiFactory ui, SudokuBoardModel model)
        {
            _ui = ui;
            _model = model;

            var grid = UiFactory.Rect("Grid", transform);
            grid.anchorMin = new Vector2(0.07f, 0.14f);
            grid.anchorMax = new Vector2(0.93f, 1f);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            var lines = _ui.Panel("Lines", grid, ColorRole.Border, rounded: false);
            UiFactory.Stretch(lines.rectTransform, -4, -4, -4, -4);

            _tiles = new SudokuTileView[81];
            for (var i = 0; i < 81; i++) _tiles[i] = CreateTile(grid, i);

            var pad = UiFactory.Rect("Pad", transform);
            pad.anchorMin = new Vector2(0, 0);
            pad.anchorMax = new Vector2(1, 0.11f);
            pad.offsetMin = pad.offsetMax = Vector2.zero;
            UiFactory.Horizontal(pad.gameObject, 8);
            for (var d = 1; d <= 9; d++)
            {
                var digit = d;
                _ui.Button("Digit_" + d, pad, d.ToString(), () => Press(digit), ColorRole.Surface, ColorRole.TextPrimary, 40);
            }
            _ui.Button("Erase", pad, "X", () => Press(0), ColorRole.SurfaceAlt, ColorRole.TextSecondary, 40);

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private SudokuTileView CreateTile(RectTransform grid, int index)
        {
            int r = index / 9, c = index % 9;
            var rt = UiFactory.Rect($"Cell_{r}_{c}", grid);
            rt.anchorMin = new Vector2(c / 9f, 1f - (r + 1f) / 9f);
            rt.anchorMax = new Vector2((c + 1f) / 9f, 1f - r / 9f);
            // Đường kẻ dày giữa các khối 3×3.
            rt.offsetMin = new Vector2(c % 3 == 0 && c > 0 ? 2.5f : 1f, r % 3 == 2 && r < 8 ? 2.5f : 1f);
            rt.offsetMax = new Vector2(c % 3 == 2 && c < 8 ? -2.5f : -1f, r % 3 == 0 && r > 0 ? -2.5f : -1f);

            var tile = rt.gameObject.AddComponent<SudokuTileView>();
            tile.Background = rt.gameObject.AddComponent<Image>();
            _ui.ApplyCellTile(tile.Background);
            tile.Overlay = UiFactory.Stretch(UiFactory.Rect("Overlay", rt)).gameObject.AddComponent<Image>();
            tile.Overlay.raycastTarget = false;
            tile.Digit = _ui.Label("Digit", rt, "", 52, ColorRole.TextPrimary, bold: _model.Level.Givens[index] != 0);
            UiFactory.Stretch(tile.Digit.rectTransform, 2, 2, 2, 2);
            tile.Digit.resizeTextForBestFit = true;
            tile.Digit.resizeTextMinSize = 12;
            tile.Digit.resizeTextMaxSize = 52;
            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            for (var i = 0; i < 81; i++) Render(i);
        }

        private void Render(int index)
        {
            var theme = _ui.Theme;
            var tile = _tiles[index];
            var digit = _model.DigitAt(index);
            var given = _model.Level.Givens[index] != 0;
            tile.Background.color = theme.Get(given ? ColorRole.SurfaceAlt : ColorRole.Surface);
            tile.Digit.text = digit == 0 ? "" : digit.ToString();
            _ui.SetRole(tile.Digit, given ? ColorRole.TextPrimary : ColorRole.AccentInk);

            var overlay = Color.clear;
            var selectedDigit = _selected >= 0 ? _model.DigitAt(_selected) : 0;
            if (_selected >= 0 && (index == _selected || (selectedDigit != 0 && digit == selectedDigit)))
                overlay = WithAlpha(theme.Get(ColorRole.Accent), index == _selected ? 0.4f : 0.18f);
            if (_model.Conflicts[index]) overlay = WithAlpha(theme.Get(ColorRole.Error), 0.45f);
            var tactic = _model.PreviewedTactic;
            if (tactic != null && tactic.IsTarget(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.6f);
            else if (tactic != null && tactic.IsFocus(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.15f);
            tile.Overlay.color = overlay;
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        internal void Select(int index)
        {
            _selected = index;
            RenderAll();
        }

        private void Press(int digit)
        {
            if (_selected < 0) return;
            _model.Place(_selected, digit);
            RenderAll();
        }

        private void HandleTileChanged(int index)
        {
            RenderAll();
            if (_model.DigitAt(index) != 0) _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.12f, 0.15f));
        }

        private void HandleHinted(int index)
        {
            _selected = index;
            _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.18f, 0.3f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            _selected = -1;
            RenderAll();
            for (var i = 0; i < 81; i++)
                _tiles[i].StartCoroutine(Tween.Delay((i / 9 + i % 9) * 0.025f, Tween.Pop(_tiles[i].transform, 1.12f, 0.25f)));
            yield break;
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.TileChanged -= HandleTileChanged;
            _model.Changed -= RenderAll;
            _model.Solved -= HandleSolved;
            _model.Hinted -= HandleHinted;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class SudokuTileView : MonoBehaviour, IPointerClickHandler
    {
        internal int Index;
        internal SudokuBoardView Board;
        internal Image Background;
        internal Image Overlay;
        internal Text Digit;

        public void OnPointerClick(PointerEventData eventData) => Board.Select(Index);
    }
}
