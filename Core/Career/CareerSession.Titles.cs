using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;

namespace Football.Core.Career
{
    // Títulos que se ganan en la cancha: si el resultado del partido de hoy hace campeón al club del usuario, para festejarlo apenas termina.
    public sealed partial class CareerSession
    {
        private const int PointsPerWin = 3;

        /// <summary>
        /// Título que gana el club del usuario si el partido de hoy termina así: una final (de copa, de la fase final de un torneo, el Trofeo de Campeones o una copa
        /// continental) o un torneo por puntos que queda asegurado, aunque falten fechas. No cambia nada de la partida.
        /// </summary>
        /// <param name="userGoals">Goles del usuario.</param>
        /// <param name="rivalGoals">Goles del rival.</param>
        /// <param name="userPenalties">Penales convertidos por el usuario en la tanda (0 si no hubo).</param>
        /// <param name="rivalPenalties">Penales convertidos por el rival en la tanda (0 si no hubo).</param>
        /// <returns>Nombre del título («Apertura 2027»; en un torneo de verano, la clave de su nombre en los textos), o null si el resultado no da ninguno.</returns>
        public string TitleWith(int userGoals, int rivalGoals, int userPenalties = 0, int rivalPenalties = 0)
        {
            Fixture f = PendingUserFixture;
            if (f == null)
            {
                return null;
            }

            bool won = userGoals != rivalGoals ? userGoals > rivalGoals : userPenalties > rivalPenalties;
            if (_pendingMatch != null)
            {
                return won && _pendingMatch.Stage == ContinentalStage.Final ? ContinentalName(_pendingCup.Kind) : null;
            }

            if (_pendingPre != null)
            {
                return PreSeasonTitleWith(userGoals, rivalGoals, won);
            }

            CompetitionInfo c = Data.Competitions.Find(x => x.Id == f.CompetitionId);
            switch (c?.Kind)
            {
                case null:
                    return null;
                case TournamentKind.Promotion: // la final entre los primeros de cada zona da el título del Nacional B; el reducido, solo el ascenso
                    return won && f.Group == FirstPromotionGroup && SecondDivisionHasZones(c.Season) && !IsOldPromotion(PromotionFixtures(c.Season))
                        ? Data.Competitions.Find(x => x.Id == CompetitionInfo.IdOf(c.Season, TournamentKind.NacionalB)).Name : null;
                case TournamentKind.TrofeoCampeones:
                case TournamentKind.SupercopaArgentina:
                case TournamentKind.SupercopaInternacional:
                    return won ? c.Name : null;
                case TournamentKind.Cup:
                    return won && IsFinal(f) ? c.Name : null;
                case TournamentKind.AperturaPlayoff:
                case TournamentKind.ClausuraPlayoff:
                    TournamentKind regular = c.Kind == TournamentKind.AperturaPlayoff ? TournamentKind.Apertura : TournamentKind.Clausura;
                    return won && IsFinal(f) ? (Data.Competitions.Find(x => x.Id == CompetitionInfo.IdOf(c.Season, regular)) ?? c).Name : null;
                default:
                    bool home = f.HomeClubId == Data.UserClubId;
                    int homeGoals = home ? userGoals : rivalGoals, awayGoals = home ? rivalGoals : userGoals;
                    if (!HasPlayoffs(c) && SecuresLeague(f, homeGoals, awayGoals, x => x.CompetitionId == c.Id))
                    {
                        return c.Name;
                    }

                    return !Data.TournamentOnly && c.Kind == TournamentKind.Clausura && SecuresLeague(f, homeGoals, awayGoals, x => x.CompetitionId / 10 == c.Season && IsFirstDivisionLeague(x))
                        ? LeagueChampionName + c.Season : null; // el que más puntos suma entre los dos torneos
            }
        }

        private bool IsFinal(Fixture f) => f.Round > 1 && TiesInRound(f) == 1 && Data.Fixtures.Where(x => x.CompetitionId == f.CompetitionId).Max(x => x.Round) == f.Round;

        /// <summary>El título por puntos queda asegurado con este resultado y todavía no lo estaba cuando terminó el partido anterior del usuario (si no, ya se festejó).</summary>
        private bool SecuresLeague(Fixture today, int homeGoals, int awayGoals, Func<Fixture, bool> league)
        {
            List<Fixture> all = Data.Fixtures.Where(league).ToList();
            if (!LeagueSecured(all.Select(x => x.Id == today.Id ? With(x, homeGoals, awayGoals) : x).ToList()))
            {
                return false;
            }

            Fixture previous = all.Where(x => x.IsPlayed && Involves(x, Data.UserClubId)).OrderBy(x => x.Date).LastOrDefault();
            return previous == null || !LeagueSecured(all.Select(x => x.IsPlayed && x.Date > previous.Date ? With(x, null, null) : x).ToList());
        }

        /// <summary>El usuario ya es campeón de un torneo por puntos: terminó primero o nadie puede alcanzarlo.</summary>
        private bool LeagueSecured(List<Fixture> fixtures)
        {
            List<Standing> table = Ranked(fixtures);
            if (fixtures.All(x => x.IsPlayed))
            {
                return table[0].ClubId == Data.UserClubId;
            }

            int mine = table.Find(s => s.ClubId == Data.UserClubId)?.Points ?? -1;
            return table.All(s => s.ClubId == Data.UserClubId || s.Points + PointsPerWin * fixtures.Count(x => !x.IsPlayed && Involves(x, s.ClubId)) < mine);
        }

        private static Fixture With(Fixture f, int? homeGoals, int? awayGoals) => new Fixture
        {
            Id = f.Id, HomeClubId = f.HomeClubId, AwayClubId = f.AwayClubId, Date = f.Date, CompetitionId = f.CompetitionId, Round = f.Round, Group = f.Group,
            HomeGoals = homeGoals, AwayGoals = awayGoals
        };
    }
}
