using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Bàn tay hướng dẫn: chỉ vào ô cần chạm (nhấn nhịp nhàng) hoặc kéo từ ô đầu tới ô cuối (trò kéo thả).
    /// Hình bàn tay vẽ bằng code: nét phẳng, nền trắng, viền đen đều, mũi ngón trỏ là điểm chạm.
    /// </summary>
    public sealed class TutorialHand : MonoBehaviour
    {
        private RectTransform _rect;
        private Image _image;
        private readonly List<RectTransform> _path = new();
        private bool _drag;
        private Vector2 _offset;
        private float _flip = 1f;
        private float _time;

        public static TutorialHand Create(Transform parent)
        {
            var rt = UiFactory.Rect("TutorialHand", parent);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(170, 170);
            var sprite = HandSprite;
            rt.pivot = new Vector2(sprite.pivot.x / sprite.rect.width, sprite.pivot.y / sprite.rect.height);
            var hand = rt.gameObject.AddComponent<TutorialHand>();
            hand._rect = rt;
            hand._image = rt.gameObject.AddComponent<Image>();
            hand._image.sprite = sprite;
            hand._image.raycastTarget = false;
            hand.Hide();
            return hand;
        }

        /// <summary>Chỉ vào các ô: một ô thì nhấn, nhiều ô kéo thả thì trượt qua lần lượt.</summary>
        public void Point(IReadOnlyList<RectTransform> targets, bool drag) => Point(targets, drag, Vector2.zero);

        /// <summary><paramref name="offset"/>: lệch điểm chạm theo tỉ lệ cỡ ô (0,0 = tâm; 0.5,-0.5 = góc dưới phải).</summary>
        public void Point(IReadOnlyList<RectTransform> targets, bool drag, Vector2 offset, bool fromAbove = false)
        {
            _offset = offset;
            _flip = fromAbove ? -1f : 1f;
            var same = _path.Count == targets.Count && _drag == drag;
            for (var i = 0; same && i < targets.Count; i++) same = _path[i] == targets[i];
            if (same && gameObject.activeSelf) return;
            _path.Clear();
            _path.AddRange(targets);
            _drag = drag && targets.Count > 1;
            _time = 0;
            gameObject.SetActive(_path.Count > 0);
            transform.SetAsLastSibling();
        }

        public void Hide()
        {
            _path.Clear();
            gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_path.Count == 0 || _path[0] == null) return;
            _time += Time.unscaledDeltaTime;
            if (_drag)
            {
                // Kéo: đặt tay ở ô đầu, ấn xuống, trượt qua các ô, nhấc lên, lặp lại.
                const float press = 0.3f, move = 1.1f, rest = 0.5f;
                var t = Mathf.Repeat(_time, press + move + rest);
                var along = Mathf.Clamp01((t - press) / move);
                _rect.position = PointOnPath(Mathf.SmoothStep(0, 1, along));
                var down = t < press ? t / press : t < press + move ? 1f : 1f - (t - press - move) / rest;
                _rect.localScale = new Vector3(1f, _flip, 1f) * Mathf.Lerp(1.08f, 0.94f, down);
                _image.color = new Color(1, 1, 1, t > press + move + rest * 0.6f ? 0.4f : 1f);
            }
            else
            {
                // Chạm: nhấn xuống rồi nhấc lên đều đặn trên ô.
                var t = Mathf.Repeat(_time, 1f);
                var tap = Mathf.Sin(Mathf.Clamp01(t / 0.35f) * Mathf.PI);
                _rect.position = Center(_path[0]) + new Vector3(0, (1f - tap) * 18f * _flip * Mathf.Abs(_rect.lossyScale.y), 0);
                var s = Mathf.Lerp(1.05f, 0.9f, tap);
                _rect.localScale = new Vector3(s, s * _flip, 1f); // lật dọc: tay chỉ từ trên xuống
                _image.color = Color.white;
            }
        }

        private Vector3 PointOnPath(float u)
        {
            if (_path.Count == 1) return Center(_path[0]);
            var f = u * (_path.Count - 1);
            var i = Mathf.Min(_path.Count - 2, Mathf.FloorToInt(f));
            return Vector3.Lerp(Center(_path[i]), Center(_path[i + 1]), f - i);
        }

        private Vector3 Center(RectTransform rt)
        {
            var corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            var size = corners[2] - corners[0];
            return (corners[0] + corners[2]) * 0.5f + new Vector3(size.x * _offset.x, size.y * _offset.y, 0);
        }

        /// <summary>
        /// Tìm ô trên bàn theo chỉ số: component của ô có trường số nguyên "Index" (hoặc "_index").
        /// Nhiều component trùng chỉ số (Isles: đảo và nhịp cầu) thì ưu tiên loại có "Link" trong tên.
        /// </summary>
        public static Dictionary<int, RectTransform> IndexCells(Transform board)
        {
            var map = new Dictionary<int, RectTransform>();
            var preferred = new HashSet<int>();
            foreach (var component in board.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (component == null) continue;
                var type = component.GetType();
                var field = type.GetField("Index", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                            ?? type.GetField("_index", BindingFlags.Instance | BindingFlags.NonPublic);
                if (field == null || field.FieldType != typeof(int)) continue;
                var index = (int)field.GetValue(component);
                var isLink = type.Name.Contains("Link");
                if (map.ContainsKey(index) && (preferred.Contains(index) || !isLink)) continue;
                map[index] = (RectTransform)component.transform;
                if (isLink) preferred.Add(index);
            }
            return map;
        }

        private static Sprite _sprite;

        /// <summary>Bàn tay trỏ vẽ bằng hàm khoảng cách: ngón trỏ, lòng bàn tay, ngón cái và các đốt ngón gập.</summary>
        public static Sprite HandSprite => _sprite ??= BuildHand(192);

        private static Sprite BuildHand(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var pixels = new Color32[size * size];
            const float outline = 0.034f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                var d = Hand(p);
                var shadow = Hand(p + new Vector2(-0.02f, 0.025f));
                Color c = Color.clear;
                if (shadow < 0) c = new Color(0, 0, 0, 0.18f);
                var px = 1f / size;
                var fill = Mathf.Clamp01(0.5f - (d + outline) / px);
                var ink = Mathf.Clamp01(0.5f - d / px);
                if (ink > 0)
                {
                    var body = Color.Lerp(new Color(0.12f, 0.13f, 0.16f), Color.white, fill);
                    c = Color.Lerp(c, body, ink);
                    c.a = Mathf.Max(c.a, ink);
                }
                pixels[y * size + x] = c;
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            // Điểm neo ở đầu ngón trỏ để đặt tay đúng vào tâm ô.
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.4f, 0.93f), 100f);
        }

        /// <summary>Khoảng cách có dấu tới hình bàn tay (âm = bên trong), toạ độ 0..1.</summary>
        private static float Hand(Vector2 p)
        {
            var finger = Capsule(p, new Vector2(0.4f, 0.86f), new Vector2(0.4f, 0.5f), 0.075f);
            var palm = RoundBox(p - new Vector2(0.52f, 0.34f), new Vector2(0.17f, 0.17f), 0.1f);
            var knuckle1 = Capsule(p, new Vector2(0.55f, 0.55f), new Vector2(0.55f, 0.42f), 0.068f);
            var knuckle2 = Capsule(p, new Vector2(0.68f, 0.5f), new Vector2(0.68f, 0.38f), 0.064f);
            var thumb = Capsule(p, new Vector2(0.32f, 0.36f), new Vector2(0.24f, 0.5f), 0.065f);
            var wrist = RoundBox(p - new Vector2(0.54f, 0.15f), new Vector2(0.13f, 0.08f), 0.04f);
            return Mathf.Min(Mathf.Min(Mathf.Min(finger, palm), Mathf.Min(knuckle1, knuckle2)), Mathf.Min(thumb, wrist));
        }

        private static float Capsule(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a;
            var ba = b - a;
            var h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        private static float RoundBox(Vector2 p, Vector2 half, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x), Mathf.Abs(p.y)) - half + new Vector2(r, r);
            return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r;
        }
    }
}
