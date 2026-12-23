using System.IO;
using UnityEditor;
using UnityEngine;

namespace LastHaven.EditorTools
{
    /// <summary>
    /// SADECE EDİTÖRDE çalışır. _Project/Sprites ve _Project/Tilemaps klasörlerine eklenen
    /// her PNG'yi pixel art için doğru ayarlarla içeri alır:
    /// Sprite, 32 PPU, Point filtre, sıkıştırma yok.
    /// Pivot: "tile_", "fx_", "ui_", "icon_" ile başlayan dosyalarda ortada; diğerlerinde (karakter, obje) alt ortada (ayak).
    /// Phase 3 değişikliği: fx_, ui_, icon_ önekleri eklendi (mermi gibi efektler ortadan dönmeli).
    ///
    /// Ayar sadece bir kez uygulanır; sonra elle değiştirirsen senin ayarın korunur.
    /// Bir dosya yanlış ayarla geldiyse: Project'te sağ tık > Reimport.
    /// </summary>
    public class LastHavenSpriteImporter : AssetPostprocessor
    {
        private const string ProjectRoot = "Assets/_Project/";
        private const string Marker = "lh-auto-import";
        private const int PixelsPerUnit = 32;
        private static readonly string[] CenterPivotPrefixes = { "tile_", "fx_", "ui_", "icon_" };

        private void OnPreprocessTexture()
        {
            string path = assetPath.Replace('\\', '/');
            bool inSprites = path.StartsWith(ProjectRoot + "Sprites/");
            bool inTilemaps = path.StartsWith(ProjectRoot + "Tilemaps/");
            if (!inSprites && !inTilemaps) return;

            TextureImporter importer = (TextureImporter)assetImporter;
            if (importer.userData != null && importer.userData.Contains(Marker)) return;

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = PixelsPerUnit;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;

            string fileName = Path.GetFileName(path);
            bool centerPivot = inTilemaps;
            foreach (string prefix in CenterPivotPrefixes)
            {
                if (fileName.StartsWith(prefix)) centerPivot = true;
            }

            TextureImporterSettings settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)(centerPivot ? SpriteAlignment.Center : SpriteAlignment.BottomCenter);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            importer.SetTextureSettings(settings);

            importer.userData = string.IsNullOrEmpty(importer.userData) ? Marker : importer.userData + ";" + Marker;
        }
    }
}
