using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Hasta dónde simula el avance automático de la carrera.</summary>
    public enum SimulationGoal
    {
        /// <summary>Hasta una fecha (los partidos del usuario hasta ese día se simulan; el de esa fecha queda pendiente).</summary>
        UntilDate,
        /// <summary>Hasta simular una cantidad de partidos del usuario.</summary>
        Matches,
        /// <summary>Hasta el final de la temporada en curso.</summary>
        EndOfSeason,
        /// <summary>Hasta terminar una cantidad de temporadas.</summary>
        Seasons
    }

    /// <summary>Por qué se detuvo la simulación.</summary>
    public enum SimulationStop
    {
        /// <summary>Llegó adonde se pidió.</summary>
        Reached,
        /// <summary>Apareció un evento inesperado que hay que resolver.</summary>
        Event,
        /// <summary>La directiva despidió al DT.</summary>
        Sacked,
        /// <summary>Empezó una temporada nueva y hay que elegir sponsor.</summary>
        SponsorChoice,
        /// <summary>Se alcanzó el tope de días de seguridad.</summary>
        SafetyLimit,
        /// <summary>El DT está sin club y le llegó una oferta de trabajo.</summary>
        JobOffer,
        /// <summary>Terminaron los partidos del club y empieza una pretemporada: hay que armar el plan.</summary>
        PreSeason,
        /// <summary>El club le propuso al DT renovar el contrato.</summary>
        Contract
    }

    /// <summary>Resumen de lo que pasó durante una simulación.</summary>
    public sealed class SimulationSummary
    {
        /// <summary>Motivo por el que se detuvo.</summary>
        public SimulationStop Stop;
        /// <summary>Días que pasaron.</summary>
        public int Days;
        /// <summary>Partidos del usuario simulados.</summary>
        public int Matches;
        /// <summary>Ganados, empatados y perdidos (en los partidos de liga o copa; los continentales también cuentan en <see cref="Matches"/>).</summary>
        public int Wins, Draws, Losses;
        /// <summary>Temporadas terminadas.</summary>
        public int SeasonsFinished;
        /// <summary>Eventos inesperados que se resolvieron solos durante la simulación.</summary>
        public int EventsAutoResolved;
        /// <summary>Fecha en que quedó la carrera.</summary>
        public DateTime Today;
    }

    public sealed partial class CareerSession
    {
        /// <summary>
        /// Simula los días y los partidos del usuario hasta donde se pide. Se detiene antes si hay algo que el usuario debe decidir:
        /// un evento inesperado, el despido, la elección de sponsor de una temporada nueva o (si no se pidió una temporada entera) una pretemporada que empieza. Un partido del usuario que cae justo en la
        /// fecha pedida queda sin jugar, para jugarlo en 3D.
        /// </summary>
        /// <param name="goal">Hasta dónde.</param>
        /// <param name="amount">Cantidad de partidos o de temporadas (se ignora en los otros casos).</param>
        /// <param name="date">Fecha límite para <see cref="SimulationGoal.UntilDate"/>.</param>
        /// <param name="autoResolveEvents">Si es verdadero, los eventos inesperados se resuelven solos (<see cref="CareerEventManager.AutoResolve"/>) y la simulación no se frena.</param>
        public SimulationSummary Simulate(SimulationGoal goal, int amount = 1, DateTime? date = null, bool autoResolveEvents = false)
        {
            var summary = new SimulationSummary();
            int target = Math.Max(1, amount);
            int dayLimit = MaxDaysToNextMatch * (goal == SimulationGoal.Seasons ? target : 1);
            DateTime until = date ?? Data.Today;
            var known = new HashSet<int>(_jobOffers.Select(o => o.ClubId));
            bool planning = goal == SimulationGoal.UntilDate || goal == SimulationGoal.Matches; // quien pide temporadas enteras deja el plan por defecto
            JobOffer proposed = _proposal;
            while (summary.Days < dayLimit)
            {
                PreSeasonPlan before = _pre;
                if (planning && _proposal != null && _proposal != proposed)
                {
                    summary.Stop = SimulationStop.Contract; // llegó un contrato para firmar (también si fue un día de partido)
                    break;
                }

                if (goal == SimulationGoal.UntilDate && Data.Today >= until)
                {
                    summary.Stop = SimulationStop.Reached;
                    break;
                }

                DayOutcome outcome = AdvanceDay();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    if (goal == SimulationGoal.UntilDate && Data.Today >= until)
                    {
                        summary.Stop = SimulationStop.Reached; // el partido de esa fecha se juega a mano
                        break;
                    }

                    Count(summary);
                    if (goal == SimulationGoal.Matches && summary.Matches >= target)
                    {
                        summary.Stop = SimulationStop.Reached;
                        break;
                    }

                    continue; // el mismo día: ya no hay partido pendiente
                }

                summary.Days++;
                if (outcome == DayOutcome.EventPending && autoResolveEvents)
                {
                    Events.AutoResolve();
                    summary.EventsAutoResolved++;
                }
                else if (outcome == DayOutcome.EventPending)
                {
                    summary.Stop = SimulationStop.Event;
                    break;
                }

                if (outcome == DayOutcome.ManagerSacked)
                {
                    summary.Stop = SimulationStop.Sacked;
                    break;
                }

                if (!HasClub && _jobOffers.Any(o => known.Add(o.ClubId)))
                {
                    summary.SeasonsFinished += outcome == DayOutcome.SeasonFinished ? 1 : 0;
                    summary.Stop = SimulationStop.JobOffer;
                    break;
                }

                if (outcome == DayOutcome.SeasonFinished)
                {
                    summary.SeasonsFinished++;
                    if (goal == SimulationGoal.EndOfSeason || (goal == SimulationGoal.Seasons && summary.SeasonsFinished >= target) || Data.TournamentOnly)
                    {
                        summary.Stop = SimulationStop.Reached;
                        break;
                    }

                    if (Sponsors.NeedsChoice)
                    {
                        summary.Stop = SimulationStop.SponsorChoice;
                        break;
                    }
                }

                if (planning && PreSeasonActive && _pre != before)
                {
                    summary.Stop = SimulationStop.PreSeason; // cada semana que pasa es una menos para elegir
                    break;
                }
            }

            if (summary.Days >= dayLimit && summary.Stop != SimulationStop.PreSeason && summary.Stop != SimulationStop.Contract)
            {
                summary.Stop = SimulationStop.SafetyLimit;
            }

            summary.Today = Data.Today;
            return summary;
        }

        /// <summary>Sin club: deja pasar los días hasta que llegue una oferta nueva o se cumpla el plazo.</summary>
        /// <param name="days">Días como máximo; 0 = hasta que llame alguien.</param>
        /// <returns>Qué pasó (<see cref="SimulationStop.JobOffer"/> si llegó una oferta).</returns>
        public SimulationSummary WaitForOffer(int days = 0) => Simulate(SimulationGoal.UntilDate, 1, Data.Today.AddDays(days > 0 ? days : MarketCfg.WaitMaxDays + 7));

        private void Count(SimulationSummary summary)
        {
            Fixture f = PendingUserFixture;
            SimulateUserMatch();
            summary.Matches++;
            if (f != null && Involves(f, Data.UserClubId) && f.HomeGoals.HasValue && f.AwayGoals.HasValue)
            {
                int mine = f.HomeClubId == Data.UserClubId ? f.HomeGoals.Value : f.AwayGoals.Value;
                int theirs = f.HomeClubId == Data.UserClubId ? f.AwayGoals.Value : f.HomeGoals.Value;
                if (mine > theirs)
                {
                    summary.Wins++;
                }
                else if (mine == theirs)
                {
                    summary.Draws++;
                }
                else
                {
                    summary.Losses++;
                }
            }
        }
    }
}
