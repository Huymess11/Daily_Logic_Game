using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Theme con vật (Mèo, Bạn rừng, Bạn biển): giao diện phẳng sắc nét, bàn chơi trắng nét đậm như bản tối giản;
    /// điểm nhấn là con vật trên thẻ trò ở trang chủ và một con ló đầu trên bàn chơi.
    /// Ảnh con vật nằm trong Resources/Art/Mascots/{theme}_{gameId} (ôm biểu tượng của trò), {theme}_0..5 và {theme}_peek.
    /// </summary>
    public sealed class MascotArt : SkinArt
    {
        private readonly string _theme;

        public MascotArt(string theme) => _theme = theme;

        protected override Sprite CreatePanel(int radius) => Raster.RoundedRect(radius, edgeNoise: 0f);
        protected override Sprite CreateStar() => Raster.Shape(96, (x, y) => Raster.InStar(x, y, 0.48f, 0.2f) ? 1f : 0f);

        protected override Sprite CreateCross() => Raster.Shape(64, (x, y) =>
        {
            if (x < 0.2f || x > 0.8f || y < 0.2f || y > 0.8f) return 0f;
            var d = Mathf.Min(Mathf.Abs(x - y), Mathf.Abs(x + y - 1f)) / Mathf.Sqrt(2f);
            return d < 0.06f ? 1f : 0f;
        });

        protected override Sprite CreateCircle() => Raster.Shape(96, (x, y) => Raster.Radius(x, y) < 0.42f ? 1f : 0f);
        protected override Sprite CreateRing() => Raster.Shape(96, (x, y) => Raster.Radius(x, y) is < 0.42f and > 0.29f ? 1f : 0f);

        /// <summary>Viền mảnh, đều nét (2.5px) quanh thẻ và nút: gọn, rõ, không thô.</summary>
        protected override bool HasOutline => true;
        protected override Sprite CreateOutline(int radius) => Raster.SolidOutline(radius, 2.5f);

        public override bool SoftShadow => true;

        /// <summary>Chỉ giữ icon chế độ ở trang chủ; bàn chơi dùng hình phẳng (không ảnh đảo, ống, đá quý).</summary>
        public override Sprite Picture(string name) =>
            name.StartsWith("Icons/mode_") || name == "Icons/crown" ? ArtResources.Sprite("Art/" + name) : null;

        public override Sprite Mascot(int index) => ArtResources.Sprite($"Art/Mascots/{_theme}_{(index % 6 + 6) % 6}");
        /// <summary>Mỗi trò một con vật ôm biểu tượng của trò đó: Art/Mascots/{theme}_{gameId}.</summary>
        public override Sprite GameMascot(string gameId, int index) =>
            ArtResources.Sprite($"Art/Mascots/{_theme}_{gameId}") ?? Mascot(index);

        public override Sprite MascotPeek => ArtResources.Sprite($"Art/Mascots/{_theme}_peek");

        public override Sprite Paper(bool dark) => ArtResources.Sprite($"Art/Theme/{_theme}_bg{(dark ? "_dark" : "")}");
        public override float PaperTileSize => 520f;

        /// <summary>Nền dấu chân / lá / bong bóng trôi chéo xuống phải, lặp liền mạch.</summary>
        public override Vector2 PaperDrift => new(24f, -24f);
    }
}
