using System;
using UnityEditor;
using UnityEngine;

namespace CartoonSurvivor.Editor
{
    /// <summary>
    /// Auto-imports all art assets under Assets/_Game/Resources/Art/ as Sprite (Single, PPU=128)
    /// with WeChat Mini Game / WebGL friendly texture size caps.
    /// </summary>
    public class CartoonArtImporter : AssetPostprocessor
    {
        private const string ArtFolderPrefix = "Assets/_Game/Resources/Art/";
        private const string AudioFolderPrefix = "Assets/_Game/Resources/Audio/";

        private void OnPreprocessAudio()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string normalizedPath = assetPath.Replace('\\', '/');
            if (!normalizedPath.StartsWith(AudioFolderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            AudioImporter importer = assetImporter as AudioImporter;
            if (importer == null)
            {
                return;
            }

            bool isBgm = normalizedPath.IndexOf("/bgm_", StringComparison.OrdinalIgnoreCase) >= 0;
            importer.forceToMono = !isBgm;
            importer.loadInBackground = false;

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = 0.35f;
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = true;
            importer.defaultSampleSettings = settings;
            importer.SetOverrideSampleSettings("WebGL", settings);
        }

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath))
            {
                return;
            }

            string normalizedPath = assetPath.Replace('\\', '/');
            if (!normalizedPath.StartsWith(ArtFolderPrefix, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null)
            {
                return;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 128f;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.alphaIsTransparency = true;
            importer.textureCompression = TextureImporterCompression.Compressed;
            bool isFullBackdrop =
                normalizedPath.IndexOf("bg_stage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                normalizedPath.IndexOf("lobby_bg", StringComparison.OrdinalIgnoreCase) >= 0;
            importer.maxTextureSize = isFullBackdrop ? 1024 : 512;
        }
    }
}
