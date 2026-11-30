using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Cupos de Argentina en la Libertadores y la Sudamericana.</summary>
    public class ContinentalTests
    {
        private static readonly int[] Annual = Enumerable.Range(1, 30).ToArray(); // el club 1 es el primero de la tabla anual

        [Test]
        public void Champions_TakeTheFirstSlots_AndTheAnnualTableFillsTheRest()
        {
            ContinentalSlots s = ContinentalQualification.Compute(2027, new ContinentalConfig(), Annual, new[] { 10, 20, 15 });
            Assert.That(s.Libertadores, Is.EqualTo(new[] { 10, 20, 15, 1, 2, 3 }));
            Assert.That(s.Sudamericana, Is.EqualTo(new[] { 4, 5, 6, 7, 8, 9 }));
        }

        [Test]
        public void ARepeatedChampion_PassesTheSlotToTheNextInTheAnnualTable()
        {
            ContinentalSlots s = ContinentalQualification.Compute(2027, new ContinentalConfig(), Annual, new[] { 3, 3, 4 });
            Assert.That(s.Libertadores, Is.EqualTo(new[] { 3, 4, 1, 2, 5, 6 }));
            Assert.That(s.Libertadores.Concat(s.Sudamericana).Distinct().Count(), Is.EqualTo(12), "ningún club está en dos copas");
        }

        [Test]
        public void ACupChampionOutsideFirstDivision_DoesNotTakeASlot()
        {
            ContinentalSlots s = ContinentalQualification.Compute(2027, new ContinentalConfig(), Annual, new[] { 1, 2, 99 });
            Assert.That(s.Libertadores, Is.EqualTo(new[] { 1, 2, 3, 4, 5, 6 }));
        }

        [Test]
        public void TheSlotsCanBeSavedAndRestored()
        {
            ContinentalSlots s = ContinentalQualification.Compute(2028, new ContinentalConfig(), Annual, new[] { 7, 8, 9 });
            ContinentalSlots back = ContinentalQualification.Decode(2028, ContinentalQualification.Encode(s));
            Assert.That(back.Libertadores, Is.EqualTo(s.Libertadores));
            Assert.That(back.Sudamericana, Is.EqualTo(s.Sudamericana));
            Assert.That(ContinentalQualification.Decode(2028, "basura").Libertadores, Is.Empty);
        }

        [Test]
        public void ANewCareer_HasThe2027SlotsFromTheStart_AndTheNextSeasonIsAssignedAtTheEnd()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 9, new CareerConfigs(), false, null, 30);
            ContinentalSlots first = s.Continental(2027);
            Assert.That(first.Libertadores, Has.Count.EqualTo(6));
            Assert.That(first.Sudamericana, Has.Count.EqualTo(6));
            Assert.That(s.Continental(2028).Libertadores, Is.Empty);

            int guard = 0;
            DayOutcome outcome;
            do
            {
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 800);

            ContinentalSlots next = s.Continental(2028);
            Assert.That(next.Libertadores, Has.Count.EqualTo(6));
            Assert.That(next.Sudamericana, Has.Count.EqualTo(6));
            Assert.That(s.UserContinentalCup(2028), Is.InRange(0, 2));
        }
    }
}
