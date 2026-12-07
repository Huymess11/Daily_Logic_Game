using System;
using System.Collections.Generic;
using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Một kiểu giao diện (skin): bảng màu sáng/tối theo ColorRole, màu các vùng trên bàn chơi, độ bo góc,
    /// và với skin chủ đề thì thêm hình vẽ (<see cref="Art"/>), font riêng và lời thoại riêng.
    /// Thêm kiểu mới: thêm một phần tử vào <see cref="UiStyles.All"/>; Cài đặt tự hiện ra để chọn.
    /// </summary>
    public sealed class UiStyle
    {
        public string Id { get; }
        private readonly Func<string> _name;
        private readonly Func<string> _description;

        /// <summary>Tên đã dịch theo ngôn ngữ hiện tại (dịch lúc đọc, không đóng băng trong biến static).</summary>
        public string Name => _name();
        public string Description => _description();
        public Color[] Light { get; }
        public Color[] Dark { get; }
        public Color[] Regions { get; }
        /// <summary>Bán kính bo góc (px trên sprite 9 phần) của panel, nút và ô.</summary>
        public int CornerRadius { get; }

        /// <summary>Hình vẽ của skin: khung, ký hiệu, kết cấu ô, giấy nền.</summary>
        public SkinArt Art { get; set; } = new FlatArt();

        /// <summary>Đường dẫn font trong Resources (null = font mặc định của Unity).</summary>
        public string FontResource { get; set; }

        /// <summary>Hệ số cỡ chữ: font viết tay thường nhỏ hơn font mặc định ở cùng cỡ.</summary>
        public float FontScale { get; set; } = 1f;

        /// <summary>
        /// Bảng lời theo chủ đề trong Resources/Localization (dòng "câu gốc|câu theo chủ đề").
        /// Câu theo chủ đề rồi mới được dịch sang ngôn ngữ đang chọn.
        /// </summary>
        public string CopyResource { get; set; }

        /// <summary>Skin chủ đề (đổi cả hình vẽ, chữ, lời), không chỉ đổi màu.</summary>
        public bool IsThemed => FontResource != null || CopyResource != null || Art is not FlatArt;

        public UiStyle(string id, Func<string> name, Func<string> description, int cornerRadius,
            string[] light, string[] dark, string[] regions)
        {
            Id = id;
            _name = name;
            _description = description;
            CornerRadius = cornerRadius;
            Light = WithAccentInk(Parse(light));
            Dark = WithAccentInk(Parse(dark));
            Regions = Parse(regions);
        }

        /// <summary>Bảng 12 màu thì chữ nhấn lấy luôn màu nhấn; bảng 13 màu thì đã khai báo riêng.</summary>
        private static Color[] WithAccentInk(Color[] colors)
        {
            if (colors.Length != (int)ColorRole.AccentInk) return colors;
            var result = new Color[colors.Length + 1];
            colors.CopyTo(result, 0);
            result[(int)ColorRole.AccentInk] = colors[(int)ColorRole.Accent];
            return result;
        }

        private static Color[] Parse(string[] hex)
        {
            var colors = new Color[hex.Length];
            for (var i = 0; i < hex.Length; i++) ColorUtility.TryParseHtmlString("#" + hex[i], out colors[i]);
            return colors;
        }
    }

    public static class UiStyles
    {
        public const string DefaultId = "cats";

        // Thứ tự màu theo ColorRole: Background, Surface, SurfaceAlt, TextPrimary, TextSecondary,
        // Accent, AccentText, Border, Error, Success, SymbolA, SymbolB.
        public static readonly IReadOnlyList<UiStyle> All = new[]
        {
            // Theme con vật: Mèo (mặc định), Bạn rừng, Bạn biển. Giao diện phẳng sắc nét, một màu nhấn, con vật trên thẻ trò.
            new UiStyle("cats", () => Loc.T("Mèo"), () => Loc.T("Nền kem, nhấn đỏ san hô, các bạn mèo"), 40,
                new[] { "FFF4E6", "FFFFFF", "FBE9D7", "3B2A20", "7A6555", "E05242", "FFFFFF", "3B2A20", "D93A3A", "3FA066", "E05242", "3B7DD8", "C23D2E" },
                new[] { "2A211C", "3A2E27", "47392F", "FFF1E4", "CDB8A6", "FF7A6B", "2A211C", "E9D9CB", "FF6B6B", "6FD39A", "FF7A6B", "7FB2FF", "FF8F81" },
                new[] { "FFD3B5", "FFE7A3", "F8C1C8", "CDE6C1", "C9DCF5", "E4D1F2", "A9DDE3", "D8EFE6", "F4AFA4" })
            {
                Art = new MascotArt("cats"),
                FontResource = "Fonts/Baloo2-SemiBold",
                FontScale = 0.96f,
                CopyResource = "skin_island",
            },

            new UiStyle("woodland", () => Loc.T("Bạn rừng"), () => Loc.T("Nền xanh lá, nhấn cam, thú rừng"), 40,
                new[] { "DCEDD0", "FFFBF0", "EEF4E3", "1E3A22", "5C6F57", "D9611A", "FFFFFF", "1E3A22", "D9463A", "3E9A4F", "D9611A", "2F7A9E", "B04E12" },
                new[] { "17241A", "223326", "2C4031", "EEF6E8", "A9BFA3", "FF8C3A", "17241A", "D7E5CF", "FF6F61", "7FD38A", "FF8C3A", "6FB8D9", "FFA25E" },
                new[] { "C8E3B0", "F6D49A", "E9C4A4", "B7DCC9", "D9E6A6", "F2B9A2", "C6D3EE", "E7D8F0", "D5E0C8" })
            {
                Art = new MascotArt("forest"),
                FontResource = "Fonts/Baloo2-SemiBold",
                FontScale = 0.96f,
                CopyResource = "skin_island",
            },

            new UiStyle("sealife", () => Loc.T("Bạn biển"), () => Loc.T("Nền xanh ngọc, nhấn hồng, thú biển"), 40,
                new[] { "CFF1F5", "FFFFFF", "E3F7FA", "13294B", "4F6684", "E8474F", "FFFFFF", "13294B", "D63A40", "2E9E6A", "E8474F", "1E86C9", "C4343B" },
                new[] { "0E2235", "163049", "1E3B57", "EAF6FF", "A3BCD3", "FF6E73", "0E2235", "D2E6F5", "FF6B70", "5ED39A", "FF6E73", "5BC0F0", "FF8A8E" },
                new[] { "A9E2F0", "FFC9C2", "BDEBD3", "FFE7A6", "CDD7FA", "F7C8E3", "B5F0E8", "FFD8B0", "D3E3EE" })
            {
                Art = new MascotArt("ocean"),
                FontResource = "Fonts/Baloo2-SemiBold",
                FontScale = 0.96f,
                CopyResource = "skin_island",
            },

        };

        public static UiStyle Find(string id)
        {
            foreach (var style in All)
                if (style.Id == id)
                    return style;
            // Id lạ (theme cũ đã bỏ, hoặc chưa chọn) thì dùng kiểu mặc định: Mèo.
            foreach (var style in All)
                if (style.Id == DefaultId)
                    return style;
            return All[0];
        }
    }
}
