using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Meta.Games;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Popup luật chơi của trò đang mở. Đồng hồ trong GameWindow tự dừng khi popup này mở.
    /// Có nút xem lại hướng dẫn tương tác của riêng trò này (xong thì quay lại đúng ván đang chơi).
    /// </summary>
    public sealed class RulesWindow : UiWindow<IPuzzleGame>
    {
        private Text _title;
        private Text _body;
        private GameLauncher _launcher;

        [Inject]
        public void Construct(GameLauncher launcher) => _launcher = launcher;

        public override bool IsPopup => true;

        protected override void Build()
        {
            Ui.Dim(Root);
            var card = Ui.Panel("Card", Root, ColorRole.Surface);
            card.rectTransform.sizeDelta = new Vector2(920, 1100);
            UiFactory.Vertical(card.gameObject, 28, new RectOffset(64, 64, 72, 64));
            UiFactory.FitHeight(card);

            _title = Ui.Label("Title", card.transform, "", 60, ColorRole.TextPrimary, TextAnchor.MiddleLeft, bold: true);
            Ui.Size(_title, 90);
            _body = Ui.Label("Body", card.transform, "", 38, ColorRole.TextSecondary, TextAnchor.UpperLeft);
            Ui.Size(UiFactory.Rect("Spacer", card.transform), 10);
            Ui.Size(Ui.Button("Close", card.transform, Loc.T("Đã hiểu"), () => Windows.Back(), fontSize: 44), 130);
            Ui.Size(Ui.Button("Tutorial", card.transform, Loc.T("Chơi thử có hướng dẫn"), ReplayTutorial,
                ColorRole.SurfaceAlt, ColorRole.TextPrimary, 40), 120);
        }

        protected override void OnShow()
        {
            _title.text = Loc.T("Luật chơi ") + Params.DisplayName;
            _body.text = Params.Rules;
        }

        private void ReplayTutorial()
        {
            var game = Params;
            Windows.Back();
            _launcher.ReplayTutorial(game);
        }
    }
}
