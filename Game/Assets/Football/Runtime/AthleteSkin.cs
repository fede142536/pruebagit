using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Textura de detalle de los jugadores (<c>Resources/Athlete/detail</c>, 2048×1024), publicada como la textura global <c>_FootballDetail</c>: a la izquierda los pliegues,
    /// las costuras y los dedos; a la derecha la cara y el pelo. En rojo y verde va la inclinación de la superficie y en azul la sombra de contacto; el cuarto de más a la
    /// derecha son máscaras de la cabeza (cejas y pestañas, labios, pelo). Una sola imagen para todos: el material de los jugadores sigue siendo uno (D-15).
    /// </summary>
    public static class AthleteSkin
    {
        private const string TextureResource = "Athlete/detail", BodyResource = "Athlete/athlete";
        private static readonly int DetailId = Shader.PropertyToID("_FootballDetail");
        private static bool _loaded;
        private static AthleteBody _body;

        /// <summary>Usa el cuerpo real (calidad MEDIA y ALTA) o el procedural (BAJA) en los jugadores que se armen después. Si falta algún archivo, queda el procedural.</summary>
        /// <param name="on">Verdadero para el cuerpo real.</param>
        public static void Use(bool on)
        {
            if (on && !_loaded)
            {
                _loaded = true;
                Load();
            }

            AthleteBody.Install(on ? _body : null);
        }

        private static void Load()
        {
            var texture = Resources.Load<Texture2D>(TextureResource);
            TextAsset file = Resources.Load<TextAsset>(BodyResource);
            if (texture == null || file == null)
            {
                Debug.LogWarning("Football: faltan los archivos de Resources/Athlete; los jugadores usan el cuerpo procedural.");
                return;
            }

            _body = AthleteBody.Parse(file.bytes);
            if (_body == null)
            {
                Debug.LogWarning("Football: no se pudo leer Resources/Athlete/athlete.bytes; los jugadores usan el cuerpo procedural.");
                return;
            }

            texture.wrapMode = TextureWrapMode.Clamp;
            Shader.SetGlobalTexture(DetailId, texture);
        }
    }
}
