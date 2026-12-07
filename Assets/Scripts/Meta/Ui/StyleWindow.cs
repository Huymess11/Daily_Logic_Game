using DailyLogic.App;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Chọn kiểu giao diện. Mỗi thẻ được vẽ bằng chính màu và độ bo góc của kiểu đó
    /// (theo chế độ sáng/tối hiện tại) để xem trước trước khi chọn.
    /// </summary>
    public sealed class StyleWindow : UiWindow
    {
        private RectTransform _list;
        private Text _darkLabel;

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);

            var top = UiFactory.Rect("TopBar", Root);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-96, 130);
            top.anchoredPosition = new Vector2(0, -90);
            var back = Ui.Button("Back", top, Loc.T("Trở về"), () => Windows.Back(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 36);
            var rt = (RectTransform)back.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0.22f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            UiFactory.Stretch(Ui.Label("Title", top, Loc.T("Kiểu giao diện"), 56, ColorRole.TextPrimary, bold: true).rectTransform);

            _list = Ui.ScrollContent(Root, 250, new RectOffset(56, 56, 10, 80), 28);

            var dark = Ui.Button("DarkToggle", _list, "", () => Ui.Theme.Toggle(), ColorRole.Surface, ColorRole.TextPrimary, 40);
            Ui.Size(dark, 130);
            _darkLabel = dark.GetComponentInChildren<Text>();
            _darkLabel.alignment = TextAnchor.MiddleLeft;
            UiFactory.Stretch(_darkLabel.rectTransform, 48, 0, 48, 0);
            Ui.Size(Ui.Label("Hint", _list, Loc.T("Chạm một kiểu để áp dụng. Màu bàn chơi, nút và độ bo góc đều đổi theo."),
                30, ColorRole.TextSecondary, TextAnchor.MiddleLeft), 90);

            // Thẻ xem trước dùng màu cố định của từng kiểu, nên dựng lại khi đổi sáng/tối.
            Ui.Theme.IsDark.Subscribe(on =>
            {
                _darkLabel.text = Loc.F("Giao diện tối: {0}", on ? Loc.T("Bật") : Loc.T("Tắt"));
                if (gameObject.activeInHierarchy) Rebuild();
            });
        }

        protected override void OnShow() => Rebuild();

        private void Rebuild()
        {
            // Hai phần tử đầu là nút sáng/tối và dòng hướng dẫn.
            for (var i = _list.childCount - 1; i >= 2; i--) Destroy(_list.GetChild(i).gameObject);
            foreach (var style in UiStyles.All) BuildCard(style);
        }

        private void BuildCard(UiStyle style)
        {
            var dark = Ui.Theme.IsDark.Value;
            Color C(ColorRole role) => ThemeService.Get(style, dark, role);
            var current = style.Id == Ui.Theme.Style.Id;
            var art = style.Art;

            // Nền thẻ: skin có giấy nền thì dùng giấy của nó, còn lại là màu nền bo góc.
            var paper = art.Paper(dark);
            var card = paper != null
                ? Tiled("Style_" + style.Id, _list, paper, Color.white)
                : Panel("Style_" + style.Id, _list, style, C(ColorRole.Background), style.CornerRadius);
            Ui.Size(card, 330);
            card.raycastTarget = true; // cả thẻ là nút chọn
            if (current)
            {
                var outline = card.gameObject.AddComponent<Outline>();
                outline.effectColor = Ui.Theme.Get(ColorRole.Accent);
                outline.effectDistance = new Vector2(6, -6);
            }
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = card;
            button.onClick.AddListener(ButtonPop.Attach(button).Play);
            button.onClick.AddListener(() => Apply(style));

            var surface = Panel("Surface", card.transform, style, C(ColorRole.Surface), style.CornerRadius, C(ColorRole.Border));
            UiFactory.Stretch(surface.rectTransform, 24, 24, 24, 24);

            var name = Label("Name", surface.transform, style, style.Name, 46, C(ColorRole.TextPrimary), TextAnchor.UpperLeft, true);
            UiFactory.Stretch(name.rectTransform, 36, 24, 280, 200);
            var description = Label("Description", surface.transform, style, style.Description, 30, C(ColorRole.TextSecondary), TextAnchor.UpperLeft);
            UiFactory.Stretch(description.rectTransform, 36, 92, 280, 140);
            description.horizontalOverflow = HorizontalWrapMode.Wrap;
            description.resizeTextForBestFit = true;
            description.resizeTextMinSize = 20;
            description.resizeTextMaxSize = description.fontSize;

            // Bàn chơi thu nhỏ bằng hình vẽ của chính skin đó: ô vùng, sao, chấm, dấu X.
            var tiles = UiFactory.Stretch(UiFactory.Rect("Tiles", surface.transform), 36, 160, 280, 36);
            var row = UiFactory.Horizontal(tiles.gameObject, 10);
            row.childForceExpandWidth = false;
            row.childAlignment = TextAnchor.MiddleLeft;
            for (var i = 0; i < 6; i++)
            {
                var tile = UiFactory.Rect("Tile", tiles).gameObject.AddComponent<Image>();
                tile.sprite = art.CellFill;
                tile.type = art.CellFill != null ? Image.Type.Tiled : Image.Type.Simple;
                tile.color = ThemeService.Region(style, dark, i);
                tile.raycastTarget = false;
                Ui.Size(tile, 80, 80);
                var symbolSprite = i switch { 1 => art.Cross, 2 => art.Star, 4 => art.Circle, 5 => art.Ring, _ => null };
                if (symbolSprite == null) continue;
                var symbol = UiFactory.Stretch(UiFactory.Rect("Symbol", tile.transform), 12, 12, 12, 12).gameObject.AddComponent<Image>();
                symbol.sprite = symbolSprite;
                symbol.color = C(i == 2 ? ColorRole.TextPrimary : i == 1 ? ColorRole.TextSecondary : i == 4 ? ColorRole.SymbolA : ColorRole.SymbolB);
                symbol.raycastTarget = false;
            }

            // Nút mẫu bằng màu nhấn và font của skin đó.
            var pill = Panel("Pill", surface.transform, style, C(ColorRole.Accent), style.CornerRadius, C(ColorRole.Border));
            var prt = pill.rectTransform;
            prt.anchorMin = prt.anchorMax = new Vector2(1, 0.5f);
            prt.pivot = new Vector2(1, 0.5f);
            prt.sizeDelta = new Vector2(220, 110);
            prt.anchoredPosition = new Vector2(-36, 0);
            var pillText = Label("Label", pill.transform, style, current ? Loc.T("Đang dùng") : Loc.T("Chọn"), 34,
                C(ColorRole.AccentText), TextAnchor.MiddleCenter, true);
            UiFactory.Stretch(pillText.rectTransform, 8, 0, 8, 0);
        }

        private void Apply(UiStyle style)
        {
            if (style.Id == Ui.Theme.Style.Id) return;
            Ui.Theme.SetStyle(style.Id);
            // Độ bo góc nằm trong sprite và mọi cửa sổ đã dựng sẵn, nên nạp lại từ scene Init để dựng lại UI.
            SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
        }

        // Các hình dưới đây dùng màu cố định của skin được xem trước, không theo skin đang dùng.

        private static Image Panel(string name, Transform parent, UiStyle style, Color color, int radius, Color? ink = null)
        {
            var image = UiFactory.Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = style.Art.Panel(radius);
            image.type = Image.Type.Sliced;
            image.color = color;
            image.raycastTarget = false;
            var outline = style.Art.PanelOutline(radius);
            if (outline != null && ink.HasValue)
            {
                var line = Tiled("Ink", image.transform, outline, ink.Value);
                UiFactory.Stretch(line.rectTransform);
                line.fillCenter = false;
                line.raycastTarget = false;
            }
            return image;
        }

        private static Image Tiled(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = UiFactory.Rect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Tiled;
            image.color = color;
            return image;
        }

        private static Text Label(string name, Transform parent, UiStyle style, string text, int size, Color color,
            TextAnchor anchor, bool bold = false)
        {
            var label = UiFactory.Rect(name, parent).gameObject.AddComponent<Text>();
            label.font = UiFactory.FontFor(style);
            label.text = text;
            label.fontSize = Mathf.RoundToInt(size * style.FontScale);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = anchor;
            label.color = color;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            return label;
        }
    }
}
