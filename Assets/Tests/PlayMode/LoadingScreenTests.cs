using System.Collections;
using System.IO;
using DailyLogic.App;
using DailyLogic.Core.Storage;
using DailyLogic.Core.Ui;
using DailyLogic.Meta.Ui;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace DailyLogic.PlayTests
{
    /// <summary>
    /// Màn tải: hiện ngay khi mở app, điền xong logo rồi tự biến mất và nhường cho màn chào.
    /// Chụp vài khung hình của hiệu ứng vào Logs/Loading để soát bằng mắt.
    /// </summary>
    public class LoadingScreenTests
    {
        private string _saveFolder;
        private string _shots;
        private RenderTexture _target;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _saveFolder = Path.Combine(Application.temporaryCachePath, "loading_save");
            if (Directory.Exists(_saveFolder)) Directory.Delete(_saveFolder, true);
            JsonFileStorage.OverrideFolder = _saveFolder;
            _shots = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "Loading"));
            if (Directory.Exists(_shots)) Directory.Delete(_shots, true);
            Directory.CreateDirectory(_shots);
        }

        [TearDown]
        public void TearDown()
        {
            JsonFileStorage.OverrideFolder = null;
            if (_target != null) _target.Release();
            if (_camera != null) Object.Destroy(_camera.gameObject);
        }

        [UnityTest]
        public IEnumerator Loading_screen_fills_the_logo_then_hands_over()
        {
            SceneManager.LoadScene(MainSceneBootstrap.InitSceneName);
            yield return null;
            yield return null;
            var screen = Object.FindFirstObjectByType<LoadingScreen>();
            Assert.IsNotNull(screen, "mở app phải thấy màn tải");
            SetUpCapture(screen.GetComponent<Canvas>());

            var start = Time.realtimeSinceStartup;
            foreach (var at in new[] { 0.1f, 0.25f, 0.45f, 0.9f, 1.4f, 1.9f })
            {
                while (Time.realtimeSinceStartup - start < at && screen != null) yield return null;
                if (screen == null) break;
                Capture($"loading_{at:0.00}s");
            }

            // Lúc đóng: chụp vài khung khi vòng tròn thu lại vào logo.
            while (screen != null && !screen.IsComplete) yield return null;
            for (var i = 0; i < 4 && screen != null; i++)
            {
                var t = Time.realtimeSinceStartup + 0.12f;
                while (Time.realtimeSinceStartup < t) yield return null;
                if (screen != null) Capture($"loading_close_{i}");
            }

            var end = Time.realtimeSinceStartup + 10f;
            while (screen != null && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(screen == null, "màn tải phải tự biến mất");
            Assert.IsNotNull(Object.FindFirstObjectByType<OnboardingWindow>(), "sau màn tải là màn chào");
        }

        private void SetUpCapture(Canvas canvas)
        {
            _target = new RenderTexture(1080, 1920, 24);
            _camera = new GameObject("LoadingCaptureCamera").AddComponent<Camera>();
            _camera.targetTexture = _target;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.orthographic = true;
            _camera.enabled = false;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = _camera;
            canvas.planeDistance = 10;
        }

        private void Capture(string name)
        {
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = _target;
            var texture = new Texture2D(_target.width, _target.height, TextureFormat.RGB24, false);
            texture.ReadPixels(new Rect(0, 0, _target.width, _target.height), 0, 0);
            texture.Apply();
            RenderTexture.active = previous;
            File.WriteAllBytes(Path.Combine(_shots, name + ".png"), texture.EncodeToPNG());
            Object.Destroy(texture);
        }
    }
}
