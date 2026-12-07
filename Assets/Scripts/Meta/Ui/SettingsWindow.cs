using System;
using DailyLogic.App;
using DailyLogic.Core;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using DailyLogic.Meta.Tutorials;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>Cài đặt: giao diện sáng/tối, rung, xóa toàn bộ dữ liệu.</summary>
    public sealed class SettingsWindow : UiWindow
    {
        private SettingsService _settings;
        private HapticsService _haptics;
        private IStorage _storage;
        private TutorialFacade _tutorials;

        private Text _themeLabel;
        private Text _hapticsLabel;
        private Text _soundLabel;
        private AudioService _audio;

        [Inject]
        public void Construct(SettingsService settings, HapticsService haptics, IStorage storage, TutorialFacade tutorials,
            AudioService audio)
        {
            _audio = audio;
            _tutorials = tutorials;
            _settings = settings;
            _haptics = haptics;
            _storage = storage;
        }

        protected override void Build()
        {
            UiFactory.Stretch(Ui.Background(Root).rectTransform);

            var top = UiFactory.Rect("TopBar", Root);
            top.anchorMin = new Vector2(0, 1);
            top.anchorMax = new Vector2(1, 1);
            top.pivot = new Vector2(0.5f, 1);
            top.sizeDelta = new Vector2(-96, 130);
            top.anchoredPosition = new Vector2(0, -90);
            var back = Ui.Button("Back", top, Loc.T("Trở về"), () => Windows.Back(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 36);
            var rt = (RectTransform)back.transform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(0.22f, 1);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            UiFactory.Stretch(Ui.Label("Title", top, Loc.T("Cài đặt"), 56, ColorRole.TextPrimary, bold: true).rectTransform);

            var content = UiFactory.Stretch(UiFactory.Rect("Content", Root), 56, 260, 56, 60);
            UiFactory.Vertical(content.gameObject, 28);

            var styleLabel = Toggle(content, () => Windows.Open<StyleWindow>());
            styleLabel.text = Loc.F("Kiểu giao diện: {0}", Ui.Theme.Style.Name);
            styleLabel.transform.parent.name = "Style";
            _themeLabel = Toggle(content, () => Ui.Theme.Toggle());
            _soundLabel = Toggle(content, () =>
            {
                _settings.SetSound(!_settings.SoundEnabled.Value);
                _audio.Play(FeedbackEvent.Win);
            });
            _hapticsLabel = Toggle(content, () =>
            {
                _settings.SetHaptics(!_settings.HapticsEnabled.Value);
                _haptics.Play(HapticStyle.Medium);
            });

            var languageLabel = Toggle(content, () =>
            {
                var next = Loc.Language == Loc.English ? Loc.Vietnamese : Loc.English;
                _settings.SetLanguage(next);
                Loc.SetLanguage(next);
                // Chữ được dựng một lần khi tạo cửa sổ, nên nạp lại từ scene Init để dựng lại bằng ngôn ngữ mới.
                SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
            });
            languageLabel.text = Loc.F("Ngôn ngữ: {0}", Loc.NameOf(Loc.Language));
            Ui.Size(Ui.Label("HapticsNote", content, Loc.T("Rung hiện chỉ có trên Android."), 30, ColorRole.TextSecondary,
                TextAnchor.MiddleLeft), 50);
            var selection = Toggle(content, () => Windows.Open<SelectionWindow>());
            selection.text = Loc.T("Chọn trò hằng ngày");
            Text tutorialLabel = null;
            tutorialLabel = Toggle(content, () =>
            {
                _tutorials.ResetAll();
                tutorialLabel.text = Loc.T("Đã bật lại: hướng dẫn sẽ hiện khi mở mỗi trò");
            });
            tutorialLabel.text = Loc.T("Xem lại hướng dẫn");
            Ui.Size(UiFactory.Rect("Spacer", content), 60);

            var reset = Ui.Button("Reset", content, Loc.T("Xóa toàn bộ dữ liệu"), ConfirmReset, ColorRole.Error, ColorRole.AccentText, 40);
            Ui.Size(reset, 130);
            Ui.Size(Ui.Label("Version", content, Loc.F("Daily Logic · bản {0}", Application.version), 30, ColorRole.TextSecondary), 60);

            Ui.Theme.IsDark.Subscribe(dark => _themeLabel.text = Loc.F("Giao diện tối: {0}", (dark ? Loc.T("Bật") : Loc.T("Tắt"))));
            _settings.HapticsEnabled.Subscribe(on => _hapticsLabel.text = Loc.F("Rung khi chơi: {0}", (on ? Loc.T("Bật") : Loc.T("Tắt"))));
            _settings.SoundEnabled.Subscribe(on => _soundLabel.text = Loc.F("Âm thanh: {0}", (on ? Loc.T("Bật") : Loc.T("Tắt"))));
        }

        private Text Toggle(Transform parent, Action onClick)
        {
            var button = Ui.Button("Toggle", parent, "", () => onClick(), ColorRole.Surface, ColorRole.TextPrimary, 40);
            Ui.Size(button, 130);
            var label = button.GetComponentInChildren<Text>();
            label.alignment = TextAnchor.MiddleLeft;
            UiFactory.Stretch(label.rectTransform, 48, 0, 48, 0);
            return label;
        }

        private void ConfirmReset() =>
            Windows.Open<ConfirmWindow, ConfirmInfo>(new ConfirmInfo(
                Loc.T("Xóa toàn bộ dữ liệu?"),
                Loc.T("Mọi kết quả, chuỗi ngày, tiến độ luyện tập, thử thách và ván đang chơi dở sẽ bị xóa. Không thể hoàn tác."),
                Loc.T("Xóa"), () =>
                {
                    _storage.DeleteAll();
                    // Nạp lại từ scene Init để mọi dịch vụ đọc lại dữ liệu trống.
                    SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
                }));
    }
}
