using System.IO;
using DailyLogic.Core.Ui;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Icon ứng dụng vẽ từ chính logo trong game (<see cref="GameLogo"/>): xuất PNG 1024×1024 vào Assets/Art
    /// rồi đặt làm icon mặc định của mọi nền tảng. Tự chạy một lần khi chưa có file; vẽ lại bằng menu
    /// <b>DailyLogic → Build App Icon</b> sau khi sửa logo.
    /// </summary>
    [InitializeOnLoad]
    public static class AppIconBuilder
    {
        private const string IconPath = "Assets/Art/AppIcon.png";

        static AppIconBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (!File.Exists(IconPath)) Build();
            };
        }

        [MenuItem("DailyLogic/Build App Icon")]
        public static void Build()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(IconPath)!);
            var texture = VectorArt.AppIcon(1024);
            File.WriteAllBytes(IconPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceUpdate);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            Debug.Log($"App icon written to {IconPath}");
        }
    }
}
