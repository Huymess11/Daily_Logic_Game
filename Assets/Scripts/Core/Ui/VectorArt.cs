using System;
using System.Collections.Generic;
using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Bộ hình phẳng vẽ bằng code cho theme Đảo phiêu lưu: mỗi hình là vài khối màu phẳng, cùng một nét viền đen
    /// và một vệt sáng đơn giản. Thay cho ảnh sinh tự động (nhiều chi tiết thừa, bóng loáng), để mọi trò
    /// trông như cùng một designer vẽ. Thêm hình: thêm một mục vào <see cref="Builders"/> theo đường dẫn Resources.
    /// </summary>
    public static partial class VectorArt
    {
        private static readonly Color Ink = Hex("1E2328");
        private const float Stroke = 0.03f;

        private static readonly Dictionary<string, Func<Sprite>> Builders = new()
        {
            // Đá quý trong rương (Stack, Recall): khác nhau cả hình lẫn màu.
            ["Art/Icons/treasure_0"] = () => Icon(p => Diamond(p, 0.36f, 0.42f), Hex("E5484D")),
            ["Art/Icons/treasure_1"] = () => Icon(p => Polygon(p, 6, 0.4f, 0f), Hex("39B86A")),
            ["Art/Icons/treasure_2"] = () => Icon(p => Circle(p, 0.4f), Hex("2E8FE0")),
            ["Art/Icons/treasure_3"] = () => Icon(p => Star(p, 0.44f, 0.2f), Hex("FFC933")),
            ["Art/Icons/treasure_4"] = () => Icon(p => Triangle(p, 0.42f), Hex("9B6BE0")),
            ["Art/Icons/treasure_5"] = () => Icon(Heart, Hex("FF6FA8")),
            ["Art/Icons/treasure_6"] = () => Icon(p => RoundBox(p, new Vector2(0.33f, 0.33f), 0.09f), Hex("FF8A3D")),
            ["Art/Icons/treasure_7"] = () => Icon(Drop, Hex("18B8A8")),
            // Stars: ngôi sao vàng phẳng.
            ["Art/Icons/star"] = () => Icon(p => Star(p, 0.46f, 0.21f), Hex("FFC933")),
            // Icon các chế độ ở trang chủ.
            ["Art/Icons/mode_training"] = () => Paint(160, ModeTraining),
            ["Art/Icons/mode_packs"] = () => Paint(160, ModePacks),
            ["Art/Icons/mode_challenge"] = () => Paint(160, ModeTrophy),
            ["Art/Icons/mode_gallery"] = () => Paint(160, ModeGallery),
            ["Art/Icons/crown"] = () => Paint(160, ModeCrown),
            // Isles
            ["Art/Isles/island"] = () => Paint(192, IslandShape),
            ["Art/Isles/sign"] = () => Paint(160, SignShape),
            ["Art/Isles/pearl"] = () => Icon(p => Circle(p, 0.38f), Hex("F4EEF2")),
            ["Art/Isles/lifebuoy"] = () => Paint(160, Lifebuoy),
            ["Art/Isles/bridge_single"] = () => Strip(256, 64, 1),
            ["Art/Isles/bridge_double"] = () => Strip(256, 104, 2),
            ["Art/Isles/water"] = () => Pattern(256, Hex("8FD8F5"), 6, 0.55f),
            ["Art/Isles/waves"] = () => Pattern(256, Color.clear, 4, 0.8f),
            // Plumb
            ["Art/Plumb/pipe_arm"] = () => Paint(64, 192, PipeArm),
            ["Art/Plumb/pipe_joint"] = () => Paint(128, Joint),
            ["Art/Plumb/pipe_valve"] = () => Paint(128, Valve),
            ["Art/Plumb/pump"] = () => Paint(160, Pump),
            // Gạch nền chung, gạch men (ô tô kín), dây thừng
            ["Art/Tiles/tile_base"] = () => Sliced(Paint(128, (p, put) => put(RoundBox(p, new Vector2(0.47f, 0.47f), 0.12f), Hex("FCE7B2"), true)), 30),
            ["Art/Tiles/mosaic_tile"] = () => Sliced(Paint(128, (p, put) =>
            {
                put(RoundBox(p, new Vector2(0.47f, 0.47f), 0.12f), Hex("21BFB0"), true);
                put(RoundBox(p - new Vector2(-0.16f, 0.24f), new Vector2(0.18f, 0.05f), 0.05f), Hex("8EEDE3"), false);
            }), 30),
            ["Art/Tiles/rope"] = () => Rope(256, 48),
            // Nền màn hình: trời xanh nhạt / đêm, chấm mây và sao rất nhạt
            ["Art/Theme/cats_bg"] = () => Motif(256, Hex("FFF4E6"), new Color(0.88f, 0.42f, 0.34f, 0.12f), 0),
            ["Art/Theme/cats_bg_dark"] = () => Motif(256, Hex("2A211C"), new Color(1f, 0.6f, 0.5f, 0.08f), 0),
            ["Art/Theme/forest_bg"] = () => Motif(256, Hex("DCEDD0"), new Color(0.18f, 0.42f, 0.2f, 0.12f), 1),
            ["Art/Theme/forest_bg_dark"] = () => Motif(256, Hex("17241A"), new Color(0.6f, 0.85f, 0.6f, 0.08f), 1),
            ["Art/Theme/ocean_bg"] = () => Motif(256, Hex("CFF1F5"), new Color(1f, 1f, 1f, 0.55f), 2),
            ["Art/Theme/ocean_bg_dark"] = () => Motif(256, Hex("0E2235"), new Color(0.6f, 0.85f, 1f, 0.08f), 2),
            ["Art/Theme/bg_light"] = () => Sky(512, Hex("D9F1FB"), new Color(1, 1, 1, 0.55f)),
            ["Art/Theme/bg_dark"] = () => Sky(512, Hex("0F1B2D"), new Color(1, 1, 1, 0.06f)),
        };

        private static readonly Dictionary<string, Sprite> Cache = new();

        /// <summary>Tạo lại sprite với viền 9 phần: góc giữ nguyên hình, chỉ phần giữa giãn theo cỡ ô.</summary>
        private static Sprite Sliced(Sprite sprite, int border) => Sprite.Create(sprite.texture, sprite.rect, new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));

        public static bool TryGet(string path, out Sprite sprite)
        {
            if (Cache.TryGetValue(path, out sprite)) return sprite != null;
            if (!Builders.TryGetValue(path, out var build)) return false;
            sprite = build();
            Cache[path] = sprite;
            return true;
        }

        // ---------- Vẽ ----------

        /// <summary>Một lớp hình: khoảng cách có dấu, màu nền, có viền đen hay không.</summary>
        private delegate void Put(float distance, Color fill, bool outline);

        private static Sprite Icon(Func<Vector2, float> shape, Color color) => Paint(160, (p, put) =>
        {
            put(shape(p), color, true);
            // Vệt sáng: cùng hình, thu nhỏ, lệch lên trái, chỉ lấy phần nằm trong hình.
            var hi = Mathf.Max(shape(p * 1.0f + new Vector2(0.09f, -0.09f)) + 0.15f, shape(p));
            put(Mathf.Max(hi, -(shape(p) + 0.05f)), Color.Lerp(color, Color.white, 0.45f), false);
        });

        private static Sprite Paint(int size, Action<Vector2, Put> draw) => Paint(size, size, draw);

        private static Sprite Paint(int width, int height, Action<Vector2, Put> draw) => Paint(width, height, draw, Stroke);

        /// <summary>Tô các lớp theo thứ tự với khử răng cưa 2×2; toạ độ p tính từ tâm, cạnh ngắn = 1; stroke = độ dày nét viền.</summary>
        private static Sprite Paint(int width, int height, Action<Vector2, Put> draw, float stroke)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color[width * height];
            var unit = Mathf.Min(width, height);
            for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var sum = Color.clear;
                for (var s = 0; s < 4; s++)
                {
                    var px = x + 0.25f + 0.5f * (s % 2);
                    var py = y + 0.25f + 0.5f * (s / 2);
                    var p = new Vector2((px - width / 2f) / unit, (py - height / 2f) / unit);
                    var c = Color.clear;
                    draw(p, (d, fill, outline) =>
                    {
                        if (outline && d < stroke * 0.5f && d > -stroke * 0.5f) c = Over(c, Ink);
                        else if (d < (outline ? -stroke * 0.5f : 0f))
                        {
                            // Khối có viền: tối dần về phía dưới, sáng nhẹ phía trên để có chiều sâu.
                            var f = fill;
                            if (outline)
                            {
                                f = Color.Lerp(f, f * 0.8f, Mathf.Clamp01(-p.y * 2.2f));
                                f = Color.Lerp(f, Color.white, 0.14f * Mathf.Clamp01(p.y * 2.2f));
                                f.a = fill.a;
                            }
                            c = Over(c, f);
                        }
                    });
                    sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
                }
                pixels[y * width + x] = sum.a > 0 ? new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, sum.a / 4f) : Color.clear;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        private static Color Over(Color under, Color top)
        {
            var a = top.a + under.a * (1 - top.a);
            if (a <= 0) return Color.clear;
            var c = (top * top.a + under * under.a * (1 - top.a)) / a;
            c.a = a;
            return c;
        }

        // ---------- Hình ghép ----------

        private static void IslandShape(Vector2 p, Put put)
        {
            put(Blob(p, 0.46f, 0.025f, 7), Hex("F6D58C"), true);              // bãi cát
            put(Blob(p + new Vector2(0.02f, -0.02f), 0.3f, 0.03f, 6), Hex("7CC24F"), true); // cỏ
            put(Circle(p - new Vector2(-0.12f, 0.1f), 0.08f), Hex("5FA83C"), true);         // bụi cây
            put(Circle(p - new Vector2(0.24f, -0.3f), 0.035f), Hex("B8BEC6"), true);        // đá nhỏ
        }

        private static void SignShape(Vector2 p, Put put)
        {
            put(Circle(p, 0.47f), Hex("B9773F"), true);  // viền gỗ
            put(Circle(p, 0.37f), Hex("F0C27C"), true);  // mặt gỗ
            put(Circle(p - new Vector2(-0.3f, 0.3f), 0.03f), Ink, false);
            put(Circle(p - new Vector2(0.3f, -0.3f), 0.03f), Ink, false);
        }

        private static void Lifebuoy(Vector2 p, Put put)
        {
            var ring = Mathf.Abs(p.magnitude - 0.32f) - 0.13f;
            put(ring, Color.white, true);
            var angle = Mathf.Atan2(p.y, p.x) + Mathf.PI / 4f;
            var red = Mathf.Repeat(angle, Mathf.PI / 2f) < Mathf.PI / 4f;
            if (red) put(ring + Stroke * 0.5f, Hex("E5484D"), false);
        }

        private static void PipeArm(Vector2 p, Put put)
        {
            put(RoundBox(p, new Vector2(0.4f, 1.6f), 0.02f), Hex("D9874A"), true);
            put(RoundBox(p - new Vector2(-0.16f, 0), new Vector2(0.07f, 1.55f), 0.05f), Hex("F2B07C"), false);
            put(RoundBox(p - new Vector2(0, -1.42f), new Vector2(0.48f, 0.12f), 0.04f), Hex("E6B84A"), true); // khớp ở đầu ống
        }

        private static void Joint(Vector2 p, Put put)
        {
            put(Circle(p, 0.45f), Hex("E6B84A"), true);
            put(Circle(p, 0.22f), Hex("6B4426"), true);
        }

        private static void Valve(Vector2 p, Put put)
        {
            var ring = Mathf.Abs(p.magnitude - 0.38f) - 0.07f;
            var spokes = float.MaxValue;
            for (var i = 0; i < 3; i++)
            {
                var a = i * Mathf.PI / 3f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                spokes = Mathf.Min(spokes, Capsule(p, dir * -0.36f, dir * 0.36f, 0.045f));
            }
            put(Mathf.Min(ring, spokes), Hex("E5484D"), true);
            put(Circle(p, 0.13f), Hex("E6B84A"), true);
        }

        private static void Pump(Vector2 p, Put put)
        {
            put(Circle(p, 0.44f), Hex("3E8EDB"), true);
            put(Circle(p - new Vector2(-0.14f, 0.16f), 0.1f), Hex("8FC3F2"), false);
            put(Drop(p * 2.4f) / 2.4f, Color.white, true);
        }

        /// <summary>Luyện tập: cuốn sổ ô lưới có dấu tích, cây bút chì nằm chéo.</summary>
        private static void ModeTraining(Vector2 p, Put put)
        {
            var page = RoundBox(p - new Vector2(-0.06f, 0.02f), new Vector2(0.3f, 0.36f), 0.06f);
            put(page, Color.white, true);
            var q = p - new Vector2(-0.06f, 0.02f);
            var grid = Mathf.Min(Mathf.Abs(Mathf.Repeat(q.x + 0.3f, 0.2f) - 0.1f), Mathf.Abs(Mathf.Repeat(q.y + 0.36f, 0.24f) - 0.12f));
            put(Mathf.Max(0.012f - Mathf.Abs(grid - 0.1f), page + 0.04f), Hex("A9C7D6"), false);
            put(Mathf.Max(Capsule(q, new Vector2(-0.16f, 0.08f), new Vector2(-0.08f, 0f), 0.035f), -1f) , Hex("39B86A"), false);
            put(Capsule(q, new Vector2(-0.08f, 0f), new Vector2(0.08f, 0.18f), 0.035f), Hex("39B86A"), false);
            var pen = Rotate(p - new Vector2(0.18f, -0.12f), -0.75f);
            put(RoundBox(pen, new Vector2(0.07f, 0.3f), 0.03f), Hex("FFC933"), true);
            put(RoundBox(pen - new Vector2(0, 0.27f), new Vector2(0.07f, 0.06f), 0.03f), Hex("FF8FB1"), true);
            put(Mathf.Max(Triangle(Rotate(pen - new Vector2(0, -0.36f), Mathf.PI), 0.08f), -1f), Hex("F2D3A6"), true);
        }

        /// <summary>Gói đề: ba lá bài xòe ra, lá trước có ngôi sao.</summary>
        private static void ModePacks(Vector2 p, Put put)
        {
            put(RoundBox(Rotate(p - new Vector2(-0.16f, 0.02f), 0.32f), new Vector2(0.2f, 0.28f), 0.05f), Hex("FF8A3D"), true);
            put(RoundBox(Rotate(p - new Vector2(0.16f, 0.02f), -0.32f), new Vector2(0.2f, 0.28f), 0.05f), Hex("9B6BE0"), true);
            var front = p - new Vector2(0, -0.04f);
            put(RoundBox(front, new Vector2(0.21f, 0.29f), 0.05f), Hex("2E8FE0"), true);
            put(RoundBox(front, new Vector2(0.15f, 0.23f), 0.03f), Hex("5FB0F2"), false);
            put(Star(front, 0.13f, 0.06f), Hex("FFC933"), true);
        }

        private static void ModeTrophy(Vector2 p, Put put)
        {
            var cup = Mathf.Max(Circle(p - new Vector2(0, 0.08f), 0.3f), p.y - 0.28f);
            var handles = Mathf.Min(Mathf.Abs(Circle(p - new Vector2(-0.3f, 0.12f), 0.12f)) - 0.035f,
                Mathf.Abs(Circle(p - new Vector2(0.3f, 0.12f), 0.12f)) - 0.035f);
            put(handles, Hex("FFC933"), true);
            put(cup, Hex("FFC933"), true);
            put(RoundBox(p - new Vector2(0, -0.3f), new Vector2(0.06f, 0.1f), 0.02f), Hex("E0A52A"), true);
            put(RoundBox(p - new Vector2(0, -0.42f), new Vector2(0.2f, 0.05f), 0.03f), Hex("B9773F"), true);
            put(Star(p - new Vector2(0, 0.06f), 0.13f, 0.06f), Color.white, false);
        }

        private static void ModeGallery(Vector2 p, Put put)
        {
            put(RoundBox(p, new Vector2(0.42f, 0.34f), 0.05f), Hex("B9773F"), true);
            put(RoundBox(p, new Vector2(0.33f, 0.25f), 0.02f), Hex("BDE8FA"), true);
            put(Mathf.Max(Triangle(p - new Vector2(-0.08f, -0.12f), 0.2f), RoundBox(p, new Vector2(0.33f, 0.25f), 0.02f)), Hex("39B86A"), false);
            put(Circle(p - new Vector2(0.18f, 0.1f), 0.06f), Hex("FFC933"), false);
        }

        private static void ModeCrown(Vector2 p, Put put)
        {
            var body = RoundBox(p - new Vector2(0, -0.12f), new Vector2(0.36f, 0.16f), 0.04f);
            var spikes = Mathf.Min(Mathf.Min(Triangle(p - new Vector2(-0.26f, 0.12f), 0.2f), Triangle(p - new Vector2(0.26f, 0.12f), 0.2f)),
                Triangle(p - new Vector2(0, 0.16f), 0.24f));
            put(Mathf.Min(body, spikes), Hex("FFC933"), true);
            put(Circle(p - new Vector2(0, -0.12f), 0.07f), Hex("E5484D"), true);
            foreach (var x in new[] { -0.3f, 0f, 0.3f })
                put(Circle(p - new Vector2(x, x == 0 ? 0.42f : 0.34f), 0.05f), Hex("FFC933"), true);
        }

        /// <summary>Cầu gỗ nhìn từ trên: các tấm ván ngang lặp đều (liền mạch khi lặp), dây thừng hai mép.</summary>
        private static Sprite Strip(int width, int height, int lanes) => Paint(width, height, (p, put) =>
        {
            var u = (p.x + width / 2f / height) * height;   // toạ độ ngang theo pixel
            var v = p.y * height;                            // toạ độ dọc theo pixel (0 = giữa)
            var laneHeight = (height - 8f) / lanes;
            for (var lane = 0; lane < lanes; lane++)
            {
                var cy = -height / 2f + 4 + laneHeight * (lane + 0.5f);
                var plank = Mathf.Repeat(u, 32f) - 16f;
                var box = RoundBoxPx(new Vector2(plank, v - cy), new Vector2(12.5f, laneHeight / 2f - 4f), 3f);
                put(box / height, Repeatable(u, 32f) ? Hex("D69A5C") : Hex("C98A4C"), true);
            }
            foreach (var edge in new[] { -height / 2f + 4f, height / 2f - 4f })
                put((Mathf.Abs(v - edge) - 2.6f) / height, Hex("F2D9A6"), true);
        });

        private static bool Repeatable(float u, float period) => Mathf.FloorToInt(u / period) % 2 == 0;

        private static Sprite Rope(int width, int height) => Paint(width, height, (p, put) =>
        {
            var v = p.y * height;
            var band = (Mathf.Abs(v) - height * 0.3f) / height;
            put(band, Hex("E9C98F"), true);
            var u = (p.x + width / 2f / height) * height;
            var twist = Mathf.Repeat(u + v * 0.8f, 16f) - 8f;
            if (Mathf.Abs(twist) < 1.6f) put(band + Stroke, Hex("B8935A"), false);
        });

        /// <summary>Mặt nước / sóng: nền phẳng và vài nét sóng cong trắng, lặp liền mạch.</summary>
        private static Sprite Pattern(int size, Color background, int count, float alpha)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            var rng = new System.Random(17);
            var waves = new List<Vector2>();
            for (var i = 0; i < count; i++) waves.Add(new Vector2((float)rng.NextDouble() * size, (float)rng.NextDouble() * size));
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var c = background;
                foreach (var w in waves)
                for (var ox = -1; ox <= 1; ox++)
                for (var oy = -1; oy <= 1; oy++)
                {
                    var dx = x - (w.x + ox * size);
                    var dy = y - (w.y + oy * size);
                    if (Mathf.Abs(dx) > 34 || Mathf.Abs(dy) > 14) continue;
                    var curve = dy - 7f * Mathf.Sin(dx / 34f * Mathf.PI);
                    var cover = Mathf.Clamp01(2.2f - Mathf.Abs(curve)) * Mathf.Clamp01((34 - Mathf.Abs(dx)) / 6f);
                    if (cover > 0) c = Color.Lerp(c, new Color(1, 1, 1, alpha), cover);
                }
                pixels[y * size + x] = c;
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Nền có hoa văn nhỏ lặp liền mạch: 0 = dấu chân mèo, 1 = cây thông, 2 = bong bóng.</summary>
        private static Sprite Motif(int size, Color background, Color ink, int kind)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            var spots = new[] { new Vector2(0.22f, 0.25f), new Vector2(0.72f, 0.7f), new Vector2(0.75f, 0.18f), new Vector2(0.2f, 0.78f) };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var cover = 0f;
                foreach (var s in spots)
                for (var ox = -1; ox <= 1; ox++)
                for (var oy = -1; oy <= 1; oy++)
                {
                    var p = new Vector2((x + 0.5f) / size - s.x - ox, (y + 0.5f) / size - s.y - oy) * 7f; // một hoa văn ~1/7 ô
                    if (Mathf.Abs(p.x) > 1f || Mathf.Abs(p.y) > 1f) continue;
                    float d;
                    if (kind == 0)
                    {
                        d = Circle(p - new Vector2(0, -0.2f), 0.36f);
                        foreach (var t in new[] { new Vector2(-0.42f, 0.25f), new Vector2(-0.15f, 0.5f), new Vector2(0.15f, 0.5f), new Vector2(0.42f, 0.25f) })
                            d = Mathf.Min(d, Circle(p - t, 0.14f));
                    }
                    else if (kind == 1)
                        d = Mathf.Min(Polygon(p - new Vector2(0, 0.1f), 3, 0.62f, Mathf.PI / 2f), RoundBox(p - new Vector2(0, -0.55f), new Vector2(0.09f, 0.14f), 0.03f));
                    else
                        d = Mathf.Abs(Circle(p, 0.42f)) - 0.07f;
                    cover = Mathf.Max(cover, Mathf.Clamp01(0.5f - d * size / 7f));
                }
                pixels[y * size + x] = Color.Lerp(background, new Color(ink.r, ink.g, ink.b, 1f), cover * ink.a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Nền trời: màu phẳng với vài đám mây (hoặc sao) rất nhạt, lặp liền mạch.</summary>
        private static Sprite Sky(int size, Color background, Color cloud)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear };
            var pixels = new Color[size * size];
            var puffs = new[] { new Vector3(120, 380, 46), new Vector3(170, 392, 58), new Vector3(225, 380, 42), new Vector3(380, 140, 40), new Vector3(425, 150, 52), new Vector3(470, 138, 36) };
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var inside = 0f;
                foreach (var c in puffs)
                    inside = Mathf.Max(inside, Mathf.Clamp01(c.z - new Vector2(x - c.x, y - c.y).magnitude + 0.5f));
                pixels[y * size + x] = Color.Lerp(background, new Color(cloud.r, cloud.g, cloud.b, 1), inside * cloud.a);
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        // ---------- Hàm khoảng cách có dấu (âm = bên trong) ----------

        private static float Circle(Vector2 p, float r) => p.magnitude - r;

        private static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }

        private static float RoundBoxPx(Vector2 p, Vector2 half, float r) => RoundBox(p, half, r);

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            var h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        private static float Diamond(Vector2 p, float w, float h) => (Mathf.Abs(p.x) / w + Mathf.Abs(p.y) / h - 1f) * Mathf.Min(w, h) * 0.7f;

        private static float Triangle(Vector2 p, float r) => Polygon(p - new Vector2(0, -0.04f), 3, r, Mathf.PI / 2f);

        /// <summary>Đa giác đều bán kính r (khoảng cách xấp xỉ theo các cạnh).</summary>
        private static float Polygon(Vector2 p, int sides, float r, float rotation)
        {
            var d = float.MinValue;
            var apothem = r * Mathf.Cos(Mathf.PI / sides);
            for (var i = 0; i < sides; i++)
            {
                var a = rotation + (i + 0.5f) * 2f * Mathf.PI / sides;
                d = Mathf.Max(d, Vector2.Dot(p, new Vector2(Mathf.Cos(a), Mathf.Sin(a))) - apothem);
            }
            return d;
        }

        /// <summary>Ngôi sao 5 cánh (công thức khoảng cách tới sao của Inigo Quilez), đỉnh hướng lên.</summary>
        private static float Star(Vector2 p, float r, float inner)
        {
            var rf = inner / r;
            var k1 = new Vector2(0.809016994375f, -0.587785252292f);
            var k2 = new Vector2(-k1.x, k1.y);
            p.x = Mathf.Abs(p.x);
            p -= 2f * Mathf.Max(Vector2.Dot(k1, p), 0f) * k1;
            p -= 2f * Mathf.Max(Vector2.Dot(k2, p), 0f) * k2;
            p.x = Mathf.Abs(p.x);
            p.y -= r;
            var ba = rf * new Vector2(-k1.y, k1.x) - new Vector2(0, 1);
            var h = Mathf.Clamp(Vector2.Dot(p, ba) / Vector2.Dot(ba, ba), 0f, r);
            return (p - ba * h).magnitude * Mathf.Sign(p.y * ba.x - p.x * ba.y);
        }

        private static float Heart(Vector2 p)
        {
            p = new Vector2(Mathf.Abs(p.x), p.y + 0.3f) * 1.45f;
            float d;
            if (p.y + p.x > 1f) d = (p - new Vector2(0.25f, 0.75f)).magnitude - Mathf.Sqrt(2f) / 4f;
            else d = Mathf.Sqrt(Mathf.Min((p - new Vector2(0, 1)).sqrMagnitude, (p - 0.5f * Mathf.Max(p.x + p.y, 0f) * Vector2.one).sqrMagnitude))
                     * Mathf.Sign(p.x - p.y);
            return d / 1.45f;
        }

        private static float Drop(Vector2 p)
        {
            var body = Circle(p - new Vector2(0, -0.1f), 0.28f);
            var tip = Mathf.Max(Polygon(p - new Vector2(0, 0.1f), 3, 0.34f, Mathf.PI / 2f), -(p.y + 0.02f));
            return Mathf.Min(body, tip);
        }

        /// <summary>Hình tròn gợn nhẹ (bãi cát, bãi cỏ) cho tự nhiên.</summary>
        private static float Blob(Vector2 p, float r, float wobble, int lobes) =>
            p.magnitude - r - wobble * Mathf.Sin(Mathf.Atan2(p.y, p.x) * lobes + 0.6f);

        private static Vector2 Rotate(Vector2 p, float a) =>
            new(p.x * Mathf.Cos(a) - p.y * Mathf.Sin(a), p.x * Mathf.Sin(a) + p.y * Mathf.Cos(a));

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out var c);
            return c;
        }
    }
}
