using UnityEditor;
using UnityEngine;

public class DepoAssetPostprocessor : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        var ti = (TextureImporter)assetImporter;
        string p = assetPath.Replace('\\', '/');
        var android = ti.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.compressionQuality = 50;
        if (p.Contains("/Art/Textures/"))
        {
            ti.textureType = p.EndsWith("_normal.jpg") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = p.EndsWith("_albedo.jpg");
            ti.maxTextureSize = 4096; android.maxTextureSize = 4096;
            ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Repeat;
            ti.alphaSource = p.EndsWith("_ms.png") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            if (p.EndsWith("_normal.jpg")) android.format = TextureImporterFormat.ASTC_5x5;
            if (p.EndsWith("_ao.jpg")) { ti.maxTextureSize = 2048; android.maxTextureSize = 2048; }
        }
        else if (p.Contains("/Art/FX/"))
        {
            ti.textureType = TextureImporterType.Default; ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true; android.format = TextureImporterFormat.ASTC_4x4; android.maxTextureSize = 512;
        }
        else if (p.Contains("/UI/"))
        {
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true;
            ti.mipmapEnabled = false; ti.wrapMode = TextureWrapMode.Clamp; android.format = TextureImporterFormat.ASTC_4x4; android.maxTextureSize = 1024;
            if (p.EndsWith("ui_round.png") || p.EndsWith("ui_round_border.png")) ti.spriteBorder = new Vector4(40, 40, 40, 40);
        }
        else if (p.EndsWith(".hdr"))
        {
            ti.textureShape = TextureImporterShape.TextureCube; ti.sRGBTexture = false; ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048; android.maxTextureSize = 2048; android.format = TextureImporterFormat.ASTC_HDR_6x6;
        }
        ti.SetPlatformTextureSettings(android);
    }

    void OnPreprocessAudio()
    {
        var ai = (AudioImporter)assetImporter;
        var s = ai.defaultSampleSettings;
        bool amb = assetPath.Contains("ambient");
        s.loadType = amb ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = AudioCompressionFormat.Vorbis; s.quality = 0.8f;
        ai.defaultSampleSettings = s;
        ai.forceToMono = !amb;
    }
}
