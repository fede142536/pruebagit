using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Evento que espera la respuesta del usuario, con los jugadores ya elegidos.</summary>
    public sealed class PendingEvent
    {
        /// <summary>Definición del evento.</summary>
        public EventDefinition Definition;
        /// <summary>Protagonista (<c>{PLAYER_NAME}</c>), o null.</summary>
        public Player Player1;
        /// <summary>Segundo jugador (<c>{PLAYER_2_NAME}</c>), o null.</summary>
        public Player Player2;
    }

    /// <summary>
    /// Eventos inesperados del día a día: cada día que pasa evalúa las condiciones de los eventos (días al partido, racha, caja, clima, moral, lesionados), sortea uno entre los que
    /// valen y lo deja pendiente hasta que el usuario elige una de las tres decisiones, que mueve los tres indicadores (<see cref="OperationsState"/>) y afecta a jugadores, equipo o caja.
    /// </summary>
    public sealed class CareerEventManager
    {
        private const float ScoreMin = 0f, ScoreMax = 100f;
        private const string TargetTeam = "TEAM", TargetSecond = "PLAYER2", TargetBoth = "BOTH";
        private readonly CareerSession _s;

        /// <summary>Crea el administrador de eventos de una partida.</summary>
        /// <param name="session">Partida.</param>
        public CareerEventManager(CareerSession session)
        {
            _s = session;
        }

        private OperationsState Ops => _s.Data.Ops;

        private IReadOnlyList<EventDefinition> Definitions => _s.Content.Events;

        /// <summary>Evento esperando respuesta (null si no hay).</summary>
        public PendingEvent Pending
        {
            get
            {
                if (string.IsNullOrEmpty(Ops.PendingEventId))
                {
                    return null;
                }

                EventDefinition def = Definitions.FirstOrDefault(e => e.id == Ops.PendingEventId);
                if (def == null)
                {
                    Ops.PendingEventId = string.Empty; // el evento ya no existe en los datos
                    return null;
                }

                return new PendingEvent
                {
                    Definition = def, Player1 = _s.Data.Players.TryGetValue(Ops.PendingPlayer1, out Player a) ? a : null,
                    Player2 = _s.Data.Players.TryGetValue(Ops.PendingPlayer2, out Player b) ? b : null
                };
            }
        }

        /// <summary>
        /// Intenta disparar un evento hoy: pasó el tiempo mínimo desde el último, el azar lo permite y hay alguno que cumple sus condiciones. Lo deja pendiente.
        /// </summary>
        /// <returns>Verdadero si hay un evento nuevo.</returns>
        public bool TryTrigger()
        {
            CareerConfig cc = _s.Config.Career;
            if (Definitions.Count == 0 || Pending != null || _s.Data.TournamentOnly)
            {
                return false;
            }

            if (Ops.LastEventDate != DateTime.MinValue && (_s.Data.Today - Ops.LastEventDate).TotalDays < cc.EventMinDaysBetween)
            {
                return false;
            }

            IRandom rng = _s.OpsRandom("evento");
            if (!rng.Chance(cc.EventChancePerDay))
            {
                return false;
            }

            var pool = new List<(EventDefinition Def, Player P1, Player P2)>();
            int total = 0;
            foreach (EventDefinition def in Definitions)
            {
                if (!IsEligible(def) || !TryPickPlayers(def, rng, out Player picked1, out Player picked2))
                {
                    continue;
                }

                pool.Add((def, picked1, picked2));
                total += Math.Max(1, def.weight);
            }

            if (pool.Count == 0)
            {
                return false;
            }

            int roll = rng.NextInt(0, total);
            foreach ((EventDefinition def, Player first, Player second) in pool)
            {
                roll -= Math.Max(1, def.weight);
                if (roll < 0)
                {
                    Ops.PendingEventId = def.id;
                    Ops.PendingPlayer1 = first?.Id ?? 0;
                    Ops.PendingPlayer2 = second?.Id ?? 0;
                    Ops.LastEventDate = _s.Data.Today;
                    Ops.EventLastDate[def.id] = _s.Data.Today;
                    Ops.EventCountThisSeason[def.id] = (Ops.EventCountThisSeason.TryGetValue(def.id, out int n) ? n : 0) + 1;
                    return true;
                }
            }

            return false;
        }

        /// <summary>Si el evento puede dispararse hoy: enfriamiento, máximo por temporada y condiciones.</summary>
        /// <param name="def">Evento.</param>
        public bool IsEligible(EventDefinition def)
        {
            if (def.options == null || def.options.Count == 0)
            {
                return false;
            }

            if (Ops.EventLastDate.TryGetValue(def.id, out DateTime last) && (_s.Data.Today - last).TotalDays < def.cooldownDays)
            {
                return false;
            }

            if (def.maxPerSeason > 0 && Ops.EventCountThisSeason.TryGetValue(def.id, out int count) && count >= def.maxPerSeason)
            {
                return false;
            }

            return def.conditions.All(Holds);
        }

        private bool Holds(EventCondition c)
        {
            CareerData d = _s.Data;
            Fixture next = _s.NextUserFixture();
            switch (c.KindEnum)
            {
                case EventConditionKind.DaysToMatch:
                    if (next == null) { return false; }
                    double days = (next.Date - d.Today).TotalDays;
                    return days >= c.min && days <= c.max;
                case EventConditionKind.LosingStreak: return _s.UserStreak(false) >= c.min;
                case EventConditionKind.WinningStreak: return _s.UserStreak(true) >= c.min;
                case EventConditionKind.ClubBudget:
                    float ratio = (float)d.Finances[d.UserClubId].Cash / Math.Max(1L, d.SeasonStartCash);
                    return ratio >= c.min && ratio <= c.max;
                case EventConditionKind.Weather:
                    if (next == null) { return false; }
                    return (next.Date - d.Today).TotalDays <= c.max && string.Equals(_s.ForecastOf(next).Weather.ToString(), c.value, StringComparison.OrdinalIgnoreCase);
                case EventConditionKind.TeamMorale:
                    List<Player> squad = _s.Squad(d.UserClubId);
                    float morale = squad.Count == 0 ? 50f : squad.Average(p => d.Conditions[p.Id].Morale);
                    return morale >= c.min && morale <= c.max;
                case EventConditionKind.Injuries:
                    return _s.Squad(d.UserClubId).Count(p => d.Conditions[p.Id].InjuryDays > 0) >= c.min;
                case EventConditionKind.AfterEvent:
                    if (!Ops.EventLastDate.TryGetValue(c.value ?? string.Empty, out DateTime happened))
                    {
                        return false;
                    }

                    double since = (d.Today - happened).TotalDays;
                    return since >= c.min && since <= c.max;
                case EventConditionKind.RivalMatch:
                    if (next == null) { return false; }
                    double toMatch = (next.Date - d.Today).TotalDays;
                    RivalryLevel needed = Enum.TryParse(c.value, true, out RivalryLevel level) ? level : RivalryLevel.Classic;
                    return toMatch >= c.min && toMatch <= c.max && _s.RivalryBetween(next.HomeClubId, next.AwayClubId) >= needed;
                default: return true;
            }
        }

        private bool TryPickPlayers(EventDefinition def, IRandom rng, out Player p1, out Player p2)
        {
            p1 = p2 = null;
            if (string.IsNullOrEmpty(def.player))
            {
                return true;
            }

            List<Player> candidates = Candidates(def.player);
            if (candidates.Count == 0)
            {
                return false;
            }

            p1 = candidates[rng.NextInt(0, candidates.Count)];
            if (!def.secondPlayer)
            {
                return true;
            }

            int firstId = p1.Id;
            List<Player> others = _s.Squad(_s.Data.UserClubId).Where(p => p.Id != firstId).ToList();
            if (others.Count == 0)
            {
                return false;
            }

            p2 = others[rng.NextInt(0, others.Count)];
            return true;
        }

        private List<Player> Candidates(string kind)
        {
            CareerData d = _s.Data;
            List<Player> squad = _s.Squad(d.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).ToList();
            int starters = Math.Min(squad.Count, _s.Config.Career.EventStarters);
            switch ((kind ?? string.Empty).ToUpperInvariant())
            {
                case "STARTER": return squad.Take(starters).ToList();
                case "BENCH": return squad.Skip(starters).ToList();
                case "YOUTH": return squad.Concat(_s.ReserveSquad(d.UserClubId)).Where(p => p.AgeOn(d.Today) <= _s.MaxReserveAge).ToList();
                case "LEADER": return squad.Where(p => p.Personality == PersonalityTrait.Leader).ToList();
                case "VETERAN": return squad.Where(p => p.AgeOn(d.Today) >= _s.Config.Management.RetirementAge).ToList();
                case "CAPTAIN": return squad.Take(starters).OrderByDescending(p => p.Personality == PersonalityTrait.Leader).ThenByDescending(p => p.AgeOn(d.Today)).ThenBy(p => p.Id).Take(1).ToList();
                case "TEMPERAMENTAL": return squad.Where(p => p.Personality == PersonalityTrait.Temperamental).ToList();
                case "AMBITIOUS": return squad.Where(p => p.Personality == PersonalityTrait.Ambitious).ToList();
                default: return squad;
            }
        }

        /// <summary>
        /// Resuelve el evento pendiente con la decisión elegida: mueve los indicadores y aplica los efectos sobre los jugadores (moral, energía, suspensión, lesión) y la caja.
        /// </summary>
        /// <param name="optionIndex">Posición de la decisión (desde 0).</param>
        /// <returns>La decisión aplicada, o null si no había evento o la posición no existe.</returns>
        public EventOption Resolve(int optionIndex)
        {
            PendingEvent pending = Pending;
            if (pending == null || optionIndex < 0 || optionIndex >= pending.Definition.options.Count)
            {
                return null;
            }

            EventOption option = pending.Definition.options[optionIndex];
            EventEffect e = option.effect;
            Ops.PendingEventId = string.Empty;
            Ops.PendingPlayer1 = Ops.PendingPlayer2 = 0;
            Ops.Respect = Clamp(Ops.Respect + e.respect);
            Ops.Trust = Clamp(Ops.Trust + e.trust);
            Ops.Management = Clamp(Ops.Management + e.management);
            IRandom rng = _s.OpsRandom("efecto" + pending.Definition.id);
            foreach (Player p in Affected(e, pending))
            {
                PlayerCondition c = _s.Data.Conditions[p.Id];
                c.Morale = Math.Max(0f, Math.Min(100f, c.Morale + e.morale));
                if (e.energyPercent != 0f)
                {
                    c.Fitness = Math.Max(0f, Math.Min(1f, c.Fitness * (1f + e.energyPercent / 100f)));
                }

                c.SuspendedMatches += e.suspendMatches;
                if (e.injuryRisk > 0f && rng.Chance(e.injuryRisk))
                {
                    int[] range = _s.Config.Career.EventInjuryDays;
                    c.InjuryDays = Math.Max(c.InjuryDays, rng.NextInt(range[0], range[1] + 1));
                }
            }

            if (e.budget != 0)
            {
                _s.Data.Finances[_s.Data.UserClubId].Record(_s.Data.Today, e.budget > 0 ? FinanceCategory.Prizes : FinanceCategory.Maintenance, e.budget * _s.Config.Career.OpsMoneyScale);
            }

            return option;
        }

        /// <summary>
        /// Resuelve el evento pendiente solo, con la decisión de mejor puntaje (respeto, confianza, manejo y moral suman; el riesgo de lesión,
        /// las suspensiones y el gasto restan). Es lo que usa la simulación automática para no frenarse en cada evento.
        /// </summary>
        /// <returns>La decisión aplicada, o null si no había evento pendiente.</returns>
        public EventOption AutoResolve()
        {
            PendingEvent pending = Pending;
            if (pending == null || pending.Definition.options.Count == 0)
            {
                return null;
            }

            int best = 0;
            float bestScore = float.MinValue;
            for (int i = 0; i < pending.Definition.options.Count; i++)
            {
                EventEffect e = pending.Definition.options[i].effect;
                float score = e.respect + e.trust + e.management + e.morale * 0.5f + e.energyPercent * 0.2f
                    - e.injuryRisk * 20f - e.suspendMatches * 5f + Math.Min(0L, e.budget) / 100000f + Math.Max(0L, e.budget) / 200000f;
                if (score > bestScore)
                {
                    bestScore = score;
                    best = i;
                }
            }

            return Resolve(best);
        }

        private IEnumerable<Player> Affected(EventEffect e, PendingEvent pending)
        {
            if (string.Equals(e.target, TargetTeam, StringComparison.OrdinalIgnoreCase))
            {
                return _s.Squad(_s.Data.UserClubId);
            }

            if (string.Equals(e.target, TargetBoth, StringComparison.OrdinalIgnoreCase))
            {
                return new[] { pending.Player1, pending.Player2 }.Where(x => x != null);
            }

            Player p = string.Equals(e.target, TargetSecond, StringComparison.OrdinalIgnoreCase) ? pending.Player2 : pending.Player1;
            return p == null ? Enumerable.Empty<Player>() : new[] { p };
        }

        private static float Clamp(float v) => Math.Max(ScoreMin, Math.Min(ScoreMax, v));

        /// <summary>Pistas de impacto de una decisión, para mostrar al lado de su título: nombre del indicador o efecto y signo (+1 sube, −1 baja).</summary>
        /// <param name="option">Decisión.</param>
        public static List<KeyValuePair<string, int>> Hints(EventOption option)
        {
            EventEffect e = option.effect;
            var hints = new List<KeyValuePair<string, int>>();
            void Add(string key, float value)
            {
                if (value != 0f)
                {
                    hints.Add(new KeyValuePair<string, int>(key, value > 0f ? 1 : -1));
                }
            }

            Add("respect", e.respect);
            Add("trust", e.trust);
            Add("management", e.management);
            Add("morale", e.morale);
            Add("energy", e.energyPercent);
            Add("suspension", e.suspendMatches);
            Add("injury", e.injuryRisk);
            Add("budget", e.budget);
            return hints;
        }
    }
}
