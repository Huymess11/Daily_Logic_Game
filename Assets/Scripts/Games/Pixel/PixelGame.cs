using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Pixel
{
    public sealed class PixelGame : IPuzzleGame
    {
        public const string GameId = "pixel";

        public string Id => GameId;
        public string DisplayName => "Pixel";

        public string Summary =>
            Loc.T("Tô ô theo các con số ở đầu hàng và đầu cột để hiện ra một bức hình ẩn.");

        public string Rules =>
            Loc.T("1. Số ở đầu mỗi hàng/cột là độ dài các khối ô tô liên tiếp, theo đúng thứ tự.\n") +
            Loc.T("2. Giữa hai khối có ít nhất một ô trống.\n") +
            Loc.T("3. \"0\" nghĩa là cả hàng/cột trống.\n\n") +
            Loc.T("Mẹo: bắt đầu từ hàng có số lớn. Ví dụ hàng 6 ô có gợi ý 4: dù đặt khối ở đâu, 2 ô giữa luôn được tô.");

        public string ControlsHint => Loc.T("Chạm: tô → X → trống. Giữ và kéo theo hàng hoặc cột để tô nhiều ô. Bật nút \"Đánh X\" để chạm/kéo trên ô trống thành X.");

        public int SizeFor(DateId date) => date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday ? 10 : 8;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Pixel"), Loc.T("Mục tiêu: tô các ô để hiện ra hình ẩn. Các con số ở đầu hàng và đầu cột cho biết cách tô.")),
            (Loc.T("Đọc con số"), Loc.T("Gợi ý \"3 1\" nghĩa là: một khối 3 ô tô liền nhau, rồi ít nhất một ô trống, rồi một khối 1 ô.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô để tô, chạm lần nữa để đánh X (chắc chắn trống), lần nữa để xóa. Giữ và kéo để tô nhiều ô.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, hàng/cột tô nhạt là nơi đang xét, ô tô đậm là nơi bạn cần làm.")),
        };

        public string TutorialMoveHint(int value) => (PixelCell)value switch
        {
            PixelCell.Fill => Loc.T("tô (chạm 1 lần)"),
            PixelCell.Cross => Loc.T("đánh X (chạm 2 lần)"),
            _ => Loc.T("xóa"),
        };

        /// <summary>Pixel khó dần chủ yếu theo kích thước; mọi đề đều giải được bằng suy luận từng hàng.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 6×6"), 6, 1, 2),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 8×8"), 8, 1, 2),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 10×10"), 10, 1, 5),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 12×12"), 12, 1, 5),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 2);

        public PixelLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return PixelGenerator.Generate(SizeFor(request.Date), request.Date.Value * 53 + 3);
            if (request.Mode == PlayMode.Gallery) return PixelPictures.All[request.Stage].ToLevel();
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => PixelGenerator.Generate(tier.Size, s), level => new PixelBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<PixelBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<PixelViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class PixelViewFactory : IBoardViewFactory
    {
        private readonly PixelBoardModel _model;

        public PixelViewFactory(PixelBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("PixelBoard", parent), 4, 4, 4, 4);
            rt.gameObject.AddComponent<PixelBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Pixel: dải số gợi ý ở trên (cột) và bên trái (hàng), lưới ô ở góc dưới phải.
    /// Mọi kích thước tính theo "đơn vị ô" nên tự co giãn theo vùng vuông được cấp.
    /// </summary>
    public sealed class PixelBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private PixelBoardModel _model;
        private PixelTileView[] _tiles;
        private Text[] _rowClues;
        private Text[] _colClues;
        private IDisposable _themeSubscription;
        private bool _revealed;

        private bool _pressed;
        private bool _dragging;
        private int _start;
        private PixelCell _from;
        private PixelCell _to;
        /// <summary>Hướng khóa của nét kéo: 0 = chưa khóa, 1 = theo hàng, 2 = theo cột.</summary>
        private int _axis;

        /// <summary>Chế độ "Đánh X": chạm/kéo bắt đầu từ ô trống sẽ đánh X thay vì tô.</summary>
        private bool _crossMode;
        private Image _modeBackground;
        private Text _modeLabel;

        public void Build(UiFactory ui, PixelBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;
            var level = model.Level;
            // Chỗ cho số gợi ý tính theo đúng độ dài dãy số (đơn vị = một ô), rồi căn giữa cả khối
            // "số gợi ý + lưới" trong ô vuông, để bàn không bị lệch sang phải và xuống dưới.
            var rowUnits = 0.3f + 0.62f * level.RowClues.Max(c => Math.Max(1, c.Length));
            var colUnits = 0.3f + 0.6f * level.ColClues.Max(c => Math.Max(1, c.Length));
            // Lưới nằm giữa màn hình khi đủ chỗ; số gợi ý hàng chiếm phần lề trái.
            var unit = 1f / Math.Max(n + 1.4f * rowUnits, n + colUnits);
            var gridMinX = Math.Max(rowUnits * unit, (1f - n * unit) / 2f);
            var left = gridMinX - rowUnits * unit;
            var top = (1f - (n + colUnits) * unit) / 2f;
            var gridMaxX = gridMinX + n * unit;
            var gridMaxY = 1f - top - colUnits * unit;
            var gridMinY = gridMaxY - n * unit;

            var grid = UiFactory.Rect("Grid", transform);
            grid.anchorMin = new Vector2(gridMinX, gridMinY);
            grid.anchorMax = new Vector2(gridMaxX, gridMaxY);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            var background = _ui.Panel("Lines", grid, ColorRole.Border, rounded: false);
            UiFactory.Stretch(background.rectTransform, -3, -3, -3, -3);

            _tiles = new PixelTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                var rt = UiFactory.Rect($"Cell_{r}_{c}", grid);
                rt.anchorMin = new Vector2((float)c / n, 1f - (r + 1f) / n);
                rt.anchorMax = new Vector2((c + 1f) / n, 1f - (float)r / n);
                // Đường kẻ dày hơn sau mỗi 5 ô giúp đếm ô nhanh.
                rt.offsetMin = new Vector2(c % 5 == 0 && c > 0 ? 3f : 1f, r % 5 == 4 && r < n - 1 ? 3f : 1f);
                rt.offsetMax = new Vector2(c % 5 == 4 && c < n - 1 ? -3f : -1f, r % 5 == 0 && r > 0 ? -3f : -1f);

                var tile = rt.gameObject.AddComponent<PixelTileView>();
                tile.Background = rt.gameObject.AddComponent<Image>();
                var symbol = UiFactory.Rect("Symbol", rt);
                symbol.anchorMin = new Vector2(0.25f, 0.25f);
                symbol.anchorMax = new Vector2(0.75f, 0.75f);
                symbol.offsetMin = symbol.offsetMax = Vector2.zero;
                tile.Symbol = symbol.gameObject.AddComponent<Image>();
                tile.Symbol.raycastTarget = false;
                tile.Symbol.sprite = _ui.Cross;
                tile.Index = i;
                tile.Board = this;
                _tiles[i] = tile;
            }

            _rowClues = new Text[n];
            _colClues = new Text[n];
            for (var k = 0; k < n; k++)
            {
                var row = ClueLabel($"Row_{k}", string.Join("  ", level.RowClues[k].DefaultIfEmpty(0)), TextAnchor.MiddleRight);
                row.rectTransform.anchorMin = new Vector2(left, gridMaxY - (k + 1f) * unit);
                row.rectTransform.anchorMax = new Vector2(gridMinX, gridMaxY - k * unit);
                row.rectTransform.offsetMin = Vector2.zero;
                row.rectTransform.offsetMax = new Vector2(-10, 0);
                _rowClues[k] = row;

                var col = ClueLabel($"Col_{k}", string.Join("\n", level.ColClues[k].DefaultIfEmpty(0)), TextAnchor.LowerCenter);
                col.rectTransform.anchorMin = new Vector2(gridMinX + k * unit, gridMaxY);
                col.rectTransform.anchorMax = new Vector2(gridMinX + (k + 1f) * unit, gridMaxY + colUnits * unit);
                col.rectTransform.offsetMin = new Vector2(0, 8);
                col.rectTransform.offsetMax = Vector2.zero;
                _colClues[k] = col;
            }

            // Nút chế độ Tô / Đánh X nằm ở góc trống phía trên số gợi ý hàng, bên trái số gợi ý cột.
            var mode = _ui.Button("PixelMode", transform, "", ToggleMode, ColorRole.SurfaceAlt, ColorRole.TextPrimary, 34);
            var modeRect = (RectTransform)mode.transform;
            modeRect.anchorMin = new Vector2(left, gridMaxY);
            modeRect.anchorMax = new Vector2(gridMinX, Math.Min(1f, gridMaxY + colUnits * unit));
            modeRect.offsetMin = new Vector2(4, 8);
            modeRect.offsetMax = new Vector2(-10, -4);
            _modeBackground = mode.GetComponent<Image>();
            _modeLabel = mode.GetComponentInChildren<Text>();
            _modeLabel.resizeTextForBestFit = true;
            _modeLabel.resizeTextMinSize = 12;
            _modeLabel.resizeTextMaxSize = 34;
            UiFactory.Stretch(_modeLabel.rectTransform, 6, 0, 6, 0);
            RenderMode();

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private void ToggleMode()
        {
            _crossMode = !_crossMode;
            RenderMode();
        }

        private void RenderMode()
        {
            _modeLabel.text = _crossMode ? Loc.T("Đánh X") : Loc.T("Tô");
            _ui.SetRole(_modeBackground, _crossMode ? ColorRole.Accent : ColorRole.SurfaceAlt);
            _ui.SetRole(_modeLabel, _crossMode ? ColorRole.AccentText : ColorRole.TextPrimary);
        }

        private Text ClueLabel(string name, string text, TextAnchor anchor)
        {
            var label = _ui.Label(name, transform, text, 40, ColorRole.TextPrimary, anchor, bold: true);
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 12;
            label.resizeTextMaxSize = 40;
            label.lineSpacing = 0.85f;
            return label;
        }

        private void RenderAll()
        {
            if (_tiles == null || _revealed) return;
            for (var i = 0; i < _tiles.Length; i++) Render(i);
            for (var k = 0; k < _model.Size; k++)
            {
                // Hàng/cột đã khớp gợi ý thì làm mờ số để mắt tập trung vào phần còn lại.
                _ui.SetRole(_rowClues[k], _model.IsLineComplete(true, k) ? ColorRole.TextSecondary : ColorRole.TextPrimary);
                _ui.SetRole(_colClues[k], _model.IsLineComplete(false, k) ? ColorRole.TextSecondary : ColorRole.TextPrimary);
            }
        }

        private void Render(int i)
        {
            var theme = _ui.Theme;
            var tile = _tiles[i];
            var state = _model.States[i];
            // Skin có ảnh: ô tô là viên gạch men xanh biển (giữ màu ảnh).
            var mosaic = state == PixelCell.Fill ? _ui.Picture("Tiles/mosaic_tile") : null;
            var bg = state == PixelCell.Fill ? (mosaic != null ? Color.white : theme.Get(ColorRole.TextPrimary)) : theme.Get(ColorRole.Surface);
            if (_model.Conflicts[i]) bg = Color.Lerp(bg, theme.Get(ColorRole.Error), 0.55f);

            var tactic = _model.PreviewedTactic;
            var accent = theme.Get(ColorRole.Accent);
            if (tactic != null && tactic.IsTarget(i)) bg = Color.Lerp(bg, accent, 0.7f);
            else if (tactic != null && tactic.IsFocus(i)) bg = Color.Lerp(bg, accent, 0.25f);
            _ui.ApplyFilledCell(tile.Background, state == PixelCell.Fill);
            if (mosaic != null)
            {
                tile.Background.sprite = mosaic;
                tile.Background.type = UiFactory.SliceType(mosaic);
            }
            tile.Background.color = bg;

            tile.Symbol.enabled = state == PixelCell.Cross;
            var cross = theme.Get(ColorRole.TextSecondary);
            tile.Symbol.color = new Color(cross.r, cross.g, cross.b, 0.8f);
        }

        private void HandleTileChanged(int i)
        {
            Render(i);
            if (_model.States[i] == PixelCell.Fill)
                _tiles[i].StartCoroutine(Tween.Pop(_tiles[i].transform, 1.1f, 0.15f));
        }

        private void HandleHinted(int i) => _tiles[i].StartCoroutine(Tween.Pop(_tiles[i].transform, 1.15f, 0.3f));

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            var n = _model.Size;
            if (!string.IsNullOrEmpty(_model.Level.Tint) && ColorUtility.TryParseHtmlString("#" + _model.Level.Tint, out var tint))
                StartCoroutine(RevealColor(tint));
            for (var i = 0; i < _tiles.Length; i++)
                if (_model.Level.Solution[i])
                    _tiles[i].StartCoroutine(Tween.Delay((i / n + i % n) * 0.03f, Tween.Pop(_tiles[i].transform, 1.15f, 0.3f)));
            yield break;
        }

        /// <summary>Tranh trong bộ sưu tập: ô tô đổi dần từ màu chữ sang màu của bức tranh, ô trống bỏ X.</summary>
        private IEnumerator RevealColor(Color tint)
        {
            _revealed = true;
            var from = _ui.Theme.Get(ColorRole.TextPrimary);
            yield return Tween.Run(0.8f, x =>
            {
                for (var i = 0; i < _tiles.Length; i++)
                {
                    if (_model.Level.Solution[i]) _tiles[i].Background.color = Color.Lerp(from, tint, x);
                    else _tiles[i].Symbol.color = new Color(1, 1, 1, 0.8f * (1 - x));
                }
            });
        }

        internal void PointerDown(int index)
        {
            if (_model.IsSolved) return;
            _pressed = true;
            _dragging = false;
            _start = index;
            _axis = 0;
            _from = _model.States[index];
            // Chế độ Đánh X: bắt đầu từ ô trống thì đánh X; các trường hợp khác giữ vòng Tô → X → trống.
            _to = _crossMode && _from == PixelCell.Empty ? PixelCell.Cross : PixelBoardModel.Next(_from);
        }

        internal void PointerEnter(int index)
        {
            if (!_pressed || (index == _start && !_dragging)) return;
            var n = _model.Size;
            int startRow = _start / n, startCol = _start % n, row = index / n, col = index % n;
            if (!_dragging)
            {
                _dragging = true;
                // Ô thứ hai quyết định nét kéo đi theo hàng hay theo cột (đi chéo thì lấy hướng lệch nhiều hơn).
                _axis = Math.Abs(col - startCol) >= Math.Abs(row - startRow) ? 1 : 2;
                _model.BeginAction();
                _model.Paint(_start, _from, _to);
            }
            // Chiếu vị trí ngón tay lên hàng/cột đã khóa và tô liền mạch từ ô đầu tới đó (không sót ô khi kéo nhanh).
            var target = _axis == 1 ? col : row;
            var origin = _axis == 1 ? startCol : startRow;
            var step = Math.Sign(target - origin);
            for (var k = origin; k != target + step && step != 0; k += step)
                _model.Paint(_axis == 1 ? startRow * n + k : k * n + startCol, _from, _to);
        }

        internal void PointerUp()
        {
            if (!_pressed) return;
            _pressed = false;
            if (_dragging) _model.EndAction();
            else if (_to == PixelBoardModel.Next(_from)) _model.Tap(_start);
            else if (!_model.IsSolved)
            {
                _model.BeginAction();
                _model.Paint(_start, _from, _to);
                _model.EndAction();
            }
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

    public sealed class PixelTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal PixelBoardView Board;
        internal Image Background;
        internal Image Symbol;

        public void OnPointerDown(PointerEventData eventData) => Board.PointerDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.PointerEnter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.PointerUp();
    }
}
