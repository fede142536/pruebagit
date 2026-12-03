using Football.Core.Career;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Instrucciones tácticas finas en la carrera.</summary>
    public class CareerInstructionsTests
    {
        [Test]
        public void TheInstructionsReachTheUserStyle_AndAreClamped()
        {
            CareerSession s = CareerSessionTests.NewCareer(111);
            Assert.That(s.UserStyle().Tempo, Is.EqualTo(0.5f));
            s.SetInstructions(2f, -3f, true, true, 0.7f);
            var style = s.UserStyle();
            Assert.That(style.Tempo, Is.EqualTo(1f));
            Assert.That(style.AttackFocus, Is.EqualTo(-1f));
            Assert.That(style.CounterAttack && style.OffsideTrap, Is.True);
            Assert.That(style.TimeWasting, Is.EqualTo(0.7f).Within(1e-5f));
        }

        [Test]
        public void TheInstructionsAreSavedInTheBlob_AndRestored()
        {
            CareerSession s = CareerSessionTests.NewCareer(112);
            s.SetInstructions(0.8f, 1f, false, true, 0.3f);
            string saved = s.Data.Ops.Blobs["instructions"];
            s.SetInstructions(0.1f, 0f, true, false, 0f);
            s.Data.Ops.Blobs["instructions"] = saved;
            s.TestRoundTripCallups();
            s.TestRestoreInstructions();
            Assert.That(s.Instructions.Tempo, Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(s.Instructions.AttackFocus, Is.EqualTo(1f));
            Assert.That(s.Instructions.OffsideTrap, Is.True);
            Assert.That(s.Instructions.CounterAttack, Is.False);
        }
    }
}
