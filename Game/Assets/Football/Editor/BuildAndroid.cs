#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Football.Game.Editor
{
    /// <summary>Menú para generar el archivo .apk que se instala en el teléfono Android.</summary>
    public static class BuildAndroid
    {
        private const string ApkPath = "Builds/FootballGame.apk";
        // Fuera de Assets/Football: ACTUALIZAR_JUEGO.bat sincroniza esa carpeta con /MIR y borraría la escena.
        private const string SceneFolder = "Assets/FootballGenerated";
        private const string ScenePath = SceneFolder + "/Main.unity";

        /// <summary>Configura el proyecto para Android y genera el .apk.</summary>
        [MenuItem("Football/Construir APK para Android")]
        public static void Build()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                EditorUtility.DisplayDialog("Football",
                    "Primero cambia la plataforma a Android: menú File > Build Profiles (o Build Settings), elige Android y pulsa \"Switch Platform\". Después vuelve a ejecutar esta opción.",
                    "Entendido");
                return;
            }

            RunBuild();
        }

        /// <summary>
        /// Misma compilación sin ventanas, para <c>CONSTRUIR_APK.bat</c> (Unity -batchmode -buildTarget Android -executeMethod).
        /// Termina el proceso con código 0 si el APK se generó y 1 si no.
        /// </summary>
        public static void BuildBatch()
        {
            bool ok = EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android && RunBuild();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            {
                Debug.LogError("Football: la plataforma activa no es Android (usa -buildTarget Android).");
            }

            EditorApplication.Exit(ok ? 0 : 1);
        }

        /// <summary>
        /// Deja los ajustes de Android que necesita el teléfono de pruebas (Galaxy A13): IL2CPP, 32 y 64 bits, API 26 y solo OpenGL ES 3. Se llama al construir con el menú y
        /// también cada vez que se abre el proyecto (<see cref="AndroidSettingsEnforcer"/>), para que construir con File &gt; Build Profiles dé el mismo APK compatible.
        /// </summary>
        public static void ApplyAndroidSettings()
        {
            PlayerSettings.companyName = "Personal";
            PlayerSettings.productName = "Football Game";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.personal.footballgame");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            // Los dos: algunos Samsung de gama baja (Exynos 850) corren Android en 32 bits y rechazan un APK solo ARM64
            // con «la app no es compatible con el teléfono».
            PlayerSettings.Android.targetArchitectures = PhoneArchitectures;
            // API 26 (Android 8) es el mínimo de Unity 6.6: con 24 daba un error en cada apertura, y en la versión siguiente no compilaría este archivo.
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            EditorUserBuildSettings.buildAppBundle = false;
            // Solo OpenGL ES 3: evita el requisito de Vulkan en el manifiesto y los controladores Vulkan problemáticos de las Mali de gama baja (Exynos 850 / Mali-G52).
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        }

        private const string PhoneName = "Fútbol de Primera";

        // El nombre que se lee bajo el ícono del teléfono. Solo mientras se arma la APK: en la computadora, la carpeta de las partidas guardadas
        // lleva el nombre del producto, y cambiarlo en el proyecto las dejaría sin encontrar.
        private static BuildReport BuildWithPhoneName(BuildPlayerOptions options)
        {
            string before = PlayerSettings.productName;
            PlayerSettings.productName = PhoneName;
            try
            {
                return BuildPipeline.BuildPlayer(options);
            }
            finally
            {
                PlayerSettings.productName = before;
            }
        }

        private const AndroidArchitecture PhoneArchitectures = AndroidArchitecture.ARMv7 | AndroidArchitecture.ARM64;

        /// <summary>Los ajustes que deciden si el teléfono acepta la APK ya son los correctos.</summary>
        public static bool SettingsReady() =>
            PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) == ScriptingImplementation.IL2CPP
            && (PlayerSettings.Android.targetArchitectures & PhoneArchitectures) == PhoneArchitectures
            && PlayerSettings.Android.minSdkVersion <= AndroidSdkVersions.AndroidApiLevel26
            && !EditorUserBuildSettings.buildAppBundle;

        private static bool RunBuild()
        {
            FootballProjectSetup.EnsureMaterial();

            ApplyAndroidSettings();

            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled && File.Exists(s.path)).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                scenes = new[] { CreateEmptyScene() };
            }

            Directory.CreateDirectory("Builds");
            if (File.Exists(ApkPath))
            {
                File.Delete(ApkPath); // nunca se instala un APK viejo si esta compilación falla
            }

            BuildReport report = BuildWithPhoneName(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = ApkPath,
                target = BuildTarget.Android,
                options = BuildOptions.None
            });

            string[] found = File.Exists(ApkPath) ? AndroidApkGuard.Architectures(ApkPath) : new string[0];
            if (report.summary.result == BuildResult.Succeeded && found.Contains(AndroidApkGuard.PhoneAbi))
            {
                string abis = string.Join(", ", found);
                File.WriteAllText("Builds/INFO_APK.txt", "Arquitecturas dentro del APK: " + abis + "\nAndroid mínimo (API): " + (int)PlayerSettings.Android.minSdkVersion
                    + "\nAndroid objetivo (API): " + (int)PlayerSettings.Android.targetSdkVersion + "\nGráficos: " + string.Join(", ", PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)) + "\nUnity: " + Application.unityVersion + "\n");
                Debug.Log("Football: APK generado en " + Path.GetFullPath(ApkPath) + " (" + (report.summary.totalSize / 1048576) + " MB). Arquitecturas dentro del APK: " + abis
                          + ". Android mínimo: API " + (int)PlayerSettings.Android.minSdkVersion + ".");
                if (!Application.isBatchMode)
                {
                    EditorUtility.DisplayDialog("Football",
                        "APK generado.\n\nArquitecturas dentro del APK: " + abis + "\nAndroid mínimo: API " + (int)PlayerSettings.Android.minSdkVersion
                        + "\n\nSi el teléfono dice que no es compatible, mándame esos datos y la versión de Android del teléfono.", "Entendido");
                    EditorUtility.RevealInFinder(ApkPath);
                }

                return true;
            }

            string reason = File.Exists(ApkPath) ? " " + AndroidApkGuard.Describe(found) + "." : string.Empty;
            Debug.LogError("Football: no hay una APK que sirva para el teléfono (" + report.summary.result + ")." + reason + " Revisa los errores de la consola.");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog("Football", "No se generó una APK que sirva para el teléfono." + reason + "\n\nMándame una captura de los errores rojos de la pestaña Console.", "Entendido");
            }

            return false;
        }

        internal static string CreateEmptyScene()
        {
            if (!AssetDatabase.IsValidFolder(SceneFolder))
            {
                AssetDatabase.CreateFolder("Assets", "FootballGenerated");
            }

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            return ScenePath;
        }
    }
}
#endif
