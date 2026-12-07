using DailyLogic.Core;
using System;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Meta.Ui
{
    public sealed class ConfirmInfo
    {
        public string Title { get; }
        public string Message { get; }
        public string ConfirmLabel { get; }
        public Action OnConfirm { get; }

        public ConfirmInfo(string title, string message, string confirmLabel, Action onConfirm)
        {
            Title = title;
            Message = message;
            ConfirmLabel = confirmLabel;
            OnConfirm = onConfirm;
        }
    }

    /// <summary>Popup xác nhận dùng chung cho thao tác không hoàn tác được.</summary>
    public sealed class ConfirmWindow : UiWindow<ConfirmInfo>
    {
        private Text _title;
        private Text _message;
        private Text _confirmLabel;

        public override bool IsPopup => true;

        protected override void Build()
        {
            Ui.Dim(Root);
            var card = Ui.Panel("Card", Root, ColorRole.Surface);
            card.rectTransform.sizeDelta = new Vector2(900, 720);
            UiFactory.Vertical(card.gameObject, 24, new RectOffset(64, 64, 64, 56));
            UiFactory.FitHeight(card);

            _title = Ui.Label("Title", card.transform, "", 52, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true);
            Ui.Size(_title, 80);
            _message = Ui.Label("Message", card.transform, "", 36, ColorRole.TextSecondary, TextAnchor.UpperLeft);


            var confirm = Ui.Button("Confirm", card.transform, "", () =>
            {
                var action = Params.OnConfirm;
                Windows.Back();
                action?.Invoke();
            }, ColorRole.Error, ColorRole.AccentText, 42);
            Ui.Size(confirm, 124);
            _confirmLabel = confirm.GetComponentInChildren<Text>();
            Ui.Size(Ui.Button("Cancel", card.transform, Loc.T("Hủy"), () => Windows.Back(), ColorRole.SurfaceAlt, ColorRole.TextPrimary, 42), 124);
        }

        protected override void OnShow()
        {
            _title.text = Params.Title;
            _message.text = Params.Message;
            _confirmLabel.text = Params.ConfirmLabel;
        }
    }
}
