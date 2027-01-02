using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Football.Core.Competitions
{
    /// <summary>Reglas de los cupos de Argentina en las copas de la CONMEBOL (valores en <c>Data/balance/career.json</c>).</summary>
    public sealed class ContinentalConfig
    {
        /// <summary>Primera temporada con copas continentales (los cupos se reparten al cerrar la anterior).</summary>
        public int FirstSeason = 2027;
        /// <summary>Cupos de Argentina en la Copa Libertadores.</summary>
        public int LibertadoresSlots = 6;
        /// <summary>Cupos de Argentina en la Copa Sudamericana (los siguientes de la tabla anual).</summary>
        public int SudamericanaSlots = 6;
        /// <summary>Cupos de la Libertadores que se ganan con un título (campeón del Apertura, del Clausura y de la Copa Argentina); el resto sale de la tabla anual.</summary>
        public int LibertadoresTitleSlots = 3;
        /// <summary>Fechas y modelo de resultados de las copas.</summary>
        public ContinentalRules Rules = new ContinentalRules();
        /// <summary>Clubes extranjeros de las dos copas (26 por copa; la fuerza es una estimación nuestra).</summary>
        public ForeignClub[] Clubs = DefaultClubs();

        private static ForeignClub[] DefaultClubs() => new[]
        {
                new ForeignClub { Name = "Flamengo", Country = "Brasil", Strength = 77f, Cup = 0 },
                new ForeignClub { Name = "Palmeiras", Country = "Brasil", Strength = 77f, Cup = 0 },
                new ForeignClub { Name = "Botafogo", Country = "Brasil", Strength = 75f, Cup = 0 },
                new ForeignClub { Name = "Atlético Mineiro", Country = "Brasil", Strength = 73f, Cup = 0 },
                new ForeignClub { Name = "Fluminense", Country = "Brasil", Strength = 72f, Cup = 0 },
                new ForeignClub { Name = "Internacional", Country = "Brasil", Strength = 72f, Cup = 0 },
                new ForeignClub { Name = "São Paulo", Country = "Brasil", Strength = 71f, Cup = 0 },
                new ForeignClub { Name = "Atlético Nacional", Country = "Colombia", Strength = 66f, Cup = 0 },
                new ForeignClub { Name = "Millonarios", Country = "Colombia", Strength = 64f, Cup = 0 },
                new ForeignClub { Name = "Junior", Country = "Colombia", Strength = 63f, Cup = 0 },
                new ForeignClub { Name = "Colo-Colo", Country = "Chile", Strength = 65f, Cup = 0 },
                new ForeignClub { Name = "Universidad de Chile", Country = "Chile", Strength = 63f, Cup = 0 },
                new ForeignClub { Name = "Palestino", Country = "Chile", Strength = 57f, Cup = 0 },
                new ForeignClub { Name = "LDU Quito", Country = "Ecuador", Strength = 67f, Cup = 0 },
                new ForeignClub { Name = "Independiente del Valle", Country = "Ecuador", Strength = 66f, Cup = 0 },
                new ForeignClub { Name = "Barcelona SC", Country = "Ecuador", Strength = 62f, Cup = 0 },
                new ForeignClub { Name = "Peñarol", Country = "Uruguay", Strength = 65f, Cup = 0 },
                new ForeignClub { Name = "Nacional", Country = "Uruguay", Strength = 65f, Cup = 0 },
                new ForeignClub { Name = "Liverpool de Montevideo", Country = "Uruguay", Strength = 57f, Cup = 0 },
                new ForeignClub { Name = "Cerro Porteño", Country = "Paraguay", Strength = 63f, Cup = 0 },
                new ForeignClub { Name = "Olimpia", Country = "Paraguay", Strength = 63f, Cup = 0 },
                new ForeignClub { Name = "Universitario", Country = "Perú", Strength = 61f, Cup = 0 },
                new ForeignClub { Name = "Alianza Lima", Country = "Perú", Strength = 60f, Cup = 0 },
                new ForeignClub { Name = "The Strongest", Country = "Bolivia", Strength = 56f, Cup = 0 },
                new ForeignClub { Name = "Bolívar", Country = "Bolivia", Strength = 56f, Cup = 0 },
                new ForeignClub { Name = "Carabobo", Country = "Venezuela", Strength = 50f, Cup = 0 },
                new ForeignClub { Name = "Cruzeiro", Country = "Brasil", Strength = 70f, Cup = 1 },
                new ForeignClub { Name = "Grêmio", Country = "Brasil", Strength = 70f, Cup = 1 },
                new ForeignClub { Name = "Corinthians", Country = "Brasil", Strength = 69f, Cup = 1 },
                new ForeignClub { Name = "Vasco da Gama", Country = "Brasil", Strength = 67f, Cup = 1 },
                new ForeignClub { Name = "Bahia", Country = "Brasil", Strength = 67f, Cup = 1 },
                new ForeignClub { Name = "Fortaleza", Country = "Brasil", Strength = 65f, Cup = 1 },
                new ForeignClub { Name = "Santa Fe", Country = "Colombia", Strength = 61f, Cup = 1 },
                new ForeignClub { Name = "Tolima", Country = "Colombia", Strength = 61f, Cup = 1 },
                new ForeignClub { Name = "Deportivo Cali", Country = "Colombia", Strength = 57f, Cup = 1 },
                new ForeignClub { Name = "Universidad Católica", Country = "Chile", Strength = 61f, Cup = 1 },
                new ForeignClub { Name = "Cobresal", Country = "Chile", Strength = 55f, Cup = 1 },
                new ForeignClub { Name = "O'Higgins", Country = "Chile", Strength = 55f, Cup = 1 },
                new ForeignClub { Name = "Emelec", Country = "Ecuador", Strength = 59f, Cup = 1 },
                new ForeignClub { Name = "Aucas", Country = "Ecuador", Strength = 54f, Cup = 1 },
                new ForeignClub { Name = "Universidad Católica del Ecuador", Country = "Ecuador", Strength = 53f, Cup = 1 },
                new ForeignClub { Name = "Defensor Sporting", Country = "Uruguay", Strength = 55f, Cup = 1 },
                new ForeignClub { Name = "Montevideo City Torque", Country = "Uruguay", Strength = 53f, Cup = 1 },
                new ForeignClub { Name = "Danubio", Country = "Uruguay", Strength = 51f, Cup = 1 },
                new ForeignClub { Name = "Guaraní", Country = "Paraguay", Strength = 55f, Cup = 1 },
                new ForeignClub { Name = "Nacional de Asunción", Country = "Paraguay", Strength = 53f, Cup = 1 },
                new ForeignClub { Name = "Sol de América", Country = "Paraguay", Strength = 50f, Cup = 1 },
                new ForeignClub { Name = "Melgar", Country = "Perú", Strength = 57f, Cup = 1 },
                new ForeignClub { Name = "Cienciano", Country = "Perú", Strength = 51f, Cup = 1 },
                new ForeignClub { Name = "Wilstermann", Country = "Bolivia", Strength = 51f, Cup = 1 },
                new ForeignClub { Name = "Blooming", Country = "Bolivia", Strength = 50f, Cup = 1 },
                new ForeignClub { Name = "Deportivo Táchira", Country = "Venezuela", Strength = 50f, Cup = 1 }
        };
    }

    /// <summary>Clubes argentinos clasificados a las copas de una temporada.</summary>
    public sealed class ContinentalSlots
    {
        /// <summary>Temporada en que se juegan las copas.</summary>
        public int Season;
        /// <summary>Clasificados a la Copa Libertadores (campeones primero, después la tabla anual).</summary>
        public List<int> Libertadores = new List<int>();
        /// <summary>Clasificados a la Copa Sudamericana.</summary>
        public List<int> Sudamericana = new List<int>();

        /// <summary>Copa a la que va un club: 1 = Libertadores, 2 = Sudamericana, 0 = ninguna.</summary>
        /// <param name="clubId">Club.</param>
        public int CupOf(int clubId) => Libertadores.Contains(clubId) ? 1 : (Sudamericana.Contains(clubId) ? 2 : 0);
    }

    /// <summary>Reparto de los cupos continentales de Argentina al cerrar una temporada.</summary>
    public static class ContinentalQualification
    {
        /// <summary>
        /// Reparte los cupos: los campeones (en orden: Apertura, Clausura, Copa Argentina) entran a la Libertadores si tienen cupo reglamentario y no
        /// están ya clasificados; el resto de la Libertadores y toda la Sudamericana salen de la tabla anual, de mejor a peor, sin repetir clubes.
        /// </summary>
        /// <param name="season">Temporada en que se juegan las copas (la siguiente a la que termina).</param>
        /// <param name="cfg">Reglas.</param>
        /// <param name="annualOrder">Clubes de Primera por la tabla anual, de mejor a peor.</param>
        /// <param name="champions">Campeones en orden (0 = sin campeón o sin dato).</param>
        /// <param name="extraEligibleChampion">Campeón de Copa Argentina aunque no juegue en Primera, o cero.</param>
        public static ContinentalSlots Compute(int season, ContinentalConfig cfg, IReadOnlyList<int> annualOrder, IReadOnlyList<int> champions, int extraEligibleChampion = 0)
        {
            var slots = new ContinentalSlots { Season = season };
            var taken = new HashSet<int>();
            foreach (int champion in champions.Where(c => c != 0 && (annualOrder.Contains(c) || c == extraEligibleChampion)))
            {
                if (slots.Libertadores.Count < cfg.LibertadoresTitleSlots && slots.Libertadores.Count < cfg.LibertadoresSlots && taken.Add(champion))
                {
                    slots.Libertadores.Add(champion);
                }
            }

            foreach (int club in annualOrder)
            {
                if (slots.Libertadores.Count >= cfg.LibertadoresSlots)
                {
                    break;
                }

                if (taken.Add(club))
                {
                    slots.Libertadores.Add(club);
                }
            }

            foreach (int club in annualOrder)
            {
                if (slots.Sudamericana.Count >= cfg.SudamericanaSlots)
                {
                    break;
                }

                if (taken.Add(club))
                {
                    slots.Sudamericana.Add(club);
                }
            }

            return slots;
        }

        /// <summary>Texto compacto para guardar los cupos (<c>L:1,2,3;S:4,5</c>).</summary>
        /// <param name="slots">Cupos.</param>
        public static string Encode(ContinentalSlots slots) =>
            "L:" + string.Join(",", slots.Libertadores.Select(i => i.ToString(CultureInfo.InvariantCulture)))
            + ";S:" + string.Join(",", slots.Sudamericana.Select(i => i.ToString(CultureInfo.InvariantCulture)));

        /// <summary>Recompone los cupos de un texto de <see cref="Encode"/> (vacío si el texto no es válido).</summary>
        /// <param name="season">Temporada.</param>
        /// <param name="text">Texto guardado.</param>
        public static ContinentalSlots Decode(int season, string text)
        {
            var slots = new ContinentalSlots { Season = season };
            foreach (string part in (text ?? string.Empty).Split(';'))
            {
                if (part.Length < 2 || part[1] != ':')
                {
                    continue;
                }

                List<int> target = part[0] == 'L' ? slots.Libertadores : (part[0] == 'S' ? slots.Sudamericana : null);
                foreach (string id in part.Substring(2).Split(','))
                {
                    if (target != null && int.TryParse(id, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                    {
                        target.Add(value);
                    }
                }
            }

            return slots;
        }
    }
}
