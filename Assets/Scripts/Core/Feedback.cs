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
    }

    /// <summary>
    /// Âm thanh tổng hợp bằng code (sóng sin/vuông + đường bao âm lượng), không cần file âm thanh.
    /// Clip được tạo một lần rồi cache lại.
    /// </summary>
    public sealed class AudioService
    {
        public const int SampleRate = 44100;

        private readonly SettingsService _settings;
        private readonly Dictionary<FeedbackEvent, AudioClip> _clips = new();
        private AudioSource _source;

        public AudioService(SettingsService settings) => _settings = settings;

        public void Play(FeedbackEvent sound)
        {
            if (!_settings.SoundEnabled.Value) return;
            EnsureSource();
            if (!_clips.TryGetValue(sound, out var clip))
            {
                var samples = Synthesize(sound);
                clip = AudioClip.Create(sound.ToString(), samples.Length, 1, SampleRate, false);
                clip.SetData(samples, 0);
                _clips[sound] = clip;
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
        public static float[] Synthesize(FeedbackEvent sound) => sound switch
        {
            FeedbackEvent.Button => Tone(0.025f, 520, 520, 0.18f, Sine),
            FeedbackEvent.Tap => Tone(0.05f, 660, 990, 0.25f, Sine),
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

        public FeedbackService(AudioService audio, HapticsService haptics)
        {
            _audio = audio;
            _haptics = haptics;
        }

        public void Play(FeedbackEvent feedback)
        {
            _audio.Play(feedback);
            switch (feedback)
            {
                case FeedbackEvent.Tap: _haptics.Play(HapticStyle.Light); break;
                case FeedbackEvent.Hint: _haptics.Play(HapticStyle.Medium); break;
                case FeedbackEvent.Win: _haptics.Play(HapticStyle.Success); break;
                case FeedbackEvent.Mistake:
                case FeedbackEvent.Lose: _haptics.Play(HapticStyle.Error); break;
            }
        }
    }
}
