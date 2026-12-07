using System;
using System.Collections;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DailyLogic.Games.Stars
{
    /// <summary>
    /// Hiển thị bàn chơi và nhận input. Không chứa luật: mọi thay đổi đều gọi sang StarsBoardModel.
    /// Input: chạm để đổi ô; giữ và kéo qua nhiều ô để đánh X hàng loạt (hoặc xóa X nếu bắt đầu từ ô X).
    /// </summary>
    public sealed class StarsBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private StarsBoardModel _model;
        private StarsTileView[] _tiles;
        private IDisposable _themeSubscription;

        private bool _pressed;
        private bool _dragging;
        private int _startIndex;
        private TileState? _dragTarget;

        public void Build(UiFactory ui, StarsBoardModel model)
        {
            _ui = ui;
            _model = model;
            var level = model.Level;
            var n = level.Size;

            var background = _ui.Panel("Background", transform, ColorRole.Border, rounded: false);
            UiFactory.Stretch(background.rectTransform, -6, -6, -6, -6);

            _tiles = new StarsTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++)
                _tiles[i] = CreateTile(i, level.Row(i), level.Col(i), n);

            // Đường viền dày giữa hai vùng khác màu: giúp mắt đọc vùng nhanh hơn chỉ dựa vào màu.
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = level.Row(i), c = level.Col(i);
                if (c < n - 1 && level.RegionAt(i) != level.RegionAt(i + 1))
                    CreateEdge(new Vector2((c + 1f) / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (float)r / n));
                if (r < n - 1 && level.RegionAt(i) != level.RegionAt(i + n))
                    CreateEdge(new Vector2((float)c / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (r + 1f) / n));
            }

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private StarsTileView CreateTile(int index, int row, int col, int n)
        {
            var rt = UiFactory.Rect($"Tile_{row}_{col}", transform);
            rt.anchorMin = new Vector2((float)col / n, 1f - (row + 1f) / n);
            rt.anchorMax = new Vector2((col + 1f) / n, 1f - (float)row / n);
            rt.offsetMin = new Vector2(1.5f, 1.5f);
            rt.offsetMax = new Vector2(-1.5f, -1.5f);

            var tile = rt.gameObject.AddComponent<StarsTileView>();
            tile.Background = rt.gameObject.AddComponent<Image>();
            _ui.ApplyCellFill(tile.Background);

            tile.ErrorOverlay = UiFactory.Stretch(UiFactory.Rect("Error", rt)).gameObject.AddComponent<Image>();
            tile.ErrorOverlay.raycastTarget = false;

            var symbolRt = UiFactory.Rect("Symbol", rt);
            symbolRt.anchorMin = new Vector2(0.18f, 0.18f);
            symbolRt.anchorMax = new Vector2(0.82f, 0.82f);
            symbolRt.offsetMin = symbolRt.offsetMax = Vector2.zero;
            tile.Symbol = symbolRt.gameObject.AddComponent<Image>();
            tile.Symbol.raycastTarget = false;
            tile.Symbol.preserveAspect = true;

            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        private void CreateEdge(Vector2 min, Vector2 max)
        {
            var rt = UiFactory.Rect("Edge", transform);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = new Vector2(6f, 6f); // dày 6px, dài thêm 3px mỗi đầu để che góc
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            _ui.Themed(image, ColorRole.Border);
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            for (var i = 0; i < _tiles.Length; i++) Render(i);
        }

        private void Render(int index)
        {
            var tile = _tiles[index];
            var theme = _ui.Theme;
            var state = _model.States[index];
            var conflict = _model.Conflicts[index];

            tile.Background.color = theme.Region(_model.Level.RegionAt(index));
            tile.ErrorOverlay.color = conflict ? WithAlpha(theme.Get(ColorRole.Error), 0.35f) : Color.clear;

            // Đang xem gợi ý chiến thuật: ô sẽ đổi tô đậm, ô là "lý do" tô nhạt.
            var tactic = _model.PreviewedTactic;
            if (tactic != null && tactic.IsTarget(index))
                tile.ErrorOverlay.color = WithAlpha(theme.Get(ColorRole.Accent), 0.6f);
            else if (tactic != null && tactic.IsFocus(index))
                tile.ErrorOverlay.color = WithAlpha(theme.Get(ColorRole.Accent), 0.35f);

            tile.Symbol.enabled = state != TileState.Empty;
            if (state == TileState.Star)
            {
                // Skin có ngôi sao vẽ sẵn màu thì giữ nguyên màu ảnh (sao sai luật nhuộm đỏ).
                var icon = _ui.StarIcon;
                tile.Symbol.sprite = icon ?? _ui.Star;
                tile.Symbol.color = icon != null
                    ? (conflict ? Color.Lerp(Color.white, theme.Get(ColorRole.Error), 0.7f) : Color.white)
                    : conflict ? theme.Get(ColorRole.Error) : theme.Get(ColorRole.TextPrimary);
                tile.Symbol.rectTransform.localScale = Vector3.one;
            }
            else if (state == TileState.Cross)
            {
                tile.Symbol.sprite = _ui.Cross;
                tile.Symbol.color = WithAlpha(theme.Get(ColorRole.TextPrimary), 0.55f);
                tile.Symbol.rectTransform.localScale = new Vector3(0.6f, 0.6f, 1f);
            }
        }

        private void HandleTileChanged(int index)
        {
            Render(index);
            if (_model.States[index] == TileState.Star)
                _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].Symbol.transform, 1.3f, 0.25f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        /// <summary>Nháy màu nhấn lên ô vừa được gợi ý để mắt người chơi tìm thấy ngay.</summary>
        private void HandleHinted(int index)
        {
            var tile = _tiles[index];
            var accent = _ui.Theme.Get(ColorRole.Accent);
            tile.StartCoroutine(Tween.Run(0.9f, x =>
            {
                tile.ErrorOverlay.color = new Color(accent.r, accent.g, accent.b, 0.6f * (1f - x));
                if (x >= 1f) Render(index);
            }, x => x));
            tile.StartCoroutine(Tween.Pop(tile.transform, 1.12f, 0.3f));
        }

        /// <summary>Animation thắng: các ô nảy lên theo đường chéo, sao nảy mạnh hơn.</summary>
        private IEnumerator PlayWinWave()
        {
            var n = _model.Level.Size;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var delay = (_model.Level.Row(i) + _model.Level.Col(i)) * 0.045f;
                var peak = _model.States[i] == TileState.Star ? 1.18f : 1.08f;
                _tiles[i].StartCoroutine(Tween.Delay(delay, Tween.Pop(_tiles[i].transform, peak, 0.3f)));
            }
            yield return new WaitForSecondsRealtime(n * 2 * 0.045f + 0.3f);
        }

        internal void PointerDown(int index)
        {
            if (_model.IsSolved) return;
            _pressed = true;
            _dragging = false;
            _startIndex = index;
            _dragTarget = _model.States[index] switch
            {
                TileState.Empty => TileState.Cross,
                TileState.Cross => TileState.Empty,
                _ => null,
            };
        }

        internal void PointerEnter(int index)
        {
            if (!_pressed || _dragTarget == null || index == _startIndex && !_dragging) return;
            if (!_dragging)
            {
                _dragging = true;
                _model.BeginAction();
                _model.Paint(_startIndex, _dragTarget.Value);
            }
            _model.Paint(index, _dragTarget.Value);
        }

        internal void PointerUp()
        {
            if (!_pressed) return;
            _pressed = false;
            if (_dragging) _model.EndAction();
            else _model.Tap(_startIndex);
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

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);
    }

    public sealed class StarsTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal StarsBoardView Board;
        internal Image Background;
        internal Image Symbol;
        internal Image ErrorOverlay;

        public void OnPointerDown(PointerEventData eventData) => Board.PointerDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.PointerEnter(Index);

        // uGUI gửi PointerUp về đúng ô đã nhận PointerDown, kể cả khi thả tay ở ô khác.
        public void OnPointerUp(PointerEventData eventData) => Board.PointerUp();
    }
}
