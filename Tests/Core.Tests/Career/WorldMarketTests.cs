using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Fichar en las ligas de otros países (D-315): se puede, pero las figuras que juegan a un nivel mucho más alto no aceptan venir.</summary>
    public class WorldMarketTests
    {
        private static int Rating(Player p) => (int)System.Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position));

        private static CareerSession Rich()
        {
            CareerSession s = WorldLeaguesCareerTests.New(c => c.Career.MaxForeignersPerClub = 40);
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.TransferBudget = f.Cash = 900_000_000_000_000;
            f.WeeklyWageBudget = long.MaxValue / 4;
            return s;
        }

        private static List<Player> From(CareerSession s, string country) =>
            s.Search(new MarketQuery { League = new MarketLeague(MarketLeagueKind.Country, country) });

        [Test]
        public void TheFiveLeagues_AreInTheMarket()
        {
            CareerSession s = Rich();
            string[] countries = s.MarketLeagues().Where(l => l.Kind == MarketLeagueKind.Country).Select(l => l.Country).ToArray();
            Assert.That(countries, Is.SupersetOf(new[] { "Brasil", "Uruguay", "España", "Inglaterra", "Italia" }));
            foreach (string country in new[] { "España", "Inglaterra", "Italia" })
            {
                Assert.That(s.MarketClubs(new MarketLeague(MarketLeagueKind.Country, country)), Has.Count.EqualTo(20), country);
            }
        }

        [Test]
        public void AStarOfEurope_DoesNotCome_ForAnyMoney()
        {
            CareerSession s = Rich();
            Player star = From(s, "España").First();
            Assert.That(Rating(star), Is.GreaterThanOrEqualTo(85));
            Assert.That(s.WouldRefuseToCome(star), Is.True);
            Assert.That(s.CheckOffer(star.Id, 1_000_000_000_000), Is.EqualTo(OfferBlock.NotInterested));
            Assert.That(s.BuyByClause(star.Id), Is.False);
            Assert.That(s.RequestLoan(star.Id, 1f, false), Is.EqualTo(DealOutcome.NotInterested));
        }

        [Test]
        public void TheStarsOfTheWorld_CostAccordingly_AndTheArgentineMarketDoesNotMove()
        {
            CareerSession s = Rich();
            var flat = new Football.Core.Management.TransferMarket(new Football.Core.Management.ManagementConfig { EliteValuePerRating = 0f });
            Player star = From(s, "España").Concat(From(s, "Inglaterra")).OrderByDescending(Rating).First();
            Assert.That(s.MarketValueOf(star), Is.GreaterThan(4 * flat.Value(star, s.Data.Today)), star.LastName);
            Player[] home = s.Data.Clubs.SelectMany(c => s.Squad(c.Id)).ToArray();
            Assert.That(home.Count(p => s.MarketValueOf(p) > 1.05 * flat.Value(p, s.Data.Today)), Is.LessThanOrEqualTo(home.Length / 100), "la economía de la liga argentina queda como estaba");
        }

        [Test]
        public void APlayerOfOurLevel_Comes()
        {
            CareerSession s = Rich();
            foreach (string country in new[] { "España", "Inglaterra", "Italia", "Brasil", "Uruguay" })
            {
                Player p = From(s, country).First(x => !s.WouldRefuseToCome(x) && x.Contract.ReleaseClause > 0);
                Assert.That(s.CheckOffer(p.Id, 1), Is.EqualTo(OfferBlock.None), country);
                Assert.That(s.BuyByClause(p.Id), Is.True, country);
            }
        }

        [Test]
        public void TheYearsAndTheWayHome_BringThemCloser()
        {
            CareerSession s = Rich();
            Player[] all = new[] { "España", "Inglaterra", "Italia" }.SelectMany(c => From(s, c)).ToArray();
            Player young = all.First(p => s.IsForeign(p) && p.AgeOn(s.Data.Today) <= 28), old = all.First(p => s.IsForeign(p) && p.AgeOn(s.Data.Today) >= 34);
            Player argentine = all.First(p => !s.IsForeign(p) && p.AgeOn(s.Data.Today) <= 28);
            Assert.That(s.HighestRatingThatComes(old), Is.GreaterThanOrEqualTo(s.HighestRatingThatComes(young) + 4));
            Assert.That(s.HighestRatingThatComes(argentine), Is.EqualTo(s.HighestRatingThatComes(young) + 3));
        }

        [Test]
        public void PlayersOfTheOwnCountry_NeverRefuseBecauseOfTheLeague()
        {
            CareerSession s = Rich();
            IEnumerable<Player> home = s.Search(new MarketQuery { League = new MarketLeague(MarketLeagueKind.FirstDivision) })
                .Concat(s.Search(new MarketQuery { League = new MarketLeague(MarketLeagueKind.SecondDivision) }));
            Assert.That(home.Any(p => s.WhyWontCome(p) == WontComeReason.HigherLevel), Is.False);
        }

        [Test]
        public void SearchingTheWholeWorld_IsQuick()
        {
            CareerSession s = Rich();
            s.Search(new MarketQuery()); // la primera vez arma los planteles
            Stopwatch watch = Stopwatch.StartNew();
            List<Player> found = s.Search(new MarketQuery());
            watch.Stop();
            TestContext.Out.WriteLine($"{found.Count} jugadores en {watch.Elapsed.TotalMilliseconds:0.0} ms; valor del mejor {s.Market.Value(found[0], s.Data.Today) / 1e9:0.0} mil M de pesos, media {Rating(found[0])}");
            Assert.That(watch.Elapsed.TotalMilliseconds, Is.LessThan(400.0));
        }
    }
}
