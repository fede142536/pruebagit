using System;
using System.Collections.Generic;
using System.Globalization;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>En qué se centra el entrenamiento de la semana (sube sobre todo los atributos de ese grupo).</summary>
    public enum TrainingFocus
    {
        /// <summary>Equilibrado: todo parejo.</summary>
        Balanced,
        /// <summary>Físico: velocidad, aceleración, resistencia, fuerza, agilidad y salto.</summary>
        Physical,
        /// <summary>Técnico: pase, regate, control, centros y remate.</summary>
        Technical,
        /// <summary>Ataque: definición, remate, regate, visión y sangre fría.</summary>
        Attacking,
        /// <summary>Defensa: entradas, colocación, juego aéreo, fuerza y decisiones.</summary>
        Defending,
        /// <summary>Recuperación: descansa mejor y se lesiona menos, pero se progresa poco.</summary>
        Recovery
    }

    /// <summary>Intensidad del entrenamiento: más intensidad, más progreso, menos descanso y más riesgo de lesión.</summary>
    public enum TrainingIntensity
    {
        /// <summary>Suave.</summary>
        Light,
        /// <summary>Normal.</summary>
        Normal,
        /// <summary>Fuerte.</summary>
        Hard
    }

    /// <summary>Parámetros del entrenamiento (viven en <c>career.json</c>); los arreglos van en el orden Suave, Normal, Fuerte.</summary>
    [Serializable]
    public sealed class TrainingConfig
    {
        /// <summary>Multiplicador del progreso semanal de los jugadores según la intensidad.</summary>
        public float[] GrowthScale = { 0.75f, 1f, 1.3f };
        /// <summary>Multiplicador de la recuperación física diaria según la intensidad.</summary>
        public float[] RecoveryScale = { 1.3f, 1f, 0.7f };
        /// <summary>Probabilidad semanal de que un jugador se lesione entrenando, según la intensidad.</summary>
        public float[] InjuryChance = { 0.002f, 0.006f, 0.015f };
        /// <summary>Cambio semanal de moral del plantel según la intensidad (el trabajo duro desgasta; el suave alivia).</summary>
        public float[] WeeklyMorale = { 0.4f, 0f, -0.8f };
        /// <summary>Fracción de los puntos que cae en los atributos del enfoque (el resto, donde cae normalmente).</summary>
        public float PoolShare = 0.6f;
        /// <summary>Multiplicador del progreso con el enfoque Recuperación.</summary>
        public float RecoveryFocusGrowth = 0.6f;
        /// <summary>Multiplicador de la recuperación física con el enfoque Recuperación.</summary>
        public float RecoveryFocusRest = 1.35f;
        /// <summary>Multiplicador del riesgo de lesión con el enfoque Recuperación.</summary>
        public float RecoveryFocusInjury = 0.5f;
        /// <summary>Días de baja de una lesión de entrenamiento (mínimo y máximo).</summary>
        public int[] InjuryDays = { 3, 14 };
        /// <summary>Cuántos jugadores pueden tener un entrenamiento individual a la vez.</summary>
        public int IndividualSlots = 5;
        /// <summary>Puntos por semana del entrenamiento individual (sobre un atributo elegido).</summary>
        public float IndividualPointsPerWeek = 0.14f;
        /// <summary>Edad máxima para el entrenamiento individual.</summary>
        public int IndividualMaxAge = 31;
        /// <summary>Edad desde la que el entrenamiento individual rinde cada año menos.</summary>
        public int IndividualSlowAge = 21;
        /// <summary>Pérdida de rendimiento del individual por cada año sobre la edad de arranque.</summary>
        public float IndividualAgeDrop = 0.05f;
        /// <summary>Rendimiento mínimo del individual por la edad.</summary>
        public float IndividualMinShare = 0.3f;
        /// <summary>Puntos de media que puede pasar del potencial un jugador con entrenamiento individual.</summary>
        public int IndividualCeiling = 2;
    }

    /// <summary>Entrenamiento individual de un jugador: el atributo en que trabaja y lo que lleva acumulado.</summary>
    public sealed class IndividualTraining
    {
        /// <summary>Atributo en que trabaja.</summary>
        public AttributeId Attribute;
        /// <summary>Fracción de punto acumulada.</summary>
        public float Progress;
    }

    /// <summary>Plan de entrenamiento del club del usuario: enfoque, intensidad y entrenamientos individuales.</summary>
    public sealed class TrainingPlan
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Enfoque de la semana.</summary>
        public TrainingFocus Focus = TrainingFocus.Balanced;
        /// <summary>Intensidad.</summary>
        public TrainingIntensity Intensity = TrainingIntensity.Normal;
        /// <summary>Entrenamientos individuales por jugador.</summary>
        public readonly Dictionary<int, IndividualTraining> Individual = new Dictionary<int, IndividualTraining>();

        /// <summary>Atributos que sube con prioridad cada enfoque (null si no tiene).</summary>
        /// <param name="focus">Enfoque.</param>
        public static AttributeId[] PoolOf(TrainingFocus focus)
        {
            switch (focus)
            {
                case TrainingFocus.Physical: return new[] { AttributeId.Pace, AttributeId.Acceleration, AttributeId.Stamina, AttributeId.Strength, AttributeId.Agility, AttributeId.Jumping };
                case TrainingFocus.Technical: return new[] { AttributeId.Passing, AttributeId.Dribbling, AttributeId.FirstTouch, AttributeId.Crossing, AttributeId.Shooting };
                case TrainingFocus.Attacking: return new[] { AttributeId.Finishing, AttributeId.Shooting, AttributeId.Dribbling, AttributeId.Vision, AttributeId.Composure };
                case TrainingFocus.Defending: return new[] { AttributeId.Tackling, AttributeId.Positioning, AttributeId.Heading, AttributeId.Strength, AttributeId.Decisions };
                default: return null;
            }
        }

        /// <summary>Multiplicador del progreso de los jugadores con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float GrowthScale(TrainingConfig cfg) =>
            cfg.GrowthScale[(int)Intensity] * (Focus == TrainingFocus.Recovery ? cfg.RecoveryFocusGrowth : 1f);

        /// <summary>Multiplicador de la recuperación física diaria con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float RecoveryScale(TrainingConfig cfg) =>
            cfg.RecoveryScale[(int)Intensity] * (Focus == TrainingFocus.Recovery ? cfg.RecoveryFocusRest : 1f);

        /// <summary>Probabilidad semanal de lesionarse entrenando con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float InjuryChance(TrainingConfig cfg) =>
            cfg.InjuryChance[(int)Intensity] * (Focus == TrainingFocus.Recovery ? cfg.RecoveryFocusInjury : 1f);

        /// <summary>Texto para guardar el plan (<c>enfoque|intensidad|jugador:atributo:progreso,…</c>).</summary>
        public string Encode()
        {
            var parts = new List<string>();
            foreach (KeyValuePair<int, IndividualTraining> entry in Individual)
            {
                parts.Add(entry.Key.ToString(Inv) + ":" + ((int)entry.Value.Attribute).ToString(Inv) + ":" + entry.Value.Progress.ToString("R", Inv));
            }

            return ((int)Focus).ToString(Inv) + "|" + ((int)Intensity).ToString(Inv) + "|" + string.Join(",", parts);
        }

        /// <summary>Plan guardado (un texto vacío o dañado da el plan por defecto).</summary>
        /// <param name="text">Texto de <see cref="Encode"/>.</param>
        public static TrainingPlan Decode(string text)
        {
            var plan = new TrainingPlan();
            string[] f = (text ?? string.Empty).Split('|');
            if (f.Length < 3 || !int.TryParse(f[0], NumberStyles.Integer, Inv, out int focus) || !int.TryParse(f[1], NumberStyles.Integer, Inv, out int intensity))
            {
                return plan;
            }

            plan.Focus = Enum.IsDefined(typeof(TrainingFocus), focus) ? (TrainingFocus)focus : TrainingFocus.Balanced;
            plan.Intensity = Enum.IsDefined(typeof(TrainingIntensity), intensity) ? (TrainingIntensity)intensity : TrainingIntensity.Normal;
            foreach (string item in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] p = item.Split(':');
                if (p.Length == 3 && int.TryParse(p[0], NumberStyles.Integer, Inv, out int player) && int.TryParse(p[1], NumberStyles.Integer, Inv, out int attribute)
                    && float.TryParse(p[2], NumberStyles.Float, Inv, out float progress) && Enum.IsDefined(typeof(AttributeId), attribute))
                {
                    plan.Individual[player] = new IndividualTraining { Attribute = (AttributeId)attribute, Progress = progress };
                }
            }

            return plan;
        }
    }
}
