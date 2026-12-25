#if UNITY_EDITOR
using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game.Editor
{
    /// <summary>
    /// Menú para generar el juego para Windows (un <c>.exe</c> con su carpeta de datos), pensado para una notebook sin Unity: se arma en la PC de desarrollo y se copia el
    /// <c>.zip</c> que deja en <c>Builds</c>. Usa el backend Mono (no hace falta Visual Studio) y solo Direct3D 11, que corren hasta los gráficos integrados Intel HD Graphics 4000.
    /// </summary>
    public static class BuildWindows
    {
        private const string Folder = "Builds/Windows";
        private const string ExePath = Folder + "/POTRERO.exe";
        private const string ZipPath = "Builds/POTRERO_Windows.zip";
        private const int WindowWidth = 1280, WindowHeight = 720;

        /// <summary>Configura el proyecto para Windows y genera el juego.</summary>
        [MenuItem("Football/Construir juego para Windows (notebook)")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                EditorUtility.DisplayDialog("Football",
                    "Primero cambia la plataforma a Windows: menú File > Build Profiles (o Build Settings), elige Windows y pulsa \"Switch Platform\". Después vuelve a ejecutar esta opción.",
                    "Entendido");
                return;
            }

            RunBuild();
        }

        /// <summary>
        /// Misma compilación sin ventanas, para <c>CONSTRUIR_WINDOWS.bat</c> (Unity -batchmode -buildTarget Win64 -executeMethod). Termina el proceso con código 0 si el juego se generó y 1 si no.
        /// </summary>
        public static void BuildBatch()
        {
            bool ok = EditorUserBuildSettings.activeBuildTarget == BuildTarget.StandaloneWindows64 && RunBuild();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
            {
                Debug.LogError("Football: la plataforma activa no es Windows (usa -buildTarget Win64).");
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>Ajustes de Windows: Mono, solo Direct3D 11, ventana de 1280×720 que se puede agrandar y una sola copia abierta.</summary>
        public static void ApplyWindowsSettings()
        {
            PlayerSettings.companyName = "Personal";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            // Solo Direct3D 11 (nivel de características 11_0): lo tienen hasta las Intel HD Graphics 4000 de 2012; Vulkan y Direct3D 12 no están en esas placas y dan pantalla negra.
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = WindowWidth;
            PlayerSettings.defaultScreenHeight = WindowHeight;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;
            PlayerSettings.forceSingleInstance = true;
            EditorUserBuildSettings.development = false;
        }

        private static bool RunBuild()
        {
            FootballProjectSetup.EnsureMaterial();
            ApplyWindowsSettings();

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                scenes = new[] { BuildAndroid.CreateEmptyScene() };
            }

            if (Directory.Exists(Folder))
            {
                Directory.Delete(Folder, true); // nunca se entrega una carpeta vieja si esta compilación falla
            }

            Directory.CreateDirectory(Folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ExePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                Debug.LogError("Football: falló la compilación (" + report.summary.result + "). Revisa los errores de la consola.");
                return false;
            }

            // Carpetas de depuración que Unity deja al lado y que no hacen falta para jugar.
            foreach (string dir in Directory.GetDirectories(Folder).Where(d => d.EndsWith("_DoNotShip") || d.Contains("BackUpThisFolder")))
            {
                Directory.Delete(dir, true);
            }

            File.WriteAllText(Folder + "/LEEME.txt", ReadMe());
            if (File.Exists(ZipPath))
            {
                File.Delete(ZipPath);
            }

            ZipFile.CreateFromDirectory(Folder, ZipPath);
            string mb = (new FileInfo(ZipPath).Length / 1048576).ToString();
            Debug.Log("Football: juego para Windows en " + Path.GetFullPath(Folder) + " y comprimido en " + Path.GetFullPath(ZipPath) + " (" + mb + " MB).");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Football", "Listo.\n\nCopia a la notebook el archivo:\n" + Path.GetFullPath(ZipPath) + " (" + mb + " MB)\n\nDescomprímelo allá y abre POTRERO.exe.", "Entendido");
                EditorUtility.RevealInFinder(ZipPath);
            }

            return true;
        }

        private static string ReadMe() =>
            "Fútbol de Primera para Windows\r\n"
            + "==============================\r\n\r\n"
            + "1. Descomprime TODA la carpeta (no abras el .exe desde dentro del .zip).\r\n"
            + "2. Abre POTRERO.exe. Si Windows dice \"Windows protegió tu PC\": Más información > Ejecutar de todas formas (es un juego personal sin firmar).\r\n"
            + "3. Se juega con teclado: WASD mover, Mayús esprintar, J pase, K tiro (mantener y soltar), L pase filtrado, I centro, R despejar, Q barrida,\r\n"
            + "   E presionar, F segunda marca, Tab cambiar de jugador, G arquero, Esc pausa. Las teclas se pueden cambiar en Ajustes > Controles.\r\n"
            + "4. F11: pantalla completa / ventana. Alt+F4: salir.\r\n"
            + "5. Si va lento: Ajustes > Gráficos > Calidad baja y \"Calidad automática: Sí\". Con \"Panel de depuración: Sí\" se ven los FPS.\r\n"
            + "6. Registro de errores: %USERPROFILE%\\AppData\\LocalLow\\Personal\\Football Game\\Player.log (mándalo si algo falla).\r\n";
    }
}
#endif
