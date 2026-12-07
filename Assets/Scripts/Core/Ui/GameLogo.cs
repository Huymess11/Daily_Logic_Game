using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>Ký hiệu trong ô lưới của logo, mỗi loại gợi một trò: sao (Stars), chấm và vòng (Duo), ô tô kín (Pixel).</summary>
    public enum LogoMark
    {
        Star,
        Dot,
        Ring,
        Fill,
    }

    /// <summary>
    /// Logo game: một tờ lịch ("Daily") có lưới 3×3 là một câu đố đã giải ("Logic").
    /// Tờ lịch và từng ký hiệu là sprite riêng (vẽ bằng code trong <see cref="VectorArt"/>), nên màn tải
    /// có thể cho các ô hiện dần như đang giải đề; icon ứng dụng thì vẽ gộp thành một ảnh.
    /// Toạ độ tính theo cạnh logo = 1, gốc ở tâm.
    /// </summary>
    public static class GameLogo
    {
        public static readonly Vector2 PageCenter = new(0f, -0.02f);
        public static readonly Vector2 PageHalf = new(0.38f, 0.41f);
        /// <summary>Mép dưới của dải tiêu đề màu trên tờ lịch.</summary>
        public const float HeaderY = 0.24f;
        public const float CellSize = 0.17f;
        private const float CellPitch = 0.195f;

        /// <summary>Các ô có ký hiệu, theo thứ tự hiện ra ở màn tải. Ô 5 và 7 để trống cho đỡ rối.
        /// Ba ô tô kín nằm trên đường chéo, hai ngôi sao ở hai góc còn lại.</summary>
        public static readonly IReadOnlyList<(int Cell, LogoMark Mark)> Marks = new[]
        {
            (0, LogoMark.Star), (1, LogoMark.Dot), (2, LogoMark.Fill), (3, LogoMark.Ring),
            (4, LogoMark.Fill), (6, LogoMark.Fill), (8, LogoMark.Star),
        };

        /// <summary>Tâm ô thứ index (đọc từ trái sang phải, trên xuống dưới).</summary>
        public static Vector2 CellCenter(int index) => new((index % 3 - 1) * CellPitch, 0.10f - index / 3 * CellPitch);

        /// <summary>Tên game, từ cuối tô màu nhấn ("Daily <b>Logic</b>"). Dùng rich text của uGUI.</summary>
        public static string Wordmark(Color accent)
        {
            var name = Loc.T("Daily Logic");
            var split = name.LastIndexOf(' ');
            if (split <= 0) return name;
            return $"{name.Substring(0, split)} <color=#{ColorUtility.ToHtmlStringRGB(accent)}>{name.Substring(split + 1)}</color>";
        }

        /// <summary>Logo dựng bằng UI: tờ lịch và các ký hiệu (để làm hiệu ứng riêng từng ô).</summary>
        public sealed class View
        {
            public RectTransform Root;
            public Image Page;
            public Image[] Marks;
        }

        /// <summary>
        /// Dựng logo cỡ <paramref name="size"/> px, neo giữa <paramref name="parent"/>. Trong LayoutGroup thì đặt vào
        /// một khung giữ chỗ, vì các ô neo theo tỉ lệ của logo nên logo phải vuông.
        /// </summary>
        public static View Build(Transform parent, float size, bool showMarks = true)
        {
            var root = UiFactory.Rect("Logo", parent);
            root.sizeDelta = new Vector2(size, size);
            var small = size <= 128f;

            var page = UiFactory.Stretch(UiFactory.Rect("Page", root)).gameObject.AddComponent<Image>();
            page.sprite = VectorArt.LogoPage(small ? 192 : 512);
            page.raycastTarget = false;

            var marks = new Image[Marks.Count];
            for (var i = 0; i < Marks.Count; i++)
            {
                var (cell, mark) = Marks[i];
                var rt = UiFactory.Rect("Mark" + i, root);
                var c = CellCenter(cell) + new Vector2(0.5f, 0.5f);
                rt.anchorMin = c - Vector2.one * (CellSize / 2f);
                rt.anchorMax = c + Vector2.one * (CellSize / 2f);
                rt.offsetMin = rt.offsetMax = Vector2.zero;
                var image = rt.gameObject.AddComponent<Image>();
                image.sprite = VectorArt.LogoMarkSprite(mark, small ? 32 : 128);
                image.raycastTarget = false;
                image.gameObject.SetActive(showMarks);
                marks[i] = image;
            }
            return new View { Root = root, Page = page, Marks = marks };
        }
    }

    public static partial class VectorArt
    {
        /// <summary>Nét viền của logo, theo cạnh logo. Ký hiệu vẽ riêng dùng cùng độ dày khi đặt vào ô.</summary>
        private const float LogoStroke = 0.016f;

        public static readonly Color LogoCoral = Hex("E05242");
        public static readonly Color LogoGold = Hex("FFC933");
        public static readonly Color LogoBlue = Hex("3B7DD8");
        private static readonly Color LogoPaper = Hex("FFFDF8");
        private static readonly Color LogoCell = Hex("F7E6D3");
        private static readonly Color LogoCream = Hex("FFF4E6");

        private static readonly Dictionary<string, Sprite> LogoCache = new();

        private static Sprite LogoCached(string key, System.Func<Sprite> build)
        {
            if (!LogoCache.TryGetValue(key, out var sprite)) LogoCache[key] = sprite = build();
            return sprite;
        }

        /// <summary>Màu mực của nét viền, cho UI muốn viền cùng kiểu với hình vẽ.</summary>
        public static Color InkColor => Ink;

        /// <summary>Hình tròn trắng kín (để tô màu hoặc làm mặt nạ tròn).</summary>
        public static Sprite Disc(int px) =>
            LogoCached("disc" + px, () => Paint(px, px, (p, put) => put(Circle(p, 0.5f - 1f / px), Color.white, false)));

        /// <summary>Tờ lịch với các ô trống (chưa có ký hiệu).</summary>
        public static Sprite LogoPage(int px) =>
            LogoCached("page" + px, () => Paint(px, px, (p, put) => DrawLogo(p, put, false), LogoStroke));

        /// <summary>Một ký hiệu vừa khít một ô của logo.</summary>
        public static Sprite LogoMarkSprite(LogoMark mark, int px) =>
            LogoCached(mark.ToString() + px, () => Paint(px, px, (p, put) => DrawMark(mark, p, put), LogoStroke / GameLogo.CellSize));

        /// <summary>Icon ứng dụng: nền kem vuông kín, logo đầy đủ ở giữa.</summary>
        public static Texture2D AppIcon(int px)
        {
            const float scale = 0.92f;
            return Paint(px, px, (p, put) =>
            {
                put(-1f, LogoCream, false);
                DrawLogo(p / scale, (d, fill, outline) => put(d * scale, fill, outline), true);
            }, LogoStroke * scale).texture;
        }

        private static void DrawLogo(Vector2 p, Put put, bool withMarks)
        {
            var center = GameLogo.PageCenter;
            var half = GameLogo.PageHalf;
            const float radius = 0.085f;
            var page = RoundBox(p - center, half, radius);

            // Bóng đổ phẳng lệch xuống như nhãn dán, rồi tờ giấy, rồi dải tiêu đề màu.
            put(RoundBox(p - center - new Vector2(0f, -0.035f), half, radius), Ink, false);
            // Giấy trắng phẳng (không đổ tối về phía dưới như khối có viền thường), viền vẽ riêng.
            put(page - LogoStroke * 0.5f, Ink, false);
            put(page + LogoStroke * 0.5f, LogoPaper, false);
            put(Mathf.Max(page, GameLogo.HeaderY - p.y), LogoCoral, true);

            // Hai khoen lịch: lỗ tối trên dải tiêu đề, vòng kim loại nhô lên trên mép.
            foreach (var x in new[] { -0.17f, 0.17f })
            {
                put(Circle(p - new Vector2(x, 0.3f), 0.03f), Ink, false);
                put(Capsule(p, new Vector2(x, 0.31f), new Vector2(x, 0.445f), 0.027f), Hex("D5DAE1"), true);
            }

            for (var i = 0; i < 9; i++)
                put(RoundBox(p - GameLogo.CellCenter(i), Vector2.one * (GameLogo.CellSize / 2f), 0.03f), LogoCell, false);

            if (!withMarks) return;
            foreach (var (cell, mark) in GameLogo.Marks)
            {
                var c = GameLogo.CellCenter(cell);
                DrawMark(mark, (p - c) / GameLogo.CellSize, (d, fill, outline) => put(d * GameLogo.CellSize, fill, outline));
            }
        }

        /// <summary>Ký hiệu trong toạ độ của một ô (cạnh ô = 1).</summary>
        private static void DrawMark(LogoMark mark, Vector2 q, Put put)
        {
            switch (mark)
            {
                case LogoMark.Star:
                    put(Star(q - new Vector2(0f, -0.02f), 0.43f, 0.2f), LogoGold, true);
                    break;
                case LogoMark.Dot:
                    put(Circle(q, 0.29f), LogoBlue, true);
                    break;
                case LogoMark.Ring:
                    put(Mathf.Abs(Circle(q, 0.27f)) - 0.1f, LogoBlue, true);
                    break;
                case LogoMark.Fill:
                    put(RoundBox(q, new Vector2(0.41f, 0.41f), 0.1f), LogoCoral, true);
                    break;
            }
        }
    }
}
