#if UNITY_EDITOR
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Football.Game.Editor
{
    /// <summary>
    /// Control de toda APK que se construya, sea con el menú Football, con File &gt; Build Profiles o con Build And Run. El Galaxy A13 corre un Android de
    /// 32 bits: sin la parte <c>armeabi-v7a</c> dice «la app no es compatible con el teléfono». Antes de construir revisa los ajustes y después abre la
    /// APK y mira qué trae de verdad; si no sirve, la construcción termina con un error que lo explica.
    /// </summary>
    public sealed class AndroidApkGuard : IPreprocessBuildWithReport, IPostprocessBuildWithReport
    {
        /// <summary>Arquitectura que necesita el teléfono de pruebas.</summary>
        public const string PhoneAbi = "armeabi-v7a";

        private const string GameLibrary = "libil2cpp.so"; // el código del juego: una carpeta sin este archivo no cuenta

        /// <inheritdoc />
        public int callbackOrder => 0;

        /// <summary>Si los ajustes no son los del teléfono, los corrige y detiene la construcción: Unity ya pudo haber leído los anteriores.</summary>
        /// <param name="report">Datos de la construcción.</param>
        public void OnPreprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.Android || BuildAndroid.SettingsReady())
            {
                return;
            }

            BuildAndroid.ApplyAndroidSettings();
            throw new BuildFailedException("Football: los ajustes de Android no servían para el teléfono (faltaba la parte de 32 bits u otro requisito). Ya están corregidos: vuelve a construir la APK.");
        }

        /// <summary>Abre la APK terminada y falla si no trae la parte de 32 bits.</summary>
        /// <param name="report">Datos de la construcción.</param>
        public void OnPostprocessBuild(BuildReport report)
        {
            string path = report.summary.outputPath;
            if (report.summary.platform != BuildTarget.Android || !File.Exists(path) || !path.EndsWith(".apk", System.StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            string[] abis = Architectures(path);
            if (!abis.Contains(PhoneAbi))
            {
                throw new BuildFailedException("Football: esta APK NO se puede instalar en el Galaxy A13: " + Describe(abis) + ". Falta " + PhoneAbi + " (32 bits). Archivo: " + path);
            }

            Debug.Log("Football: APK revisada, sirve para Android de 32 bits. " + Describe(abis));
        }

        /// <summary>Arquitecturas para las que la APK trae el código del juego.</summary>
        /// <param name="apk">Ruta de la APK.</param>
        /// <returns>Nombres de carpeta (<c>lib/&lt;arquitectura&gt;</c>) en orden; vacío si no trae ninguna o no se puede leer.</returns>
        public static string[] Architectures(string apk)
        {
            try
            {
                using (ZipArchive zip = ZipFile.OpenRead(apk))
                {
                    return zip.Entries.Select(e => e.FullName.Split('/')).Where(p => p.Length == 3 && p[0] == "lib" && p[2] == GameLibrary)
                        .Select(p => p[1]).Distinct().OrderBy(a => a, System.StringComparer.Ordinal).ToArray();
                }
            }
            catch (System.Exception e) when (e is IOException || e is InvalidDataException)
            {
                Debug.LogError("Football: no se pudo leer la APK (" + e.Message + ").");
                return new string[0];
            }
        }

        /// <summary>Texto con las arquitecturas de una APK.</summary>
        /// <param name="abis">Resultado de <see cref="Architectures"/>.</param>
        public static string Describe(string[] abis) => "Arquitecturas dentro de la APK: " + (abis.Length == 0 ? "ninguna" : string.Join(", ", abis));
    }
}
#endif
