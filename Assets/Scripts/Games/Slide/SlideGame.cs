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

namespace DailyLogic.Games.Slide
{
    /// <summary>Giá trị một mũi tên: 0 = còn trên bảng, 1 = đã rút.</summary>
    public enum SlideArrow
    {
        Present = 0,
        Removed = 1,
    }

    /// <summary>
    /// Bàn Slide: mỗi "ô" của PuzzleBoard là một mũi tên. Chạm mũi tên thoáng đường thì nó trượt ra;
    /// mũi tên bị chặn thì rung (ở thử thách Ba mạng thì mất một mạng).
    /// </summary>
    public sealed class SlideBoardModel : PuzzleBoard<SlideArrow>
    {
        public SlideLevel Level { get; }
        private readonly int[] _owner;

        /// <summary>Mũi tên bị chặn khi chạm (view rung mũi tên đó).</summary>
        public event Action<int> Bumped;

        public SlideBoardModel(SlideLevel level) : base(level.Count)
        {
            Level = level;
            _owner = SlideRules.Owners(level);
        }

        public int OwnerAt(int cell) => _owner[cell];
        public bool IsRemoved(int arrow) => Cells[arrow] == SlideArrow.Removed;
        public bool[] RemovedFlags() => Cells.Select(c => c == SlideArrow.Removed).ToArray();
        public bool IsFree(int arrow) => SlideRules.IsFree(Level, arrow, _owner, RemovedFlags());

        public void Tap(int arrow)
        {
            if (IsSolved || Frozen || IsRemoved(arrow)) return;
            if (!IsFree(arrow) && !StrictMistakes)
            {
                Bumped?.Invoke(arrow);
                return;
            }
            // Chế độ nghiêm ngặt: cứ rút, PuzzleBoard thấy vi phạm sẽ hủy và tính một lần sai.
            if (!IsFree(arrow)) Bumped?.Invoke(arrow);
            BeginAction();
            Set(arrow, SlideArrow.Removed);
            EndAction();
        }

        /// <summary>Đã rút một mũi tên trong khi còn mũi tên khác trên đường trước đầu nó: phạm luật.</summary>
        protected override bool[] FindConflicts()
        {
            var removed = RemovedFlags();
            var bad = new bool[Cells.Length];
            for (var k = 0; k < Cells.Length; k++)
                if (removed[k] && !SlideRules.IsFree(Level, k, _owner, removed)) bad[k] = true;
            return bad;
        }

        protected override bool CheckSolved() => Cells.All(c => c == SlideArrow.Removed);

        protected override bool IsWrong(int index) => FindConflicts()[index];

        protected override bool TryGetHintMove(out int index, out SlideArrow value)
        {
            value = SlideArrow.Removed;
            for (index = 0; index < Cells.Length; index++)
                if (!IsRemoved(index) && IsFree(index)) return true;
            index = -1;
            return false;
        }

        /// <summary>
        /// Gợi ý: một mũi tên đang thoáng đường. Rút mũi tên thoáng không bao giờ làm bế tắc (chỉ mở thêm chỗ),
        /// nên chọn mũi tên mà rút xong mở đường cho nhiều mũi tên khác nhất. Bảng chỉ còn ít mũi tên thoáng thì khó hơn.
        /// </summary>
        protected override TacticHint FindGameTactic()
        {
            var free = Enumerable.Range(0, Cells.Length).Where(k => !IsRemoved(k) && IsFree(k)).ToList();
            if (free.Count == 0) return null;
            var removed = RemovedFlags();
            var best = free.OrderByDescending(k =>
            {
                removed[k] = true;
                var opened = Enumerable.Range(0, Cells.Length).Count(o => !removed[o] && SlideRules.IsFree(Level, o, _owner, removed));
                removed[k] = false;
                return opened;
            }).First();
            var difficulty = free.Count >= 3 ? 1 : free.Count == 2 ? 2 : 3;
            return new TacticHint(Loc.T("Mũi tên thoáng đường"),
                Loc.T("Phía trước đầu mũi tên tô đậm không còn mũi tên nào chắn, nên rút được ngay. ") +
                Loc.T("Rút nó trước sẽ mở đường cho nhiều mũi tên khác nhất."),
                Level.Ray(best).ToArray(), new[] { (best, (int)SlideArrow.Removed) }, difficulty);
        }

        protected override string DescribeState(SlideArrow state) =>
            state == SlideArrow.Removed ? Loc.T("đã rút") : Loc.T("còn trên bảng");
    }

    /// <summary>Slide: thể loại rút mũi tên, tương ứng trò Arrows của game gốc.</summary>
    public sealed class SlideGame : IPuzzleGame
    {
        public const string GameId = "slide";

        public string Id => GameId;
        public string DisplayName => "Slide";

        public string Summary => Loc.T("Rút hết các mũi tên khỏi bảng: mũi tên chỉ trượt ra được khi phía trước đầu nó không còn mũi tên nào chắn.");

        public string Rules =>
            Loc.T("1. Chạm một mũi tên để nó trượt ra khỏi bảng theo hướng đầu mũi tên.\n") +
            Loc.T("2. Mũi tên chỉ trượt được khi đường thẳng phía trước đầu nó tới mép bảng không còn mũi tên nào.\n") +
            Loc.T("3. Rút hết mọi mũi tên là thắng.\n\n") +
            Loc.T("Mẹo: tìm mũi tên chắn đường nhiều mũi tên khác nhất mà đang thoáng, rút nó trước.");

        public string ControlsHint => Loc.T("Chạm một mũi tên để rút. Mũi tên bị chặn sẽ rung lên.");

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 6,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 7,
            _ => 8,
        };

        public static int MaxLengthFor(int size) => size <= 5 ? 3 : size <= 6 ? 4 : 5;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Slide"), Loc.T("Mục tiêu: rút hết các mũi tên khỏi bảng.")),
            (Loc.T("Luật"), Loc.T("Mũi tên trượt theo hướng đầu nó. Chỉ rút được khi đường phía trước đầu tới mép bảng không còn mũi tên nào chắn.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm vào bất kỳ chỗ nào trên mũi tên để rút. Mũi tên bị chặn sẽ rung lên.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, đường tô đậm là phía trước của mũi tên đã thoáng.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("chạm vào mũi tên thoáng đường");
        public bool OwnTileFx => true;

        /// <summary>Game gốc chỉ có 1 đề Arrows mỗi ngày.</summary>
        public int DailyPuzzles => 1;

        /// <summary>Số màn mỗi bậc theo Journey của trò Arrows trong game gốc: 548 / 547 / 1095 / 1097.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 5×5, mũi tên ngắn"), 5, 1, 5, 548),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 6×6"), 6, 1, 5, 547),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 7×7, mũi tên dài và gấp khúc"), 7, 1, 5, 1095),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 8×8, mũi tên dài và gấp khúc"), 8, 1, 5, 1097),
        };

        public SlideLevel LevelFor(LevelRequest request)
        {
            var size = request.Mode switch
            {
                PlayMode.Daily => SizeFor(request.Date),
                PlayMode.Tutorial => 4,
                _ => TrainingTiers[request.Tier].Size,
            };
            var seed = request.Mode switch
            {
                PlayMode.Daily => request.Date.Value * 89 + 41,
                PlayMode.Tutorial => 2026,
                _ => PuzzleGrader.SeedFor(Id, request),
            };
            return SlideGenerator.Generate(size, seed, MaxLengthFor(size));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<SlideBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<SlideViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class SlideViewFactory : IBoardViewFactory
    {
        private readonly SlideBoardModel _model;

        public SlideViewFactory(SlideBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("SlideBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<SlideBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Slide kiểu "rút mũi tên": mỗi mũi tên là một con rắn thân dày màu tươi, viền mực đậm, khớp bo tròn,
    /// đầu tam giác to. Chạm mũi tên thoáng thì nó lấy đà lùi nhẹ rồi trườn dọc đúng đường thân của nó
    /// (như con rắn chui ra) và vọt khỏi mép bảng, bắn hạt màu ở chỗ thoát. Mũi tên bị chặn thì nháy đỏ,
    /// nhô lên một chút về phía vật cản rồi bật lại. Ô lưới nhận chạm và chuyển cho mũi tên chiếm ô đó.
    /// </summary>
    public sealed class SlideBoardView : MonoBehaviour
    {
        /// <summary>Bề dày thân, viền mực và cỡ đầu, tính theo cạnh một ô.</summary>
        private const float Thickness = 0.46f;
        private const float Ink = 0.08f;
        private const float HeadBack = 0.16f; // đáy đầu tam giác nằm lùi khỏi tâm ô đầu

        private static Sprite _head, _headInk, _disc;

        private sealed class Arrow
        {
            public RectTransform Root;
            public CanvasGroup Group;
            public Vector2[] Path;   // tâm các ô từ đuôi tới đầu, kéo dài thêm một đoạn thẳng theo hướng đầu
            public float Length;     // chiều dài thân (đuôi → tâm ô đầu)
            public Vector2 Forward;
            public Image[] InkSegments, Segments, InkJoints, Joints;
            public RectTransform InkHead, Head;
            public Image HeadImage;
            public float Offset;     // quãng đã trườn dọc đường
            public float Flash;      // 0..1: nháy đỏ khi bị chặn
        }

        private UiFactory _ui;
        private SlideBoardModel _model;
        private Arrow[] _arrows;
        private Image[] _cells;
        private IDisposable _themeSubscription;
        private readonly HashSet<int> _busy = new();

        public void Build(UiFactory ui, SlideBoardModel model)
        {
            _ui = ui;
            _model = model;
            var level = model.Level;
            var n = level.Size;
            _head ??= Raster.Shape(96, (x, y) => HeadCoverage(x, y, 0f));
            _headInk ??= Raster.Shape(96, (x, y) => HeadCoverage(x, y, Ink));
            // Khớp tròn phủ kín khung (hình tròn chung của theme chừa lề nên khớp sẽ nhỏ hơn thân, lộ bậc).
            _disc ??= Raster.Shape(96, (x, y) => Raster.Radius(x, y) <= 0.5f ? 1f : 0f);

            // Mũi tên trườn ra bị cắt ở mép bảng, không vẽ đè lên các nút xung quanh.
            gameObject.AddComponent<RectMask2D>().padding = new Vector4(-6, -6, -6, -6);
            var board = _ui.Panel("Board", transform, ColorRole.Surface);
            UiFactory.Stretch(board.rectTransform, -6, -6, -6, -6);
            board.raycastTarget = false;

            _cells = new Image[n * n];
            for (var i = 0; i < _cells.Length; i++)
            {
                int r = i / n, c = i % n;
                var rt = UiFactory.Rect($"Cell_{r}_{c}", transform);
                rt.anchorMin = new Vector2((float)c / n, 1f - (r + 1f) / n);
                rt.anchorMax = new Vector2((c + 1f) / n, 1f - (float)r / n);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var image = rt.gameObject.AddComponent<Image>();
                image.color = Color.clear;
                var tap = rt.gameObject.AddComponent<SlideCellView>();
                tap.Cell = i;
                tap.Board = this;
                _cells[i] = image;

                var dot = UiFactory.Rect("Dot", rt);
                dot.anchorMin = new Vector2(0.44f, 0.44f);
                dot.anchorMax = new Vector2(0.56f, 0.56f);
                dot.offsetMin = dot.offsetMax = Vector2.zero;
                var dotImage = dot.gameObject.AddComponent<Image>();
                dotImage.sprite = _ui.Circle;
                dotImage.raycastTarget = false;
                _ui.Themed(dotImage, ColorRole.Border);
            }

            _arrows = new Arrow[level.Count];
            for (var k = 0; k < level.Count; k++) _arrows[k] = BuildArrow(k);
            // Chỉ số trên bàn là số thứ tự mũi tên, không phải số ô: gắn mốc ở ô đầu mỗi mũi tên để bàn tay hướng dẫn
            // và hiệu ứng chạm tìm được đúng chỗ (TutorialHand.IndexCells tìm trường "Index").
            for (var k = 0; k < level.Count; k++)
                _cells[level.Head(k)].gameObject.AddComponent<SlideArrowAnchor>().Index = k;

            _model.TileChanged += HandleChanged;
            _model.Changed += RenderAll;
            _model.Solved += RenderAll;
            _model.Bumped += HandleBumped;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        /// <summary>
        /// Đầu tam giác béo bo tròn góc trong một ô vuông (x là hướng đầu): tam giác lõi nới ra đều một bán kính
        /// nên ba góc tròn trịa; grow &gt; 0 cho bản viền mực to hơn.
        /// </summary>
        private static float HeadCoverage(float x, float y, float grow)
        {
            var p = new Vector2(x - 0.5f, y - 0.5f);
            Vector2 a = new(-0.19f, 0.25f), b = new(0.24f, 0f), c = new(-0.19f, -0.25f);
            var inside = EdgeDistance(p, a, b) >= 0f && EdgeDistance(p, b, c) >= 0f && EdgeDistance(p, c, a) >= 0f;
            var d = inside ? 0f : Mathf.Min(SegmentDistance(p, a, b), Mathf.Min(SegmentDistance(p, b, c), SegmentDistance(p, c, a)));
            return d <= 0.11f + grow ? 1f : 0f;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var ab = b - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        /// <summary>Khoảng cách có dấu tới một cạnh của tam giác đi theo chiều kim đồng hồ (dương = phía trong).</summary>
        private static float EdgeDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            var e = b - a;
            var inward = new Vector2(e.y, -e.x).normalized;
            return Vector2.Dot(p - a, inward);
        }

        private Vector2 Center(int cell)
        {
            var n = _model.Level.Size;
            return new Vector2((cell % n + 0.5f) / n, 1f - (cell / n + 0.5f) / n);
        }

        private static Vector2 DirectionOf(int direction) =>
            direction switch { 0 => Vector2.up, 1 => Vector2.right, 2 => Vector2.down, _ => Vector2.left };

        private Arrow BuildArrow(int k)
        {
            var level = _model.Level;
            var root = UiFactory.Stretch(UiFactory.Rect($"Arrow_{k}", transform));
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var forward = DirectionOf(level.Direction[k]);
            var path = level.CellsOf(k).Select(Center).ToList();
            var length = 0f;
            for (var i = 1; i < path.Count; i++) length += Vector2.Distance(path[i - 1], path[i]);
            path.Add(path[^1] + forward * 3f); // đường thoát: thẳng theo hướng đầu, ra xa ngoài bảng

            // Lớp mực vẽ trước (bên dưới), lớp màu vẽ sau: viền đậm liền mạch, không có vạch ở chỗ nối.
            var inkLayer = UiFactory.Stretch(UiFactory.Rect("Ink", root));
            var fillLayer = UiFactory.Stretch(UiFactory.Rect("Fill", root));
            var arrow = new Arrow
            {
                Root = root, Group = group, Path = path.ToArray(), Length = length, Forward = forward,
                InkSegments = Parts(inkLayer, path.Count, null), InkJoints = Parts(inkLayer, path.Count + 1, _disc),
                Segments = Parts(fillLayer, path.Count, null), Joints = Parts(fillLayer, path.Count + 1, _disc),
            };
            arrow.InkHead = HeadRect(inkLayer, _headInk, level.Direction[k], out _);
            arrow.Head = HeadRect(fillLayer, _head, level.Direction[k], out arrow.HeadImage);
            Layout(arrow);
            return arrow;
        }

        private static Image[] Parts(RectTransform parent, int count, Sprite sprite)
        {
            var parts = new Image[count];
            for (var i = 0; i < count; i++)
            {
                var rt = UiFactory.Rect("Part", parent);
                var image = rt.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.raycastTarget = false;
                parts[i] = image;
            }
            return parts;
        }

        private static RectTransform HeadRect(RectTransform parent, Sprite sprite, int direction, out Image image)
        {
            var rt = UiFactory.Rect("Head", parent);
            rt.localEulerAngles = new Vector3(0, 0, direction switch { 0 => 90f, 1 => 0f, 2 => -90f, _ => 180f });
            image = rt.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return rt;
        }

        /// <summary>Điểm trên đường của mũi tên cách đuôi một quãng s (đường gồm các đoạn ngang/dọc).</summary>
        private static Vector2 PointAt(Vector2[] path, float s, out int segment)
        {
            for (segment = 0; segment < path.Length - 1; segment++)
            {
                var len = Vector2.Distance(path[segment], path[segment + 1]);
                if (s <= len || segment == path.Length - 2)
                    return path[segment] + (path[segment + 1] - path[segment]).normalized * s;
                s -= len;
            }
            return path[^1];
        }

        /// <summary>Đặt lại mọi khúc thân, khớp tròn và đầu theo quãng đã trườn hiện tại.</summary>
        private void Layout(Arrow a)
        {
            var n = _model.Level.Size;
            var cell = 1f / n;
            var tail = PointAt(a.Path, Mathf.Max(0f, a.Offset), out var first);
            var head = PointAt(a.Path, a.Length + a.Offset, out var last);
            var points = new List<Vector2> { tail };
            for (var i = first + 1; i <= last; i++) points.Add(a.Path[i]);
            points.Add(head);
            // Thân dừng ngay sau đáy đầu tam giác (khi khúc cuối đi thẳng theo hướng đầu).
            var shaftEnd = head;
            var lastDir = points[^1] - points[^2];
            if (lastDir.sqrMagnitude > 1e-8f && Vector2.Dot(lastDir.normalized, a.Forward) > 0.9f)
                shaftEnd = head - a.Forward * Mathf.Min(HeadBack * cell, lastDir.magnitude);
            points[^1] = shaftEnd;

            var half = Thickness * cell / 2f;
            var inkHalf = half + Ink * cell;
            for (var i = 0; i < a.Segments.Length; i++)
            {
                var on = i < points.Count - 1;
                a.Segments[i].gameObject.SetActive(on);
                a.InkSegments[i].gameObject.SetActive(on);
                if (!on) continue;
                // Khúc thân chỉ phồng theo bề ngang; hai đầu khúc do khớp tròn lo nên đuôi và chỗ gấp tròn trịa.
                var across = Mathf.Abs(points[i + 1].x - points[i].x) > Mathf.Abs(points[i + 1].y - points[i].y) ? Vector2.up : Vector2.right;
                Place(a.Segments[i].rectTransform, Vector2.Min(points[i], points[i + 1]) - across * half,
                    Vector2.Max(points[i], points[i + 1]) + across * half);
                Place(a.InkSegments[i].rectTransform, Vector2.Min(points[i], points[i + 1]) - across * inkHalf,
                    Vector2.Max(points[i], points[i + 1]) + across * inkHalf);
            }
            // Khớp tròn ở đuôi và ở mọi chỗ gấp: thân bo tròn như ống mềm.
            for (var i = 0; i < a.Joints.Length; i++)
            {
                var on = i < points.Count - 1;
                a.Joints[i].gameObject.SetActive(on);
                a.InkJoints[i].gameObject.SetActive(on);
                if (!on) continue;
                Place(a.Joints[i].rectTransform, points[i] - Vector2.one * half, points[i] + Vector2.one * half);
                Place(a.InkJoints[i].rectTransform, points[i] - Vector2.one * inkHalf, points[i] + Vector2.one * inkHalf);
            }
            Place(a.Head, head - Vector2.one * cell / 2f, head + Vector2.one * cell / 2f);
            Place(a.InkHead, head - Vector2.one * cell / 2f, head + Vector2.one * cell / 2f);
        }

        private static void Place(RectTransform rt, Vector2 min, Vector2 max)
        {
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>Màu tươi đậm của mũi tên k (từ màu vùng của theme, tăng độ đậm để nổi trên nền).</summary>
        private Color Vivid(int k)
        {
            Color.RGBToHSV(_ui.Theme.Region(k), out var h, out var s, out _);
            return Color.HSVToRGB(h, Mathf.Clamp(s * 1.7f + 0.15f, 0.5f, 0.85f), _ui.Theme.IsDark.Value ? 0.92f : 0.86f);
        }

        private void Paint(int k)
        {
            var a = _arrows[k];
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            var color = tactic != null && tactic.IsTarget(k) ? theme.Get(ColorRole.Accent) : Vivid(k);
            color = Color.Lerp(color, theme.Get(ColorRole.Error), a.Flash);
            var ink = theme.Ink;
            foreach (var part in a.Segments) part.color = color;
            foreach (var part in a.Joints) part.color = color;
            a.HeadImage.color = color;
            foreach (var part in a.InkSegments) part.color = ink;
            foreach (var part in a.InkJoints) part.color = ink;
            a.InkHead.GetComponent<Image>().color = ink;
        }

        private void RenderAll()
        {
            if (_arrows == null) return;
            for (var k = 0; k < _arrows.Length; k++)
            {
                var a = _arrows[k];
                Paint(k);
                var removed = _model.IsRemoved(k);
                // Khôi phục ván dở: mũi tên đã rút thì ẩn luôn (không chạy hiệu ứng).
                if (removed && a.Root.gameObject.activeSelf && !_busy.Contains(k)) a.Root.gameObject.SetActive(false);
                if (!removed && !a.Root.gameObject.activeSelf)
                {
                    // Hoàn tác: mũi tên trườn ngược về chỗ cũ.
                    a.Root.gameObject.SetActive(true);
                    a.Group.alpha = 1f;
                    _busy.Add(k);
                    StartCoroutine(SlideBack(k));
                }
            }
            var ray = _model.PreviewedTactic?.Focus;
            for (var i = 0; i < _cells.Length; i++)
                _cells[i].color = ray != null && ray.Contains(i) ? WithAlpha(_ui.Theme.Get(ColorRole.Accent), 0.35f) : Color.clear;
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        private void HandleChanged(int k)
        {
            if (_model.IsRemoved(k) && _arrows[k].Root.gameObject.activeSelf && _busy.Add(k)) StartCoroutine(SlideOut(k));
            else RenderAll();
        }

        /// <summary>Quãng phải trườn để cả mũi tên ra khỏi bảng.</summary>
        private float ExitDistance(Arrow a)
        {
            var head = a.Path[a.Path.Length - 2];
            var toEdge = a.Forward.x > 0 ? 1f - head.x : a.Forward.x < 0 ? head.x : a.Forward.y > 0 ? 1f - head.y : head.y;
            return a.Length + toEdge + 1.2f / _model.Level.Size;
        }

        private IEnumerator SlideOut(int k)
        {
            var a = _arrows[k];
            var cell = 1f / _model.Level.Size;
            // Lấy đà: lùi nhẹ về phía đuôi.
            yield return Tween.Run(0.08f, x => { a.Offset = -0.12f * cell * x; Layout(a); });
            var distance = ExitDistance(a);
            var burst = false;
            var head = a.Path[a.Path.Length - 2];
            var edge = head + a.Forward * (a.Forward.x != 0 ? (a.Forward.x > 0 ? 1f - head.x : head.x) : (a.Forward.y > 0 ? 1f - head.y : head.y));
            yield return Tween.Run(0.22f + distance * 0.32f, x =>
            {
                a.Offset = Mathf.Lerp(-0.12f * cell, distance, x);
                Layout(a);
                if (!burst && a.Offset > Vector2.Distance(head, edge) - 0.3f * cell)
                {
                    // Đầu mũi tên vừa chạm mép bảng: bắn hạt màu ở chỗ thoát.
                    burst = true;
                    var fx = FxLayer.Current;
                    if (fx != null)
                        fx.Burst(fx.LocalOf((RectTransform)transform, edge), _ui.Circle,
                            new[] { Vivid(k), _ui.Theme.Get(ColorRole.Accent), Color.white }, 10, 520f, 22f, 0.5f, -900f);
                }
            }, x => x * x * (1.6f - 0.6f * x)); // tăng tốc dần như bị hút ra
            _busy.Remove(k);
            if (_model.IsRemoved(k)) a.Root.gameObject.SetActive(false);
            a.Offset = 0f;
            Layout(a);
        }

        private IEnumerator SlideBack(int k)
        {
            var a = _arrows[k];
            var from = Mathf.Min(ExitDistance(a), 1.2f);
            yield return Tween.Run(0.3f, x => { a.Offset = Mathf.Lerp(from, 0f, x); Layout(a); }, Tween.EaseOutBack);
            a.Offset = 0f;
            Layout(a);
            _busy.Remove(k);
        }

        private void HandleBumped(int k)
        {
            if (!_model.StrictMistakes) FeedbackService.Current?.Play(FeedbackEvent.Nope); // Ba mạng đã có tiếng sai riêng
            if (_busy.Add(k)) StartCoroutine(Bump(k));
        }

        /// <summary>Bị chặn: nháy đỏ, nhô về phía trước một chút (đụng vật cản) rồi bật lại, rung nhẹ.</summary>
        private IEnumerator Bump(int k)
        {
            var a = _arrows[k];
            var cell = 1f / _model.Level.Size;
            yield return Tween.Run(0.42f, x =>
            {
                a.Flash = Mathf.Sin(Mathf.Min(1f, x * 1.4f) * Mathf.PI);
                a.Offset = (x < 0.35f ? Mathf.Sin(x / 0.35f * Mathf.PI) * 0.22f : Mathf.Sin((x - 0.35f) / 0.65f * Mathf.PI * 3f) * 0.05f * (1f - x)) * cell;
                Layout(a);
                Paint(k);
            }, x => x);
            a.Flash = 0f;
            a.Offset = 0f;
            Layout(a);
            Paint(k);
            _busy.Remove(k);
        }

        internal void Click(int cell)
        {
            var arrow = _model.OwnerAt(cell);
            if (arrow >= 0) _model.Tap(arrow);
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.TileChanged -= HandleChanged;
            _model.Changed -= RenderAll;
            _model.Solved -= RenderAll;
            _model.Bumped -= HandleBumped;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    /// <summary>Mốc đánh dấu ô đầu của mũi tên số <see cref="Index"/>.</summary>
    public sealed class SlideArrowAnchor : MonoBehaviour
    {
        public int Index;
    }

    public sealed class SlideCellView : MonoBehaviour, IPointerClickHandler
    {
        internal int Cell;
        internal SlideBoardView Board;

        public void OnPointerClick(PointerEventData eventData) => Board.Click(Cell);
    }
}
