using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    // Estadísticas de los jugadores (D-325): lo que cada uno hizo en los partidos oficiales de la temporada, más las temporadas anteriores del plantel del usuario.
    // Los goles, las asistencias y la nota siguen en CareerData.SeasonStats; lo demás se guarda como texto en OperationsState.Blobs["pstats"] y ["pstats_past"].
    public sealed partial class CareerSession
    {
        private const string PlayerStatsKey = "pstats", PastStatsKey = "pstats_past";
        private const int PlayerStatsFields = 2, PastStatsFields = 12;

        private readonly Dictionary<int, SeasonActions> _seasonActions = new Dictionary<int, SeasonActions>();
        private readonly List<PlayerStatsRow> _pastStats = new List<PlayerStatsRow>();

        /// <summary>Parte de la muestra del que más jugó que hace falta para encabezar un porcentaje, un promedio o la nota.</summary>
        public float StatRankingShare => _cfg.Career.PlayerStats.RankingShare;

        private void AddActions(MatchReport report, int side, PlayerReport p)
        {
            if (!_seasonActions.TryGetValue(p.PlayerId, out SeasonActions a))
            {
                a = new SeasonActions();
                _seasonActions[p.PlayerId] = a;
            }

            int against = report.Teams[1 - side].Goals;
            a.Add(p, p.Role == Position.Goalkeeper ? ConcededBy(report, side, p) : 0, against == 0 && p.Minutes >= _cfg.Career.PlayerStats.CleanSheetMinutes);
        }

        // Los goles que recibió un arquero. Si jugaron dos, a cada uno los de su rato; los que no tienen minuto (en contra, prórroga simulada) son del que más jugó.
        private static int ConcededBy(MatchReport report, int side, PlayerReport keeper)
        {
            List<PlayerReport> keepers = report.Teams[side].Players.Where(k => k.Role == Position.Goalkeeper && k.Minutes > 0f).ToList();
            int against = report.Teams[1 - side].Goals;
            if (keepers.Count <= 1)
            {
                return against;
            }

            PlayerReport main = keepers.OrderByDescending(k => k.Minutes).ThenBy(k => k.PlayerId).First();
            PlayerReport first = keepers.FirstOrDefault(k => k.Started) ?? main;
            int early = 0, late = 0;
            foreach (ShotRecord shot in report.Shots)
            {
                if (shot.Goal && shot.Team == 1 - side)
                {
                    if (shot.Minute <= first.Minutes) { early++; } else { late++; }
                }
            }

            int rest = Math.Max(0, against - early - late);
            PlayerReport second = keepers.Where(k => k != first).OrderByDescending(k => k.Minutes).First();
            return (keeper == first ? early : keeper == second ? late : 0) + (keeper == main ? rest : 0);
        }

        /// <summary>Temporadas con estadísticas para ver, de la más nueva a la más vieja (la que se juega siempre está).</summary>
        public List<int> StatSeasons() => _pastStats.Select(r => r.Season).Append(Data.Season).Distinct().OrderByDescending(s => s).ToList();

        /// <summary>
        /// La temporada que conviene mostrar al abrir: la que se juega o, si todavía no arrancó (en la pretemporada), la anterior.
        /// </summary>
        public int StatSeasonToShow()
        {
            List<int> seasons = StatSeasons();
            return seasons.Count > 1 && PlayerStatistics(false, Data.Season).Count == 0 ? seasons[1] : Data.Season;
        }

        /// <summary>Estadísticas de una temporada: una fila por jugador con al menos un partido.</summary>
        /// <param name="wholeLeague">Todos los jugadores de la división del usuario, no solo su plantel (solo en la temporada que se juega).</param>
        /// <param name="season">Temporada.</param>
        public List<PlayerStatsRow> PlayerStatistics(bool wholeLeague, int season)
        {
            if (season != Data.Season)
            {
                return _pastStats.Where(r => r.Season == season).ToList();
            }

            int division = UserDivision;
            bool divisions = Data.PrimeraSize > 0 && !Data.TournamentOnly;
            var rows = new List<PlayerStatsRow>();
            foreach (KeyValuePair<int, CardStats> entry in Data.SeasonStats)
            {
                if (entry.Value.Matches <= 0 || !Data.Players.TryGetValue(entry.Key, out Player p) || p.ClubId == null)
                {
                    continue;
                }

                if (p.ClubId != Data.UserClubId && (!wholeLeague || !(Data.Club(p.ClubId.Value) is Club club) || divisions && club.Division != division))
                {
                    continue;
                }

                rows.Add(RowOf(p, entry.Value));
            }

            return rows.OrderBy(r => r.PlayerId).ToList();
        }

        /// <summary>Temporadas de un jugador en el plantel del usuario, de la más nueva a la más vieja (con la que se juega, si ya tiene partidos).</summary>
        /// <param name="playerId">Jugador.</param>
        public List<PlayerStatsRow> PastStatsOf(int playerId) =>
            PlayerStatistics(false, Data.Season).Concat(_pastStats).Where(r => r.PlayerId == playerId).OrderByDescending(r => r.Season).ToList();

        private PlayerStatsRow RowOf(Player p, CardStats s) => new PlayerStatsRow
        {
            Season = Data.Season, PlayerId = p.Id, ClubId = p.ClubId ?? 0, FirstName = p.FirstName ?? string.Empty, LastName = p.LastName ?? string.Empty, Position = p.Position,
            Matches = s.Matches, Goals = s.Goals, Assists = s.Assists, RatingSum = s.RatingSum, Rated = s.Rated,
            Actions = _seasonActions.TryGetValue(p.Id, out SeasonActions a) ? a : null
        };

        /// <summary>Guarda la temporada del plantel antes de los retiros, las bajas y de empezar de cero.</summary>
        private void ArchivePlayerStats()
        {
            _pastStats.RemoveAll(r => r.Season == Data.Season || r.Season <= Data.Season - _cfg.Career.PlayerStats.SeasonsKept);
            _pastStats.AddRange(PlayerStatistics(false, Data.Season));
        }

        private void SyncPlayerStats()
        {
            Data.Ops.Blobs[PlayerStatsKey] = string.Join(";", _seasonActions.OrderBy(k => k.Key).Select(k => k.Key.ToString(Inv) + "|" + k.Value.Encode()));
            Data.Ops.Blobs[PastStatsKey] = string.Join(";", _pastStats.Select(r => string.Join("|", r.Season.ToString(Inv), r.PlayerId.ToString(Inv), r.ClubId.ToString(Inv),
                Clean(r.FirstName), Clean(r.LastName), ((int)r.Position).ToString(Inv), r.Matches.ToString(Inv), r.Goals.ToString(Inv), r.Assists.ToString(Inv),
                r.RatingSum.ToString("0.##", Inv), r.Rated.ToString(Inv), r.Actions?.Encode() ?? string.Empty)));
        }

        private void RestorePlayerStats()
        {
            _seasonActions.Clear();
            _pastStats.Clear();
            foreach (string[] f in Records(PlayerStatsKey, PlayerStatsFields))
            {
                SeasonActions a = SeasonActions.Decode(f[1]);
                if (a != null && int.TryParse(f[0], System.Globalization.NumberStyles.Integer, Inv, out int id))
                {
                    _seasonActions[id] = a;
                }
            }

            foreach (string[] f in Records(PastStatsKey, PastStatsFields))
            {
                _pastStats.Add(new PlayerStatsRow
                {
                    Season = int.Parse(f[0], Inv), PlayerId = int.Parse(f[1], Inv), ClubId = int.Parse(f[2], Inv), FirstName = f[3], LastName = f[4],
                    Position = (Position)int.Parse(f[5], Inv), Matches = int.Parse(f[6], Inv), Goals = int.Parse(f[7], Inv), Assists = int.Parse(f[8], Inv),
                    RatingSum = float.Parse(f[9], Inv), Rated = int.Parse(f[10], Inv), Actions = SeasonActions.Decode(f[11])
                });
            }
        }
    }
}
