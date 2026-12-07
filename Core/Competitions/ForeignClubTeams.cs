using System;
using Football.Core.Data;

namespace Football.Core.Competitions
{
    /// <summary>
    /// Convierte un club extranjero de las copas (que solo tiene nombre, país y fuerza) en un equipo jugable de amistosos:
    /// plantel genérico de esa fuerza, colores y estilo derivados del nombre. Todo es determinista (mismo club, mismo equipo).
    /// </summary>
    public static class ForeignClubTeams
    {
        // Plantel de 18: 2 porteros, 6 defensas, 5 mediocampistas, 5 delanteros. Cada línea: posición y ajuste respecto de la fuerza del club (titulares arriba, banco abajo).
        private static readonly string[] Positions = { "POR", "LD", "DFC", "DFC", "LI", "MCD", "MC", "MC", "EI", "ED", "DC", "POR", "DFC", "LD", "MC", "MD", "DC", "EI" };
        private static readonly int[] Offsets = { 2, 0, 2, 1, 0, 1, 2, 0, 1, 1, 3, -6, -4, -5, -4, -5, -4, -6 };
        private static readonly string[] Styles = { "Balanced", "Possession", "Counter Attack", "High Press", "Defensive" };
        private static readonly string[] Formations = { "4-4-2", "4-3-3" };

        /// <summary>Equipo de amistoso de un club extranjero de las copas.</summary>
        /// <param name="club">Club (nombre, país, fuerza y copa).</param>
        /// <returns>Definición lista para jugar (cumple <c>TeamBuilder.Validate</c>).</returns>
        public static TeamDefinition Build(ForeignClub club)
        {
            int hash = StableHash(club.Name);
            var players = new PlayerDefinition[Positions.Length];
            string nationality = Nationality(club.Country);
            for (int i = 0; i < players.Length; i++)
            {
                int wobble = ((hash >> (i % 20)) & 3) - 1; // -1..2 fijo por club y puesto
                players[i] = new PlayerDefinition
                {
                    Name = club.Name + " " + (i + 1),
                    ShortName = "Jugador " + (i + 1),
                    Number = i + 1,
                    Position = Positions[i],
                    Rating = Math.Max(1, Math.Min(99, (int)Math.Round(club.Strength) + Offsets[i] + wobble)),
                    Nationality = nationality
                };
            }

            string letters = club.Name.Replace(" ", string.Empty).ToUpperInvariant();
            return new TeamDefinition
            {
                Name = club.Name,
                ShortName = letters.Substring(0, Math.Min(3, letters.Length)),
                Style = Styles[Math.Abs(hash / 7) % Styles.Length],
                Formation = Formations[Math.Abs(hash / 13) % Formations.Length],
                Home = Kit(hash, false),
                Away = Kit(hash, true),
                Players = players,
                League = club.Country,
                Cup = club.Cup == 0 ? "Libertadores" : "Sudamericana"
            };
        }

        private static KitDefinition Kit(int hash, bool away)
        {
            string main = Palette[Math.Abs(hash) % Palette.Length];
            string second = Palette[Math.Abs(hash / 31 + 3) % Palette.Length];
            if (second == main)
            {
                second = "#FFFFFF";
            }

            return away
                ? new KitDefinition { Shirt = second == "#FFFFFF" ? "#202020" : second, Secondary = main, Pattern = "Solid", Shorts = "#202020", Socks = "#202020" }
                : new KitDefinition { Shirt = main, Secondary = second, Pattern = Math.Abs(hash / 5) % 2 == 0 ? "Stripes" : "Solid", Shorts = "#FFFFFF", Socks = main };
        }

        private static readonly string[] Palette = { "#C62828", "#1565C0", "#2E7D32", "#F9A825", "#6A1B9A", "#EF6C00", "#00838F", "#AD1457", "#455A64", "#FFFFFF" };

        private static string Nationality(string country)
        {
            switch ((country ?? string.Empty).Trim().ToLowerInvariant())
            {
                case "brasil": return "BRA";
                case "uruguay": return "URU";
                case "paraguay": return "PAR";
                case "chile": return "CHI";
                case "colombia": return "COL";
                case "ecuador": return "ECU";
                case "perú": case "peru": return "PER";
                case "bolivia": return "BOL";
                case "venezuela": return "VEN";
                default: return string.IsNullOrEmpty(country) ? string.Empty : country.Trim().ToUpperInvariant().Substring(0, Math.Min(3, country.Trim().Length));
            }
        }

        /// <summary>Hash estable entre ejecuciones (el de <c>string.GetHashCode</c> cambia en cada una).</summary>
        private static int StableHash(string text)
        {
            unchecked
            {
                int h = 17;
                foreach (char c in text ?? string.Empty)
                {
                    h = h * 31 + c;
                }

                return h & int.MaxValue;
            }
        }
    }
}
