using System;
using System.Collections;
using System.IO;
using System.Linq;
using DailyLogic.App;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using DailyLogic.Meta.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.PlayTests
{
    /// <summary>
    /// Chạy app thật từ scene Init và bấm qua mọi màn hình như người chơi.
    /// Mọi lỗi/exception trong console làm test thất bại. Đồng thời chụp ảnh từng màn hình vào Logs/Screens
    /// để soát giao diện mà không cần mở Editor.
    /// </summary>
    public class AppFlowTests
    {
        private string _saveFolder;
        private string _screens;
        private UiService _ui;
        private Camera _captureCamera;
        private RenderTexture _target;
        private int _shot;

        [SetUp]
        public void SetUp()
        {
            _saveFolder = Path.Combine(Application.temporaryCachePath, "playtest_save");
            if (Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            JsonFileStorage.OverrideFolder = _saveFolder;

            _screens = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Screens"));
            if (Directory.Exists(_screens)) Directory.Delete(_screens, true);
            Directory.CreateDirectory(_screens);
        }

        [TearDown]
        public void TearDown()
        {
            JsonFileStorage.OverrideFolder = null;
            if (_target != null) _target.Release();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Whole_app_can_be_played_through()
        {
            SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() != null, 15);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<OnboardingWindow>() is { isActiveAndEnabled: true }
                                         && UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() == null, 15);
            yield return new WaitForSecondsRealtime(0.5f);

            var init = UnityEngine.Object.FindFirstObjectByType<InitScope>();
            _ui = init.Container.Resolve<UiService>();
            SetUpCapture();

            // Lần đầu mở app: màn chào 3 trang, xong mới tới màn hình chính.
            yield return Capture("onboarding_welcome");
            yield return Click("Next");
            yield return Capture("onboarding_choose");
            yield return Click("Next");
            yield return Capture("onboarding_ready");
            yield return Click("Next");
            Assert.IsInstanceOf<HomeWindow>(_ui.Current);
            yield return Capture("home");

            // Stars: lần đầu → hướng dẫn
            yield return Click("Play", "StarsCard");
            Assert.IsInstanceOf<GameWindow>(_ui.Current);
            yield return Capture("stars_tutorial_intro");
            for (var i = 0; i < 4; i++) yield return Click("Next");
            yield return Capture("stars_tutorial_step");
            yield return Click("Skip");
            yield return Capture("stars_daily");

            yield return Click("Hint");
            yield return Capture("stars_tactic");
            yield return SolveWithHints();
            yield return Capture("stars_result");
            yield return Click("Primary");
            Assert.IsInstanceOf<HomeWindow>(_ui.Current);

            // Duo
            yield return Click("Play", "DuoCard");
            yield return Capture("duo_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("duo_daily");
            yield return Click("Rules");
            yield return Capture("duo_rules");
            yield return Click("Close");
            yield return SolveWithHints();
            yield return Click("Primary");
            yield return Capture("home_after_two_games");

            // Pixel (trò thứ ba)
            yield return Click("Play", "PixelCard");
            yield return Capture("pixel_tutorial_intro");
            for (var i = 0; i < 4; i++) yield return Click("Next");
            yield return Capture("pixel_tutorial_step");
            yield return Click("Skip");
            yield return Capture("pixel_daily");
            yield return Click("Hint");
            yield return Capture("pixel_tactic");
            yield return SolveWithHints();
            yield return Capture("pixel_result");
            yield return Click("Primary");

            // Luyện tập
            // Rects (thể loại Shikaku): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "RectsCard");
            yield return Capture("rects_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("rects_daily");
            yield return Click("Hint");
            yield return Capture("rects_tactic");
            yield return SolveWithHints();
            yield return Capture("rects_result");
            yield return Click("Primary");

            // 4 đề mỗi ngày: trang chủ tô đề 1 đã giải; chơi đề 2, sang thẳng đề 3 từ popup kết quả.
            yield return Capture("home_daily_puzzles");
            yield return Click("Play", "RectsCard"); // đề 1 đã giải: Chơi vào thẳng đề 2
            yield return Capture("rects_daily_2");
            yield return SolveWithHints();
            yield return Capture("rects_daily_2_result");
            yield return Click("Secondary");
            yield return Capture("rects_daily_3");
            Assert.IsInstanceOf<GameWindow>(_ui.Current);
            yield return Click("Back");
            // Trang chủ gọn một màn: thấy ngay ô Rects với chấm đề 1, 2 đã tô màu.
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Capture("home_daily_puzzles_after");

            // Plumb (thể loại Net): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "PlumbCard");
            yield return Capture("plumb_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("plumb_daily");
            yield return Click("Hint");
            yield return Capture("plumb_tactic");
            yield return SolveWithHints();
            yield return Capture("plumb_result");
            yield return Click("Primary");

            // Isles (thể loại Hashi): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "IslesCard");
            yield return Capture("isles_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("isles_daily");
            yield return Click("Hint");
            yield return Capture("isles_tactic");
            yield return SolveWithHints();
            yield return Capture("isles_result");
            yield return Click("Primary");

            // Tetra (thể loại LITS): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "TetraCard");
            yield return Capture("tetra_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("tetra_daily");
            yield return Click("Hint");
            yield return Capture("tetra_tactic");
            yield return SolveWithHints();
            yield return Capture("tetra_result");
            yield return Click("Primary");

            // Sudoku: hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "SudokuCard");
            yield return Capture("sudoku_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("sudoku_daily");
            yield return Click("Hint");
            yield return Capture("sudoku_tactic");
            yield return SolveWithHints();
            yield return Capture("sudoku_result");
            yield return Click("Primary");

            // Tint (thể loại Kami): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "TintCard");
            yield return Capture("tint_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("tint_daily");
            yield return Click("Hint");
            yield return Capture("tint_tactic");
            yield return SolveWithHints();
            yield return Capture("tint_result");
            yield return Click("Primary");

            // Trail (thể loại Zip): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "TrailCard");
            yield return Capture("trail_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("trail_daily");
            yield return Click("Hint");
            yield return Capture("trail_tactic");
            yield return SolveWithHints();
            yield return Capture("trail_result");
            yield return Click("Primary");

            // Slide (thể loại Arrows): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "SlideCard");
            yield return Capture("slide_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("slide_daily");
            yield return Click("Hint");
            yield return Capture("slide_tactic");
            yield return SolveWithHints();
            yield return Capture("slide_result");
            yield return Click("Primary");

            // Trio (thể loại Sets): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "TrioCard");
            yield return Capture("trio_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("trio_daily");
            yield return Click("Hint");
            yield return Capture("trio_tactic");
            yield return SolveWithHints();
            yield return Capture("trio_result");
            yield return Click("Primary");

            // Recall (thể loại Mind): hướng dẫn, đề ngày lúc đang cho xem, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "RecallCard");
            yield return Capture("recall_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("recall_daily_preview");
            yield return new WaitForSecondsRealtime(6f);
            yield return Click("Hint");
            yield return Capture("recall_tactic");
            yield return SolveWithHints();
            yield return Capture("recall_result");
            yield return Click("Primary");

            // Stack (thể loại Tiles): hướng dẫn, đề ngày, gợi ý, giải bằng gợi ý tới khi xong.
            yield return Click("Play", "StackCard");
            yield return Capture("stack_tutorial_intro");
            yield return Click("Skip");
            yield return Capture("stack_daily");
            yield return Click("Hint");
            yield return Capture("stack_tactic");
            yield return SolveWithHints();
            yield return Capture("stack_result");
            yield return Click("Primary");

            yield return Click("Training");
            yield return Capture("training");
            yield return Click("Continue");
            yield return Capture("training_game");
            yield return Click("Back");
            Assert.IsInstanceOf<TrainingWindow>(_ui.Current);
            yield return Click("Back");

            // Chạm dòng "N màn ›" trên thẻ trò: mở thẳng danh sách màn của trò đó.
            yield return Capture("home_level_counts");
            yield return Click("Levels", "SudokuCard");
            Assert.IsInstanceOf<TrainingWindow>(_ui.Current);
            yield return Capture("training_sudoku");
            yield return Click("Back");
            yield return Click("Levels", "StackCard");
            yield return Capture("training_stack");
            yield return Click("Continue");
            yield return Capture("training_stack_game");
            yield return Click("Back");
            yield return Click("Back");

            // Thử thách
            yield return Click("Challenges");
            yield return Capture("challenges");
            yield return Click("Play");
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Capture("challenge_time");
            yield return Click("Back");

            // Đua: các đề nối nhau, đồng hồ chạy tiếp; đủ số đề là thắng.
            yield return ShowChallengeCard("Đua");
            yield return Capture("challenges_race_card");
            yield return PlayChallenge("Đua", "Rects");
            yield return Capture("race_level_1");
            yield return SolveCurrentBoard();
            Assert.IsInstanceOf<GameWindow>(_ui.Current, "Đua: xong đề 1 phải sang ngay đề 2");
            yield return new WaitForSecondsRealtime(1f);
            yield return Capture("race_level_2");
            for (var i = 0; i < 12 && _ui.Current is GameWindow; i++) yield return SolveCurrentBoard();
            Assert.IsInstanceOf<ResultWindow>(_ui.Current, "Đua: giải đủ số đề phải thắng");
            yield return Capture("race_result");
            yield return Click("Primary");
            Assert.IsInstanceOf<ChallengeWindow>(_ui.Current);

            // Bất khả: đề khó nhất ở bậc cao nhất, không gợi ý.
            yield return ShowChallengeCard("Bất khả");
            yield return Capture("challenges_impossible_card");
            yield return PlayChallenge("Bất khả", "Stars");
            yield return Capture("impossible_stars");
            Assert.IsNull(FindButton("Hint", null, required: false), "Bất khả không có gợi ý");
            yield return SolveCurrentBoard();
            Assert.IsInstanceOf<ResultWindow>(_ui.Current);
            yield return Capture("impossible_result");
            yield return Click("Primary");

            // Khổng lồ: Plumb lưới 12×12.
            yield return ShowChallengeCard("Khổng lồ");
            yield return PlayChallenge("Khổng lồ", "Plumb");
            yield return Capture("big_plumb");
            yield return SolveCurrentBoard();
            Assert.IsInstanceOf<ResultWindow>(_ui.Current);
            yield return Capture("big_result");
            yield return Click("Primary");
            yield return ShowChallengeCard("Đua");
            yield return Capture("challenges_after");
            yield return Click("Back");

            // Thành tựu (sau 3 đề đã mở được vài cái)
            yield return Click("Achievements");
            yield return Capture("achievements");
            yield return Click("Back");

            // Bộ sưu tập tranh: giải bức đầu, xem màu hiện ra, rồi quay lại bộ sưu tập
            yield return Click("Gallery");
            yield return Capture("gallery_empty");
            yield return Click("Picture");
            yield return SolveWithHints();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Capture("gallery_result");
            yield return Click("Secondary");
            yield return Capture("gallery_one_done");
            yield return Click("Back");

            // Thống kê
            yield return Click("Stats");
            yield return Capture("statistics");
            yield return Click("Back");

            // Cài đặt + giao diện tối
            yield return Click("Settings");
            yield return Capture("settings");
            yield return Click("Toggle");
            yield return Click("Back");
            yield return Capture("home_dark");
            yield return Click("Play", "StarsCard");
            yield return Capture("stars_dark");
            yield return Click("Back");

            // Đổi sang tiếng Anh: app nạp lại từ scene Init, mọi chữ dựng lại bằng ngôn ngữ mới.
            yield return Click("Settings");
            FindButtons("Toggle")[3].onClick.Invoke(); // thứ tự: giao diện, âm thanh, rung, ngôn ngữ
            yield return WaitForReload();
            yield return Capture("home_english");
            yield return Click("Play", "StarsCard");
            yield return Click("Hint");
            yield return Capture("stars_tactic_english");
            yield return Click("Back");
            yield return Click("Settings");
            FindButtons("Toggle")[3].onClick.Invoke(); // về lại tiếng Việt
            yield return WaitForReload();

            // Kiểu giao diện: về chế độ sáng, chụp màn chọn kiểu, rồi áp dụng lần lượt từng kiểu.
            yield return Click("Settings");
            yield return Click("Style");
            yield return Click("DarkToggle");
            yield return Capture("style_picker");
            foreach (var style in UiStyles.All.Where(s => s.Id != UiStyles.DefaultId).Append(UiStyles.Find(UiStyles.DefaultId)))
            {
                if (_ui.Current is not StyleWindow)
                {
                    yield return Click("Settings");
                    yield return Click("Style");
                }
                FindButton("Style_" + style.Id, null, required: true).onClick.Invoke();
                yield return WaitForReload();
                Assert.AreEqual(style.Id, UnityEngine.Object.FindFirstObjectByType<InitScope>().Container.Resolve<ThemeService>().Style.Id);
                if (style.Id == UiStyles.DefaultId) break; // kiểu cuối chỉ để trả lại mặc định
                yield return Capture("style_" + style.Id + "_home");
                yield return Click("Play", "StarsCard");
                yield return Capture("style_" + style.Id + "_stars");
                yield return Click("Back");
                if (style.IsThemed) yield return TourThemedSkin(style.Id);
            }

            Assert.IsInstanceOf<HomeWindow>(_ui.Current);
            Debug.Log($"[AppFlow] Đã chụp {_shot} màn hình vào {_screens}");
        }

        /// <summary>Skin chủ đề đổi cả hình vẽ, chữ và lời: chụp thêm các màn còn lại, kết quả, và chế độ tối.</summary>
        private IEnumerator TourThemedSkin(string id)
        {
            yield return Click("Play", "DuoCard");
            yield return Capture("style_" + id + "_duo");
            yield return Click("Back");
            yield return Click("Play", "PixelCard");
            yield return Capture("style_" + id + "_pixel");
            yield return Click("Back");

            yield return Click("Training");
            yield return Capture("style_" + id + "_training");
            yield return Click("Continue");
            yield return Click("Hint");
            yield return Capture("style_" + id + "_tactic");
            yield return SolveWithHints();
            yield return Capture("style_" + id + "_result");
            _ui.BackToRoot();
            yield return new WaitForSecondsRealtime(0.4f);

            yield return Click("Achievements");
            yield return Capture("style_" + id + "_achievements");
            yield return Click("Back");
            yield return Click("Settings");
            yield return Capture("style_" + id + "_settings");
            yield return Click("Toggle"); // chế độ tối
            yield return Click("Back");
            yield return Capture("style_" + id + "_home_dark");
            yield return Click("Play", "StarsCard");
            yield return Capture("style_" + id + "_stars_dark");
            yield return Click("Back");
            yield return Click("Settings");
            yield return Click("Toggle"); // về chế độ sáng
            yield return Click("Back");
        }

        /// <summary>Chờ app nạp lại từ scene Init (đổi ngôn ngữ, đổi kiểu giao diện) rồi gắn lại camera chụp.</summary>
        private IEnumerator WaitForReload()
        {
            // Nạp lại luôn đi qua màn tải: chờ nó hiện ra (cửa sổ cũ còn sống tới lúc đó) rồi chờ nó biến mất.
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() != null, 15);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<HomeWindow>() is { isActiveAndEnabled: true }
                                         && UnityEngine.Object.FindFirstObjectByType<InitScope>().Container != null
                                         && UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() == null, 15);
            yield return new WaitForSecondsRealtime(0.5f);
            _ui = UnityEngine.Object.FindFirstObjectByType<InitScope>().Container.Resolve<UiService>();
            if (_target != null) _target.Release();
            SetUpCapture();
        }

        /// <summary>Bấm Gợi ý → Áp dụng liên tục tới khi cửa sổ kết quả hiện ra.</summary>
        private IEnumerator SolveWithHints()
        {
            for (var i = 0; i < 400 && _ui.Current is not ResultWindow; i++)
            {
                var apply = FindButton("Apply", null, required: false);
                if (apply != null) yield return Click("Apply");
                else if (FindButton("Hint", null, required: false) != null) yield return Click("Hint");
                else yield return null;
            }
            Assert.IsInstanceOf<ResultWindow>(_ui.Current, "phải giải xong và hiện kết quả");
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>Cuộn màn Thử thách tới thẻ của một loại thử thách.</summary>
        private IEnumerator ShowChallengeCard(string card)
        {
            var rt = (RectTransform)_ui.Current.GetComponentsInChildren<Transform>().First(t => t.name == card);
            var content = (RectTransform)rt.parent;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, -rt.anchoredPosition.y - 40);
            yield return new WaitForSecondsRealtime(0.3f);
        }

        /// <summary>Bấm Chơi ở hàng của một trò trong thẻ thử thách.</summary>
        private IEnumerator PlayChallenge(string card, string game)
        {
            var cardTransform = _ui.Current.GetComponentsInChildren<Transform>().First(t => t.name == card);
            var row = cardTransform.GetComponentsInChildren<Transform>().First(t => t.name == game);
            row.GetComponentsInChildren<Button>().First(b => b.name == "Play").onClick.Invoke();
            yield return null;
            yield return new WaitForSecondsRealtime(0.6f);
            yield return WaitForLoading();
            Assert.IsInstanceOf<GameWindow>(_ui.Current, $"{card} · {game} phải mở bàn chơi");
        }

        /// <summary>Giải bàn đang mở bằng chuỗi suy luận (thử thách không có nút Gợi ý), chờ qua đoạn mừng thắng.</summary>
        private IEnumerator SolveCurrentBoard()
        {
            var board = ((GameWindow)_ui.Current).CurrentSession.Board;
            for (var step = 0; step < 3000 && !board.IsSolved; step++)
            {
                var tactic = board.FindTactic();
                Assert.IsNotNull(tactic, "hết bước suy luận khi chưa giải xong");
                board.ApplyTactic(tactic);
                if (step % 10 == 9) yield return null;
            }
            Assert.IsTrue(board.IsSolved);
            yield return new WaitForSecondsRealtime(1.9f);
        }

        private IEnumerator Click(string name, string under = null)
        {
            FindButton(name, under, required: true).onClick.Invoke();
            yield return null;
            yield return new WaitForSecondsRealtime(0.35f); // chờ animation mở cửa sổ
            yield return WaitForLoading();
        }

        private Button FindButton(string name, string under, bool required)
        {
            var root = _ui.Current.transform;
            if (under != null) root = root.GetComponentsInChildren<Transform>().First(t => t.name == under);
            var button = root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name && b.isActiveAndEnabled);
            if (required) Assert.IsNotNull(button, $"Không thấy nút '{name}' trên {_ui.Current.name}");
            return button;
        }

        private Button[] FindButtons(string name) =>
            _ui.Current.GetComponentsInChildren<Button>().Where(b => b.name == name).ToArray();

        /// <summary>Vào trò thì có màn tải ngắn che màn hình: chờ nó thu lại hẳn rồi mới thao tác tiếp.</summary>
        private static IEnumerator WaitForLoading()
        {
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() == null, 30); // có trò sinh đề lâu (dựng ngay dưới màn tải)
        }

        private static IEnumerator WaitUntil(Func<bool> condition, float seconds)
        {
            var end = Time.realtimeSinceStartup + seconds;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > end) Assert.Fail("Hết thời gian chờ");
                yield return null;
            }
        }

        /// <summary>Chuyển canvas sang ScreenSpaceCamera để vẽ được vào RenderTexture 1080×1920.</summary>
        private void SetUpCapture()
        {
            _target = new RenderTexture(1080, 1920, 24);
            _captureCamera = new GameObject("CaptureCamera").AddComponent<Camera>();
            _captureCamera.targetTexture = _target;
            _captureCamera.clearFlags = CameraClearFlags.SolidColor;
            _captureCamera.backgroundColor = Color.black;
            _captureCamera.orthographic = true;
            _captureCamera.enabled = false;

            var canvas = GameObject.Find("UiRoot").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _captureCamera;
            canvas.planeDistance = 10;
        }

        private IEnumerator Capture(string name)
        {
            yield return null; // WaitForEndOfFrame không chạy tiếp trong batchmode
            Canvas.ForceUpdateCanvases();
            _captureCamera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            _shot++;
            File.WriteAllBytes(Path.Combine(_screens, $"{_shot:00}_{name}.png"), texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);
        }
    }
}
