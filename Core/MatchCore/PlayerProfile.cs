using System;
using System.Globalization;
using System.Text;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>
    /// Perfil fijo de un jugador del archivo de equipos: sus atributos y potencial escritos en el archivo (D-180) en lugar de generarse a partir de la media.
    /// Si un jugador no trae perfil, se generan como siempre (<see cref="RosterFactory.FillAttributesExact"/>).
    /// </summary>
    public static class PlayerProfile
    {
        /// <summary>Lee los atributos fijos de un jugador del archivo.</summary>
        /// <param name="def">Jugador.</param>
        /// <param name="target">Conjunto a rellenar (solo se toca si el perfil es válido).</param>
        /// <returns>Verdadero si el jugador trae los 24 atributos.</returns>
        public static bool TryRead(PlayerDefinition def, AttributeSet target)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.Attrs))
            {
                return false;
            }

            string[] parts = def.Attrs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length != AttributeSet.All.Count)
            {
                return false;
            }

            var values = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out values[i]))
                {
                    return false;
                }
            }

            target.Elite = 0;
            for (int i = 0; i < values.Length; i++)
            {
                target[AttributeSet.All[i]] = (int)MathUtil.Clamp(values[i], AttributeScale.Min, AttributeScale.Max);
            }

            return true;
        }

        /// <summary>Escribe un conjunto de atributos en el formato del archivo.</summary>
        /// <param name="attributes">Atributos.</param>
        public static string Format(AttributeSet attributes)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < AttributeSet.All.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append(' ');
                }

                sb.Append(attributes[AttributeSet.All[i]].ToString(CultureInfo.InvariantCulture));
            }

            return sb.ToString();
        }

        /// <summary>
        /// Rellena los atributos de un jugador para un partido: los del archivo si los trae (corridos por la diferencia entre su media y la
        /// <paramref name="effectiveRating"/> si juega fuera de puesto) o los generados a partir de su media.
        /// </summary>
        /// <param name="def">Jugador del archivo.</param>
        /// <param name="natural">Posición natural.</param>
        /// <param name="fillRole">Puesto con el que se generan los atributos si no hay perfil.</param>
        /// <param name="effectiveRating">Media con la que juega (la del archivo menos la penalización por puesto).</param>
        /// <param name="rng">Generador fijo del jugador (solo se usa sin perfil).</param>
        /// <param name="target">Conjunto a rellenar.</param>
        public static void Fill(PlayerDefinition def, Position natural, Position fillRole, float effectiveRating, IRandom rng, AttributeSet target)
        {
            if (!TryRead(def, target))
            {
                RosterFactory.FillAttributesExact(rng, effectiveRating, fillRole, target);
                return;
            }

            int delta = (int)MathF.Round(effectiveRating - def.Rating);
            if (delta == 0)
            {
                return;
            }

            foreach (AttributeId id in AttributeSet.All)
            {
                bool irrelevantKeeperStat = natural != Position.Goalkeeper && IsKeeperAttribute(id);
                if (!irrelevantKeeperStat)
                {
                    target[id] = (int)MathUtil.Clamp(target[id] + delta, AttributeScale.Min, AttributeScale.Max);
                }
            }
        }

        /// <summary>Potencial de un jugador del archivo en la escala del cálculo de crecimiento (<see cref="PlayerRatings.Overall"/>), o −1 si no tiene.</summary>
        /// <param name="def">Jugador.</param>
        /// <param name="attributes">Sus atributos.</param>
        /// <param name="position">Su posición.</param>
        public static int GrowthPotential(PlayerDefinition def, AttributeSet attributes, Position position)
        {
            if (def == null || def.Potential <= 0)
            {
                return -1;
            }

            float shown = RosterFactory.DisplayRating(attributes, position);
            float overall = PlayerRatings.Overall(attributes, position);
            return (int)MathF.Min(AttributeScale.Max, MathF.Round(def.Potential + (overall - shown)));
        }

        private static bool IsKeeperAttribute(AttributeId id) =>
            id == AttributeId.Reflexes || id == AttributeId.Handling || id == AttributeId.GoalkeeperPositioning || id == AttributeId.Distribution;
    }
}
