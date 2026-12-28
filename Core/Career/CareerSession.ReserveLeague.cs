using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Un goleador del torneo de reserva.</summary>
    public sealed class ReserveScorer
    {
        /// <summary>Jugador.</summary>
        public Player Player;
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Goles en el torneo.</summary>
        public int Goals;
    }

    /// <summary>Por qué un chico pide un lugar en primera.</summary>
    public enum ReserveCase
    {
        /// <summary>No lo pide.</summary>
        None,
        /// <summary>Hace goles.</summary>
        Scoring,
        /// <summary>Juega muy bien.</summary>
        Playing,
        /// <summary>Ya tiene el nivel de los titulares.</summary>
        Ready
    }

    // Torneo de reserva (D-337): los clubes de la división del usuario, todos contra todos a una rueda. Cada lunes se juega una fecha si la primera jugó por el
    // torneo en la semana; los goles son de los chicos de cada reserva. Se guarda en OperationsState.Blobs.
    public sealed partial class CareerSession
    {
        private const string ReserveLeagueKey = "resleague", ReserveGoalsKey = "resgoals", ReserveSeasonKey = "resseason";
        private readonly List<Fixture> _reserveFixtures = new List<Fixture>();
        private readonly Dictionary<int, int> _reserveGoals = new Dictionary<int, int>(), _roundGoals = new Dictionary<int, int>(), _roundAssists = new Dictionary<int, int>();
        private readonly HashSet<int> _reserveRoundClubs = new HashSet<int>(), _reserveAsked = new HashSet<int>();
        private int _reserveSeason;
        private bool _reserveClosed;

        /// <summary>Partidos del torneo de reserva de la temporada (vacío hasta la primera fecha).</summary>
        public IReadOnlyList<Fixture> ReserveFixtures => _reserveFixtures;

        /// <summary>Tabla del torneo de reserva.</summary>
        public List<Standing> ReserveTable() => _reserveFixtures.Count == 0 ? new List<Standing>() : Ranked(_reserveFixtures);

        /// <summary>Última fecha jugada del torneo de reserva (0 si no empezó).</summary>
        public int ReserveRoundPlayed => _reserveFixtures.Where(f => f.IsPlayed).Select(f => f.Round).DefaultIfEmpty(0).Max();

        /// <summary>Fechas del torneo de reserva.</summary>
        public int ReserveRounds => _reserveFixtures.Select(f => f.Round).DefaultIfEmpty(0).Max();

        /// <summary>Goleadores del torneo de reserva, del que más hizo al que menos.</summary>
        /// <param name="max">Cuántos como mucho.</param>
        public List<ReserveScorer> ReserveScorers(int max) => _reserveGoals.Where(g => Data.Players.TryGetValue(g.Key, out Player p) && p.ClubId > 0)
            .OrderByDescending(g => g.Value).ThenBy(g => g.Key).Take(max).Select(g => new ReserveScorer { Player = Data.Players[g.Key], ClubId = Data.Players[g.Key].ClubId.Value, Goals = g.Value }).ToList();

        /// <summary>Goles de un jugador en el torneo de reserva.</summary>
        /// <param name="playerId">Jugador.</param>
        public int ReserveGoalsOf(int playerId) => _reserveGoals.TryGetValue(playerId, out int g) ? g : 0;

        /// <summary>Si un chico de la reserva está pidiendo un lugar en primera, y por qué.</summary>
        /// <param name="p">Jugador.</param>
        public ReserveCase AsksForPlace(Player p)
        {
            ReserveLeagueConfig c = _cfg.Career.ReserveLeague;
            if (p.ClubId != Data.UserClubId || !Data.Conditions.TryGetValue(p.Id, out PlayerCondition cond) || !cond.InReserve)
            {
                return ReserveCase.None;
            }

            List<float> firsts = Squad(Data.UserClubId).Select(x => PlayerRatings.Overall(x.Attributes, x.Position)).OrderByDescending(x => x).ToList();
            float overall = PlayerRatings.Overall(p.Attributes, p.Position), starter = firsts.Count == 0 ? 0f : firsts[Math.Min(firsts.Count, StartingEleven) - 1];
            CardStats s = ReserveStatsOf(p.Id);
            bool close = overall >= starter - c.AskMargin * 2f;
            return overall >= starter ? ReserveCase.Ready
                : close && ReserveGoalsOf(p.Id) >= c.AskGoals ? ReserveCase.Scoring
                : overall >= starter - c.AskMargin && s != null && s.Matches >= c.AskMatches && s.AverageRating >= c.AskRating ? ReserveCase.Playing : ReserveCase.None;
        }

        private const int StartingEleven = 11;

        // Los rivales de siempre: los clubes de la división del usuario. Una rueda alcanza para las semanas en que juega la primera.
        private void StartReserveLeague()
        {
            _reserveFixtures.Clear();
            _reserveGoals.Clear();
            _reserveAsked.Clear();
            _reserveSeason = Data.Season;
            _reserveClosed = false;
            List<int> clubs = Data.Clubs.Where(c => !HasDivisions || c.Division == UserDivision).Select(c => c.Id).OrderBy(id => id).ToList();
            if (clubs.Count < 2 || Data.TournamentOnly)
            {
                return;
            }

            int id = 1;
            foreach (Fixture f in FixtureGenerator.RoundRobin(0, clubs, Data.Today, DaysPerWeek, false, new SeededRandom(Mix(Data.Season * 13L + 77))))
            {
                f.Id = id++;
                _reserveFixtures.Add(f);
            }
        }

        /// <summary>Juega la fecha de la semana, si la hay. Deja anotado quién hizo los goles para que <see cref="SimulateReserveMatch"/> los sume.</summary>
        private void ReserveRound()
        {
            _reserveRoundClubs.Clear();
            _roundGoals.Clear();
            _roundAssists.Clear();
            if (Data.TournamentOnly)
            {
                return;
            }

            if (_reserveSeason != Data.Season || HasClub && !_reserveClosed && !_reserveFixtures.Any(f => Involves(f, Data.UserClubId))) // también al cambiar de división con el club nuevo
            {
                StartReserveLeague();
            }

            int round = ReserveRoundPlayed + 1;
            // La liga suele jugar los lunes: cuenta lo que se jugó desde el lunes pasado hasta ayer (lo de hoy todavía no se jugó).
            DateTime week = Data.Today.AddDays(-DaysPerWeek);
            bool active = Data.Fixtures.Any(f => f.IsPlayed && f.Date >= week && f.Date < Data.Today && IsLeague(f) && (KindOf(f) == TournamentKind.NacionalB) == (HasDivisions && UserDivision == 2));
            if (!active || _reserveClosed || round > ReserveRounds)
            {
                return;
            }

            foreach (Fixture f in _reserveFixtures.Where(f => f.Round == round))
            {
                PlayReserve(f, _dayRng.Fork("reserva" + Data.Season + "-" + f.Id));
            }

            AnnounceCases();
            if (round == ReserveRounds)
            {
                CloseReserveLeague();
            }
        }

        private void PlayReserve(Fixture f, IRandom rng)
        {
            ReserveLeagueConfig c = _cfg.Career.ReserveLeague;
            List<Player> home = ReserveTeam(f.HomeClubId, new Dictionary<int, float>(), out _), away = ReserveTeam(f.AwayClubId, new Dictionary<int, float>(), out _);
            float diff = ReserveLevel(home) - ReserveLevel(away);
            int hg = Poisson(rng, c.Goals * (1f + c.HomeEdge) * (float)Math.Exp(c.Sensitivity * diff)), ag = Poisson(rng, c.Goals * (1f - c.HomeEdge) * (float)Math.Exp(-c.Sensitivity * diff));
            f.Date = Data.Today;
            f.HomeGoals = hg;
            f.AwayGoals = ag;
            ShareGoals(home, hg, rng);
            ShareGoals(away, ag, rng);
            _reserveRoundClubs.Add(f.HomeClubId);
            _reserveRoundClubs.Add(f.AwayClubId);
        }

        private float ReserveLevel(List<Player> team)
        {
            List<Player> eleven = ReserveEleven(team), own = eleven.Where(IsReserve).ToList(); // manda el nivel de los chicos: un club sin cantera no gana por prestar suplentes
            List<float> best = (own.Count > 0 ? own : eleven).Select(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList();
            return best.Count == 0 ? 0f : best.Average();
        }

        private bool IsReserve(Player p) => Data.Conditions.TryGetValue(p.Id, out PlayerCondition c) && c.InReserve;

        // Juegan los chicos; los de primera sin convocar completan el equipo.
        private List<Player> ReserveEleven(List<Player> team) => team.OrderByDescending(IsReserve).ThenByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ThenBy(p => p.Id).Take(StartingEleven).ToList();

        private void ShareGoals(List<Player> team, int goals, IRandom rng)
        {
            List<Player> eleven = ReserveEleven(team);
            for (int g = 0; g < goals; g++)
            {
                Player scorer = PickByLine(eleven, rng, null);
                if (scorer == null)
                {
                    return;
                }

                Add(_roundGoals, scorer.Id);
                Add(_reserveGoals, scorer.Id);
                Player passer = rng.Chance(_cfg.Career.ReserveLeague.AssistShare) ? PickByLine(eleven, rng, scorer) : null;
                if (passer != null)
                {
                    Add(_roundAssists, passer.Id);
                }
            }
        }

        private Player PickByLine(List<Player> team, IRandom rng, Player except)
        {
            float Weight(Player p) => p == except ? 0f : _cfg.Career.ReserveGoalChance[(int)PlayerRatings.LineOf(p.Position)] * PlayerRatings.Overall(p.Attributes, p.Position)
                * (IsReserve(p) ? 1f : _cfg.Career.ReserveLeague.FirstTeamGoalShare);
            float left = rng.NextFloat() * team.Sum(Weight);
            foreach (Player p in team)
            {
                left -= Weight(p);
                if (left < 0f)
                {
                    return p;
                }
            }

            return null;
        }

        private static void Add(Dictionary<int, int> map, int id) => map[id] = map.TryGetValue(id, out int n) ? n + 1 : 1;

        private static int Poisson(IRandom rng, float mean)
        {
            float limit = (float)Math.Exp(-mean), product = rng.NextFloat();
            int count = 0;
            while (product > limit)
            {
                count++;
                product *= rng.NextFloat();
            }

            return count;
        }

        // Cada chico que empieza a pedir pista se avisa una vez por temporada.
        private void AnnounceCases()
        {
            if (!HasClub)
            {
                return;
            }

            foreach (Player p in ReserveSquad(Data.UserClubId))
            {
                ReserveCase why = AsksForPlace(p);
                if ((why == ReserveCase.Scoring || why == ReserveCase.Playing) && _reserveAsked.Add(p.Id))
                {
                    CardStats s = ReserveStatsOf(p.Id);
                    _inbox.Post("news.reserve_asks", FullName(p), Num(ReserveGoalsOf(p.Id)), Num(s?.Matches ?? 0));
                }
            }
        }

        /// <summary>Cierra el torneo de reserva: campeón, premio y ánimo de los chicos. Si se jugó poco (partida cargada tarde) no hay campeón.</summary>
        private void CloseReserveLeague()
        {
            if (_reserveClosed || _reserveSeason != Data.Season || ReserveRoundPlayed < ReserveRounds * _cfg.Career.ReserveLeague.MinPlayedShare || ReserveRounds == 0)
            {
                return;
            }

            _reserveClosed = true;
            List<Standing> table = ReserveTable();
            int champion = table[0].ClubId;
            if (!HasClub || champion != Data.UserClubId)
            {
                _inbox.Post("news.reserve_champion", Data.Club(champion).Name);
                if (HasClub)
                {
                    _inbox.Post("news.reserve_place", Num(table.FindIndex(s => s.ClubId == Data.UserClubId) + 1));
                }

                return;
            }

            ReserveLeagueConfig c = _cfg.Career.ReserveLeague;
            Data.Finances[champion].Record(Data.Today, FinanceCategory.Prizes, c.Prize);
            foreach (Player p in ReserveSquad(champion))
            {
                Data.Conditions[p.Id].Morale = Math.Min(MaxMorale, Data.Conditions[p.Id].Morale + c.ChampionMorale);
            }

            _inbox.Post("news.reserve_title", Data.Club(champion).Name, Num(c.Prize));
        }

        private void SyncReserveLeague()
        {
            Data.Ops.Blobs[ReserveSeasonKey] = _reserveSeason.ToString(Inv) + "|" + (_reserveClosed ? "1" : "0") + "|" + string.Join(",", _reserveAsked.OrderBy(id => id).Select(id => id.ToString(Inv)));
            Data.Ops.Blobs[ReserveGoalsKey] = Pairs(_reserveGoals);
            Data.Ops.Blobs[ReserveLeagueKey] = string.Join(";", _reserveFixtures.Select(f => string.Join("|", f.Round.ToString(Inv), f.HomeClubId.ToString(Inv), f.AwayClubId.ToString(Inv),
                (f.HomeGoals ?? -1).ToString(Inv), (f.AwayGoals ?? -1).ToString(Inv), f.Date.Ticks.ToString(Inv))));
        }

        private void RestoreReserveLeague()
        {
            _reserveFixtures.Clear();
            _reserveGoals.Clear();
            _reserveAsked.Clear();
            _reserveSeason = 0;
            _reserveClosed = false;
            foreach (string[] f in Records(ReserveLeagueKey, 6))
            {
                int hg = int.Parse(f[3], Inv), ag = int.Parse(f[4], Inv);
                _reserveFixtures.Add(new Fixture
                {
                    Id = _reserveFixtures.Count + 1, Round = int.Parse(f[0], Inv), HomeClubId = int.Parse(f[1], Inv), AwayClubId = int.Parse(f[2], Inv),
                    HomeGoals = hg < 0 ? (int?)null : hg, AwayGoals = ag < 0 ? (int?)null : ag, Date = new DateTime(long.Parse(f[5], Inv))
                });
            }

            foreach (string[] f in Records(ReserveGoalsKey, 2))
            {
                _reserveGoals[int.Parse(f[0], Inv)] = int.Parse(f[1], Inv);
            }

            foreach (string[] f in Records(ReserveSeasonKey, 3))
            {
                _reserveSeason = int.Parse(f[0], Inv);
                _reserveClosed = f[1] == "1";
                foreach (string id in f[2].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    _reserveAsked.Add(int.Parse(id, Inv));
                }
            }
        }
    }
}
