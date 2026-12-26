using Football.Core.Domain;

namespace Football.Core.MatchCore
{
    /// <summary>Con qué ánimo termina el partido un equipo.</summary>
    public enum EndingMood
    {
        /// <summary>Un triunfo de los que no se olvidan: sobre la hora, dado vuelta, un clásico, los penales o una eliminatoria.</summary>
        Epic,
        /// <summary>Ganó.</summary>
        Win,
        /// <summary>Lo empató sobre la hora: se festeja casi como un triunfo.</summary>
        Relief,
        /// <summary>Empató.</summary>
        Draw,
        /// <summary>Perdió, o se le escapó el triunfo sobre la hora.</summary>
        Defeat,
        /// <summary>Una derrota que duele: un clásico, sobre la hora, por penales, eliminado o goleado.</summary>
        Bitter
    }

    /// <summary>Lo que hace especial a un final.</summary>
    public enum EndingReason
    {
        /// <summary>Nada en particular.</summary>
        None,
        /// <summary>Se definió por penales.</summary>
        Shootout,
        /// <summary>El gol que lo decidió llegó sobre la hora.</summary>
        LastMinute,
        /// <summary>El que ganó lo dio vuelta.</summary>
        Comeback,
        /// <summary>Era un clásico.</summary>
        Classic,
        /// <summary>Era una eliminatoria: uno sigue y el otro queda afuera.</summary>
        Knockout,
        /// <summary>Fue una goleada.</summary>
        Rout
    }

    /// <summary>
    /// Cómo terminó un partido, para mostrarlo: quién ganó (o quién sigue, en una eliminatoria), por qué ese final es especial y con qué ánimo quedó cada equipo. Solo lee el partido
    /// ya terminado: no cambia nada ni usa el azar.
    /// </summary>
    public readonly struct MatchEnding
    {
        private MatchEnding(int winner, EndingReason reason, int lastWord)
        {
            Winner = winner;
            Reason = reason;
            LastWord = lastWord;
        }

        /// <summary>Equipo que ganó (en una eliminatoria, el que sigue), o −1 si empataron.</summary>
        public int Winner { get; }

        /// <summary>Qué tuvo de especial.</summary>
        public EndingReason Reason { get; }

        /// <summary>En un empate definido sobre la hora, el equipo que lo empató; si no, −1.</summary>
        public int LastWord { get; }

        /// <summary>Con qué ánimo terminó un equipo.</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        public EndingMood MoodOf(int team)
        {
            if (Winner < 0)
            {
                return LastWord < 0 ? EndingMood.Draw : LastWord == team ? EndingMood.Relief : EndingMood.Defeat;
            }

            if (Winner == team)
            {
                return Reason == EndingReason.None || Reason == EndingReason.Rout ? EndingMood.Win : EndingMood.Epic;
            }

            return Reason == EndingReason.None ? EndingMood.Defeat : EndingMood.Bitter;
        }

        /// <summary>Lee un partido terminado.</summary>
        /// <param name="engine">Partido.</param>
        /// <param name="knockout">Es una eliminatoria: cuenta el global de la serie y el que pierde queda afuera.</param>
        /// <param name="rivalry">Rivalidad entre los dos.</param>
        /// <returns>Cómo terminó.</returns>
        public static MatchEnding Read(MatchEngine engine, bool knockout, RivalryLevel rivalry)
        {
            EndingConfig c = engine.Config.Ending;
            int lead = engine.Teams[0].Stats.Goals - engine.Teams[1].Stats.Goals, aggregate = knockout ? lead + engine.AggregateLead : lead;
            if (engine.ShootoutDecided)
            {
                return new MatchEnding(engine.ShootoutGoals(0) > engine.ShootoutGoals(1) ? 0 : 1, EndingReason.Shootout, -1);
            }

            int winner = aggregate > 0 ? 0 : aggregate < 0 ? 1 : -1;
            bool late = Decisive(engine, knockout ? engine.AggregateLead : 0, winner, out int scorer, out int deficit);
            if (winner < 0)
            {
                return new MatchEnding(-1, late ? EndingReason.LastMinute : EndingReason.None, late ? scorer : -1);
            }

            EndingReason reason = late ? EndingReason.LastMinute
                : deficit >= c.ComebackGoals ? EndingReason.Comeback
                : rivalry >= c.ClassicFrom ? EndingReason.Classic
                : knockout ? EndingReason.Knockout
                : aggregate >= c.RoutGoals || aggregate <= -c.RoutGoals ? EndingReason.Rout
                : EndingReason.None;
            return new MatchEnding(winner, reason, -1);
        }

        /// <summary>Busca el gol que dejó el resultado como quedó: el que puso al ganador adelante para siempre, o el último que lo empató.</summary>
        /// <param name="engine">Partido.</param>
        /// <param name="lead">Ventaja con la que el equipo 0 llegó al partido.</param>
        /// <param name="winner">Quién ganó, o −1.</param>
        /// <param name="scorer">Recibe quién hizo ese gol, o −1.</param>
        /// <param name="deficit">Recibe por cuántos goles llegó a perder el que terminó ganando.</param>
        /// <returns>Ese gol fue sobre la hora.</returns>
        private static bool Decisive(MatchEngine engine, int lead, int winner, out int scorer, out int deficit)
        {
            bool late = false;
            scorer = -1;
            deficit = 0;
            for (int i = 0; i < engine.Events.Count; i++)
            {
                MatchEvent e = engine.Events[i];
                if (e.Type != MatchEventType.Goal)
                {
                    continue;
                }

                int before = lead;
                lead += e.Team == 0 ? 1 : -1;
                int own = winner == 1 ? -lead : lead, ownBefore = winner == 1 ? -before : before;
                if (winner < 0 ? lead == 0 : own > 0 && ownBefore <= 0)
                {
                    scorer = e.Team;
                    late = IsLate(engine.Config, e);
                }

                deficit = winner < 0 ? 0 : System.Math.Max(deficit, -own);
            }

            return late;
        }

        private static bool IsLate(MatchConfig config, in MatchEvent goal)
        {
            float end = goal.Half > 2 ? config.Endgame.ExtraEnd : config.Endgame.RegularEnd;
            return (goal.Half == 2 || goal.Half == 4) && goal.Minute >= end - config.Ending.LateMinutes;
        }
    }
}
