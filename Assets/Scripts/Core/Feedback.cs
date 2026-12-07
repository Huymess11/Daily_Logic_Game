using System;
using System.Collections.Generic;
using UnityEngine;

namespace DailyLogic.Core
{
    /// <summary>Những khoảnh khắc cần phản hồi (âm thanh + rung). UI và gameplay chỉ báo "chuyện gì xảy ra".</summary>
    public enum FeedbackEvent
    {
        Button,
        Tap,
        Hint,
        Mistake,
        Win,
        Lose,

        /// <summary>Xong một mục tiêu nhỏ (bộ ba, hàng, vùng, đảo đủ cầu...): tiếng chuông sáng, ngắn.</summary>
        Goal,

        /// <summary>Chạm bị chặn / chọn sai nhẹ (không mất mạng): tiếng "bụp" trầm, nhẹ, để người chơi biết là chưa được.</summary>
        Nope,
    }

    /// <summary>
    /// Âm thanh tổng hợp bằng code (sóng sin/vuông + đường bao âm lượng), không cần file âm thanh.
    /// Clip được tạo một lần rồi cache lại.
    /// </summary>
    public sealed class AudioService
    {
        public const int SampleRate = 44100;

        private readonly SettingsService _settings;
        private readonly Dictionary<(FeedbackEvent, int), AudioClip> _clips = new();
        private AudioSource _source;

        public AudioService(SettingsService settings) => _settings = settings;

        /// <param name="step">Nâng cao độ thêm <paramref name="step"/> nửa cung (chuỗi nước đi liên tiếp nghe "lên dần").</param>
        public void Play(FeedbackEvent sound, int step = 0)
        {
            if (!_settings.SoundEnabled.Value) return;
            EnsureSource();
            if (!_clips.TryGetValue((sound, step), out var clip))
            {
                var samples = Synthesize(sound, step);
                clip = AudioClip.Create($"{sound}_{step}", samples.Length, 1, SampleRate, false);
                clip.SetData(samples, 0);
                _clips[(sound, step)] = clip;
            }
            _source.PlayOneShot(clip, sound == FeedbackEvent.Button ? 0.5f : 0.8f);
        }

        private void EnsureSource()
        {
            if (_source != null) return;
            var go = new GameObject("Audio");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _source = go.AddComponent<AudioSource>();
            _source.playOnAwake = false;
            // Scene không đặt AudioListener sẵn; thiếu nó thì không nghe được gì.
            if (UnityEngine.Object.FindFirstObjectByType<AudioListener>() == null) go.AddComponent<AudioListener>();
        }

        /// <summary>Tạo dữ liệu mẫu cho từng âm. Public để test kiểm tra độ dài và biên độ.</summary>
        public static float[] Synthesize(FeedbackEvent sound) => Synthesize(sound, 0);

        /// <summary>Như trên nhưng cao hơn <paramref name="step"/> nửa cung (chỉ Tap và Goal đổi cao độ).</summary>
        public static float[] Synthesize(FeedbackEvent sound, int step)
        {
            var k = Mathf.Pow(2f, step / 12f);
            return sound switch
            {
            FeedbackEvent.Button => Tone(0.025f, 520, 520, 0.18f, Sine),
            // Nốt chính + một chút bồi âm quãng tám: "tách" trong, đỡ đơn điệu hơn sin trần.
            FeedbackEvent.Tap => Mix(Tone(0.06f, 660 * k, 990 * k, 0.24f, Sine), Tone(0.05f, 1320 * k, 1980 * k, 0.05f, Sine)),
            FeedbackEvent.Goal => Mix(
                Tone(0.16f, 880 * k, 880 * k, 0.18f, Sine),
                Delay(Tone(0.26f, 1319 * k, 1319 * k, 0.2f, Sine), 0.06f),
                Delay(Tone(0.22f, 2637 * k, 2637 * k, 0.05f, Sine), 0.06f)),
            FeedbackEvent.Nope => Tone(0.09f, 240, 170, 0.2f, SoftSquare),
            FeedbackEvent.Hint => Mix(Tone(0.18f, 784, 784, 0.22f, Sine), Delay(Tone(0.2f, 1175, 1175, 0.2f, Sine), 0.07f)),
            FeedbackEvent.Mistake => Tone(0.18f, 180, 140, 0.22f, SoftSquare),
            FeedbackEvent.Win => Mix(
                Tone(0.3f, 523, 523, 0.2f, Sine),
                Delay(Tone(0.3f, 659, 659, 0.2f, Sine), 0.09f),
                Delay(Tone(0.3f, 784, 784, 0.2f, Sine), 0.18f),
                Delay(Tone(0.45f, 1047, 1047, 0.22f, Sine), 0.27f)),
            FeedbackEvent.Lose => Mix(Tone(0.25f, 392, 370, 0.22f, Sine), Delay(Tone(0.35f, 262, 247, 0.22f, Sine), 0.18f)),
            _ => Array.Empty<float>(),
            };
        }

        private static float Sine(float phase) => Mathf.Sin(phase);

        /// <summary>Sóng vuông bo tròn: nghe "rè" hơn sin, hợp cho âm báo sai mà không chói.</summary>
        private static float SoftSquare(float phase) => (float)Math.Tanh(Mathf.Sin(phase) * 3f);

        /// <summary>Một nốt: tần số trượt từ <paramref name="from"/> tới <paramref name="to"/>, vào nhanh 5 ms, tắt dần.</summary>
        private static float[] Tone(float seconds, float from, float to, float volume, Func<float, float> wave)
        {
            var length = (int)(seconds * SampleRate);
            var data = new float[length];
            var phase = 0f;
            for (var i = 0; i < length; i++)
            {
                var t = (float)i / length;
                phase += 2f * Mathf.PI * Mathf.Lerp(from, to, t) / SampleRate;
                var attack = Mathf.Clamp01(i / (0.005f * SampleRate));
                var decay = Mathf.Pow(1f - t, 2.5f);
                data[i] = wave(phase) * volume * attack * decay;
            }
            return data;
        }

        private static float[] Delay(float[] samples, float seconds)
        {
            var offset = (int)(seconds * SampleRate);
            var data = new float[samples.Length + offset];
            Array.Copy(samples, 0, data, offset, samples.Length);
            return data;
        }

        private static float[] Mix(params float[][] parts)
        {
            var length = 0;
            foreach (var p in parts) length = Math.Max(length, p.Length);
            var data = new float[length];
            foreach (var p in parts)
                for (var i = 0; i < p.Length; i++)
                    data[i] = Mathf.Clamp(data[i] + p[i], -1f, 1f);
            return data;
        }
    }

    /// <summary>Gom âm thanh và rung: mỗi sự kiện có một âm và một kiểu rung tương ứng.</summary>
    public sealed class FeedbackService
    {
        private readonly AudioService _audio;
        private readonly HapticsService _haptics;

        /// <summary>
        /// Bản đang chạy, để view bàn chơi của từng trò (dựng bằng code, không qua DI) báo được khoảnh khắc riêng
        /// như "xong bộ ba" hay "chạm bị chặn". Cùng kiểu với FxLayer.Current.
        /// </summary>
        public static FeedbackService Current { get; private set; }

        public FeedbackService(AudioService audio, HapticsService haptics)
        {
            _audio = audio;
            _haptics = haptics;
            Current = this;
        }

        public void Play(FeedbackEvent feedback, int step = 0)
        {
            _audio.Play(feedback, step);
            switch (feedback)
            {
                case FeedbackEvent.Tap:
                case FeedbackEvent.Nope: _haptics.Play(HapticStyle.Light); break;
                case FeedbackEvent.Hint:
                case FeedbackEvent.Goal: _haptics.Play(HapticStyle.Medium); break;
                case FeedbackEvent.Win: _haptics.Play(HapticStyle.Success); break;
                case FeedbackEvent.Mistake:
                case FeedbackEvent.Lose: _haptics.Play(HapticStyle.Error); break;
            }
        }
    }
}
