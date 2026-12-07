using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Random = UnityEngine.Random;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Màn tải: mở ra từ một vòng tròn quanh logo (viền màu nhấn chạy theo mép), logo nảy vào, các ô trên tờ lịch
    /// hiện dần theo tiến độ như đang giải đề, điền xong thì logo nhún và bắn sao; khi xong thì vòng tròn thu lại
    /// vào logo để lộ màn bên dưới. Phía sau là các ký hiệu mờ trôi lên chậm.
    /// Dùng lúc mở app (<see cref="Create"/>) và bản ngắn hơn khi vào một trò (<see cref="CreateForGame"/>).
    /// Điền ô có tốc độ tối đa nên dù tải rất nhanh người chơi vẫn kịp thấy logo hoàn chỉnh.
    /// </summary>
    public sealed class LoadingScreen : MonoBehaviour
    {
        private sealed class Timing
        {
            public float Appear;       // vòng tròn mở hết màn hình
            public float Fill;         // điền từ 0 tới hết mất ít nhất chừng này giây
            public float SolvedHold;   // nhún + bắn sao trước khi báo xong
            public float Close;        // vòng tròn thu lại
            public int Sparks;
        }

        private static readonly Timing Boot = new() { Appear = 0.55f, Fill = 1.1f, SolvedHold = 0.45f, Close = 0.55f, Sparks = 16 };
        private static readonly Timing Game = new() { Appear = 0.4f, Fill = 0.5f, SolvedHold = 0.3f, Close = 0.45f, Sparks = 10 };

        private const float MarkPopTime = 0.32f;
        private const float LogoSize = 480f;
        private const float EdgeBand = 22f;   // dải màu nhấn chạy theo mép vòng tròn
        private const float EdgeInk = 6f;     // viền mực mảnh ngoài dải màu
        private static readonly Vector2 LogoPosition = new(0f, 270f);

        private struct Floater
        {
            public Image Image;
            public Vector2 Normalized;
            public float Speed, Sway, Phase, Spin, Alpha;
        }

        private struct Spark
        {
            public Image Image;
            public Vector2 Position, Velocity;
            public float Age, Life, Spin;
        }

        private Timing _timing;
        private RectTransform _canvasRect, _iris, _content, _edge, _edgeInk;
        private Image _irisImage;
        private Mask _irisMask;
        private CanvasGroup _group, _heroGroup, _titleGroup, _footerGroup;
        private RectTransform _floatLayer, _hero, _titles, _sparkLayer, _barFill;
        private GameLogo.View _logo;
        private Text _status;
        private string _statusText;
        private int _dots = -1;
        private float[] _markShownAt;
        private readonly List<Floater> _floaters = new();
        private readonly List<Spark> _sparks = new();
        private float _time, _shown, _target, _solvedAt = -1f, _close;

        private static int _covering;
        private bool _counted;

        /// <summary>Có màn tải đang che màn hình (chưa bắt đầu thu lại). Màn bên dưới chờ tới lúc này mới diễn hiệu ứng hiện vào.</summary>
        public static bool AnyCovering => _covering > 0;

        /// <summary>Tiến độ tải thật (0..1). Chỉ tăng; phần hiển thị đuổi theo với tốc độ giới hạn.</summary>
        public float Progress
        {
            set => _target = Mathf.Max(_target, Mathf.Clamp01(value));
        }

        /// <summary>Vòng tròn đã phủ kín màn hình: có thể dựng màn bên dưới mà người chơi không thấy.</summary>
        public bool IsCovered => _time >= _timing.Appear;

        /// <summary>Đã điền đủ ô và chạy xong hiệu ứng "giải xong".</summary>
        public bool IsComplete => _solvedAt >= 0f && _time >= _solvedAt + _timing.SolvedHold;

        /// <summary>Màn tải lúc mở app.</summary>
        public static LoadingScreen Create(UiFactory factory) =>
            Create(factory, Boot, GameLogo.Wordmark(factory.Theme.Get(ColorRole.Accent)), Loc.T("Đang chuẩn bị đề hôm nay"));

        /// <summary>Màn tải ngắn khi vào một trò: tên trò thay cho tên game.</summary>
        public static LoadingScreen CreateForGame(UiFactory factory, string gameName) =>
            Create(factory, Game, gameName, Loc.T("Đang xếp bàn chơi"));

        /// <summary>
        /// Che màn hình, chạy <paramref name="build"/> khi đã che kín (dựng màn bên dưới), chờ logo điền xong rồi mở ra.
        /// </summary>
        public static void Cover(UiFactory factory, string gameName, Action build)
        {
            var screen = CreateForGame(factory, gameName);
            screen.StartCoroutine(screen.CoverRoutine(build));
        }

        private IEnumerator CoverRoutine(Action build)
        {
            Progress = 0.3f;
            while (!IsCovered) yield return null;
            try
            {
                build();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            Progress = 1f;
            while (!IsComplete) yield return null;
            yield return Hide();
        }

        private static LoadingScreen Create(UiFactory factory, Timing timing, string title, string status)
        {
            var go = new GameObject("Splash", typeof(Canvas), typeof(CanvasGroup), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            var screen = go.AddComponent<LoadingScreen>();
            screen._timing = timing;
            screen._counted = true;
            _covering++;
            screen.Build(factory, title, status);
            return screen;
        }

        private void Build(UiFactory factory, string titleText, string status)
        {
            _group = GetComponent<CanvasGroup>();
            _canvasRect = (RectTransform)transform;

            // Lớp trong suốt phủ cả màn hình: chặn chạm ngay từ khung đầu, kể cả khi vòng tròn còn nhỏ.
            var blocker = UiFactory.Stretch(UiFactory.Rect("Blocker", transform)).gameObject.AddComponent<Image>();
            blocker.color = Color.clear;

            // Vòng tròn mở/đóng: viền mực, dải màu nhấn, rồi mặt nạ tròn chứa toàn bộ nội dung.
            _edgeInk = Disc("EdgeInk", transform, VectorArt.InkColor);
            _edge = Disc("Edge", transform, factory.Theme.Get(ColorRole.Accent));
            _iris = Disc("Iris", transform, Color.white);
            _irisImage = _iris.GetComponent<Image>();
            _irisMask = _iris.gameObject.AddComponent<Mask>();
            _irisMask.showMaskGraphic = false;
            _content = UiFactory.Rect("Content", _iris);
            _content.anchoredPosition = -LogoPosition;

            UiFactory.Stretch(factory.Background(_content).rectTransform);

            _floatLayer = UiFactory.Stretch(UiFactory.Rect("Floaters", _content));
            CreateFloaters();

            _hero = UiFactory.Rect("Hero", _content);
            _hero.sizeDelta = new Vector2(LogoSize, LogoSize);
            _hero.anchoredPosition = LogoPosition;
            _heroGroup = _hero.gameObject.AddComponent<CanvasGroup>();
            _logo = GameLogo.Build(_hero, LogoSize);
            _markShownAt = new float[_logo.Marks.Length];
            for (var i = 0; i < _logo.Marks.Length; i++)
            {
                _markShownAt[i] = -1f;
                _logo.Marks[i].rectTransform.localScale = Vector3.zero;
            }

            _sparkLayer = UiFactory.Rect("Sparks", _content);
            _sparkLayer.anchoredPosition = LogoPosition;

            // Tên game (hoặc tên trò) và khẩu hiệu
            _titles = UiFactory.Rect("Titles", _content);
            _titles.sizeDelta = new Vector2(1000, 260);
            _titles.anchoredPosition = new Vector2(0, -110);
            _titleGroup = _titles.gameObject.AddComponent<CanvasGroup>();
            var title = factory.Label("Title", _titles, titleText, 124, ColorRole.TextPrimary, bold: true);
            UiFactory.Stretch(title.rectTransform, 0, 0, 0, 90);
            var tagline = factory.Label("Tagline", _titles, Loc.T("mỗi ngày một câu đố"), 44, ColorRole.TextSecondary);
            UiFactory.Stretch(tagline.rectTransform, 0, 175, 0, 0);

            // Thanh tiến độ và dòng trạng thái ở cuối màn hình
            var footer = UiFactory.Rect("Footer", _content);
            footer.anchorMin = footer.anchorMax = new Vector2(0.5f, 0f);
            footer.sizeDelta = new Vector2(600, 130);
            footer.anchoredPosition = new Vector2(0, 300);
            _footerGroup = footer.gameObject.AddComponent<CanvasGroup>();
            var track = factory.Panel("Track", footer, ColorRole.SurfaceAlt);
            var trackRt = track.rectTransform;
            trackRt.anchorMin = new Vector2(0, 1);
            trackRt.anchorMax = new Vector2(1, 1);
            trackRt.pivot = new Vector2(0.5f, 1);
            trackRt.sizeDelta = new Vector2(0, 30);
            var fill = factory.Panel("Fill", track.transform, ColorRole.Accent);
            _barFill = fill.rectTransform;
            _barFill.anchorMin = Vector2.zero;
            _barFill.anchorMax = new Vector2(0.06f, 1f);
            _barFill.offsetMin = _barFill.offsetMax = Vector2.zero;
            _status = factory.Label("Status", footer, "", 34, ColorRole.TextSecondary);
            UiFactory.Stretch(_status.rectTransform, 0, 60, 0, 0);
            _statusText = status;

            Update();
        }

        private static RectTransform Disc(string name, Transform parent, Color color)
        {
            var rt = UiFactory.Rect(name, parent);
            rt.anchoredPosition = LogoPosition;
            rt.sizeDelta = Vector2.zero;
            var image = rt.gameObject.AddComponent<Image>();
            image.sprite = VectorArt.Disc(512);
            image.color = color;
            image.raycastTarget = false;
            return rt;
        }

        private void CreateFloaters()
        {
            var rng = new System.Random(7);
            var kinds = new[] { LogoMark.Star, LogoMark.Ring, LogoMark.Fill, LogoMark.Dot };
            for (var i = 0; i < 18; i++)
            {
                var image = UiFactory.Rect("Floater" + i, _floatLayer).gameObject.AddComponent<Image>();
                image.sprite = VectorArt.LogoMarkSprite(kinds[i % kinds.Length], 128);
                image.raycastTarget = false;
                var size = 44f + (float)rng.NextDouble() * 60f;
                image.rectTransform.sizeDelta = new Vector2(size, size);
                _floaters.Add(new Floater
                {
                    Image = image,
                    // Rải đều theo hàng dọc (mỗi con một dải), lệch ngẫu nhiên theo chiều ngang.
                    Normalized = new Vector2((float)rng.NextDouble(), (i + (float)rng.NextDouble()) / 18f),
                    Speed = 0.018f + (float)rng.NextDouble() * 0.03f,
                    Sway = 10f + (float)rng.NextDouble() * 22f,
                    Phase = (float)rng.NextDouble() * Mathf.PI * 2f,
                    Spin = ((float)rng.NextDouble() - 0.5f) * 50f,
                    Alpha = 0.12f + (float)rng.NextDouble() * 0.1f,
                });
            }
        }

        private void Update()
        {
            var dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 20f);
            _time += dt;

            AnimateIris();
            AnimateHero();

            var titleIn = Mathf.Clamp01((_time - 0.2f) / 0.5f);
            _titleGroup.alpha = titleIn * (1f - _close);
            _titles.anchoredPosition = new Vector2(0, -110 - 40f * (1f - Tween.EaseOutCubic(titleIn)) - 60f * _close * _close);
            _footerGroup.alpha = Mathf.Clamp01((_time - 0.4f) / 0.4f) * (1f - Mathf.Clamp01(_close * 2f));

            // Ô bắt đầu điền khi vòng tròn gần mở hết và logo đã vào.
            if (_time > Mathf.Max(0.35f, _timing.Appear * 0.8f)) _shown = Mathf.MoveTowards(_shown, _target, dt / _timing.Fill);
            _barFill.anchorMax = new Vector2(Mathf.Lerp(0.06f, 1f, _shown), 1f);
            AnimateMarks();

            var dots = (int)(_time * 2.5f) % 4;
            if (dots != _dots)
            {
                _dots = dots;
                // Chấm còn thiếu vẫn giữ chỗ (trong suốt) để dòng chữ không xô qua lại.
                _status.text = _statusText + new string('.', dots) + "<color=#00000000>" + new string('.', 3 - dots) + "</color>";
            }

            AnimateFloaters(dt);
            AnimateSparks(dt);
        }

        /// <summary>Bán kính vòng tròn: mở từ tâm logo ra phủ kín màn hình, lúc đóng thì thu ngược lại vào logo.</summary>
        private void AnimateIris()
        {
            var size = _canvasRect.rect.size;
            _content.sizeDelta = size;
            var far = new Vector2(size.x * 0.5f + Mathf.Abs(LogoPosition.x), size.y * 0.5f + Mathf.Abs(LogoPosition.y)).magnitude
                      + EdgeBand + EdgeInk + 4f;
            var open = Tween.EaseInOutCubic(Mathf.Clamp01(_time / _timing.Appear)) * (1f - Tween.EaseInCubic(_close));
            var radius = far * open;
            var full = open >= 1f;

            // Mở hết thì tắt mặt nạ cho nhẹ: nội dung có cỡ bằng màn hình nên vẫn phủ kín dù vòng tròn không cắt nữa.
            if (_irisMask.enabled == full)
            {
                _irisMask.enabled = !full;
                _irisImage.enabled = !full;
            }
            _iris.sizeDelta = Vector2.one * radius * 2f;

            // Dải màu và viền mực dày dần lúc vòng tròn còn nhỏ, để không lòi ra thành chấm to khi mới bắt đầu.
            var band = Mathf.Min(EdgeBand, radius * 0.25f);
            var ink = Mathf.Min(EdgeInk, radius * 0.08f);
            _edge.gameObject.SetActive(!full && radius > 0f);
            _edgeInk.gameObject.SetActive(!full && radius > 0f);
            _edge.sizeDelta = Vector2.one * (radius + band) * 2f;
            _edgeInk.sizeDelta = Vector2.one * (radius + band + ink) * 2f;
        }

        private void AnimateHero()
        {
            var intro = Mathf.Clamp01(_time / 0.55f);
            _heroGroup.alpha = Mathf.Clamp01(_time / 0.2f);
            var scale = Mathf.LerpUnclamped(0.55f, 1f, Tween.EaseOutBack(intro));
            if (_solvedAt >= 0f) scale *= 1f + 0.1f * Mathf.Sin(Mathf.Clamp01((_time - _solvedAt) / 0.35f) * Mathf.PI);
            // Lúc đóng: logo phồng nhẹ rồi thu nhỏ cùng vòng tròn.
            scale *= 1f + 0.12f * Mathf.Sin(Mathf.Clamp01(_close * 2f) * Mathf.PI) - 0.6f * Tween.EaseInCubic(_close);
            _hero.localScale = new Vector3(scale, scale, 1f);
            _hero.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(-12f, 0f, Tween.EaseOutCubic(intro)) + Mathf.Sin(_time * 1.7f) * 1.5f * intro
                                                       + 10f * Tween.EaseInCubic(_close));
            _hero.anchoredPosition = LogoPosition + new Vector2(0, Mathf.Sin(_time * 2.2f) * 10f * intro);
        }

        private void AnimateMarks()
        {
            var count = _logo.Marks.Length;
            for (var i = 0; i < count; i++)
            {
                if (_markShownAt[i] < 0f && _shown >= (i + 1f) / (count + 1f))
                {
                    _markShownAt[i] = _time;
                    Puff(_logo.Marks[i]);
                }
                if (_markShownAt[i] < 0f) continue;
                var k = Mathf.Clamp01((_time - _markShownAt[i]) / MarkPopTime);
                var rt = _logo.Marks[i].rectTransform;
                var s = Tween.EaseOutBack(k);
                rt.localScale = new Vector3(s, s, 1f);
                rt.localEulerAngles = new Vector3(0, 0, (1f - Tween.EaseOutCubic(k)) * -70f);
            }

            var last = _markShownAt[count - 1];
            if (_solvedAt < 0f && _shown >= 1f && last >= 0f && _time >= last + MarkPopTime * 0.7f)
            {
                _solvedAt = _time;
                Celebrate();
            }
        }

        /// <summary>Vài hạt nhỏ cùng loại bật ra quanh ô vừa điền.</summary>
        private void Puff(Image mark)
        {
            var rt = mark.rectTransform;
            var at = (Vector2)_sparkLayer.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
            for (var i = 0; i < 4; i++)
            {
                var angle = (i / 4f + Random.Range(-0.08f, 0.08f)) * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                SpawnSpark(mark.sprite, at + dir * 30f, dir * Random.Range(160f, 240f), Random.Range(16f, 24f), 0.4f);
            }
        }

        /// <summary>Điền xong: sao và ký hiệu bắn tung ra từ logo.</summary>
        private void Celebrate()
        {
            var kinds = new[] { LogoMark.Star, LogoMark.Star, LogoMark.Dot, LogoMark.Fill, LogoMark.Ring };
            var n = _timing.Sparks;
            for (var i = 0; i < n; i++)
            {
                var angle = (i / (float)n + Random.Range(-0.02f, 0.02f)) * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                SpawnSpark(VectorArt.LogoMarkSprite(kinds[i % kinds.Length], 128), dir * LogoSize * 0.3f,
                    dir * Random.Range(650f, 1000f), Random.Range(34f, 58f), Random.Range(0.6f, 0.85f));
            }
        }

        private void SpawnSpark(Sprite sprite, Vector2 position, Vector2 velocity, float size, float life)
        {
            var image = UiFactory.Rect("Spark", _sparkLayer).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.rectTransform.sizeDelta = new Vector2(size, size);
            image.rectTransform.anchoredPosition = position;
            _sparks.Add(new Spark { Image = image, Position = position, Velocity = velocity, Life = life, Spin = Random.Range(-360f, 360f) });
        }

        private void AnimateSparks(float dt)
        {
            for (var i = _sparks.Count - 1; i >= 0; i--)
            {
                var s = _sparks[i];
                s.Age += dt;
                if (s.Age >= s.Life)
                {
                    Destroy(s.Image.gameObject);
                    _sparks.RemoveAt(i);
                    continue;
                }
                s.Velocity *= Mathf.Exp(-3.2f * dt);
                s.Velocity.y -= 700f * dt;
                s.Position += s.Velocity * dt;
                var k = s.Age / s.Life;
                var rt = s.Image.rectTransform;
                rt.anchoredPosition = s.Position;
                rt.localEulerAngles = new Vector3(0, 0, s.Spin * s.Age);
                var scale = 1f - k * k;
                rt.localScale = new Vector3(scale, scale, 1f);
                s.Image.color = new Color(1f, 1f, 1f, 1f - k * k);
                _sparks[i] = s;
            }
        }

        private void AnimateFloaters(float dt)
        {
            var size = _floatLayer.rect.size;
            var fade = Mathf.Clamp01(_time / 0.8f);
            for (var i = 0; i < _floaters.Count; i++)
            {
                var f = _floaters[i];
                f.Normalized.y += f.Speed * dt;
                if (f.Normalized.y > 1.06f)
                {
                    f.Normalized.y = -0.06f;
                    f.Normalized.x = Random.value;
                }
                var rt = f.Image.rectTransform;
                rt.anchoredPosition = new Vector2((f.Normalized.x - 0.5f) * size.x + Mathf.Sin(_time * 0.9f + f.Phase) * f.Sway,
                    (f.Normalized.y - 0.5f) * size.y);
                rt.localEulerAngles = new Vector3(0, 0, f.Phase * 57f + f.Spin * _time);
                f.Image.color = new Color(1f, 1f, 1f, f.Alpha * fade);
                _floaters[i] = f;
            }
        }

        /// <summary>Vòng tròn thu lại vào logo rồi tự hủy. Thả chạm ngay từ đầu để màn bên dưới dùng được luôn.</summary>
        public IEnumerator Hide()
        {
            Release();
            _group.blocksRaycasts = false;
            _group.interactable = false;
            yield return Tween.Run(_timing.Close, x => _close = x);
            Destroy(gameObject);
        }

        private void Release()
        {
            if (!_counted) return;
            _counted = false;
            _covering--;
        }

        private void OnDestroy() => Release();
    }
}
