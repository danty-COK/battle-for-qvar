using UnityEditor;
using UnityEngine;

namespace Qvar.EditorTools
{
    /// <summary>
    /// Automaticky nastaví import pixel artu ve složce Assets/Resources/Art:
    /// Sprite, 64 px na jednotku, Point filtr, bez komprese a mipmap.
    /// Sprity jednotek si hra krájí sama podle JSON metadat.
    /// </summary>
    public class QvarArtImporter : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (!assetPath.Replace('\\', '/').Contains("/Resources/Art/")) return;
            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 64;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
        }
    }
}
