using System.Linq;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Advertencias de la directiva, reputación del DT y ofertas de trabajo (también tras un despido).</summary>
    public class CareerJobsTests
    {
        private static void PlayUserMatch(CareerSession s)
        {
            int guard = 0;
            while (guard++ < 200)
            {
                DayOutcome outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                    return;
                }

                if (outcome == DayOutcome.SeasonFinished || outcome == DayOutcome.ManagerSacked)
                {
                    return;
                }
            }
        }

        [Test]
        public void TheBoardWarnsOnlyOnce_UntilThePopularityRecovers()
        {
            CareerSession s = CareerSessionTests.NewCareer(41);
            s.Data.Manager.Popularity = s.Config.Career.Jobs.WarnPopularity + 1f;
            s.Config.Career.Board.ResultPopularity = new[] { 0f, 0f, -3f }; // cualquier resultado deja o baja: la prueba controla la popularidad
            s.Data.Manager.Popularity = s.Config.Career.Jobs.WarnPopularity - 2f;
            PlayUserMatch(s);
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.board_warning"), Is.EqualTo(1));
            PlayUserMatch(s);
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.board_warning"), Is.EqualTo(1), "no se repite mientras sigue mal");
        }

        [Test]
        public void AfterASacking_ClubsWithinReachOfferWork_AndAcceptingChangesTheClubAndResetsTheManagersState()
        {
            CareerSession s = CareerSessionTests.NewCareer(42);
            int old = s.Data.UserClubId;
            s.Data.Manager.Reputation = 80f;
            s.Data.Manager.Popularity = 0f;
            PlayUserMatch(s);
            Assert.That(s.Data.Manager.Sacked, Is.True);
            Assert.That(s.Data.Manager.Reputation, Is.LessThan(80f), "el despido cuesta reputación");
            Assert.That(s.JobOffers, Is.Not.Empty);
            Assert.That(s.JobOffers.All(o => o.ClubId != old && o.Reason == JobOfferReason.Sacked), Is.True);

            int target = s.JobOffers[0].ClubId;
            s.SetTraining(Football.Core.Management.TrainingFocus.Physical, Football.Core.Management.TrainingIntensity.Hard);
            Assert.That(s.AcceptJob(target), Is.True);
            Assert.That(s.Data.UserClubId, Is.EqualTo(target));
            Assert.That(s.Data.Manager.Sacked, Is.False);
            Assert.That(s.Data.Manager.Popularity, Is.EqualTo(s.Config.Career.Jobs.NewJobPopularity));
            Assert.That(s.JobOffers, Is.Empty);
            Assert.That(s.Training.Focus, Is.EqualTo(Football.Core.Management.TrainingFocus.Balanced), "el entrenamiento arranca de cero en el club nuevo");
            Assert.That(s.AcceptJob(old), Is.False, "ya no hay oferta de ese club");
            Assert.That(s.Squad(target), Is.Not.Empty);
            Assert.That(s.AdvanceToNextMatch(), Is.Not.EqualTo(DayOutcome.ManagerSacked));
        }

        [Test]
        public void ASeasonWellClosed_RaisesTheManagersReputation_AndAttractsBiggerClubs()
        {
            CareerSession s = CareerSessionTests.NewCareer(43, true);
            s.Data.Finances[s.Data.UserClubId].Reputation = 5;
            s.Data.Manager.Reputation = 60f;
            s.Data.Manager.Popularity = 100f;
            s.Config.Career.Board.ResultPopularity = new[] { 1f, 1f, 0f };
            s.Config.Career.Jobs.OfferPopularity = 40f; // la prueba mide las ofertas, no cuánto cae la popularidad en una temporada entera
            float before = s.Data.Manager.Reputation;
            int guard = 0;
            DayOutcome outcome;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 300);

            Assert.That(s.Data.Manager.Popularity, Is.GreaterThanOrEqualTo(s.Config.Career.Jobs.OfferPopularity));
            Assert.That(s.JobOffers, Is.Not.Empty);
            Assert.That(s.JobOffers.All(o => o.Reason == JobOfferReason.Poached && s.Data.Finances[o.ClubId].Reputation > 5), Is.True);
            Assert.That(s.Data.Manager.Reputation, Is.Not.EqualTo(before), "el cierre de la temporada mueve la reputación");
            s.DeclineJobOffers();
            Assert.That(s.JobOffers, Is.Empty);
        }
    }
}
