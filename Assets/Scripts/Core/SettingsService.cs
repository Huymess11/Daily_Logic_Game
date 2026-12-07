using System;
using DailyLogic.Core.Storage;
using UnityEngine;

namespace DailyLogic.Core
{
    [Serializable]
    public sealed class SettingsData
    {
        public bool HapticsEnabled = true;
        public bool SoundEnabled = true;
        public string Language = Loc.Vietnamese;
    }

    /// <summary>Cài đặt người chơi (ngoài theme). Mỗi cài đặt là một ObservableProperty để UI tự cập nhật.</summary>
    public sealed class SettingsService
    {
        private const string StorageKey = "settings";
        private readonly IStorage _storage;

        public ObservableProperty<bool> HapticsEnabled { get; }
        public ObservableProperty<bool> SoundEnabled { get; }
        public ObservableProperty<string> Language { get; }

        public SettingsService(IStorage storage)
        {
            _storage = storage;
            var data = storage.Load<SettingsData>(StorageKey);
            HapticsEnabled = new ObservableProperty<bool>(data.HapticsEnabled);
            SoundEnabled = new ObservableProperty<bool>(data.SoundEnabled);
            Language = new ObservableProperty<string>(string.IsNullOrEmpty(data.Language) ? Loc.Vietnamese : data.Language);
        }

        public void SetHaptics(bool enabled)
        {
            HapticsEnabled.Value = enabled;
            Save();
        }

        public void SetLanguage(string language)
        {
            Language.Value = language;
            Save();
        }

        public void SetSound(bool enabled)
        {
            SoundEnabled.Value = enabled;
            Save();
        }

        private void Save() => _storage.Save(StorageKey,
            new SettingsData { HapticsEnabled = HapticsEnabled.Value, SoundEnabled = SoundEnabled.Value, Language = Language.Value });
    }

    public enum HapticStyle
    {
        Light,
        Medium,
        Success,
        Error,
    }

    /// <summary>
    /// Rung phản hồi. Android gọi thẳng API Vibrator qua JNI (giống HapticsAndroidHandler trong bản phân tích),
    /// nên điều khiển được độ dài và cường độ; các nền tảng khác chưa hỗ trợ thì bỏ qua.
    /// </summary>
    public sealed class HapticsService
    {
        private readonly SettingsService _settings;
        private readonly IHapticsBackend _backend;

        public HapticsService(SettingsService settings)
        {
            _settings = settings;
#if UNITY_ANDROID && !UNITY_EDITOR
            _backend = new AndroidHaptics();
#else
            _backend = new NoHaptics();
#endif
        }

        public void Play(HapticStyle style)
        {
            if (!_settings.HapticsEnabled.Value) return;
            switch (style)
            {
                case HapticStyle.Light: _backend.Vibrate(12, 60); break;
                case HapticStyle.Medium: _backend.Vibrate(20, 120); break;
                case HapticStyle.Success: _backend.Vibrate(45, 180); break;
                case HapticStyle.Error: _backend.Vibrate(70, 255); break;
            }
        }

        private interface IHapticsBackend
        {
            void Vibrate(long milliseconds, int amplitude);
        }

        private sealed class NoHaptics : IHapticsBackend
        {
            public void Vibrate(long milliseconds, int amplitude) { }
        }

#if UNITY_ANDROID
        private sealed class AndroidHaptics : IHapticsBackend
        {
            private readonly AndroidJavaObject _vibrator;
            private readonly int _sdk;

            public AndroidHaptics()
            {
                try
                {
                    using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    _vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    using var version = new AndroidJavaClass("android.os.Build$VERSION");
                    _sdk = version.GetStatic<int>("SDK_INT");
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Haptics] Không khởi tạo được Vibrator: " + e.Message);
                }
            }

            public void Vibrate(long milliseconds, int amplitude)
            {
                if (_vibrator == null) return;
                try
                {
                    if (_sdk >= 26)
                    {
                        using var effectClass = new AndroidJavaClass("android.os.VibrationEffect");
                        using var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude);
                        _vibrator.Call("vibrate", effect);
                    }
                    else
                    {
                        _vibrator.Call("vibrate", milliseconds);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Haptics] " + e.Message);
                }
            }

            // Không bao giờ được gọi. Unity chỉ tự thêm quyền android.permission.VIBRATE vào manifest
            // khi thấy Handheld.Vibrate trong code, nên giữ một tham chiếu ở đây.
            private static void RequestVibratePermission() => Handheld.Vibrate();
        }
#endif
    }
}
