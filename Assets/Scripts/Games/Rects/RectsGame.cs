using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Rects
{
    /// <summary>Rects: thể loại Shikaku (chia lưới thành hình chữ nhật theo số), tương ứng trò Shikaku của game gốc.</summary>
    public sealed class RectsGame : IPuzzleGame
    {
        public const string GameId = "rects";

        public string Id => GameId;
        public string DisplayName => "Rects";

        public string Summary =>
            Loc.T("Chia lưới thành các hình chữ nhật: mỗi hình chứa đúng một số, và số đó là số ô của hình.");

        public string Rules =>
            Loc.T("1. Chia toàn bộ lưới thành các hình chữ nhật (hình vuông cũng được).\n") +
            Loc.T("2. Mỗi hình chứa đúng một số.\n") +
            Loc.T("3. Số trong hình bằng số ô của hình.\n\n") +
            Loc.T("Mẹo: bắt đầu từ số lớn nằm sát mép hoặc ở góc, nơi chỉ có ít cách đặt.");

        public string ControlsHint => Loc.T("Kéo từ góc này tới góc kia để vẽ hình. Chạm vào hình để xóa.");

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 6,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 7,
            _ => 8,
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Rects"), Loc.T("Mục tiêu: chia cả lưới thành các hình chữ nhật. Mỗi hình chứa đúng một số.")),
            (Loc.T("Đọc con số"), Loc.T("Số trong hình là số ô của hình. Số 6 có thể là hình 1×6, 2×3, 3×2 hoặc 6×1.")),
            (Loc.T("Cách thao tác"), Loc.T("Kéo từ một góc tới góc đối diện để vẽ hình. Vẽ đè lên hình cũ sẽ thay hình cũ. Chạm vào hình để xóa.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, con số được tô nhạt là số đang xét, các ô tô đậm là nơi bạn cần vẽ.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("kéo để vẽ hình chữ nhật");

        /// <summary>Số màn mỗi bậc theo Journey của trò Shikaku trong game gốc: 300 × 4.</summary>
        /// <summary>Trò kéo thả: bàn tay hướng dẫn trượt từ ô đầu tới ô cuối.</summary>
        public bool TutorialDrag => true;
        public bool TutorialDragCorners => true;

        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5, mỗi số chỉ có một cách đặt"), 5, 1, 1, 300),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6, cần tìm phần chung"), 6, 1, 2, 300),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 8×8, cần ô chỉ một số với tới"), 8, 2, 3, 300),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 10×10, cần thử và loại trừ"), 10, 3, 5, 300),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 1);

        public RectsLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return RectsGenerator.Generate(SizeFor(request.Date), request.Date.Value * 41 + 5);
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => RectsGenerator.Generate(tier.Size, s), level => new RectsBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<RectsBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<RectsViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class RectsViewFactory : IBoardViewFactory
    {
        private readonly RectsBoardModel _model;

        public RectsViewFactory(RectsBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("RectsBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<RectsBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Rects: mỗi hình chữ nhật đã vẽ là một khối liền màu vùng, bo góc, viền mực, nằm đè lên lưới ô trống
    /// (ô không còn tô rời từng ô). Số và lớp tô sáng khi kéo nằm trên khối. Trong lúc kéo, vùng sẽ vẽ được tô sáng.
    /// </summary>
    public sealed class RectsBoardView : MonoBehaviour
    {
        // Khối phủ kín tới giữa khe giữa các ô: hai khối kề nhau khít vào nhau, tô xong không còn khe hở.
        private const float Inset = -1.5f;
        private static Sprite _blockSprite;

        private UiFactory _ui;
        private RectsBoardModel _model;
        private RectsTileView[] _tiles;
        private Image[] _blocks;
        private GridRect?[] _shown;
        private IDisposable _themeSubscription;

        private bool _pressed;
        private int _start;
        private int _current;

        // Nhãn "w×h = n" đi theo hình đang kéo; vệt đỏ chớp khi thả ra mà hình không hợp lệ.
        private Image _dragTag;
        private Text _dragLabel;
        private GridRect _flashRect;
        private float _flashAlpha;
        private Coroutine _flash;

        public void Build(UiFactory ui, RectsBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;

            var background = _ui.Panel("Lines", transform, ColorRole.Border, rounded: false);
            UiFactory.Stretch(background.rectTransform, -6, -6, -6, -6);

            _tiles = new RectsTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++) _tiles[i] = CreateTile(i, n);

            // Khối hình chữ nhật (mỗi số một khối), rồi lớp tô sáng, rồi lớp số: vẽ sau nên nằm trên.
            _blockSprite ??= Raster.RoundedRect(10, 0f);
            var blockLayer = UiFactory.Stretch(UiFactory.Rect("Blocks", transform));
            var clueCount = _model.Level.ClueValues.Length;
            _blocks = new Image[clueCount];
            _shown = new GridRect?[clueCount];
            for (var k = 0; k < clueCount; k++)
            {
                var rt = UiFactory.Rect($"Block_{k}", blockLayer);
                var image = rt.gameObject.AddComponent<Image>();
                image.sprite = _blockSprite;
                image.type = Image.Type.Sliced;
                image.raycastTarget = false;
                InkOutline.Add(_ui.Theme, image, 4f);
                rt.gameObject.SetActive(false);
                _blocks[k] = image;
            }

            var overlayLayer = UiFactory.Stretch(UiFactory.Rect("Overlays", transform));
            var clueLayer = UiFactory.Stretch(UiFactory.Rect("Clues", transform));
            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = _tiles[i];
                tile.Overlay = Place(UiFactory.Rect("Overlay", overlayLayer), i, n).gameObject.AddComponent<Image>();
                tile.Overlay.raycastTarget = false;
                var k = _model.Level.ClueAt(i);
                tile.ClueIndex = k;
                if (k < 0) continue;
                var holder = Place(UiFactory.Rect("ClueCell", clueLayer), i, n);
                tile.Clue = _ui.Label("Clue", holder, _model.Level.ClueValues[k].ToString(), 64, ColorRole.TextPrimary, bold: true);
                UiFactory.Stretch(tile.Clue.rectTransform, 4, 4, 4, 4);
                tile.Clue.resizeTextForBestFit = true;
                tile.Clue.resizeTextMinSize = 12;
                tile.Clue.resizeTextMaxSize = 64;
            }

            // Nhãn kích thước lúc kéo: nằm trên cùng, không nhận chạm để không cắt ngang thao tác kéo.
            _dragTag = _ui.Panel("DragTag", transform, ColorRole.Surface);
            _dragTag.raycastTarget = false;
            _dragTag.rectTransform.sizeDelta = new Vector2(220, 64);
            _dragLabel = _ui.Label("Label", _dragTag.transform, "", 34, ColorRole.TextPrimary, bold: true);
            UiFactory.Stretch(_dragLabel.rectTransform, 8, 0, 8, 0);
            _dragLabel.horizontalOverflow = HorizontalWrapMode.Overflow;
            _dragTag.gameObject.SetActive(false);

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
            RenderAll();
        }

        private static RectTransform Place(RectTransform rt, int index, int n)
        {
            int row = index / n, col = index % n;
            rt.anchorMin = new Vector2((float)col / n, 1f - (row + 1f) / n);
            rt.anchorMax = new Vector2((col + 1f) / n, 1f - (float)row / n);
            rt.offsetMin = new Vector2(1.5f, 1.5f);
            rt.offsetMax = new Vector2(-1.5f, -1.5f);
            return rt;
        }

        private RectsTileView CreateTile(int index, int n)
        {
            int row = index / n, col = index % n;
            var rt = Place(UiFactory.Rect($"Cell_{row}_{col}", transform), index, n);
            var tile = rt.gameObject.AddComponent<RectsTileView>();
            tile.Background = rt.gameObject.AddComponent<Image>();
            tile.Index = index;
            tile.Board = this;
            return tile;
        }

        /// <summary>Ô thuộc hình k (owner k+1) có đúng là một hình chữ nhật đặc không; có thì trả về khung của nó.</summary>
        private GridRect? Bounds(int owner)
        {
            var n = _model.Size;
            int minR = n, minC = n, maxR = -1, maxC = -1, count = 0;
            for (var i = 0; i < n * n; i++)
            {
                if (_model.OwnerAt(i) != owner) continue;
                int r = i / n, c = i % n;
                minR = Mathf.Min(minR, r); maxR = Mathf.Max(maxR, r);
                minC = Mathf.Min(minC, c); maxC = Mathf.Max(maxC, c);
                count++;
            }
            if (count == 0) return null;
            var h = maxR - minR + 1;
            var w = maxC - minC + 1;
            return count == h * w ? new GridRect(minR, minC, h, w) : null;
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            var n = _model.Size;
            var theme = _ui.Theme;
            var solid = new bool[_blocks.Length];
            for (var k = 0; k < _blocks.Length; k++)
            {
                var bounds = Bounds(k + 1);
                var block = _blocks[k];
                solid[k] = bounds.HasValue;
                if (!bounds.HasValue)
                {
                    block.gameObject.SetActive(false);
                    _shown[k] = null;
                    continue;
                }
                var b = bounds.Value;
                var rt = block.rectTransform;
                rt.anchorMin = new Vector2((float)b.Col / n, 1f - (float)(b.Row + b.Height) / n);
                rt.anchorMax = new Vector2((float)(b.Col + b.Width) / n, 1f - (float)b.Row / n);
                rt.offsetMin = new Vector2(Inset, Inset);
                rt.offsetMax = new Vector2(-Inset, -Inset);
                var conflict = false;
                foreach (var cell in b.Cells(n)) conflict |= _model.Conflicts[cell];
                var color = theme.Region(k);
                block.color = conflict ? Color.Lerp(color, theme.Get(ColorRole.Error), 0.55f) : color;
                var appeared = !block.gameObject.activeSelf || !_shown[k].Equals(bounds);
                block.gameObject.SetActive(true);
                _shown[k] = bounds;
                if (appeared) Punch.Play(rt, 0.16f, 0.32f); // khối vừa vẽ nảy bật ra
            }
            UpdateDrag();
            for (var i = 0; i < _tiles.Length; i++) Render(i, solid);
        }

        private Color _dragColor;

        /// <summary>
        /// Màu vùng đang kéo và nhãn "w×h = n": xanh khi chứa đúng một số bằng số ô, đỏ khi không có số / nhiều số /
        /// lệch số ô, màu nhấn khi mới chạm một ô (chưa kéo).
        /// </summary>
        private void UpdateDrag()
        {
            if (_dragTag == null) return;
            if (!_pressed)
            {
                _dragTag.gameObject.SetActive(false);
                return;
            }
            var n = _model.Size;
            var theme = _ui.Theme;
            var rect = GridRect.Between(_start, _current, n);
            var clues = 0;
            var value = 0;
            foreach (var cell in rect.Cells(n))
            {
                var k = _model.Level.ClueAt(cell);
                if (k < 0) continue;
                clues++;
                value = _model.Level.ClueValues[k];
            }
            var role = _start == _current ? ColorRole.Accent
                : clues == 1 && value == rect.Area ? ColorRole.Success
                : ColorRole.Error;
            _dragColor = WithAlpha(theme.Get(role), role == ColorRole.Accent ? 0.45f : 0.5f);

            _dragLabel.text = Loc.F("{0}×{1} = {2}", rect.Width, rect.Height, rect.Area);
            _dragLabel.color = role == ColorRole.Accent ? theme.Get(ColorRole.TextPrimary) : theme.Get(role);
            // Đặt nhãn ngay trên mép trên của hình (hình chạm mép trên bàn thì đặt dưới mép dưới).
            var trt = _dragTag.rectTransform;
            var cx = Mathf.Clamp((rect.Col + rect.Width / 2f) / n, 0.15f, 0.85f);
            var above = rect.Row > 0;
            var y = above ? 1f - (float)rect.Row / n : 1f - (float)(rect.Row + rect.Height) / n;
            trt.anchorMin = trt.anchorMax = new Vector2(cx, y);
            trt.pivot = new Vector2(0.5f, above ? 0f : 1f);
            trt.anchoredPosition = new Vector2(0, above ? 6f : -6f);
            trt.SetAsLastSibling();
            _dragTag.gameObject.SetActive(true);
        }

        private void Render(int index, bool[] solid)
        {
            var theme = _ui.Theme;
            var tile = _tiles[index];
            var owner = _model.OwnerAt(index);
            var inBlock = owner > 0 && owner - 1 < solid.Length && solid[owner - 1];

            if (inBlock)
            {
                // nền dưới khối tô màu mực: chỗ góc bo của các khối gặp nhau không lộ khe sáng
                tile.Background.sprite = null;
                tile.Background.type = Image.Type.Simple;
                tile.Background.color = theme.Ink;
            }
            else if (owner == 0)
            {
                _ui.ApplyCellTile(tile.Background); // ô trống: viên gạch nền chung của mọi trò
                tile.Background.color = theme.Get(ColorRole.Surface);
            }
            else
            {
                // hình đang dở (chưa thành chữ nhật đặc): tô từng ô như cũ
                _ui.ApplyCellFill(tile.Background);
                tile.Background.color = theme.Region(owner - 1);
            }

            var overlay = Color.clear;
            if (_model.Conflicts[index] && !inBlock) overlay = WithAlpha(theme.Get(ColorRole.Error), 0.45f);
            var tactic = _model.PreviewedTactic;
            if (tactic != null && tactic.IsTarget(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.6f);
            else if (tactic != null && tactic.IsFocus(index)) overlay = WithAlpha(theme.Get(ColorRole.Accent), 0.35f);
            if (_flashAlpha > 0f && _flashRect.Contains(index, _model.Size))
                overlay = WithAlpha(theme.Get(ColorRole.Error), _flashAlpha);
            if (_pressed && GridRect.Between(_start, _current, _model.Size).Contains(index, _model.Size))
                overlay = _dragColor;
            tile.Overlay.color = overlay;

            // Số đã có hình đúng kích thước thì mờ đi, để mắt tập trung vào những số còn lại.
            if (tile.Clue != null)
                _ui.SetRole(tile.Clue, _model.IsClueSatisfied(tile.ClueIndex) ? ColorRole.TextSecondary : ColorRole.TextPrimary);
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        private void HandleTileChanged(int index) => RenderAll();

        private void HandleHinted(int index)
        {
            var owner = _model.OwnerAt(index);
            var target = owner > 0 && owner - 1 < _blocks.Length && _blocks[owner - 1].gameObject.activeSelf
                ? _blocks[owner - 1].transform
                : _tiles[index].transform;
            StartCoroutine(Tween.Pop(target, 1.08f, 0.25f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            var n = _model.Size;
            for (var k = 0; k < _blocks.Length; k++)
            {
                if (!_shown[k].HasValue) continue;
                var b = _shown[k].Value;
                Punch.Play(_blocks[k].transform, 0.18f, 0.4f, (b.Row + b.Col) * 0.05f);
            }
            yield break;
        }

        internal void PointerDown(int index)
        {
            if (_model.IsSolved) return;
            _pressed = true;
            _start = _current = index;
            RenderAll();
        }

        internal void PointerEnter(int index)
        {
            if (!_pressed || index == _current) return;
            _current = index;
            RenderAll();
        }

        internal void PointerUp()
        {
            if (!_pressed) return;
            _pressed = false;
            if (_start == _current) _model.Tap(_start);
            else if (!_model.DrawRect(_start, _current) && !_model.IsSolved && !_model.Frozen)
            {
                // Hình bị từ chối (không có số / nhiều số): chớp đỏ chỗ vừa kéo + "bụp" nhẹ.
                FeedbackService.Current?.Play(FeedbackEvent.Nope);
                _flashRect = GridRect.Between(_start, _current, _model.Size);
                if (_flash != null) StopCoroutine(_flash);
                if (isActiveAndEnabled) _flash = StartCoroutine(FlashRejected());
            }
            RenderAll();
        }

        private IEnumerator FlashRejected()
        {
            yield return Tween.Run(0.35f, x =>
            {
                _flashAlpha = 0.6f * (1f - x);
                RenderAll();
            }, x => x);
            _flashAlpha = 0f;
            _flash = null;
            RenderAll();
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

    public sealed class RectsTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal int ClueIndex;
        internal RectsBoardView Board;
        internal Image Background;
        internal Image Overlay;
        internal Text Clue;

        public void OnPointerDown(PointerEventData eventData) => Board.PointerDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.PointerEnter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.PointerUp();
    }
}
