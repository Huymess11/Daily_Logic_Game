using System;
using System.Linq;
using System.Reflection;
using DailyLogic.App;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Mở scene Init, hiện cửa sổ Game ở khung dọc 1080×1920 (giống điện thoại) rồi bấm Play.
    /// Dòng lệnh: Unity.exe -projectPath . -executeMethod DailyLogic.EditorTools.DevLauncher.OpenAndPlay
    /// Menu: DailyLogic → Open Init And Play.
    /// </summary>
    public static class DevLauncher
    {
        [MenuItem("DailyLogic/Open Init And Play")]
        public static void OpenAndPlay()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/" + MainSceneBootstrap.InitSceneName + ".unity");
            // Chờ Editor dựng xong bố cục cửa sổ (nếu mở Game view quá sớm, bố cục mặc định sẽ ghi đè).
            var frames = 0;
            void WaitForLayout()
            {
                if (++frames < 30) return;
                EditorApplication.update -= WaitForLayout;
                ShowPortraitGameView();
                EditorApplication.isPlaying = true;
                Debug.Log("[DevLauncher] Đã mở cửa sổ Game dọc 1080x1920 và vào Play mode.");
            }
            EditorApplication.update += WaitForLayout;
        }

        /// <summary>Mở game và tự chơi thử qua mọi trò ngay trên cửa sổ Game (xem AutoPlayDemo).</summary>
        [MenuItem("DailyLogic/Auto Play Demo")]
        public static void OpenAndAutoPlay()
        {
            SessionState.SetBool(AutoPlayDemo.SessionKey, true);
            OpenAndPlay();
        }

        private static void ShowPortraitGameView()
        {
            var gameViewType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView");
            // Bố cục "2 by 3" có sẵn trong Unity: khung Scene và khung Game nằm cạnh nhau.
            var layout = EditorApplication.applicationContentsPath + "/Resources/Layouts/2 by 3.wlt";
            if (System.IO.File.Exists(layout)) EditorUtility.LoadWindowLayout(layout);
            var gameView = EditorWindow.GetWindow(gameViewType);
            gameView.Focus();

            // Unity không có API công khai để chọn kích thước Game view, nên dùng reflection;
            // nếu phiên bản Unity đổi tên nội bộ thì chỉ bỏ qua bước này, game vẫn chạy bình thường.
            try
            {
                var sizesType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizes");
                var singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                var instance = singleton.GetProperty("instance").GetValue(null);
                var currentGroup = sizesType.GetProperty("currentGroup").GetValue(instance);
                var groupType = currentGroup.GetType();

                var getTotal = groupType.GetMethod("GetTotalCount");
                var getSize = groupType.GetMethod("GetGameViewSize");
                var total = (int)getTotal.Invoke(currentGroup, null);
                var index = -1;
                for (var i = 0; i < total && index < 0; i++)
                {
                    var size = getSize.Invoke(currentGroup, new object[] { i });
                    var width = (int)size.GetType().GetProperty("width").GetValue(size);
                    var height = (int)size.GetType().GetProperty("height").GetValue(size);
                    if (width == 1080 && height == 1920) index = i;
                }

                if (index < 0)
                {
                    var sizeType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSize");
                    var kindType = typeof(EditorWindow).Assembly.GetType("UnityEditor.GameViewSizeType");
                    var fixedResolution = Enum.Parse(kindType, "FixedResolution");
                    var ctor = sizeType.GetConstructors().First(c => c.GetParameters().Length == 4);
                    var newSize = ctor.Invoke(new[] { fixedResolution, 1080, 1920, "Daily Logic (dọc)" });
                    groupType.GetMethod("AddCustomSize").Invoke(currentGroup, new[] { newSize });
                    index = (int)getTotal.Invoke(currentGroup, null) - 1;
                }

                var select = gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                select?.Invoke(gameView, new object[] { index, null });
            }
            catch (Exception e)
            {
                Debug.LogWarning("[DevLauncher] Không đặt được khung 1080x1920: " + e.Message);
            }
        }
    }
}
