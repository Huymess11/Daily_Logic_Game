using DailyLogic.App;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Dựng 2 scene Init và Main rồi đưa vào Build Settings.
    /// Menu: DailyLogic → Build Scenes. Chạy dòng lệnh: -executeMethod DailyLogic.EditorTools.SceneBuilder.BuildScenes
    /// </summary>
    public static class SceneBuilder
    {
        private const string Folder = "Assets/Scenes";
        private const string InitPath = Folder + "/" + MainSceneBootstrap.InitSceneName + ".unity";
        private const string MainPath = Folder + "/" + InitFlow.MainSceneName + ".unity";

        [MenuItem("DailyLogic/Build Scenes")]
        public static void BuildScenes()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "Scenes");

            // Scene Init: camera + InitScope (dịch vụ nền, sống suốt app)
            var init = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var cameraGo = new GameObject("MainCamera", typeof(Camera));
            cameraGo.tag = "MainCamera";
            var camera = cameraGo.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.06f, 0.08f, 0.11f);
            camera.orthographic = true;
            new GameObject("InitScope").AddComponent<InitScope>();
            EditorSceneManager.SaveScene(init, InitPath);

            // Scene Main: MetaScope (không tự build) + bootstrap khi bấm Play thẳng từ scene này
            var main = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var meta = new GameObject("MetaScope").AddComponent<MetaScope>();
            meta.autoRun = false;
            new GameObject("MainSceneBootstrap").AddComponent<MainSceneBootstrap>();
            EditorSceneManager.SaveScene(main, MainPath);

            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(InitPath, true),
                new EditorBuildSettingsScene(MainPath, true),
            };

            EditorSceneManager.OpenScene(InitPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[SceneBuilder] Đã tạo Init và Main, đã cập nhật Build Settings.");
        }
    }
}
