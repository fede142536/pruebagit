using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Turnos de las escenas con varias versiones (la entrada de los equipos y el final del partido): cada partido toca la que sigue, así no se repite ninguna hasta que se vieron todas.
    /// Se guarda en el dispositivo. La 0 es la de siempre; en una instalación nueva la primera que se ve es la 1.
    /// </summary>
    public static class SceneRotation
    {
        /// <summary>Turno de la entrada de los equipos.</summary>
        public const string Entrance = "entrance";

        /// <summary>Turno del final del partido.</summary>
        public const string Ending = "ending";

        private const string Prefix = "scene.";

        /// <summary>Versión fija para las pruebas (−1 = la que toca).</summary>
        public static int Forced { get; set; } = -1;

        /// <summary>Versión que toca ahora; la anota para que la próxima vez salga otra.</summary>
        /// <param name="scene">Escena (<see cref="Entrance"/> o <see cref="Ending"/>).</param>
        /// <param name="count">Cuántas versiones tiene.</param>
        public static int Next(string scene, int count)
        {
            if (Forced >= 0)
            {
                return Forced % count;
            }

            int next = (Mathf.Max(0, PlayerPrefs.GetInt(Prefix + scene, 0)) + 1) % count;
            PlayerPrefs.SetInt(Prefix + scene, next);
            PlayerPrefs.Save();
            return next;
        }
    }
}
