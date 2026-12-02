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
            Assert.That(s.ZoneOf(0, 0, table[0].ClubId), Is.EqualTo(TableZone.Champion).Or.EqualTo(TableZone.Relegation));
            var relegated = s.RelegationCandidates();
            Assert.That(relegated.Count, Is.EqualTo(2));
            foreach (int club in relegated)
            {
                Assert.That(s.ZoneOf(2, 29, club), Is.EqualTo(TableZone.Relegation));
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
