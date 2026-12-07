using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Trail
{
    /// <summary>Trail: thể loại Zip (đường đi qua mọi ô theo thứ tự số), tương ứng trò Zip của game gốc.</summary>
    public sealed class TrailGame : IPuzzleGame
    {
        public const string GameId = "trail";

        public string Id => GameId;
        public string DisplayName => "Trail";

        public string Summary => Loc.T("Vẽ một đường đi qua mọi ô đúng một lần, nối các số theo thứ tự từ 1 tới số lớn nhất.");

        public string Rules =>
            Loc.T("1. Đường bắt đầu ở số 1 và kết thúc ở số lớn nhất.\n") +
            Loc.T("2. Đường đi qua các số theo đúng thứ tự tăng dần.\n") +
            Loc.T("3. Đường đi ngang hoặc dọc, qua mọi ô đúng một lần.\n\n") +
            Loc.T("Mẹo: ô ở góc hoặc ô chỉ còn hai ô kề chưa đi thì đường buộc phải vào bằng một ô và ra bằng ô kia.");

        public string ControlsHint => Loc.T("Kéo từ đầu đường để vẽ tiếp, kéo lùi để xóa. Chạm một ô đã đi để cắt đường tới đó.");

        /// <summary>Bước đi sai thứ tự bị chặn ngay khi vẽ, không có "nước đi phạm luật" để tính mạng.</summary>
        public bool SupportsStrictMistakes => false;

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 5,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 6,
            _ => 7,
        };

        /// <summary>Khoảng cách trung bình giữa hai số lúc sinh đề: lưới lớn thì thưa số hơn, khó hơn.</summary>
        public static int SpacingFor(int size) => size switch { <= 5 => 3, 6 => 5, _ => 8 };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Trail"), Loc.T("Mục tiêu: vẽ một đường đi qua mọi ô, nối các số theo thứ tự.")),
            (Loc.T("Luật"), Loc.T("Đường bắt đầu ở số 1, gặp các số theo thứ tự tăng dần, kết thúc ở số lớn nhất, và đi qua mọi ô đúng một lần.")),
            (Loc.T("Cách thao tác"), Loc.T("Kéo từ đầu đường sang các ô kề để vẽ. Kéo lùi để xóa ô cuối, chạm một ô đã đi để cắt đường tới đó.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, các ô tô đậm là đoạn đường bạn cần vẽ tiếp.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("kéo đường đi tiếp qua ô tô đậm");

        /// <summary>Một nét kéo đi qua tối đa 6 ô (TrailTactics.MaxSteps): để người chơi tự kéo.</summary>
        public int TutorialHandsOnMoves => 6;

        /// <summary>Số màn mỗi bậc theo Journey của trò Zip trong game gốc: 36 / 67 / 354 / 784.</summary>
        /// <summary>Trò kéo thả: bàn tay hướng dẫn trượt từ ô đầu tới ô cuối.</summary>
        public bool TutorialDrag => true;

        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5, nhiều số dẫn đường"), 5, 1, 5, 36),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6"), 6, 1, 5, 67),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 7×7, ít số hơn"), 7, 1, 5, 354),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 7×7, rất ít số"), 7, 1, 5, 784),
        };

        public TrailLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily)
            {
                var size = SizeFor(request.Date);
                return TrailGenerator.Generate(size, request.Date.Value * 83 + 37, SpacingFor(size));
            }
            if (request.Mode == PlayMode.Training && request.Tier == 3)
            {
                // Chuyên gia: lưới 7×7 với rất ít số (bộ kiểm tra một lời giải trên lưới 8×8 quá chậm khi chạy trong game).
                return TrailGenerator.Generate(7, PuzzleGrader.SeedFor(Id, request), 30);
            }
            if (request.Mode == PlayMode.Tutorial) return TrailGenerator.Generate(5, 2026, 2);
            var tier = TrainingTiers[request.Tier];
            return TrailGenerator.Generate(tier.Size, PuzzleGrader.SeedFor(Id, request), SpacingFor(tier.Size));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<TrailBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<TrailViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class TrailViewFactory : IBoardViewFactory
    {
        private readonly TrailBoardModel _model;

        public TrailViewFactory(TrailBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("TrailBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<TrailBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Trail: lưới ô, đường đi vẽ bằng các đoạn nối tâm ô liên tiếp; ô có số là vòng tròn đậm.
    /// Ô đã đi tô nhạt màu nhấn; đoạn bị đứt (sau khi gợi ý sửa ô sai) để mờ cho tới khi vẽ tiếp.
    /// </summary>
    public sealed class TrailBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private TrailBoardModel _model;
        private TrailTileView[] _tiles;
        private readonly List<(int a, int b, Image ink, Image fill)> _links = new();
        private Image[] _jointInk, _jointFill;
        private bool _rope;
        private static Sprite _disc;

        // Đường đi béo, bo tròn: thân dày 0.34 ô, viền mực mảnh mỗi bên 0.03 ô; khớp nối ở mỗi tâm ô là hình tròn nên góc cua tròn trịa.
        private const float Thickness = 0.34f, InkWidth = 0.03f;
        private IDisposable _themeSubscription;
        private bool _pressed;

        public void Build(UiFactory ui, TrailBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;

            var frame = _ui.Panel("Lines", transform, ColorRole.Border, rounded: false);
            UiFactory.Stretch(frame.rectTransform, -4, -4, -4, -4);

            _tiles = new TrailTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                var rt = UiFactory.Rect($"Cell_{r}_{c}", transform);
                rt.anchorMin = new Vector2((float)c / n, 1f - (r + 1f) / n);
                rt.anchorMax = new Vector2((c + 1f) / n, 1f - (float)r / n);
                rt.offsetMin = new Vector2(1.5f, 1.5f);
                rt.offsetMax = new Vector2(-1.5f, -1.5f);
                var tile = rt.gameObject.AddComponent<TrailTileView>();
                tile.Background = rt.gameObject.AddComponent<Image>();
                _ui.ApplyCellTile(tile.Background);
                tile.Index = i;
                tile.Board = this;
                _tiles[i] = tile;
            }

            // Đoạn đường giữa hai ô kề (bật khi hai ô liên tiếp trên đường); nằm trên ô, dưới số.
            // Lớp mực (dày hơn) nằm dưới lớp màu, khớp tròn ở tâm ô để góc cua và hai đầu đều bo tròn.
            _rope = _ui.Picture("Tiles/rope") != null;
            _disc ??= Raster.Shape(96, (x, y) => Raster.Radius(x, y) <= 0.5f ? 1f : 0f);
            var inkLayer = UiFactory.Stretch(UiFactory.Rect("PathInk", transform));
            var fillLayer = UiFactory.Stretch(UiFactory.Rect("PathFill", transform));
            var inkT = Thickness + InkWidth * 2f;
            for (var i = 0; i < _tiles.Length; i++)
            {
                int r = i / n, c = i % n;
                if (c < n - 1) _links.Add((i, i + 1, _rope ? null : Link(inkLayer, HBar(r, c, n, inkT, 0f), false), Link(fillLayer, HBar(r, c, n, Thickness, 0f), _rope)));
                if (r < n - 1) _links.Add((i, i + n, _rope ? null : Link(inkLayer, VBar(r, c, n, inkT, 0f), false), Link(fillLayer, VBar(r, c, n, Thickness, 0f), _rope)));
            }
            _jointInk = new Image[_tiles.Length];
            _jointFill = new Image[_tiles.Length];
            if (!_rope)
            {
                for (var i = 0; i < _tiles.Length; i++) _jointInk[i] = Joint(inkLayer, i, n, inkT);
                for (var i = 0; i < _tiles.Length; i++) _jointFill[i] = Joint(fillLayer, i, n, Thickness);
            }

            for (var i = 0; i < _tiles.Length; i++)
            {
                var number = _model.Level.Numbers[i];
                if (number == 0) continue;
                int r = i / n, c = i % n;
                var dot = UiFactory.Rect("Number", transform);
                dot.anchorMin = new Vector2((c + 0.16f) / n, 1f - (r + 0.84f) / n);
                dot.anchorMax = new Vector2((c + 0.84f) / n, 1f - (r + 0.16f) / n);
                dot.offsetMin = dot.offsetMax = Vector2.zero;
                var circle = dot.gameObject.AddComponent<Image>();
                var sign = _ui.Picture("Isles/sign");
                circle.sprite = sign ?? _ui.Circle;
                circle.preserveAspect = true;
                circle.raycastTarget = false;
                if (sign == null) _ui.Themed(circle, ColorRole.TextPrimary);
                var label = _ui.Label("Text", dot, number.ToString(), 44, ColorRole.Background, bold: true);
                if (sign != null)
                {
                    // Cùng kiểu số với đảo của Isles: tấm biển gỗ, chữ số màu mực sẫm.
                    var themed = label.GetComponent<ThemedGraphic>();
                    if (themed != null) Destroy(themed);
                    label.color = new Color(0.24f, 0.16f, 0.1f);
                }
                UiFactory.Stretch(label.rectTransform, 2, 2, 2, 2);
                label.resizeTextForBestFit = true;
                label.resizeTextMinSize = 10;
                label.resizeTextMaxSize = 44;
            }

            _model.TileChanged += HandleTile;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        /// <summary>Đường vừa chạm tới một số (trừ số 1 và số cuối, số cuối là thắng): chuông "ting", cao dần theo số.</summary>
        private void HandleTile(int cell)
        {
            RenderAll();
            var number = _model.Level.Numbers[cell];
            if (number > 1 && number < _model.Level.Last && _model.OrderAt(cell) > 0 && !_model.IsSolved)
                FeedbackService.Current?.Play(FeedbackEvent.Goal, Mathf.Min(12, (number - 2) * 2));
        }

        // Thanh ngang / dọc nối tâm hai ô kề; hai đầu thanh do khớp tròn ở tâm ô che kín.
        private static (Vector2, Vector2) HBar(int r, int c, int n, float t, float extra) =>
            (new Vector2((c + 0.5f - extra) / n, 1f - (r + 0.5f + t / 2) / n), new Vector2((c + 1.5f + extra) / n, 1f - (r + 0.5f - t / 2) / n));

        private static (Vector2, Vector2) VBar(int r, int c, int n, float t, float extra) =>
            (new Vector2((c + 0.5f - t / 2) / n, 1f - (r + 1.5f + extra) / n), new Vector2((c + 0.5f + t / 2) / n, 1f - (r + 0.5f - extra) / n));

        private static Image Joint(Transform layer, int i, int n, float t)
        {
            int r = i / n, c = i % n;
            var rt = UiFactory.Rect("Joint", layer);
            rt.anchorMin = new Vector2((c + 0.5f - t / 2) / n, 1f - (r + 0.5f + t / 2) / n);
            rt.anchorMax = new Vector2((c + 0.5f + t / 2) / n, 1f - (r + 0.5f - t / 2) / n);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = _disc;
            image.raycastTarget = false;
            image.enabled = false;
            return image;
        }

        private Image Link(Transform layer, (Vector2 min, Vector2 max) bar, bool rope)
        {
            var (min, max) = bar;
            var rt = UiFactory.Rect("Link", layer);
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            // Skin có ảnh: đường đi là sợi dây thừng (lặp theo chiều dài, dây dọc xoay 90°).
            if (rope) return TiledStrip.Create(rt, _ui.Picture("Tiles/rope"), max.y - min.y > max.x - min.x);
            var image = rt.gameObject.AddComponent<Image>();
            image.raycastTarget = false;
            return image;
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            var theme = _ui.Theme;
            var length = _model.Length;
            var accent = theme.Get(ColorRole.AccentInk);
            var tactic = _model.PreviewedTactic;
            for (var i = 0; i < _tiles.Length; i++)
            {
                var order = _model.OrderAt(i);
                var color = theme.Get(ColorRole.Surface);
                if (order >= 1 && order <= length) color = Color.Lerp(color, accent, 0.22f);
                if (tactic != null && tactic.IsTarget(i)) color = Color.Lerp(color, theme.Get(ColorRole.Accent), 0.6f);
                _tiles[i].Background.color = color;
            }
            var ink = theme.Ink;
            var tint = _rope ? Color.white : accent;
            foreach (var (a, b, inkImage, image) in _links)
            {
                int oa = _model.OrderAt(a), ob = _model.OrderAt(b);
                var linked = oa > 0 && ob > 0 && Math.Abs(oa - ob) == 1;
                image.enabled = linked;
                if (inkImage != null) inkImage.enabled = linked;
                if (!linked) continue;
                var solid = Math.Max(oa, ob) <= length;
                image.color = Fade(tint, solid);
                if (inkImage != null) inkImage.color = Fade(ink, solid);
            }
            if (!_rope)
                for (var i = 0; i < _tiles.Length; i++)
                {
                    var order = _model.OrderAt(i);
                    var on = order > 0;
                    _jointInk[i].enabled = _jointFill[i].enabled = on;
                    if (!on) continue;
                    var solid = order <= length;
                    _jointInk[i].color = Fade(ink, solid);
                    _jointFill[i].color = Fade(tint, solid);
                }
        }

        private static Color Fade(Color c, bool solid) => solid ? c : new Color(c.r, c.g, c.b, 0.35f);

        internal void Down(int index)
        {
            if (_model.IsSolved) return;
            _pressed = true;
            _model.Press(index);
        }

        internal void Enter(int index)
        {
            if (_pressed) _model.Over(index);
        }

        internal void Up()
        {
            if (!_pressed) return;
            _pressed = false;
            _model.Release();
        }

        private void HandleHinted(int index) => _tiles[index].StartCoroutine(Tween.Pop(_tiles[index].transform, 1.1f, 0.2f));

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            RenderAll();
            for (var i = 0; i < _tiles.Length; i++)
                _tiles[i].StartCoroutine(Tween.Delay(_model.Level.Solution[i] * 0.015f, Tween.Pop(_tiles[i].transform, 1.12f, 0.25f)));
            yield break;
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.Changed -= RenderAll;
            _model.Solved -= HandleSolved;
            _model.Hinted -= HandleHinted;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class TrailTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal TrailBoardView Board;
        internal Image Background;

        public void OnPointerDown(PointerEventData eventData) => Board.Down(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.Enter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.Up();
    }
}
