using System;
using DailyLogic.Core.Storage;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>Vai trò của một màu. UI chỉ biết vai trò, không biết giá trị màu cụ thể.</summary>
    public enum ColorRole
    {
        Background,
        Surface,
        SurfaceAlt,
        TextPrimary,
        TextSecondary,
        Accent,
        AccentText,
        Border,
        Error,
        Success,
        SymbolA,
        SymbolB,
        /// <summary>Chữ/số cần nổi bật (chuỗi ngày, thời gian, tiêu đề gợi ý). Skin phẳng dùng chính màu nhấn;
        /// skin có màu nhấn là bút dạ quang thì chữ nhấn là mực đậm để đọc được.</summary>
        AccentInk,
    }

    [Serializable]
    public sealed class ThemeSettings
    {
        public bool IsDark;
        public string StyleId = UiStyles.DefaultId;
    }

    /// <summary>
    /// Theme sáng/tối trên nền một kiểu giao diện (<see cref="UiStyle"/>). Mỗi ColorRole có giá trị sáng và tối;
    /// đổi sáng/tối thì mọi ThemedGraphic tự đổi màu. Đổi kiểu giao diện thì app nạp lại từ scene Init,
    /// vì độ bo góc nằm trong sprite đã tạo sẵn.
    /// </summary>
    public sealed class ThemeService
    {
        private const string StorageKey = "theme";

        private readonly IStorage _storage;
        private readonly ThemeSettings _settings;

        public ObservableProperty<bool> IsDark { get; }

        public UiStyle Style { get; private set; }

        public ThemeService(IStorage storage)
        {
            _storage = storage;
            _settings = _storage.Load<ThemeSettings>(StorageKey);
            Style = UiStyles.Find(_settings.StyleId);
            Loc.SetSkinText(Style.CopyResource);
            IsDark = new ObservableProperty<bool>(_settings.IsDark);
        }

        public void Toggle()
        {
            IsDark.Value = !IsDark.Value;
            Save();
        }

        /// <summary>Lưu kiểu giao diện mới. Bên gọi tự nạp lại UI để áp dụng.</summary>
        public void SetStyle(string id)
        {
            Style = UiStyles.Find(id);
            Loc.SetSkinText(Style.CopyResource);
            Save();
        }

        private void Save()
        {
            _settings.IsDark = IsDark.Value;
            _settings.StyleId = Style.Id;
            _storage.Save(StorageKey, _settings);
        }

        public Color Get(ColorRole role) => Get(Style, IsDark.Value, role);

        /// <summary>Mực viền đậm quanh các hình trên bàn chơi: theme sáng dùng màu chữ chính, theme tối gần đen.</summary>
        public Color Ink => IsDark.Value ? new Color(0.06f, 0.05f, 0.08f) : Get(ColorRole.TextPrimary);

        public static Color Get(UiStyle style, bool dark, ColorRole role) => (dark ? style.Dark : style.Light)[(int)role];

        /// <summary>Màu của vùng thứ index trên bàn chơi; theme tối dùng bản trầm hơn.</summary>
        public Color Region(int index) => Region(Style, IsDark.Value, index);

        public static Color Region(UiStyle style, bool dark, int index)
        {
            var c = style.Regions[index % style.Regions.Length];
            if (!dark) return c;
            // Tối: giữ sắc màu, tăng độ đậm, hạ độ sáng — các vùng vẫn khác nhau rõ trên nền tối.
            Color.RGBToHSV(c, out var h, out var s, out _);
            return Color.HSVToRGB(h, Mathf.Clamp01(s * 1.8f + 0.12f), 0.58f);
        }
    }

    /// <summary>Gắn vào một Graphic để nó tự đổi màu theo theme.</summary>
    public sealed class ThemedGraphic : MonoBehaviour
    {
        private IDisposable _subscription;

        public ColorRole Role { get; private set; }

        public void Bind(ThemeService theme, ColorRole role, Graphic graphic)
        {
            Role = role;
            _subscription?.Dispose();
            _subscription = theme.IsDark.Subscribe(_ => graphic.color = theme.Get(Role));
        }

        private void OnDestroy() => _subscription?.Dispose();
    }
}
