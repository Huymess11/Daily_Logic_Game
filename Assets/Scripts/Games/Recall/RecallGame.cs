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

namespace DailyLogic.Games.Recall
{
    /// <summary>
    /// Đề Recall (thể loại trí nhớ, tương ứng trò Mind của game gốc): các thẻ hình được lật cho xem vài giây rồi úp lại;
    /// người chơi chạm đúng các thẻ theo dãy hình cần tìm ở dưới.
    /// </summary>
    [Serializable]
    public sealed class RecallLevel
    {
        public int Seed;
        public int Columns;
        public int Rows;

        /// <summary>Hình trên từng thẻ (0..Kinds-1).</summary>
        public int[] Symbols;

        /// <summary>Dãy hình cần tìm theo thứ tự (có thể lặp lại).</summary>
        public int[] Goal;

        /// <summary>Số giây được xem trước khi thẻ úp lại.</summary>
        public float Preview;

        public int Count => Symbols.Length;
    }

    public static class RecallGenerator
    {
        public static RecallLevel Generate(int seed, int columns, int rows, int kinds, int goal, float preview)
        {
            var rng = new SeededRandom(seed);
            var count = columns * rows;
            // Mỗi loại hình ít nhất một thẻ, phần còn lại rải ngẫu nhiên.
            var symbols = Enumerable.Range(0, count).Select(i => i < kinds ? i : rng.Next(kinds)).ToArray();
            var order = rng.Shuffled(count);
            symbols = order.Select(i => symbols[i]).ToArray();

            // Dãy cần tìm: lấy hình của các thẻ khác nhau, nên luôn đủ thẻ để chạm (hình có thể lặp lại).
            var picks = rng.Shuffled(count).Take(goal).Select(i => symbols[i]).ToArray();
            return new RecallLevel { Seed = seed, Columns = columns, Rows = rows, Symbols = symbols, Goal = picks, Preview = preview };
        }
    }

    public enum RecallCard
    {
        Hidden = 0,
    }

    /// <summary>Bàn Recall: giá trị thẻ = 0 (úp) hoặc k (là thẻ thứ k đã tìm đúng trong dãy).</summary>
    public sealed class RecallBoardModel : PuzzleBoard<RecallCard>
    {
        public RecallLevel Level { get; }

        /// <summary>Chạm sai thẻ (view lật thoáng thẻ đó rồi úp lại).</summary>
        public event Action<int> Missed;

        public RecallBoardModel(RecallLevel level) : base(level.Count) => Level = level;

        public int StepOf(int card) => (int)Cells[card];
        public int Found => Cells.Max(c => (int)c);
        public int NextSymbol => Found < Level.Goal.Length ? Level.Goal[Found] : -1;

        public void Tap(int card)
        {
            if (IsSolved || Frozen || StepOf(card) != 0) return;
            if (Level.Symbols[card] != NextSymbol)
            {
                Missed?.Invoke(card);
                if (!StrictMistakes) return;
            }
            BeginAction();
            Set(card, (RecallCard)(Found + 1));
            EndAction();
        }

        /// <summary>Thẻ được chạm ở bước k mà không phải hình thứ k của dãy: phạm luật.</summary>
        protected override bool[] FindConflicts() =>
            Enumerable.Range(0, Cells.Length).Select(i => StepOf(i) > 0 && Level.Symbols[i] != Level.Goal[StepOf(i) - 1]).ToArray();

        protected override bool CheckSolved() => Found == Level.Goal.Length && !FindConflicts().Any(c => c);

        protected override bool IsWrong(int index) => StepOf(index) > 0 && Level.Symbols[index] != Level.Goal[StepOf(index) - 1];

        protected override bool TryGetHintMove(out int index, out RecallCard value)
        {
            value = (RecallCard)(Found + 1);
            for (index = 0; index < Cells.Length; index++)
                if (StepOf(index) == 0 && Level.Symbols[index] == NextSymbol) return true;
            index = -1;
            return false;
        }

        /// <summary>Gợi ý: chỉ ra một thẻ có hình cần tìm tiếp theo. Dãy càng dài, bảng càng nhiều thẻ thì càng khó nhớ.</summary>
        protected override TacticHint FindGameTactic()
        {
            if (!TryGetHintMove(out var card, out var value)) return null;
            var difficulty = Math.Min(5, Math.Max(1, Level.Goal.Length - 2));
            return new TacticHint(Loc.T("Nhớ lại"),
                Loc.F("Hình cần tìm tiếp theo là hình thứ {0} của dãy; thẻ tô đậm úp hình đó.", Found + 1),
                new[] { card }, new[] { (card, (int)value) }, difficulty);
        }

        protected override string DescribeState(RecallCard state) =>
            state == RecallCard.Hidden ? Loc.T("đang úp") : Loc.F("đã tìm ở bước {0}", (int)state);
    }

    public sealed class RecallGame : IPuzzleGame
    {
        public const string GameId = "recall";

        public string Id => GameId;
        public string DisplayName => "Recall";

        public string Summary => Loc.T("Ghi nhớ các hình trước khi thẻ úp lại, rồi chạm đúng các thẻ theo dãy hình cần tìm.");

        public string Rules =>
            Loc.T("1. Lúc bắt đầu, mọi thẻ lật lên vài giây để bạn ghi nhớ, rồi úp lại.\n") +
            Loc.T("2. Dãy hình cần tìm hiện ở dưới bảng. Chạm thẻ có hình đúng theo thứ tự của dãy.\n") +
            Loc.T("3. Chạm sai thì thẻ chỉ lật thoáng rồi úp lại. Tìm đủ dãy là thắng.\n\n") +
            Loc.T("Mẹo: nhớ theo hàng, gắn mỗi hình với vị trí của nó (\"sao ở góc trên trái\").");

        public string ControlsHint => Loc.T("Ghi nhớ các hình, rồi chạm thẻ theo dãy hình ở dưới.");

        public int SizeFor(DateId date) => 4;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Recall"), Loc.T("Mục tiêu: nhớ vị trí các hình, rồi tìm lại chúng theo thứ tự.")),
            (Loc.T("Ghi nhớ"), Loc.T("Lúc bắt đầu, mọi thẻ lật lên vài giây rồi úp lại. Hãy nhớ hình nào nằm ở đâu.")),
            (Loc.T("Tìm theo dãy"), Loc.T("Dãy hình cần tìm hiện ở dưới bảng. Chạm thẻ có hình đúng thứ tự; hình đã tìm được đánh dấu.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, thẻ tô đậm là thẻ có hình cần tìm tiếp theo.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("chạm thẻ tô đậm");
        public bool OwnTileFx => true;

        /// <summary>Số màn mỗi bậc theo Journey của trò Mind trong game gốc: 200 × 4.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("9 thẻ, 3 loại hình, tìm 3 hình"), 3, 1, 5, 200),
            new TrainingTier(Loc.T("Vừa"), Loc.T("12 thẻ, 4 loại hình, tìm 4 hình"), 4, 1, 5, 200),
            new TrainingTier(Loc.T("Khó"), Loc.T("16 thẻ, 5 loại hình, tìm 5 hình"), 4, 1, 5, 200),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("20 thẻ, 6 loại hình, tìm 6 hình"), 5, 1, 5, 200),
        };

        private static readonly (int columns, int rows, int kinds, int goal, float preview)[] TierShape =
        {
            (3, 3, 3, 3, 4f), (3, 4, 4, 4, 5f), (4, 4, 5, 5, 6f), (4, 5, 6, 6, 7f),
        };

        public RecallLevel LevelFor(LevelRequest request)
        {
            (int columns, int rows, int kinds, int goal, float preview) shape = request.Mode switch
            {
                PlayMode.Daily => TierShape[1],
                PlayMode.Tutorial => (3, 2, 3, 2, 6f),
                _ => TierShape[request.Tier],
            };
            var seed = request.Mode switch
            {
                PlayMode.Daily => request.Date.Value * 101 + 47,
                PlayMode.Tutorial => 2026,
                _ => PuzzleGrader.SeedFor(Id, request),
            };
            return RecallGenerator.Generate(seed, shape.columns, shape.rows, shape.kinds, shape.goal, shape.preview);
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<RecallBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<RecallViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class RecallViewFactory : IBoardViewFactory
    {
        private readonly RecallBoardModel _model;

        public RecallViewFactory(RecallBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("RecallBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<RecallBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Recall: lưới thẻ; lúc đầu lật hết cho xem rồi úp lại (đồng hồ đếm ngược trên dòng dưới).
    /// Dòng dưới cùng là dãy hình cần tìm, hình đã tìm được làm mờ.
    /// </summary>
    public sealed class RecallBoardView : MonoBehaviour, IPointerClickHandler
    {
        private static readonly ColorRole[] Inks = { ColorRole.SymbolA, ColorRole.SymbolB };

        private UiFactory _ui;
        private RecallBoardModel _model;
        private Image[] _cards;
        private Image[] _faces;
        private Image[] _goal;
        private Image[] _goalMarks;
        private Text _status;
        private bool _previewing = true;
        private bool _endPreview;
        private int _lastFound;
        private readonly HashSet<int> _peeking = new();
        private readonly HashSet<int> _closing = new(); // thẻ đang lật úp sau lúc cho xem: vẫn hiện hình tới nửa vòng lật
        private IDisposable _themeSubscription;

        public void Build(UiFactory ui, RecallBoardModel model)
        {
            _ui = ui;
            _model = model;
            var level = model.Level;

            // Nền trong suốt nhận chạm vào khe giữa các thẻ: lúc cho xem, chạm bất kỳ đâu trên bảng để bắt đầu ngay.
            var catcher = gameObject.AddComponent<Image>();
            catcher.color = Color.clear;
            _lastFound = model.Found;

            _cards = new Image[level.Count];
            _faces = new Image[level.Count];
            for (var i = 0; i < level.Count; i++)
            {
                int r = i / level.Columns, c = i % level.Columns;
                var rt = UiFactory.Rect($"Card_{i}", transform);
                rt.anchorMin = new Vector2((float)c / level.Columns, 0.22f + 0.78f * (1f - (r + 1f) / level.Rows));
                rt.anchorMax = new Vector2((c + 1f) / level.Columns, 0.22f + 0.78f * (1f - (float)r / level.Rows));
                rt.offsetMin = new Vector2(8, 8);
                rt.offsetMax = new Vector2(-8, -8);
                var card = rt.gameObject.AddComponent<Image>();
                _ui.ApplyCellTile(card, _ui.Rounded, Image.Type.Sliced); // thẻ dùng viên gạch nền chung
                rt.gameObject.AddComponent<RecallCardView>().Init(this, i);
                _cards[i] = card;
                InkOutline.Add(_ui.Theme, card, 4f);
                _faces[i] = Symbol(rt, level.Symbols[i], 0.22f);
            }

            var goalRow = UiFactory.Rect("Goal", transform);
            goalRow.anchorMin = new Vector2(0, 0.09f);
            goalRow.anchorMax = new Vector2(1, 0.2f);
            goalRow.offsetMin = goalRow.offsetMax = Vector2.zero;
            _goal = new Image[level.Goal.Length];
            _goalMarks = new Image[level.Goal.Length];
            for (var k = 0; k < level.Goal.Length; k++)
            {
                var slot = UiFactory.Rect("Slot", goalRow);
                var x0 = 0.5f + (k - level.Goal.Length / 2f) * 0.12f;
                slot.anchorMin = new Vector2(x0, 0);
                slot.anchorMax = new Vector2(x0 + 0.11f, 1);
                slot.offsetMin = slot.offsetMax = Vector2.zero;
                // Khung tô sáng sau hình: chỉ hiện ở ô "cần tìm tiếp theo", nhịp nhẹ để mắt dễ thấy.
                var mark = UiFactory.Stretch(UiFactory.Rect("NextMark", slot), -4, -4, -4, -4).gameObject.AddComponent<Image>();
                mark.sprite = _ui.Rounded;
                mark.type = Image.Type.Sliced;
                mark.raycastTarget = false;
                mark.enabled = false;
                _goalMarks[k] = mark;
                _goal[k] = Symbol(slot, level.Goal[k], 0.05f);
            }

            _status = _ui.Label("Status", transform, "", 36, ColorRole.TextSecondary, bold: true);
            var srt = _status.rectTransform;
            srt.anchorMin = new Vector2(0, 0);
            srt.anchorMax = new Vector2(1, 0.08f);
            srt.offsetMin = srt.offsetMax = Vector2.zero;

            _model.TileChanged += HandleTile;
            _model.Changed += RenderAll;
            _model.Missed += HandleMissed;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
            StartCoroutine(Preview(level.Preview));
        }

        private Image Symbol(RectTransform parent, int kind, float inset)
        {
            var rt = UiFactory.Rect("Face", parent);
            rt.anchorMin = new Vector2(inset, inset);
            rt.anchorMax = new Vector2(1 - inset, 1 - inset);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = (_ui.GameArt && FruitIcons.Available) ? FruitIcons.For(kind) : (kind % 3) switch { 0 => _ui.Circle, 1 => _ui.Star, _ => _ui.Ring };
            image.preserveAspect = true;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Cho xem tới hết giờ, hoặc tới khi người chơi chạm bảng (đã nhớ xong), hoặc khi bàn đã có thẻ được tìm
        /// không qua chạm (gợi ý áp dụng nước đi / tự giải): lúc đó cho xem tiếp cũng vô nghĩa.
        /// </summary>
        private IEnumerator Preview(float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            RenderAll();
            while (!_endPreview && Time.realtimeSinceStartup < end && _model.Found == 0 && !_model.IsSolved)
            {
                _status.text = Loc.F("Ghi nhớ các hình: còn {0} giây (chạm bảng để bắt đầu)", Mathf.CeilToInt(end - Time.realtimeSinceStartup));
                yield return null;
            }
            _previewing = false;
            // Úp thẻ thành làn sóng chéo từ góc trên trái, mỗi thẻ lật nửa vòng; một tiếng "tách" cho cả lượt.
            if (!_model.IsSolved)
            {
                FeedbackService.Current?.Play(FeedbackEvent.Tap);
                var cols = _model.Level.Columns;
                for (var i = 0; i < _cards.Length; i++)
                {
                    if (_model.StepOf(i) > 0) continue;
                    _closing.Add(i);
                    StartCoroutine(FlipDown(i, (i / cols + i % cols) * 0.04f));
                }
            }
            RenderAll();
        }

        /// <summary>Lật úp một thẻ: co ngang về 0 (đổi sang mặt sau ở giữa chừng) rồi bung ra lại.</summary>
        private IEnumerator FlipDown(int card, float delay)
        {
            if (delay > 0f) yield return new WaitForSecondsRealtime(delay);
            var rt = _cards[card].transform;
            if (!_closing.Contains(card)) yield break;
            var turned = false; // đã tự úp (qua nửa vòng)
            var taken = false;  // thẻ được chạm tìm giữa chừng: hoạt ảnh lật mở lo phần còn lại
            yield return Tween.Run(0.2f, x =>
            {
                if (taken) return;
                if (!turned && !_closing.Contains(card)) { taken = true; return; }
                if (x >= 0.5f && !turned)
                {
                    turned = true;
                    _closing.Remove(card);
                    RenderAll();
                }
                rt.localScale = new Vector3(Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(x * Mathf.PI))), 1f, 1f);
            }, x => x);
            if (!taken && _model.StepOf(card) == 0) rt.localScale = Vector3.one;
        }

        /// <summary>Khung "cần tìm tiếp theo" trong dãy nhịp sáng/tối nhẹ.</summary>
        private void Update()
        {
            if (_goalMarks == null) return;
            var next = _model.IsSolved ? -1 : _model.Found;
            var pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            for (var k = 0; k < _goalMarks.Length; k++)
            {
                var on = k == next;
                _goalMarks[k].enabled = on;
                if (!on) continue;
                var c = _ui.Theme.Get(ColorRole.Accent);
                c.a = 0.25f + 0.3f * pulse;
                _goalMarks[k].color = c;
                var s = 1f + 0.05f * pulse;
                _goalMarks[k].rectTransform.localScale = new Vector3(s, s, 1f);
            }
        }

        /// <summary>Trái cây vẽ tay giữ màu ảnh; hình phẳng thì tô theo nhóm.</summary>
        private Color Ink(int kind) => (_ui.GameArt && FruitIcons.Available) ? Color.white : _ui.Theme.Get(Inks[kind / 3 % 2]);

        private void RenderAll()
        {
            if (_cards == null) return;
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            for (var i = 0; i < _cards.Length; i++)
            {
                var found = _model.StepOf(i) > 0;
                var open = _previewing || _closing.Contains(i) || found || _peeking.Contains(i) || _model.IsSolved;
                // Thẻ úp: mặt sau pha màu nhấn để nổi rõ trên nền bàn; thẻ ngửa trắng.
                var color = open ? theme.Get(ColorRole.Surface) : Color.Lerp(theme.Get(ColorRole.Surface), theme.Get(ColorRole.Accent), 0.3f);
                if (tactic != null && tactic.IsTarget(i)) color = theme.Get(ColorRole.Accent);
                _cards[i].color = color;
                _faces[i].enabled = open;
                var ink = Ink(_model.Level.Symbols[i]);
                if (found) ink.a = 0.45f;
                _faces[i].color = ink;
            }
            for (var k = 0; k < _goal.Length; k++)
            {
                var ink = Ink(_model.Level.Goal[k]);
                ink.a = k < _model.Found ? 0.25f : 1f;
                _goal[k].color = ink;
            }
            if (!_previewing) _status.text = Loc.F("Đã tìm {0}/{1}", _model.Found, _model.Level.Goal.Length);
        }

        private void HandleTile(int card)
        {
            if (card >= 0 && card < _cards.Length) _closing.Remove(card);
            RenderAll();
            if (card >= 0 && card < _cards.Length && _model.StepOf(card) > 0 && isActiveAndEnabled) StartCoroutine(Flip(card));
            // Ô vừa điền trong dãy cần tìm bật nảy lên (chỉ khi tiến thêm; hoàn tác thì thôi).
            var found = _model.Found;
            if (found > _lastFound && found <= _goal.Length && isActiveAndEnabled)
                StartCoroutine(Tween.Pop(_goal[found - 1].transform.parent, 1.3f, 0.3f));
            _lastFound = found;
        }

        /// <summary>Thẻ lật: co ngang về 0 rồi bung ra kèm nảy lên, tung hạt màu của hình trên thẻ.</summary>
        private IEnumerator Flip(int card)
        {
            var rt = (RectTransform)_cards[card].transform;
            var origin = rt.anchoredPosition;
            rt.SetAsLastSibling();
            var fx = FxLayer.Current;
            if (fx != null)
                fx.Burst(fx.LocalOf(rt), _ui.Circle, new[] { FxLayer.Vivid(Ink(_model.Level.Symbols[card])), FxLayer.Vivid(_ui.Theme.Get(ColorRole.Accent)), Color.white }, 9, 560f, 22f, 0.5f, -1000f);
            yield return Tween.Run(0.42f, x =>
            {
                var sx = Mathf.Abs(Mathf.Cos(x * Mathf.PI)) * (1f + 0.12f * Mathf.Sin(x * Mathf.PI));
                rt.localScale = new Vector3(Mathf.Max(0.02f, sx), 1f + 0.12f * Mathf.Sin(x * Mathf.PI), 1f);
                rt.anchoredPosition = origin + Vector2.up * (Mathf.Sin(x * Mathf.PI) * 36f);
            }, x => x);
            rt.localScale = Vector3.one;
            rt.anchoredPosition = origin;
        }

        private void HandleMissed(int card)
        {
            // Lật nhầm thẻ: "bụp" nhẹ + thẻ lắc khi hé ra, để thấy rõ là sai (Ba mạng đã có tiếng sai riêng).
            if (!_model.StrictMistakes) FeedbackService.Current?.Play(FeedbackEvent.Nope);
            Wobble.Play(_cards[card].transform, 6f);
            StartCoroutine(Peek(card));
        }

        private IEnumerator Peek(int card)
        {
            _peeking.Add(card);
            RenderAll();
            yield return new WaitForSecondsRealtime(0.6f);
            _peeking.Remove(card);
            RenderAll();
        }

        /// <summary>Chạm khe giữa các thẻ: lúc đang cho xem thì bắt đầu ngay.</summary>
        public void OnPointerClick(PointerEventData eventData) => EndPreviewEarly();

        private void EndPreviewEarly()
        {
            if (_previewing) _endPreview = true;
        }

        internal void Click(int card)
        {
            if (_previewing)
            {
                EndPreviewEarly(); // chạm thẻ lúc đang xem = "đã nhớ xong", không tính là một lượt chạm
                return;
            }
            _model.Tap(card);
            RenderAll();
        }

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.TileChanged -= HandleTile;
            _model.Changed -= RenderAll;
            _model.Missed -= HandleMissed;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class RecallCardView : MonoBehaviour, IPointerClickHandler
    {
        private RecallBoardView _board;
        internal int Index; // tên "Index" để TutorialHand.IndexCells tìm thấy thẻ

        public void Init(RecallBoardView board, int card)
        {
            _board = board;
            Index = card;
        }

        public void OnPointerClick(PointerEventData eventData) => _board.Click(Index);
    }
}
