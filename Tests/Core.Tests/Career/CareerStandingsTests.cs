using System.Linq;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Zonas de la tabla (copas, descenso) y tablas de goleadores y asistidores de la liga.</summary>
    public class CareerStandingsTests
    {
        private static CareerSession PlayedSeasonPart(int seed, int matches)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            for (int i = 0; i < matches; i++)
            {
                DayOutcome outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (outcome == DayOutcome.SeasonFinished)
                {
                    break;
                }
            }

            return s;
        }

        [Test]
        public void AnnualTable_SendsTheFirstSixToLibertadoresAndTheNextSixToSudamericana()
        {
            CareerSession s = PlayedSeasonPart(3, 6);
            var table = s.AnnualTable();
            for (int i = 0; i < table.Count; i++)
            {
                TableZone zone = s.ZoneOf(1, i, table[i].ClubId);
                if (zone == TableZone.Relegation)
                {
                    continue; // el descenso por promedios manda sobre el cupo
                }

                Assert.That(zone, Is.EqualTo(i < 6 ? TableZone.Libertadores : i < 12 ? TableZone.Sudamericana : TableZone.None), "puesto " + (i + 1));
            }
        }

        [Test]
        public void TournamentLeader_IsTheChampion_AndTheBottomOfTheAveragesWouldBeRelegated()
        {
            CareerSession s = PlayedSeasonPart(4, 6);
            var table = s.TournamentTable();
            Assert.That(s.ZoneOf(0, 0, table[0].ClubId), Is.EqualTo(s.TournamentZones().Count > 1 ? TableZone.Playoffs : TableZone.Champion).Or.EqualTo(TableZone.Relegation));
            var relegated = s.RelegationCandidates();
            Assert.That(relegated.Count, Is.EqualTo(2));
            foreach (int club in relegated)
            {
                Assert.That(s.ZoneOf(2, 29, club), Is.EqualTo(TableZone.Relegation));
            }
        }

        [Test]
        public void Tables_HaveEveryClubOfTheDivision_AndTheirNumbersAddUp()
        {
            CareerSession s = PlayedSeasonPart(6, 6);
            int clubs = s.Data.Clubs.Count(c => s.Data.PrimeraSize == 0 || c.Division == s.UserDivision);
            foreach (var table in new[] { s.TournamentTable(), s.AnnualTable() })
            {
                Assert.That(table.Select(r => r.ClubId).Distinct().Count(), Is.EqualTo(clubs));
                Assert.That(table.All(r => r.Won + r.Drawn + r.Lost == r.Played), Is.True);
            }

            var averages = s.AveragesTable();
            Assert.That(averages.Count, Is.EqualTo(clubs));
            Assert.That(averages.All(r => r.Played == 0 ? r.Average == 0f : System.Math.Abs(r.Average - (float)r.Points / r.Played) < 1e-5f), Is.True);
            var relegated = s.RelegationCandidates();
            Assert.That(averages.Select((r, i) => s.ZoneOf(2, i, r.ClubId, relegated)), Is.EqualTo(averages.Select((r, i) => s.ZoneOf(2, i, r.ClubId))));
        }

        [Test]
        public void EqualAverages_AreBrokenByTheAnnualTable_AndTheLastOnesAreTheMarkedOnes()
        {
            for (int seed = 6; seed < 9; seed++)
            {
                CareerSession s = PlayedSeasonPart(seed, 4); // pocas fechas: muchos promedios iguales
                var averages = s.AveragesTable();
                var annual = s.AnnualTable().Select(r => r.ClubId).ToList();
                for (int i = 1; i < averages.Count; i++)
                {
                    Assert.That(averages[i].Average, Is.LessThanOrEqualTo(averages[i - 1].Average));
                    if (averages[i].Average == averages[i - 1].Average)
                    {
                        Assert.That(annual.IndexOf(averages[i].ClubId), Is.GreaterThan(annual.IndexOf(averages[i - 1].ClubId)), "a igual promedio, abajo el peor de la anual");
                    }
                }

                int worst = averages.Last().ClubId;
                Assert.That(s.RelegationCandidates(), Is.EquivalentTo(new[] { worst, annual.Last(id => id != worst) }), "el peor promedio y el último de la anual");
            }
        }

        [Test]
        public void Leaders_AreOrderedAndOnlyCountPlayersWithGoalsOrAssists()
        {
            CareerSession s = PlayedSeasonPart(5, 12);
            var scorers = s.TopScorers(5);
            var assisters = s.TopAssisters(5);
            Assert.That(scorers.Count, Is.InRange(1, 5));
            Assert.That(assisters.Count, Is.InRange(1, 5));
            Assert.That(scorers.Select(r => r.Value), Is.Ordered.Descending);
            Assert.That(assisters.Select(r => r.Value), Is.Ordered.Descending);
            Assert.That(scorers.All(r => r.Value > 0 && !string.IsNullOrWhiteSpace(r.Name) && s.Data.Club(r.ClubId) != null), Is.True);
            Assert.That(scorers.Select(r => r.PlayerId).Distinct().Count(), Is.EqualTo(scorers.Count));
        }
    }
}
