using System.Linq;
using Football.Core.Competitions;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Competitions
{
    /// <summary>Los clubes extranjeros de las copas pueden jugarse como amistosos.</summary>
    public class ForeignClubTeamsTests
    {
        [Test]
        public void EveryDefaultCupClub_BecomesAValidTeamThatCanBeBuiltAndPlayed()
        {
            ForeignClub[] clubs = new ContinentalConfig().Clubs;
            Assert.That(clubs.Length, Is.GreaterThan(20));
            foreach (ForeignClub club in clubs)
            {
                Football.Core.Data.TeamDefinition team = ForeignClubTeams.Build(club);
                Assert.That(TeamBuilder.Validate(team), Is.Null, club.Name);
                Assert.That(team.IsForeign, Is.True, club.Name);
                Assert.That(team.CupIndex, Is.EqualTo(club.Cup), club.Name);
                Assert.That(TeamBuilder.LineupRating(team), Is.EqualTo(club.Strength).Within(6f), club.Name + ": la media del once sigue la fuerza del club");
            }
        }

        [Test]
        public void TheTeamIsTheSameEveryTime_AndStrongerClubsRateHigher()
        {
            var weak = new ForeignClub { Name = "Club Débil", Country = "Chile", Strength = 55f, Cup = 1 };
            var strong = new ForeignClub { Name = "Club Fuerte", Country = "Brasil", Strength = 78f, Cup = 0 };
            Assert.That(TeamBuilder.LineupRating(ForeignClubTeams.Build(weak)), Is.EqualTo(TeamBuilder.LineupRating(ForeignClubTeams.Build(weak))));
            Assert.That(TeamBuilder.LineupRating(ForeignClubTeams.Build(strong)), Is.GreaterThan(TeamBuilder.LineupRating(ForeignClubTeams.Build(weak)) + 15f));
            Assert.That(ForeignClubTeams.Build(strong).Players.Select(p => p.Nationality).Distinct().Single(), Is.EqualTo("BRA"));
        }
    }
}
