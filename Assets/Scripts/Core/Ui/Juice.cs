using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Lớp hiệu ứng hạt phủ trên màn chơi: bắn hạt khi đổi ô, gợn sóng chỗ chạm, pháo giấy khi thắng.
    /// Mọi hạt không nhận chạm (raycastTarget = false) nên không bao giờ cản thao tác chơi.
    /// </summary>
    public sealed class FxLayer : MonoBehaviour
    {
        private struct Particle
        {
            public Image Image;
            public Vector2 Velocity;
            public float Gravity, Spin, Life, Age, Size, Grow, Drag;
            public Color Color;
        }

        private readonly List<Particle> _live = new();
        private readonly Stack<Image> _pool = new();
        private RectTransform _rt;

        /// <summary>Lớp hiệu ứng của màn chơi đang mở (bàn chơi các trò dùng để bắn hạt riêng).</summary>
        public static FxLayer Current { get; private set; }

        public static FxLayer Create(Transform parent)
        {
            var rt = UiFactory.Stretch(UiFactory.Rect("Fx", parent));
            var layer = rt.gameObject.AddComponent<FxLayer>();
            layer._rt = rt;
            Current = layer;
            return layer;
        }

        private void OnDestroy()
        {
            if (Current == this) Current = null;
        }

        /// <summary>Bản tươi đậm của một màu (màu vùng pastel) để hạt và giấy màu nổi trên nền.</summary>
        public static Color Vivid(Color c)
        {
            Color.RGBToHSV(c, out var h, out var s, out var v);
            return Color.HSVToRGB(h, Mathf.Clamp(s * 1.7f + 0.15f, 0.45f, 0.9f), Mathf.Max(v, 0.85f));
        }

        /// <summary>Tâm của một RectTransform bất kỳ, đổi sang tọa độ của lớp hiệu ứng.</summary>
        public Vector2 LocalOf(RectTransform target) =>
            _rt.InverseTransformPoint(target.TransformPoint(target.rect.center));

        /// <summary>Điểm chuẩn hóa (0..1) trong một RectTransform, đổi sang tọa độ của lớp hiệu ứng.</summary>
        public Vector2 LocalOf(RectTransform target, Vector2 normalized)
        {
            var r = target.rect;
            return _rt.InverseTransformPoint(target.TransformPoint(new Vector2(r.xMin + r.width * normalized.x, r.yMin + r.height * normalized.y)));
        }

        public Vector2 ScreenToLocal(Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, screen, null, out var p);
            return p;
        }

        public void Spawn(Vector2 pos, Sprite sprite, Color color, float size, Vector2 velocity, float life,
            float gravity = 0f, float spin = 0f, float grow = 0f, float drag = 0f, float aspect = 1f)
        {
            var image = _pool.Count > 0 ? _pool.Pop() : NewImage();
            image.gameObject.SetActive(true);
            image.sprite = sprite;
            image.color = color;
            var rt = image.rectTransform;
            rt.SetAsLastSibling();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size * aspect);
            rt.localScale = Vector3.one;
            rt.localEulerAngles = new Vector3(0, 0, Random.Range(0f, 360f) * (spin != 0f ? 1f : 0f));
            _live.Add(new Particle
            {
                Image = image, Velocity = velocity, Gravity = gravity, Spin = spin, Life = life, Size = size, Grow = grow,
                Drag = drag, Color = color,
            });
        }

        /// <summary>Hạt bắn tung ra mọi hướng từ một điểm rồi rơi và mờ dần.</summary>
        public void Burst(Vector2 pos, Sprite sprite, IReadOnlyList<Color> colors, int count, float speed, float size,
            float life = 0.55f, float gravity = -1400f)
        {
            for (var i = 0; i < count; i++)
            {
                var angle = Random.Range(0f, Mathf.PI * 2f);
                var v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * speed * Random.Range(0.45f, 1f) + new Vector2(0, speed * 0.35f);
                Spawn(pos, sprite, colors[i % colors.Count], size * Random.Range(0.6f, 1.1f), v, life * Random.Range(0.8f, 1.2f),
                    gravity, Random.Range(-540f, 540f), 0f, 1.5f);
            }
        }

        /// <summary>Vòng gợn sóng lan ra ở chỗ vừa chạm.</summary>
        public void Ripple(Vector2 pos, Sprite ring, Color color, float size) =>
            Spawn(pos, ring, color, size, Vector2.zero, 0.38f, 0f, 0f, 1.6f);

        /// <summary>Pháo giấy: các mảnh giấy màu bắn lên từ đáy một vùng, xoay tít rồi rơi xuống.</summary>
        public void Confetti(RectTransform area, IReadOnlyList<Color> colors, int count)
        {
            var r = area.rect;
            for (var i = 0; i < count; i++)
            {
                var from = LocalOf(area, new Vector2(Random.Range(0.1f, 0.9f), Random.Range(0.0f, 0.2f)));
                var v = new Vector2(Random.Range(-0.55f, 0.55f) * r.width, Random.Range(1.6f, 2.6f) * r.height);
                Spawn(from, null, colors[i % colors.Count], Random.Range(18f, 30f), v, Random.Range(1.1f, 1.6f),
                    -r.height * 3.2f, Random.Range(-720f, 720f), 0f, 1.2f, Random.Range(0.45f, 0.8f));
            }
        }

        private Image NewImage()
        {
            var go = new GameObject("P", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(_rt, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            var rt = image.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            return image;
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            for (var i = _live.Count - 1; i >= 0; i--)
            {
                var p = _live[i];
                p.Age += dt;
                if (p.Age >= p.Life || p.Image == null)
                {
                    if (p.Image != null)
                    {
                        p.Image.gameObject.SetActive(false);
                        _pool.Push(p.Image);
                    }
                    _live.RemoveAt(i);
                    continue;
                }
                var t = p.Age / p.Life;
                p.Velocity *= 1f / (1f + p.Drag * dt);
                p.Velocity.y += p.Gravity * dt;
                var rt = p.Image.rectTransform;
                rt.anchoredPosition += p.Velocity * dt;
                if (p.Spin != 0f) rt.localEulerAngles += new Vector3(0, 0, p.Spin * dt);
                var s = 1f + p.Grow * t;
                rt.localScale = new Vector3(s, s, 1f);
                var c = p.Color;
                c.a *= t < 0.6f ? 1f : 1f - (t - 0.6f) / 0.4f;
                p.Image.color = c;
                _live[i] = p;
            }
        }
    }

    /// <summary>
    /// Nảy "squash and stretch" cho một ô: phồng ra rồi về đúng cỡ cũ. Nếu trong lúc nảy trò chơi tự đổi cỡ ô
    /// (ví dụ thu nhỏ để ẩn) thì dừng ngay và để nguyên cỡ trò chơi đặt.
    /// </summary>
    public sealed class Punch : MonoBehaviour
    {
        private Vector3 _base;
        private Vector3 _last;
        private float _t = -1f, _delay, _amount, _duration;

        public static void Play(Transform target, float amount = 0.16f, float duration = 0.3f, float delay = 0f)
        {
            if (target == null || !target.gameObject.activeInHierarchy) return;
            if (!target.TryGetComponent(out Punch punch)) punch = target.gameObject.AddComponent<Punch>();
            punch.Begin(amount, duration, delay);
        }

        private void Begin(float amount, float duration, float delay)
        {
            if (_t < 0f) _base = transform.localScale;
            if (_base.x <= 0.01f) return;
            _t = 0f;
            _delay = delay;
            _amount = amount;
            _duration = duration;
            _last = transform.localScale;
        }

        private void LateUpdate()
        {
            if (_t < 0f) return;
            if (transform.localScale != _last) { _t = -1f; return; } // trò chơi vừa tự đổi cỡ: nhường
            if (_delay > 0f) { _delay -= Time.unscaledDeltaTime; return; }
            _t += Time.unscaledDeltaTime / _duration;
            if (_t >= 1f)
            {
                transform.localScale = _base;
                _t = -1f;
                return;
            }
            // Phồng ngang trước, dọc sau, tắt dần: cảm giác dẻo như thạch.
            var wave = Mathf.Sin(_t * Mathf.PI * 2f) * (1f - _t);
            var sx = 1f + _amount * (Mathf.Sin(_t * Mathf.PI) + 0.4f * wave);
            var sy = 1f + _amount * (Mathf.Sin(_t * Mathf.PI) - 0.4f * wave);
            transform.localScale = new Vector3(_base.x * sx, _base.y * sy, _base.z);
            _last = transform.localScale;
        }
    }

    /// <summary>Con vật trên mép bàn chơi: nhún nhẹ liên tục, nhảy cẫng lên khi người chơi đi một nước hoặc thắng.</summary>
    public sealed class MascotBounce : MonoBehaviour
    {
        private RectTransform _rt;
        private Vector2 _base;
        private float _hopT = -1f, _hopHeight, _hopDuration;
        private int _hopsLeft;
        private float _phase;

        /// <summary>Hệ số bù do khung cha (nút đang nhún) đặt vào, để con vật không bị bóp méo theo khung.</summary>
        internal Vector2 Compensate = Vector2.one;

        private void Awake()
        {
            _rt = (RectTransform)transform;
            _base = _rt.anchoredPosition;
            _phase = Random.Range(0f, 10f); // nhiều con vật cùng màn hình không nhún đồng loạt
        }

        public void Hop(float height = 26f, int times = 1, float duration = 0.32f)
        {
            if (_hopT >= 0f && _hopHeight >= height && times <= _hopsLeft + 1) return;
            _hopT = 0f;
            _hopHeight = height;
            _hopsLeft = times - 1;
            _hopDuration = duration;
        }

        private void Update()
        {
            var y = Mathf.Sin(Time.unscaledTime * 2.4f + _phase) * 3f;
            var squash = 1f + Mathf.Sin(Time.unscaledTime * 2.4f + _phase) * 0.02f;
            var tilt = 0f;
            if (_hopT >= 0f)
            {
                _hopT += Time.unscaledDeltaTime / _hopDuration;
                if (_hopT >= 1f)
                {
                    if (_hopsLeft-- > 0) _hopT = 0f;
                    else _hopT = -1f;
                }
                if (_hopT >= 0f)
                {
                    y += Mathf.Sin(_hopT * Mathf.PI) * _hopHeight;
                    squash = _hopT < 0.15f ? 1f - _hopT * 0.8f : 1f + Mathf.Sin(_hopT * Mathf.PI) * 0.08f;
                    tilt = Mathf.Sin(_hopT * Mathf.PI * 2f) * 6f;
                }
            }
            _rt.anchoredPosition = _base + new Vector2(0, y);
            _rt.localScale = new Vector3((2f - squash) * Compensate.x, squash * Compensate.y, 1f);
            _rt.localEulerAngles = new Vector3(0, 0, tilt);
        }
    }

    /// <summary>Lắc lư khi đi sai: xoay qua lại quanh tâm, tắt dần.</summary>
    public sealed class Wobble : MonoBehaviour
    {
        private float _t = -1f, _strength;

        public static void Play(Transform target, float degrees = 3f)
        {
            if (!target.TryGetComponent(out Wobble w)) w = target.gameObject.AddComponent<Wobble>();
            w._t = 0f;
            w._strength = degrees;
        }

        private void Update()
        {
            if (_t < 0f) return;
            _t += Time.unscaledDeltaTime / 0.45f;
            if (_t >= 1f)
            {
                transform.localEulerAngles = Vector3.zero;
                _t = -1f;
                return;
            }
            transform.localEulerAngles = new Vector3(0, 0, Mathf.Sin(_t * Mathf.PI * 7f) * _strength * (1f - _t));
        }
    }

    /// <summary>
    /// Viền mảnh của từng ô lưới, nằm đúng trong khe giữa các ô (màu đường kẻ). Lưới vốn kẻ bằng khe hở,
    /// ô nảy to sẽ che mất khe nên trông như mất viền; viền này đi theo ô nên ô phóng to vẫn có viền.
    /// </summary>
    public sealed class GridEdge : MonoBehaviour
    {
        private System.IDisposable _subscription;

        public static bool Attach(RectTransform cell, ThemeService theme)
        {
            if (cell == null) return false;
            if (cell.Find("GridEdge") != null) return true;
            // Thẻ / ô đã có viền riêng (Outline, InkOutline) hoặc ô trong suốt thì không thêm.
            if (!cell.TryGetComponent(out Image body) || body.color.a < 0.05f) return false;
            if (cell.GetComponent<InkOutline>() != null || cell.GetComponent<Outline>() != null) return false;
            var radius = body.type == Image.Type.Sliced && body.sprite != null ? Mathf.RoundToInt(body.sprite.border.x) : 1;
            var rt = UiFactory.Stretch(UiFactory.Rect("GridEdge", cell), -1.5f, -1.5f, -1.5f, -1.5f);
            rt.SetAsFirstSibling();
            rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = InkOutline.Ring(Mathf.Max(1, radius), 3);
            image.type = Image.Type.Sliced;
            image.fillCenter = false;
            image.raycastTarget = false;
            var edge = rt.gameObject.AddComponent<GridEdge>();
            edge._subscription = theme.IsDark.Subscribe(_ => image.color = theme.Get(ColorRole.Border));
            return true;
        }

        private void OnDestroy() => _subscription?.Dispose();
    }

    /// <summary>
    /// Viền mực đậm quanh một hình (thẻ, ô, nút màu) theo màu chữ chính của theme.
    /// Hình bo góc cắt 9 phần thì vẽ một vòng viền con nằm TRONG mép, cùng bán kính góc với nền,
    /// nên góc tròn trơn và không lấn sang ô bên cạnh; hình khác thì dùng Outline thường.
    /// </summary>
    public sealed class InkOutline : MonoBehaviour
    {
        private static readonly Dictionary<(int, int), Sprite> Rings = new();
        private System.IDisposable _subscription;

        public static Graphic Add(ThemeService theme, Graphic graphic, float width = 4f)
        {
            if (!graphic.TryGetComponent(out InkOutline ink)) ink = graphic.gameObject.AddComponent<InkOutline>();
            ink._subscription?.Dispose();
            Graphic result;
            if (graphic is Image { type: Image.Type.Sliced, sprite: { } sprite } image && sprite.border.x > 0f)
            {
                var old = graphic.transform.Find("InkRing");
                var ring = old != null ? old.GetComponent<Image>() : null;
                if (ring == null)
                {
                    var rt = UiFactory.Stretch(UiFactory.Rect("InkRing", graphic.transform));
                    rt.SetAsFirstSibling();
                    ring = rt.gameObject.AddComponent<Image>();
                    ring.raycastTarget = false;
                    rt.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
                }
                ring.sprite = Ring(Mathf.RoundToInt(sprite.border.x), Mathf.RoundToInt(width * 1.25f));
                ring.type = Image.Type.Sliced;
                ring.fillCenter = false;
                ring.pixelsPerUnitMultiplier = image.pixelsPerUnitMultiplier;
                if (graphic.TryGetComponent(out Outline stale)) Destroy(stale);
                ink._subscription = theme.IsDark.Subscribe(_ => ring.color = theme.Ink);
                result = ring;
            }
            else
            {
                if (!graphic.TryGetComponent(out Outline outline)) outline = graphic.gameObject.AddComponent<Outline>();
                outline.effectDistance = new Vector2(width, -width);
                outline.useGraphicAlpha = true;
                ink._subscription = theme.IsDark.Subscribe(_ => outline.effectColor = theme.Ink);
                result = graphic;
            }
            return result;
        }

        /// <summary>Vòng viền bo góc cùng hình học với Raster.RoundedRect(radius): nét dày <paramref name="thickness"/> vẽ vào trong.</summary>
        public static Sprite Ring(int radius, int thickness)
        {
            if (Rings.TryGetValue((radius, thickness), out var cached) && cached != null) return cached;
            radius = Mathf.Max(1, radius);
            var size = Mathf.Max(64, radius * 2 + 8);
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                var cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                // khoảng cách vào trong tính từ mép (mép thẳng: tới cạnh; góc: tới cung tròn)
                var inside = radius - d;
                var edge = Mathf.Min(Mathf.Min(x + 0.5f, size - x - 0.5f), Mathf.Min(y + 0.5f, size - y - 0.5f));
                if (d <= 0f) inside = edge;
                var outer = Mathf.Clamp01(inside + 0.5f);
                var inner = Mathf.Clamp01(thickness - inside + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(outer * inner * 255));
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, Vector4.one * Mathf.Max(radius, thickness + 2));
            Rings[(radius, thickness)] = sprite;
            return sprite;
        }

        private void OnDestroy() => _subscription?.Dispose();
    }
}
