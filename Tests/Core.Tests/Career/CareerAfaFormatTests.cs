using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Reglamento de AFA: Primera de 30 con Nacional B, un descenso por promedios y otro por tabla anual, final y reducido por los ascensos, y copas entre campeones.</summary>
    public class CareerAfaFormatTests
    {
        private static CareerSession New(string club, int primera, int seed = 11) =>
            CareerSession.NewGame(CareerSessionTests.Vintage(), club, 2027, seed, CareerSessionTests.Patient(), false, null, primera);

        private static void PlaySeason(CareerSession s, Action beforeEnd = null)
        {
            int year = s.Data.Season, guard = 0;
            DayOutcome o;
            do
            {
                s.Data.Manager.Popularity = 100f;
                beforeEnd?.Invoke();
                o = s.AdvanceToNextMatch();
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.Events.Resolve(0);
                }
            }
            while (o != DayOutcome.SeasonFinished && guard++ < 900);
            Assert.That(s.Data.Season, Is.EqualTo(year + 1));
        }

        private static List<Fixture> Of(CareerSession s, int season, TournamentKind kind) =>
            s.Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(season, kind)).ToList();

        [Test]
        public void TheRealFirstDivision_HasThirtyClubs_AndTheOthersPlayTheSecond()
        {
            CareerSession s = New("Boca Juniors", 30);
            string[] first = s.Data.Clubs.Where(c => c.Division == 1).Select(c => c.Name).ToArray();
            Assert.That(first, Has.Length.EqualTo(30));
            Assert.That(first, Does.Contain("Gimnasia y Esgrima (Mendoza)").And.Contain("Estudiantes (Río Cuarto)"), "los que ascendieron");
            Assert.That(first, Does.Not.Contain("Godoy Cruz Antonio Tomba").And.Not.Contain("San Martín (San Juan)"), "los que descendieron");
            Assert.That(s.TournamentZones().Select(z => z.Count), Is.EqualTo(new[] { 15, 15 }));
            Assert.That(s.UserTournamentTable().Any(r => r.ClubId == s.Data.UserClubId), Is.True);
            Assert.That(s.ZoneOf(0, 7, first.Length), Is.EqualTo(TableZone.Playoffs));
            Assert.That(s.ZoneOf(0, 8, first.Length), Is.EqualTo(TableZone.None));
        }

        [TestCase(20, "Boca Juniors")]
        [TestCase(30, "Almirante Brown")]
        public void ASeason_RelegatesTwoAndPromotesTwo_ByTheRules_AndTheNextOneStartsWithBothSupercopas(int primera, string club)
        {
            CareerSession s = New(club, primera);
            for (int k = 0; k < 2; k++)
            {
                int year = s.Data.Season;
                Dictionary<int, int> before = s.Data.Clubs.ToDictionary(c => c.Id, c => c.Division);
                List<int> averages = null, annual = null;
                PlaySeason(s, () =>
                {
                    if (s.Data.Season == year)
                    {
                        averages = s.AveragesTable().Select(r => r.ClubId).ToList();
                    }
                });
                annual = s.AnnualTable(year, 1).Select(r => r.ClubId).ToList();
                int[] down = s.Data.Clubs.Where(c => before[c.Id] == 1 && c.Division == 2).Select(c => c.Id).ToArray();
                int[] up = s.Data.Clubs.Where(c => before[c.Id] == 2 && c.Division == 1).Select(c => c.Id).ToArray();
                Assert.That(down, Has.Length.EqualTo(2));
                Assert.That(down, Does.Contain(annual.Last()), "el último de la anual baja siempre (por una vía o la otra)");
                Assert.That(up, Is.EquivalentTo(new[] { s.FirstPromoted(year), s.PromotionWinner(year) }));

                // Primer ascenso: final entre los primeros de cada zona, o el campeón de la tabla única. El que la pierde entra al reducido.
                List<List<int>> zones = s.SecondDivisionZones(year);
                List<Fixture> promotion = Of(s, year, TournamentKind.Promotion);
                if (zones.Count > 1)
                {
                    Fixture final = promotion.Single(f => f.Group == 0);
                    Assert.That(new[] { final.HomeClubId, final.AwayClubId }, Is.EquivalentTo(new[] { zones[0][0], zones[1][0] }));
                    Assert.That(s.TiesInRound(final), Is.EqualTo(1));
                    int loser = s.FirstPromoted(year) == final.HomeClubId ? final.AwayClubId : final.HomeClubId;
                    Assert.That(promotion.Count(f => f.Round == 2 && (f.HomeClubId == loser || f.AwayClubId == loser)), Is.EqualTo(1));
                    Assert.That(promotion.Count, Is.EqualTo(1 + 7 + 4 + 2 + 1));
                }
                else
                {
                    Assert.That(s.FirstPromoted(year), Is.EqualTo(zones[0][0]));
                    Assert.That(promotion.Count, Is.EqualTo(4 + 2 + 1));
                }

                Assert.That(promotion.Max(f => f.Date).Year, Is.EqualTo(year));
                Assert.That(promotion.All(f => f.IsPlayed && (f.HomeGoals != f.AwayGoals || f.HomePenalties.HasValue)), Is.True);

                // Copas entre campeones del año siguiente.
                int trofeo = s.TrofeoChampion(year), cup = s.ChampionOf(year, TournamentKind.Cup), league = s.LeagueChampion(year);
                Assert.That(league, Is.EqualTo(annual[0]));
                Assert.That(trofeo, Is.GreaterThan(0));
                Fixture arg = Of(s, year + 1, TournamentKind.SupercopaArgentina).Single(), inter = Of(s, year + 1, TournamentKind.SupercopaInternacional).Single();
                Assert.That(arg.HomeClubId, Is.EqualTo(trofeo));
                Assert.That(arg.AwayClubId == cup || cup == trofeo, Is.True);
                Assert.That(inter.HomeClubId, Is.EqualTo(league));
                Assert.That(inter.AwayClubId, Is.EqualTo(trofeo == league ? annual[1] : trofeo));
                foreach (Fixture f in new[] { arg, inter })
                {
                    Assert.That(s.Data.Fixtures.Count(x => x.Id != f.Id && Math.Abs((x.Date - f.Date).TotalDays) < 2
                        && new[] { x.HomeClubId, x.AwayClubId }.Intersect(new[] { f.HomeClubId, f.AwayClubId }).Any()), Is.Zero, "con descanso antes y después");
                }
            }

            Assert.That(Of(s, s.Data.Season - 1, TournamentKind.SupercopaArgentina).Single().IsPlayed, Is.True, "la supercopa se jugó");
        }

        [Test]
        public void PointsInTheSecondDivision_DoNotCountForTheAverages()
        {
            CareerSession s = New("Boca Juniors", 20);
            int year = s.Data.Season;
            PlaySeason(s);
            foreach (int id in new[] { s.FirstPromoted(year), s.PromotionWinner(year) })
            {
                AverageRow row = s.AveragesTable().Single(r => r.ClubId == id);
                Assert.That(row.Played, Is.Zero, "el que sube arranca de cero");
            }
        }

        [Test]
        public void TheFiveBigClubs_AlwaysStartInTheFirstDivision([Values(16, 20)] int primera)
        {
            CareerSession s = New("Racing Club", primera);
            string[] big = { "Boca Juniors", "River Plate", "Racing Club", "Independiente", "San Lorenzo" };
            Assert.That(s.Data.Clubs.Where(c => c.Division == 1).Select(c => c.Name), Is.SupersetOf(big));
            TeamDatabase db = CareerSessionTests.Vintage();
            int[] preview = CareerSession.PreviewDivisions(db, primera);
            Assert.That(s.Data.Clubs.Select(c => c.Division), Is.EqualTo(preview), "la pantalla para elegir club muestra lo mismo");
        }
    }
}
