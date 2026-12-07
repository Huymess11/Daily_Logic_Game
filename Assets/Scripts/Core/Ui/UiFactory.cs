using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Dựng UI bằng code: panel bo góc, chữ, nút. Mọi màu đi qua ThemeService.
    /// Dựng bằng code giúp project không phụ thuộc prefab, dễ đọc khi học;
    /// khi làm game thật nên chuyển sang prefab để designer chỉnh được.
    /// </summary>
    public sealed class UiFactory
    {
        private readonly ThemeService _theme;
        private readonly FeedbackService _feedback;
        private Font _font;

        public UiFactory(ThemeService theme, FeedbackService feedback)
        {
            _theme = theme;
            _feedback = feedback;
        }

        public ThemeService Theme => _theme;

        public Font Font => _font ??= FontFor(_theme.Style);

        private SkinArt Art => _theme.Style.Art;

        /// <summary>Font của một skin (font riêng nằm trong Resources/Fonts; không có thì dùng font mặc định của Unity).</summary>
        public static Font FontFor(UiStyle style)
        {
            var font = style.FontResource != null ? Resources.Load<Font>(style.FontResource) : null;
            return font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        /// <summary>Cỡ chữ đã nhân hệ số của skin đang dùng.</summary>
        public int FontSize(int size) => Mathf.RoundToInt(size * _theme.Style.FontScale);

        /// <summary>Sprite bo góc của skin đang dùng, cắt 9 phần nên co giãn được mọi kích thước.</summary>
        public Sprite Rounded => Art.Panel(_theme.Style.CornerRadius);

        public static RectTransform Rect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        public static RectTransform Stretch(RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        public Image Panel(string name, Transform parent, ColorRole role, bool rounded = true)
        {
            var rt = Rect(name, parent);
            var image = rt.gameObject.AddComponent<Image>();
            if (rounded)
            {
                image.sprite = Rounded;
                image.type = Image.Type.Sliced;
                AddInkOutline(image.transform);
                image.gameObject.AddComponent<FitCorners>();
                if (Art.SoftShadow)
                {
                    var shadow = image.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0.08f, 0.1f, 0.14f, 0.32f);
                    shadow.effectDistance = new Vector2(0, -7);
                }
            }
            Themed(image, role);
            return image;
        }

        /// <summary>Viền vẽ tay của skin chủ đề (nếu có), nằm trên nền panel và dưới nội dung.</summary>
        private void AddInkOutline(Transform panel)
        {
            var sprite = Art.PanelOutline(_theme.Style.CornerRadius);
            if (sprite == null) return;
            var ink = Stretch(Rect("Ink", panel)).gameObject.AddComponent<Image>();
            ink.sprite = sprite;
            ink.type = Image.Type.Tiled;
            ink.fillCenter = false;
            ink.raycastTarget = false;
            // Panel có LayoutGroup (thẻ popup, hàng nút) không được tính viền là một phần tử con.
            ink.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            Themed(ink, ColorRole.Border);
        }

        /// <summary>
        /// Nền toàn màn hình của cửa sổ. Skin có giấy nền thì dùng giấy kẻ dòng lặp lại và đường lề,
        /// đổi giấy khi chuyển sáng/tối; skin phẳng thì là màu Background.
        /// </summary>
        public Image Background(Transform parent)
        {
            var art = Art;
            if (art.Paper(false) == null) return Panel("Background", parent, ColorRole.Background, rounded: false);

            var image = Rect("Background", parent).gameObject.AddComponent<Image>();
            image.type = Image.Type.Tiled;
            var margin = Rect("Margin", image.transform);
            margin.anchorMin = new Vector2(0, 0);
            margin.anchorMax = new Vector2(0, 1);
            margin.pivot = new Vector2(0, 0.5f);
            margin.sizeDelta = new Vector2(4, 0);
            margin.anchoredPosition = new Vector2(28, 0);
            var marginImage = margin.gameObject.AddComponent<Image>();
            marginImage.raycastTarget = false;
            image.gameObject.AddComponent<PaperBackground>().Bind(_theme, art, image, marginImage);
            if (art.PaperDrift != Vector2.zero) image.gameObject.AddComponent<DriftingBackground>().Speed = art.PaperDrift;
            return image;
        }

        /// <summary>Ô vùng màu trên bàn: skin chủ đề tô bằng kết cấu (ví dụ gạch bút chì), skin phẳng tô màu trơn.</summary>
        public void ApplyCellFill(Image cell)
        {
            cell.sprite = Art.CellFill;
            cell.type = cell.sprite != null && Art.CellFillTiled ? Image.Type.Tiled : SliceType(cell.sprite);
        }

        /// <summary>Ô đã tô của Pixel: skin chủ đề tô bằng nét đan chéo, skin phẳng tô màu trơn.</summary>
        public void ApplyFilledCell(Image cell, bool filled)
        {
            cell.sprite = filled ? Art.FilledCell : CellTile;
            cell.type = cell.sprite != null && Art.CellFillTiled ? Image.Type.Tiled : SliceType(cell.sprite);
        }

        public Text Label(string name, Transform parent, string text, int size, ColorRole role,
            TextAnchor anchor = TextAnchor.MiddleCenter, bool bold = false)
        {
            var rt = Rect(name, parent);
            var label = rt.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = FontSize(size);
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.alignment = anchor;
            label.raycastTarget = false;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            Themed(label, role);
            return label;
        }

        public Button Button(string name, Transform parent, string text, UnityAction onClick,
            ColorRole background = ColorRole.Accent, ColorRole foreground = ColorRole.AccentText, int fontSize = 40)
        {
            var image = Panel(name, parent, background);
            var button = image.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            // Hiệu ứng nhấn chạy trước hành động: hành động có thể ẩn cả cửa sổ chứa nút.
            var pop = ButtonPop.Attach(button);
            button.onClick.AddListener(pop.Play);
            button.onClick.AddListener(() => _feedback.Play(FeedbackEvent.Button));
            button.onClick.AddListener(onClick);
            var label = Label("Label", image.transform, text, fontSize, foreground, bold: true);
            Stretch(label.rectTransform, 16, 0, 16, 0);
            return button;
        }

        public LayoutElement Size(Component c, float height = -1, float width = -1, float flexibleWidth = -1)
        {
            if (!c.TryGetComponent<LayoutElement>(out var le)) le = c.gameObject.AddComponent<LayoutElement>();
            if (height >= 0)
            {
                le.preferredHeight = le.minHeight = height;
                le.flexibleHeight = 0;
            }
            if (width >= 0) le.preferredWidth = le.minWidth = width;
            if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
            return le;
        }

        public static VerticalLayoutGroup Vertical(GameObject go, float spacing, RectOffset padding = null,
            TextAnchor align = TextAnchor.UpperCenter)
        {
            var group = go.AddComponent<VerticalLayoutGroup>();
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset();
            group.childAlignment = align;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            return group;
        }

        public static HorizontalLayoutGroup Horizontal(GameObject go, float spacing, RectOffset padding = null)
        {
            var group = go.AddComponent<HorizontalLayoutGroup>();
            group.spacing = spacing;
            group.padding = padding ?? new RectOffset();
            group.childAlignment = TextAnchor.MiddleCenter;
            group.childControlWidth = group.childControlHeight = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = true;
            return group;
        }

        public void Themed(Graphic graphic, ColorRole role) =>
            graphic.gameObject.AddComponent<ThemedGraphic>().Bind(_theme, role, graphic);

        /// <summary>Đổi vai trò màu của một Graphic đã gắn theme (ví dụ ô ngày chuyển sang "đã giải").</summary>
        public void SetRole(Graphic graphic, ColorRole role)
        {
            if (graphic.TryGetComponent<ThemedGraphic>(out var themed)) themed.Bind(_theme, role, graphic);
            else Themed(graphic, role);
        }

        /// <summary>
        /// Vùng cuộn dọc chiếm phần dưới của <paramref name="parent"/> (chừa <paramref name="top"/> px phía trên).
        /// Trả về content có VerticalLayoutGroup; con thêm vào sẽ tự xếp dọc và vùng cuộn tự dài theo.
        /// </summary>
        public RectTransform ScrollContent(Transform parent, float top, RectOffset padding, float spacing)
        {
            var viewport = Stretch(Rect("Scroll", parent), 0, top, 0, 0);
            viewport.gameObject.AddComponent<RectMask2D>();
            viewport.gameObject.AddComponent<Image>().color = Color.clear;

            var content = Rect("Content", viewport);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.sizeDelta = Vector2.zero;
            Vertical(content.gameObject, spacing, padding);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.horizontal = false;
            return content;
        }

        /// <summary>Thẻ popup tự co theo nội dung (không để thừa khoảng trống).</summary>
        public static void FitHeight(Component card) =>
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        /// <summary>Lớp phủ tối phía sau popup; chặn chạm xuống cửa sổ bên dưới.</summary>
        public Image Dim(Transform parent)
        {
            var image = Stretch(Rect("Dim", parent)).gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0.55f);
            return image;
        }

        /// <summary>Ký hiệu trên bàn chơi, vẽ theo skin đang dùng.</summary>
        public Sprite Star => Art.Star;

        /// <summary>Ngôi sao vẽ sẵn màu của skin (null nếu skin không có).</summary>
        public Sprite StarIcon => Art.StarIcon;

        /// <summary>Sprite có viền 9 phần thì vẽ Sliced (không méo góc), không thì Simple.</summary>
        public static Image.Type SliceType(Sprite sprite) =>
            sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;

        /// <summary>Viên gạch nền vẽ tay dùng chung cho ô của mọi trò (null nếu skin dùng ô phẳng).</summary>
        public Sprite CellTile => Art.CellFillTiled ? null : Art.CellFill;

        /// <summary>Đặt nền một ô: gạch vẽ tay của skin nếu có, không thì <paramref name="fallback"/>.</summary>
        public void ApplyCellTile(Image cell, Sprite fallback = null, Image.Type fallbackType = Image.Type.Simple)
        {
            var tile = CellTile;
            cell.sprite = tile != null ? tile : fallback;
            cell.type = tile != null ? SliceType(tile) : fallbackType;
        }

        /// <summary>Theme có hình riêng cho bàn chơi (đảo, ống, đá quý...).</summary>
        public bool GameArt => Art.UsesGameArt;

        /// <summary>Con vật của theme cho thẻ trò thứ <paramref name="index"/> (null nếu theme không có con vật).</summary>
        public Sprite Mascot(int index) => Art.Mascot(index);

        public Sprite GameMascot(string gameId, int index) => Art.GameMascot(gameId, index);

        public Sprite MascotPeek => Art.MascotPeek;

        /// <summary>Ảnh vẽ tay của skin theo tên (null nếu skin dùng hình phẳng).</summary>
        public Sprite Picture(string name) => Art.Picture(name);

        public Sprite Cross => Art.Cross;

        public Sprite Circle => Art.Circle;

        public Sprite Ring => Art.Ring;

        public static string FormatTime(float seconds)
        {
            var t = TimeSpan.FromSeconds(Mathf.Max(0, seconds));
            return t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss");
        }
    }

    /// <summary>Giấy nền của skin chủ đề: đổi giấy sáng/bảng đen khi chuyển chế độ tối.</summary>
    public sealed class PaperBackground : MonoBehaviour
    {
        private System.IDisposable _subscription;

        public void Bind(ThemeService theme, SkinArt art, Image paper, Image margin)
        {
            _subscription = theme.IsDark.Subscribe(dark =>
            {
                paper.sprite = art.Paper(dark);
                paper.color = Color.white;
                if (paper.sprite != null && art.PaperTileSize > 0f)
                    paper.pixelsPerUnitMultiplier = paper.sprite.rect.width / art.PaperTileSize;
                margin.color = art.MarginColor(dark);
            });
        }

        private void OnDestroy() => _subscription?.Dispose();
    }

    /// <summary>
    /// Nền lặp trôi chéo liên tục: khung ảnh rộng hơn màn hình một mảng lặp mỗi phía và dịch dần,
    /// dịch đủ một mảng thì quay về (ảnh lặp nên không thấy chỗ nối). Mọi cửa sổ dùng chung đồng hồ
    /// nên chuyển màn hình nền không bị giật.
    /// </summary>
    public sealed class DriftingBackground : MonoBehaviour
    {
        public Vector2 Speed;
        private Image _image;
        private RectTransform _rt;

        private void Awake()
        {
            _image = GetComponent<Image>();
            _rt = (RectTransform)transform;
            _rt.anchorMin = Vector2.zero;
            _rt.anchorMax = Vector2.one;
        }

        private void LateUpdate()
        {
            if (_image.sprite == null || _image.pixelsPerUnit <= 0f) return;
            var tile = _image.sprite.rect.width / _image.pixelsPerUnit;
            if (tile < 1f) return;
            var dx = Mathf.Repeat(Time.unscaledTime * Speed.x, tile);
            var dy = Mathf.Repeat(Time.unscaledTime * Speed.y, tile);
            _rt.offsetMin = new Vector2(-tile + dx, -tile + dy);
            _rt.offsetMax = new Vector2(tile + dx, tile + dy);
        }
    }

    /// <summary>Hiệu ứng nhún khi nhấn nút; nếu nút bị ẩn giữa chừng thì trả lại kích thước gốc.</summary>
    /// <summary>
    /// Nút nhún dẻo kiểu lò xo: ấn xuống thì bẹp xuống (ngang ra, thấp lại), thả ra thì bật vọt lên rồi rung nảy về cũ.
    /// Không đổi màu khi ấn (chỉ nút bị khóa mới mờ xám). Lúc đứng yên không đụng tới scale nên không giành với hiệu ứng khác.
    /// </summary>
    public sealed class ButtonPop : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerEnterHandler
    {
        private static readonly Vector2 Squash = new(1.06f, 0.86f);
        private Selectable _selectable;
        private Vector2 _scale = Vector2.one, _velocity;
        private bool _held, _inside, _active;
        private readonly System.Collections.Generic.List<Transform> _contents = new();
        private Transform _target;

        /// <summary>Khung được nhún: mặc định là chính nút; thẻ có nội dung nằm cạnh nút (thẻ trò ở trang chủ) thì nhún cả thẻ.</summary>
        public Transform Target
        {
            get => _target != null ? _target : transform;
            set => _target = value;
        }

        /// <summary>
        /// Nội dung bên trong (chữ, hình, con vật, viên thuốc...) được bù tỉ lệ để giữ đúng hình dạng khi khung nhún;
        /// riêng nền / viền của khung (ảnh cắt 9 phần, lớp viền mực) co giãn theo khung.
        /// </summary>
        private void CollectContents()
        {
            _contents.Clear();
            foreach (Transform child in Target)
            {
                if (child.name is "Ink" or "InkRing" or "GridEdge") continue;
                if (child.TryGetComponent(out Image image) && image.type is Image.Type.Sliced or Image.Type.Tiled
                    && child is RectTransform { anchorMin: { x: 0f, y: 0f }, anchorMax: { x: 1f, y: 1f } }) continue;
                _contents.Add(child);
            }
        }

        private void ApplyToContents(Vector2 scale)
        {
            // Nội dung chỉ to nhỏ đều (không méo): tỉ lệ thật = căn bậc hai diện tích của khung.
            var k = Mathf.Sqrt(Mathf.Max(0.01f, scale.x * scale.y));
            var fix = new Vector2(k / scale.x, k / scale.y);
            foreach (var c in _contents)
            {
                if (c == null) continue;
                if (c.TryGetComponent(out MascotBounce bounce)) bounce.Compensate = fix;
                else c.localScale = new Vector3(fix.x, fix.y, 1f);
            }
        }

        public static ButtonPop Attach(Selectable selectable)
        {
            if (!selectable.TryGetComponent(out ButtonPop pop)) pop = selectable.gameObject.AddComponent<ButtonPop>();
            pop._selectable = selectable;
            // Bỏ tô tối khi ấn / rê chuột; giữ màu mờ khi nút bị khóa.
            var colors = selectable.colors;
            colors.highlightedColor = colors.pressedColor = colors.selectedColor = colors.normalColor;
            selectable.colors = colors;
            return pop;
        }

        private bool Usable => _selectable == null || _selectable.IsInteractable();

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!Usable || eventData.button != PointerEventData.InputButton.Left) return;
            if (!_active) CollectContents();
            _held = _inside = _active = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (!_held) return;
            _held = false;
            Kick(); // thả tay: bật vọt lên
        }

        public void OnPointerExit(PointerEventData eventData) => _inside = false;
        public void OnPointerEnter(PointerEventData eventData) => _inside = _held;

        /// <summary>Gọi khi bấm (onClick) hoặc từ code: nút nảy lên một cái.</summary>
        public void Play()
        {
            if (_held || _active) return; // đã nảy khi thả tay
            Kick();
        }

        private void Kick()
        {
            if (!isActiveAndEnabled) return;
            if (!_active) CollectContents();
            _active = true;
            _velocity += new Vector2(-1.6f, 3.2f);
            // con vật trên thẻ nhảy cẫng theo cú bật của nút
            foreach (var c in _contents)
                if (c != null && c.TryGetComponent(out MascotBounce bounce)) bounce.Hop(34f, 1, 0.38f);
        }

        private void Update()
        {
            if (!_active) return;
            var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            var target = _held && _inside ? Squash : Vector2.one;
            // lò xo tắt dần: cứng vừa, giảm chấn ít để rung nảy vài nhịp
            const float stiffness = 520f, damping = 13f;
            for (var i = 0; i < 2; i++)
            {
                var step = dt / 2f;
                _velocity += ((target - _scale) * stiffness - _velocity * damping) * step;
                _scale += _velocity * step;
            }
            Target.localScale = new Vector3(_scale.x, _scale.y, 1f);
            ApplyToContents(_scale);
            if (!_held && (_scale - Vector2.one).sqrMagnitude < 1e-6f && _velocity.sqrMagnitude < 1e-4f)
            {
                _active = false;
                _scale = Vector2.one;
                _velocity = Vector2.zero;
                Target.localScale = Vector3.one;
                ApplyToContents(Vector2.one);
            }
        }

        private void OnDisable()
        {
            _held = _active = false;
            _scale = Vector2.one;
            _velocity = Vector2.zero;
            Target.localScale = Vector3.one;
            ApplyToContents(Vector2.one);
        }
    }

    /// <summary>
    /// Khung bo góc nhỏ hơn hai lần bán kính góc (viên thuốc thấp, nút nhỏ) thì thu góc lại cho vừa,
    /// áp cùng tỉ lệ cho nền và viền mực con để viền không bị chồng góc, méo.
    /// </summary>
    public sealed class FitCorners : MonoBehaviour
    {
        private Image _image, _ink;
        private Vector2 _size;
        private Sprite _sprite, _inkSprite;

        private void OnEnable()
        {
            _image = GetComponent<Image>();
            var ink = transform.Find("Ink");
            _ink = ink != null ? ink.GetComponent<Image>() : null;
            _sprite = null;
            Refresh();
        }

        private void OnRectTransformDimensionsChange() => Refresh();
        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            if (_image == null) return;
            var size = ((RectTransform)transform).rect.size;
            var inkSprite = _ink != null ? _ink.sprite : null;
            if (size == _size && _image.sprite == _sprite && inkSprite == _inkSprite) return;
            _size = size;
            _sprite = _image.sprite;
            _inkSprite = inkSprite;
            Fit(_image, size);
            if (_ink != null) Fit(_ink, size);
        }

        private static void Fit(Image image, Vector2 size)
        {
            var sprite = image.sprite;
            if (sprite == null || size.x <= 0f || size.y <= 0f) return;
            var b = sprite.border;
            var scale = (image.canvas != null ? image.canvas.referencePixelsPerUnit : 100f) / sprite.pixelsPerUnit;
            var need = Mathf.Max((b.x + b.z) * scale / size.x, (b.y + b.w) * scale / size.y);
            var m = Mathf.Max(1f, need);
            if (!Mathf.Approximately(image.pixelsPerUnitMultiplier, m)) image.pixelsPerUnitMultiplier = m;
        }
    }
}
