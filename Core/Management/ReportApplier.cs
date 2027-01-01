using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>
    /// Aplica un <see cref="MatchReport"/> a la carrera: forma, moral, estado físico, minutos, lesiones (con días de baja
    /// según el departamento médico) y sanciones (roja o amarillas acumuladas). Avisa por el bus de lesiones y sanciones.
    /// </summary>
    public sealed class ReportApplier
    {
        private readonly ManagementConfig _config;
        private readonly EventBus _bus;

        /// <summary>Crea el aplicador.</summary>
        public ReportApplier(ManagementConfig config, EventBus bus)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        /// <summary>Aplica el informe al plantel de un equipo del partido.</summary>
        /// <param name="report">Informe.</param>
        /// <param name="side">0 local, 1 visitante.</param>
        /// <param name="squad">Estado de todos los jugadores del club (por id), incluidos los que no jugaron.</param>
        /// <param name="medicalLevel">Nivel del departamento médico (1–5).</param>
        /// <param name="rng">Azar (días de baja).</param>
        /// <param name="friendly">Partido no oficial: cansa y puede lesionar, pesa menos en la forma y la moral, y no cuenta para minutos, promesas ni tarjetas.</param>
        public void Apply(MatchReport report, int side, IDictionary<int, PlayerCondition> squad, int medicalLevel, IRandom rng, bool friendly = false)
        {
            ManagementConfig c = _config;
            TeamReport team = report.Teams[side];
            int goalsFor = team.Goals, goalsAgainst = report.Teams[1 - side].Goals;
            int result = goalsFor > goalsAgainst ? 0 : goalsFor == goalsAgainst ? 1 : 2;
            float weight = friendly ? c.FriendlyWeight : 1f;
            var played = new HashSet<int>();
            foreach (PlayerReport p in team.Players)
            {
                if (!squad.TryGetValue(p.PlayerId, out PlayerCondition cond))
                {
                    continue;
                }

                played.Add(p.PlayerId);
                if (!friendly)
                {
                    cond.Debuted = true; // el canterano que pisa la cancha en primera ya puede bajar a la reserva
                    cond.SeasonMinutes += p.Minutes;
                    cond.MinutesSincePromise += p.Minutes;
                }

                cond.Fitness = Math.Max(0f, Math.Min(cond.Fitness, p.StaminaLeft) - c.MatchWearPer90 * MathUtil.Clamp01(p.Minutes / 90f));
                if (p.Rating > 0f)
                {
                    float sample = MathUtil.Clamp01(p.Minutes / 60f);
                    cond.Form += weight * sample * c.FormSmoothing * (p.Rating - cond.Form);
                    cond.Morale += weight * c.RatingMorale * (p.Rating - 6f);
                }

                cond.Morale += weight * c.ResultMorale[result];
                cond.Morale = MathUtil.Clamp(cond.Morale, 0f, 100f);
                if (p.Stats.Injured)
                {
                    float saving = 1f - c.MedicalLevelSaving * (Math.Max(1, medicalLevel) - 1);
                    cond.InjuryDays = (int)Math.Ceiling(rng.NextInt(c.InjuryDays[0], c.InjuryDays[1] + 1) * saving);
                    _bus.Publish(new PlayerInjured { PlayerId = p.PlayerId, Days = cond.InjuryDays });
                }

                if (friendly)
                {
                    continue; // las tarjetas de un amistoso no se arrastran al campeonato
                }

                if (p.Stats.Reds > 0)
                {
                    int ban = p.Stats.Yellows >= 2 ? c.SecondYellowBan : c.RedCardBan; // la doble amarilla no suma a la cuenta de las cinco
                    cond.SuspendedMatches += ban;
                    _bus.Publish(new PlayerSuspended { PlayerId = p.PlayerId, Matches = ban });
                }
                else if (p.Stats.Yellows > 0 && (cond.AccumulatedYellows += p.Stats.Yellows) >= c.YellowLimit)
                {
                    cond.AccumulatedYellows -= c.YellowLimit;
                    cond.SuspendedMatches += 1;
                    _bus.Publish(new PlayerSuspended { PlayerId = p.PlayerId, Matches = 1 });
                }
                else if (p.Stats.Yellows > 0 && cond.AccumulatedYellows == c.YellowLimit - 1)
                {
                    _bus.Publish(new PlayerOneYellowAway { PlayerId = p.PlayerId, Yellows = cond.AccumulatedYellows });
                }
            }

            if (friendly)
            {
                return; // tampoco sirve para cumplir una fecha de sanción
            }

            foreach (PlayerCondition cond in squad.Values)
            {
                cond.TeamMatchesSincePromise++;
                if (!played.Contains(cond.PlayerId) && cond.SuspendedMatches > 0)
                {
                    cond.SuspendedMatches--; // cumplió una fecha de sanción
                }
            }
        }

        /// <summary>Un día de descanso: recupera estado físico y descuenta días de lesión.</summary>
        /// <param name="squad">Estados de los jugadores.</param>
        /// <param name="fitnessScale">Multiplicador de la recuperación física (el entrenamiento la acelera o la frena).</param>
        /// <param name="ageOf">Edad de un jugador por su id (los veteranos tardan más); null = a todos igual.</param>
        public void RestDay(IEnumerable<PlayerCondition> squad, float fitnessScale = 1f, Func<int, int> ageOf = null)
        {
            foreach (PlayerCondition cond in squad)
            {
                if (cond.Fitness < 1f)
                {
                    float gain = Math.Max(_config.FitnessRecoveryLeast, _config.FitnessRecoveryPerDay * (1f - cond.Fitness));
                    cond.Fitness = Math.Min(1f, cond.Fitness + gain * fitnessScale * (ageOf == null ? 1f : _config.AgeRecovery(ageOf(cond.PlayerId))));
                }


                if (cond.InjuryDays > 0)
                {
                    cond.InjuryDays--;
                }
            }
        }
    }
}
