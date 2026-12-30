using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Core.Career
{
    /// <summary>Zona de la tabla de posiciones a la que pertenece un puesto (cupos de copa, ascenso y descenso).</summary>
    public enum TableZone
    {
        /// <summary>Sin zona.</summary>
        None,
        /// <summary>Campeón del torneo (entra a la Copa Libertadores).</summary>
        Champion,
        /// <summary>Clasifica a la Copa Libertadores.</summary>
        Libertadores,
        /// <summary>Clasifica a la Copa Sudamericana.</summary>
        Sudamericana,
        /// <summary>Asciende a Primera o juega la final por el primer ascenso.</summary>
        Promotion,
        /// <summary>Descendería hoy por los promedios o por la tabla anual.</summary>
        Relegation,
        /// <summary>Juega el reducido por el segundo ascenso.</summary>
        Reducido,
        /// <summary>Clasifica a la fase final del torneo (los primeros de cada zona).</summary>
        Playoffs
    }

    /// <summary>Un jugador en una tabla de líderes (goleadores o asistidores).</summary>
    public sealed class LeaderRow
    {
        /// <summary>Jugador.</summary>
        public int PlayerId;
        /// <summary>Nombre completo.</summary>
        public string Name;
        /// <summary>Club en que juega.</summary>
        public int ClubId;
        /// <summary>Goles o asistencias.</summary>
        public int Value;
        /// <summary>Partidos jugados.</summary>
        public int Matches;
    }

    public sealed partial class CareerSession
    {
        /// <summary>
        /// Zona de un puesto de la tabla según el formato argentino del juego: en la tabla anual, los primeros cupos van a la Libertadores y los siguientes a la
        /// Sudamericana (<see cref="Competitions.ContinentalConfig"/>); en el torneo, el líder es campeón y entra a la Libertadores; en la segunda división, los
        /// primeros pelean el ascenso; y los que hoy bajarían (por promedios o por tabla anual) se marcan en cualquier tabla.
        /// </summary>
        /// <param name="mode">0 = torneo en juego, 1 = tabla anual, 2 = promedios.</param>
        /// <param name="rankIndex">Puesto en la tabla (0 = primero); en un torneo con zonas, el puesto en su zona.</param>
        /// <param name="clubId">Club del puesto.</param>
        /// <param name="relegated">Clubes que hoy descenderían (<see cref="RelegationCandidates"/>), para no volver a calcularlos en cada puesto; null = los calcula.</param>
        public TableZone ZoneOf(int mode, int rankIndex, int clubId, HashSet<int> relegated = null)
        {
            if (mode == 0 && UserDivision == 1 && HasPlayoffs(CurrentTournament()))
            {
                return rankIndex < _cfg.Career.PlayoffTeamsPerZone ? TableZone.Playoffs : TableZone.None; // el puesto es el de su zona; el descenso no se juega acá
            }

            if (UserDivision == 2)
            {
                return mode == 2 ? TableZone.None : SecondDivisionZoneOf(clubId);
            }

            if ((relegated ?? RelegationCandidates()).Contains(clubId))
            {
                return TableZone.Relegation;
            }

            switch (mode)
            {
                case 0:
                    return rankIndex == 0 ? TableZone.Champion : TableZone.None;
                case 1:
                    int libertadores = _cfg.Career.Continental.LibertadoresSlots, sudamericana = _cfg.Career.Continental.SudamericanaSlots;
                    return rankIndex < libertadores ? TableZone.Libertadores : rankIndex < libertadores + sudamericana ? TableZone.Sudamericana : TableZone.None;
                default:
                    return TableZone.None;
            }
        }

        /// <summary>Tabla del torneo en juego separada en sus dos zonas; una sola si juegan todos contra todos.</summary>
        public List<List<Standing>> TournamentZones()
        {
            CompetitionInfo c = CurrentTournament();
            List<Standing> all = TournamentTable();
            if (!HasPlayoffs(c))
            {
                return new List<List<Standing>> { all };
            }

            return new[] { 1, 2 }.Select(zone =>
            {
                var members = new HashSet<int>(Data.Fixtures.Where(f => f.CompetitionId == c.Id && f.Group == zone).SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }));
                return all.Where(s => members.Contains(s.ClubId)).ToList();
            }).ToList();
        }

        /// <summary>Tabla del torneo que le importa al usuario: la de su zona o, sin zonas, la completa.</summary>
        public List<Standing> UserTournamentTable()
        {
            List<List<Standing>> zones = TournamentZones();
            return zones.Find(z => z.Any(s => s.ClubId == Data.UserClubId)) ?? zones[0];
        }

        /// <summary>Clubes de Primera que hoy descenderían: el peor promedio y el último de la tabla anual (solo si ya se jugó algo).</summary>
        public HashSet<int> RelegationCandidates()
        {
            bool started = Data.Fixtures.Any(f => f.IsPlayed);
            return started ? new HashSet<int>(RelegatedNow(out _)) : new HashSet<int>();
        }

        private readonly Dictionary<int, TableZone> _secondZones = new Dictionary<int, TableZone>();
        private DateTime _secondZonesDay;

        // Zona de cada club del Nacional B: se calcula una vez por día para no rearmar la tabla en cada renglón.
        private TableZone SecondDivisionZoneOf(int clubId)
        {
            if (_secondZones.Count == 0 || _secondZonesDay != Data.Today)
            {
                _secondZonesDay = Data.Today;
                _secondZones.Clear();
                List<List<int>> zones = SecondDivisionZones(Data.Season);
                int last = zones.Count > 1 ? _cfg.Career.ReducidoTeams : _cfg.Career.ReducidoTeams + 1;
                foreach (List<int> zone in zones)
                {
                    for (int i = 0; i < zone.Count; i++)
                    {
                        _secondZones[zone[i]] = i == 0 ? TableZone.Promotion : i < last ? TableZone.Reducido : TableZone.None;
                    }
                }
            }

            return _secondZones.TryGetValue(clubId, out TableZone found) ? found : TableZone.None;
        }

        /// <summary>Máximos goleadores de la temporada en la división del usuario (más goles primero; a igualdad, menos partidos).</summary>
        /// <param name="count">Cuántos devolver.</param>
        public List<LeaderRow> TopScorers(int count) => Leaders(count, s => s.Goals);

        /// <summary>Máximos asistidores de la temporada en la división del usuario (más asistencias primero; a igualdad, menos partidos).</summary>
        /// <param name="count">Cuántos devolver.</param>
        public List<LeaderRow> TopAssisters(int count) => Leaders(count, s => s.Assists);

        private List<LeaderRow> Leaders(int count, Func<CardStats, int> value) => Leaders(count, value, UserDivision);

        private List<LeaderRow> Leaders(int count, Func<CardStats, int> value, int division)
        {
            var rows = new List<LeaderRow>();
            foreach (KeyValuePair<int, CardStats> entry in Data.SeasonStats)
            {
                int amount = value(entry.Value);
                if (amount <= 0 || !Data.Players.TryGetValue(entry.Key, out Player p) || p.ClubId == null)
                {
                    continue;
                }

                Club club = Data.Club(p.ClubId.Value);
                if (club == null || (Data.PrimeraSize > 0 && !Data.TournamentOnly && club.Division != division))
                {
                    continue;
                }

                rows.Add(new LeaderRow { PlayerId = p.Id, Name = (p.FirstName + " " + p.LastName).Trim(), ClubId = club.Id, Value = amount, Matches = entry.Value.Matches });
            }

            return rows.OrderByDescending(r => r.Value).ThenBy(r => r.Matches).ThenBy(r => r.PlayerId).Take(count).ToList();
        }
    }
}
