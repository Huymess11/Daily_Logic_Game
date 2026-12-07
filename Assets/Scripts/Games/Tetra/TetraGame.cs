using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Tetra
{
    /// <summary>Tetra: thể loại LITS (mỗi vùng một khối 4 ô), tương ứng trò LITS của game gốc.</summary>
    public sealed class TetraGame : IPuzzleGame
    {
        public const string GameId = "tetra";

        public string Id => GameId;
        public string DisplayName => "Tetra";

        public string Summary =>
            Loc.T("Tô một khối 4 ô trong mỗi vùng: các khối nối liền nhau, không có ô 2×2 tô kín, hai khối cùng hình không sát nhau.");

        public string Rules =>
            Loc.T("1. Mỗi vùng tô đúng một khối 4 ô liền nhau: hình L, I, T hoặc S (xoay, lật vẫn tính cùng hình).\n") +
            Loc.T("2. Mọi ô tô trên lưới nối liền thành một khối.\n") +
            Loc.T("3. Không có ô vuông 2×2 nào tô kín.\n") +
            Loc.T("4. Hai khối cùng hình không được nằm sát cạnh nhau (ở hai vùng kề nhau).\n\n") +
            Loc.T("Khối đủ 4 ô và đúng hình sẽ đổi sang màu của hình đó, giúp nhận ra hai khối cùng hình.");

        public string ControlsHint => Loc.T("Chạm: tô, rồi X, rồi trống. Giữ và kéo để tô nhiều ô.");

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 5,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 6,
            _ => 7,
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Tetra"), Loc.T("Mục tiêu: trong mỗi vùng màu, tô một khối 4 ô liền nhau.")),
            (Loc.T("Bốn hình khối"), Loc.T("Khối có thể là hình L, I, T hoặc S. Khối vuông 2×2 không được dùng, và không chỗ nào trên lưới được có ô 2×2 tô kín.")),
            (Loc.T("Nối liền và khác hình"), Loc.T("Mọi ô tô phải nối liền thành một khối lớn. Hai khối cùng hình ở hai vùng kề nhau không được chạm cạnh.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô để tô, chạm lần nữa để đánh X (chắc chắn trống), lần nữa để xóa. Giữ và kéo để tô nhiều ô.")),
        };

        public string TutorialMoveHint(int value) => (TetraCell)value switch
        {
            TetraCell.Shaded => Loc.T("tô (chạm 1 lần)"),
            TetraCell.Cross => Loc.T("đánh X (chạm 2 lần)"),
            _ => Loc.T("xóa"),
        };

        /// <summary>Số màn mỗi bậc theo Journey của trò LITS trong game gốc: 246 / 202 / 108 / 239.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            // Bộ sinh đề bảo đảm một lời giải nhanh tới lưới 7×7; bậc khó hơn nhận đề cần suy luận sâu hơn.
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5"), 5, 1, 5, 246),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6"), 6, 1, 5, 202),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 7×7"), 7, 1, 5, 108),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 7×7, cần luật 2×2, khác hình và liền khối"), 7, 2, 5, 239),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 1);

        public TetraLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return TetraGenerator.Generate(SizeFor(request.Date), request.Date.Value * 71 + 23);
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => TetraGenerator.Generate(tier.Size, s), level => new TetraBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<TetraBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<TetraViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class TetraViewFactory : IBoardViewFactory
    {
        private readonly TetraBoardModel _model;

        public TetraViewFactory(TetraBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("TetraBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<TetraBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Tetra: ô tô theo màu vùng (kết cấu theo skin), viền dày giữa hai vùng.
    /// Ô tô màu chữ khi khối còn dở; khối đủ 4 ô đúng hình thì đổi sang màu riêng của hình (L, I, T, S).
    /// </summary>
    public sealed class TetraBoardView : MonoBehaviour
    {
        private static readonly ColorRole[] ShapeColors = { ColorRole.SymbolA, ColorRole.SymbolB, ColorRole.AccentInk, ColorRole.Success };

        private UiFactory _ui;
        private TetraBoardModel _model;
        private TetraTileView[] _tiles;
        private IDisposable _themeSubscription;

        private bool _pressed;
        private bool _dragging;
        private int _start;
        private TetraCell _from;
        private TetraCell _to;

        public void Build(UiFactory ui, TetraBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;
            var level = model.Level;

            var background = _ui.Panel("Lines", transform, ColorRole.Border, rounded: false);
            UiFactory.Stretch(background.rectTransform, -6, -6, -6, -6);

            _tiles = new TetraTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++) _tiles[i] = CreateTile(i, n);

            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                if (c < n - 1 && level.Regions[i] != level.Regions[i + 1])
                    CreateEdge(new Vector2((c + 1f) / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (float)r / n));
                if (r < n - 1 && level.Regions[i] != level.Regions[i + n])
                    CreateEdge(new Vector2((float)c / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (r + 1f) / n));
            }

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private TetraTileView CreateTile(int index, int n)
        {
            int row = index / n, col = index % n;
            var rt = UiFactory.Rect($"Cell_{row}_{col}", transform);
            rt.anchorMin = new Vector2((float)col / n, 1f - (row + 1f) / n);
            rt.anchorMax = new Vector2((col + 1f) / n, 1f - (float)row / n);
            rt.offsetMin = new Vector2(1.5f, 1.5f);
            rt.offsetMax = new Vector2(-1.5f, -1.5f);

            var tile = rt.gameObject.AddComponent<TetraTileView>();
            tile.Background = rt.gameObject.AddComponent<Image>();
            tile.Overlay = UiFactory.Stretch(UiFactory.Rect("Overlay", rt)).gameObject.AddComponent<Image>();
            tile.Overlay.raycastTarget = false;
            var symbol = UiFactory.Rect("Symbol", rt);
            symbol.anchorMin = new Vector2(0.25f, 0.25f);
            symbol.anchorMax = new Vector2(0.75f, 0.75f);
            symbol.offsetMin = symbol.offsetMax = Vector2.zero;
            tile.Symbol = symbol.gameObject.AddComponent<Image>();
            tile.Symbol.sprite = _ui.Cross;
            tile.Symbol.raycastTarget = false;
            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        private void CreateEdge(Vector2 min, Vector2 max)
        {
            var rt = UiFactory.Rect("Edge", transform);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = new Vector2(6f, 6f);
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            _ui.Themed(image, ColorRole.Border);
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            var shapes = new TetraShape?[_model.Level.RegionCount];
            for (var r = 0; r < shapes.Length; r++) shapes[r] = _model.ShapeOf(r);
            for (var i = 0; i < _tiles.Length; i++) Render(i, shapes[_model.Level.Regions[i]]);
        }

        private void Render(int index, TetraShape? regionShape)
        {
            var theme = _ui.Theme;
            var tile = _tiles[index];
            var state = _model.States[index];
            var shaded = state == TetraCell.Shaded;

            if (shaded)
            {
                _ui.ApplyFilledCell(tile.Background, true);
                var shapeColor = theme.Get(regionShape.HasValue ? ShapeColors[(int)regionShape.Value] : ColorRole.TextPrimary);
                // Skin có ảnh: ô tô là viên gạch men chung (như Pixel), nhuộm nhẹ theo hình (L, I, T, S) để vẫn phân biệt được.
                var stone = _ui.Picture("Tiles/mosaic_tile");
                if (stone != null)
                {
                    tile.Background.sprite = stone;
                    tile.Background.type = UiFactory.SliceType(stone);
                    shapeColor = Color.Lerp(Color.white, shapeColor, regionShape.HasValue ? 0.55f : 0.2f);
                }
                tile.Background.color = shapeColor;
            }
            else
            {
                _ui.ApplyCellFill(tile.Background);
                tile.Background.color = theme.Region(_model.Level.Regions[index]);
            }

            var overlay = Color.clear;
            if (_model.Conflicts[index]) overlay = WithAlpha(theme.Get(ColorRole.Error), 0.5f);
            var tactic = _model.PreviewedTactic;
            if (tactic != null && tactic.IsTarget(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.6f);
            else if (tactic != null && tactic.IsFocus(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.25f);
            tile.Overlay.color = overlay;

            tile.Symbol.enabled = state == TetraCell.Cross;
            var cross = theme.Get(ColorRole.TextSecondary);
            tile.Symbol.color = new Color(cross.r, cross.g, cross.b, 0.85f);
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        private void HandleTileChanged(int index)
        {
            RenderAll();
            if (_model.States[index] == TetraCell.Shaded)
                _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.1f, 0.15f));
        }

        private void HandleHinted(int index) => _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.15f, 0.3f));

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            var n = _model.Size;
            for (var i = 0; i < _tiles.Length; i++)
                if (_model.Level.Solution[i])
                    _tiles[i].StartCoroutine(Tween.Delay((i / n + i % n) * 0.03f, Tween.Pop(_tiles[i].transform, 1.15f, 0.3f)));
            yield break;
        }

        internal void PointerDown(int index)
        {
            if (_model.IsSolved) return;
            _pressed = true;
            _dragging = false;
            _start = index;
            _from = _model.States[index];
            _to = TetraBoardModel.Next(_from);
        }

        internal void PointerEnter(int index)
        {
            if (!_pressed || (index == _start && !_dragging)) return;
            if (!_dragging)
            {
                _dragging = true;
                _model.BeginAction();
                _model.Paint(_start, _from, _to);
            }
            _model.Paint(index, _from, _to);
        }

        internal void PointerUp()
        {
            if (!_pressed) return;
            _pressed = false;
            if (_dragging) _model.EndAction();
            else _model.Tap(_start);
            _dragging = false;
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

    public sealed class TetraTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal TetraBoardView Board;
        internal Image Background;
        internal Image Overlay;
        internal Image Symbol;

        public void OnPointerDown(PointerEventData eventData) => Board.PointerDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.PointerEnter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.PointerUp();
    }
}
