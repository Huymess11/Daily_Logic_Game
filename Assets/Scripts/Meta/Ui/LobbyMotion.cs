using System.Collections;
using System.Collections.Generic;
using DailyLogic.Core.Ui;
using UnityEngine;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Chuyển động của màn hình chính:
    /// - Vào lần đầu: các khối hiện lần lượt từ trên xuống; hàng ngang rộng thì hiện mờ dần, ô nhỏ (ngày, chế độ, thẻ trò)
    ///   thì nảy bật lên từng ô một. Quay lại từ màn khác thì chỉ các thẻ trò nảy nhanh một lượt.
    /// - Logo: các ký hiệu trên lưới nhún lần lượt như sóng, vài giây một lần và mỗi khi chạm vào logo.
    /// - Lúc rảnh: icon chế độ lắc lư nhẹ (mỗi icon một nhịp), chip chuỗi ngày đập như nhịp tim.
    /// Chỉ đổi scale, góc xoay và độ mờ, không đụng vị trí nên không đánh nhau với LayoutGroup;
    /// ô nhỏ nhất vẫn ≥ 60% cỡ thật nên chạm trong lúc nảy vẫn trúng.
    /// </summary>
    public sealed class LobbyMotion : MonoBehaviour
    {
        private struct Entry
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public float Delay, From;
        }

        private const float Step = 0.025f;
        private const float PopTime = 0.32f;
        private const float WavePeriod = 5.5f;
        private const float HeartbeatPeriod = 2.8f;

        public GameLogo.View Logo;
        public RectTransform Streak;
        public readonly List<RectTransform> ModeIcons = new();

        private readonly List<Entry> _entries = new();
        private Coroutine _intro;
        private float _idle, _nextWave = 2.2f, _nextBeat = 1.5f, _secondBeat = -1f;
        private bool _streakActive;

        /// <summary>Đang chạy đoạn hiện vào (tránh nhún chồng lên).</summary>
        public bool Busy => _intro != null;

        /// <summary>Hàng ngang rộng (tiêu đề, dòng chữ): hiện mờ dần, phồng rất nhẹ.</summary>
        public static (RectTransform, float) Row(Component c) => ((RectTransform)c.transform, 0.96f);

        /// <summary>Ô nhỏ (ngày, chế độ, thẻ trò): nảy bật lên.</summary>
        public static (RectTransform, float) Tile(Component c) => ((RectTransform)c.transform, 0.6f);

        /// <summary>Chạy đoạn hiện vào cho các phần tử theo thứ tự đưa vào (bỏ qua phần tử đang ẩn).</summary>
        public void PlayIntro(IEnumerable<(RectTransform rect, float from)> items, float step = Step, float duration = PopTime)
        {
            if (_intro != null)
            {
                StopCoroutine(_intro);
                Finish();
            }
            _entries.Clear();
            var delay = 0f;
            foreach (var (rect, from) in items)
            {
                if (rect == null || !rect.gameObject.activeSelf) continue;
                if (!rect.TryGetComponent(out CanvasGroup group)) group = rect.gameObject.AddComponent<CanvasGroup>();
                _entries.Add(new Entry { Rect = rect, Group = group, Delay = delay, From = from });
                delay += step;
            }
            Apply(0f, duration);
            _intro = StartCoroutine(RunIntro(duration));
        }

        private IEnumerator RunIntro(float duration)
        {
            // Mở app hoặc vừa thoát màn tải: chờ màn tải bắt đầu thu lại rồi mới diễn, để người chơi thấy được.
            while (LoadingScreen.AnyCovering) yield return null;
            var end = (_entries.Count > 0 ? _entries[^1].Delay : 0f) + duration;
            for (var t = 0f; t < end; t += Time.unscaledDeltaTime)
            {
                Apply(t, duration);
                yield return null;
            }
            Finish();
            _intro = null;
        }

        private void Apply(float time, float duration)
        {
            foreach (var e in _entries)
            {
                var k = Mathf.Clamp01((time - e.Delay) / duration);
                var s = Mathf.LerpUnclamped(e.From, 1f, Tween.EaseOutBack(k));
                e.Rect.localScale = new Vector3(s, s, 1f);
                // Ô nhỏ xoay nhẹ khi bật lên cho có hồn.
                e.Rect.localEulerAngles = new Vector3(0, 0, e.From < 0.9f ? (1f - Tween.EaseOutCubic(k)) * 8f : 0f);
                e.Group.alpha = Mathf.Clamp01(k * 2.5f);
            }
        }

        private void Finish()
        {
            foreach (var e in _entries)
            {
                if (e.Rect == null) continue;
                e.Rect.localScale = Vector3.one;
                e.Rect.localEulerAngles = Vector3.zero;
                e.Group.alpha = 1f;
            }
            _entries.Clear();
        }

        /// <summary>Các ký hiệu trên logo nhún lần lượt như sóng.</summary>
        public void Wave(float delay = 0f, float amount = 0.35f)
        {
            if (Logo == null) return;
            for (var i = 0; i < Logo.Marks.Length; i++) Punch.Play(Logo.Marks[i].transform, amount, 0.34f, delay + i * 0.06f);
            _nextWave = _idle + WavePeriod;
        }

        /// <summary>Nhún một phần tử nếu không đang chạy đoạn hiện vào.</summary>
        public void Bump(Transform target, float amount, float delay = 0f)
        {
            if (!Busy) Punch.Play(target, amount, 0.32f, delay);
        }

        /// <summary>Số chuỗi ngày có lớn hơn 0 không (để chip đập nhịp tim).</summary>
        public void SetStreakActive(bool active) => _streakActive = active;

        private void OnEnable()
        {
            // Quay lại màn hình chính: logo nhún sau một chút, nhịp tim bắt đầu lại.
            _nextWave = _idle + 0.6f;
            _nextBeat = _idle + 1.2f;
        }

        private void OnDisable()
        {
            if (_intro == null) return;
            StopCoroutine(_intro);
            _intro = null;
            Finish();
        }

        private void Update()
        {
            var dt = Time.unscaledDeltaTime;
            _idle += dt;

            for (var i = 0; i < ModeIcons.Count; i++)
            {
                var icon = ModeIcons[i];
                if (icon == null) continue;
                var phase = _idle * 1.7f + i * 1.3f;
                icon.localEulerAngles = new Vector3(0, 0, Mathf.Sin(phase) * 4f);
                var s = 1f + 0.03f * Mathf.Sin(phase * 2f + 0.5f);
                icon.localScale = new Vector3(s, s, 1f);
            }

            if (Busy) return;
            if (_idle >= _nextWave) Wave();
            if (_idle >= _nextBeat)
            {
                _nextBeat = _idle + HeartbeatPeriod;
                if (_streakActive && Streak != null)
                {
                    // Hai nhịp "thình thịch" liền nhau.
                    Punch.Play(Streak, 0.07f, 0.22f);
                    _secondBeat = _idle + 0.24f;
                }
            }
            if (_secondBeat > 0f && _idle >= _secondBeat)
            {
                _secondBeat = -1f;
                Punch.Play(Streak, 0.05f, 0.22f);
            }
        }
    }
}
