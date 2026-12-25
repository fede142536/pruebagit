#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace Football.Game.Editor
{
    /// <summary>
    /// Ajustes de importación de la textura de relieve de los jugadores (en <c>Resources/Athlete</c>), aplicados por código porque <c>ACTUALIZAR_JUEGO.bat</c> no copia los archivos .meta.
    /// No es un color: rojo y verde son la inclinación de la superficie y azul la sombra de contacto, así que va sin conversión sRGB (con ella los pliegues saldrían torcidos). Lleva mipmaps
    /// para que no titile de lejos y compresión de buena calidad (ASTC en el teléfono, BC7 en la PC): unos 3 MB en memoria en lugar de 11.
    /// </summary>
    public sealed class AthleteImportSettings : AssetPostprocessor
    {
        private const string AthleteFolder = "Assets/Football/Resources/Athlete/";
        private const int MaxSize = 2048;
        private const uint SettingsVersion = 1; // al subirlo, Unity vuelve a importar la textura con los ajustes nuevos

        /// <inheritdoc />
        public override uint GetVersion() => SettingsVersion;

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(AthleteFolder, System.StringComparison.Ordinal))
            {
                return;
            }

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.alphaSource = TextureImporterAlphaSource.None;
            importer.isReadable = false;
            importer.mipmapEnabled = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Bilinear;
            importer.maxTextureSize = MaxSize;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
#endif
