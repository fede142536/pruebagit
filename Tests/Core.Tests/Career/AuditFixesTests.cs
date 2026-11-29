using System.Linq;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Correcciones de la auditoría: plantel vacío, retirados, ids de staff y reserva de los libres.</summary>
    public class AuditFixesTests
    {
        private static void PlaySeasons(CareerSession s, int seasons)
        {
            int finished = 0, guard = 0;
            DayOutcome last = DayOutcome.Continue;
            int target = s.Data.Season + seasons;
            while (s.Data.Season < target && guard++ < 8000)
            {
                DayOutcome o = s.AdvanceDay();
                last = o;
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
                    s.Data.Manager.Sacked = false; // el pasivo seguiría hasta el final: aquí se lo mantiene en el cargo
                }
                else if (o == DayOutcome.SeasonFinished)
                {
                    finished++;
                }
            }

            Assert.That(s.Data.Season, Is.GreaterThanOrEqualTo(target), "último: " + last + " fecha " + s.Data.Today + " cierres " + finished);
        }

        [Test]
        public void AClubLeftWithAFewPlayers_StillPlaysItsMatch_BecauseEmergencySigningsFillTheSquad()
        {
            CareerSession s = OperationsTestsAccess.New();
            foreach (var p in s.Squad(s.Data.UserClubId).Skip(5).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
            }

            foreach (var k in s.ReserveSquad(s.Data.UserClubId).ToList())
            {
                k.ClubId = null;
                k.Contract = null;
            }

            DayOutcome o;
            int guard = 0;
            do
            {
                o = s.AdvanceDay();
                if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
            }
            while (o != DayOutcome.UserMatchToday && guard++ < 200);
            Assert.That(o, Is.EqualTo(DayOutcome.UserMatchToday));
            Assert.DoesNotThrow(() => s.SimulateUserMatch());
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.GreaterThanOrEqualTo(11));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.emergency_signing"), Is.True);
        }

        [Test]
        public void TheRetiredList_SurvivesTheTextCodec()
        {
            var ops = new OperationsState();
            ops.Retired.Add(7);
            ops.Retired.Add(300);
            Assert.That(OperationsState.Parse(ops.Serialize()).Retired, Is.EquivalentTo(new[] { 7, 300 }));
        }
    }

    internal static class OperationsTestsAccess
    {
        internal static CareerSession New() => CareerSessionTests.NewCareer(11);
    }
}
