using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Tint
{
    /// <summary>Tint: thể loại tô loang (đưa cả bảng về một màu trong số lượt cho phép), tương ứng trò Kami của game gốc.</summary>
    public sealed class TintGame : IPuzzleGame
    {
        public const string GameId = "tint";

        public string Id => GameId;
        public string DisplayName => "Tint";

        public string Summary => Loc.T("Tô loang các mảng màu để cả bảng chỉ còn một màu, trong số lượt cho phép.");

        public string Rules =>
            Loc.T("1. Chọn một màu ở hàng dưới, rồi chạm một mảng: cả mảng đổi sang màu đó.\n") +
            Loc.T("2. Mảng vừa tô nhập với các mảng cùng màu bên cạnh thành một mảng lớn hơn.\n") +
            Loc.T("3. Đưa cả bảng về một màu trong số lượt cho phép.\n\n") +
            Loc.T("Mẹo: tô các mảng ở giữa, nơi chạm nhiều mảng khác nhất; và để dành màu xuất hiện ít nhất cho lượt cuối.");

        public string ControlsHint => Loc.T("Chọn màu ở hàng dưới, rồi chạm một mảng để tô.");

        /// <summary>Tô cả mảng mỗi lượt, không có "nước đi phạm luật", nên không có thử thách Ba mạng.</summary>
        public bool SupportsStrictMistakes => false;

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 6,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 7,
            _ => 8,
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Tint"), Loc.T("Mục tiêu: đưa cả bảng về một màu duy nhất.")),
            (Loc.T("Tô loang"), Loc.T("Chọn một màu rồi chạm một mảng: cả mảng đổi màu và nhập với các mảng cùng màu bên cạnh.")),
            (Loc.T("Số lượt"), Loc.T("Mỗi đề có số lượt cho phép, hiện ở góc dưới. Hết lượt mà chưa xong thì hoàn tác hoặc xóa hết để làm lại.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, mảng tô đậm là mảng cần tô, và màu cần chọn được ghi trong lời gợi ý.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("chạm mảng tô đậm (màu của gợi ý đã được chọn sẵn)");

        /// <summary>Một chạm tô cả mảng (nhiều ô + ô đếm lượt): luôn để người chơi tự chạm.</summary>
        public int TutorialHandsOnMoves => int.MaxValue;

        /// <summary>Số màn mỗi bậc theo Journey của trò Kami trong game gốc: 343 / 400 / 331 / 389.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5, 3 màu, giải trong 2-3 lượt"), 5, 1, 2, 343),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6, 3 màu, giải trong 3 lượt"), 6, 2, 2, 400),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 7×7, 4 màu, giải trong 4 lượt"), 7, 3, 3, 331),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 8×8, 4 màu, giải trong 4-5 lượt"), 8, 3, 4, 389),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 2);

        public TintLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return TintGenerator.Generate(SizeFor(request.Date), request.Date.Value * 79 + 31);
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => TintGenerator.Generate(tier.Size, s), level => new TintBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<TintBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<TintViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class TintViewFactory : IBoardViewFactory
    {
        private readonly TintBoardModel _model;

        public TintViewFactory(TintBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("TintBoard", parent), 4, 4, 4, 4);
            rt.gameObject.AddComponent<TintBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Tint: lưới màu ở trên (viền đậm giữa hai màu khác nhau), hàng chọn màu và số lượt còn lại ở dưới.
    /// </summary>
    public sealed class TintBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private TintBoardModel _model;
        private TintTileView[] _tiles;
        private readonly List<(int a, int b, Image image)> _edges = new();
        private Button[] _swatches;
        private Text _moves;
        private IDisposable _themeSubscription;
        private int _color;

        public void Build(UiFactory ui, TintBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;

            var grid = UiFactory.Rect("Grid", transform);
            grid.anchorMin = new Vector2(0.07f, 0.14f);
            grid.anchorMax = new Vector2(0.93f, 1f);
            grid.offsetMin = grid.offsetMax = Vector2.zero;
            var frame = _ui.Panel("Frame", grid, ColorRole.Border, rounded: false);
            UiFactory.Stretch(frame.rectTransform, -4, -4, -4, -4);

            _tiles = new TintTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                var rt = UiFactory.Rect($"Cell_{r}_{c}", grid);
                rt.anchorMin = new Vector2((float)c / n, 1f - (r + 1f) / n);
                rt.anchorMax = new Vector2((c + 1f) / n, 1f - (float)r / n);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var tile = rt.gameObject.AddComponent<TintTileView>();
                tile.Background = rt.gameObject.AddComponent<Image>();
                tile.Overlay = UiFactory.Stretch(UiFactory.Rect("Overlay", rt)).gameObject.AddComponent<Image>();
                tile.Overlay.raycastTarget = false;
                tile.Index = i;
                tile.Board = this;
                _tiles[i] = tile;
            }
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                if (c < n - 1) _edges.Add((i, i + 1, Edge(grid, new Vector2((c + 1f) / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (float)r / n))));
                if (r < n - 1) _edges.Add((i, i + n, Edge(grid, new Vector2((float)c / n, 1f - (r + 1f) / n), new Vector2((c + 1f) / n, 1f - (r + 1f) / n))));
            }

            var bar = UiFactory.Rect("Palette", transform);
            bar.anchorMin = new Vector2(0, 0);
            bar.anchorMax = new Vector2(1, 0.11f);
            bar.offsetMin = bar.offsetMax = Vector2.zero;
            UiFactory.Horizontal(bar.gameObject, 12);
            _swatches = new Button[_model.Level.Colors];
            for (var k = 0; k < _swatches.Length; k++)
            {
                var color = k;
                _swatches[k] = _ui.Button("Color_" + k, bar, (k + 1).ToString(), () => Choose(color), ColorRole.Surface, ColorRole.TextPrimary, 36);
            }
            var moves = _ui.Panel("Moves", bar, ColorRole.SurfaceAlt);
            _moves = _ui.Label("Text", moves.transform, "", 32, ColorRole.TextPrimary, bold: true);
            UiFactory.Stretch(_moves.rectTransform, 6, 0, 6, 0);
            _ui.Size(moves, -1, 230, 0);

            _model.TileChanged += _ => RenderAll();
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += HandlePreview;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private Image Edge(RectTransform parent, Vector2 min, Vector2 max)
        {
            var rt = UiFactory.Rect("Edge", parent);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.sizeDelta = new Vector2(5f, 5f);
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            _ui.Themed(image, ColorRole.Border);
            return image;
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var tile = _tiles[i];
                _ui.ApplyCellFill(tile.Background);
                tile.Background.color = theme.Region(_model.ColorAt(i));
                var overlay = Color.clear;
                if (tactic != null && tactic.IsTarget(i)) overlay = new Color(1, 1, 1, 0.45f);
                tile.Overlay.color = overlay;
            }
            foreach (var (a, b, image) in _edges) image.enabled = _model.ColorAt(a) != _model.ColorAt(b);

            for (var k = 0; k < _swatches.Length; k++)
            {
                var swatch = (Image)_swatches[k].targetGraphic;
                // Nút màu tô đúng màu mảng; nút đang chọn đậm viền chữ để nhận ra.
                swatch.GetComponent<ThemedGraphic>()?.Bind(theme, ColorRole.Surface, swatch);
                swatch.color = theme.Region(k);
                var label = _swatches[k].GetComponentInChildren<Text>();
                label.text = (k + 1).ToString();
                if (!_swatches[k].TryGetComponent(out Outline outline)) outline = _swatches[k].gameObject.AddComponent<Outline>();
                outline.effectColor = theme.Ink;
                outline.effectDistance = k == _color ? new Vector2(7, -7) : new Vector2(3, -3);
                outline.enabled = true;
                _swatches[k].transform.localScale = Vector3.one * (k == _color ? 1.08f : 1f);
            }
            _moves.text = Loc.F("Lượt {0}/{1}", _model.MovesUsed, _model.Level.Par);
            _ui.SetRole(_moves, _model.MovesLeft <= 0 && !_model.IsSolved ? ColorRole.Error : ColorRole.TextPrimary);
        }

        private void Choose(int color)
        {
            _color = color;
            RenderAll();
        }

        internal void Click(int index)
        {
            if (!_model.Fill(index, _color) && !_model.IsSolved && !_model.Frozen)
            {
                // Vùng đã đúng màu đang chọn, hoặc hết lượt: báo nhẹ để người chơi biết chạm này không có tác dụng.
                FeedbackService.Current?.Play(FeedbackEvent.Nope);
                Wobble.Play(_tiles[index].transform, 5f);
            }
            RenderAll();
        }

        /// <summary>Đang xem gợi ý (cả trong hướng dẫn): chọn sẵn màu của gợi ý, người chơi chỉ cần chạm vùng tô đậm.</summary>
        private void HandlePreview()
        {
            var tactic = _model.PreviewedTactic;
            if (tactic != null)
                foreach (var (index, value) in tactic.Moves)
                    if (index < _tiles.Length && value > 0)
                    {
                        _color = value - 1;
                        break;
                    }
            RenderAll();
        }

        private void HandleHinted(int index)
        {
            if (index >= _tiles.Length) return;
            _color = _model.ColorAt(index);
            RenderAll(); // vẽ lại để nút màu đang chọn khớp với màu vừa gợi ý
            _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.08f, 0.2f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            RenderAll();
            var n = _model.Size;
            for (var i = 0; i < _tiles.Length; i++)
                _tiles[i].StartCoroutine(Tween.Delay((i / n + i % n) * 0.03f, Tween.Pop(_tiles[i].transform, 1.1f, 0.25f)));
            yield break;
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.Changed -= RenderAll;
            _model.Solved -= HandleSolved;
            _model.Hinted -= HandleHinted;
            _model.TacticPreviewChanged -= HandlePreview;
        }
    }

    public sealed class TintTileView : MonoBehaviour, IPointerClickHandler
    {
        internal int Index;
        internal TintBoardView Board;
        internal Image Background;
        internal Image Overlay;

        public void OnPointerClick(PointerEventData eventData) => Board.Click(Index);
    }
}
