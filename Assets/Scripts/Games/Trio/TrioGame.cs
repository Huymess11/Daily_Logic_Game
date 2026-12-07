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

namespace DailyLogic.Games.Trio
{
    /// <summary>
    /// Đề Trio (thể loại tìm bộ ba theo thuộc tính, tương ứng trò Sets của game gốc).
    /// Mỗi thẻ có 4 thuộc tính, mỗi thuộc tính 3 giá trị: số lượng, màu, hình, độ đậm.
    /// Bộ ba hợp lệ: với từng thuộc tính, ba thẻ cùng giống nhau hoặc cùng khác nhau. Bàn có đúng <see cref="Sets"/> bộ ba.
    /// </summary>
    [Serializable]
    public sealed class TrioLevel
    {
        public int Seed;
        public int Columns;

        /// <summary>Mã thẻ 0..80: số lượng = c % 3, màu = c / 3 % 3, hình = c / 9 % 3, độ đậm = c / 27.</summary>
        public int[] Cards;

        /// <summary>Các bộ ba có trên bàn, mỗi bộ là 3 vị trí thẻ (đã sắp).</summary>
        public int[] SetA, SetB, SetC;

        public int Sets => SetA.Length;

        public static int Attribute(int card, int attribute) => card / (int)Math.Pow(3, attribute) % 3;

        public static bool IsSet(int a, int b, int c)
        {
            for (var k = 0; k < 4; k++)
                if ((Attribute(a, k) + Attribute(b, k) + Attribute(c, k)) % 3 != 0) return false;
            return true;
        }

        /// <summary>Bộ ba thứ mấy gồm ba vị trí này (-1 nếu không phải bộ ba trên bàn).</summary>
        public int SetIndex(int x, int y, int z)
        {
            var sorted = new[] { x, y, z }.OrderBy(v => v).ToArray();
            for (var s = 0; s < Sets; s++)
                if (SetA[s] == sorted[0] && SetB[s] == sorted[1] && SetC[s] == sorted[2]) return s;
            return -1;
        }
    }

    public static class TrioGenerator
    {
        /// <summary>
        /// Rút ngẫu nhiên <paramref name="count"/> thẻ khác nhau tới khi bàn có đúng <paramref name="sets"/> bộ ba.
        /// <paramref name="fixedFill"/> = chỉ dùng 3 thuộc tính (độ đậm cố định), cho bậc dễ.
        /// </summary>
        public static TrioLevel Generate(int seed, int count, int sets, bool fixedFill)
        {
            var rng = new SeededRandom(seed);
            var deck = Enumerable.Range(0, fixedFill ? 27 : 81).ToArray();
            for (var attempt = 0; attempt < 20000; attempt++)
            {
                var cards = rng.Shuffled(deck.Length).Take(count).Select(i => deck[i]).ToArray();
                var found = new List<(int, int, int)>();
                for (var a = 0; a < count; a++)
                for (var b = a + 1; b < count; b++)
                for (var c = b + 1; c < count; c++)
                    if (TrioLevel.IsSet(cards[a], cards[b], cards[c])) found.Add((a, b, c));
                if (found.Count != sets) continue;
                return new TrioLevel
                {
                    Seed = seed,
                    Columns = count <= 9 ? 3 : count <= 12 ? 3 : 3,
                    Cards = cards,
                    SetA = found.Select(f => f.Item1).ToArray(),
                    SetB = found.Select(f => f.Item2).ToArray(),
                    SetC = found.Select(f => f.Item3).ToArray(),
                };
            }
            throw new InvalidOperationException($"Không sinh được đề Trio với seed {seed}.");
        }
    }

    /// <summary>
    /// Bàn Trio: n ô đầu là thẻ (0 = chưa chọn, 1 = đang chọn), các ô sau là cờ "đã tìm" của từng bộ ba.
    /// Chọn đủ 3 thẻ: đúng bộ ba chưa tìm thì ghi nhận; sai thì bỏ chọn (ở thử thách Ba mạng thì mất một mạng).
    /// </summary>
    public sealed class TrioBoardModel : PuzzleBoard<TrioCell>
    {
        public TrioLevel Level { get; }
        public int CardCount => Level.Cards.Length;

        /// <summary>Ba thẻ chọn không thành bộ ba (view rung các thẻ).</summary>
        public event Action<int[]> Missed;

        public TrioBoardModel(TrioLevel level) : base(level.Cards.Length + level.Sets) => Level = level;

        public bool IsSelected(int card) => Cells[card] == TrioCell.On;
        public bool IsFound(int set) => Cells[CardCount + set] == TrioCell.On;
        public int FoundCount => Enumerable.Range(0, Level.Sets).Count(IsFound);

        /// <summary>Thẻ thuộc một bộ ba đã tìm (view đánh dấu).</summary>
        public bool InFoundSet(int card) => Enumerable.Range(0, Level.Sets)
            .Any(s => IsFound(s) && (Level.SetA[s] == card || Level.SetB[s] == card || Level.SetC[s] == card));

        public void Tap(int card)
        {
            if (IsSolved || Frozen) return;
            var selected = Enumerable.Range(0, CardCount).Where(IsSelected).ToList();
            if (IsSelected(card))
            {
                BeginAction();
                Set(card, TrioCell.Off);
                EndAction();
                return;
            }
            if (selected.Count < 2)
            {
                BeginAction();
                Set(card, TrioCell.On);
                EndAction();
                return;
            }

            selected.Add(card);
            var set = Level.SetIndex(selected[0], selected[1], selected[2]);
            if (set >= 0 && !IsFound(set))
            {
                BeginAction();
                foreach (var c in selected) Set(c, TrioCell.Off);
                Set(CardCount + set, TrioCell.On);
                EndAction();
                return;
            }

            Missed?.Invoke(selected.ToArray());
            if (StrictMistakes)
            {
                // Để PuzzleBoard hủy và tính một lần sai: chọn cả ba thẻ là trạng thái phạm luật.
                BeginAction();
                Set(card, TrioCell.On);
                EndAction();
            }
            BeginAction();
            foreach (var c in selected) Set(c, TrioCell.Off);
            EndAction();
        }

        /// <summary>Đang chọn đủ 3 thẻ mà không thành bộ ba mới: phạm luật (chỉ xảy ra tạm thời ở chế độ nghiêm ngặt).</summary>
        protected override bool[] FindConflicts()
        {
            var bad = new bool[Cells.Length];
            var selected = Enumerable.Range(0, CardCount).Where(IsSelected).ToList();
            if (selected.Count >= 3)
                foreach (var c in selected) bad[c] = true;
            return bad;
        }

        protected override bool CheckSolved() => FoundCount == Level.Sets;

        protected override bool IsWrong(int index) => false;

        protected override bool TryGetHintMove(out int index, out TrioCell value)
        {
            value = TrioCell.On;
            for (var s = 0; s < Level.Sets; s++)
                if (!IsFound(s))
                {
                    index = CardCount + s;
                    return true;
                }
            index = -1;
            return false;
        }

        /// <summary>
        /// Gợi ý một bộ ba chưa tìm, ưu tiên bộ dễ nhận (nhiều thuộc tính giống nhau). Độ khó = số thuộc tính
        /// mà ba thẻ cùng khác nhau (bộ "khác hết mọi thứ" khó thấy nhất).
        /// </summary>
        protected override TacticHint FindGameTactic()
        {
            var pending = Enumerable.Range(0, Level.Sets).Where(s => !IsFound(s))
                .OrderBy(s => Different(s)).ToList();
            if (pending.Count == 0) return null;
            var set = pending[0];
            var cards = new[] { Level.SetA[set], Level.SetB[set], Level.SetC[set] };
            var same = 4 - Different(set);
            var moves = cards.Select(c => (c, (int)TrioCell.Off)).Append((CardCount + set, (int)TrioCell.On)).ToList();
            return new TacticHint(Loc.T("Một bộ ba"),
                Loc.F("Ba thẻ tô đậm giống nhau ở {0} thuộc tính và khác hết nhau ở {1} thuộc tính còn lại, nên là một bộ ba.", same, 4 - same),
                cards, moves, Math.Max(1, Different(set)));
        }

        private int Different(int set)
        {
            int a = Level.Cards[Level.SetA[set]], b = Level.Cards[Level.SetB[set]], c = Level.Cards[Level.SetC[set]];
            return Enumerable.Range(0, 4).Count(k => TrioLevel.Attribute(a, k) != TrioLevel.Attribute(b, k));
        }

        protected override string DescribeState(TrioCell state) => state == TrioCell.On ? Loc.T("đang chọn") : Loc.T("chưa chọn");
    }

    public enum TrioCell
    {
        Off = 0,
        On = 1,
    }

    public sealed class TrioGame : IPuzzleGame
    {
        public const string GameId = "trio";

        public string Id => GameId;
        public string DisplayName => "Trio";

        public string Summary => Loc.T("Tìm các bộ ba thẻ mà mỗi thuộc tính (số lượng, màu, hình, độ đậm) đều giống hết hoặc khác hết.");

        public string Rules =>
            Loc.T("1. Mỗi thẻ có 4 thuộc tính: số lượng (1-3), màu, hình và độ đậm.\n") +
            Loc.T("2. Ba thẻ là một bộ ba khi với từng thuộc tính, cả ba giống nhau hoặc cả ba khác nhau.\n") +
            Loc.T("3. Chạm ba thẻ để chọn. Tìm đủ số bộ ba có trên bàn là thắng.\n\n") +
            Loc.T("Mẹo: chọn hai thẻ bất kỳ thì thẻ thứ ba của bộ ba được xác định duy nhất; hãy tìm xem nó có trên bàn không.");

        public string ControlsHint => Loc.T("Chạm ba thẻ để chọn một bộ ba. Chạm lại thẻ đang chọn để bỏ chọn.");

        public int SizeFor(DateId date) => 12;

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Trio"), Loc.T("Mục tiêu: tìm đủ các bộ ba thẻ có trên bàn.")),
            (Loc.T("Bộ ba là gì"), Loc.T("Ba thẻ là một bộ ba khi với từng thuộc tính (số lượng, màu, hình, độ đậm), cả ba giống nhau hoặc cả ba khác nhau.")),
            (Loc.T("Độ đậm"), Loc.T("Hình có ba độ đậm: đậm (màu đặc), vừa (nhạt đi một nửa) và rất nhạt (gần trong suốt). Đề dễ chỉ dùng hình đậm; từ bậc Vừa trở đi mới có đủ ba độ đậm.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm ba thẻ để chọn, chạm lại thẻ đang chọn để bỏ. Đúng bộ ba thì ba thẻ chuyển nền và được đếm ở dưới; sai thì thẻ lắc và được bỏ chọn, không bị phạt. Tìm đủ số bộ ba là thắng.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, ba thẻ tô đậm là một bộ ba bạn cần chọn.")),
        };

        public string TutorialMoveHint(int value) => Loc.T("chạm ba thẻ tô đậm");

        /// <summary>Mỗi bước là ba thẻ + cờ "đã tìm" (tự bật khi chọn đủ ba): để người chơi tự chạm.</summary>
        public int TutorialHandsOnMoves => 4;
        public bool OwnTileFx => true;

        /// <summary>Thẻ được chọn rồi bỏ chọn khi thành bộ ba, nên bàn tay chỉ vào các thẻ của bộ chưa được chọn.</summary>
        public IReadOnlyList<int> TutorialPointerTargets(IPuzzleBoard board, TacticHint tactic) =>
            tactic.Focus.Where(card => board.ValueAt(card) == (int)TrioCell.Off).ToList();

        /// <summary>Số màn mỗi bậc theo Journey của trò Sets trong game gốc: 200 × 4.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("9 thẻ, 3 thuộc tính, tìm 2 bộ ba"), 9, 1, 5, 200),
            new TrainingTier(Loc.T("Vừa"), Loc.T("12 thẻ, tìm 3 bộ ba"), 12, 1, 5, 200),
            new TrainingTier(Loc.T("Khó"), Loc.T("12 thẻ, tìm 4 bộ ba"), 12, 1, 5, 200),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("15 thẻ, tìm 5 bộ ba"), 15, 1, 5, 200),
        };

        private static readonly (int cards, int sets, bool fixedFill)[] TierShape = { (9, 2, true), (12, 3, false), (12, 4, false), (15, 5, false) };

        public TrioLevel LevelFor(LevelRequest request) => request.Mode switch
        {
            PlayMode.Daily => TrioGenerator.Generate(request.Date.Value * 97 + 43, 12, 3, false),
            PlayMode.Tutorial => TrioGenerator.Generate(2026, 9, 2, true),
            _ => TrioGenerator.Generate(PuzzleGrader.SeedFor(Id, request), TierShape[request.Tier].cards,
                TierShape[request.Tier].sets, TierShape[request.Tier].fixedFill),
        };

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<TrioBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<TrioViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class TrioViewFactory : IBoardViewFactory
    {
        private readonly TrioBoardModel _model;

        public TrioViewFactory(TrioBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("TrioBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<TrioBoardView>().Build(ui, _model);
        }
    }

    /// <summary>Bàn Trio: lưới thẻ 3 cột; mỗi thẻ vẽ 1-3 hình (tròn/sao/X) theo màu và độ đậm. Dòng dưới cùng đếm bộ ba đã tìm.</summary>
    public sealed class TrioBoardView : MonoBehaviour
    {
        private static readonly ColorRole[] Colors = { ColorRole.SymbolA, ColorRole.SymbolB, ColorRole.Success };
        // Ba mức cách xa nhau (đậm / vừa / rất nhạt): người chơi phản ánh 0.6 và 0.32 cũ khó phân biệt.
        private static readonly float[] Fills = { 1f, 0.55f, 0.2f };

        private UiFactory _ui;
        private TrioBoardModel _model;
        private Image[] _cards;
        private Image[][] _symbols;
        private Text _progress;
        private IDisposable _themeSubscription;

        public void Build(UiFactory ui, TrioBoardModel model)
        {
            _ui = ui;
            _model = model;
            var count = model.CardCount;
            const int columns = 3;
            var rows = (count + columns - 1) / columns;

            _cards = new Image[count];
            _symbols = new Image[count][];
            for (var i = 0; i < count; i++)
            {
                int r = i / columns, c = i % columns;
                var rt = UiFactory.Rect($"Card_{i}", transform);
                rt.anchorMin = new Vector2((float)c / columns, 0.1f + 0.9f * (1f - (r + 1f) / rows));
                rt.anchorMax = new Vector2((c + 1f) / columns, 0.1f + 0.9f * (1f - (float)r / rows));
                rt.offsetMin = new Vector2(8, 8);
                rt.offsetMax = new Vector2(-8, -8);
                var card = rt.gameObject.AddComponent<Image>();
                _ui.ApplyCellTile(card, _ui.Rounded, Image.Type.Sliced); // thẻ dùng viên gạch nền chung
                rt.gameObject.AddComponent<TrioCardView>().Init(this, i);
                _cards[i] = card;

                var code = model.Level.Cards[i];
                var amount = TrioLevel.Attribute(code, 0) + 1;
                var shape = TrioLevel.Attribute(code, 2) switch { 0 => _ui.Circle, 1 => _ui.Star, _ => _ui.Cross };
                _symbols[i] = new Image[amount];
                for (var k = 0; k < amount; k++)
                {
                    var srt = UiFactory.Rect("Symbol", rt);
                    var x = 0.5f + (k - (amount - 1) / 2f) * 0.3f;
                    srt.anchorMin = new Vector2(x - 0.13f, 0.3f);
                    srt.anchorMax = new Vector2(x + 0.13f, 0.7f);
                    srt.offsetMin = srt.offsetMax = Vector2.zero;
                    var symbol = srt.gameObject.AddComponent<Image>();
                    symbol.sprite = shape;
                    symbol.preserveAspect = true;
                    symbol.raycastTarget = false;
                    _symbols[i][k] = symbol;
                }
            }

            _progress = _ui.Label("Progress", transform, "", 40, ColorRole.TextPrimary, bold: true);
            var prt = _progress.rectTransform;
            prt.anchorMin = new Vector2(0, 0);
            prt.anchorMax = new Vector2(1, 0.09f);
            prt.offsetMin = prt.offsetMax = Vector2.zero;

            _model.TileChanged += HandleTile;
            _model.Changed += RenderAll;
            _model.Missed += HandleMissed;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        private void RenderAll()
        {
            if (_cards == null) return;
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            for (var i = 0; i < _cards.Length; i++)
            {
                var role = _model.InFoundSet(i) ? ColorRole.SurfaceAlt : ColorRole.Surface;
                _cards[i].color = theme.Get(role);
                var marked = _model.IsSelected(i) || (tactic != null && tactic.IsFocus(i));
                if (!_cards[i].TryGetComponent(out Outline outline)) outline = _cards[i].gameObject.AddComponent<Outline>();
                // Thẻ luôn có viền mực đậm; thẻ đang chọn / gợi ý thì viền màu nhấn dày hơn.
                outline.effectColor = _model.IsSelected(i) ? theme.Get(ColorRole.Accent) : marked ? theme.Get(ColorRole.AccentInk) : theme.Ink;
                outline.effectDistance = marked ? new Vector2(8, -8) : new Vector2(4, -4);
                outline.enabled = true;

                var code = _model.Level.Cards[i];
                var ink = theme.Get(Colors[TrioLevel.Attribute(code, 1)]);
                ink.a = Fills[TrioLevel.Attribute(code, 3)];
                foreach (var symbol in _symbols[i]) symbol.color = ink;
            }
            _progress.text = Loc.F("Đã tìm {0}/{1} bộ ba", _model.FoundCount, _model.Level.Sets);
        }

        private void HandleTile(int index)
        {
            RenderAll();
            var set = index - _model.CardCount;
            if (set >= 0 && _model.IsFound(set) && isActiveAndEnabled)
            {
                // Bộ cuối cùng thì để tiếng thắng của GameWindow lo.
                if (!_model.IsSolved) FeedbackService.Current?.Play(FeedbackEvent.Goal, _model.FoundCount - 1);
                StartCoroutine(Dance(new[] { _model.Level.SetA[set], _model.Level.SetB[set], _model.Level.SetC[set] }));
            }
        }

        /// <summary>Ba thẻ của bộ vừa tìm được lần lượt nhảy lên, xoay một vòng rồi đáp xuống, tung sao lấp lánh.</summary>
        private IEnumerator Dance(int[] cards)
        {
            var rts = cards.Select(c => (RectTransform)_cards[c].transform).ToArray();
            var bases = rts.Select(r => r.anchoredPosition).ToArray();
            foreach (var r in rts) r.SetAsLastSibling();
            var fx = FxLayer.Current;
            var burst = new bool[rts.Length];
            yield return Tween.Run(0.75f, x =>
            {
                for (var i = 0; i < rts.Length; i++)
                {
                    var t = Mathf.Clamp01((x - i * 0.12f) / 0.6f);
                    rts[i].anchoredPosition = bases[i] + Vector2.up * (Mathf.Sin(t * Mathf.PI) * 80f);
                    rts[i].localEulerAngles = new Vector3(0, 0, -360f * Tween.EaseOutCubic(t));
                    var s = 1f + Mathf.Sin(t * Mathf.PI) * 0.15f;
                    rts[i].localScale = new Vector3(s, s, 1f);
                    if (!burst[i] && t >= 0.5f && fx != null)
                    {
                        burst[i] = true;
                        fx.Burst(fx.LocalOf(rts[i]), _ui.Star, new[] { FxLayer.Vivid(_ui.Theme.Get(ColorRole.Accent)), new Color(1f, 0.85f, 0.3f), Color.white }, 8, 600f, 26f, 0.5f, -1000f);
                    }
                }
            }, x => x);
            for (var i = 0; i < rts.Length; i++)
            {
                rts[i].anchoredPosition = bases[i];
                rts[i].localEulerAngles = Vector3.zero;
                rts[i].localScale = Vector3.one;
            }
        }

        private void HandleMissed(int[] cards)
        {
            // Chế độ Ba mạng đã có tiếng "sai" riêng của GameWindow.
            if (!_model.StrictMistakes) FeedbackService.Current?.Play(FeedbackEvent.Nope);
            foreach (var c in cards) StartCoroutine(Shake((RectTransform)_cards[c].transform));
        }

        private static IEnumerator Shake(RectTransform rt)
        {
            var origin = rt.anchoredPosition;
            yield return Tween.Run(0.25f, x => rt.anchoredPosition = origin + new Vector2(Mathf.Sin(x * Mathf.PI * 6f) * 8f * (1f - x), 0f));
            rt.anchoredPosition = origin;
        }

        internal void Click(int card)
        {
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

    public sealed class TrioCardView : MonoBehaviour, IPointerClickHandler
    {
        private TrioBoardView _board;
        internal int Index; // tên "Index" để TutorialHand.IndexCells tìm thấy thẻ

        public void Init(TrioBoardView board, int card)
        {
            _board = board;
            Index = card;
        }

        public void OnPointerClick(PointerEventData eventData) => _board.Click(Index);
    }
}
