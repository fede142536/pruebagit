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
        /// Reparte los cupos: los campeones (en orden: Apertura, Clausura, Copa Argentina) entran a la Libertadores si juegan en Primera y no
        /// están ya clasificados; el resto de la Libertadores y toda la Sudamericana salen de la tabla anual, de mejor a peor, sin repetir clubes.
        /// </summary>
        /// <param name="season">Temporada en que se juegan las copas (la siguiente a la que termina).</param>
        /// <param name="cfg">Reglas.</param>
        /// <param name="annualOrder">Clubes de Primera por la tabla anual, de mejor a peor.</param>
        /// <param name="champions">Campeones en orden (0 = sin campeón o sin dato).</param>
        public static ContinentalSlots Compute(int season, ContinentalConfig cfg, IReadOnlyList<int> annualOrder, IReadOnlyList<int> champions)
        {
            var slots = new ContinentalSlots { Season = season };
            var taken = new HashSet<int>();
            foreach (int champion in champions.Where(c => c != 0 && annualOrder.Contains(c)))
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
