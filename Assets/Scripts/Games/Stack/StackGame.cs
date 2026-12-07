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

namespace DailyLogic.Games.Stack
{
    /// <summary>
    /// Đề Stack (thể loại ghép ô nhiều lớp, tương ứng trò Tiles của game gốc): các ô hình xếp chồng nhiều lớp.
    /// Chạm ô không bị che để đưa vào khay 7 chỗ; 3 ô cùng hình trong khay thì biến mất. Dọn sạch bảng là thắng.
    /// Vị trí tính theo nửa ô: ô chiếm [X, X+2) × [Y, Y+2); lớp lẻ lệch nửa ô để che một phần lớp dưới.
    /// </summary>
    [Serializable]
    public sealed class StackLevel
    {
        public const int TraySize = 7;

        public int Seed;
        public int Width;
        public int Height;
        public int[] X, Y, Layer, Kind;

        /// <summary>Một thứ tự chạm giải được (để kiểm tra và gợi ý).</summary>
        public int[] Order;

        public int Count => Kind.Length;

        /// <summary>Ô a bị ô b che: b ở lớp trên và hai ô chồng lên nhau.</summary>
        public bool Covers(int b, int a) =>
            Layer[b] > Layer[a] && Math.Abs(X[a] - X[b]) < 2 && Math.Abs(Y[a] - Y[b]) < 2;
    }

    public static class StackRules
    {
        public static bool IsOpen(StackLevel level, int tile, Func<int, bool> onBoard)
        {
            for (var b = 0; b < level.Count; b++)
                if (b != tile && onBoard(b) && level.Covers(b, tile)) return false;
            return true;
        }

        /// <summary>
        /// Tìm thứ tự chạm dọn sạch bảng từ trạng thái hiện tại (khay không vượt 7). Ghi nhớ các trạng thái bế tắc.
        /// </summary>
        public static List<int> Solve(StackLevel level, bool[] onBoard, List<int> tray)
        {
            var dead = new HashSet<string>();
            var path = new List<int>();
            return Search((bool[])onBoard.Clone(), new List<int>(tray)) ? path : null;

            bool Search(bool[] board, List<int> kinds)
            {
                if (board.All(b => !b)) return kinds.Count == 0;
                var key = string.Concat(board.Select(b => b ? '1' : '0')) + "|" + string.Join(",", kinds.OrderBy(k => k));
                if (dead.Contains(key)) return false;

                // Ưu tiên ô có hình đang có trong khay (sắp thành bộ ba).
                var open = Enumerable.Range(0, level.Count).Where(t => board[t] && IsOpen(level, t, i => board[i]))
                    .OrderByDescending(t => kinds.Count(k => k == level.Kind[t])).ToList();
                foreach (var t in open)
                {
                    var nextKinds = new List<int>(kinds) { level.Kind[t] };
                    if (nextKinds.Count(k => k == level.Kind[t]) == 3) nextKinds.RemoveAll(k => k == level.Kind[t]);
                    if (nextKinds.Count >= StackLevel.TraySize) continue;
                    board[t] = false;
                    path.Add(t);
                    if (Search(board, nextKinds)) return true;
                    path.RemoveAt(path.Count - 1);
                    board[t] = true;
                }
                dead.Add(key);
                return false;
            }
        }
    }

    public static class StackGenerator
    {
        /// <summary>Xếp các lớp ô (lớp lẻ lệch nửa ô), chia hình theo bộ ba, giữ đề nếu bộ giải dọn sạch được.</summary>
        public static StackLevel Generate(int seed, int width, int height, int layers, int kinds)
        {
            var rng = new SeededRandom(seed);
            for (var attempt = 0; attempt < 200; attempt++)
            {
                var xs = new List<int>();
                var ys = new List<int>();
                var ls = new List<int>();
                for (var layer = 0; layer < layers; layer++)
                {
                    var shift = layer % 2;
                    var w = width - shift;
                    var h = height - shift;
                    for (var y = 0; y < h; y++)
                    for (var x = 0; x < w; x++)
                    {
                        // Lớp trên thưa dần để đáy còn ô lộ ra.
                        if (layer > 0 && rng.Next(10) < 3 + layer) continue;
                        xs.Add(x * 2 + shift);
                        ys.Add(y * 2 + shift);
                        ls.Add(layer);
                    }
                }
                var count = xs.Count / 3 * 3;
                if (count < 9) continue;
                var order = rng.Shuffled(xs.Count).Take(count).ToArray();
                var kind = Enumerable.Range(0, count).Select(i => i / 3 % kinds).ToArray();
                var shuffled = rng.Shuffled(count).Select(i => kind[i]).ToArray();
                var level = new StackLevel
                {
                    Seed = seed,
                    Width = width,
                    Height = height,
                    X = order.Select(i => xs[i]).ToArray(),
                    Y = order.Select(i => ys[i]).ToArray(),
                    Layer = order.Select(i => ls[i]).ToArray(),
                    Kind = shuffled,
                };
                var solution = StackRules.Solve(level, Enumerable.Repeat(true, count).ToArray(), new List<int>());
                if (solution == null) continue;
                level.Order = solution.ToArray();
                return level;
            }
            throw new InvalidOperationException($"Không sinh được đề Stack với seed {seed}.");
        }
    }

    /// <summary>Giá trị ô: 0 = trên bảng, 1 = đã biến mất (đủ bộ ba), k ≥ 2 = trong khay (chạm ở lượt k - 2).</summary>
    public enum StackTile
    {
        OnBoard = 0,
        Cleared = 1,
    }

    public sealed class StackBoardModel : PuzzleBoard<StackTile>
    {
        public StackLevel Level { get; }

        /// <summary>Ô bị che hoặc khay đầy khi chạm (view rung ô đó).</summary>
        public event Action<int> Bumped;

        public StackBoardModel(StackLevel level) : base(level.Count) => Level = level;

        public bool OnBoard(int tile) => Cells[tile] == StackTile.OnBoard;
        public bool InTray(int tile) => (int)Cells[tile] >= 2;
        public bool IsOpen(int tile) => OnBoard(tile) && StackRules.IsOpen(Level, tile, OnBoard);

        /// <summary>Các ô trong khay theo thứ tự chạm.</summary>
        public List<int> Tray() => Enumerable.Range(0, Cells.Length).Where(InTray).OrderBy(t => (int)Cells[t]).ToList();

        public void Tap(int tile)
        {
            if (IsSolved || Frozen || !OnBoard(tile)) return;
            var tray = Tray();
            if (!IsOpen(tile) || (tray.Count >= StackLevel.TraySize - 1 && tray.Count(t => Level.Kind[t] == Level.Kind[tile]) < 2))
            {
                Bumped?.Invoke(tile);
                if (!StrictMistakes) return;
            }
            var turn = Cells.Max(c => (int)c) + 1;
            BeginAction();
            Set(tile, (StackTile)Math.Max(2, turn));
            var same = Tray().Where(t => Level.Kind[t] == Level.Kind[tile]).ToList();
            if (same.Count == 3)
                foreach (var t in same) Set(t, StackTile.Cleared);
            EndAction();
        }

        /// <summary>Lấy ô đang bị che, hoặc khay đầy 7 ô: phạm luật.</summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            var tray = Tray();
            if (tray.Count >= StackLevel.TraySize)
                foreach (var t in tray) bad[t] = true;
            foreach (var t in tray)
                for (var b = 0; b < Cells.Length; b++)
                    if (OnBoard(b) && Level.Covers(b, t)) bad[t] = true;
            return bad;
        }

        protected override bool CheckSolved() => Cells.All(c => c == StackTile.Cleared);

        protected override bool IsWrong(int index) => false;

        protected override bool TryGetHintMove(out int index, out StackTile value)
        {
            index = -1;
            value = StackTile.OnBoard;
            return false;
        }

        /// <summary>
        /// Gợi ý: ô nên chạm tiếp theo (bộ giải tìm thứ tự dọn sạch từ trạng thái hiện tại);
        /// không còn cách nào thì khuyên hoàn tác. Ô cùng hình với ô trong khay được ưu tiên.
        /// </summary>
        protected override TacticHint FindGameTactic()
        {
            var tray = Tray();
            var plan = StackRules.Solve(Level, Enumerable.Range(0, Cells.Length).Select(OnBoard).ToArray(), tray.Select(t => Level.Kind[t]).ToList());
            if (plan == null || plan.Count == 0)
                return new TacticHint(Loc.T("Khay sắp kẹt"),
                    Loc.T("Từ đây không còn cách dọn sạch bảng mà khay không bị đầy. Hãy hoàn tác vài lượt."),
                    Array.Empty<int>(), Array.Empty<(int, int)>(), 1);

            var tile = plan[0];
            var turn = Math.Max(2, Cells.Max(c => (int)c) + 1);
            var moves = new List<(int, int)> { (tile, turn) };
            var same = tray.Where(t => Level.Kind[t] == Level.Kind[tile]).ToList();
            if (same.Count == 2)
            {
                moves.Clear();
                moves.Add((tile, (int)StackTile.Cleared));
                moves.AddRange(same.Select(t => (t, (int)StackTile.Cleared)));
            }
            var difficulty = tray.Count >= 5 ? 3 : tray.Count >= 3 ? 2 : 1;
            return new TacticHint(Loc.T("Ô nên lấy tiếp"),
                same.Count > 0
                    ? Loc.F("Ô tô đậm cùng hình với {0} ô đang trong khay, lấy nó để tiến tới bộ ba.", same.Count)
                    : Loc.T("Ô tô đậm đang không bị che, và lấy nó vẫn còn đường dọn sạch bảng mà khay không đầy."),
                new[] { tile }, moves, difficulty);
        }

        protected override string DescribeState(StackTile state) => state switch
        {
            StackTile.OnBoard => Loc.T("trên bảng"),
            StackTile.Cleared => Loc.T("đã ghép"),
            _ => Loc.T("trong khay"),
        };
    }

    /// <summary>
    /// Stack: như game gốc, trò này chỉ có đề hằng ngày (không có Journey/luyện tập).
    /// </summary>
    public sealed class StackGame : IPuzzleGame
    {
        public const string GameId = "stack";

        public string Id => GameId;
        public string DisplayName => "Stack";

        public string Summary => Loc.T("Lấy các ô không bị che vào khay; ba ô cùng hình thì biến mất. Dọn sạch bảng trước khi khay đầy.");

        public string Rules =>
            Loc.T("1. Chỉ lấy được ô không bị ô lớp trên che.\n") +
            Loc.T("2. Ô lấy ra vào khay 7 chỗ; đủ ba ô cùng hình thì cả ba biến mất.\n") +
            Loc.T("3. Dọn sạch bảng là thắng; khay đầy thì phải hoàn tác.\n\n") +
            Loc.T("Mẹo: ưu tiên lấy ô cùng hình với ô đang trong khay, và mở các ô đang che nhiều ô khác.");

        public string ControlsHint => Loc.T("Chạm ô không bị che để đưa vào khay. Ba ô cùng hình sẽ biến mất.");

        public int SizeFor(DateId date) => 4;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Stack"), Loc.T("Mục tiêu: dọn sạch các ô xếp chồng trên bảng.")),
            (Loc.T("Khay bảy chỗ"), Loc.T("Ô bạn chạm bay xuống khay bảy chỗ ở dưới. Đủ ba ô cùng hình thì cả ba biến mất. Khi khay đã có sáu ô, chỉ lấy được ô làm thành bộ ba; lỡ kẹt thì bấm Hoàn tác.")),
            (Loc.T("Ô bị che"), Loc.T("Ô nằm dưới (tối hơn) chưa lấy được, phải lấy các ô đang che nó trước.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, ô tô đậm là ô nên lấy tiếp.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("chạm ô tô đậm");
        public bool OwnTileFx => true;

        /// <summary>4 bậc x 300 màn: bàn rộng dần, nhiều lớp và nhiều loại hình hơn.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Bàn 4×4, 2 lớp, 5 loại hình"), 4, 1, 5, 300),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Bàn 4×5, 3 lớp, 6 loại hình"), 4, 1, 5, 300),
            new TrainingTier(Loc.T("Khó"), Loc.T("Bàn 5×5, 3 lớp, 7 loại hình"), 5, 1, 5, 300),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Bàn 5×6, 3 lớp, 8 loại hình"), 5, 1, 5, 300),
        };

        private static readonly (int width, int height, int layers, int kinds)[] TierShape =
        {
            (4, 4, 2, 5), (4, 5, 3, 6), (5, 5, 3, 7), (5, 6, 3, 8),
        };

        public bool SupportsStrictMistakes => false;

        /// <summary>Đề phụ trong ngày (đề 2..4): bàn rộng dần, thêm hình.</summary>
        private static readonly (int width, int height, int layers, int kinds)[] ExtraShape =
        {
            (4, 5, 3, 6), (4, 5, 3, 7), (5, 5, 3, 7), (5, 6, 3, 8),
        };

        public StackLevel LevelFor(LevelRequest request) => request.Mode == PlayMode.Tutorial
            ? StackGenerator.Generate(2026, 3, 3, 2, 3)
            : request.Mode == PlayMode.Training
            ? StackGenerator.Generate(PuzzleGrader.SeedFor(Id, request), TierShape[request.Tier].width, TierShape[request.Tier].height,
                TierShape[request.Tier].layers, TierShape[request.Tier].kinds)
            : request.Mode == PlayMode.DailyExtra
            ? StackGenerator.Generate(request.Date.Value * 103 + 53 + request.Stage * 7919,
                ExtraShape[request.Stage].width, ExtraShape[request.Stage].height,
                ExtraShape[request.Stage].layers, ExtraShape[request.Stage].kinds)
            : StackGenerator.Generate(request.Date.Value * 103 + 53, 4, 5, 3, 6);

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<StackBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<StackViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class StackViewFactory : IBoardViewFactory
    {
        private readonly StackBoardModel _model;

        public StackViewFactory(StackBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("StackBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<StackBoardView>().Build(ui, _model);
        }
    }

    /// <summary>Bàn Stack: các ô xếp theo lớp (lớp trên vẽ sau); ô bị che tối đi. Khay 7 chỗ ở dưới.</summary>
    public sealed class StackBoardView : MonoBehaviour
    {
        private static readonly ColorRole[] Inks = { ColorRole.SymbolA, ColorRole.SymbolB, ColorRole.AccentInk };

        private UiFactory _ui;
        private StackBoardModel _model;
        private Image[] _tiles;
        private Image[] _faces;
        private RectTransform[] _rects;
        private Image[] _slots;
        private Image[] _slotFaces;
        private IDisposable _themeSubscription;

        // Hoạt ảnh: khay hiển thị đi sau model một nhịp để ô kịp bay xuống, đủ 3 thì bay lên gộp lại.
        private readonly List<int> _displayTray = new();
        private readonly HashSet<int> _hidden = new();
        private readonly Queue<(int tile, List<int> cleared)> _moves = new();
        private readonly List<GameObject> _flyers = new();
        private bool[] _knownOnBoard, _knownCleared;
        private Coroutine _runner;
        private RectTransform _fxRoot;

        // Báo động khay: nền khay ngả đỏ dần khi còn ít chỗ, chớp + dòng nhắc khi chạm mà khay đã đầy.
        private RectTransform _tray;
        private Image _trayBack;
        private Image _trayHint;
        private float _trayFlash;
        private Coroutine _trayFlashRunner;

        public void Build(UiFactory ui, StackBoardModel model)
        {
            _ui = ui;
            _model = model;
            var level = model.Level;
            float unitsW = level.Width * 2, unitsH = level.Height * 2;
            var unit = Mathf.Max(unitsW, unitsH);

            var area = UiFactory.Rect("Area", transform);
            area.anchorMin = new Vector2(0, 0.17f);
            area.anchorMax = new Vector2(1, 1);
            area.offsetMin = area.offsetMax = Vector2.zero;

            _tiles = new Image[level.Count];
            _faces = new Image[level.Count];
            _rects = new RectTransform[level.Count];
            foreach (var t in Enumerable.Range(0, level.Count).OrderBy(i => level.Layer[i]))
            {
                var rt = UiFactory.Rect($"Tile_{t}", area);
                var x0 = (level.X[t] + (unit - unitsW) / 2f) / unit;
                var y0 = (level.Y[t] + (unit - unitsH) / 2f) / unit;
                rt.anchorMin = new Vector2(x0, 1f - y0 - 2f / unit);
                rt.anchorMax = new Vector2(x0 + 2f / unit, 1f - y0);
                rt.offsetMin = new Vector2(3, 3 + level.Layer[t] * 4);
                rt.offsetMax = new Vector2(-3, -3 + level.Layer[t] * 4);
                var tile = rt.gameObject.AddComponent<Image>();
                _ui.ApplyCellTile(tile, _ui.Rounded, Image.Type.Sliced); // ô dùng viên gạch nền chung
                rt.gameObject.AddComponent<StackTileView>().Init(this, t);
                _tiles[t] = tile;
                InkOutline.Add(_ui.Theme, tile, 4f);
                _rects[t] = rt;
                _faces[t] = Face(rt, level.Kind[t]);
            }

            _trayBack = UiFactory.Rect("TrayBack", transform).gameObject.AddComponent<Image>();
            var back = _trayBack.rectTransform;
            back.anchorMin = new Vector2(0, 0);
            back.anchorMax = new Vector2(1, 0.14f);
            back.offsetMin = new Vector2(-6, -6);
            back.offsetMax = new Vector2(6, 6);
            _trayBack.sprite = _ui.Rounded;
            _trayBack.type = Image.Type.Sliced;
            _trayBack.raycastTarget = false;
            _trayBack.color = Color.clear;

            var tray = UiFactory.Rect("Tray", transform);
            tray.anchorMin = new Vector2(0, 0);
            tray.anchorMax = new Vector2(1, 0.14f);
            tray.offsetMin = tray.offsetMax = Vector2.zero;
            _tray = tray;
            UiFactory.Horizontal(tray.gameObject, 8);
            _slots = new Image[StackLevel.TraySize];
            _slotFaces = new Image[StackLevel.TraySize];
            for (var k = 0; k < _slots.Length; k++)
            {
                _slots[k] = _ui.Panel("Slot", tray, ColorRole.SurfaceAlt);
                _slotFaces[k] = Face((RectTransform)_slots[k].transform, 0);
            }

            // Dòng nhắc "khay đầy" ngay trên khay, chỉ hiện thoáng khi chạm mà khay không còn chỗ.
            _trayHint = _ui.Panel("TrayHint", transform, ColorRole.Surface);
            _trayHint.raycastTarget = false;
            var hint = _trayHint.rectTransform;
            hint.anchorMin = hint.anchorMax = new Vector2(0.5f, 0.14f);
            hint.pivot = new Vector2(0.5f, 0f);
            hint.sizeDelta = new Vector2(560, 72);
            hint.anchoredPosition = new Vector2(0, 14);
            var hintLabel = _ui.Label("Label", hint, Loc.T("Khay đầy – hãy Hoàn tác"), 34, ColorRole.Error, bold: true);
            UiFactory.Stretch(hintLabel.rectTransform, 12, 0, 12, 0);
            _trayHint.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;
            _trayHint.gameObject.SetActive(false);

            _fxRoot = UiFactory.Stretch(UiFactory.Rect("Flyers", transform));
            _displayTray.AddRange(_model.Tray());
            Snapshot();
            _model.Changed += HandleChanged;
            _model.Bumped += HandleBumped;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private Image Face(RectTransform parent, int kind)
        {
            var rt = UiFactory.Rect("Face", parent);
            rt.anchorMin = new Vector2(0.18f, 0.18f);
            rt.anchorMax = new Vector2(0.82f, 0.82f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = rt.gameObject.AddComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            SetFace(image, kind);
            return image;
        }

        /// <summary>Có ảnh trái cây thì mỗi loại là một trái cây vẽ tay, không thì hình tròn / sao / vòng tô màu.</summary>
        private void SetFace(Image image, int kind) =>
            image.sprite = (_ui.GameArt && FruitIcons.Available) ? FruitIcons.For(kind) : (kind % 3) switch { 0 => _ui.Circle, 1 => _ui.Star, _ => _ui.Ring };

        private Color Ink(int kind) => (_ui.GameArt && FruitIcons.Available) ? Color.white : _ui.Theme.Get(Inks[kind / 3 % 3]);

        private void RenderAll()
        {
            if (_tiles == null) return;
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            for (var t = 0; t < _tiles.Length; t++)
            {
                var visible = _model.OnBoard(t);
                _tiles[t].gameObject.SetActive(visible);
                if (!visible) continue;
                var open = _model.IsOpen(t);
                // Ô bị che: nền sẫm hẳn và hình mờ đi, để chỉ các ô lấy được là nổi bật.
                var color = open ? theme.Get(ColorRole.Surface) : Color.Lerp(theme.Get(ColorRole.SurfaceAlt), theme.Get(ColorRole.TextSecondary), 0.35f);
                if (tactic != null && tactic.IsFocus(t)) color = Color.Lerp(color, theme.Get(ColorRole.Accent), 0.6f);
                _tiles[t].color = color;
                var ink = Ink(_model.Level.Kind[t]);
                if (!open) ink = Color.Lerp(ink, color, 0.68f);
                _faces[t].color = ink;
            }
            // Khay 5 ô: ngả đỏ nhẹ (cảnh báo); 6 ô trở lên: đỏ rõ (chỉ còn lấy được ô làm thành bộ ba). Chớp khi chạm lúc đầy.
            var held = _model.Tray().Count;
            var danger = held >= StackLevel.TraySize - 1 ? 0.45f : held >= StackLevel.TraySize - 2 ? 0.2f : 0f;
            danger = Mathf.Max(danger, _trayFlash * 0.75f);
            var error = theme.Get(ColorRole.Error);
            _trayBack.color = new Color(error.r, error.g, error.b, danger * 0.8f);
            var tray = _displayTray;
            for (var k = 0; k < _slots.Length; k++)
            {
                var filled = k < tray.Count && !_hidden.Contains(tray[k]);
                _slotFaces[k].enabled = filled;
                var slotColor = theme.Get(filled ? ColorRole.Surface : ColorRole.SurfaceAlt);
                _slots[k].color = filled ? slotColor : Color.Lerp(slotColor, error, danger);
                if (!filled) continue;
                var kind = _model.Level.Kind[tray[k]];
                SetFace(_slotFaces[k], kind);
                _slotFaces[k].color = Ink(kind);
            }
        }

        private bool IsCleared(int t) => !_model.OnBoard(t) && !_model.InTray(t);

        private void Snapshot()
        {
            _knownOnBoard = Enumerable.Range(0, _tiles.Length).Select(_model.OnBoard).ToArray();
            _knownCleared = Enumerable.Range(0, _tiles.Length).Select(IsCleared).ToArray();
        }

        /// <summary>
        /// Bàn đổi: một ô vừa rời bàn thì xếp hàng hoạt ảnh bay xuống khay (và gộp nếu đủ 3);
        /// hoàn tác / xóa hết thì bỏ hoạt ảnh, khay hiện đúng như model.
        /// </summary>
        private void HandleChanged()
        {
            var n = _tiles.Length;
            var moved = Enumerable.Range(0, n).Where(t => _knownOnBoard[t] && !_model.OnBoard(t)).ToList();
            var cleared = Enumerable.Range(0, n).Where(t => !_knownCleared[t] && IsCleared(t)).ToList();
            var back = Enumerable.Range(0, n).Any(t => (!_knownOnBoard[t] && _model.OnBoard(t)) || (_knownCleared[t] && !IsCleared(t)));
            Snapshot();
            if (back || moved.Count > 1 || (moved.Count == 0 && cleared.Count > 0) || !isActiveAndEnabled) ResetAnimations();
            else if (moved.Count == 1)
            {
                _moves.Enqueue((moved[0], cleared));
                _runner ??= StartCoroutine(RunMoves());
            }
            RenderAll();
        }

        private void ResetAnimations()
        {
            if (_runner != null) StopCoroutine(_runner);
            _runner = null;
            _moves.Clear();
            foreach (var f in _flyers) if (f != null) Destroy(f);
            _flyers.Clear();
            _hidden.Clear();
            _displayTray.Clear();
            _displayTray.AddRange(_model.Tray());
        }

        private Vector3 LocalCenter(RectTransform rt) => _fxRoot.InverseTransformPoint(rt.TransformPoint(rt.rect.center));

        /// <summary>Bản sao của một ô (nền, viền, hình) để bay trên bàn mà không đụng tới ô thật.</summary>
        private RectTransform MakeFlyer(int tile, RectTransform source)
        {
            var rt = UiFactory.Rect("Flyer", _fxRoot);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = source.rect.size;
            rt.localPosition = LocalCenter(source);
            var image = rt.gameObject.AddComponent<Image>();
            _ui.ApplyCellTile(image, _ui.Rounded, Image.Type.Sliced);
            image.color = _ui.Theme.Get(ColorRole.Surface);
            image.raycastTarget = false;
            InkOutline.Add(_ui.Theme, image, 4f);
            var kind = _model.Level.Kind[tile];
            var face = Face(rt, kind);
            face.color = Ink(kind);
            _flyers.Add(rt.gameObject);
            return rt;
        }

        private void Release(RectTransform flyer)
        {
            _flyers.Remove(flyer.gameObject);
            Destroy(flyer.gameObject);
        }

        private IEnumerator RunMoves()
        {
            while (_moves.Count > 0)
            {
                var (tile, cleared) = _moves.Dequeue();
                var speed = _moves.Count > 0 ? 0.55f : 1f; // chạm dồn dập thì hoạt ảnh nhanh lên cho kịp
                var slot = _displayTray.Count;
                if (slot >= _slots.Length)
                {
                    ResetAnimations();
                    RenderAll();
                    break;
                }
                _displayTray.Add(tile);
                _hidden.Add(tile);
                RenderAll();
                var target = (RectTransform)_slots[slot].transform;
                var flyer = MakeFlyer(tile, _rects[tile]);
                Vector2 from = flyer.localPosition, to = LocalCenter(target);
                Vector2 sizeFrom = flyer.sizeDelta, sizeTo = target.rect.size;
                var tilt = to.x < from.x ? 1f : -1f;
                // Nhảy bật lên một chút, xoay lắc rồi rơi bịch xuống đúng chỗ trong khay.
                yield return Tween.Run(0.36f * speed, x =>
                {
                    flyer.localPosition = Vector2.Lerp(from, to, x) + Vector2.up * (Mathf.Sin(x * Mathf.PI) * 90f);
                    flyer.sizeDelta = Vector2.Lerp(sizeFrom, sizeTo, x);
                    flyer.localEulerAngles = new Vector3(0, 0, Mathf.Sin(x * Mathf.PI * 2f) * 14f * tilt);
                    var grow = 1f + Mathf.Sin(x * Mathf.PI) * 0.18f;
                    flyer.localScale = new Vector3(grow, grow, 1f);
                }, x => x < 0.5f ? 2f * x * x : 1f - Mathf.Pow(-2f * x + 2f, 2f) / 2f);
                Release(flyer);
                _hidden.Remove(tile);
                RenderAll();
                Punch.Play(target, 0.25f, 0.32f);
                if (cleared.Count == 3) yield return Merge(cleared, speed);
            }
            _runner = null;
        }

        /// <summary>Đủ 3 ô giống nhau: cả ba bật lên thành hình quạt, nhún nhảy, xoay tít rồi hút vào nhau và nổ thành hạt.</summary>
        private IEnumerator Merge(List<int> tiles, float speed)
        {
            if (!_model.IsSolved) FeedbackService.Current?.Play(FeedbackEvent.Goal); // đủ bộ ba: chuông "ting"
            yield return new WaitForSecondsRealtime(0.06f * speed);
            var flyers = new List<RectTransform>();
            var starts = new List<Vector2>();
            foreach (var t in tiles)
            {
                var i = _displayTray.IndexOf(t);
                if (i < 0) continue;
                var f = MakeFlyer(t, (RectTransform)_slots[i].transform);
                flyers.Add(f);
                starts.Add(f.localPosition);
                _hidden.Add(t);
            }
            RenderAll();
            if (flyers.Count > 0)
            {
                var center = starts.Aggregate(Vector2.zero, (a, b) => a + b) / starts.Count + Vector2.up * 170f;
                var spread = flyers[0].sizeDelta.x * 1.05f;
                var fan = new List<Vector2>();
                for (var i = 0; i < flyers.Count; i++) fan.Add(center + new Vector2((i - (flyers.Count - 1) / 2f) * spread, i == 1 ? 24f : 0f));
                yield return Tween.Run(0.3f * speed, x =>
                {
                    for (var i = 0; i < flyers.Count; i++)
                    {
                        flyers[i].localPosition = Vector2.LerpUnclamped(starts[i], fan[i], x);
                        flyers[i].localEulerAngles = new Vector3(0, 0, (i - 1) * -18f * x);
                        var s = 1f + 0.25f * x;
                        flyers[i].localScale = new Vector3(s, s, 1f);
                    }
                }, Tween.EaseOutBack);
                // nhún nhảy tại chỗ một nhịp, lệch pha nhau như đang múa
                yield return Tween.Run(0.18f * speed, x =>
                {
                    for (var i = 0; i < flyers.Count; i++)
                        flyers[i].localPosition = fan[i] + Vector2.up * (Mathf.Sin((x + i * 0.25f) * Mathf.PI * 2f) * 14f);
                }, x => x);
                yield return Tween.Run(0.2f * speed, x =>
                {
                    for (var i = 0; i < flyers.Count; i++)
                    {
                        flyers[i].localPosition = Vector2.Lerp(fan[i], center, x * x);
                        flyers[i].localEulerAngles = new Vector3(0, 0, (i - 1) * -18f + 300f * x);
                        var s = 1.25f + 0.25f * x;
                        flyers[i].localScale = new Vector3(s, s, 1f);
                    }
                }, x => x);
                var fx = FxLayer.Current;
                if (fx != null)
                {
                    var at = fx.LocalOf(flyers[0]);
                    var kindColor = FxLayer.Vivid(Ink(_model.Level.Kind[tiles[0]]));
                    fx.Burst(at, _ui.Star, new[] { kindColor, FxLayer.Vivid(_ui.Theme.Get(ColorRole.Accent)), new Color(1f, 0.85f, 0.3f) }, 18, 900f, 34f, 0.6f, -1100f);
                    fx.Ripple(at, _ui.Ring, kindColor, 220f);
                }
                foreach (var f in flyers) Release(f);
            }
            foreach (var t in tiles)
            {
                _displayTray.Remove(t);
                _hidden.Remove(t);
            }
            RenderAll();
            for (var k = 0; k < _displayTray.Count; k++) Punch.Play(_slots[k].transform, 0.12f, 0.25f, k * 0.03f);
        }

        private void HandleBumped(int tile)
        {
            // Ô bị che hoặc khay sắp đầy: "bụp" nhẹ để người chơi biết chạm này không được (Stack không có Ba mạng).
            FeedbackService.Current?.Play(FeedbackEvent.Nope);
            StartCoroutine(Shake(_rects[tile]));
            // Ô không bị che mà vẫn không lấy được: khay đã đầy. Chớp đỏ khay, lắc khay và nhắc hoàn tác.
            if (!_model.IsOpen(tile) || !isActiveAndEnabled) return;
            if (_trayFlashRunner != null) StopCoroutine(_trayFlashRunner);
            _trayFlashRunner = StartCoroutine(FlashTrayFull());
        }

        private IEnumerator FlashTrayFull()
        {
            _trayHint.gameObject.SetActive(true);
            _trayHint.transform.SetAsLastSibling();
            var group = _trayHint.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            StartCoroutine(Tween.Pop(_trayHint.transform, 1.12f, 0.25f));
            yield return Tween.Run(0.45f, x =>
            {
                _trayFlash = Mathf.Abs(Mathf.Sin(x * Mathf.PI * 2f)); // hai nhịp chớp
                _tray.anchoredPosition = new Vector2(Mathf.Sin(x * Mathf.PI * 6f) * 10f * (1f - x), 0f);
                RenderAll();
            }, x => x);
            _trayFlash = 0f;
            _tray.anchoredPosition = Vector2.zero;
            RenderAll();
            yield return new WaitForSecondsRealtime(1.1f);
            yield return Tween.Run(0.3f, x => group.alpha = 1f - x, x => x);
            _trayHint.gameObject.SetActive(false);
            _trayFlashRunner = null;
        }

        private static IEnumerator Shake(RectTransform rt)
        {
            var origin = rt.anchoredPosition;
            yield return Tween.Run(0.25f, x => rt.anchoredPosition = origin + new Vector2(Mathf.Sin(x * Mathf.PI * 6f) * 8f * (1f - x), 0f));
            rt.anchoredPosition = origin;
        }

        internal void Click(int tile)
        {
            _model.Tap(tile);
            RenderAll();
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.Changed -= HandleChanged;
            _model.Bumped -= HandleBumped;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class StackTileView : MonoBehaviour, IPointerClickHandler
    {
        private StackBoardView _board;
        internal int Index; // tên "Index" để TutorialHand.IndexCells tìm thấy ô

        public void Init(StackBoardView board, int tile)
        {
            _board = board;
            Index = tile;
        }

        public void OnPointerClick(PointerEventData eventData) => _board.Click(Index);
    }
}
