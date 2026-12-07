using DailyLogic.Core;
using System;
using DailyLogic.Core.Ui;
using DailyLogic.Meta.Achievements;
using VContainer;
using System.Linq;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Meta.Ui
{
    /// <summary>Nội dung cửa sổ kết quả. Mỗi bridge (chế độ chơi) tự quyết định các dòng và nút.</summary>
    public sealed class ResultInfo
    {
        public string Title { get; }
        public float Seconds { get; }
        public string Line1 { get; }
        public string Line2 { get; }
        public string Details { get; }
        public string PrimaryLabel { get; }
        public Action OnPrimary { get; }
        public string SecondaryLabel { get; }
        public Action OnSecondary { get; }

        public ResultInfo(string title, float seconds, string line1, string line2, string details,
            string primaryLabel, Action onPrimary, string secondaryLabel = null, Action onSecondary = null)
        {
            Title = title;
            Seconds = seconds;
            Line1 = line1;
            Line2 = line2;
            Details = details;
            PrimaryLabel = primaryLabel;
            OnPrimary = onPrimary;
            SecondaryLabel = secondaryLabel;
            OnSecondary = onSecondary;
        }
    }

    /// <summary>Popup kết quả dùng chung cho mọi chế độ.</summary>
    public sealed class ResultWindow : UiWindow<ResultInfo>
    {
        private Text _title;
        private Text _time;
        private Text _line1;
        private Text _line2;
        private Text _details;
        private Text _primaryLabel;
        private Text _secondaryLabel;
        private GameObject _secondary;
        private Text _unlocked;
        private AchievementsFacade _achievements;
        private RectTransform _card;
        private Coroutine _intro;

        [Inject]
        public void Construct(AchievementsFacade achievements) => _achievements = achievements;

        public override bool IsPopup => true;

        protected override void Build()
        {
            Ui.Dim(Root);
            var card = Ui.Panel("Card", Root, ColorRole.Surface);
            card.rectTransform.sizeDelta = new Vector2(920, 1120);
            _card = card.rectTransform;
            UiFactory.Vertical(card.gameObject, 22, new RectOffset(64, 64, 72, 64), TextAnchor.MiddleCenter);
            UiFactory.FitHeight(card);

            _title = Ui.Label("Title", card.transform, "", 66, ColorRole.TextPrimary, bold: true);
            Ui.Size(_title, 100);
            _time = Ui.Label("Time", card.transform, "", 120, ColorRole.AccentInk, bold: true);
            Ui.Size(_time, 170);
            _line1 = Ui.Label("Line1", card.transform, "", 38, ColorRole.TextSecondary);
            Ui.Size(_line1, 60);
            _line2 = Ui.Label("Line2", card.transform, "", 40, ColorRole.TextPrimary, bold: true);
            Ui.Size(_line2, 70);
            _details = Ui.Label("Details", card.transform, "", 32, ColorRole.TextSecondary);
            Ui.Size(_details, 56);
            _unlocked = Ui.Label("Unlocked", card.transform, "", 34, ColorRole.AccentInk, bold: true);
            Ui.Size(UiFactory.Rect("Spacer", card.transform), 30);

            var primary = Ui.Button("Primary", card.transform, "", () => Params.OnPrimary?.Invoke(), fontSize: 44);
            Ui.Size(primary, 130);
            _primaryLabel = primary.GetComponentInChildren<Text>();
            var secondary = Ui.Button("Secondary", card.transform, "", () => Params.OnSecondary?.Invoke(),
                ColorRole.SurfaceAlt, ColorRole.TextPrimary, 40);
            Ui.Size(secondary, 120);
            _secondaryLabel = secondary.GetComponentInChildren<Text>();
            _secondary = secondary.gameObject;
        }

        protected override void OnShow()
        {
            _title.text = Params.Title;
            _time.text = UiFactory.FormatTime(Params.Seconds);
            _line1.text = Params.Line1;
            _line2.text = Params.Line2;
            _details.text = Params.Details;
            // Dòng nào chế độ chơi không dùng thì ẩn đi, để popup không có khoảng trống thừa.
            _line1.gameObject.SetActive(!string.IsNullOrEmpty(Params.Line1));
            _line2.gameObject.SetActive(!string.IsNullOrEmpty(Params.Line2));
            _details.gameObject.SetActive(!string.IsNullOrEmpty(Params.Details));
            _primaryLabel.text = Params.PrimaryLabel;
            _secondary.SetActive(Params.SecondaryLabel != null);
            _secondaryLabel.text = Params.SecondaryLabel ?? "";

            // Thành tựu vừa mở trong ván này (được kiểm tra ngay khi tiến độ được ghi).
            var unlocked = _achievements.TakeRecent();
            _unlocked.gameObject.SetActive(unlocked.Count > 0);
            _unlocked.text = Loc.T("Thành tựu mới: ") + string.Join(", ", unlocked.Select(a => a.Name));

            if (_intro != null) StopCoroutine(_intro);
            if (isActiveAndEnabled) _intro = StartCoroutine(Intro(Params.Seconds));
        }

        /// <summary>Thẻ kết quả nảy vào, thời gian đếm lên từ 0, đến nơi thì chữ số nảy một nhịp và thành tựu mới nhảy theo.</summary>
        private IEnumerator Intro(float seconds)
        {
            _card.localScale = Vector3.one * 0.82f;
            yield return Tween.Run(0.32f, x => _card.localScale = Vector3.one * Mathf.LerpUnclamped(0.82f, 1f, x), Tween.EaseOutBack);
            _card.localScale = Vector3.one;
            yield return Tween.Run(Mathf.Clamp(seconds / 60f, 0.35f, 0.8f), x => _time.text = UiFactory.FormatTime(seconds * x));
            _time.text = UiFactory.FormatTime(seconds);
            yield return Tween.Pop(_time.transform, 1.18f, 0.26f);
            if (_unlocked.gameObject.activeSelf) yield return Tween.Pop(_unlocked.transform, 1.15f, 0.24f);
            _intro = null;
        }

        protected override void OnHide()
        {
            if (_intro != null) StopCoroutine(_intro);
            _intro = null;
            _card.localScale = Vector3.one;
            _time.transform.localScale = Vector3.one;
        }
    }
}
