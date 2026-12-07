using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Giữ chữ trên một dòng: không xuống dòng, chữ quá dài so với khung thì tự thu cỡ (không nhỏ hơn MinSize).
    /// Dùng cho tên ngắn nằm trong hàng ngang chật, ví dụ tên game cạnh logo ở trang chủ.
    /// </summary>
    [RequireComponent(typeof(Text))]
    public sealed class FitTextWidth : MonoBehaviour
    {
        public int MaxSize = 60;
        public int MinSize = 30;

        private Text _text;
        private float _width = -1f;
        private string _content;

        public static FitTextWidth Add(Text text, int minSize)
        {
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.resizeTextForBestFit = false;
            var fit = text.gameObject.AddComponent<FitTextWidth>();
            fit.MaxSize = text.fontSize;
            fit.MinSize = minSize;
            return fit;
        }

        private void LateUpdate()
        {
            _text ??= GetComponent<Text>();
            var width = _text.rectTransform.rect.width;
            if (Mathf.Approximately(width, _width) && _content == _text.text) return;
            _width = width;
            _content = _text.text;

            // Đo bề rộng ở cỡ lớn nhất rồi thu theo tỉ lệ (bề rộng chữ tỉ lệ thuận với cỡ chữ).
            var settings = _text.GetGenerationSettings(Vector2.zero);
            settings.fontSize = MaxSize;
            settings.horizontalOverflow = HorizontalWrapMode.Overflow;
            settings.resizeTextForBestFit = false;
            var needed = _text.cachedTextGeneratorForLayout.GetPreferredWidth(_text.text, settings) / _text.pixelsPerUnit;
            var size = needed > width && needed > 0f ? Mathf.FloorToInt(MaxSize * width / needed) : MaxSize;
            _text.fontSize = Mathf.Clamp(size, MinSize, MaxSize);
        }
    }
}
