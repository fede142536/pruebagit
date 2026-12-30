using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Selecciones: en las fechas FIFA cada una arma su lista con los mejores de la liga que además juegan en su club; no están disponibles esos días, vuelven cansados y a veces
    // lesionados. El estado vive en PlayerCondition.AwayDays (no se guarda) y se recompone desde OperationsState.Blobs["callups"] ("jugador|días;…") al cargar.
    public sealed partial class CareerSession
    {
        private const string CallupsKey = "callups", WindowKey = "intlwindow";
        private const float MatchMinutes = 90f, NormalForm = 6f;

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

        internal void TestSavePending() => SyncPending();

        internal void TestLoadPending() => RestorePending();

        private bool CallUp()
        {
            InternationalConfig ic = Intl;
            string stamp = Data.Today.Year.ToString(Inv) + "-" + Data.Today.Month.ToString(Inv);
            if (Data.Ops.Blobs.TryGetValue(WindowKey, out string last) && last == stamp)
            {
                return false; // ya se convocó en esta fecha
            }

            Data.Ops.Blobs[WindowKey] = stamp;
            var perClub = new Dictionary<int, int>();
            List<Player> chosen = LocalSquad(perClub);
            foreach (string nation in ic.OtherNations)
            {
                chosen.AddRange(Pick(Candidates(nation, ic.OtherMinOverall), ic.OtherNationPlayers, perClub));
            }

            foreach (Player p in chosen)
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                cond.AwayDays = ic.WindowDays;
                cond.Morale = Common.MathUtil.Clamp(cond.Morale + ic.CallupMorale, 0f, 100f);
            }

            List<Player> mine = chosen.Where(p => p.ClubId == Data.UserClubId).ToList();
            if (mine.Count > 0)
            {
                _inbox.Post("news.callup", string.Join(", ", mine.Select(p => FullName(p) + (IsLocal(p) ? string.Empty : " (" + p.Nationality + ")"))), Num(ic.WindowDays));
            }

            return chosen.Count > 0;
        }

        private bool IsLocal(Player p) => string.Equals(p.Nationality, _cfg.Career.HomeNationality, StringComparison.OrdinalIgnoreCase);

        // La lista local tiene lugares por línea: si no, se irían todos volantes.
        private List<Player> LocalSquad(Dictionary<int, int> perClub)
        {
            List<Player> all = Candidates(_cfg.Career.HomeNationality, Intl.MinOverall);
            var squad = new List<Player>();
            for (int line = 0; line < Intl.SquadByLine.Length; line++)
            {
                squad.AddRange(Pick(all.Where(p => (int)PlayerRatings.LineOf(p.Position) == line).ToList(), Intl.SquadByLine[line], perClub));
            }

            return squad;
        }

        private List<Player> Pick(List<Player> candidates, int places, Dictionary<int, int> perClub)
        {
            var picked = new List<Player>();
            foreach (Player p in candidates)
            {
                perClub.TryGetValue(p.ClubId.Value, out int gone);
                if (picked.Count >= places || gone >= Intl.MaxPerClub)
                {
                    continue;
                }

                perClub[p.ClubId.Value] = gone + 1;
                picked.Add(p);
            }

            return picked;
        }

        // Los que se pueden convocar de una nacionalidad, del mejor al peor: titulares de su club, sanos y con nivel. Cuentan la media, la forma y cuánto juegan.
        private List<Player> Candidates(string nation, int minOverall)
        {
            InternationalConfig ic = Intl;
            Dictionary<int, int> played = Data.Clubs.ToDictionary(c => c.Id, c => SeasonFixtures().Count(f => f.IsPlayed && Involves(f, c.Id)));
            return Data.Players.Values
                .Where(p => p.ClubId > 0 && string.Equals(p.Nationality, nation, StringComparison.OrdinalIgnoreCase) && Data.Conditions.TryGetValue(p.Id, out PlayerCondition c)
                            && !c.InReserve && c.InjuryDays <= 0 && c.AwayDays <= 0)
                .Select(p => new
                {
                    Player = p, Overall = PlayerRatings.Overall(p.Attributes, p.Position), Form = Data.Conditions[p.Id].Form,
                    Share = played.TryGetValue(p.ClubId.Value, out int n) && n >= ic.RegularFromMatches ? Math.Min(1f, Data.Conditions[p.Id].SeasonMinutes / (n * MatchMinutes)) : 1f
                })
                .Where(x => x.Overall >= minOverall && x.Share >= ic.RegularShare)
                .OrderByDescending(x => x.Overall + (x.Form - NormalForm) * ic.FormWeight + x.Share * ic.MinutesWeight).ThenBy(x => x.Player.Id)
                .Select(x => x.Player).ToList();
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
