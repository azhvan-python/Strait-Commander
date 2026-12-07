#if UNITY_EDITOR
using UnityEditor;

/// <summary>Sets correct import settings for the sky panoramas and water textures automatically.</summary>
public class AssetImportRules : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        var ti = (TextureImporter)assetImporter;
        string p = assetPath.ToLowerInvariant();
        if (p.Contains("/resources/textures/water_normal"))
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
        }
        else if (p.Contains("/resources/textures/"))
        {
            ti.wrapMode = UnityEngine.TextureWrapMode.Repeat;
        }
        else if (p.Contains("/resources/sky/"))
        {
            ti.wrapMode = UnityEngine.TextureWrapMode.Clamp;
            ti.maxTextureSize = 2048;
        }
    }
}
#endif
