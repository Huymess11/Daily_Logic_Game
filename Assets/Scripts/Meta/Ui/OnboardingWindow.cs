using System;
using System.Collections.Generic;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Selection;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Danh sách bật/tắt các trò cho đề hằng ngày. Dùng chung cho màn chào lần đầu và popup trong Cài đặt.
    /// </summary>
    public static class GameSelectionView
    {
        /// <summary>Dựng các hàng chọn trò vào <paramref name="parent"/>; trả về hàm làm mới trạng thái.</summary>
        public static Action Build(UiFactory ui, Transform parent, SelectionFacade selection, IReadOnlyList<IPuzzleGame> games)
        {
            var rows = new List<(IPuzzleGame game, Button button, Text state, Text name)>();
            Text warning = null;

            void Refresh()
            {
                foreach (var (game, button, state, name) in rows)
                {
                    var on = selection.IsSelected(game.Id);
                    ui.SetRole(button.targetGraphic, on ? ColorRole.Accent : ColorRole.SurfaceAlt);
                    ui.SetRole(name, on ? ColorRole.AccentText : ColorRole.TextPrimary);
                    ui.SetRole(state, on ? ColorRole.AccentText : ColorRole.TextSecondary);
                    state.text = on ? Loc.T("Đã chọn") : Loc.T("Chưa chọn");
                }
            }

            foreach (var game in games)
            {
                var row = ui.Button("GameToggle", parent, "", () =>
                {
                    warning.enabled = !selection.Toggle(game.Id);
                    Refresh();
                }, ColorRole.SurfaceAlt, ColorRole.TextPrimary, 44);
                ui.Size(row, 130);
                var name = row.GetComponentInChildren<Text>();
                name.text = game.DisplayName;
                name.alignment = TextAnchor.MiddleLeft;
                UiFactory.Stretch(name.rectTransform, 48, 0, 300, 0);
                var state = ui.Label("State", row.transform, "", 32, ColorRole.TextSecondary, TextAnchor.MiddleRight, bold: true);
                UiFactory.Stretch(state.rectTransform, 300, 0, 48, 0);
                rows.Add((game, row, state, name));
            }

            warning = ui.Label("Warning", parent, Loc.T("Cần giữ ít nhất một trò."), 30, ColorRole.Error, TextAnchor.MiddleLeft);
            ui.Size(warning, 50);
            warning.enabled = false;

            Refresh();
            return Refresh;
        }
    }

    /// <summary>
    /// Màn chào lần đầu (tương ứng OnboardingWindow trong bản phân tích): giới thiệu, chọn trò, sẵn sàng.
    /// Mở đè lên màn hình chính; xong thì đóng lại và không hiện nữa.
    /// </summary>
    public sealed class OnboardingWindow : UiWindow
    {
        private SelectionFacade _selection;
        private IReadOnlyList<IPuzzleGame> _games;
        private readonly List<GameObject> _pages = new();
        private Text _nextLabel;
        private int _page;
        private Action _refreshSelection;

        [Inject]
        public void Construct(SelectionFacade selection, IReadOnlyList<IPuzzleGame> games)
        {
            _selection = selection;
            _games = games;
        }

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);

            // Trang 1: chào mừng
            var welcome = Page();
            var logoSlot = UiFactory.Rect("LogoSlot", welcome);
            Ui.Size(logoSlot, 220);
            var logo = GameLogo.Build(logoSlot, 220).Root;
            logo.anchorMin = logo.anchorMax = logo.pivot = new Vector2(0f, 0.5f);
            logo.anchoredPosition = new Vector2(-12f, 0f); // tờ lịch có lề trong suốt, kéo sát lề chữ
            Ui.Size(Ui.Label("Title", welcome, GameLogo.Wordmark(Ui.Theme.Get(ColorRole.Accent)), 88, ColorRole.TextPrimary,
                TextAnchor.MiddleLeft, bold: true), 130);
            Ui.Size(Ui.Label("Text", welcome,
                Loc.T("Mỗi ngày một bộ câu đố logic mới. Không cần đoán: mọi đề đều giải được bằng suy luận."),
                40, ColorRole.TextSecondary, TextAnchor.UpperLeft), 160);
            foreach (var game in _games)
            {
                var card = Ui.Panel(game.Id, welcome, ColorRole.Surface);
                Ui.Size(card, 170);
                var name = Ui.Label("Name", card.transform, game.DisplayName, 44, ColorRole.TextPrimary, TextAnchor.UpperLeft, bold: true);
                UiFactory.Stretch(name.rectTransform, 40, 28, 40, 110);
                var summary = Ui.Label("Summary", card.transform, game.Summary, 28, ColorRole.TextSecondary, TextAnchor.UpperLeft);
                UiFactory.Stretch(summary.rectTransform, 40, 86, 40, 16);
            }

            // Trang 2: chọn trò
            var choose = Page();
            Ui.Size(Ui.Label("Title", choose, Loc.T("Chọn trò hằng ngày"), 64, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true), 110);
            Ui.Size(Ui.Label("Text", choose,
                Loc.T("Màn hình chính chỉ hiện những trò bạn chọn. Có thể đổi bất cứ lúc nào trong Cài đặt."),
                36, ColorRole.TextSecondary, TextAnchor.UpperLeft), 120);
            _refreshSelection = GameSelectionView.Build(Ui, choose, _selection, _games);

            // Trang 3: sẵn sàng
            var ready = Page();
            Ui.Size(Ui.Label("Title", ready, Loc.T("Sẵn sàng!"), 72, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true), 120);
            Ui.Size(Ui.Label("Text", ready,
                Loc.T("Giải hết các trò đã chọn trong ngày để giữ chuỗi ngày. Lần đầu chơi mỗi trò sẽ có hướng dẫn ngắn, và nút Gợi ý luôn giải thích từng bước suy luận."),
                40, ColorRole.TextSecondary, TextAnchor.UpperLeft), 320);

            var next = Ui.Button("Next", Root, "", Next, fontSize: 46);
            var rt = (RectTransform)next.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(-112, 140);
            rt.anchoredPosition = new Vector2(0, 100);
            _nextLabel = next.GetComponentInChildren<Text>();
        }

        private RectTransform Page()
        {
            var content = Ui.ScrollContent(Root, 140, new RectOffset(64, 64, 20, 40), 28);
            var viewport = (RectTransform)content.parent;
            viewport.offsetMin = new Vector2(viewport.offsetMin.x, 270); // chừa chỗ cho nút Tiếp ở đáy
            _pages.Add(viewport.gameObject);
            return content;
        }

        protected override void OnShow()
        {
            _page = 0;
            _refreshSelection?.Invoke();
            ShowPage();
        }

        private void Next()
        {
            if (_page < _pages.Count - 1)
            {
                _page++;
                ShowPage();
                return;
            }
            _selection.CompleteOnboarding();
            Windows.Back();
        }

        private void ShowPage()
        {
            for (var i = 0; i < _pages.Count; i++) _pages[i].SetActive(i == _page);
            _nextLabel.text = _page < _pages.Count - 1 ? Loc.T("Tiếp") : Loc.T("Bắt đầu");
        }
    }

    /// <summary>Popup chọn trò hằng ngày, mở từ Cài đặt.</summary>
    public sealed class SelectionWindow : UiWindow
    {
        private SelectionFacade _selection;
        private IReadOnlyList<IPuzzleGame> _games;
        private Action _refresh;

        public override bool IsPopup => true;

        [Inject]
        public void Construct(SelectionFacade selection, IReadOnlyList<IPuzzleGame> games)
        {
            _selection = selection;
            _games = games;
        }

        protected override void Build()
        {
            Ui.Dim(Root);
            var card = Ui.Panel("Card", Root, ColorRole.Surface);
            card.rectTransform.sizeDelta = new Vector2(920, 900);
            UiFactory.Vertical(card.gameObject, 22, new RectOffset(56, 56, 64, 56));
            UiFactory.FitHeight(card);

            Ui.Size(Ui.Label("Title", card.transform, Loc.T("Chọn trò hằng ngày"), 56, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true), 90);
            _refresh = GameSelectionView.Build(Ui, card.transform, _selection, _games);
            Ui.Size(Ui.Button("Done", card.transform, Loc.T("Xong"), () => Windows.Back(), fontSize: 44), 124);
        }

        protected override void OnShow() => _refresh?.Invoke();
    }
}
