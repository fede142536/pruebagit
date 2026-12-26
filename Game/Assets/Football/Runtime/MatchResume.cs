using System;
using System.Collections.Generic;
using System.IO;
using Football.Core.Career;
using Football.Core.MatchCore;
using Football.Core.Persistence;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Partidos a medias guardados en el aparato: si entra una llamada y el sistema cierra el juego, o si la persona sale y lo deja para después, se siguen
    /// desde ahí. Hay uno por cada partida de la carrera, uno del torneo y uno de los amistosos: jugar uno no pisa los otros.
    /// Son de este aparato: no van a la copia de la cuenta.
    /// </summary>
    internal static class MatchResume
    {
        private const string FriendlyFile = "partido.curso";   // el nombre de siempre: antes había uno solo, de cualquier modo
        private const string TournamentFile = "partido-torneo.curso", CareerFile = "partido-carrera{0}.curso";
        private const char KitSeparator = ';';

        private static readonly Dictionary<string, MatchBookmark> Matches = new Dictionary<string, MatchBookmark>();

        /// <summary>El último partido que quedó a medias, de cualquier modo, o null.</summary>
        public static MatchBookmark Latest
        {
            get
            {
                MatchBookmark latest = null;
                foreach (MatchBookmark match in Matches.Values)
                {
                    if (latest == null || match.SavedAt > latest.SavedAt)
                    {
                        latest = match;
                    }
                }

                return latest;
            }
        }

        /// <summary>El amistoso (o potrero) a medias, o null.</summary>
        public static MatchBookmark Friendly => Matches.TryGetValue(FriendlyFile, out MatchBookmark match) ? match : null;

        /// <summary>El partido a medias de una partida guardada, o null.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        public static MatchBookmark Of(bool tournament, int slot) =>
            Matches.TryGetValue(tournament ? TournamentFile : NameOf(BookmarkMode.Career, slot), out MatchBookmark match) ? match : null;

        private static string NameOf(BookmarkMode mode, int slot) =>
            mode == BookmarkMode.Career ? string.Format(CareerFile, slot) : mode == BookmarkMode.Tournament ? TournamentFile : FriendlyFile;

        private static string PathOf(string name) => Path.Combine(Application.persistentDataPath, name);

        /// <summary>Lee los partidos a medias al abrir el juego.</summary>
        public static void Load()
        {
            Matches.Clear();
            Read(FriendlyFile);
            Read(TournamentFile);
            for (int slot = 1; slot <= CareerSlots.Count; slot++)
            {
                Read(NameOf(BookmarkMode.Career, slot));
            }
        }

        private static void Read(string name)
        {
            try
            {
                if (!File.Exists(PathOf(name)))
                {
                    return;
                }

                MatchBookmark match = MatchBookmark.FromBytes(File.ReadAllBytes(PathOf(name)));
                string own = match == null ? name : NameOf(match.Mode, match.Slot);
                if (match != null)
                {
                    Matches[own] = match;
                }

                if (own != name)
                {
                    Write(own, match); // de cuando había uno solo: pasa a su lugar
                }

                if (match == null || own != name)
                {
                    File.Delete(PathOf(name)); // dañado, de una versión más nueva, o ya copiado a su lugar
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
            string name = NameOf(bookmark.Mode, bookmark.Slot);
            bookmark.SavedAt = DateTime.UtcNow.Ticks;
            Matches[name] = bookmark;
            try
            {
                Write(name, bookmark);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("Football: no se pudo guardar el partido a medias (" + e.Message + ")");
            }
        }

        private static void Write(string name, MatchBookmark bookmark) => AtomicSave.WriteFile(PathOf(name), temp => File.WriteAllBytes(temp, bookmark.ToBytes()), 0);

        /// <summary>El partido terminó, se abandonó o se descartó.</summary>
        /// <param name="bookmark">Partido.</param>
        public static void Clear(MatchBookmark bookmark)
        {
            string name = NameOf(bookmark.Mode, bookmark.Slot);
            Matches.Remove(name);
            try
            {
                if (File.Exists(PathOf(name)))
                {
                    File.Delete(PathOf(name));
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
            MatchBookmark match = Of(tournament, slot);
            if (match != null && !IsNext(tournament, slot, session))
            {
                Clear(match);
            }
        }

        /// <summary>El partido a medias es el que le toca jugar hoy a esa partida guardada.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="slot">Ranura.</param>
        /// <param name="session">Partida.</param>
        public static bool IsNext(bool tournament, int slot, CareerSession session)
        {
            MatchBookmark match = Of(tournament, slot);
            return match != null && session?.PendingUserFixture != null && match.IsFor(tournament, slot, session.PendingUserFixture.Id, session.PendingUserFixture.Date);
        }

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
