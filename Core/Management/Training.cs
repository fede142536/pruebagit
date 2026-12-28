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
        public float[] InjuryChance = { 0.0015f, 0.004f, 0.008f };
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
        public float IndividualPointsPerWeek = 0.18f;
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
        /// <summary>Puntos de atributo por semana que deja el trabajo de todo el plantel, a cualquier edad, con intensidad normal.</summary>
        public float WorkPointsPerWeek = 0.12f;
        /// <summary>Edades hasta las que vale cada parte de <see cref="WorkShare"/>; pasada la última, el trabajo ya no suma.</summary>
        public int[] WorkAges = { 24, 29, 33 };
        /// <summary>Parte de esos puntos por tramo de edad (los jóvenes, además, crecen por su cuenta).</summary>
        public float[] WorkShare = { 0.6f, 0.8f, 0.5f };
        /// <summary>Puntos de media que se puede pasar del potencial con el trabajo del plantel.</summary>
        public int WorkCeiling = 2;
        /// <summary>Puesta a punto: cuánto sube por semana lo que se trabaja, de 0 a 1, según la intensidad.</summary>
        public float[] DrillGain = { 0.17f, 0.33f, 0.5f };
        /// <summary>Cuánto baja por semana lo que se deja de trabajar.</summary>
        public float DrillFade = 0.2f;
        /// <summary>Nivel de todos los grupos con el enfoque Equilibrado, que es también el de los rivales: con ese nivel no se suma ni se resta.</summary>
        public float DrillBalanced = 0.35f;
        /// <summary>Puntos de atributo en el partido entre la puesta a punto nula y la completa: físico, técnico, ataque y defensa.</summary>
        public int[] DrillBonus = { 4, 6, 6, 6 };
    }

    /// <summary>Una mejora que dejó la semana de entrenamiento.</summary>
    public struct TrainingGain
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Atributo que subió un punto.</summary>
        public AttributeId Attribute;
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
        /// <summary>Enfoque que manda esta semana sobre el del plan (la pretemporada); null = el del plan. No se guarda.</summary>
        public TrainingFocus? WeekFocus;
        /// <summary>Intensidad que acompaña a <see cref="WeekFocus"/>.</summary>
        public TrainingIntensity WeekIntensity = TrainingIntensity.Normal;
        /// <summary>Enfoque con el que se entrena esta semana.</summary>
        public TrainingFocus FocusNow => WeekFocus ?? Focus;
        /// <summary>Intensidad con la que se entrena esta semana.</summary>
        public TrainingIntensity IntensityNow => WeekFocus.HasValue ? WeekIntensity : Intensity;
        /// <summary>Entrenamientos individuales por jugador.</summary>
        public readonly Dictionary<int, IndividualTraining> Individual = new Dictionary<int, IndividualTraining>();
        /// <summary>Grupos que se ponen a punto, en el orden de <see cref="Drill"/>.</summary>
        public static readonly TrainingFocus[] Groups = { TrainingFocus.Physical, TrainingFocus.Technical, TrainingFocus.Attacking, TrainingFocus.Defending };
        /// <summary>Puesta a punto de cada grupo por encima (o por debajo) del nivel equilibrado: sube con las semanas de enfoque y se pierde al cambiarlo.</summary>
        public readonly float[] Drill = new float[4];
        /// <summary>Lo que mejoró el plantel en la última semana.</summary>
        public readonly List<TrainingGain> LastGains = new List<TrainingGain>();
        /// <summary>Puntos de atributo que ganó cada jugador en la temporada.</summary>
        public readonly Dictionary<int, int> SeasonGains = new Dictionary<int, int>();
        /// <summary>Lesionados en la última semana de entrenamiento.</summary>
        public int LastInjuries;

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

        private static readonly AttributeId[] KeeperTechnique = { AttributeId.Distribution, AttributeId.Handling, AttributeId.Passing };
        private static readonly AttributeId[] KeeperDefence = { AttributeId.Reflexes, AttributeId.Handling, AttributeId.GoalkeeperPositioning, AttributeId.Decisions };

        /// <summary>Atributos que trabaja un jugador con un enfoque: los del enfoque, o los de su puesto si es arquero (null si no tiene).</summary>
        /// <param name="focus">Enfoque.</param>
        /// <param name="position">Puesto del jugador.</param>
        public static AttributeId[] PoolFor(TrainingFocus focus, Position position)
        {
            if (position != Position.Goalkeeper || focus == TrainingFocus.Physical)
            {
                return PoolOf(focus);
            }

            return focus == TrainingFocus.Technical ? KeeperTechnique : focus == TrainingFocus.Defending || focus == TrainingFocus.Attacking ? KeeperDefence : null;
        }

        /// <summary>Pasa una semana de puesta a punto: sube lo que se trabaja y baja lo demás.</summary>
        /// <param name="cfg">Parámetros.</param>
        public void DrillWeek(TrainingConfig cfg)
        {
            for (int g = 0; g < Groups.Length; g++)
            {
                float target = FocusNow == Groups[g] ? 1f - cfg.DrillBalanced : FocusNow == TrainingFocus.Balanced ? 0f : -cfg.DrillBalanced;
                Drill[g] += Math.Max(-cfg.DrillFade, Math.Min(cfg.DrillGain[(int)IntensityNow], target - Drill[g]));
            }
        }

        /// <summary>Puesta a punto de un grupo, de 0 (abandonado) a 1 (a pleno).</summary>
        /// <param name="group">Lugar en <see cref="Groups"/>.</param>
        /// <param name="cfg">Parámetros.</param>
        public float DrillLevel(int group, TrainingConfig cfg) => Math.Max(0f, Math.Min(1f, cfg.DrillBalanced + Drill[group]));

        /// <summary>Puntos que suma o resta en el partido la puesta a punto de un grupo.</summary>
        /// <param name="group">Lugar en <see cref="Groups"/>.</param>
        /// <param name="cfg">Parámetros.</param>
        public int DrillPoints(int group, TrainingConfig cfg) => (int)Math.Round(Drill[group] * cfg.DrillBonus[group]);

        /// <summary>Lleva la puesta a punto a un jugador que sale a la cancha (si dos grupos trabajan el mismo atributo, cuenta el mejor).</summary>
        /// <param name="view">Jugador del partido.</param>
        /// <param name="cfg">Parámetros.</param>
        public void ApplyDrill(PlayerMatchView view, TrainingConfig cfg)
        {
            var bonus = new Dictionary<AttributeId, int>();
            for (int g = 0; g < Groups.Length; g++)
            {
                int points = DrillPoints(g, cfg);
                foreach (AttributeId id in PoolFor(Groups[g], view.Role))
                {
                    bonus[id] = bonus.TryGetValue(id, out int old) ? Math.Max(old, points) : points;
                }
            }

            foreach (KeyValuePair<AttributeId, int> b in bonus)
            {
                view.Attributes[b.Key] = Math.Max(AttributeScale.Min, Math.Min(AttributeScale.Max, view.Attributes[b.Key] + b.Value));
            }
        }

        /// <summary>Anota un punto ganado.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="attribute">Atributo.</param>
        public void Record(int playerId, AttributeId attribute)
        {
            LastGains.Add(new TrainingGain { PlayerId = playerId, Attribute = attribute });
            SeasonGains[playerId] = (SeasonGains.TryGetValue(playerId, out int before) ? before : 0) + 1;
        }

        /// <summary>Multiplicador del progreso de los jugadores con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float GrowthScale(TrainingConfig cfg) =>
            cfg.GrowthScale[(int)IntensityNow] * (FocusNow == TrainingFocus.Recovery ? cfg.RecoveryFocusGrowth : 1f);

        /// <summary>Multiplicador de la recuperación física diaria con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float RecoveryScale(TrainingConfig cfg) =>
            cfg.RecoveryScale[(int)IntensityNow] * (FocusNow == TrainingFocus.Recovery ? cfg.RecoveryFocusRest : 1f);

        /// <summary>Probabilidad semanal de lesionarse entrenando con este plan.</summary>
        /// <param name="cfg">Parámetros.</param>
        public float InjuryChance(TrainingConfig cfg) =>
            cfg.InjuryChance[(int)IntensityNow] * (FocusNow == TrainingFocus.Recovery ? cfg.RecoveryFocusInjury : 1f);

        /// <summary>
        /// Texto para guardar el plan (<c>enfoque|intensidad|jugador:atributo:progreso,…|puesta a punto,…|jugador:atributo,…|jugador:puntos,…|lesionados</c>;
        /// las partidas viejas traen solo los tres primeros).
        /// </summary>
        public string Encode()
        {
            var parts = new List<string>();
            foreach (KeyValuePair<int, IndividualTraining> entry in Individual)
            {
                parts.Add(entry.Key.ToString(Inv) + ":" + ((int)entry.Value.Attribute).ToString(Inv) + ":" + entry.Value.Progress.ToString("R", Inv));
            }

            var drill = new List<string>();
            foreach (float level in Drill)
            {
                drill.Add(level.ToString("R", Inv));
            }

            var gains = new List<string>();
            foreach (TrainingGain g in LastGains)
            {
                gains.Add(g.PlayerId.ToString(Inv) + ":" + ((int)g.Attribute).ToString(Inv));
            }

            var season = new List<string>();
            foreach (KeyValuePair<int, int> g in SeasonGains)
            {
                season.Add(g.Key.ToString(Inv) + ":" + g.Value.ToString(Inv));
            }

            return string.Join("|", ((int)Focus).ToString(Inv), ((int)Intensity).ToString(Inv), string.Join(",", parts), string.Join(",", drill),
                string.Join(",", gains), string.Join(",", season), LastInjuries.ToString(Inv));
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

            plan.DecodeReport(f);
            return plan;
        }

        private void DecodeReport(string[] f)
        {
            string[] Items(int at) => at < f.Length ? f[at].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries) : Array.Empty<string>();
            string[] levels = Items(3);
            for (int g = 0; g < Drill.Length && g < levels.Length; g++)
            {
                Drill[g] = float.TryParse(levels[g], NumberStyles.Float, Inv, out float level) ? Math.Max(-1f, Math.Min(1f, level)) : 0f;
            }

            foreach ((int player, int value) in Pairs(Items(4)))
            {
                if (Enum.IsDefined(typeof(AttributeId), value))
                {
                    LastGains.Add(new TrainingGain { PlayerId = player, Attribute = (AttributeId)value });
                }
            }

            foreach ((int player, int value) in Pairs(Items(5)))
            {
                SeasonGains[player] = value;
            }

            LastInjuries = f.Length > 6 && int.TryParse(f[6], NumberStyles.Integer, Inv, out int hurt) ? hurt : 0;
        }

        private static IEnumerable<(int First, int Second)> Pairs(string[] items)
        {
            foreach (string item in items)
            {
                string[] p = item.Split(':');
                if (p.Length == 2 && int.TryParse(p[0], NumberStyles.Integer, Inv, out int first) && int.TryParse(p[1], NumberStyles.Integer, Inv, out int second))
                {
                    yield return (first, second);
                }
            }
        }
    }
}
