using System;
using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Games.Duo
{
    public sealed class DuoGame : IPuzzleGame
    {
        public const string GameId = "duo";

        public string Id => GameId;
        public string DisplayName => "Duo";

        public string Summary =>
            Loc.T("Điền Chấm và Vòng: mỗi hàng, mỗi cột có số Chấm bằng số Vòng và không có 3 ô giống nhau liền nhau.");

        public string Rules =>
            Loc.T("1. Mỗi ô là một Chấm hoặc một Vòng.\n") +
            Loc.T("2. Mỗi hàng và mỗi cột có số Chấm bằng số Vòng.\n") +
            Loc.T("3. Không được có 3 ô giống nhau liền nhau theo hàng hoặc cột.\n") +
            Loc.T("4. Không có hai hàng giống hệt nhau, cũng không có hai cột giống hệt nhau.\n\n") +
            Loc.T("Mẹo: hai ô giống nhau đứng cạnh nhau thì hai ô kẹp hai đầu phải là loại kia. ") +
            Loc.T("Khi một hàng đã đủ một nửa là Chấm, các ô còn lại đều là Vòng.");

        public string ControlsHint => Loc.T("Chạm: Chấm → Vòng → trống. Giữ và kéo để điền nhiều ô. Ô in đậm là đề cho sẵn.");

        /// <summary>Đầu tuần lưới 6×6, cuối tuần (thứ 6 đến chủ nhật) lưới 8×8.</summary>
        public int SizeFor(DateId date) => date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday ? 8 : 6;

        public static DuoLevel ForDate(DateId date, int size) => DuoGenerator.Generate(size, date.Value * 37 + 11);

        /// <summary>Độ khó theo kỹ thuật cần dùng: 1 cặp/kẹp/đủ nửa, 2 không trùng, 3 thử và loại trừ.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 6×6, chỉ cần cặp, kẹp giữa, đủ một nửa"), 6, 1, 1),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6, cần luật không trùng hoặc thử và loại trừ"), 6, 2, 3),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 8×8, cần thử và loại trừ"), 8, 3, 5),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 10×10, cần thử và loại trừ"), 10, 3, 5),
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Duo"), Loc.T("Mục tiêu: điền mọi ô bằng Chấm hoặc Vòng. Mỗi hàng và mỗi cột có số Chấm bằng số Vòng.")),
            (Loc.T("Không quá hai"), Loc.T("Không được có 3 ô giống nhau liền nhau theo hàng hoặc cột. Không có hai hàng (hay hai cột) giống hệt nhau.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm một ô trống để điền Chấm, chạm lần nữa thành Vòng, lần nữa để xóa. Ô in đậm là đề cho sẵn, không sửa được.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, ô tô nhạt là lý do, ô tô đậm là nơi bạn cần điền.")),
        };

        public string TutorialMoveHint(int value) => (DuoMark)value switch
        {
            DuoMark.Dot => Loc.T("điền Chấm (chạm 1 lần)"),
            DuoMark.Ring => Loc.T("điền Vòng (chạm 2 lần)"),
            _ => Loc.T("xóa"),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 6, 1, 1);

        public DuoLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return ForDate(request.Date, SizeFor(request.Date));
            if (request.Mode == PlayMode.Tutorial)
                return PuzzleGrader.FindLevel(TutorialTier, 2026, seed => DuoGenerator.Generate(6, seed), level => new DuoBoardModel(level));
            var tier = TrainingTiers[request.Tier];
            return PuzzleGrader.FindLevel(tier, PuzzleGrader.SeedFor(Id, request),
                seed => DuoGenerator.Generate(tier.Size, seed), level => new DuoBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<DuoBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<DuoViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class DuoViewFactory : IBoardViewFactory
    {
        private readonly DuoBoardModel _model;

        public DuoViewFactory(DuoBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("DuoBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<DuoBoardView>().Build(ui, _model);
        }
    }

    /// <summary>View bàn Duo: lưới ô vuông bo góc, ô cho sẵn nền đậm hơn, ô lỗi phủ đỏ.</summary>
    public sealed class DuoBoardView : MonoBehaviour
    {
        private UiFactory _ui;
        private DuoBoardModel _model;
        private DuoTileView[] _tiles;
        private IDisposable _themeSubscription;

        private bool _pressed;
        private bool _dragging;
        private int _start;
        private DuoMark _from;
        private DuoMark _to;

        public void Build(UiFactory ui, DuoBoardModel model)
        {
            _ui = ui;
            _model = model;
            var n = model.Size;
            const float gap = 8f;

            _tiles = new DuoTileView[n * n];
            for (var i = 0; i < _tiles.Length; i++)
            {
                int row = i / n, col = i % n;
                var rt = UiFactory.Rect($"Tile_{row}_{col}", transform);
                rt.anchorMin = new Vector2((float)col / n, 1f - (row + 1f) / n);
                rt.anchorMax = new Vector2((col + 1f) / n, 1f - (float)row / n);
                rt.offsetMin = new Vector2(gap / 2, gap / 2);
                rt.offsetMax = new Vector2(-gap / 2, -gap / 2);

                var tile = rt.gameObject.AddComponent<DuoTileView>();
                tile.Background = rt.gameObject.AddComponent<Image>();
                ui.ApplyCellTile(tile.Background, ui.Rounded, Image.Type.Sliced);

                var symbol = UiFactory.Rect("Symbol", rt);
                symbol.anchorMin = new Vector2(0.2f, 0.2f);
                symbol.anchorMax = new Vector2(0.8f, 0.8f);
                symbol.offsetMin = symbol.offsetMax = Vector2.zero;
                tile.Symbol = symbol.gameObject.AddComponent<Image>();
                tile.Symbol.raycastTarget = false;

                tile.Index = i;
                tile.Board = this;
                _tiles[i] = tile;
            }

            _model.TileChanged += HandleTileChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private void RenderAll()
        {
            if (_tiles == null) return;
            for (var i = 0; i < _tiles.Length; i++) Render(i);
        }

        private void Render(int i)
        {
            var theme = _ui.Theme;
            var tile = _tiles[i];
            var given = !_model.IsEditable(i);
            var conflict = _model.Conflicts[i];

            var bg = theme.Get(given ? ColorRole.Border : ColorRole.Surface);
            if (given) bg.a = 0.18f;
            tile.Background.color = conflict ? Color.Lerp(bg, theme.Get(ColorRole.Error), 0.35f) : bg;

            // Đang xem gợi ý chiến thuật: ô sẽ đổi tô đậm, ô là "lý do" tô nhạt.
            var tactic = _model.PreviewedTactic;
            var accent = theme.Get(ColorRole.Accent);
            if (tactic != null && tactic.IsTarget(i)) tile.Background.color = Color.Lerp(bg, accent, 0.65f);
            else if (tactic != null && tactic.IsFocus(i)) tile.Background.color = Color.Lerp(bg, accent, 0.4f);

            var mark = _model.States[i];
            tile.Symbol.enabled = mark != DuoMark.Empty;
            // Skin có ảnh: Chấm là viên ngọc trai, Vòng là phao cứu sinh (giữ màu ảnh).
            var picture = _ui.Picture(mark == DuoMark.Dot ? "Isles/pearl" : "Isles/lifebuoy");
            tile.Symbol.sprite = picture ?? (mark == DuoMark.Dot ? _ui.Circle : _ui.Ring);
            tile.Symbol.color = picture != null ? Color.white : theme.Get(mark == DuoMark.Dot ? ColorRole.SymbolA : ColorRole.SymbolB);
        }

        private void HandleTileChanged(int i)
        {
            Render(i);
            if (_model.States[i] != DuoMark.Empty)
                _tiles[i].StartCoroutine(Tween.Pop(_tiles[i].Symbol.transform, 1.25f, 0.2f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private void HandleHinted(int index)
        {
            var tile = _tiles[index];
            var accent = _ui.Theme.Get(ColorRole.Accent);
            var normal = tile.Background.color;
            tile.StartCoroutine(Tween.Run(0.9f, x =>
            {
                tile.Background.color = Color.Lerp(accent, normal, x);
                if (x >= 1f) Render(index);
            }, x => x));
            tile.StartCoroutine(Tween.Pop(tile.transform, 1.12f, 0.3f));
        }

        private IEnumerator PlayWinWave()
        {
            for (var i = 0; i < _tiles.Length; i++)
            {
                var delay = (i / _model.Size + i % _model.Size) * 0.04f;
                _tiles[i].StartCoroutine(Tween.Delay(delay, Tween.Pop(_tiles[i].transform, 1.1f, 0.3f)));
            }
            yield break;
        }

        // Nhấn một ô: tính giá trị kế tiếp như khi chạm. Kéo qua ô khác: điền cùng giá trị đó vào mọi ô
        // sửa được đang cùng trạng thái với ô bắt đầu. Cả nét kéo là một bước hoàn tác.
        internal void PointerDown(int index)
        {
            if (_model.IsSolved || !_model.IsEditable(index)) return;
            _pressed = true;
            _dragging = false;
            _start = index;
            _from = _model.States[index];
            _to = DuoBoardModel.Next(_from);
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

    public sealed class DuoTileView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal DuoBoardView Board;
        internal Image Background;
        internal Image Symbol;

        public void OnPointerDown(PointerEventData eventData) => Board.PointerDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.PointerEnter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.PointerUp();
    }
}
