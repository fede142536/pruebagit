using System.Collections.Generic;
using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Fotos de las camisetas reales de los clubes, si el usuario las puso en su proyecto (uso personal): imágenes PNG en cualquier carpeta <c>Resources/Kits</c>
    /// (<c>Assets/MisCamisetas/Resources/Kits</c>, que <c>ACTUALIZAR_JUEGO.bat</c> copia sin borrar nada), con el nombre del club como los escudos
    /// (<see cref="CrestLibrary.SlugOf"/>) y el sufijo <c>_tit</c> (primera equipación) o <c>_sup</c> (segunda). Solo sirven de referencia en pantalla: la camiseta del partido
    /// se dibuja con los colores y el diseño de <c>teams.json</c>. Sin imagen, no se muestra nada.
    /// </summary>
    public static class KitPhotoLibrary
    {
        private const string Folder = "Kits/";

        private static readonly Dictionary<string, Texture> Cache = new Dictionary<string, Texture>();

        /// <summary>Foto de la camiseta de un club, o null si no hay (se busca una sola vez y se guarda).</summary>
        /// <param name="team">Club.</param>
        /// <param name="away">Verdadero para la segunda equipación (<c>_sup</c>); falso para la primera (<c>_tit</c>).</param>
        public static Texture Find(TeamDefinition team, bool away)
        {
            string name = CrestLibrary.SlugOf(team.Name) + (away ? "_sup" : "_tit");
            if (Cache.TryGetValue(name, out Texture cached))
            {
                return cached;
            }

            Texture found = Resources.Load<Texture2D>(Folder + name);
            Cache[name] = found;
            return found;
        }

        /// <summary>El club tiene al menos una foto.</summary>
        /// <param name="team">Club.</param>
        public static bool Has(TeamDefinition team) => Find(team, false) != null || Find(team, true) != null;
    }
}
