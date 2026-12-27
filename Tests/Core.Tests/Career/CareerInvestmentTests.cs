using System;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Proyectos plurianuales, presión por el dinero parado y resumen de temporada.</summary>
    public class CareerInvestmentTests
    {
        private static ClubFinances Money(CareerSession s) => s.Data.Finances[s.Data.UserClubId];

        [Test]
        public void AProject_IsPaidByStages_AndEachStageGivesItsBenefit()
        {
            CareerSession s = CareerSessionTests.NewCareer(501);
            Money(s).Cash = 200_000_000_000;
            int seats = s.UserStadium.Capacity;
            Assert.That(s.StartProject(ClubProjectKind.StadiumTier), Is.EqualTo(ProjectResult.Ok));
            Assert.That(Money(s).Cash, Is.EqualTo(200_000_000_000 - s.ProjectStageCost(ClubProjectKind.StadiumTier)), "solo se paga la primera etapa");
            Assert.That(s.StartProject(ClubProjectKind.Museum), Is.EqualTo(ProjectResult.Busy), "uno por vez");
            (int stages, int weeks) = s.ProjectPlan(ClubProjectKind.StadiumTier);
            DateTime end = s.ProjectEnd(ClubProjectKind.StadiumTier).Value;
            Assert.That(end.DayOfWeek, Is.EqualTo(DayOfWeek.Monday), "las semanas de obra se cumplen los lunes");
            Assert.That((s.Data.Today.AddDays(7 * stages * weeks) - end).TotalDays, Is.InRange(0, 6), "fecha estimada con todas las etapas");
            Assert.That(s.ProjectEnd(ClubProjectKind.Museum), Is.Null, "sin empezar no hay fecha");
            for (int w = 0; w < weeks; w++)
            {
                s.TestProjectsWeek();
            }

            Assert.That(s.ProjectOf(ClubProjectKind.StadiumTier).StagesDone, Is.EqualTo(1));
            Assert.That(s.UserStadium.Capacity, Is.EqualTo(seats + s.Config.Career.Projects.SeatsPerStage));
            for (int w = 0; w < weeks * (stages - 1); w++)
            {
                s.TestProjectsWeek();
            }

            Assert.That(s.ActiveProject, Is.Null);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.project_done"), Is.True);
            Assert.That(s.StartProject(ClubProjectKind.StadiumTier), Is.EqualTo(ProjectResult.Finished));
            Assert.That(200_000_000_000 - Money(s).Cash, Is.EqualTo(stages * s.ProjectStageCost(ClubProjectKind.StadiumTier)), "se pagó cada etapa una sola vez");
        }

        [Test]
        public void WithoutMoney_TheWorkWaits_AndNeverLeavesTheClubInDebt()
        {
            CareerSession s = CareerSessionTests.NewCareer(502);
            long cost = s.ProjectStageCost(ClubProjectKind.YouthComplex);
            Money(s).Cash = cost - 1;
            Assert.That(s.StartProject(ClubProjectKind.YouthComplex), Is.EqualTo(ProjectResult.NoMoney));
            Money(s).Cash = cost;
            Assert.That(s.StartProject(ClubProjectKind.YouthComplex), Is.EqualTo(ProjectResult.Ok));
            int weeks = s.ProjectPlan(ClubProjectKind.YouthComplex).WeeksPerStage;
            for (int w = 0; w < weeks + 5; w++)
            {
                s.TestProjectsWeek();
            }

            Assert.That(Money(s).Cash, Is.Zero);
            Assert.That(s.ActiveProject.WeeksLeft, Is.Zero, "espera");
            Money(s).Cash = cost;
            s.TestProjectsWeek();
            Assert.That(s.ActiveProject.WeeksLeft, Is.EqualTo(weeks), "retoma sola");
        }

        [Test]
        public void TheTrainingGround_AndThePerformanceCentre_MakeTheSquadGrowMore()
        {
            CareerSession s = CareerSessionTests.NewCareer(503);
            Assert.That(s.FacilityGrowth(), Is.EqualTo(1f));
            s.Data.Facilities[s.Data.UserClubId][FacilityKind.TrainingGround].Level = 3;
            float ground = s.FacilityGrowth();
            Assert.That(ground, Is.GreaterThan(1f), "el predio de entrenamiento sirve para algo");
            Money(s).Cash = 200_000_000_000;
            s.StartProject(ClubProjectKind.PerformanceCentre);
            for (int w = 0; w < s.ProjectPlan(ClubProjectKind.PerformanceCentre).WeeksPerStage; w++)
            {
                s.TestProjectsWeek();
            }

            Assert.That(s.FacilityGrowth(), Is.GreaterThan(ground));
        }

        [Test]
        public void IdleMoney_IsComplainedAboutStepByStep_ButNeverSacksTheManager()
        {
            CareerSession s = CareerSessionTests.NewCareer(504);
            Money(s).Cash = 100_000_000_000;
            s.Data.Manager.Popularity = 60f;
            float relation = s.Data.Supporters.Relation;
            for (int m = 0; m < s.Config.Career.Investment.GraceMonths; m++)
            {
                Assert.That(s.TestInvestmentMonth(), Is.False, "meses de gracia");
            }

            Assert.That(s.InvestmentPressure, Is.Zero);
            for (int m = 0; m < 48; m++)
            {
                Assert.That(s.TestInvestmentMonth(), Is.True);
            }

            foreach (string key in new[] { "news.invest_board", "news.invest_fans", "news.invest_ultimatum" })
            {
                Assert.That(s.Inbox.Chronological.Count(n => n.Key == key), Is.EqualTo(1), key + ": avisa una vez al cruzar el nivel");
            }

            Assert.That(s.Data.Supporters.Relation, Is.LessThan(relation));
            Assert.That(s.Data.Manager.Popularity, Is.EqualTo(s.Config.Career.Investment.PopularityFloor));
            Assert.That(s.Config.Career.Investment.PopularityFloor, Is.GreaterThan(s.Config.Career.Board.FireThreshold));
            Assert.That(s.AssistantAdvice().Any(t => t.Key == "assistant.invest"), Is.True);
        }

        [Test]
        public void Investing_CalmsTheBoard()
        {
            CareerSession s = CareerSessionTests.NewCareer(505);
            Money(s).Cash = 100_000_000_000;
            for (int m = 0; m < s.Config.Career.Investment.GraceMonths + 6; m++)
            {
                s.TestInvestmentMonth();
            }

            Assert.That(s.InvestmentPressure, Is.GreaterThan(s.Config.Career.Investment.BoardLevel));
            Money(s).Record(s.Data.Today, FinanceCategory.Transfers, -40_000_000_000);
            for (int m = 0; m < 6; m++)
            {
                Assert.That(s.TestInvestmentMonth(), Is.False);
            }

            Assert.That(s.InvestmentPressure, Is.Zero);
            Assert.That(s.Inbox.Chronological.Any(n => n.Key == "news.invest_thanks"), Is.True);
        }

        [Test]
        public void AFinishedSeason_LeavesItsRecap_AndItSurvivesTheSave()
        {
            CareerSession s = CareerSessionTests.NewCareer(506);
            int season = s.Data.Season, club = s.Data.UserClubId;
            Assert.That(s.TakeRecap(), Is.False);
            Money(s).Cash = 60_000_000_000;
            s.StartProject(ClubProjectKind.Museum);
            DayOutcome outcome;
            int guard = 0;
            do
            {
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                    s.Data.Manager.Popularity = 100;
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 300);

            Assert.That(s.TakeRecap(), Is.True);
            Assert.That(s.TakeRecap(), Is.False, "se muestra una sola vez");
            string path = Path.Combine(Path.GetTempPath(), "resumen" + Guid.NewGuid().ToString("N") + ".potrero");
            try
            {
                s.SyncData();
                CareerFile.Save(path, s.Data);
                var loaded = new CareerSession(CareerFile.Load(path), new CareerConfigs());
                SeasonRecap r = loaded.Recaps().Single();
                Assert.That(r.Season, Is.EqualTo(season));
                Assert.That(r.ClubId, Is.EqualTo(club));
                Assert.That(r.Position, Is.InRange(1, r.Clubs));
                Assert.That(r.Won + r.Drawn + r.Lost, Is.GreaterThan(25));
                Assert.That(r.Scorer, Is.Not.Empty);
                Assert.That(r.ScorerGoals, Is.GreaterThan(0));
                Assert.That(r.BestRating, Is.InRange(4f, 10f));
                Assert.That(r.Income, Is.GreaterThan(0));
                Assert.That(r.Invested, Is.GreaterThanOrEqualTo(loaded.ProjectStageCost(ClubProjectKind.Museum)));
                Assert.That(loaded.ProjectOf(ClubProjectKind.Museum).StagesDone, Is.GreaterThanOrEqualTo(1));
                Assert.That(loaded.TakeRecap(), Is.False);
            }
            finally
            {
                File.Delete(path);
            }
        }
    }
}
