#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace DailyLogic.App
{
    /// <summary>
    /// Chế độ chơi thử hiện trên màn hình (chỉ trong Editor): tự bấm qua mọi trò và mọi màn chính với nhịp chậm
    /// để người xem theo dõi được, có dòng chữ ở đáy cho biết đang làm gì. Ảnh chụp và lỗi ghi vào Logs/LivePlay.
    /// Bật bằng menu DailyLogic → Auto Play Demo (hoặc DevLauncher.OpenAndAutoPlay từ dòng lệnh).
    /// </summary>
    public sealed class AutoPlayDemo : MonoBehaviour
    {
        public const string SessionKey = "DailyLogic.AutoPlay";
        private const float Step = 0.45f;

        private static readonly string[] Games =
        {
            "Stars", "Duo", "Pixel", "Rects", "Plumb", "Isles", "Tetra", "Sudoku", "Tint", "Trail", "Slide", "Trio", "Recall", "Stack",
        };

        private Text _caption;
        private UiService _ui;
        private string _dir;
        private int _shot;
        private readonly List<string> _problems = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (!UnityEditor.SessionState.GetBool(SessionKey, false)) return;
            UnityEditor.SessionState.SetBool(SessionKey, false);
            var go = new GameObject("AutoPlayDemo");
            DontDestroyOnLoad(go);
            go.AddComponent<AutoPlayDemo>();
        }

        private void Awake()
        {
            Application.runInBackground = true; // vẫn chạy khi cửa sổ Unity không được focus
            _dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "LivePlay"));
            Directory.CreateDirectory(_dir);
            foreach (var f in Directory.GetFiles(_dir)) File.Delete(f);
            Application.logMessageReceived += OnLog;
            BuildCaption();
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void OnLog(string message, string stack, LogType type)
        {
            if (type is LogType.Exception or LogType.Error or LogType.Assert)
                _problems.Add($"[{type}] {message}\n{stack}");
        }

        private void BuildCaption()
        {
            var canvas = new GameObject("Caption", typeof(Canvas), typeof(CanvasScaler)).GetComponent<Canvas>();
            canvas.transform.SetParent(transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            var scaler = canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;
            var bar = new GameObject("Bar", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            bar.transform.SetParent(canvas.transform, false);
            bar.color = new Color(0.12f, 0.09f, 0.08f, 0.82f);
            bar.raycastTarget = false;
            var rt = bar.rectTransform;
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.sizeDelta = new Vector2(0, 96);
            _caption = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
            _caption.transform.SetParent(bar.transform, false);
            _caption.font = Resources.Load<Font>("Fonts/Baloo2-SemiBold") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _caption.fontSize = 38;
            _caption.color = Color.white;
            _caption.alignment = TextAnchor.MiddleCenter;
            _caption.raycastTarget = false;
            var trt = _caption.rectTransform;
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(24, 0);
            trt.offsetMax = new Vector2(-24, 0);
        }

        private void Say(string text)
        {
            _caption.text = "▶ Chơi thử: " + text;
            Debug.Log("[AutoPlay] " + text);
        }

        private IEnumerator Start()
        {
            yield return WaitForApp();
            yield return Shot("home");
            yield return PressDemo("StarsCard");

            // Màn chào lần đầu (nếu có)
            for (var i = 0; i < 4 && Find("Next") != null && _ui.Current is not null && _ui.Current.GetType().Name == "OnboardingWindow"; i++)
                yield return Click("Next");

            for (var g = 0; g < Games.Length; g++)
            {
                var name = Games[g];
                Say($"{name} ({g + 1}/{Games.Length}) · đề hôm nay");
                if (!Has("Play", name + "Card")) { Problem($"Không thấy thẻ {name} trên trang chủ"); continue; }
                yield return Click("Play", name + "Card");
                yield return Wait(0.8f);
                if (Find("Skip") != null)
                {
                    yield return Shot(name + "_tutorial");
                    yield return Click("Skip");
                }
                yield return Shot(name + "_board");
                yield return SolveWithHints(name);
                yield return Shot(name + "_result");
                yield return Wait(0.8f);
                if (Find("Primary") != null) yield return Click("Primary");
                yield return BackHome();
            }

            // Danh sách màn từ thẻ trò, chơi một màn luyện tập
            foreach (var name in new[] { "Sudoku", "Stack" })
            {
                Say($"{name} · mở danh sách màn từ thẻ trò");
                yield return Click("Levels", name + "Card");
                yield return Wait(1.2f);
                yield return Shot(name + "_levels");
                yield return Click("Continue");
                yield return Wait(0.6f);
                if (Find("Skip") != null) yield return Click("Skip");
                Say($"{name} · màn luyện tập");
                yield return SolveWithHints(name + " luyện tập");
                yield return Shot(name + "_training_result");
                yield return Wait(0.8f);
                yield return BackHome();
            }

            // Thử thách
            Say("Thử thách · Hẹn giờ");
            yield return Click("Challenges");
            yield return Wait(1f);
            yield return Shot("challenges");
            yield return Click("Play");
            yield return Wait(0.6f);
            yield return SolveWithHints("Thử thách");
            yield return Shot("challenge_result");
            yield return Wait(0.8f);
            yield return BackHome();

            // Tranh, Thành tựu, Thống kê, Cài đặt
            Say("Bộ sưu tập tranh");
            yield return Click("Gallery");
            yield return Wait(1f);
            yield return Shot("gallery");
            yield return BackHome();
            Say("Thành tựu");
            yield return Click("Achievements");
            yield return Wait(1.2f);
            yield return Shot("achievements");
            yield return BackHome();
            Say("Thống kê");
            yield return Click("Stats");
            yield return Wait(1.2f);
            yield return Shot("statistics");
            yield return BackHome();

            // 3 theme
            foreach (var id in new[] { "woodland", "sealife", "cats" })
            {
                Say("Đổi theme: " + id);
                yield return Click("Settings");
                yield return Wait(0.6f);
                yield return Click("Style");
                yield return Wait(0.8f);
                yield return Shot("style_picker_" + id);
                yield return Click("Style_" + id);
                yield return WaitForApp();
                yield return Wait(1.5f);
                yield return Shot("theme_" + id + "_home");
                yield return Click("Play", "SlideCard");
                yield return Wait(1.2f);
                yield return Shot("theme_" + id + "_slide");
                yield return BackHome();
            }

            File.WriteAllText(Path.Combine(_dir, "problems.txt"), string.Join("\n\n", _problems));
            File.WriteAllText(Path.Combine(_dir, "done.txt"), $"shots {_shot}, problems {_problems.Count}");
            Say(_problems.Count == 0 ? "xong, không có lỗi" : $"xong, {_problems.Count} lỗi (xem Logs/LivePlay)");
        }

        private IEnumerator WaitForApp()
        {
            var end = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < end)
            {
                var scope = FindFirstObjectByType<InitScope>();
                if (scope != null && scope.Container != null)
                {
                    var ui = scope.Container.Resolve<UiService>();
                    if (ui.Current != null && ui.Current.isActiveAndEnabled)
                    {
                        _ui = ui;
                        yield return Wait(0.8f);
                        yield break;
                    }
                }
                yield return null;
            }
            Problem("App không mở được màn hình chính trong 120 giây");
        }

        private IEnumerator SolveWithHints(string what)
        {
            var end = Time.realtimeSinceStartup + 150f;
            var applies = 0;
            var celebrated = false;
            while (Time.realtimeSinceStartup < end)
            {
                if (_ui.Current != null && _ui.Current.GetType().Name == "ResultWindow") yield break;
                if (!celebrated && _ui.Current is Meta.Ui.GameWindow { CurrentSession: { Board: { IsSolved: true } } })
                {
                    // Chụp lúc pháo giấy đang bay và con vật đang nhảy.
                    celebrated = true;
                    yield return Wait(0.35f);
                    yield return Shot(what + "_win");
                    continue;
                }
                if (Find("Apply") is { } apply && ++applies == 3)
                {
                    // Chụp ngay sau một nước đi: thấy ô nảy và hạt bắn ra.
                    apply.onClick.Invoke();
                    yield return Wait(0.12f);
                    yield return Shot(what + "_move");
                }
                else if (Find("Apply") != null) yield return Click("Apply");
                else if (Find("Hint") != null) yield return Click("Hint");
                else if (_ui.Current is Meta.Ui.GameWindow { CurrentSession: { } session } && session.Board.FindTactic() is { } tactic)
                {
                    // Thử thách hẹn giờ không có nút Gợi ý: tự đi từng nước theo mẹo, chậm để người xem theo dõi.
                    session.Board.ApplyTactic(tactic);
                    yield return Wait(0.35f);
                }
                else yield return null;
            }
            Problem($"{what}: chưa giải xong sau 150 giây");
        }

        private IEnumerator BackHome()
        {
            for (var i = 0; i < 4 && _ui.Current != null && _ui.Current.GetType().Name != "HomeWindow"; i++)
            {
                if (Find("Back") != null) yield return Click("Back");
                else _ui.BackToRoot();
                yield return Wait(0.4f);
            }
        }

        private IEnumerator Click(string name, string under = null)
        {
            var button = Find(name, under);
            if (button == null)
            {
                Problem($"Không thấy nút '{name}'{(under != null ? " trong " + under : "")} trên {_ui.Current?.name}");
                yield break;
            }
            // Nháy nút một chút cho người xem thấy chỗ được bấm.
            var t = button.transform;
            var scale = t.localScale;
            t.localScale = scale * 0.92f;
            yield return Wait(0.12f);
            if (t != null) t.localScale = scale;
            button.onClick.Invoke();
            yield return Wait(Step);
        }

        private bool Has(string name, string under) => Find(name, under) != null;

        private Button Find(string name, string under = null)
        {
            if (_ui?.Current == null) return null;
            Transform root = _ui.Current.transform;
            if (under != null)
            {
                root = root.GetComponentsInChildren<Transform>().FirstOrDefault(x => x.name == under);
                if (root == null) return null;
            }
            return root.GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == name && b.isActiveAndEnabled && b.interactable);
        }

        /// <summary>Ấn giữ rồi thả một nút (không kích hoạt hành động) để chụp hiệu ứng nhún của nút và nội dung bên trong.</summary>
        private IEnumerator PressDemo(string objectName)
        {
            var go = GameObject.Find(objectName);
            var pop = go != null ? go.GetComponentInChildren<ButtonPop>() : null;
            if (pop == null) yield break;
            var data = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
                { button = UnityEngine.EventSystems.PointerEventData.InputButton.Left };
            pop.OnPointerDown(data);
            yield return new WaitForSecondsRealtime(0.15f);
            yield return Shot("home_press");
            pop.OnPointerUp(data);
            yield return new WaitForSecondsRealtime(0.08f);
            yield return Shot("home_release");
            yield return new WaitForSecondsRealtime(0.8f);
        }

        private IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            _shot++;
            var path = Path.Combine(_dir, $"{_shot:00}_{name}.png");
            _caption.enabled = false;
            _caption.transform.parent.gameObject.SetActive(false);
            yield return new WaitForEndOfFrame();
            // Đọc thẳng điểm ảnh màn hình (project không bật module ScreenCapture).
            var texture = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Destroy(texture);
            yield return null;
            _caption.transform.parent.gameObject.SetActive(true);
            _caption.enabled = true;
        }

        private void Problem(string text)
        {
            _problems.Add(text);
            Debug.LogWarning("[AutoPlay] " + text);
        }

        private static IEnumerator Wait(float seconds) => new WaitForSecondsRealtime(seconds);
    }
}
#endif
