using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Perfiles gráficos. En URP la resolución de render y el suavizado (MSAA) viven en el asset del pipeline; se cambian por
    /// reflexión para no depender en tiempo de compilación del paquete URP (el juego funciona con cualquier plantilla).
    /// Bajo: 70 % de resolución sin suavizado (teléfonos de gama baja como el A13). Medio: 85 % y MSAA 2x. Alto: 100 % y MSAA 2x (el 4x cuesta demasiado en GPU integradas).
    /// PC (solo ordenador): como Alto con MSAA 4x, más filtrado anisotrópico 16x, cabezas reales con pelo y barba modelados, y jugadores con el detalle completo hasta más lejos.
    /// </summary>
    public static class GraphicsQuality
    {
        private static readonly float[] RenderScale = { 0.7f, 0.85f, 1f, 1f };
        private static readonly int[] MsaaSamples = { 1, 2, 2, 4 };

        private static readonly float[] ResolutionOverride = { -1f, 0.75f, 1f };

        /// <summary>Índice del perfil «PC» (solo ordenador).</summary>
        public const int PcLevel = 3;
        /// <summary>Cuántas veces más lejos se dibuja el jugador con el detalle completo en el perfil PC.</summary>
        public const float PcDetailScale = 2f;
        private const int PcAnisotropy = 16;

        /// <summary>Perfil en uso (0 bajo, 1 medio, 2 alto, 3 PC): la escena del partido lo usa para la cantidad de público.</summary>
        public static int Level { get; private set; } = 1;

        /// <summary>Cuánto se reduce la escala de render por cada escalón de carga (fracción de la escala del perfil).</summary>
        public const float LoadScaleStep = 0.08f;
        /// <summary>Escala de render mínima, aunque se baje la carga al máximo.</summary>
        public const float MinRenderScale = 0.55f;
        /// <summary>Desde este escalón de carga se apaga el suavizado (MSAA).</summary>
        public const int MsaaOffStep = 1;
        /// <summary>Desde este escalón de carga se apaga la sombra proyectada de los jugadores.</summary>
        public const int ShadowOffStep = 2;
        /// <summary>Desde este escalón de carga los jugadores pasan antes a la malla más liviana.</summary>
        public const int LightBodiesStep = 3;
        /// <summary>Desde este escalón de carga se adelgaza el público (se oculta parte de las tribunas).</summary>
        public const int ThinCrowdStep = 4;

        private static float _baseScale = 1f;
        private static int _baseSamples = 1;

        /// <summary>Escalón de carga en uso (0 = el perfil completo; cada escalón más baja el costo). Lo fija el regulador automático.</summary>
        public static int LoadStep { get; private set; }

        /// <summary>Escala de render que se está usando (0–1), con la carga incluida.</summary>
        public static float RenderScaleNow { get; private set; } = 1f;

        /// <summary>Muestras de suavizado (MSAA) en uso, con la carga incluida.</summary>
        public static int SamplesNow { get; private set; } = 1;

        /// <summary>Aplica un perfil (0 bajo, 1 medio, 2 alto) y, si se eligió, una escala de resolución propia. Mantiene el escalón de carga en uso.</summary>
        /// <param name="level">Perfil (0 bajo, 1 medio, 2 alto, 3 PC).</param>
        /// <param name="resolution">0 la del perfil, 1 75 %, 2 100 %.</param>
        public static void Apply(int level, int resolution = 0)
        {
            level = Mathf.Clamp(level, 0, RenderScale.Length - 1);
            Level = level;
            _baseSamples = MsaaSamples[level];
            float scale = ResolutionOverride[Mathf.Clamp(resolution, 0, ResolutionOverride.Length - 1)];
            _baseScale = scale > 0f ? scale : RenderScale[level];
            Push();
        }

        /// <summary>Fija el escalón de carga (0 = perfil completo): baja la escala de render y, más abajo, el suavizado.</summary>
        /// <param name="step">Escalón de carga.</param>
        public static void SetLoad(int step)
        {
            LoadStep = Mathf.Max(0, step);
            Push();
        }

        private static void Push()
        {
            float scale = Mathf.Max(MinRenderScale, _baseScale * (1f - LoadScaleStep * LoadStep));
            int samples = LoadStep >= MsaaOffStep ? 1 : _baseSamples;
            RenderScaleNow = scale;
            SamplesNow = samples;
            QualitySettings.antiAliasing = samples > 1 ? samples : 0; // pipeline integrado
            QualitySettings.anisotropicFiltering = Level >= PcLevel ? AnisotropicFiltering.ForceEnable : AnisotropicFiltering.Enable;
            if (Level >= PcLevel)
            {
                Texture.SetGlobalAnisotropicFilteringLimits(PcAnisotropy, PcAnisotropy);
            }
            try
            {
                RenderPipelineAsset pipeline = QualitySettings.renderPipeline != null ? QualitySettings.renderPipeline : GraphicsSettings.defaultRenderPipeline;
                if (pipeline == null)
                {
                    return;
                }

                SetProperty(pipeline, "msaaSampleCount", samples);
                SetProperty(pipeline, "renderScale", scale);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("Football: no se pudo aplicar el perfil gráfico (" + e.Message + ")");
            }
        }

        private static void SetProperty(object target, string name, object value)
        {
            PropertyInfo property = target.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (property != null && property.CanWrite)
            {
                property.SetValue(target, value);
            }
            else
            {
                Debug.LogWarning("Football: el perfil gráfico no pudo fijar '" + name + "' (¿recorte de código? ver Assets/Football/link.xml)");
            }
        }
    }
}
