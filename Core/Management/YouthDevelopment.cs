using System;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Parámetros del desarrollo de los jóvenes (viven en <c>career.json</c>).</summary>
    public sealed class DevelopmentSettings
    {
        /// <summary>Edad hasta la que el jugador se desarrolla.</summary>
        public int MaxAge;
        /// <summary>Puntos de atributo por semana en el mejor caso.</summary>
        public float PointsPerWeek;
        /// <summary>Factor por edad desde los 16 años.</summary>
        public float[] AgeFactor;
        /// <summary>Minutos semanales con los que el desarrollo es completo.</summary>
        public float FullMinutes;
        /// <summary>Desarrollo sin jugar, respecto del completo.</summary>
        public float IdleShare;
        /// <summary>Factor de moral con 0 y con 100.</summary>
        public float[] MoraleRange;
        /// <summary>Factor del entrenador con capacidad 1 y con 20.</summary>
        public float[] CoachRange;
        /// <summary>Puntos que faltan para el potencial desde los cuales se frena.</summary>
        public float SlowGap;
    }

    /// <summary>Parámetros del declive de los veteranos (viven en <c>career.json</c>).</summary>
    public sealed class DeclineSettings
    {
        /// <summary>Edad mínima de comienzo.</summary>
        public int MinAge;
        /// <summary>Años entre los que se reparte el comienzo.</summary>
        public int OnsetSpread;
        /// <summary>Puntos por semana el primer año.</summary>
        public float PointsPerWeek;
        /// <summary>Aumento por año transcurrido.</summary>
        public float Acceleration;
        /// <summary>Velocidad personal mínima y máxima.</summary>
        public float[] SpeedRange;
        /// <summary>Variación semanal al azar.</summary>
        public float WeeklyNoise;
        /// <summary>Fracción que cae en atributos físicos.</summary>
        public float PhysicalShare;
        /// <summary>Factor de los arqueros.</summary>
        public float GoalkeeperFactor;
        /// <summary>Factor de los profesionales.</summary>
        public float ProfessionalFactor;
    }

    /// <summary>
    /// Desarrollo de los jóvenes: cada semana el jugador gana una fracción de punto de atributo que depende de su edad, de los minutos que jugó
    /// (en primera o en la reserva), de su moral, del entrenador de juveniles y de lo lejos que está de su potencial (que no se ve). Los puntos
    /// se reparten casi siempre entre los atributos que componen su valoración, así que el efecto es visible en la media.
    /// </summary>
    public static class YouthDevelopment
    {
        private const float KeyShare = 0.8f;
        private const int FirstAge = 16;
        private const float Percent = 100f;
        private const float CoachScale = 19f;

        /// <summary>Puntos de atributo que gana en una semana.</summary>
        /// <param name="s">Parámetros.</param>
        /// <param name="age">Edad.</param>
        /// <param name="overall">Valoración actual.</param>
        /// <param name="potential">Potencial.</param>
        /// <param name="weekMinutes">Minutos jugados en la semana.</param>
        /// <param name="morale">Moral (0–100).</param>
        /// <param name="coachAbility">Capacidad del entrenador de juveniles (1–20).</param>
        public static float WeeklyPoints(DevelopmentSettings s, int age, float overall, int potential, float weekMinutes, float morale, int coachAbility)
        {
            if (age > s.MaxAge || overall >= potential)
            {
                return 0f;
            }

            float byAge = s.AgeFactor[Math.Max(0, Math.Min(s.AgeFactor.Length - 1, age - FirstAge))];
            float played = s.IdleShare + (1f - s.IdleShare) * MathUtil.Clamp(weekMinutes / s.FullMinutes, 0f, 1f);
            float byMorale = s.MoraleRange[0] + (s.MoraleRange[1] - s.MoraleRange[0]) * MathUtil.Clamp(morale / Percent, 0f, 1f);
            float byCoach = CoachFactor(s, coachAbility);
            float bySlow = MathUtil.Clamp((potential - overall) / s.SlowGap, 0f, 1f);
            return s.PointsPerWeek * byAge * played * byMorale * byCoach * bySlow;
        }

        /// <summary>Cuánto acelera o frena el crecimiento el entrenador de juveniles.</summary>
        /// <param name="s">Parámetros.</param>
        /// <param name="coachAbility">Capacidad (1–20).</param>
        public static float CoachFactor(DevelopmentSettings s, int coachAbility) =>
            s.CoachRange[0] + (s.CoachRange[1] - s.CoachRange[0]) * MathUtil.Clamp((coachAbility - 1) / CoachScale, 0f, 1f);

        /// <summary>
        /// Qué tan bien rinde un jugador respecto de lo que se espera de su nivel, de −1 (muy por debajo) a 1 (muy por encima). Se espera una nota de
        /// <paramref name="baseRating"/> más <paramref name="perOverall"/> por cada punto de media sobre <paramref name="pivot"/> (los mejores deben rendir más para destacarse).
        /// </summary>
        /// <param name="form">Forma actual (media móvil de sus notas, de 1 a 10).</param>
        /// <param name="overall">Media del jugador.</param>
        /// <param name="baseRating">Nota esperada de un jugador de la media pivote.</param>
        /// <param name="perOverall">Nota esperada de más por cada punto de media sobre el pivote.</param>
        /// <param name="pivot">Media pivote.</param>
        /// <param name="scale">Diferencia de nota que da el efecto completo.</param>
        public static float PerformanceIndex(float form, float overall, float baseRating, float perOverall, float pivot, float scale) =>
            MathUtil.Clamp((form - (baseRating + (overall - pivot) * perOverall)) / scale, -1f, 1f);

        /// <summary>Interpola un multiplicador según el rendimiento: <paramref name="range"/>[0] con el peor (−1) y <paramref name="range"/>[1] con el mejor (+1).</summary>
        /// <param name="range">Multiplicador con el peor y con el mejor rendimiento.</param>
        /// <param name="performance">Índice de rendimiento (−1 a 1).</param>
        public static float PerformanceFactor(float[] range, float performance) => range[0] + (range[1] - range[0]) * (performance + 1f) * 0.5f;

        private static readonly AttributeId[] Physical =
            { AttributeId.Pace, AttributeId.Acceleration, AttributeId.Stamina, AttributeId.Strength, AttributeId.Agility, AttributeId.Jumping };

        private const int HashOnset = 7;
        private const int HashSpeed = 13;
        private const int HashSteps = 1000;

        private static float Unit(int playerId, int salt) => ((playerId * 2654435761u + (uint)salt * 40503u) >> 8) % HashSteps / (float)HashSteps;

        /// <summary>Edad en la que este jugador empieza a declinar: al azar entre la edad mínima y la mínima más la dispersión, pero fija para cada jugador.</summary>
        /// <param name="s">Parámetros.</param>
        /// <param name="playerId">Jugador.</param>
        public static int OnsetAge(DeclineSettings s, int playerId) => s.MinAge + (int)(Unit(playerId, HashOnset) * s.OnsetSpread);

        /// <summary>Puntos de atributo que pierde en una semana por la edad (0 si todavía no empezó el declive).</summary>
        /// <param name="s">Parámetros.</param>
        /// <param name="playerId">Jugador (fija su comienzo y su velocidad).</param>
        /// <param name="age">Edad.</param>
        /// <param name="position">Posición.</param>
        /// <param name="professional">Es un profesional ejemplar.</param>
        /// <param name="rng">Azar semanal.</param>
        public static float WeeklyDecline(DeclineSettings s, int playerId, int age, Position position, bool professional, IRandom rng)
        {
            int years = age - OnsetAge(s, playerId);
            if (years < 0)
            {
                return 0f;
            }

            float speed = s.SpeedRange[0] + (s.SpeedRange[1] - s.SpeedRange[0]) * Unit(playerId, HashSpeed);
            float noise = 1f + (rng.NextFloat() * 2f - 1f) * s.WeeklyNoise;
            float factor = (position == Position.Goalkeeper ? s.GoalkeeperFactor : 1f) * (professional ? s.ProfessionalFactor : 1f);
            return s.PointsPerWeek * (1f + years * s.Acceleration) * speed * noise * factor;
        }

        /// <summary>Resta los puntos al acumulado y baja un atributo por cada punto entero (casi siempre físico, el resto en los de su línea).</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="cond">Su estado.</param>
        /// <param name="points">Puntos perdidos.</param>
        /// <param name="physicalShare">Fracción que cae en atributos físicos.</param>
        /// <param name="rng">Azar.</param>
        /// <returns>Cantidad de atributos que bajaron.</returns>
        public static int ApplyDecline(Player p, PlayerCondition cond, float points, float physicalShare, IRandom rng)
        {
            cond.DeclineProgress += points;
            AttributeId[] key = PlayerRatings.KeyAttributes(PlayerRatings.LineOf(p.Position));
            int lowered = 0;
            while (cond.DeclineProgress >= 1f)
            {
                cond.DeclineProgress -= 1f;
                AttributeId id = rng.NextFloat() < physicalShare ? Physical[rng.NextInt(0, Physical.Length)] : key[rng.NextInt(0, key.Length)];
                if (p.Attributes[id] > AttributeScale.Min)
                {
                    p.Attributes[id] = p.Attributes[id] - 1;
                    lowered++;
                }
            }

            return lowered;
        }

        /// <summary>Suma los puntos al acumulado del jugador y sube un atributo por cada punto entero reunido (nunca pasa del potencial).</summary>
        /// <param name="p">Jugador.</param>
        /// <param name="cond">Su estado (guarda el resto fraccionario).</param>
        /// <param name="points">Puntos ganados.</param>
        /// <param name="rng">Azar.</param>
        /// <returns>Cantidad de atributos que subieron.</returns>
        /// <param name="pool">Atributos del enfoque de entrenamiento (null si no hay).</param>
        /// <param name="poolShare">Fracción de los puntos que cae en <paramref name="pool"/>.</param>
        /// <param name="gained">Si se pasa, recibe los atributos que subieron.</param>
        /// <param name="ceilingBonus">Puntos por encima del potencial hasta los que todavía puede subir (0 para los jóvenes; un margen chico para los que rinden bien en su madurez).</param>
        public static int Apply(Player p, PlayerCondition cond, float points, IRandom rng, float ceilingBonus = 0f, AttributeId[] pool = null, float poolShare = 0f,
            System.Collections.Generic.List<AttributeId> gained = null)
        {
            cond.DevProgress += points;
            AttributeId[] key = PlayerRatings.KeyAttributes(PlayerRatings.LineOf(p.Position));
            int raised = 0;
            while (cond.DevProgress >= 1f)
            {
                cond.DevProgress -= 1f;
                if (PlayerRatings.Overall(p.Attributes, p.Position) >= p.Potential + ceilingBonus)
                {
                    cond.DevProgress = 0f;
                    break;
                }

                AttributeId id = pool != null && pool.Length > 0 && rng.NextFloat() < poolShare ? pool[rng.NextInt(0, pool.Length)]
                    : rng.NextFloat() < KeyShare ? key[rng.NextInt(0, key.Length)] : AttributeSet.All[rng.NextInt(0, AttributeSet.All.Count)];
                if (p.Attributes[id] < AttributeScale.Max)
                {
                    p.Attributes[id] = p.Attributes[id] + 1;
                    gained?.Add(id);
                    raised++;
                }
            }

            return raised;
        }
    }
}
