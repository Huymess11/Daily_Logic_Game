using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Games.Isles
{
    /// <summary>
    /// Hình vẽ tay cho Isles (Resources/Art/Isles): cầu gỗ đơn, cầu đôi, hòn đảo và mặt nước.
    /// Thiếu file nào thì bàn quay về cách vẽ phẳng cũ.
    /// </summary>
    internal static class IslesArt
    {
        private static bool _loaded;
        public static Sprite BridgeSingle { get; private set; }
        public static Sprite BridgeDouble { get; private set; }
        public static Sprite Island { get; private set; }
        public static Sprite Water { get; private set; }
        public static Sprite Sign { get; private set; }

        public static bool Available
        {
            get
            {
                Load();
                return BridgeSingle != null && BridgeDouble != null && Island != null;
            }
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            BridgeSingle = Make("Art/Isles/bridge_single");
            BridgeDouble = Make("Art/Isles/bridge_double");
            Island = Make("Art/Isles/island");
            Water = Make("Art/Isles/water");
            Sign = Make("Art/Isles/sign");
        }

        private static Sprite Make(string path) => ArtResources.Sprite(path);

        private static Sprite MakeFromResources(string path)
        {
            var texture = Resources.Load<Texture2D>(path);
            if (texture == null) return null;
            texture.wrapMode = TextureWrapMode.Repeat;
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0,
                SpriteMeshType.FullRect);
        }
    }

    /// <summary>
    /// Một nhịp cầu vẽ bằng ảnh: ảnh nằm ngang được lặp theo chiều dài (không kéo méo ván cầu),
    /// cầu dọc thì xoay ảnh 90°. Khung (RectTransform của object này) do IslesLinkView.Place đặt.
    /// </summary>
    public sealed class IslesBridgeArt : MonoBehaviour
    {
        internal RectTransform Child;
        internal Image Image;
        internal bool Vertical;

        private void OnRectTransformDimensionsChange() => Fit();

        internal void Fit()
        {
            if (Child == null || Image == null) return;
            var r = ((RectTransform)transform).rect;
            var length = Vertical ? r.height : r.width;
            var thickness = Vertical ? r.width : r.height;
            Child.sizeDelta = new Vector2(length, thickness);
            if (Image.sprite != null && thickness > 1f)
                Image.pixelsPerUnitMultiplier = Image.sprite.rect.height / thickness;
        }
    }
}
