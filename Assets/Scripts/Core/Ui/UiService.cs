using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace DailyLogic.Core.Ui
{
    /// <summary>
    /// Quản lý cửa sổ theo stack: Open đẩy lên, Back lấy ra.
    /// Cửa sổ toàn màn hình che cửa sổ dưới (ẩn đi); popup thì nằm đè lên.
    /// </summary>
    public sealed class UiService
    {
        private readonly UiFactory _factory;
        private readonly Dictionary<Type, UiWindow> _windows = new();
        private readonly List<UiWindow> _stack = new();
        private RectTransform _windowsLayer;
        private GameObject _lockLayer;
        private int _locks;

        public UiService(UiFactory factory) => _factory = factory;

        public UiWindow Current => _stack.Count > 0 ? _stack[^1] : null;

        /// <summary>Tạo canvas gốc với 2 layer: cửa sổ và lớp khóa input.</summary>
        public void CreateRoot()
        {
            var canvasGo = new GameObject("UiRoot", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0.5f;

            _windowsLayer = UiFactory.Stretch(UiFactory.Rect("WindowsLayer", canvasGo.transform));

            var lockImage = UiFactory.Stretch(UiFactory.Rect("LockLayer", canvasGo.transform)).gameObject.AddComponent<Image>();
            lockImage.color = Color.clear;
            _lockLayer = lockImage.gameObject;
            _lockLayer.SetActive(false);
        }

        public T Register<T>(T window) where T : UiWindow
        {
            window.transform.SetParent(_windowsLayer, false);
            window.Initialize(_factory, this);
            _windows[typeof(T)] = window;
            return window;
        }

        public T Get<T>() where T : UiWindow => (T)_windows[typeof(T)];

        /// <summary>Cửa sổ loại T đang nằm trong stack (đang hiện hoặc bị cửa sổ khác che).</summary>
        public bool IsOpen<T>() where T : UiWindow => _windows.TryGetValue(typeof(T), out var w) && _stack.Contains(w);

        /// <summary>
        /// Che màn hình bằng màn tải ngắn (vòng tròn mở ra, logo điền ô), chạy <paramref name="build"/> khi đã che kín,
        /// rồi vòng tròn thu lại để lộ màn mới. Ngoài Play mode thì chạy luôn.
        /// </summary>
        public void OpenBehindLoading(string title, Action build)
        {
            if (!Application.isPlaying)
            {
                build();
                return;
            }
            LoadingScreen.Cover(_factory, title, build);
        }

        public T Open<T>() where T : UiWindow
        {
            var window = Get<T>();
            Push(window);
            return window;
        }

        public T Open<T, TParams>(TParams parameters) where T : UiWindow<TParams>
        {
            var window = Get<T>();
            window.SetParams(parameters);
            Push(window);
            return window;
        }

        /// <summary>Đóng cửa sổ trên cùng và hiện lại cửa sổ bên dưới.</summary>
        public void Back()
        {
            if (_stack.Count <= 1) return;
            var top = _stack[^1];
            _stack.RemoveAt(_stack.Count - 1);
            top.Hide();
            if (!top.IsPopup) Current.Show();
        }

        /// <summary>Đóng dần các cửa sổ phía trên cho tới khi cửa sổ T ở trên cùng.</summary>
        public void BackTo<T>() where T : UiWindow
        {
            var target = Get<T>();
            if (!_stack.Contains(target)) return;
            while (Current != target) Back();
        }

        /// <summary>Quay về cửa sổ gốc (màn hình chính), đóng hết phần còn lại.</summary>
        public void BackToRoot()
        {
            while (_stack.Count > 1) Back();
        }

        /// <summary>Khóa input trong lúc chạy animation hoặc chờ xử lý. Gọi Unlock tương ứng.</summary>
        public void Lock() => _lockLayer.SetActive(++_locks > 0);
        public void Unlock() => _lockLayer.SetActive(--_locks > 0);

        private void Push(UiWindow window)
        {
            if (Current == window)
            {
                // Mở lại chính cửa sổ đang ở trên cùng (ví dụ GameWindow với ván mới): chỉ làm mới nội dung.
                window.Show();
                return;
            }
            if (Current != null && !window.IsPopup) Current.Hide();
            _stack.Add(window);
            window.Show();
        }
    }
}
