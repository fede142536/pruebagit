using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    public class ArgentineCupTests
    {
        [TestCase(false, 2026)]
        [TestCase(true, 2026)]
        [TestCase(false, 2027)]
        [TestCase(true, 2027)]
        public void CopaArgentina_HasSixtyFourUniqueClubsAndNeutralVenues_AfterSaving(bool vintage, int season)
        {
            CareerConfigs configs = CareerSessionTests.Patient();
            CareerSession original = CareerSession.NewGame(vintage ? CareerSessionTests.Vintage() : CareerSessionTests.Argentina(),
                "Rosario Central", season, 141, configs, primeraSize: vintage ? 20 : 0);
            Assert.That(original.TestNextPlayerId, Is.GreaterThan(original.Data.Players.Keys.Max()));
            using var save = new MemoryStream();
            original.SyncData();
            CareerFile.Write(save, original.Data);
            save.Position = 0;
            var session = new CareerSession(CareerFile.Read(save), configs);
            var round = session.CupFixtures(season, 1);
            var clubs = round.SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }).Select(session.Data.Club).ToList();
            Assert.That(round, Has.Count.EqualTo(32));
            Assert.That(clubs.Select(c => c.Id).Distinct().Count(), Is.EqualTo(64));
            Assert.That(clubs.Select(c => c.Name), Does.Contain(season == 2026 ? "Real Pilar" : "Excursionistas")
                .And.Contain(season == 2026 ? "Claypole" : "Cañuelas").And.Contain("Olimpo"));
            Assert.That(session.CupByesOf(season, 1), Is.Empty);
            Assert.That(round.All(f => session.DomesticNeutralVenue(f) && session.ConditionsOf(f).PitchWear == 0f && session.HomeSupport(f) == 0f), Is.True);
            Assert.That(session.TournamentTable(), Has.Count.EqualTo(vintage ? 20 : 30));
            Assert.That(session.JobInterestClubs().Any(c => c.Name == "Olimpo"), Is.False);
        }

        [Test]
        public void CopaArgentina_DrawUsesPenaltiesAndKeepsTheBracket()
        {
            CareerSession session = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2026, 141, CareerSessionTests.Patient());
            Fixture pending = null;
            for (int i = 0; i < 15; i++)
            {
                Assert.That(session.AdvanceToNextMatch(), Is.EqualTo(DayOutcome.UserMatchToday));
                pending = session.PendingUserFixture;
                if (session.CopaArgentinaMatch(pending)) break;
                session.SimulateUserMatch();
            }

            Assert.That(session.CopaArgentinaMatch(pending), Is.True);
            session.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
            var engine = new MatchEngine(new MatchConfig(), new Football.Core.Common.SeededRandom(12), home, away);
            MatchReport report = engine.BuildReport(); // informe empatado, sin minutos de prórroga
            session.CompleteUserMatch(report);
            Assert.That(pending.HomePenalties.HasValue && pending.AwayPenalties.HasValue, Is.True);
            Assert.That(report.ExtraTime, Is.False);
            var winners = session.CupFixtures(2026, 1).Select(session.CupWinner).ToList();
            Assert.That(winners.All(id => id > 0), Is.True);
            Assert.That(session.CupFixtures(2026, 2).SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }), Is.EqualTo(winners));
        }

        [TestCase(TournamentKind.TrofeoCampeones)]
        [TestCase(TournamentKind.SupercopaArgentina)]
        [TestCase(TournamentKind.SupercopaInternacional)]
        public void FinalsBetweenChampions_AreNeutralOnTheirOnlyRound(TournamentKind kind)
        {
            CareerSession session = CareerSessionTests.NewCareer();
            var fixture = new Fixture { Id = 1000, Round = 1, CompetitionId = CompetitionInfo.IdOf(2027, kind) };
            Assert.That(session.IsCupFinal(fixture), Is.True);
            Assert.That(session.DomesticCupStadium(fixture), Is.Not.Null);
        }
    }
}
