using System.Collections.Generic;
using System.Linq;
using DailyLogic.Core;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Games.Pixel;
using DailyLogic.Meta.Gallery;
using DailyLogic.Meta.Games;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.Meta.Ui
{
    /// <summary>
    /// Bộ sưu tập tranh: bức đã giải hiện hình có màu, bức đang mở hiện dấu "?", bức chưa mở bị khóa.
    /// </summary>
    public sealed class GalleryWindow : UiWindow
    {
        private const float CardWidth = 470, CardHeight = 600;

        private GalleryFacade _gallery;
        private GameLauncher _launcher;
        private IPuzzleGame _pixel;
        private RectTransform _content;

        [Inject]
        public void Construct(GalleryFacade gallery, GameLauncher launcher, IReadOnlyList<IPuzzleGame> games)
        {
            _gallery = gallery;
            _launcher = launcher;
            _pixel = games.First(g => g.Id == PixelGame.GameId);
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
            UiFactory.Stretch(Ui.Label("Title", top, Loc.T("Bộ sưu tập tranh"), 52, ColorRole.TextPrimary, bold: true).rectTransform);

            _content = Ui.ScrollContent(Root, 250, new RectOffset(56, 56, 10, 80), 24);
        }

        protected override void OnShow()
        {
            foreach (Transform child in _content) Destroy(child.gameObject);
            var pictures = _gallery.Pictures;

            Ui.Size(Ui.Label("Summary", _content,
                Loc.F("Đã sưu tầm {0}/{1} bức · mỗi bức là một đề Pixel vẽ tay", _gallery.CompletedCount, pictures.Count),
                34, ColorRole.TextSecondary, TextAnchor.MiddleLeft), 70);

            var grid = UiFactory.Rect("Grid", _content);
            var rows = (pictures.Count + 1) / 2;
            Ui.Size(grid, rows * CardHeight + (rows - 1) * 28);
            var layout = grid.gameObject.AddComponent<GridLayoutGroup>();
            layout.cellSize = new Vector2(CardWidth, CardHeight);
            layout.spacing = new Vector2(28, 28);
            layout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            layout.constraintCount = 2;

            for (var i = 0; i < pictures.Count; i++) CreateCard(grid, i, pictures[i]);
        }

        private void CreateCard(Transform parent, int index, PixelPicture picture)
        {
            var completed = _gallery.IsCompleted(picture.Id);
            var unlocked = _gallery.IsUnlocked(index);

            var card = Ui.Button(picture.Id, parent, "", () =>
            {
                if (_gallery.IsUnlocked(index)) _launcher.StartGallery(_pixel, index);
            }, unlocked ? ColorRole.Surface : ColorRole.SurfaceAlt, ColorRole.TextPrimary);
            card.interactable = unlocked;
            card.name = "Picture";

            var frame = UiFactory.Rect("Frame", card.transform);
            frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 1);
            frame.pivot = new Vector2(0.5f, 1);
            frame.sizeDelta = new Vector2(380, 380);
            frame.anchoredPosition = new Vector2(0, -36);

            if (completed) DrawThumbnail(frame, picture);
            else
            {
                var mark = Ui.Label("Mark", frame, unlocked ? "?" : "—", 160,
                    unlocked ? ColorRole.AccentInk : ColorRole.TextSecondary, bold: true);
                UiFactory.Stretch(mark.rectTransform);
            }

            string name, detail;
            if (completed && _gallery.TryGetTime(picture.Id, out var seconds))
            {
                name = picture.Name;
                detail = Loc.F("Hoàn thành trong {0}", UiFactory.FormatTime(seconds));
            }
            else if (unlocked)
            {
                name = Loc.F("Bức {0}", index + 1);
                detail = Loc.T("Chạm để vẽ");
            }
            else
            {
                name = Loc.F("Bức {0}", index + 1);
                detail = Loc.T("Giải bức trước để mở");
            }

            var title = Ui.Label("Name", card.transform, name, 40, unlocked ? ColorRole.TextPrimary : ColorRole.TextSecondary, bold: true);
            title.rectTransform.anchorMin = new Vector2(0, 0);
            title.rectTransform.anchorMax = new Vector2(1, 0);
            title.rectTransform.pivot = new Vector2(0.5f, 0);
            title.rectTransform.sizeDelta = new Vector2(-32, 60);
            title.rectTransform.anchoredPosition = new Vector2(0, 92);
            var info = Ui.Label("Detail", card.transform, detail, 28, unlocked ? ColorRole.TextSecondary : ColorRole.TextPrimary);
            info.rectTransform.anchorMin = new Vector2(0, 0);
            info.rectTransform.anchorMax = new Vector2(1, 0);
            info.rectTransform.pivot = new Vector2(0.5f, 0);
            info.rectTransform.sizeDelta = new Vector2(-32, 50);
            info.rectTransform.anchoredPosition = new Vector2(0, 40);
        }

        /// <summary>Vẽ lại bức tranh bằng các ô vuông nhỏ đúng màu của nó.</summary>
        private void DrawThumbnail(RectTransform frame, PixelPicture picture)
        {
            ColorUtility.TryParseHtmlString("#" + picture.Tint, out var tint);
            var n = picture.Size;
            for (var r = 0; r < n; r++)
            for (var c = 0; c < n; c++)
            {
                if (picture.Rows[r][c] != '#') continue;
                var cell = UiFactory.Rect("Px", frame);
                cell.anchorMin = new Vector2((float)c / n, 1f - (r + 1f) / n);
                cell.anchorMax = new Vector2((c + 1f) / n, 1f - (float)r / n);
                cell.offsetMin = new Vector2(1.5f, 1.5f);
                cell.offsetMax = new Vector2(-1.5f, -1.5f);
                var image = cell.gameObject.AddComponent<Image>();
                image.color = tint;
                image.raycastTarget = false;
            }
        }
    }
}
