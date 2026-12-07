using DailyLogic.Core;
using System.Collections;
using DailyLogic.Core.Ui;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using VContainer.Unity;

namespace DailyLogic.App
{
    /// <summary>
    /// Trình tự khởi động: dựng UI gốc + màn tải → nạp scene Main (additive) →
    /// chờ màn tải điền xong logo → build MetaScope làm scope con của InitScope → ẩn màn tải.
    /// </summary>
    public sealed class InitFlow : IStartable
    {
        public const string MainSceneName = "Main";

        private readonly InitScope _scope;
        private readonly UiService _ui;
        private readonly UiFactory _factory;
        private readonly SettingsService _settings;
        private LoadingScreen _loading;

        public InitFlow(InitScope scope, UiService ui, UiFactory factory, SettingsService settings)
        {
            _settings = settings;
            _scope = scope;
            _ui = ui;
            _factory = factory;
        }

        public void Start()
        {
            Application.targetFrameRate = 60;
            // Đặt ngôn ngữ trước khi dựng bất kỳ chữ nào.
            Loc.SetLanguage(_settings.Language.Value);
            EnsureEventSystem();
            _ui.CreateRoot();
            _loading = LoadingScreen.Create(_factory);
            _scope.StartCoroutine(Boot());
        }

        private IEnumerator Boot()
        {
            var loading = SceneManager.LoadSceneAsync(MainSceneName, LoadSceneMode.Additive);
            while (!loading.isDone)
            {
                // progress của Unity dừng ở 0.9 tới khi kích hoạt scene; phần cuối dành cho bước build.
                _loading.Progress = loading.progress / 0.9f * 0.85f;
                yield return null;
            }
            _loading.Progress = 1f;
            // Chờ màn tải điền xong logo trước khi build: build xong là cửa sổ đầu tiên đã sẵn sàng dưới màn tải.
            while (!_loading.IsComplete) yield return null;

            var meta = Object.FindFirstObjectByType<MetaScope>();
            // MetaScope tắt autoRun; ta tự build sau khi chỉ định InitScope làm scope cha.
            using (LifetimeScope.EnqueueParent(_scope))
            {
                meta.Build();
            }

            yield return _loading.Hide();
        }

        private static void EnsureEventSystem()
        {
            if (Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            Object.DontDestroyOnLoad(go);
        }
    }
}
