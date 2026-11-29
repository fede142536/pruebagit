#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Football.Game.Editor
{
    /// <summary>
    /// Ajustes de importación del audio del juego (en <c>Resources/Audio</c>), aplicados por código porque <c>ACTUALIZAR_JUEGO.bat</c> no copia los archivos .meta. Sin esto Unity importa cada mp3
    /// con «Decompress On Load» (todo el tema descomprimido en memoria: decenas de MB por canción) y cada cambio de música se carga entero en el hilo principal, lo que en un teléfono de gama
    /// baja (3–4 GB de RAM, como el Galaxy A13) provoca tirones y cierres. Las músicas y los cánticos largos pasan a <b>Streaming</b> (se leen de a pedazos), en mono y Vorbis de calidad 0,4; los efectos
    /// cortos, a «Compressed In Memory».
    /// </summary>
    public sealed class AudioImportSettings : AssetPostprocessor
    {
        private const string AudioFolder = "Assets/Football/Resources/Audio/";
        private const float VorbisQuality = 0.4f;
        private const uint SettingsVersion = 1; // al subirlo, Unity vuelve a importar los audios con los ajustes nuevos
        private static readonly string[] ShortClips = { "crowd_cheer" };

        /// <inheritdoc />
        public override uint GetVersion() => SettingsVersion;

        private void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(AudioFolder, System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (AudioImporter)assetImporter;
            bool isShort = System.Array.Exists(ShortClips, name => assetPath.Contains(name));
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = isShort ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.Streaming;
            settings.compressionFormat = AudioCompressionFormat.Vorbis;
            settings.quality = VorbisQuality;
            importer.defaultSampleSettings = settings;
            importer.forceToMono = true;
            importer.loadInBackground = true;
        }
    }
}
#endif
