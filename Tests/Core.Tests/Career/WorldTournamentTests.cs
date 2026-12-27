using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Persistence;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>El modo Torneo con los clubes de una liga de otro país (D-316): se juega entero, sin las reglas de la liga argentina.</summary>
    public class WorldTournamentTests
    {
        private static TeamDatabase World() => new TeamDatabase { Teams = WorldLeaguesCareerTests.AllTeams() };

        private static CareerSession New(string club, string country) => CareerSession.NewGame(World(), club, 2027, 5, new CareerConfigs(), true, null, 0, country);

        [TestCase("Real Madrid", "España", 20)]
        [TestCase("Liverpool", "Inglaterra", 20)]
        [TestCase("Inter", "Italia", 20)]
        [TestCase("Flamengo", "Brasil", 20)]
        [TestCase("Peñarol", "Uruguay", 16)]
        public void TheTournament_IsPlayedByTheClubsOfThatLeague(string club, string country, int clubs)
        {
            CareerSession s = New(club, country);
            Assert.That(s.Data.Clubs, Has.Count.EqualTo(clubs), "Fortaleza, que no está en Primera, no juega");
            Assert.That(s.Data.Clubs.All(c => c.Country == country), Is.True);
            Assert.That(s.Data.Club(s.Data.UserClubId).Name, Is.EqualTo(club));
            Assert.That(s.Data.Competitions.Single().Name, Does.StartWith(s.Config.Career.World.Leagues.Single(l => l.Country == country).Name));
        }

        [Test]
        public void ItIsPlayedToTheEnd_AndSurvivesTheSave()
        {
            CareerSession s = New("Barcelona", "España");
            for (int i = 0; i < 400 && !s.TournamentOver; i++)
            {
                if (s.AdvanceToNextMatch() == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }

                if (i == 5)
                {
                    s.SyncData();
                    using var file = new MemoryStream();
                    CareerFile.Write(file, s.Data);
                    file.Position = 0;
                    s = new CareerSession(CareerFile.Read(file), s.Config);
                    s.SetMarketTeams(WorldLeaguesCareerTests.AllTeams());
                }
            }

            Assert.That(s.TournamentOver, Is.True);
            Assert.That(s.TournamentTable().All(r => r.Played == 19), Is.True);
        }

        [Test]
        public void TheBestKeeper_KeepsHisRating_WhenTheGameIsLoaded()
        {
            CareerSession s = New("Real Madrid", "España");
            Player keeper = s.Squad(s.Data.UserClubId).Where(p => p.Position == Position.Goalkeeper).OrderByDescending(s.VisibleRating).First();
            int rating = s.VisibleRating(keeper);
            Assert.That(rating, Is.GreaterThanOrEqualTo(88));
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            s = new CareerSession(CareerFile.Read(file), s.Config);
            Assert.That(s.VisibleRating(s.PlayerOf(keeper.Id)), Is.EqualTo(rating));
        }

        [Test]
        public void TheForeignQuota_IsOnlyForArgentina()
        {
            CareerSession s = New("Real Madrid", "España");
            Assert.That(s.MaxForeignersPerMatch, Is.GreaterThanOrEqualTo(30));
            Player[] best = s.Squad(s.Data.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).Take(11).ToArray();
            Assert.That(best.Count(s.IsForeign), Is.GreaterThan(5), "sin cupo, juegan los mejores");
            CareerSession home = CareerSession.NewGame(World(), "Boca Juniors", 2027, 5, new CareerConfigs(), true);
            Assert.That(home.MaxForeignersPerMatch, Is.EqualTo(home.Config.Career.MaxForeignersPerMatch));
            Assert.That(home.Data.Clubs.All(c => c.Country == TeamDefinition.ArgentineLeague), Is.True);
        }

        [Test]
        public void ACareer_StaysInArgentina()
        {
            Assert.That(() => CareerSession.NewGame(World(), "Real Madrid", 2027, 5, new CareerConfigs(), false, null, 0, "España"), Throws.ArgumentException);
        }
    }
}
