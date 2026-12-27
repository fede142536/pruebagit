using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Todas las obras del club en una sola lista.</summary>
    public class ClubWorksTests
    {
        private const long Rich = 900_000_000_000;

        private static CareerSession Rebuilding(int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.Data.Finances[s.Data.UserClubId].Cash = Rich;
            Assert.That(s.ContractWork(RemodelCategory.Stands, 1), Is.EqualTo(RemodelResult.Ok));
            Assert.That(s.ContractWork(RemodelCategory.Equipment, 1), Is.EqualTo(RemodelResult.Ok));
            Assert.That(s.Finance.StartUpgrade(s.Data.UserClubId, FacilityKind.YouthAcademy, s.Data.Today), Is.True);
            Assert.That(s.StartProject(ClubProjectKind.Museum), Is.EqualTo(ProjectResult.Ok));
            return s;
        }

        private static void PlayUntil(CareerSession s, DateTime day)
        {
            for (int guard = 0; s.Data.Today < day && guard < 2000; guard++)
            {
                DayOutcome o = s.AdvanceDay();
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
                else if (o == DayOutcome.ManagerSacked)
                {
                    s.Data.Manager.Sacked = false; // solo interesa que pasen los días
                }
            }

            Assert.That(s.Data.Today, Is.EqualTo(day));
        }

        [Test]
        public void NoWorks_GiveAnEmptyList() => Assert.That(CareerSessionTests.NewCareer(701).WorksInProgress(), Is.Empty);

        [Test]
        public void StadiumFacilitiesAndProject_AreInTheSameList_SoonestFirst()
        {
            CareerSession s = Rebuilding(702);
            var works = s.WorksInProgress();
            Assert.That(works.Count, Is.EqualTo(4));
            Assert.That(works.Count(w => w.Area == ClubWorkArea.Stadium), Is.EqualTo(2));
            Assert.That(works.Select(w => w.WeeksLeft), Is.Ordered);
            Assert.That(works.All(w => w.Progress == 0f && w.Paid > 0 && w.End > s.Data.Today), Is.True);
            ClubWork museum = works.Single(w => w.Area == ClubWorkArea.Project);
            Assert.That(museum.Total, Is.EqualTo(s.ProjectStageCost(ClubProjectKind.Museum) * museum.Stages));
            Assert.That(museum.Paid, Is.EqualTo(s.ProjectStageCost(ClubProjectKind.Museum)), "un proyecto se paga por etapas");
            Assert.That(museum.End, Is.EqualTo(s.ProjectEnd(ClubProjectKind.Museum)), "la misma fecha que en la pantalla de proyectos");
            Assert.That(Rich - s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(works.Sum(w => w.Paid)), "lo pagado es lo que salió de la caja");
        }

        [Test]
        public void TheAnnouncedDay_IsTheDayTheWorkEnds()
        {
            CareerSession s = Rebuilding(703);
            ClubWork first = s.WorksInProgress()[0];
            DateTime end = first.End.Value;
            PlayUntil(s, end.AddDays(-1));

            Assert.That(s.WorksInProgress().Any(w => w.Area == first.Area && w.Kind == first.Kind), Is.True, "un día antes todavía está en obra");
            Assert.That(s.WorksInProgress().Single(w => w.Area == first.Area && w.Kind == first.Kind).Progress, Is.InRange(0.5f, 0.99f));
            PlayUntil(s, end);
            Assert.That(s.WorksInProgress().Any(w => w.Area == first.Area && w.Kind == first.Kind), Is.False, "ese día termina");
            Assert.That(s.FinishedWorks(5), Is.Not.Empty, "y queda en las terminadas");
        }

        [Test]
        public void AProjectWithoutMoney_IsShownWaiting_AndLast()
        {
            CareerSession s = Rebuilding(704);
            s.Data.Finances[s.Data.UserClubId].Cash = 0;
            int weeks = s.ProjectPlan(ClubProjectKind.Museum).WeeksPerStage;
            for (int w = 0; w < weeks; w++)
            {
                s.TestProjectsWeek();
            }

            ClubWork last = s.WorksInProgress().Last();
            Assert.That(last.Area, Is.EqualTo(ClubWorkArea.Project));
            Assert.That(last.Waiting, Is.True);
            Assert.That(last.End, Is.Null);
            Assert.That(last.Level, Is.EqualTo(2));
            Assert.That(last.Paid, Is.EqualTo(s.ProjectStageCost(ClubProjectKind.Museum)));
        }
    }
}
