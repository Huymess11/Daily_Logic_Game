using System;
using System.Collections.Generic;
using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Phần "hình vẽ" của một skin: khung panel, ký hiệu trên bàn, kết cấu ô, giấy nền.
    /// Mọi hình đều vẽ bằng code lúc chạy (không có file ảnh), mỗi hình chỉ vẽ một lần rồi dùng lại.
    /// Skin chỉ đổi màu thì dùng <see cref="FlatArt"/>; skin chủ đề kế thừa và vẽ lại những gì cần.
    /// </summary>
    public abstract class SkinArt
    {
        private readonly Dictionary<int, Sprite> _panels = new();
        private readonly Dictionary<int, Sprite> _outlines = new();
        private Sprite _star, _cross, _circle, _ring;

        /// <summary>Nền panel/nút (cắt 9 phần, tô màu theo ColorRole).</summary>
        public Sprite Panel(int radius) => Cached(_panels, radius, CreatePanel);

        /// <summary>Nét viền vẽ chồng lên panel (null nếu skin không có viền). Dùng kiểu Tiled để nét không bị kéo dãn.</summary>
        public Sprite PanelOutline(int radius) => HasOutline ? Cached(_outlines, radius, CreateOutline) : null;

        public Sprite Star => _star ??= CreateStar();
        public Sprite Cross => _cross ??= CreateCross();
        public Sprite Circle => _circle ??= CreateCircle();
        public Sprite Ring => _ring ??= CreateRing();

        /// <summary>Ngôi sao vẽ sẵn màu (đặt trên ô Stars, không tô màu lại); null = dùng <see cref="Star"/> tô màu.</summary>
        public virtual Sprite StarIcon => null;

        /// <summary>Ảnh vẽ tay theo tên trong Resources/Art (ví dụ "Tiles/stone_block"); null nếu skin không dùng ảnh.</summary>
        public virtual Sprite Picture(string name) => null;

        /// <summary>Kết cấu ô vùng màu trên bàn (null = tô phẳng).</summary>
        public virtual Sprite CellFill => null;

        /// <summary>Kết cấu ô đã tô của Pixel (null = tô phẳng).</summary>
        public virtual Sprite FilledCell => null;

        /// <summary>Giấy nền lặp lại theo chiều dọc/ngang (null = nền màu phẳng).</summary>
        public virtual Sprite Paper(bool dark) => null;

        /// <summary>Dùng hình vẽ riêng cho bàn chơi (đảo, cầu, ống, đá quý...). Theme tối giản / con vật thì không.</summary>
        public virtual bool UsesGameArt => false;

        /// <summary>Con vật trên thẻ trò ở trang chủ (theme con vật); null nếu theme không có.</summary>
        public virtual Sprite Mascot(int index) => null;

        /// <summary>Con vật ôm biểu tượng của một trò (thẻ trò ở trang chủ); không có thì dùng con vật chung.</summary>
        public virtual Sprite GameMascot(string gameId, int index) => Mascot(index);

        /// <summary>Con vật ló đầu trên mép bàn chơi; null nếu theme không có.</summary>
        public virtual Sprite MascotPeek => null;

        /// <summary>Kết cấu ô có lặp lại theo cỡ ảnh (nét gạch bút chì) hay là một viên gạch phủ trọn ô.</summary>
        public virtual bool CellFillTiled => true;

        /// <summary>Panel bo góc có bóng đổ mềm phía dưới (tạo chiều sâu cho nút, thẻ).</summary>
        public virtual bool SoftShadow => false;

        /// <summary>Cỡ một mảng giấy nền lặp lại (đơn vị canvas); 0 = theo cỡ ảnh.</summary>
        public virtual float PaperTileSize => 0f;

        /// <summary>Nền trôi chậm theo hướng này (đơn vị canvas mỗi giây); 0 = nền đứng yên.</summary>
        public virtual Vector2 PaperDrift => Vector2.zero;

        /// <summary>Màu đường lề dọc bên trái trang giấy (alpha 0 = không có lề).</summary>
        public virtual Color MarginColor(bool dark) => Color.clear;

        protected virtual bool HasOutline => false;

        protected abstract Sprite CreatePanel(int radius);
        protected virtual Sprite CreateOutline(int radius) => null;
        protected abstract Sprite CreateStar();
        protected abstract Sprite CreateCross();
        protected abstract Sprite CreateCircle();
        protected abstract Sprite CreateRing();

        private static Sprite Cached(Dictionary<int, Sprite> cache, int key, Func<int, Sprite> create)
        {
            if (!cache.TryGetValue(key, out var sprite)) cache[key] = sprite = create(key);
            return sprite;
        }
    }

    /// <summary>Hình phẳng gọn gàng: panel bo góc, sao 5 cánh, chấm tròn, vòng, dấu X.</summary>
    public sealed class FlatArt : SkinArt
    {
        protected override Sprite CreatePanel(int radius) => Raster.RoundedRect(radius, edgeNoise: 0f);

        protected override Sprite CreateStar() => Raster.Shape(96, (x, y) => Raster.InStar(x, y, 0.48f, 0.2f) ? 1f : 0f);

        protected override Sprite CreateCross() => Raster.Shape(64, (x, y) =>
        {
            if (x < 0.2f || x > 0.8f || y < 0.2f || y > 0.8f) return 0f;
            var d = Mathf.Min(Mathf.Abs(x - y), Mathf.Abs(x + y - 1f)) / Mathf.Sqrt(2f);
            return d < 0.05f ? 1f : 0f;
        });

        protected override Sprite CreateCircle() => Raster.Shape(96, (x, y) => Raster.Radius(x, y) < 0.42f ? 1f : 0f);

        protected override Sprite CreateRing() => Raster.Shape(96, (x, y) => Raster.Radius(x, y) is < 0.42f and > 0.29f ? 1f : 0f);
    }

    /// <summary>
    /// Chủ đề "Sổ tay giấy mực": giấy kẻ dòng có lề đỏ (tối: bảng đen phấn), viền khung như kẻ bằng bút,
    /// ký hiệu vẽ tay hơi run, ô vùng tô gạch chéo như bút chì màu, ô Pixel tô kín bằng nét đan chéo.
    /// </summary>
    public sealed class NotebookArt : SkinArt
    {
        private const int LineSpacing = 64;
        private readonly Sprite[] _paper = new Sprite[2];
        private Sprite _cellFill, _filledCell;

        protected override bool HasOutline => true;

        protected override Sprite CreatePanel(int radius) => Raster.RoundedRect(radius, edgeNoise: 0.9f);

        protected override Sprite CreateOutline(int radius) => Raster.InkOutline(radius);

        // Sao: viền bút run tay, bên trong gạch chéo.
        protected override Sprite CreateStar()
        {
            var outline = Raster.Jitter(Raster.StarPoints(0.46f, 0.19f), 0.014f, 11);
            outline.Add(Vector2.Lerp(outline[0], outline[1], 0.35f)); // nét bút vẽ chồng qua điểm đầu
            return Raster.Shape(128, (x, y) =>
            {
                var stroke = Raster.StrokeCoverage(new Vector2(x, y), outline, 0.042f, 1f / 128);
                var hatch = Raster.InStar(x, y, 0.44f, 0.18f) && Raster.Frac((x + y) * 11f) < 0.42f ? 0.7f : 0f;
                return Mathf.Max(stroke, hatch);
            }, samples: 3);
        }

        // Chấm: hình tròn tô kín bằng mực, có vệt gạch chéo nhẹ của ngòi bút.
        protected override Sprite CreateCircle() => Raster.Shape(96, (x, y) =>
        {
            var p = new Vector2(x - 0.5f, y - 0.5f);
            var angle = Mathf.Atan2(p.y, p.x);
            var r = p.magnitude;
            var edge = 0.38f + 0.012f * Mathf.Sin(angle * 3f + 0.6f);
            if (r > edge + 0.01f) return 0f;
            var rim = Mathf.Clamp01(1f - Mathf.Abs(r - edge) / 0.035f);
            var hatch = Raster.Frac((x - y) * 13f) < 0.5f ? 1f : 0.8f;
            return Mathf.Max(rim, hatch);
        }, samples: 3);

        // Vòng: một nét tròn không khép kín, đầu và cuối chồng lên nhau như vẽ tay.
        protected override Sprite CreateRing()
        {
            var points = new List<Vector2>();
            for (var t = 0f; t <= Mathf.PI * 2f + 0.9f; t += 0.05f)
            {
                var r = 0.33f + 0.018f * t / (Mathf.PI * 2f) + 0.012f * Mathf.Sin(3f * t);
                points.Add(new Vector2(0.5f + r * Mathf.Cos(t + 1.2f), 0.5f + r * Mathf.Sin(t + 1.2f)));
            }
            return Raster.Shape(96, (x, y) => Raster.StrokeCoverage(new Vector2(x, y), points, 0.05f, 1f / 96, taper: true), samples: 3);
        }

        // Dấu X: hai nét hơi cong, đầu nét thon lại.
        protected override Sprite CreateCross()
        {
            var a = Raster.Curve(new Vector2(0.24f, 0.27f), new Vector2(0.48f, 0.56f), new Vector2(0.78f, 0.75f));
            var b = Raster.Curve(new Vector2(0.75f, 0.23f), new Vector2(0.52f, 0.46f), new Vector2(0.26f, 0.79f));
            return Raster.Shape(64, (x, y) =>
            {
                var p = new Vector2(x, y);
                return Mathf.Max(Raster.StrokeCoverage(p, a, 0.075f, 1f / 64, taper: true),
                    Raster.StrokeCoverage(p, b, 0.075f, 1f / 64, taper: true));
            }, samples: 3);
        }

        public override Sprite CellFill => _cellFill ??= Raster.Tile(64, 64, (x, y) =>
        {
            // Gạch chéo như bút chì màu: nền sáng, nét đậm hơn một chút; nhiễu nhẹ để nét không đều.
            var line = (x + y) % 8 < 2;
            var v = (line ? 0.8f : 1f) - Raster.Hash(x, y) * 0.04f;
            return new Color(v, v, v, 1f);
        });

        public override Sprite FilledCell => _filledCell ??= Raster.Tile(64, 64, (x, y) =>
        {
            var line = (x + y) % 8 < 2 || ((x - y) % 8 + 8) % 8 < 2;
            var a = (line ? 1f : 0.78f) - Raster.Hash(x, y) * 0.06f;
            return new Color(1f, 1f, 1f, a);
        });

        public override Sprite Paper(bool dark)
        {
            var index = dark ? 1 : 0;
            return _paper[index] ??= Raster.Tile(128, LineSpacing, (x, y) =>
            {
                var paper = dark ? new Color(0.149f, 0.2f, 0.18f) : new Color(0.984f, 0.965f, 0.914f);
                var line = dark ? new Color(0.85f, 0.9f, 0.86f) : new Color(0.66f, 0.78f, 0.91f);
                var grain = (Raster.Hash(x, y) - 0.5f) * (dark ? 0.05f : 0.025f);
                var c = paper + new Color(grain, grain, grain, 0f);
                if (y < 2) c = Color.Lerp(c, line, dark ? 0.12f : 0.85f);
                c.a = 1f;
                return c;
            });
        }

        public override Color MarginColor(bool dark) => dark ? new Color(1f, 1f, 1f, 0.08f) : new Color(0.9f, 0.55f, 0.55f, 0.9f);
    }

    /// <summary>
    /// Chủ đề "Đảo phiêu lưu": nền màu nước cát–biển (tối: biển đêm), khung bo tròn mềm, và hình vẽ tay
    /// cho từng trò (cầu gỗ, ống nước có van, trái cây, ngôi sao vàng) nằm trong Resources/Art.
    /// Thiếu ảnh nào thì dùng hình phẳng thay thế.
    /// </summary>
    public sealed class IslandArt : SkinArt
    {
        private readonly Sprite[] _background = new Sprite[2];
        private bool _backgroundLoaded;
        private Sprite _starIcon;
        private bool _starLoaded;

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

        public override Sprite StarIcon
        {
            get
            {
                if (_starLoaded) return _starIcon;
                _starLoaded = true;
                return _starIcon = ArtResources.Sprite("Art/Icons/star");
            }
        }

        public override Sprite Picture(string name) => ArtResources.Sprite("Art/" + name);

        /// <summary>Nền màu nước phóng to phủ trọn màn hình, không lộ đường nối giữa các mảng.</summary>
        public override float PaperTileSize => 2048f;

        public override bool SoftShadow => true;

        public override bool UsesGameArt => true;

        /// <summary>Phong cách hoạt hình: mọi panel, nút, thẻ có viền đen đậm đều nét.</summary>
        protected override bool HasOutline => true;
        protected override Sprite CreateOutline(int radius) => Raster.SolidOutline(radius, 5f);

        /// <summary>Mọi bàn chơi dùng chung một viên gạch nền vẽ tay (vùng màu nhuộm lên gạch) và một viên gạch men cho ô tô kín.</summary>
        public override Sprite CellFill => ArtResources.Sprite("Art/Tiles/tile_base");
        public override Sprite FilledCell => ArtResources.Sprite("Art/Tiles/mosaic_tile");
        public override bool CellFillTiled => false;

        public override Sprite Paper(bool dark)
        {
            if (!_backgroundLoaded)
            {
                _backgroundLoaded = true;
                _background[0] = ArtResources.Sprite("Art/Theme/bg_light");
                _background[1] = ArtResources.Sprite("Art/Theme/bg_dark");
            }
            return _background[dark ? 1 : 0];
        }
    }

    /// <summary>Nạp ảnh vẽ sẵn trong Resources thành Sprite (lặp lại được khi dùng kiểu Tiled).</summary>
    public static class ArtResources
    {
        private static readonly Dictionary<string, Sprite> Cache = new();

        public static Sprite Sprite(string path)
        {
            if (Cache.TryGetValue(path, out var cached)) return cached;
            // Ưu tiên bộ hình phẳng vẽ bằng code; không có mới tìm ảnh trong Resources.
            if (VectorArt.TryGet(path, out var vector)) return Cache[path] = vector;
            var texture = Resources.Load<Texture2D>(path);
            Sprite sprite = null;
            if (texture != null)
            {
                texture.wrapMode = TextureWrapMode.Repeat;
                sprite = UnityEngine.Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f),
                    100f, 0, SpriteMeshType.FullRect);
            }
            Cache[path] = sprite;
            return sprite;
        }
    }

    /// <summary>Vẽ hình vào Texture2D bằng hàm phủ (coverage) có khử răng cưa.</summary>
    public static class Raster
    {
        public static float Radius(float x, float y) => Vector2.Distance(new Vector2(x, y), new Vector2(0.5f, 0.5f));

        public static float Frac(float v) => v - Mathf.Floor(v);

        /// <summary>Nhiễu cố định theo tọa độ pixel (0..1), không phụ thuộc Random nên ảnh luôn giống nhau.</summary>
        public static float Hash(int x, int y)
        {
            var h = (uint)(x * 374761393 + y * 668265263);
            h = (h ^ (h >> 13)) * 1274126177u;
            return (h ^ (h >> 16)) / (float)uint.MaxValue;
        }

        public static Sprite Shape(int size, Func<float, float, float> coverage, int samples = 4)
        {
            var tex = NewTexture(size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            var inv = 1f / (samples * samples);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var sum = 0f;
                for (var sy = 0; sy < samples; sy++)
                for (var sx = 0; sx < samples; sx++)
                    sum += coverage((x + (sx + 0.5f) / samples) / size, (y + (sy + 0.5f) / samples) / size);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(sum * inv) * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Ô kết cấu lặp lại (dùng với Image.Type.Tiled).</summary>
        public static Sprite Tile(int width, int height, Func<int, int, Color> pixel)
        {
            var tex = NewTexture(width, height, TextureWrapMode.Repeat);
            var pixels = new Color[width * height];
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels[y * width + x] = pixel(x, y);
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Hình chữ nhật bo góc, cắt 9 phần. edgeNoise &gt; 0 làm mép hơi gồ ghề như giấy cắt tay.</summary>
        public static Sprite RoundedRect(int radius, float edgeNoise)
        {
            radius = Mathf.Max(1, radius);
            var size = Mathf.Max(64, radius * 2 + 8);
            var tex = NewTexture(size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                var noise = edgeNoise * Mathf.Sin(x * 0.9f + y * 1.7f);
                var a = (byte)(Mathf.Clamp01(radius - d + noise + 0.5f) * 255);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var border = new Vector4(radius, radius, radius, radius);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>Viền đen trơn đều nét kiểu hoạt hình quanh hình chữ nhật bo góc (dùng kiểu Tiled, bỏ phần giữa).</summary>
        public static Sprite SolidOutline(int radius, float thickness)
        {
            const int middle = 32;
            const float inset = 1f;
            var corner = Mathf.Max(6, radius);
            var border = corner + 4;
            var size = border * 2 + middle;
            var tex = NewTexture(size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                var qx = Mathf.Abs(px - size / 2f) - (size / 2f - inset - corner);
                var qy = Mathf.Abs(py - size / 2f) - (size / 2f - inset - corner);
                var outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                var sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0) - corner; // < 0 bên trong hình
                var cover = Mathf.Clamp01(0.5f - sd) * Mathf.Clamp01(thickness + sd + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(cover * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var b = new Vector4(border, border, border, border);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, b);
        }

        /// <summary>
        /// Viền như kẻ bằng bút mực. Phần cạnh giữa dài đúng một chu kỳ dao động (96px) nên khi lặp (Tiled)
        /// nét vẫn liền và run đều dọc theo cạnh thay vì bị kéo thẳng.
        /// </summary>
        public static Sprite InkOutline(int radius)
        {
            const int period = 96;
            const float inset = 3f;
            var corner = Mathf.Max(6, radius);
            var border = corner + 8;
            var size = border * 2 + period;
            var tex = NewTexture(size, size, TextureWrapMode.Clamp);
            var pixels = new Color32[size * size];
            var max = size - inset;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                // Khoảng cách có dấu tới hình chữ nhật bo góc [inset, size-inset].
                var qx = Mathf.Abs(px - size / 2f) - (size / 2f - inset - corner);
                var qy = Mathf.Abs(py - size / 2f) - (size / 2f - inset - corner);
                var outside = new Vector2(Mathf.Max(qx, 0), Mathf.Max(qy, 0)).magnitude;
                var sd = outside + Mathf.Min(Mathf.Max(qx, qy), 0) - corner;
                // Dao động theo vị trí dọc cạnh: cạnh ngang theo x, cạnh dọc theo y.
                var along = qx > qy ? py : px;
                var wobble = 0.55f * Mathf.Sin(2f * Mathf.PI * (along - border) / period + 0.7f)
                             + 0.25f * Mathf.Sin(2f * Mathf.PI * 3f * (along - border) / period + 1.9f);
                var width = 2.2f + 0.45f * Mathf.Sin(2f * Mathf.PI * 2f * (along - border) / period + 0.4f);
                var cover = Mathf.Clamp01(width - Mathf.Abs(sd - wobble) + 0.5f);
                cover *= 0.85f + 0.15f * Hash(x, y);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(cover * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var b = new Vector4(border, border, border, border);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, b);
        }

        public static bool InStar(float x, float y, float outer, float inner)
        {
            var p = new Vector2(x - 0.5f, y - 0.47f);
            var inside = false;
            for (int i = 0, j = 9; i < 10; j = i++)
            {
                var a = StarVertex(i, outer, inner);
                var b = StarVertex(j, outer, inner);
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        public static List<Vector2> StarPoints(float outer, float inner)
        {
            var points = new List<Vector2>();
            for (var k = 0; k <= 10; k++) points.Add(StarVertex(k % 10, outer, inner) + new Vector2(0.5f, 0.47f));
            return points;
        }

        private static Vector2 StarVertex(int k, float outer, float inner)
        {
            var r = k % 2 == 0 ? outer : inner;
            var angle = Mathf.PI / 2f + k * Mathf.PI / 5f;
            return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
        }

        /// <summary>Xê dịch mỗi điểm một chút (cố định theo seed) cho nét trông như vẽ tay.</summary>
        public static List<Vector2> Jitter(List<Vector2> points, float amount, int seed)
        {
            var result = new List<Vector2>(points.Count);
            for (var i = 0; i < points.Count; i++)
            {
                var j = i == points.Count - 1 ? 0 : i; // điểm cuối trùng điểm đầu thì xê dịch giống nhau
                result.Add(points[i] + new Vector2(Hash(j, seed) - 0.5f, Hash(seed, j) - 0.5f) * (2f * amount));
            }
            return result;
        }

        /// <summary>Đường cong bậc hai qua điểm điều khiển, chia thành đoạn thẳng nhỏ.</summary>
        public static List<Vector2> Curve(Vector2 a, Vector2 control, Vector2 b, int steps = 24)
        {
            var points = new List<Vector2>();
            for (var i = 0; i <= steps; i++)
            {
                var t = (float)i / steps;
                points.Add(Vector2.Lerp(Vector2.Lerp(a, control, t), Vector2.Lerp(control, b, t), t));
            }
            return points;
        }

        /// <summary>Độ phủ của nét bút đi qua các điểm; taper làm hai đầu nét thon lại.</summary>
        public static float StrokeCoverage(Vector2 p, List<Vector2> points, float width, float pixel, bool taper = false)
        {
            var best = float.MaxValue;
            var bestT = 0f;
            var total = points.Count - 1;
            for (var i = 0; i < total; i++)
            {
                var a = points[i];
                var ab = points[i + 1] - a;
                var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                var d = (p - (a + ab * t)).magnitude;
                if (d < best)
                {
                    best = d;
                    bestT = (i + t) / total;
                }
            }
            var w = taper ? width * (0.45f + 0.55f * Mathf.Sin(Mathf.PI * bestT)) : width;
            return Mathf.Clamp01((w / 2f - best) / pixel + 0.5f);
        }

        private static Texture2D NewTexture(int width, int height, TextureWrapMode wrap) =>
            new(width, height, TextureFormat.RGBA32, false) { wrapMode = wrap, filterMode = FilterMode.Bilinear };
    }
}
