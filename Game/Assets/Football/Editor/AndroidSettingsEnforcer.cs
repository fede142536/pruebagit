#if UNITY_EDITOR
using UnityEditor;

namespace Football.Game.Editor
{
    /// <summary>
    /// Al abrir el proyecto (y tras cada recompilación) vuelve a dejar los ajustes de Android que necesita el teléfono de pruebas. Sin esto, construir con
    /// File &gt; Build Profiles (en lugar del menú Football) usaría los valores por defecto de Unity (solo 64 bits y Vulkan) y el teléfono diría «la app no es compatible».
    /// </summary>
    [InitializeOnLoad]
    public static class AndroidSettingsEnforcer
    {
        static AndroidSettingsEnforcer()
        {
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    BuildAndroid.ApplyAndroidSettings();
                }
            };
        }
    }
}
#endif
