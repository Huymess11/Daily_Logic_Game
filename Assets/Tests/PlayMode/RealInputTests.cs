using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DailyLogic.App;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using DailyLogic.Games;
using DailyLogic.Games.Duo;
using DailyLogic.Games.Isles;
using DailyLogic.Games.Pixel;
using DailyLogic.Games.Recall;
using DailyLogic.Games.Plumb;
using DailyLogic.Games.Rects;
using DailyLogic.Games.Slide;
using DailyLogic.Games.Stack;
using DailyLogic.Games.Stars;
using DailyLogic.Games.Sudoku;
using DailyLogic.Games.Tetra;
using DailyLogic.Games.Tint;
using DailyLogic.Games.Trail;
using DailyLogic.Games.Trio;
using DailyLogic.Meta.Games;
using DailyLogic.Meta.Tutorials;
using DailyLogic.Meta.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.PlayTests
{
    /// <summary>
    /// "Người chơi máy": chơi thật cả ba trò bằng chạm và kéo ở đúng tọa độ trên màn hình,
    /// đi qua EventSystem + GraphicRaycaster như ngón tay thật. Không gọi thẳng vào model:
    /// nếu một ô bị che, chạm lệch, hay nút không bấm được thì test sẽ bắt được.
    /// </summary>
    public class RealInputTests
    {
        private string _screens;
        private UiService _ui;
        private Camera _camera;
        private RenderTexture _target;
        private int _shot;

        [SetUp]
        public void SetUp()
        {
            var save = Path.Combine(Application.temporaryCachePath, "realinput_save");
            if (Directory.Exists(save)) Directory.Delete(save, true);
            JsonFileStorage.OverrideFolder = save;
            _screens = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Screens", "RealInput"));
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
        public IEnumerator Play_all_three_games_by_touch()
        {
            SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() != null, 15);
            yield return WaitUntil(() => UnityEngine.Object.FindFirstObjectByType<OnboardingWindow>() is { isActiveAndEnabled: true }
                                         && UnityEngine.Object.FindFirstObjectByType<LoadingScreen>() == null, 15);
            yield return new WaitForSecondsRealtime(0.5f);
            _ui = UnityEngine.Object.FindFirstObjectByType<InitScope>().Container.Resolve<UiService>();
            var meta = UnityEngine.Object.FindFirstObjectByType<MetaScope>().Container;
            var games = meta.Resolve<IReadOnlyList<IPuzzleGame>>();
            foreach (var game in games) meta.Resolve<TutorialFacade>().MarkCompleted(game.Id);
            SetUpCamera();

            // Màn chào lần đầu: chạm "Tiếp" 3 lần như người chơi.
            for (var i = 0; i < 3; i++) yield return TapButton("Next");
            Assert.IsInstanceOf<HomeWindow>(_ui.Current);

            // ---------- Stars ----------
            yield return TapButton("Play", "StarsCard");
            var stars = (StarsBoardModel)Session.Board;
            var n = stars.Level.Size;
            var sol = stars.Level.SolutionColumns;

            // Kéo qua 3 ô không có sao ở hàng 0 → đánh X cả 3, rồi Hoàn tác một lần là mất cả 3.
            var dragCols = Enumerable.Range(0, n).Where(c => c != sol[0]).Take(3).ToArray();
            yield return Drag(dragCols.Select(c => Cell($"Tile_0_{c}")).ToArray());
            Assert.IsTrue(dragCols.All(c => stars.States[c] == TileState.Cross), "kéo phải đánh X các ô đi qua");
            yield return Capture("stars_after_drag");
            yield return TapButton("Undo");
            Assert.IsTrue(dragCols.All(c => stars.States[c] == TileState.Empty), "một lần Hoàn tác gỡ cả lần kéo");

            for (var r = 0; r < n; r++)
            {
                yield return Tap(Cell($"Tile_{r}_{sol[r]}"));
                yield return Tap(Cell($"Tile_{r}_{sol[r]}"));
                Assert.AreEqual(TileState.Star, stars.States[stars.Level.Index(r, sol[r])], $"hàng {r}: chạm 2 lần phải ra sao");
            }
            yield return WaitForResult();
            yield return Capture("stars_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Duo ----------
            yield return TapButton("Play", "DuoCard");
            var duo = (DuoBoardModel)Session.Board;
            for (var i = 0; i < duo.Level.Solution.Length; i++)
            {
                if (duo.Level.Givens[i]) continue;
                var cell = Cell($"Tile_{i / duo.Size}_{i % duo.Size}");
                var taps = duo.Level.Solution[i] == 0 ? 1 : 2;
                for (var t = 0; t < taps; t++) yield return Tap(cell, settle: false);
            }
            yield return WaitForResult();
            yield return Capture("duo_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Pixel: kéo tô từng khối ----------
            yield return TapButton("Play", "PixelCard");
            var pixel = (PixelBoardModel)Session.Board;
            var size = pixel.Size;
            for (var r = 0; r < size; r++)
            {
                var c = 0;
                while (c < size)
                {
                    if (!pixel.Level.Solution[r * size + c])
                    {
                        c++;
                        continue;
                    }
                    var run = new List<RectTransform>();
                    while (c < size && pixel.Level.Solution[r * size + c]) run.Add(Cell($"Cell_{r}_{c++}"));
                    if (run.Count == 1) yield return Tap(run[0], settle: false);
                    else yield return Drag(run.ToArray(), settle: false);
                }
                if (r == size / 2) yield return Capture("pixel_half_drawn");
            }
            yield return WaitForResult();
            yield return Capture("pixel_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Rects: kéo từ góc này tới góc kia để vẽ từng hình chữ nhật ----------
            yield return TapButton("Play", "RectsCard");
            var rects = (RectsBoardModel)Session.Board;
            var rs = rects.Size;
            for (var k = 0; k < rects.Level.ClueCells.Length; k++)
            {
                var cells = Enumerable.Range(0, rs * rs).Where(i => rects.Level.Solution[i] == k + 1).ToList();
                RectTransform At(int i) => Cell($"Cell_{i / rs}_{i % rs}");
                if (cells.Count == 1) yield return Tap(At(cells[0]), settle: false);
                else yield return Drag(new[] { At(cells.First()), At(cells.Last()) }, settle: false);
                Assert.IsTrue(cells.All(i => rects.OwnerAt(i) == k + 1), $"kéo phải vẽ được hình của số thứ {k}");
                if (k == rects.Level.ClueCells.Length / 2) yield return Capture("rects_half_drawn");
            }
            yield return WaitForResult();
            yield return Capture("rects_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Plumb: chạm từng ô cho tới khi đúng hướng; nước chảy dần ra từ nguồn ----------
            yield return TapButton("Play", "PlumbCard");
            var plumb = (PlumbBoardModel)Session.Board;
            var ps = plumb.Size;
            for (var i = 0; i < ps * ps; i++)
            {
                var cell = Cell($"Cell_{i / ps}_{i % ps}");
                for (var t = 0; t < 4 && plumb.MaskAt(i) != plumb.Level.Solution[i]; t++) yield return Tap(cell, settle: false);
                Assert.AreEqual(plumb.Level.Solution[i], plumb.MaskAt(i), $"chạm phải xoay được ô {i} về đúng hướng");
                if (i == ps * ps / 2) yield return Capture("plumb_half_turned");
            }
            yield return WaitForResult();
            yield return Capture("plumb_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Isles: chạm vào khoảng giữa hai đảo để xây cầu; đường nối đầu tiên thử bằng thao tác kéo ----------
            yield return TapButton("Play", "IslesCard");
            var isles = (IslesBoardModel)Session.Board;
            var bridged = Enumerable.Range(0, isles.Level.LinkCount).Where(k => isles.Level.Solution[k] > 0).ToList();
            var firstLink = bridged[0];
            yield return Drag(new[] { Cell($"Island_{isles.Level.LinkA[firstLink]}"), Cell($"Island_{isles.Level.LinkB[firstLink]}") }, settle: false);
            Assert.AreEqual(1, isles.Bridges(firstLink), "kéo từ đảo sang đảo phải xây 1 cầu");
            foreach (var k in bridged)
            {
                for (var t = 0; t < 3 && isles.Bridges(k) != isles.Level.Solution[k]; t++) yield return Tap(Cell($"Link_{k}"), settle: false);
                Assert.AreEqual(isles.Level.Solution[k], isles.Bridges(k), $"chạm vào khoảng giữa hai đảo phải xây cầu ở đường nối {k}");
                if (k == bridged[bridged.Count / 2]) yield return Capture("isles_half_built");
            }
            yield return WaitForResult();
            yield return Capture("isles_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Tetra: kéo tô từng khối 4 ô (theo hàng), ô lẻ thì chạm ----------
            yield return TapButton("Play", "TetraCard");
            var tetra = (TetraBoardModel)Session.Board;
            var ts = tetra.Size;
            for (var r = 0; r < ts; r++)
            {
                var c = 0;
                while (c < ts)
                {
                    if (!tetra.Level.Solution[r * ts + c])
                    {
                        c++;
                        continue;
                    }
                    var run = new List<RectTransform>();
                    while (c < ts && tetra.Level.Solution[r * ts + c]) run.Add(Cell($"Cell_{r}_{c++}"));
                    if (run.Count == 1) yield return Tap(run[0], settle: false);
                    else yield return Drag(run.ToArray(), settle: false);
                }
                if (r == ts / 2) yield return Capture("tetra_half_shaded");
            }
            yield return WaitForResult();
            yield return Capture("tetra_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Sudoku: chạm ô trống rồi chạm phím số ----------
            yield return TapButton("Play", "SudokuCard");
            var sudoku = (SudokuBoardModel)Session.Board;
            var filled = 0;
            for (var i = 0; i < 81; i++)
            {
                if (sudoku.Level.Givens[i] != 0) continue;
                yield return Tap(Cell($"Cell_{i / 9}_{i % 9}"), settle: false);
                yield return TapButton("Digit_" + sudoku.Level.Solution[i]);
                Assert.AreEqual(sudoku.Level.Solution[i], sudoku.DigitAt(i), $"điền được ô {i}");
                if (++filled == 20) yield return Capture("sudoku_half_filled");
            }
            yield return WaitForResult();
            yield return Capture("sudoku_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Tint: chạm chọn màu rồi chạm mảng, theo lời giải ít lượt nhất ----------
            yield return TapButton("Play", "TintCard");
            var tint = (TintBoardModel)Session.Board;
            var plan = TintSolver.Solve(tint.Colors(), tint.Size, tint.Level.Par);
            Assert.IsNotNull(plan);
            foreach (var (tintCell, tintColor) in plan)
            {
                yield return TapButton("Color_" + tintColor);
                yield return Tap(Cell($"Cell_{tintCell / tint.Size}_{tintCell % tint.Size}"));
                if (tint.MovesUsed == 1) yield return Capture("tint_first_move");
            }
            Assert.AreEqual(tint.Level.Par, tint.MovesUsed, "tô đúng số lượt cho phép");
            yield return WaitForResult();
            yield return Capture("tint_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Trail: kéo một mạch từ số 1 qua mọi ô theo lời giải ----------
            yield return TapButton("Play", "TrailCard");
            var trail = (TrailBoardModel)Session.Board;
            var tn = trail.Size * trail.Size;
            var route = Enumerable.Range(1, tn).Select(step => System.Array.IndexOf(trail.Level.Solution, step))
                .Select(cell => Cell($"Cell_{cell / trail.Size}_{cell % trail.Size}")).ToArray();
            yield return Drag(route.Take(tn / 2 + 1).ToArray(), settle: false);
            Assert.AreEqual(tn / 2 + 1, trail.Length, "kéo nửa đường");
            yield return Capture("trail_half_drawn");
            yield return Drag(route.Skip(tn / 2).ToArray(), settle: false);
            yield return WaitForResult();
            yield return Capture("trail_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Slide: chạm mũi tên bị chặn thì nó ở yên; chạm theo thứ tự rút thì dọn sạch bảng ----------
            yield return TapButton("Play", "SlideCard");
            var slide = (SlideBoardModel)Session.Board;
            var ss = slide.Level.Size;
            var stuck = Enumerable.Range(0, slide.Level.Count).Where(k => !slide.IsFree(k)).DefaultIfEmpty(-1).First();
            if (stuck >= 0)
            {
                var stuckCell = slide.Level.Head(stuck);
                yield return Tap(Cell($"Cell_{stuckCell / ss}_{stuckCell % ss}"));
                Assert.IsFalse(slide.IsRemoved(stuck), "mũi tên bị chặn không rút được");
            }
            var taken = 0;
            foreach (var k in slide.Level.Order)
            {
                var head = slide.Level.Head(k);
                yield return Tap(Cell($"Cell_{head / ss}_{head % ss}"), settle: false);
                Assert.IsTrue(slide.IsRemoved(k), $"rút được mũi tên {k}");
                if (++taken == slide.Level.Count / 2) yield return Capture("slide_half_cleared");
            }
            yield return WaitForResult();
            yield return Capture("slide_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Trio: chạm ba thẻ của từng bộ ba ----------
            yield return TapButton("Play", "TrioCard");
            var trio = (TrioBoardModel)Session.Board;
            for (var set = 0; set < trio.Level.Sets; set++)
            {
                foreach (var card in new[] { trio.Level.SetA[set], trio.Level.SetB[set], trio.Level.SetC[set] })
                    yield return Tap(Cell($"Card_{card}"), settle: false);
                Assert.IsTrue(trio.IsFound(set), $"chạm ba thẻ thì tìm được bộ ba {set}");
                if (set == 0) yield return Capture("trio_first_found");
            }
            yield return WaitForResult();
            yield return Capture("trio_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Recall: chờ hết lúc cho xem, rồi chạm thẻ theo dãy ----------
            yield return TapButton("Play", "RecallCard");
            var recall = (RecallBoardModel)Session.Board;
            yield return new WaitForSecondsRealtime(recall.Level.Preview + 0.5f);
            var used = new System.Collections.Generic.HashSet<int>();
            for (var step = 0; step < recall.Level.Goal.Length; step++)
            {
                var pick = Enumerable.Range(0, recall.Level.Count).First(i => !used.Contains(i) && recall.Level.Symbols[i] == recall.Level.Goal[step]);
                used.Add(pick);
                yield return Tap(Cell($"Card_{pick}"), settle: false);
                Assert.AreEqual(step + 1, recall.Found, $"chạm đúng thẻ ở bước {step + 1}");
                if (step == 0) yield return Capture("recall_first_found");
            }
            yield return WaitForResult();
            yield return Capture("recall_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Stack: chạm các ô theo thứ tự dọn sạch ----------
            yield return TapButton("Play", "StackCard");
            var stack = (StackBoardModel)Session.Board;
            var stackTaps = 0;
            foreach (var tile in stack.Level.Order)
            {
                yield return Tap(Cell($"Tile_{tile}"), settle: false);
                Assert.IsFalse(stack.OnBoard(tile), $"chạm được ô {tile}");
                if (++stackTaps == 6) yield return Capture("stack_tray");
            }
            yield return WaitForResult();
            yield return Capture("stack_solved_by_touch");
            yield return TapButton("Primary");

            // ---------- Thử thách ba mạng: đi sai thật thì mất mạng ----------
            yield return TapButton("Challenges");
            var plays = _ui.Current.GetComponentsInChildren<Button>().Where(b => b.name == "Play").ToArray();
            yield return Tap((RectTransform)plays[games.Count(g => g.TrainingTiers.Count > 0 && g.Id != "stack")].transform); // hàng đầu của thẻ "Ba mạng" = Stars (sau các hàng Hẹn giờ)
            var lives = (StarsBoardModel)Session.Board;
            var ls = lives.Level.SolutionColumns;
            yield return Tap(Cell($"Tile_0_{ls[0]}"));
            yield return Tap(Cell($"Tile_0_{ls[0]}"));
            yield return Tap(Cell($"Tile_1_{ls[0]}"));          // X: hợp lệ
            yield return Tap(Cell($"Tile_1_{ls[0]}"));          // sao chạm sao → mất mạng
            var hud = _ui.Current.GetComponentsInChildren<Text>().First(t => t.name == "Timer");
            Assert.AreEqual("Mạng 2/3", hud.text);
            Assert.AreEqual(TileState.Cross, lives.States[lives.Level.Index(1, ls[0])]);
            yield return Capture("lives_after_mistake");
            yield return TapButton("Back");
            yield return TapButton("Back");

            Assert.IsInstanceOf<HomeWindow>(_ui.Current);
        }

        private GameSession Session => ((GameWindow)_ui.Current).CurrentSession;

        private RectTransform Cell(string name) =>
            (RectTransform)_ui.Current.GetComponentsInChildren<Transform>().First(t => t.name == name);

        private IEnumerator TapButton(string name, string under = null)
        {
            var root = _ui.Current.transform;
            if (under != null) root = root.GetComponentsInChildren<Transform>().First(t => t.name == under);
            var button = root.GetComponentsInChildren<Button>().First(b => b.name == name && b.isActiveAndEnabled);
            yield return Tap((RectTransform)button.transform);
        }

        /// <summary>Chạm vào giữa phần tử: raycast ở đúng tọa độ màn hình, phải trúng chính nó, rồi gửi down/up/click.</summary>
        private IEnumerator Tap(RectTransform target, bool settle = true)
        {
            ScrollIntoView(target);
            var (hit, data) = Raycast(target);
            var pressed = ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerDownHandler);
            var clickTarget = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
            ExecuteEvents.Execute(pressed ?? hit, data, ExecuteEvents.pointerUpHandler);
            if (clickTarget != null && (pressed == null || pressed == clickTarget))
                ExecuteEvents.Execute(clickTarget, data, ExecuteEvents.pointerClickHandler);
            yield return null;
            if (settle) yield return new WaitForSecondsRealtime(0.3f);
            if (settle) yield return WaitForLoading();
        }

        /// <summary>Nhấn ở ô đầu, rê qua các ô tiếp theo, thả tay: đúng chuỗi sự kiện của một lần kéo ngón tay.</summary>
        private IEnumerator Drag(RectTransform[] path, bool settle = true)
        {
            var (first, data) = Raycast(path[0]);
            var pressed = ExecuteEvents.ExecuteHierarchy(first, data, ExecuteEvents.pointerDownHandler);
            yield return null;
            foreach (var cell in path.Skip(1))
            {
                var (hit, _) = Raycast(cell);
                ExecuteEvents.ExecuteHierarchy(hit, data, ExecuteEvents.pointerEnterHandler);
                yield return null;
            }
            ExecuteEvents.Execute(pressed ?? first, data, ExecuteEvents.pointerUpHandler);
            yield return null;
            if (settle) yield return new WaitForSecondsRealtime(0.3f);
        }

        /// <summary>Như người chơi vuốt danh sách: cuộn tới khi phần tử nằm trong vùng nhìn thấy.</summary>
        private void ScrollIntoView(RectTransform target)
        {
            var scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll == null) return;
            var viewport = (RectTransform)scroll.transform;
            for (var i = 0; i < 40; i++)
            {
                Canvas.ForceUpdateCanvases();
                var point = RectTransformUtility.WorldToScreenPoint(_camera, target.TransformPoint(target.rect.center));
                if (RectTransformUtility.RectangleContainsScreenPoint(viewport, point, _camera)) return;
                var viewportCenter = RectTransformUtility.WorldToScreenPoint(_camera, viewport.TransformPoint(viewport.rect.center));
                var step = point.y < viewportCenter.y ? -0.08f : 0.08f;
                scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition + step);
            }
        }

        private (GameObject hit, PointerEventData data) Raycast(RectTransform target)
        {
            var screen = RectTransformUtility.WorldToScreenPoint(_camera, target.TransformPoint(target.rect.center));
            var data = new PointerEventData(EventSystem.current) { position = screen, button = PointerEventData.InputButton.Left };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsTrue(hits.Count > 0, $"Chạm vào {target.name} không trúng gì");
            var hit = hits[0].gameObject;
            Assert.IsTrue(hit.transform == target || hit.transform.IsChildOf(target),
                $"Chạm vào {target.name} nhưng trúng {hit.name} (bị che?)");
            data.pointerCurrentRaycast = data.pointerPressRaycast = hits[0];
            return (hit, data);
        }

        private IEnumerator WaitForResult()
        {
            yield return WaitUntil(() => _ui.Current is ResultWindow, 5);
            yield return new WaitForSecondsRealtime(0.4f);
        }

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

        private void SetUpCamera()
        {
            _target = new RenderTexture(1080, 1920, 24);
            _camera = new GameObject("CaptureCamera").AddComponent<Camera>();
            _camera.targetTexture = _target;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.orthographic = true;
            _camera.enabled = false;
            var canvas = GameObject.Find("UiRoot").GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _camera;
            canvas.planeDistance = 10;
            Canvas.ForceUpdateCanvases();
        }

        private IEnumerator Capture(string name)
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(_screens, $"{++_shot:00}_{name}.png"), texture.EncodeToPNG());
            UnityEngine.Object.Destroy(texture);
        }
    }
}
