using UnityEditor;

namespace DailyLogic.EditorTools
{
    /// <summary>
    /// Ảnh vẽ tay trong Resources/Art: giữ nguyên kích thước gốc (không kéo về lũy thừa 2 làm méo hình),
    /// nền trong suốt sạch viền, lặp lại được (cầu gỗ, mặt nước, nền theme dùng kiểu Tiled).
    /// </summary>
    public sealed class ArtImportSettings : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = true;
            importer.wrapMode = UnityEngine.TextureWrapMode.Repeat;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 1024;
        }
    }
}
