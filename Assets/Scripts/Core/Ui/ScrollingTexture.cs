using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Kết cấu lặp lại trôi chậm (mặt nước, sóng): dịch uvRect của RawImage theo thời gian,
    /// cỡ mỗi mảng lặp tính theo đơn vị canvas để không bị kéo giãn khi khung đổi cỡ.
    /// </summary>
    [RequireComponent(typeof(RawImage))]
    public sealed class ScrollingTexture : MonoBehaviour
    {
        /// <summary>Tốc độ trôi (số mảng lặp mỗi giây).</summary>
        public Vector2 Speed = new(0.01f, 0.004f);

        /// <summary>Cỡ một mảng lặp (đơn vị canvas).</summary>
        public float Tile = 360f;

        /// <summary>Biên độ dập dềnh lên xuống (số mảng lặp).</summary>
        public float Bob;

        private RawImage _image;
        private float _time;

        private void Awake() => _image = GetComponent<RawImage>();

        private void OnEnable() => Apply();

        private void Update()
        {
            _time += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            if (_image == null) return;
            var r = ((RectTransform)transform).rect;
            var x = Mathf.Repeat(_time * Speed.x, 1f);
            var y = Mathf.Repeat(_time * Speed.y + Mathf.Sin(_time * 0.9f) * Bob, 1f);
            _image.uvRect = new Rect(x, y, Mathf.Max(0.01f, r.width / Tile), Mathf.Max(0.01f, r.height / Tile));
        }
    }

    /// <summary>
    /// Dải ảnh lặp theo chiều dài (dây thừng, cầu gỗ): ảnh nằm ngang được lặp không kéo méo, dải dọc thì xoay 90°.
    /// Khung là RectTransform của object này; ảnh là con.
    /// </summary>
    public sealed class TiledStrip : MonoBehaviour
    {
        public RectTransform Child;
        public Image Image;
        public bool Vertical;

        public static Image Create(RectTransform frame, Sprite sprite, bool vertical)
        {
            var strip = frame.gameObject.AddComponent<TiledStrip>();
            var child = UiFactory.Rect("Strip", frame);
            child.anchorMin = child.anchorMax = new Vector2(0.5f, 0.5f);
            if (vertical) child.localRotation = Quaternion.Euler(0, 0, 90);
            var image = child.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Tiled;
            image.raycastTarget = false;
            strip.Child = child;
            strip.Image = image;
            strip.Vertical = vertical;
            strip.Fit();
            return image;
        }

        private void OnRectTransformDimensionsChange() => Fit();

        public void Fit()
        {
            if (Child == null || Image == null) return;
            var r = ((RectTransform)transform).rect;
            var length = Vertical ? r.height : r.width;
            var thickness = Vertical ? r.width : r.height;
            Child.sizeDelta = new Vector2(length, thickness);
            if (Image.sprite != null && thickness > 1f) Image.pixelsPerUnitMultiplier = Image.sprite.rect.height / thickness;
        }
    }
}
