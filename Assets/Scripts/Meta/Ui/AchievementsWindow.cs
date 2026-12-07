using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Meta.Achievements;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>Danh sách thành tựu: đã đạt (kèm ngày) hiện đậm, chưa đạt hiện mờ.</summary>
    public sealed class AchievementsWindow : UiWindow
    {
        private AchievementsFacade _achievements;
        private RectTransform _content;
        private Text _summary;

        [Inject]
        public void Construct(AchievementsFacade achievements) => _achievements = achievements;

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
            UiFactory.Stretch(Ui.Label("Title", top, Loc.T("Thành tựu"), 56, ColorRole.TextPrimary, bold: true).rectTransform);

            _content = Ui.ScrollContent(Root, 250, new RectOffset(56, 56, 10, 80), 20);
        }

        protected override void OnShow()
        {
            foreach (Transform child in _content) Destroy(child.gameObject);

            _summary = Ui.Label("Summary", _content,
                Loc.F("Đã đạt {0}/{1} thành tựu", _achievements.UnlockedCount, _achievements.All.Count), 36,
                ColorRole.TextSecondary, TextAnchor.MiddleLeft);
            Ui.Size(_summary, 80);

            foreach (var achievement in _achievements.All)
            {
                var unlocked = _achievements.TryGetUnlocked(achievement.Id, out var date);
                var card = Ui.Panel(achievement.Id, _content, unlocked ? ColorRole.Surface : ColorRole.SurfaceAlt);
                Ui.Size(card, 176);

                var mark = Ui.Panel("Mark", card.transform, unlocked ? ColorRole.Accent : ColorRole.Border);
                mark.rectTransform.anchorMin = new Vector2(0, 0.5f);
                mark.rectTransform.anchorMax = new Vector2(0, 0.5f);
                mark.rectTransform.sizeDelta = new Vector2(70, 70);
                mark.rectTransform.anchoredPosition = new Vector2(76, 0);
                if (!unlocked) mark.color = new Color(mark.color.r, mark.color.g, mark.color.b, 0.25f);
                if (unlocked)
                {
                    var star = UiFactory.Stretch(UiFactory.Rect("Star", mark.transform), 14, 14, 14, 14).gameObject.AddComponent<Image>();
                    star.sprite = Ui.Star;
                    star.raycastTarget = false;
                    Ui.Themed(star, ColorRole.AccentText);
                }

                var name = Ui.Label("Name", card.transform, achievement.Name, 40,
                    unlocked ? ColorRole.TextPrimary : ColorRole.TextSecondary, TextAnchor.LowerLeft, bold: true);
                UiFactory.Stretch(name.rectTransform, 150, 16, 32, 104);
                var status = unlocked ? Loc.F(" · đạt ngày {0}", date.ToDisplayString()) : "";
                var description = Ui.Label("Description", card.transform, achievement.Description + status, 28,
                    ColorRole.TextSecondary, TextAnchor.UpperLeft);
                UiFactory.Stretch(description.rectTransform, 150, 76, 32, 14);
                description.resizeTextForBestFit = true;
                description.resizeTextMinSize = 18;
                description.resizeTextMaxSize = Ui.FontSize(28);
            }
        }
    }
}
