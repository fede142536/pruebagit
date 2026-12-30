using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    /// <summary>Campeones de una temporada en una división argentina.</summary>
    public struct DivisionChampion
    {
        /// <summary>Temporada (año).</summary>
        public int Season;

        /// <summary>Primera: campeón del Apertura. Nacional B: campeón, que asciende directo (0 si no hay).</summary>
        public int First;

        /// <summary>Primera: campeón del Clausura. Nacional B: ganador del reducido (0 si no hay).</summary>
        public int Second;
    }

    // Las dos divisiones a la vista, juegue donde juegue la persona (D-370): tabla, partidos, goleadores y campeones de cada una.
    public sealed partial class CareerSession
    {
        /// <summary>Torneo en juego de una división: el Nacional B, o el Apertura hasta que termina y después el Clausura.</summary>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public CompetitionInfo DivisionTournament(int division)
        {
            if (division == 2)
            {
                return Data.Competitions.Find(c => c.Id == CompetitionInfo.IdOf(Data.Season, TournamentKind.NacionalB));
            }

            CompetitionInfo apertura = Data.Competitions.Find(c => c.Id == CompetitionInfo.IdOf(Data.Season, TournamentKind.Apertura));
            bool aperturaOver = Data.Fixtures.Where(f => f.CompetitionId == apertura.Id).All(f => f.IsPlayed);
            CompetitionInfo clausura = Data.Competitions.Find(c => c.Id == CompetitionInfo.IdOf(Data.Season, TournamentKind.Clausura));
            return aperturaOver && clausura != null ? clausura : apertura;
        }

        /// <summary>Partidos del torneo en juego de una división, sin las fases finales.</summary>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public List<Fixture> DivisionFixtures(int division)
        {
            int id = DivisionTournament(division).Id;
            return Data.Fixtures.Where(f => f.CompetitionId == id).OrderBy(f => f.Round).ThenBy(f => f.Date).ThenBy(f => f.Id).ToList();
        }

        /// <summary>Tabla del torneo en juego de una división separada en sus zonas; una sola si juegan todos contra todos.</summary>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public List<List<Standing>> DivisionZones(int division)
        {
            CompetitionInfo c = DivisionTournament(division);
            List<Standing> all = Table(f => f.CompetitionId == c.Id);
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

        /// <summary>Qué significa un puesto en la tabla de una división que la persona no juega.</summary>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        /// <param name="rankIndex">Puesto en su zona (0 = primero).</param>
        /// <param name="clubId">Club.</param>
        /// <param name="relegated">Los que hoy descenderían (ver <see cref="RelegationCandidates"/>).</param>
        public TableZone DivisionZoneOf(int division, int rankIndex, int clubId, HashSet<int> relegated)
        {
            if (division == 2)
            {
                return SecondDivisionZoneOf(clubId);
            }

            if (HasPlayoffs(DivisionTournament(division)))
            {
                return rankIndex < _cfg.Career.PlayoffTeamsPerZone ? TableZone.Playoffs : TableZone.None;
            }

            return relegated.Contains(clubId) ? TableZone.Relegation : rankIndex == 0 ? TableZone.Champion : TableZone.None;
        }

        /// <summary>Máximos goleadores de la temporada en una división.</summary>
        /// <param name="count">Cuántos devolver.</param>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public List<LeaderRow> TopScorers(int count, int division) => Leaders(count, s => s.Goals, division);

        /// <summary>Campeones de las temporadas terminadas en una división, de la más nueva a la más vieja.</summary>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public List<DivisionChampion> DivisionChampions(int division)
        {
            var rows = new List<DivisionChampion>();
            foreach (int season in Data.Competitions.Select(c => c.Season).Distinct().OrderByDescending(s => s))
            {
                var row = division == 2
                    ? new DivisionChampion { Season = season, First = FirstPromoted(season), Second = PromotionWinner(season) }
                    : new DivisionChampion { Season = season, First = ChampionOf(season, TournamentKind.Apertura), Second = ChampionOf(season, TournamentKind.Clausura) };
                bool over = season < Data.Season || row.First != 0 && row.Second != 0;
                if (over && (row.First != 0 || row.Second != 0))
                {
                    rows.Add(row);
                }
            }

            return rows;
        }
    }
}
