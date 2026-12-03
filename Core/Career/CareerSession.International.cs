using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Selección nacional: en las fechas FIFA los mejores jugadores de nacionalidad local de cada club se van convocados (no juegan con su club), vuelven cansados y a veces
    // lesionados. El estado vive en PlayerCondition.AwayDays (no se guarda) y se recompone desde OperationsState.Blobs["callups"] ("jugador|días;…") al cargar.
    public sealed partial class CareerSession
    {
        private const string CallupsKey = "callups", WindowKey = "intlwindow";

        private InternationalConfig Intl => _cfg.Career.International;

        /// <summary>Hoy es el primer día de una fecha FIFA.</summary>
        public bool IsWindowStart
        {
            get
            {
                for (int i = 0; i < Intl.WindowMonths.Length; i++)
                {
                    if (Data.Today.Month == Intl.WindowMonths[i] && Data.Today.Day == Intl.WindowStartDays[i])
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Jugadores de un club que están convocados a la selección ahora.</summary>
        /// <param name="clubId">Club.</param>
        public List<Player> CalledUp(int clubId) =>
            Data.Players.Values.Where(p => p.ClubId == clubId && Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) && c.AwayDays > 0).OrderBy(p => p.Id).ToList();

        /// <summary>Días que le quedan convocado a un jugador (0 si no lo está).</summary>
        /// <param name="playerId">Jugador.</param>
        public int AwayDaysOf(int playerId) => Data.Conditions.TryGetValue(playerId, out PlayerCondition c) ? Math.Max(0, c.AwayDays) : 0;

        private void SyncCallups() => Data.Ops.Blobs[CallupsKey] = string.Join(";", Data.Conditions.Values.Where(c => c.AwayDays > 0).OrderBy(c => c.PlayerId).Select(c => c.PlayerId.ToString(Inv) + "|" + c.AwayDays.ToString(Inv)));

        private void RestoreCallups()
        {
            foreach (PlayerCondition c in Data.Conditions.Values)
            {
                c.AwayDays = 0;
            }

            foreach (string[] f in Records(CallupsKey, 2))
            {
                if (Data.Conditions.TryGetValue(int.Parse(f[0], Inv), out PlayerCondition c))
                {
                    c.AwayDays = int.Parse(f[1], Inv);
                }
            }
        }

        /// <summary>Cada día: en el primer día de una fecha FIFA se convoca a los jugadores y, mientras dura, se descuentan los días; al volver llegan cansados y a veces lesionados.</summary>
        private void InternationalDay()
        {
            InternationalConfig ic = Intl;
            bool changed = false;
            if (IsWindowStart)
            {
                changed = CallUp();
            }
            else
            {
                changed = ReturnFromDuty();
            }

            if (changed)
            {
                SyncCallups();
            }
        }

        internal void TestInternationalDay() => InternationalDay();

        internal void TestRestoreInstructions() => RestoreInstructions();

        internal void TestRoundTripCallups()
        {
            SyncCallups();
            RestoreCallups();
        }

        private bool CallUp()
        {
            InternationalConfig ic = Intl;
            string stamp = Data.Today.Year.ToString(Inv) + "-" + Data.Today.Month.ToString(Inv);
            if (Data.Ops.Blobs.TryGetValue(WindowKey, out string last) && last == stamp)
            {
                return false; // ya se convocó en esta fecha
            }

            Data.Ops.Blobs[WindowKey] = stamp;
            bool any = false;
            foreach (Club club in Data.Clubs)
            {
                List<Player> chosen = FullRoster(club.Id).Where(p => string.Equals(p.Nationality, _cfg.Career.HomeNationality, StringComparison.OrdinalIgnoreCase)
                                                                    && !Data.Conditions[p.Id].InReserve && Data.Conditions[p.Id].InjuryDays <= 0
                                                                    && PlayerRatings.Overall(p.Attributes, p.Position) >= ic.MinOverall)
                    .OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(ic.MaxPerClub).ToList();
                foreach (Player p in chosen)
                {
                    PlayerCondition cond = Data.Conditions[p.Id];
                    cond.AwayDays = ic.WindowDays;
                    cond.Morale = Common.MathUtil.Clamp(cond.Morale + ic.CallupMorale, 0f, 100f);
                    any = true;
                }

                if (club.Id == Data.UserClubId && chosen.Count > 0)
                {
                    _inbox.Post("news.callup", string.Join(", ", chosen.Select(FullName)), Num(ic.WindowDays));
                }
            }

            return any;
        }

        private bool ReturnFromDuty()
        {
            InternationalConfig ic = Intl;
            bool changed = false;
            Common.IRandom rng = _dayRng.Fork("seleccion" + Data.Today.Ticks);
            foreach (PlayerCondition cond in Data.Conditions.Values.Where(c => c.AwayDays > 0).OrderBy(c => c.PlayerId).ToList())
            {
                cond.AwayDays--;
                changed = true;
                if (cond.AwayDays > 0)
                {
                    continue;
                }

                cond.Fitness = Math.Min(cond.Fitness, ic.ReturnFitness);
                Player p = Data.Players[cond.PlayerId];
                if (p.ClubId == Data.UserClubId && rng.NextFloat() < ic.ReturnInjuryChance)
                {
                    cond.InjuryDays = Math.Max(cond.InjuryDays, rng.NextInt(ic.InjuryDays[0], ic.InjuryDays[1] + 1));
                    _bus.Publish(new PlayerInjured { PlayerId = p.Id, Days = cond.InjuryDays });
                    _inbox.Post("news.callup_injury", p.Id.ToString(Inv), cond.InjuryDays.ToString(Inv));
                }
                else if (p.ClubId == Data.UserClubId)
                {
                    _inbox.Post("news.callup_back", p.Id.ToString(Inv));
                }
            }

            return changed;
        }
    }
}
