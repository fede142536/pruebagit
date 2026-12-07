using System;
using System.Linq;
using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Simulación de la carrera desde el calendario: por fecha, por partidos, hasta fin de temporada o varias temporadas.</summary>
    [TestFixture]
    public class CareerSimulationTests
    {
        /// <summary>Quita lo que frena la simulación para medir el avance en sí (los eventos y el sponsor se prueban aparte).</summary>
        private static CareerSession Quiet(int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.Data.Manager.Sacked = false;
            return s;
        }

        [Test]
        public void UntilDate_StopsOnThatDate_AndPlaysTheMatchesInBetween()
        {
            CareerSession s = Quiet(51);
            DateTime target = s.Data.Today.AddDays(30);
            SimulationSummary r = s.Simulate(SimulationGoal.UntilDate, 0, target);
            if (r.Stop == SimulationStop.Reached)
            {
                Assert.That(s.Data.Today, Is.EqualTo(target).Or.GreaterThanOrEqualTo(target));
            }

            Assert.That(r.Stop, Is.AnyOf(SimulationStop.Reached, SimulationStop.Event));
            Assert.That(s.Data.Today, Is.LessThanOrEqualTo(target));
            Assert.That(r.Matches, Is.GreaterThan(0), "en 30 días el club juega");
            Assert.That(r.Wins + r.Draws + r.Losses, Is.EqualTo(r.Matches));
        }

        [Test]
        public void Matches_StopsAfterTheRequestedAmount()
        {
            CareerSession s = Quiet(52);
            SimulationSummary r = s.Simulate(SimulationGoal.Matches, 3);
            Assert.That(r.Stop, Is.AnyOf(SimulationStop.Reached, SimulationStop.Event));
            if (r.Stop == SimulationStop.Reached)
            {
                Assert.That(r.Matches, Is.EqualTo(3));
            }
        }

        [Test]
        public void EndOfSeason_FinishesTheSeason()
        {
            for (int seed = 53; seed < 56; seed++)
            {
                CareerSession s = Quiet(seed);
                int season = s.Data.Season;
                SimulationSummary r = null;
                for (int guard = 0; guard < 40; guard++)
                {
                    r = s.Simulate(SimulationGoal.EndOfSeason);
                    if (r.Stop != SimulationStop.Event)
                    {
                        break;
                    }

                    ResolveEvent(s);
                }

                Assert.That(r.Stop, Is.AnyOf(SimulationStop.Reached, SimulationStop.Sacked), "seed " + seed);
                if (r.Stop == SimulationStop.Reached)
                {
                    Assert.That(r.SeasonsFinished, Is.EqualTo(1));
                    Assert.That(s.Data.Season, Is.GreaterThan(season));
                }
            }
        }

        [Test]
        public void SeasonsInARow_StopWhenTheUserMustDecide_AndCanResume()
        {
            CareerSession s = Quiet(57);
            int finished = 0;
            for (int guard = 0; guard < 80 && finished < 2; guard++)
            {
                SimulationSummary r = s.Simulate(SimulationGoal.Seasons, 2 - finished);
                finished += r.SeasonsFinished;
                if (r.Stop == SimulationStop.Event)
                {
                    ResolveEvent(s);
                }
                else if (r.Stop == SimulationStop.SponsorChoice)
                {
                    s.Sponsors.Decline();
                }
                else if (r.Stop == SimulationStop.Sacked)
                {
                    break;
                }
                else
                {
                    Assert.That(r.Stop, Is.EqualTo(SimulationStop.Reached));
                }
            }

            Assert.That(finished >= 2 || s.Data.Manager.Sacked, Is.True);
        }

        private static void ResolveEvent(CareerSession s)
        {
            if (s.Events.Pending != null)
            {
                s.Events.Resolve(0);
            }
        }
    }
}
