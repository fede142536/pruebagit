using System;
using System.IO;
using Football.Core.Career;
using Football.Core.MatchCore;
using Football.Core.Persistence;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El partido a medias guardado en el aparato: si entra una llamada y el sistema cierra el juego, al volver se sigue desde ahí. Hay uno solo, el último.
    /// Es de este aparato: no va a la copia de la cuenta (otro procesador podría redondear distinto y el partido no saldría igual).
    /// </summary>
    internal static class MatchResume
    {
        private const string FileName = "partido.curso";
        private const char KitSeparator = ';';

        /// <summary>Partido a medias, o null.</summary>
        public static MatchBookmark Pending { get; private set; }

        private static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>Lee el partido a medias al abrir el juego.</summary>
        public static void Load()
        {
            Pending = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    Pending = MatchBookmark.FromBytes(File.ReadAllBytes(FilePath));
                    if (Pending == null)
                    {
                        File.Delete(FilePath); // dañado o de otra versión
                    }
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Football: no se pudo leer el partido a medias (" + e.Message + ")");
            }
        }

        /// <summary>Guarda el partido en curso.</summary>
        /// <param name="bookmark">Partido.</param>
        public static void Save(MatchBookmark bookmark)
        {
            Pending = bookmark;
            try
            {
                AtomicSave.WriteFile(FilePath, temp => File.WriteAllBytes(temp, bookmark.ToBytes()), 0);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Football: no se pudo guardar el partido a medias (" + e.Message + ")");
            }
        }

        /// <summary>El partido terminó, se abandonó o se descartó.</summary>
        public static void Clear()
        {
            Pending = null;
            try
            {
                if (File.Exists(FilePath))
                {
                    File.Delete(FilePath);
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Football: no se pudo borrar el partido a medias (" + e.Message + ")");
            }
        }

        /// <summary>Descarta el partido a medias de una partida guardada si ya no es el que le toca jugar (se simuló, o la partida se borró).</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        /// <param name="session">Partida, o null si ya no existe.</param>
        public static void DropStale(bool tournament, int slot, CareerSession session)
        {
            if (Pending != null && Pending.IsOfSave(tournament, slot) && !Matches(tournament, slot, session))
            {
                Clear();
            }
        }

        /// <summary>El partido a medias es el que le toca jugar hoy a esa partida guardada.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        /// <param name="session">Partida.</param>
        public static bool Matches(bool tournament, int slot, CareerSession session) => Pending != null && session?.PendingUserFixture != null
            && Pending.IsFor(tournament, slot, session.PendingUserFixture.Id, session.PendingUserFixture.Date);

        /// <summary>Camiseta como texto, para guardarla.</summary>
        /// <param name="kit">Camiseta.</param>
        public static string Describe(KitColors kit) => string.Join(KitSeparator.ToString(), kit.Pattern.ToString(), Hex(kit.Shirt), Hex(kit.Secondary), Hex(kit.Tertiary), Hex(kit.Shorts), Hex(kit.Socks));

        /// <summary>Lee una camiseta guardada con <see cref="Describe"/>.</summary>
        /// <param name="text">Texto.</param>
        public static KitColors ReadKit(string text)
        {
            string[] parts = (text ?? string.Empty).Split(KitSeparator);
            string At(int i) => i < parts.Length ? parts[i] : string.Empty;
            return KitColors.Exact(new Football.Core.Data.KitDefinition { Pattern = At(0), Shirt = At(1), Secondary = At(2), Tertiary = At(3), Shorts = At(4), Socks = At(5) });
        }

        private static string Hex(Color color) => "#" + ColorUtility.ToHtmlStringRGB(color);
    }
}
