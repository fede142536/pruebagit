using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Las dos divisiones argentinas a la vista, juegue donde juegue la persona (D-370).</summary>
    public class CareerDivisionViewTests
    {
        private const int PrimeraSize = 20, Clubs = 30;

        private static CareerSession New(string club) =>
            CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, 3, CareerSessionTests.Patient(), false, null, PrimeraSize);

        private static void Play(CareerSession s, int matches)
        {
            for (int i = 0; i < matches; i++)
            {
                s.Data.Manager.Popularity = 100f;
                if (s.AdvanceToNextMatch() == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
        }

        [TestCase("Rosario Central", 2, Clubs - PrimeraSize)]
        [TestCase("San Martín (San Juan)", 1, PrimeraSize)]
        public void TheOtherDivision_HasItsTableScorersAndMatches(string club, int other, int size)
        {
            CareerSession s = New(club);
            Assert.That(s.UserDivision, Is.Not.EqualTo(other));
            Play(s, 6);
            var table = s.DivisionZones(other).SelectMany(z => z).ToList();
            Assert.That(table, Has.Count.EqualTo(size));
            Assert.That(table.All(r => s.Data.Club(r.ClubId).Division == other), Is.True);
            Assert.That(table.Sum(r => r.Played), Is.GreaterThan(0), "se juega aunque la persona no esté");
            var scorers = s.TopScorers(10, other);
            Assert.That(scorers, Is.Not.Empty);
            Assert.That(scorers.All(r => s.Data.Club(r.ClubId).Division == other), Is.True);
            Assert.That(s.DivisionFixtures(other).All(f => s.Data.Club(f.HomeClubId).Division == other), Is.True);
            Assert.That(s.DivisionFixtures(other), Is.Not.Empty);
            Assert.That(s.DivisionChampions(other), Is.Empty, "todavía no terminó ninguna temporada");
        }

        [Test]
        public void Champions_AreListedOnceTheSeasonEnds()
        {
            CareerSession s = New("Rosario Central");
            int season = s.Data.Season;
            DayOutcome outcome;
            int guard = 0;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 400);
            int second = s.FirstPromoted(season), reducido = s.PromotionWinner(season);
            DivisionChampion row = s.DivisionChampions(2).Single();
            Assert.That((row.Season, row.First, row.Second), Is.EqualTo((season, second, reducido)));
            DivisionChampion first = s.DivisionChampions(1).Single();
            Assert.That(first.First, Is.EqualTo(s.ChampionOf(season, TournamentKind.Apertura)));
            Assert.That(first.Second, Is.EqualTo(s.ChampionOf(season, TournamentKind.Clausura)));
        }
    }
}
