using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Genera equipos de prueba con atributos coherentes con su posición (arte y datos reales vendrán de la base de datos).</summary>
    public static class RosterFactory
    {
        private const float AttributeNoise = 5f;
        private const int IrrelevantKeeperAttribute = 10;
        private const int MaxFitPasses = 20;
        private const float EliteFade = 20f; // puntos por debajo del máximo a los que un jugador que se viene abajo deja de sumar sus puntos de élite

        /// <summary>Crea un equipo listo para jugar.</summary>
        /// <param name="rng">Fuente de azar.</param>
        /// <param name="name">Nombre del equipo.</param>
        /// <param name="rating">Calidad media de 1 a 100.</param>
        /// <param name="formation">Formación.</param>
        /// <param name="style">Estilo de juego.</param>
        public static MatchTeamSetup CreateTeam(IRandom rng, string name, float rating, Formation formation, TeamStyle style)
        {
            var players = new PlayerMatchView[formation.Slots.Length];
            for (int i = 0; i < players.Length; i++)
            {
                Position role = formation.Slots[i].Role;
                var view = new PlayerMatchView { Id = i + 1, Name = name + " " + (i + 1), Number = i + 1, Role = role };
                FillAttributes(rng, rating, role, view.Attributes);
                players[i] = view;
            }

            return new MatchTeamSetup { Name = name, Formation = formation, Style = style, Players = players };
        }

        /// <summary>
        /// Rellena los atributos de un jugador a partir de su media y su posición natural: los atributos propios del puesto
        /// quedan por encima de la media y los ajenos por debajo, con algo de variación individual.
        /// </summary>
        /// <param name="rng">Fuente de azar.</param>
        /// <param name="rating">Media del jugador (1..100).</param>
        /// <param name="role">Posición natural.</param>
        /// <param name="attributes">Conjunto a rellenar.</param>
        public static void FillAttributes(IRandom rng, float rating, Position role, AttributeSet attributes)
        {
            attributes.Elite = 0;
            foreach (AttributeId id in AttributeSet.All)
            {
                float value = rating + Offset(role, id) + rng.NextGaussian(0f, AttributeNoise);
                attributes[id] = (int)MathF.Round(MathUtil.Clamp(value, AttributeScale.Min, AttributeScale.Max));
            }

            if (role != Position.Goalkeeper)
            {
                attributes[AttributeId.Reflexes] = IrrelevantKeeperAttribute;
                attributes[AttributeId.Handling] = IrrelevantKeeperAttribute;
                attributes[AttributeId.GoalkeeperPositioning] = IrrelevantKeeperAttribute;
                attributes[AttributeId.Distribution] = IrrelevantKeeperAttribute;
            }
        }

        /// <summary>
        /// Como <see cref="FillAttributes"/>, pero corrige los atributos en bloque hasta que la media que se muestra (<see cref="DisplayRating"/>) coincida con la del archivo.
        /// Lo que el máximo de la escala recorta se compensa solo en los atributos del puesto, y lo que tampoco entra ahí queda en <see cref="AttributeSet.Elite"/>.
        /// Con el mismo generador (el de <see cref="PlayerCards.RandomFor"/>) el jugador sale idéntico en cada partida y en cada actualización.
        /// </summary>
        public static void FillAttributesExact(IRandom rng, float rating, Position role, AttributeSet attributes)
        {
            FillAttributes(rng, rating, role, attributes);
            IReadOnlyList<AttributeId> moved = AttributeSet.All;
            for (int pass = 0; pass < MaxFitPasses; pass++)
            {
                int delta = (int)MathF.Round(rating - DisplayRating(attributes, role));
                if (delta == 0)
                {
                    return;
                }

                bool changed = false;
                foreach (AttributeId id in moved)
                {
                    bool irrelevantKeeperStat = role != Position.Goalkeeper && (id == AttributeId.Reflexes || id == AttributeId.Handling || id == AttributeId.GoalkeeperPositioning || id == AttributeId.Distribution);
                    if (!irrelevantKeeperStat)
                    {
                        int before = attributes[id];
                        attributes[id] = (int)MathUtil.Clamp(before + delta, AttributeScale.Min, AttributeScale.Max);
                        changed |= attributes[id] != before;
                    }
                }

                if (!changed)
                {
                    attributes.Elite = Math.Max(0, delta);
                    return;
                }

                moved = PlayerRatings.KeyAttributes(PlayerRatings.LineOf(role));
            }
        }

        /// <summary>
        /// Media que se muestra al usuario: la misma escala del archivo de equipos. Los atributos propios del puesto quedan por encima de la media
        /// (ver <see cref="FillAttributes"/>), así que el promedio de esos atributos (<see cref="PlayerRatings.Overall"/>) da unos 10 puntos más que el
        /// dato del archivo; aquí se descuenta ese sesgo para que carrera, amistosos y fichas muestren el mismo número.
        /// </summary>
        /// <param name="a">Atributos.</param>
        /// <param name="role">Puesto en el que se mide.</param>
        public static float DisplayRating(AttributeSet a, Position role)
        {
            PitchLine line = PlayerRatings.LineOf(role);
            float inLine = PlayerRatings.InLine(a, line);
            float elite = a.Elite == 0 ? 0f : a.Elite * MathUtil.Clamp01(1f - (AttributeScale.Max - inLine) / EliteFade);
            return inLine - LineBias[(int)role] + elite;
        }

        /// <summary>
        /// Puntos que separan la escala del crecimiento (<see cref="PlayerRatings.Overall"/>, en la que se guarda <see cref="Player.Potential"/>) de la
        /// media que se muestra, para un puesto. Quien piense un potencial en «media que se ve» tiene que sumarlos antes de guardarlo.
        /// </summary>
        /// <param name="role">Puesto.</param>
        public static float GrowthShift(Position role) => LineBias[(int)role];

        /// <summary>Potencial de un jugador en la escala de la media que se muestra (nunca por debajo de su media).</summary>
        /// <param name="p">Jugador.</param>
        public static float ShownPotential(Player p)
        {
            float shown = DisplayRating(p.Attributes, p.Position);
            return Math.Max(shown, p.Potential - (PlayerRatings.Overall(p.Attributes, p.Position) - shown));
        }

        /// <summary>Sesgo de cada puesto, calculado una sola vez al empezar (los partidos simulados se arman en varios hilos a la vez).</summary>
        private static readonly float[] LineBias = BuildLineBias();

        private static float[] BuildLineBias()
        {
            const float Reference = 50f;
            var positions = (Position[])Enum.GetValues(typeof(Position));
            var bias = new float[positions.Max(p => (int)p) + 1];
            foreach (Position role in positions)
            {
                var probe = new AttributeSet();
                foreach (AttributeId id in AttributeSet.All)
                {
                    probe[id] = (int)MathF.Round(Reference + Offset(role, id));
                }

                bias[(int)role] = PlayerRatings.InLine(probe, PlayerRatings.LineOf(role)) - Reference;
            }

            return bias;
        }

        private static float Offset(Position role, AttributeId id)
        {
            switch (role)
            {
                case Position.Goalkeeper:
                    switch (id)
                    {
                        case AttributeId.Reflexes: return 20f;
                        case AttributeId.Handling: return 18f;
                        case AttributeId.GoalkeeperPositioning: return 18f;
                        case AttributeId.Distribution: return 10f;
                        case AttributeId.Pace: return -15f;
                        case AttributeId.Shooting:
                        case AttributeId.Finishing:
                        case AttributeId.Dribbling: return -30f;
                        default: return -5f;
                    }
                case Position.CenterBack:
                case Position.LeftBack:
                case Position.RightBack:
                    switch (id)
                    {
                        case AttributeId.Tackling: return 14f;
                        case AttributeId.Heading: return 12f;
                        case AttributeId.Positioning: return 12f;
                        case AttributeId.Strength: return 8f;
                        case AttributeId.Aggression: return 6f;
                        case AttributeId.Crossing: return role == Position.CenterBack ? -8f : 4f;
                        case AttributeId.Pace: return role == Position.CenterBack ? 0f : 6f;
                        case AttributeId.Shooting: return -12f;
                        case AttributeId.Finishing: return -18f;
                        case AttributeId.Dribbling: return -8f;
                        default: return 0f;
                    }
                case Position.DefensiveMidfielder:
                case Position.CentralMidfielder:
                case Position.AttackingMidfielder:
                case Position.LeftMidfielder:
                case Position.RightMidfielder:
                    switch (id)
                    {
                        case AttributeId.Passing: return 14f;
                        case AttributeId.Vision: return 12f;
                        case AttributeId.Stamina: return 10f;
                        case AttributeId.WorkRate: return 10f;
                        case AttributeId.Dribbling: return 4f;
                        case AttributeId.Tackling: return role == Position.DefensiveMidfielder ? 10f : 2f;
                        case AttributeId.Shooting: return role == Position.AttackingMidfielder ? 6f : -2f;
                        case AttributeId.Crossing: return role == Position.LeftMidfielder || role == Position.RightMidfielder ? 8f : 0f;
                        case AttributeId.Finishing: return -6f;
                        default: return 0f;
                    }
                default:
                    switch (id)
                    {
                        case AttributeId.Shooting: return 14f;
                        case AttributeId.Finishing: return 16f;
                        case AttributeId.Dribbling: return 10f;
                        case AttributeId.Pace: return 10f;
                        case AttributeId.Acceleration: return 8f;
                        case AttributeId.Composure: return 6f;
                        case AttributeId.Heading: return role == Position.Striker ? 8f : 0f;
                        case AttributeId.Crossing: return role == Position.Striker ? -4f : 8f;
                        case AttributeId.Tackling: return -18f;
                        case AttributeId.Positioning: return 4f;
                        default: return 0f;
                    }
            }
        }
    }
}
