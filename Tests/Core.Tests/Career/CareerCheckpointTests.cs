using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Revisión de mitad de temporada con la directiva.</summary>
    public class CareerCheckpointTests
    {
        [Test]
        public void OnTheCheckpointDay_TheBoardReportsOnce_PerSeason()
        {
            CareerSession s = CareerSessionTests.NewCareer(161);
            CheckpointConfig cc = s.Config.Career.Checkpoint;
            s.Data.Today = new DateTime(s.Data.Season, cc.Month, cc.Day);
            s.TestMidSeasonCheckpoint();
            s.TestMidSeasonCheckpoint();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.board_checkpoint"), Is.EqualTo(1));
            s.Data.Today = new DateTime(s.Data.Season, cc.Month, cc.Day + 1);
            s.TestMidSeasonCheckpoint();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.board_checkpoint"), Is.EqualTo(1), "otro día no revisa");
        }

        [Test]
        public void ACriticalObjectiveAtRisk_IsReported_CostsPopularity_AndTheAssistantWarns()
        {
            CareerSession s = CareerSessionTests.NewCareer(162);
            // Al empezar no hay tabla ni asistencia: el avance de los objetivos nacionales y de marca es 0.
            var risky = s.ObjectiveChecks().Where(c => c.Status == ObjectiveStatus.AtRisk && c.Objective.Priority <= ObjectivePriority.High).ToList();
            Assert.That(risky, Is.Not.Empty);
            float pop = s.Data.Manager.Popularity = 60f;
            CheckpointConfig cc = s.Config.Career.Checkpoint;
            s.Data.Today = new DateTime(s.Data.Season, cc.Month, cc.Day);
            s.TestMidSeasonCheckpoint();
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.board_checkpoint_risk"), Is.True);
            if (risky.Any(c => c.Objective.Priority == ObjectivePriority.Critical))
            {
                Assert.That(s.Data.Manager.Popularity, Is.LessThan(pop));
            }

            Assert.That(s.AssistantAdvice().Any(t => t.Key == "assistant.objective"), Is.True);
        }
    }
}
