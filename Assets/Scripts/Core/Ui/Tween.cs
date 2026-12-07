using System;
using System.Collections;
using UnityEngine;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Tween tối giản bằng coroutine, thay cho DOTween trong bản học tập.
    /// Dùng unscaledDeltaTime để animation vẫn chạy khi game tạm dừng.
    /// </summary>
    public static class Tween
    {
        public static IEnumerator Run(float duration, Action<float> step, Func<float, float> ease = null)
        {
            ease ??= EaseOutCubic;
            var t = 0f;
            while (t < duration)
            {
                step(ease(t / duration));
                t += Time.unscaledDeltaTime;
                yield return null;
            }
            step(1f);
        }

        public static IEnumerator Delay(float seconds, IEnumerator then)
        {
            yield return new WaitForSecondsRealtime(seconds);
            yield return then;
        }

        public static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);
        public static float EaseInCubic(float x) => x * x * x;
        public static float EaseInOutCubic(float x) => x < 0.5f ? 4f * x * x * x : 1f - Mathf.Pow(-2f * x + 2f, 3f) / 2f;

        /// <summary>Vượt quá đích một chút rồi về, tạo cảm giác "nảy".</summary>
        public static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f, c3 = c1 + 1f;
            return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
        }

        /// <summary>Phóng to rồi thu về kích thước cũ: dùng cho phản hồi khi chạm.</summary>
        public static IEnumerator Pop(Transform target, float peak = 1.15f, float duration = 0.22f)
        {
            yield return Run(duration, x =>
            {
                var s = 1f + (peak - 1f) * Mathf.Sin(x * Mathf.PI);
                target.localScale = new Vector3(s, s, 1f);
            }, x => x);
        }
    }
}
