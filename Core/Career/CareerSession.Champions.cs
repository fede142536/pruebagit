using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Copas entre campeones del reglamento vigente de AFA. En el año: el Trofeo de Campeones (Apertura contra Clausura) y el título de Campeón de Liga (primero de la tabla anual).
    // Al año siguiente: la Supercopa Argentina (Trofeo de Campeones contra Copa Argentina) y la Supercopa Internacional (Campeón de Liga contra Trofeo de Campeones).
    public sealed partial class CareerSession
    {
        private const string LeagueChampionName = "Campeón de Liga ";

        /// <summary>Campeón de una competición de una temporada; 0 si no se jugó o no terminó.</summary>
        /// <param name="season">Temporada.</param>
        /// <param name="kind">Competición.</param>
        public int ChampionOf(int season, TournamentKind kind)
        {
            CompetitionInfo c = Data.Competitions.Find(x => x.Id == CompetitionInfo.IdOf(season, kind));
            CompetitionRecord r = c == null ? null : RecordOf(c);
            return r != null && r.Finished ? r.ChampionClubId : 0;
        }

        /// <summary>Ganador del Trofeo de Campeones de una temporada: si el mismo club ganó el Apertura y el Clausura, es suyo sin jugar (0 si falta jugar).</summary>
        /// <param name="season">Temporada.</param>
        public int TrofeoChampion(int season)
        {
            int apertura = ChampionOf(season, TournamentKind.Apertura), clausura = ChampionOf(season, TournamentKind.Clausura);
            return apertura != 0 && apertura == clausura ? apertura : ChampionOf(season, TournamentKind.TrofeoCampeones);
        }

        /// <summary>Campeón de Liga de una temporada: el que más puntos sumó entre el Apertura y el Clausura (0 si falta jugar).</summary>
        /// <param name="season">Temporada.</param>
        public int LeagueChampion(int season)
        {
            List<Fixture> league = Data.Fixtures.Where(f => f.CompetitionId / 10 == season && IsFirstDivisionLeague(f)).ToList();
            return !Data.TournamentOnly && league.Any(f => KindOf(f) == TournamentKind.Clausura) && league.All(f => f.IsPlayed) ? AnnualTable(season, 1)[0].ClubId : 0;
        }

        private CompetitionRecord LeagueChampionRecord(int season)
        {
            int champion = LeagueChampion(season);
            int place = champion == 0 ? 0 : AnnualTable(season, 1).FindIndex(s => s.ClubId == Data.UserClubId) + 1;
            return place == 0 ? null : new CompetitionRecord
            {
                CompetitionId = CompetitionInfo.IdOf(season, TournamentKind.Clausura), Season = season, Kind = TournamentKind.Clausura, Name = LeagueChampionName + season, Finished = true,
                ChampionClubId = champion, UserChampion = champion == Data.UserClubId, UserPosition = place, UserPlayed = 1
            };
        }

        // El último día de la fase regular del Clausura se consagra el Campeón de Liga.
        private void AnnounceLeagueChampion()
        {
            int season = Data.Season;
            string year = Num(season), key = "leaguechampion";
            if (Data.TournamentOnly || (Data.Ops.Blobs.TryGetValue(key, out string done) && done == year))
            {
                return;
            }

            int champion = LeagueChampion(season);
            if (champion == 0)
            {
                return;
            }

            Data.Ops.Blobs[key] = year;
            _inbox.Post(champion == Data.UserClubId ? "news.user_league_champion" : "news.league_champion", Data.Club(champion).Name, year);
            if (champion == Data.UserClubId)
            {
                _ceremonies.Add(LeagueChampionRecord(season));
            }
        }

        /// <summary>Al empezar la temporada arma las dos supercopas con los campeones del año anterior (en la primera temporada de una carrera no hay).</summary>
        private void StartSupercopas(DateTime seasonStart, ref int nextId)
        {
            int last = Data.Season - 1, trofeo = TrofeoChampion(last), cup = ChampionOf(last, TournamentKind.Cup), league = LeagueChampion(last);
            if (trofeo == 0)
            {
                return;
            }

            AddSupercopa(TournamentKind.SupercopaArgentina, "Supercopa Argentina ", trofeo, cup != trofeo ? cup : CupRunnerUp(last), seasonStart, 0, ref nextId);
            int runnerUp = league == trofeo ? AnnualTable(last, 1)[1].ClubId : trofeo; // si el mismo club ganó las dos cosas, juega contra el subcampeón de la tabla anual
            AddSupercopa(TournamentKind.SupercopaInternacional, "Supercopa Internacional ", league, runnerUp, seasonStart, 1, ref nextId);
        }

        private int CupRunnerUp(int season)
        {
            int rounds = CupRounds(season);
            List<Fixture> final = rounds > 0 ? CupFixtures(season, rounds) : new List<Fixture>();
            return final.Count == 1 && final[0].IsPlayed ? OtherOf(final[0], CupWinner(final[0])) : 0;
        }

        private void AddSupercopa(TournamentKind kind, string name, int home, int away, DateTime seasonStart, int which, ref int nextId)
        {
            if (home == 0 || away == 0 || home == away)
            {
                return;
            }

            int id = CompetitionInfo.IdOf(Data.Season, kind);
            Data.Competitions.Add(new CompetitionInfo { Id = id, Name = name + Data.Season, Season = Data.Season, Kind = kind });
            DateTime day = FreeDayFor(home, away, seasonStart.AddDays(_cfg.Career.SupercopaDays[which]));
            Data.Fixtures.Add(new Fixture { Id = nextId++, CompetitionId = id, Round = 1, HomeClubId = home, AwayClubId = away, Date = day });
        }

        // Primer día desde el previsto en que ninguno de los dos juega ni ese día ni los de al lado (liga, copa o copa continental).
        private DateTime FreeDayFor(int a, int b, DateTime wanted)
        {
            int gap = _cfg.Career.SupercopaGapDays;
            var busy = new HashSet<DateTime>(Data.Fixtures.Where(f => !f.IsPlayed && (Involves(f, a) || Involves(f, b))).Select(f => f.Date.Date));
            foreach (ContinentalCup cup in _cups)
            {
                int ta = cup.TeamOfClub(a), tb = cup.TeamOfClub(b);
                busy.UnionWith(cup.Matches.Where(m => (ta >= 0 && (m.Home == ta || m.Away == ta)) || (tb >= 0 && (m.Home == tb || m.Away == tb))).Select(m => m.Date.Date));
            }

            for (int i = 0; i < _cfg.Career.SupercopaSearchDays; i++)
            {
                DateTime day = wanted.AddDays(i);
                if (Enumerable.Range(-gap, 2 * gap + 1).All(d => !busy.Contains(day.AddDays(d).Date)))
                {
                    return day;
                }
            }

            return wanted;
        }
    }
}
