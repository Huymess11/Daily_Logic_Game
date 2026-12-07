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

namespace DailyLogic.Games.Isles
{
    /// <summary>Isles: thể loại Hashi (nối đảo bằng cầu), tương ứng trò Bridges của game gốc.</summary>
    public sealed class IslesGame : IPuzzleGame
    {
        public const string GameId = "isles";

        public string Id => GameId;
        public string DisplayName => "Isles";

        public string Summary =>
            Loc.T("Nối các đảo bằng cầu ngang hoặc dọc: số trên đảo là số cầu nối vào nó, và mọi đảo phải liền thành một nhóm.");

        public string Rules =>
            Loc.T("1. Cầu chạy thẳng ngang hoặc dọc giữa hai đảo, không đi qua đảo khác.\n") +
            Loc.T("2. Giữa hai đảo có tối đa 2 cầu.\n") +
            Loc.T("3. Cầu không được cắt nhau.\n") +
            Loc.T("4. Số trên đảo bằng tổng số cầu nối vào đảo đó.\n") +
            Loc.T("5. Mọi đảo phải nối liền thành một nhóm.\n\n") +
            Loc.T("Mẹo: đảo số 8 ở giữa hay số 4 ở góc luôn cần cầu đôi ở mọi hướng.");

        public string ControlsHint => Loc.T("Chạm vào khoảng giữa hai đảo, hoặc kéo từ đảo này sang đảo kia, để thêm cầu.");

        public int SizeFor(DateId date) => date.DayOfWeek switch
        {
            DayOfWeek.Monday or DayOfWeek.Tuesday => 7,
            DayOfWeek.Wednesday or DayOfWeek.Thursday => 8,
            _ => 9,
        };

        public IReadOnlyList<(string title, string text)> TutorialIntro { get; } = new[]
        {
            (Loc.T("Chào mừng tới Isles"), Loc.T("Mục tiêu: nối các đảo bằng cầu để mọi đảo liền thành một nhóm.")),
            (Loc.T("Đọc con số"), Loc.T("Số trên đảo là tổng số cầu nối vào nó. Giữa hai đảo có tối đa 2 cầu, và cầu không được cắt nhau.")),
            (Loc.T("Cách thao tác"), Loc.T("Chạm vào khoảng giữa hai đảo để thêm cầu: 1 cầu, 2 cầu, rồi bỏ cầu. Kéo từ đảo này sang đảo kia cũng được.")),
            (Loc.T("Cùng giải thử"), Loc.T("Ở mỗi bước, các đường tô đậm là nơi bạn cần xây cầu.")),
        };

        /// <summary>
        /// Chỉ biết số cầu đích, không biết đường nối đang có mấy cầu, nên nói theo đích:
        /// gợi ý chỉ đưa ra khi còn thiếu cầu, nên đích 1 thì luôn là chạm 1 lần; đích 2 thì có thể cần 1 hoặc 2 lần.
        /// </summary>
        public string TutorialMoveHint(int value) => value == 2
            ? Loc.T("chạm khoảng giữa tới khi có 2 cầu")
            : Loc.T("xây 1 cầu (chạm 1 lần)");

        /// <summary>Số màn mỗi bậc theo Journey của trò Bridges trong game gốc: 397 / 120 / 138 / 107.</summary>
        public IReadOnlyList<TrainingTier> TrainingTiers { get; } = new[]
        {
            new TrainingTier(Loc.T("Dễ"), Loc.T("Lưới 6×6, chủ yếu cần vừa khít chỗ"), 6, 1, 2, 397),
            new TrainingTier(Loc.T("Vừa"), Loc.T("Lưới 7×7, cần ít nhất một cầu"), 7, 2, 2, 120),
            new TrainingTier(Loc.T("Khó"), Loc.T("Lưới 8×8, cần tránh nhóm tách rời"), 8, 2, 3, 138),
            new TrainingTier(Loc.T("Chuyên gia"), Loc.T("Lưới 10×10, cần thử và loại trừ"), 10, 3, 5, 107),
        };

        private static readonly TrainingTier TutorialTier = new(Loc.T("Hướng dẫn"), "", 5, 1, 2);

        public IslesLevel LevelFor(LevelRequest request)
        {
            if (request.Mode == PlayMode.Daily) return IslesGenerator.Generate(SizeFor(request.Date), request.Date.Value * 67 + 19);
            var tier = request.Mode == PlayMode.Tutorial ? TutorialTier : TrainingTiers[request.Tier];
            var seed = request.Mode == PlayMode.Tutorial ? 2026 : PuzzleGrader.SeedFor(Id, request);
            return PuzzleGrader.FindLevel(tier, seed, s => IslesGenerator.Generate(tier.Size, s), level => new IslesBoardModel(level));
        }

        public void ConfigureSession(IContainerBuilder builder, LevelRequest request)
        {
            builder.RegisterInstance(LevelFor(request));
            builder.Register<IslesBoardModel>(Lifetime.Scoped).AsSelf().As<IPuzzleBoard>();
            builder.Register<IslesViewFactory>(Lifetime.Scoped).As<IBoardViewFactory>();
        }
    }

    public sealed class IslesViewFactory : IBoardViewFactory
    {
        private readonly IslesBoardModel _model;

        public IslesViewFactory(IslesBoardModel model) => _model = model;

        public void Create(UiFactory ui, RectTransform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("IslesBoard", parent), 6, 6, 6, 6);
            rt.gameObject.AddComponent<IslesBoardView>().Build(ui, _model);
        }
    }

    /// <summary>
    /// Bàn Isles: nền là mặt nước, đảo là vòng tròn có số (đủ cầu thì tô màu nhấn).
    /// Mỗi đường nối có vùng chạm phủ khoảng giữa hai đảo và hai vạch cầu (1 cầu = vạch giữa, 2 cầu = hai vạch song song).
    /// </summary>
    public sealed class IslesBoardView : MonoBehaviour
    {
        private const float BridgeThickness = 0.08f;
        private const float DoubleGap = 0.13f;
        private const float IslandSize = 0.78f;

        private UiFactory _ui;
        private IslesBoardModel _model;
        private IslesLinkView[] _links;
        private IslesIslandView[] _islands;
        private IDisposable _themeSubscription;
        private int _dragFrom = -1;
        private bool _art;
        private Image _water;
        private Image[] _grounds = Array.Empty<Image>();
        private readonly List<RawImage> _waterLayers = new();
        private Image _sea;

        /// <summary>Cỡ ảnh đất đảo (theo cỡ ô) khi vẽ bằng ảnh: to gần bằng ô để biển số và đầu cầu nằm gọn trên đảo.</summary>
        private const float ArtIslandSize = 0.98f;

        private RawImage WaterLayer(string name, Texture texture, Vector2 speed, float tile, float bob, float alpha)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect(name, _sea.transform));
            var image = rt.gameObject.AddComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            image.color = new Color(1, 1, 1, alpha);
            var scroll = rt.gameObject.AddComponent<ScrollingTexture>();
            scroll.Speed = speed;
            scroll.Tile = tile;
            scroll.Bob = bob;
            return image;
        }

        /// <summary>Đầu cầu dừng cách tâm đảo bao nhiêu (theo cỡ ô): đã lên bãi cát, nằm ngay dưới huy hiệu số.</summary>
        private const float ArtLanding = 0.2f;

        /// <summary>Độ dày cầu gỗ (theo cỡ ô) khi vẽ bằng ảnh: cầu đơn và cầu đôi.</summary>
        private const float ArtSingle = 0.34f;
        private const float ArtDouble = 0.52f;

        public void Build(UiFactory ui, IslesBoardModel model)
        {
            _ui = ui;
            _model = model;
            var level = model.Level;

            _art = _ui.GameArt && IslesArt.Available;
            var water = _ui.Panel("Water", transform, ColorRole.SurfaceAlt);
            UiFactory.Stretch(water.rectTransform, -6, -6, -6, -6);
            water.raycastTarget = false;
            _sea = water;
            if (_art && IslesArt.Water != null)
            {
                // Mặt nước vẽ tay trôi chậm, thêm lớp sóng bọt trôi ngược chiều và dập dềnh nhẹ.
                // Mặt biển bo góc, rộng ra ngoài bàn một chút để đảo ở mép nằm trọn trong nước.
                var tinted = water.GetComponent<ThemedGraphic>();
                if (tinted != null) Destroy(tinted);
                UiFactory.Stretch(water.rectTransform, -26, -26, -26, -26);
                water.color = Color.white;
                var mask = water.gameObject.AddComponent<Mask>();
                mask.showMaskGraphic = true;
                // Nước hoạt hình nhạt bớt (nền trắng dưới, nước 55%) và sóng thưa để đảo, cầu nổi rõ.
                _waterLayers.Add(WaterLayer("Sea", IslesArt.Water.texture, new Vector2(0.012f, 0.005f), 620f, 0f, 0.55f));
                var waves = ArtResources.Sprite("Art/Isles/waves")?.texture;
                if (waves != null)
                {
                    waves.wrapMode = TextureWrapMode.Repeat;
                    _waterLayers.Add(WaterLayer("Waves", waves, new Vector2(-0.03f, 0.008f), 300f, 0.03f, 0.75f));
                }
                var outline = water.transform.Find("Ink");
                if (outline != null) outline.SetAsLastSibling(); // viền đen của khung biển nằm trên mặt nước
            }

            // Có ảnh: đất đảo nằm dưới cầu, cầu chạy lên tới bãi cát, huy hiệu số nằm trên cùng.
            if (_art)
            {
                _grounds = new Image[level.Islands.Length];
                for (var i = 0; i < level.Islands.Length; i++)
                {
                    var center = Center(level.Islands[i]);
                    var half = 0.5f / level.Size * ArtIslandSize;
                    var ground = UiFactory.Rect($"Ground_{i}", transform);
                    ground.anchorMin = center - new Vector2(half, half);
                    ground.anchorMax = center + new Vector2(half, half);
                    ground.offsetMin = ground.offsetMax = Vector2.zero;
                    _grounds[i] = ground.gameObject.AddComponent<Image>();
                    _grounds[i].sprite = IslesArt.Island;
                    _grounds[i].preserveAspect = true;
                    _grounds[i].raycastTarget = false;
                }
            }

            _links = new IslesLinkView[level.LinkCount];
            for (var k = 0; k < level.LinkCount; k++) _links[k] = CreateLink(k);
            _islands = new IslesIslandView[level.Islands.Length];
            for (var i = 0; i < level.Islands.Length; i++) _islands[i] = CreateIsland(i);

            _model.TileChanged += HandleChanged;
            _model.Changed += RenderAll;
            _model.Solved += HandleSolved;
            _model.Hinted += HandleHinted;
            _model.TacticPreviewChanged += RenderAll;
            _themeSubscription = _ui.Theme.IsDark.Subscribe(_ => RenderAll());
        }

        /// <summary>Tâm ô (hàng, cột) theo tỉ lệ khung bàn.</summary>
        private Vector2 Center(int cell)
        {
            var n = _model.Level.Size;
            return new Vector2((cell % n + 0.5f) / n, 1f - (cell / n + 0.5f) / n);
        }

        private IslesLinkView CreateLink(int k)
        {
            var level = _model.Level;
            var n = level.Size;
            var a = Center(level.Islands[level.LinkA[k]]);
            var b = Center(level.Islands[level.LinkB[k]]);
            var horizontal = level.IsHorizontal(k);
            var half = 0.5f / n;

            // Vùng chạm: khoảng giữa hai đảo, rộng gần một ô.
            var hit = UiFactory.Rect($"Link_{k}", transform);
            hit.anchorMin = horizontal ? new Vector2(a.x + half * IslandSize, a.y - half * 0.8f) : new Vector2(a.x - half * 0.8f, b.y + half * IslandSize);
            hit.anchorMax = horizontal ? new Vector2(b.x - half * IslandSize, a.y + half * 0.8f) : new Vector2(a.x + half * 0.8f, a.y - half * IslandSize);
            hit.offsetMin = hit.offsetMax = Vector2.zero;
            var view = hit.gameObject.AddComponent<IslesLinkView>();
            view.Highlight = hit.gameObject.AddComponent<Image>();
            view.Highlight.color = Color.clear;

            // Hai vạch cầu nối tâm hai đảo.
            view.Lines = new Image[2];
            view.Arts = new IslesBridgeArt[2];
            for (var line = 0; line < 2; line++)
            {
                var rt = UiFactory.Rect("Bridge", transform);
                rt.SetSiblingIndex(1 + _grounds.Length); // trên mặt nước (và trên đất đảo nếu có ảnh), dưới vùng chạm và số
                if (_art)
                {
                    // Khung cầu do Place đặt; ảnh cầu gỗ là con, xoay 90° nếu cầu dọc.
                    var art = rt.gameObject.AddComponent<IslesBridgeArt>();
                    var child = UiFactory.Rect("Planks", rt);
                    child.anchorMin = child.anchorMax = new Vector2(0.5f, 0.5f);
                    if (!horizontal) child.localRotation = Quaternion.Euler(0, 0, 90);
                    var image = child.gameObject.AddComponent<Image>();
                    image.type = Image.Type.Tiled;
                    image.raycastTarget = false;
                    art.Child = child;
                    art.Image = image;
                    art.Vertical = !horizontal;
                    view.Arts[line] = art;
                    view.Lines[line] = image;
                    continue;
                }
                view.Lines[line] = rt.gameObject.AddComponent<Image>();
                view.Lines[line].raycastTarget = false;
            }
            view.Start = a;
            view.End = b;
            view.Horizontal = horizontal;
            view.CellSize = 1f / n;
            view.Index = k;
            view.Board = this;
            return view;
        }

        private IslesIslandView CreateIsland(int i)
        {
            var level = _model.Level;
            var n = level.Size;
            var center = Center(level.Islands[i]);
            var half = 0.5f / n * IslandSize;
            var rt = UiFactory.Rect($"Island_{i}", transform);
            rt.anchorMin = center - new Vector2(half, half);
            rt.anchorMax = center + new Vector2(half, half);
            rt.offsetMin = rt.offsetMax = Vector2.zero;

            var view = rt.gameObject.AddComponent<IslesIslandView>();
            view.Fill = rt.gameObject.AddComponent<Image>();
            view.Fill.sprite = _art ? null : _ui.Circle; // có ảnh: đất đảo vẽ ở lớp dưới cầu, ô này chỉ để nhận chạm
            view.Fill.preserveAspect = true;
            // Có ảnh đảo thì số nằm trên một huy hiệu tròn giữa đảo (đổi màu khi đủ cầu / thừa cầu).
            var holder = rt;
            if (_art)
            {
                var badge = UiFactory.Rect("Badge", rt);
                badge.anchorMin = new Vector2(0.17f, 0.17f);
                badge.anchorMax = new Vector2(0.83f, 0.83f);
                badge.offsetMin = badge.offsetMax = Vector2.zero;
                view.Badge = badge.gameObject.AddComponent<Image>();
                view.Badge.sprite = IslesArt.Sign ?? _ui.Circle;
                view.Badge.preserveAspect = true;
                view.Badge.raycastTarget = false;
                holder = badge;
            }
            var ring = UiFactory.Stretch(UiFactory.Rect("Ring", holder)).gameObject.AddComponent<Image>();
            ring.sprite = _ui.Ring;
            ring.preserveAspect = true;
            ring.raycastTarget = false;
            view.Ring = ring;
            view.Number = _ui.Label("Number", holder, level.Numbers[i].ToString(), 56, ColorRole.TextPrimary, bold: true);
            UiFactory.Stretch(view.Number.rectTransform, 4, 4, 4, 4);
            view.Number.resizeTextForBestFit = true;
            view.Number.resizeTextMinSize = 12;
            view.Number.resizeTextMaxSize = 56;
            view.Index = i;
            view.Board = this;
            return view;
        }

        private void RenderAll()
        {
            if (_links == null) return;
            var theme = _ui.Theme;
            var tactic = _model.PreviewedTactic;
            for (var k = 0; k < _links.Length; k++)
            {
                var view = _links[k];
                var count = _model.Bridges(k);
                var color = _model.Conflicts[k] ? theme.Get(ColorRole.Error) : theme.Get(ColorRole.TextPrimary);
                if (_art)
                {
                    // Cầu gỗ: một ảnh cầu đơn hoặc cầu đôi, cầu sai luật tô đỏ.
                    // Gợi ý: hiện mờ cây cầu sắp xây ở đúng chỗ (thay cho mảng tô màu).
                    var image = view.Lines[0];
                    view.Lines[1].enabled = false;
                    var target = tactic != null && tactic.IsTarget(k);
                    var shown = target ? Math.Min(2, Math.Max(count, TargetCount(tactic, k))) : count;
                    image.enabled = shown > 0;
                    if (shown > 0)
                    {
                        image.sprite = shown == 2 ? IslesArt.BridgeDouble : IslesArt.BridgeSingle;
                        image.color = _model.Conflicts[k] ? Color.Lerp(Color.white, theme.Get(ColorRole.Error), 0.6f)
                            : target && shown != count ? new Color(1f, 1f, 1f, 0.55f) : Color.white;
                        view.Place((RectTransform)view.Arts[0].transform, 0f, (shown == 2 ? ArtDouble : ArtSingle) * view.CellSize,
                            ArtLanding * view.CellSize);
                        view.Arts[0].Fit();
                    }
                    view.Highlight.color = Color.clear;
                    continue;
                }
                else for (var line = 0; line < 2; line++)
                {
                    var image = view.Lines[line];
                    image.enabled = line < count;
                    image.color = color;
                    if (line >= count) continue;
                    var offset = count == 2 ? (line == 0 ? DoubleGap : -DoubleGap) * view.CellSize : 0f;
                    view.Place(image.rectTransform, offset, BridgeThickness * view.CellSize);
                }
                var highlight = Color.clear;
                if (tactic != null && tactic.IsTarget(k)) highlight = WithAlpha(theme.Get(ColorRole.Accent), 0.55f);
                else if (tactic != null && tactic.IsFocus(k)) highlight = WithAlpha(theme.Get(ColorRole.Accent), 0.2f);
                view.Highlight.color = highlight;
            }

            foreach (var layer in _waterLayers)
                layer.color = new Color(theme.IsDark.Value ? 0.45f : 1f, theme.IsDark.Value ? 0.5f : 1f, theme.IsDark.Value ? 0.58f : 1f, layer.color.a);

            for (var i = 0; i < _islands.Length; i++)
            {
                var view = _islands[i];
                var sum = _model.IslandSum(i);
                var number = _model.Level.Numbers[i];
                var done = sum == number;
                if (view.Badge != null)
                {
                    view.Fill.color = Color.clear;
                    _grounds[i].color = theme.IsDark.Value ? new Color(0.78f, 0.78f, 0.78f) : Color.white;
                    if (IslesArt.Sign != null)
                    {
                        // Biển gỗ: đủ cầu thì ánh xanh lá, thừa cầu thì ánh đỏ; chữ số màu mực sẫm.
                        view.Badge.color = sum > number ? Color.Lerp(Color.white, theme.Get(ColorRole.Error), 0.5f)
                            : done ? Color.Lerp(Color.white, theme.Get(ColorRole.Success), 0.5f) : Color.white;
                        view.Ring.color = Color.clear;
                        view.Number.color = new Color(0.24f, 0.16f, 0.1f);
                        continue;
                    }
                    view.Badge.color = theme.Get(done ? ColorRole.Accent : ColorRole.Surface);
                }
                else view.Fill.color = theme.Get(done ? ColorRole.Accent : ColorRole.Surface);
                view.Ring.color = theme.Get(sum > number ? ColorRole.Error : ColorRole.Border);
                _ui.SetRole(view.Number, done ? ColorRole.AccentText : ColorRole.TextPrimary);
            }
        }

        private static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);

        /// <summary>Số cầu mà gợi ý muốn đặt ở một nhịp (nếu gợi ý có nước đi cho nhịp đó).</summary>
        private static int TargetCount(TacticHint tactic, int link)
        {
            foreach (var (index, value) in tactic.Moves)
                if (index == link) return value;
            return 1;
        }

        private void HandleChanged(int link)
        {
            RenderAll();
            // Cầu vừa xây / đổi sang cầu đôi: nhún nhẹ cho thấy cầu đặt xuống.
            if (_art && link >= 0 && link < _links.Length && _model.Bridges(link) > 0 && isActiveAndEnabled)
                StartCoroutine(Tween.Pop(_links[link].Arts[0].transform, 1.06f, 0.2f));
        }

        private void HandleHinted(int link)
        {
            var level = _model.Level;
            foreach (var island in new[] { level.LinkA[link], level.LinkB[link] })
                _islands[island].StartCoroutine(Tween.Pop(_islands[island].transform, 1.12f, 0.25f));
        }

        private void HandleSolved() => StartCoroutine(PlayWinWave());

        private IEnumerator PlayWinWave()
        {
            RenderAll();
            for (var i = 0; i < _islands.Length; i++)
                _islands[i].StartCoroutine(Tween.Delay(i * 0.04f, Tween.Pop(_islands[i].transform, 1.15f, 0.3f)));
            yield break;
        }

        internal void ClickLink(int link)
        {
            _dragFrom = -1;
            _model.Cycle(link);
        }

        internal void IslandDown(int island) => _dragFrom = island;

        /// <summary>
        /// Kéo từ đảo này vào đảo kia: thêm một cầu trên đường nối giữa hai đảo (nếu có). Kéo chỉ thêm, không xóa cầu;
        /// đã đủ 2 cầu thì báo "chưa được" (muốn bỏ cầu thì chạm vào khoảng giữa hai đảo).
        /// </summary>
        internal void IslandEnter(int island)
        {
            if (_dragFrom < 0 || island == _dragFrom) return;
            var link = _model.LinkBetween(_dragFrom, island);
            _dragFrom = -1;
            if (link < 0 || _model.AddBridge(link)) return;
            FeedbackService.Current?.Play(FeedbackEvent.Nope);
            Wobble.Play(_islands[island].transform, 6f);
        }

        internal void IslandUp() => _dragFrom = -1;

        private void OnDestroy()
        {
            _themeSubscription?.Dispose();
            if (_model == null) return;
            _model.TileChanged -= HandleChanged;
            _model.Changed -= RenderAll;
            _model.Solved -= HandleSolved;
            _model.Hinted -= HandleHinted;
            _model.TacticPreviewChanged -= RenderAll;
        }
    }

    public sealed class IslesLinkView : MonoBehaviour, IPointerClickHandler
    {
        internal int Index;
        internal IslesBoardView Board;
        internal Image Highlight;
        internal Image[] Lines;
        internal IslesBridgeArt[] Arts;
        internal Vector2 Start;
        internal Vector2 End;
        internal bool Horizontal;
        internal float CellSize;

        public void OnPointerClick(PointerEventData eventData) => Board.ClickLink(Index);

        /// <summary>Đặt một vạch cầu từ tâm đảo đầu tới tâm đảo cuối, lệch <paramref name="offset"/> theo chiều ngang của vạch.</summary>
        internal void Place(RectTransform line, float offset, float thickness, float landing = 0f)
        {
            // landing: hai đầu cầu dừng cách tâm đảo một đoạn (đã lên tới đất đảo).
            if (Horizontal)
            {
                line.anchorMin = new Vector2(Start.x + landing, Start.y + offset - thickness / 2);
                line.anchorMax = new Vector2(End.x - landing, Start.y + offset + thickness / 2);
            }
            else
            {
                line.anchorMin = new Vector2(Start.x + offset - thickness / 2, End.y + landing);
                line.anchorMax = new Vector2(Start.x + offset + thickness / 2, Start.y - landing);
            }
            line.offsetMin = line.offsetMax = Vector2.zero;
        }
    }

    public sealed class IslesIslandView : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        internal int Index;
        internal IslesBoardView Board;
        internal Image Fill;
        internal Image Badge;
        internal Image Ring;
        internal Text Number;

        public void OnPointerDown(PointerEventData eventData) => Board.IslandDown(Index);
        public void OnPointerEnter(PointerEventData eventData) => Board.IslandEnter(Index);
        public void OnPointerUp(PointerEventData eventData) => Board.IslandUp();
    }
}
