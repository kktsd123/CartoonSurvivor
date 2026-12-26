using System;
using UnityEditor;
using UnityEngine;

namespace CartoonSurvivor.Editor
{
    public class CartoonArtImporter : AssetPostprocessor
    {
        private const string ArtPrefix = "Assets/_Game/Resources/Art/";
        private const string AudioPrefix = "Assets/_Game/Resources/Audio/";

        private void OnPreprocessAudio()
        {
            string p = assetPath?.Replace('\\', '/');
            if (string.IsNullOrEmpty(p) || !p.StartsWith(AudioPrefix, StringComparison.OrdinalIgnoreCase)) return;
            if (!(assetImporter is AudioImporter imp)) return;

            imp.forceToMono = p.IndexOf("/bgm_", StringComparison.OrdinalIgnoreCase) < 0;
            imp.loadInBackground = false;
            var s = imp.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.35f;
            s.loadType = AudioClipLoadType.DecompressOnLoad;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = true;
            imp.defaultSampleSettings = s;
            imp.SetOverrideSampleSettings("WebGL", s);
        }

        private void OnPreprocessTexture()
        {
            string p = assetPath?.Replace('\\', '/');
            if (string.IsNullOrEmpty(p) || !p.StartsWith(ArtPrefix, StringComparison.OrdinalIgnoreCase)) return;
            if (!(assetImporter is TextureImporter imp)) return;

            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 128f;
            imp.mipmapEnabled = false;
            imp.filterMode = FilterMode.Bilinear;
            imp.alphaIsTransparency = true;
            imp.textureCompression = TextureImporterCompression.Compressed;
            bool isBg = p.IndexOf("bg_stage", StringComparison.OrdinalIgnoreCase) >= 0 ||
                        p.IndexOf("lobby_bg", StringComparison.OrdinalIgnoreCase) >= 0;
            imp.maxTextureSize = isBg ? 1024 : 512;
        }
    }
}
