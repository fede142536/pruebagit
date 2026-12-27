using Football.Core.Career;
using Football.Core.Domain;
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
            s.TestRestoreInstructions();
            Assert.That(s.Instructions.Tempo, Is.EqualTo(0.8f).Within(1e-5f));
            Assert.That(s.Instructions.AttackFocus, Is.EqualTo(1f));
            Assert.That(s.Instructions.OffsideTrap, Is.True);
            Assert.That(s.Instructions.CounterAttack, Is.False);
        }

        [Test]
        public void ThePlaysOfTheDeadBall_AreSavedWithTheInstructions_AndOldSavesStillLoad()
        {
            CareerSession s = CareerSessionTests.NewCareer(113);
            s.SetInstructions(0.8f, 1f, false, true, 0.3f);
            s.SetSetPieces(CornerRoutine.FarPost, FreeKickRoutine.Cross, SetPieceMarking.ManToMan);
            s.TestRestoreInstructions();
            Assert.That(s.Instructions.Corners, Is.EqualTo(CornerRoutine.FarPost));
            Assert.That(s.Instructions.FreeKicks, Is.EqualTo(FreeKickRoutine.Cross));
            Assert.That(s.Instructions.Marking, Is.EqualTo(SetPieceMarking.ManToMan));
            Assert.That(s.Instructions.Tempo, Is.EqualTo(0.8f).Within(1e-5f));

            s.Data.Ops.Blobs["instructions"] = "0.25|-1|1|0|0.5"; // como la guardaban las versiones de antes
            s.TestRestoreInstructions();
            Assert.That(s.Instructions.Tempo, Is.EqualTo(0.25f));
            Assert.That(s.Instructions.CounterAttack, Is.True);
            Assert.That(s.Instructions.Corners, Is.EqualTo(CornerRoutine.Mixed));
        }

        [Test]
        public void AnAutomaticRole_IsTheOneOfTheStyle_AndAChosenOneRules()
        {
            CareerSession s = CareerSessionTests.NewCareer(114);
            s.Data.Tactics.Style = "High Press";
            Assert.That(s.UserStyle().MidfieldDuty, Is.EqualTo(PlayerDuty.BallWinner), "automático: el que marca el estilo");
            Assert.That(s.UserStyle().FullbackDuty, Is.EqualTo(PlayerDuty.WingBack));
            s.Data.Tactics.FullbackDuty = PlayerDuty.Defensive;
            Assert.That(s.UserStyle().FullbackDuty, Is.EqualTo(PlayerDuty.Defensive));
            s.Data.Tactics.Style = "Counter Attack";
            Assert.That(s.UserStyle().CounterAttack, Is.True, "el estilo de contraataque sale rápido aunque no se pida aparte");
        }
    }
}
