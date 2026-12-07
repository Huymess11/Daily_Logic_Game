using System;
using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Achievements;
using DailyLogic.Meta.Games;
using DailyLogic.Meta.Progress;
using DailyLogic.Meta.Selection;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Màn hình chính: chuỗi ngày hoàn thành, dải 7 ngày để chọn ngày, và một thẻ cho mỗi trò.
    /// Thẻ được dựng từ danh sách IPuzzleGame, nên thêm trò mới không phải sửa cửa sổ này.
    /// </summary>
    public sealed class HomeWindow : UiWindow
    {
        private static string[] WeekdayLong => new[] { Loc.T("Chủ nhật"), Loc.T("Thứ hai"), Loc.T("Thứ ba"), Loc.T("Thứ tư"), Loc.T("Thứ năm"), Loc.T("Thứ sáu"), Loc.T("Thứ bảy") };
        private static string[] WeekdayShort => new[] { Loc.T("CN"), Loc.T("T2"), Loc.T("T3"), Loc.T("T4"), Loc.T("T5"), Loc.T("T6"), Loc.T("T7") };

        private ProgressFacade _progress;
        private GameLauncher _launcher;
        private ITimeService _time;
        private EventBus _events;
        private IReadOnlyList<IPuzzleGame> _games;
        private SessionSaveService _saves;
        private AchievementsFacade _achievements;
        private Text _achievementsSub;
        private SelectionFacade _selection;
        private IDisposable _selectionSubscription;
        private Text _streakCaption;
        private IDisposable _solvedSubscription;

        private DateId _selected;
        private Text _date;
        private Text _streakValue;
        private readonly DayCell[] _days = new DayCell[7];
        private readonly List<GameCard> _cards = new();
        private LobbyMotion _motion;
        private RectTransform _header;
        private readonly List<RectTransform> _modeTiles = new();
        private bool _introPlayed;
        private int _lastStreak = -1;

        private struct DayCell
        {
            public Image Background;
            public Image Marker;
            public Text Number;
            public Text Weekday;
        }

        private sealed class GameCard
        {
            public IPuzzleGame Game;
            public Text Info;
            public Text Status;
            public Text PlayLabel;
            public GameObject Root;
            public readonly List<(Image background, Text label)> Puzzles = new();
            public Image Tile;
            public Image Mascot;
            public Image Pill;
            public Text Count;
            public int ColorIndex;
        }

        [Inject]
        public void Construct(ProgressFacade progress, GameLauncher launcher, ITimeService time, EventBus events,
            IReadOnlyList<IPuzzleGame> games, SessionSaveService saves, AchievementsFacade achievements,
            SelectionFacade selection)
        {
            _selection = selection;
            _achievements = achievements;
            _saves = saves;
            _progress = progress;
            _launcher = launcher;
            _time = time;
            _events = events;
            _games = games;

        }

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);
            var content = CreateScrollContent();

            // Hàng đầu: tên game, chuỗi ngày (chip màu nhấn), Thống kê, Cài đặt
            _motion = gameObject.AddComponent<LobbyMotion>();
            var header = UiFactory.Rect("Header", content);
            _header = header;
            Ui.Size(header, 96);
            UiFactory.Horizontal(header.gameObject, 16).childForceExpandWidth = false;
            var logoSlot = UiFactory.Rect("LogoSlot", header);
            Ui.Size(logoSlot, 96, 92);
            _motion.Logo = GameLogo.Build(logoSlot, 92);
            // Chạm logo: các ký hiệu nhún theo sóng, cả logo nảy nhẹ.
            var logoHit = logoSlot.gameObject.AddComponent<Image>();
            logoHit.color = Color.clear;
            logoSlot.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                Punch.Play(_motion.Logo.Root, 0.12f, 0.3f);
                _motion.Wave(0.05f, 0.45f);
            });
            var title = Ui.Label("Title", header, GameLogo.Wordmark(Ui.Theme.Get(ColorRole.Accent)), 62, ColorRole.TextPrimary,
                TextAnchor.MiddleLeft, bold: true);
            // Tên game luôn một dòng ("Daily Logic"), hàng chật thì chữ tự nhỏ lại thay vì tách hai chữ xuống hai dòng.
            // Bề rộng ưu tiên = 0 để hàng ngang chia phần còn trống cho tên, không bị chữ đẩy các nút ra ngoài.
            var titleLayout = Ui.Size(title, flexibleWidth: 1);
            titleLayout.minWidth = titleLayout.preferredWidth = 0;
            FitTextWidth.Add(title, 30);
            var streakChip = Ui.Panel("StreakCard", header, ColorRole.Accent);
            Ui.Size(streakChip, 80, 190);
            _motion.Streak = streakChip.rectTransform;
            _streakValue = Ui.Label("Value", streakChip.transform, "0", 40, ColorRole.AccentText, bold: true);
            UiFactory.Stretch(_streakValue.rectTransform, 8, 0, 8, 0);
            Ui.Size(Ui.Button("Stats", header, Loc.T("Thống kê"), () => Windows.Open<StatisticsWindow>(),
                ColorRole.Surface, ColorRole.TextPrimary, 28), 80, 150);
            Ui.Size(Ui.Button("Settings", header, Loc.T("Cài đặt"), () => Windows.Open<SettingsWindow>(),
                ColorRole.Surface, ColorRole.TextPrimary, 28), 80, 140);

            _date = Ui.Label("Date", content, "", 32, ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_date, 44);

            // Dải 7 ngày (gọn); ô tô màu nhấn = đã giải hết các trò ngày đó
            var week = UiFactory.Rect("Week", content);
            Ui.Size(week, 116);
            UiFactory.Horizontal(week.gameObject, 12);
            for (var i = 0; i < 7; i++) _days[i] = CreateDayCell(week, 6 - i);

            // Các chế độ: một hàng ô nhỏ có hình vẽ
            var modes = UiFactory.Rect("Modes", content);
            Ui.Size(modes, 150);
            UiFactory.Horizontal(modes.gameObject, 14);
            CreateMode(modes, "Training", Loc.T("Luyện tập"), "Icons/mode_training", () => Windows.Open<TrainingWindow>());
            CreateMode(modes, "Challenges", Loc.T("Thử thách"), "Icons/mode_challenge", () => Windows.Open<ChallengeWindow>());
            CreateMode(modes, "Gallery", Loc.T("Tranh"), "Icons/mode_gallery", () => Windows.Open<GalleryWindow>());
            var awards = CreateMode(modes, "Achievements", Loc.T("Thành tựu"), "Icons/crown", () => Windows.Open<AchievementsWindow>());
            // Số thành tựu: chip nhỏ ở góc trên phải ô, tách khỏi tên để không chật chữ.
            var chip = Ui.Panel("Count", awards.transform.parent, ColorRole.Accent);
            chip.raycastTarget = false;
            var chipRt = chip.rectTransform;
            chipRt.anchorMin = chipRt.anchorMax = new Vector2(1, 1);
            chipRt.pivot = new Vector2(1, 1);
            chipRt.sizeDelta = new Vector2(78, 36);
            chipRt.anchoredPosition = new Vector2(-6, -6);
            _achievementsSub = Ui.Label("Text", chip.transform, "", 22, ColorRole.AccentText, bold: true);
            UiFactory.Stretch(_achievementsSub.rectTransform, 4, 0, 4, 2);

            // Đề hôm nay: lưới 3 cột, mỗi trò một ô màu riêng
            _streakCaption = Ui.Label("Caption", content, "", 30, ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_streakCaption, 46);
            var grid = UiFactory.Rect("Games", content);
            _grid = grid.gameObject.AddComponent<GridLayoutGroup>();
            _grid.cellSize = new Vector2(316, 188);
            _grid.spacing = new Vector2(18, 18);
            _grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            _grid.constraintCount = 3;
            _grid.childAlignment = TextAnchor.UpperLeft;
            grid.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            for (var g = 0; g < _games.Count; g++) _cards.Add(CreateGameCard(grid, _games[g], g));

            _solvedSubscription = _events.Subscribe<DaySolvedEvent>(_ => Refresh());
            _selectionSubscription = _events.Subscribe<SelectionChangedEvent>(_ => Refresh());
        }

        private GridLayoutGroup _grid;

        /// <summary>Ô chế độ: hình vẽ (nếu skin có) + tên; trả về nhãn phụ để cập nhật (ví dụ số thành tựu).</summary>
        private Text CreateMode(Transform parent, string name, string label, string picture, UnityEngine.Events.UnityAction open)
        {
            var button = Ui.Button(name, parent, "", open, ColorRole.Surface, ColorRole.TextPrimary, 24);
            _modeTiles.Add((RectTransform)button.transform);
            var text = button.GetComponentInChildren<Text>();
            text.text = label;
            text.alignment = TextAnchor.LowerCenter;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 16;
            text.resizeTextMaxSize = Ui.FontSize(24);
            UiFactory.Stretch(text.rectTransform, 12, 0, 12, 14); // lề 12 để chữ không chạm viền
            var sprite = Ui.Picture(picture);
            if (sprite != null)
            {
                var icon = UiFactory.Rect("Icon", button.transform);
                icon.anchorMin = new Vector2(0.18f, 0.34f);
                icon.anchorMax = new Vector2(0.82f, 0.94f);
                icon.offsetMin = icon.offsetMax = Vector2.zero;
                var image = icon.gameObject.AddComponent<Image>();
                image.sprite = sprite;
                image.preserveAspect = true;
                image.raycastTarget = false;
                _motion.ModeIcons.Add(icon);
            }
            else
            {
                UiFactory.Stretch(text.rectTransform, 12, 0, 12, 0);
                text.alignment = TextAnchor.MiddleCenter;
            }
            return text;
        }

        /// <summary>Nội dung cuộn dọc, để màn hình thấp vẫn xem được mọi thẻ.</summary>
        private RectTransform CreateScrollContent()
        {
            var viewport = UiFactory.Stretch(UiFactory.Rect("Scroll", Root), 0, 90, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hitArea = viewport.gameObject.AddComponent<Image>();
            hitArea.color = Color.clear;

            var content = UiFactory.Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            UiFactory.Vertical(content.gameObject, 28, new RectOffset(64, 64, 30, 80));
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            // Clamped: nội dung vừa màn hình thì không kéo/nảy được; chỉ cuộn khi màn hình thấp thật sự thiếu chỗ.
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.inertia = false;
            return content;
        }

        private DayCell CreateDayCell(Transform parent, int daysAgo)
        {
            var button = Ui.Button($"Day_{daysAgo}", parent, "", () =>
            {
                _selected = _time.Today.AddDays(-daysAgo);
                Refresh();
                RippleCards();
            }, ColorRole.SurfaceAlt, ColorRole.TextPrimary);
            var number = button.GetComponentInChildren<Text>();
            UiFactory.Stretch(number.rectTransform, 4, 12, 4, 50);
            number.fontSize = Ui.FontSize(38);
            var weekday = Ui.Label("Weekday", button.transform, "", 22, ColorRole.TextSecondary);
            UiFactory.Stretch(weekday.rectTransform, 6, 58, 6, 28);
            weekday.resizeTextForBestFit = true;
            weekday.resizeTextMinSize = 14;
            weekday.resizeTextMaxSize = Ui.FontSize(22);

            var markerRt = UiFactory.Rect("Selected", button.transform);
            markerRt.anchorMin = new Vector2(0.32f, 0);
            markerRt.anchorMax = new Vector2(0.68f, 0);
            markerRt.sizeDelta = new Vector2(0, 8);
            markerRt.anchoredPosition = new Vector2(0, 16);
            var marker = markerRt.gameObject.AddComponent<Image>();
            marker.sprite = Ui.Rounded;
            marker.type = Image.Type.Sliced;
            marker.raycastTarget = false;
            Ui.Themed(marker, ColorRole.TextPrimary);

            return new DayCell { Background = (Image)button.targetGraphic, Marker = marker, Number = number, Weekday = weekday };
        }

        /// <summary>
        /// Ô một trò trên lưới: cả ô là nút Chơi (vào đề kế tiếp), nền màu riêng của trò; tên, trạng thái ngắn,
        /// chấm 4 đề trong ngày (chạm chấm để chơi đúng đề đó) và nhãn hành động ở góc.
        /// </summary>
        private GameCard CreateGameCard(Transform parent, IPuzzleGame game, int index)
        {
            const float pad = 20f; // lề trong của ô: chữ, thanh tiến trình không chạm viền đen
            var root = UiFactory.Rect(game.DisplayName + "Card", parent);
            var result = new GameCard { Game = game, Root = root.gameObject, ColorIndex = index };

            var play = Ui.Button("Play", root, "", () => _launcher.StartDaily(game, _selected, _launcher.NextDailyIndex(game, _selected)),
                ColorRole.Surface, ColorRole.TextPrimary, 24);
            UiFactory.Stretch((RectTransform)play.transform);
            result.Tile = (Image)play.targetGraphic;
            play.GetComponent<ButtonPop>().Target = root; // cả thẻ nhún (chữ, con vật, viên thuốc đi theo, không bị méo)

            var mascot = Ui.GameMascot(game.Id, index);
            var right = pad;
            if (mascot != null)
            {
                // Bên phải thẻ: con vật ôm biểu tượng của trò (nhìn là biết chơi gì).
                // Chữ chỉ nằm ở nửa trái nên không bao giờ đè lên hình.
                right = 150;
                var art = UiFactory.Rect("Mascot", root);
                art.anchorMin = new Vector2(1, 0);
                art.anchorMax = new Vector2(1, 1);
                art.pivot = new Vector2(1, 0.5f);
                art.sizeDelta = new Vector2(140, -16);
                art.anchoredPosition = new Vector2(-8, 0);
                var image = art.gameObject.AddComponent<Image>();
                image.sprite = mascot;
                image.preserveAspect = true;
                image.raycastTarget = false;
                result.Mascot = image;
                art.gameObject.AddComponent<MascotBounce>(); // con vật trên thẻ nhún nhẹ, mỗi con một nhịp

            }

            var name = Ui.Label("Name", root, game.DisplayName, 38, ColorRole.TextPrimary, TextAnchor.UpperLeft, bold: true);
            UiFactory.Stretch(name.rectTransform, pad + 2, 12, right, 120);
            name.resizeTextForBestFit = true;
            name.resizeTextMinSize = 22;
            name.resizeTextMaxSize = Ui.FontSize(38);
            name.raycastTarget = false;
            result.Status = Ui.Label("Status", root, "", 23, ColorRole.TextSecondary, TextAnchor.UpperLeft);
            UiFactory.Stretch(result.Status.rectTransform, pad + 2, 62, right, 70);
            result.Status.resizeTextForBestFit = true;
            result.Status.resizeTextMinSize = 14;
            result.Status.resizeTextMaxSize = Ui.FontSize(23);
            result.Info = result.Status;
            if (game.InTraining)
            {
                // Chạm dòng "N màn ›" mở danh sách màn luyện tập của trò này; chạm chỗ khác trên thẻ là chơi đề hôm nay.
                var levels = result.Status.gameObject.AddComponent<Button>();
                levels.transition = Selectable.Transition.None;
                levels.onClick.AddListener(ButtonPop.Attach(levels).Play);
                levels.onClick.AddListener(() => Windows.Open<TrainingWindow>().ShowGame(game.Id));
                result.Status.gameObject.name = "Levels";
            }
            else result.Status.raycastTarget = false;

            // Số đề đã giải trong ngày: theme con vật là viên thuốc màu nhấn, theme khác là chữ to ở góc dưới trái.
            Transform countParent = root;
            if (mascot != null)
            {
                result.Pill = Ui.Panel("Pill", root, ColorRole.Accent);
                result.Pill.raycastTarget = false;
                var pill = result.Pill.rectTransform;
                pill.anchorMin = pill.anchorMax = pill.pivot = Vector2.zero;
                pill.sizeDelta = new Vector2(132, 46);
                pill.anchoredPosition = new Vector2(pad, 18);
                countParent = pill;
            }
            result.Count = Ui.Label("Count", countParent, "", 26, ColorRole.TextPrimary, mascot != null ? TextAnchor.MiddleCenter : TextAnchor.LowerLeft, bold: true);
            if (mascot != null) UiFactory.Stretch(result.Count.rectTransform, 8, 2, 8, 0);
            else UiFactory.Stretch(result.Count.rectTransform, pad + 2, 120, 130, 16);
            result.Count.resizeTextForBestFit = true;
            result.Count.resizeTextMinSize = 14;
            result.Count.resizeTextMaxSize = Ui.FontSize(26);
            result.Count.raycastTarget = false;

            // Nhãn hành động góc dưới phải.
            result.PlayLabel = play.GetComponentInChildren<Text>();
            result.PlayLabel.alignment = TextAnchor.LowerRight;
            result.PlayLabel.resizeTextForBestFit = true;
            result.PlayLabel.resizeTextMinSize = 14;
            result.PlayLabel.resizeTextMaxSize = Ui.FontSize(25);
            UiFactory.Stretch(result.PlayLabel.rectTransform, 150, 120, pad, 16);
            return result;
        }

        protected override void OnShow()
        {
            // Sang ngày mới khi app vẫn mở: đưa lựa chọn về hôm nay nếu ngày đã chọn rơi khỏi dải 7 ngày.
            var today = _time.Today;
            if (_selected.Value == 0 || _selected.CompareTo(today) > 0 || _selected.CompareTo(today.AddDays(-6)) < 0)
                _selected = today;
            Refresh();
            PlayIntro();
        }

        private void Refresh()
        {
            var today = _time.Today;
            _date.text = $"{WeekdayLong[(int)today.DayOfWeek]}, {today.ToDisplayString()}";
            // Chỉ các trò đã chọn mới tính vào chuỗi "giải hết" và mới hiện thẻ.
            var gameIds = _selection.SelectedIds;
            var streak = _progress.CurrentAllGamesStreak(gameIds);
            _streakValue.text = Loc.F("Chuỗi {0}", streak);
            _motion.SetStreakActive(streak > 0);
            if (_lastStreak >= 0 && streak > _lastStreak) Punch.Play(_motion.Streak, 0.3f, 0.4f, 0.5f); // chuỗi vừa tăng: chip nảy mạnh
            _lastStreak = streak;
            _streakCaption.text = Loc.F("ngày liên tiếp giải hết {0} trò", gameIds.Count);
            _achievementsSub.text = $"{_achievements.UnlockedCount}/{_achievements.All.Count}";

            for (var i = 0; i < 7; i++)
            {
                var date = today.AddDays(-(6 - i));
                var complete = _progress.IsDayComplete(gameIds, date);
                var cell = _days[i];
                cell.Number.text = date.ToDateTime().Day.ToString();
                cell.Weekday.text = date == today ? Loc.T("Hôm nay") : WeekdayShort[(int)date.DayOfWeek];
                cell.Marker.gameObject.SetActive(date == _selected);
                Ui.SetRole(cell.Background, complete ? ColorRole.Accent : ColorRole.SurfaceAlt);
                Ui.SetRole(cell.Number, complete ? ColorRole.AccentText : ColorRole.TextPrimary);
                Ui.SetRole(cell.Weekday, complete ? ColorRole.AccentText : ColorRole.TextSecondary);
                Ui.SetRole(cell.Marker, complete ? ColorRole.AccentText : ColorRole.TextPrimary);
            }

            _streakCaption.text = _selected == today
                ? Loc.F("Đề hôm nay · giải hết {0} trò để giữ chuỗi", gameIds.Count)
                : Loc.F("Đề ngày {0}", _selected.ToDisplayString());
            foreach (var card in _cards)
            {
                var game = card.Game;
                card.Root.SetActive(_selection.IsSelected(game.Id));
                var next = _launcher.NextDailyIndex(game, _selected);
                var solvedCount = _progress.DailySolvedCount(game.Id, _selected, game.DailyPuzzles);
                var allDone = solvedCount >= game.DailyPuzzles;

                // Mỗi trò một màu nền tươi riêng; giải hết đề trong ngày thì ô chuyển màu nhấn.
                card.Tile.color = allDone ? Ui.Theme.Get(ColorRole.Accent) : Color.Lerp(Ui.Theme.Region(card.ColorIndex), Color.white, 0.12f);
                var ink = allDone ? ColorRole.AccentText : ColorRole.TextPrimary;
                Ui.SetRole(card.Root.transform.Find("Name").GetComponent<Text>(), ink);
                Ui.SetRole(card.Status, allDone ? ColorRole.AccentText : ColorRole.TextSecondary);
                Ui.SetRole(card.PlayLabel, allDone ? ColorRole.AccentText : ColorRole.AccentInk);

                card.Count.text = Loc.F("Đã giải {0}/{1}", solvedCount, game.DailyPuzzles);
                Ui.SetRole(card.Count, ink);
                if (card.Mascot != null)
                {
                    card.Tile.color = Ui.Theme.Get(ColorRole.Surface);
                    Ui.SetRole(card.Root.transform.Find("Name").GetComponent<Text>(), ColorRole.TextPrimary);
                    Ui.SetRole(card.Status, ColorRole.TextSecondary);
                    Ui.SetRole(card.Count, ColorRole.AccentText);
                    Ui.SetRole(card.Pill, allDone ? ColorRole.Success : ColorRole.Accent);
                    card.Count.text = allDone ? Loc.T("Đã xong") : Loc.F("{0}/{1} đề", solvedCount, game.DailyPuzzles);
                }

                var request = LevelRequest.Daily(_selected, next, game.DailyTier(next));
                var inProgress = _saves.TryLoad(game.Id, request, out var saved);
                if (allDone)
                {
                    card.Status.text = Loc.T("Đã xong hôm nay");
                    card.PlayLabel.text = Loc.T("Chơi lại ›");
                }
                else if (inProgress)
                {
                    card.Status.text = Loc.T("Đang dở · ") + UiFactory.FormatTime(saved.Elapsed);
                    card.PlayLabel.text = Loc.T("Chơi tiếp ›");
                }
                else if (solvedCount > 0)
                {
                    card.Status.text = Loc.F("Đã giải {0} đề", solvedCount);
                    card.PlayLabel.text = Loc.T("Chơi tiếp ›");
                }
                else
                {
                    var size = game.SizeFor(_selected);
                    card.Status.text = Loc.F("Lưới {0}×{1}", size, size);
                    card.PlayLabel.text = Loc.T("Chơi ›");
                }
                if (card.Mascot != null) card.PlayLabel.text = ""; // theme con vật: cả thẻ là nút chơi, không cần nhãn
                if (game.InTraining)
                {
                    // Dòng phụ luôn là tổng số màn luyện tập (hàng trăm màn mỗi trò), không chỉ 4 đề trong ngày.
                    card.Status.text = Loc.F("{0} màn ›", game.TrainingTiers.Sum(t => t.Stages));
                    Ui.SetRole(card.Status, card.Mascot != null ? ColorRole.Accent : allDone ? ColorRole.AccentText : ColorRole.AccentInk);
                }
            }
        }

        /// <summary>
        /// Lần đầu: cả màn hiện lần lượt từ trên xuống (hàng tiêu đề → ngày → chế độ → thẻ trò), logo nhún theo sóng.
        /// Các lần sau (quay về từ màn khác): chỉ các thẻ trò nảy nhanh một lượt.
        /// </summary>
        private void PlayIntro()
        {
            var items = new List<(RectTransform, float)>();
            if (!_introPlayed)
            {
                items.Add(LobbyMotion.Row(_header));
                items.Add(LobbyMotion.Row(_date));
                items.AddRange(_days.Select(d => LobbyMotion.Tile(d.Background)));
                items.AddRange(_modeTiles.Select(LobbyMotion.Tile));
                items.Add(LobbyMotion.Row(_streakCaption));
            }
            items.AddRange(_cards.Select(c => LobbyMotion.Tile(c.Root.transform)));
            if (_introPlayed) _motion.PlayIntro(items.Select(i => (i.Item1, 0.88f)), 0.02f, 0.26f);
            else
            {
                _motion.PlayIntro(items);
                _motion.Wave(0.35f);
            }
            _introPlayed = true;
        }

        /// <summary>Đổi ngày: các thẻ trò nhún lần lượt như làn sóng (nội dung vừa đổi theo ngày mới).</summary>
        private void RippleCards()
        {
            var k = 0;
            foreach (var card in _cards)
                if (card.Root.activeSelf) _motion.Bump(card.Root.transform, 0.07f, k++ * 0.035f);
        }

        private void OnDestroy()
        {
            _solvedSubscription?.Dispose();
            _selectionSubscription?.Dispose();
        }
    }
}
