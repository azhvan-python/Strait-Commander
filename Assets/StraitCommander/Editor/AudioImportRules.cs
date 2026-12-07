#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Loops are kept uncompressed (PCM) so they stay gapless; one-shots use Vorbis.</summary>
public class AudioImportRules : AssetPostprocessor
{
    void OnPreprocessAudio()
    {
        string p = assetPath.ToLowerInvariant();
        if (!p.Contains("/resources/audio/")) return;
        var ai = (AudioImporter)assetImporter;
        string file = System.IO.Path.GetFileNameWithoutExtension(p);
        bool loop = file.StartsWith("engine_") || file.StartsWith("waves_");
        var s = ai.defaultSampleSettings;
        s.loadType = AudioClipLoadType.DecompressOnLoad;
        s.compressionFormat = loop ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis;
        s.quality = 0.7f;
        ai.defaultSampleSettings = s;
        ai.preloadAudioData = true;
        ai.forceToMono = false;
    }
}
#endif
