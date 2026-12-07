using UnityEngine;
using UnityEngine.SceneManagement;

namespace DailyLogic.App
{
    /// <summary>
    /// Nếu bấm Play khi đang mở scene Main, chuyển sang Init để luồng khởi động chạy đúng.
    /// </summary>
    public sealed class MainSceneBootstrap : MonoBehaviour
    {
        public const string InitSceneName = "Init";

        private void Awake()
        {
            if (FindFirstObjectByType<InitScope>() == null)
                SceneManager.LoadScene(InitSceneName);
        }
    }
}
