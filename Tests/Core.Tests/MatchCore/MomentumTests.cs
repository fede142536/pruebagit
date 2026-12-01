using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El «momento» del partido: sube con las jugadas de ataque, baja solo y no toca la simulación.</summary>
    public sealed class MomentumTests
    {
        [Test]
        public void ShotsAndGoals_PushTheTeamAndCoolDownOverTime()
        {
            var m = new MatchMomentum(new MomentumConfig());
            m.OnEvent(MatchEventType.Shot, 0);
            m.OnEvent(MatchEventType.Corner, 0);
            Assert.That(m.Of(0), Is.GreaterThan(0.1f));
            Assert.That(m.Balance, Is.GreaterThan(0f));

            float before = m.Of(0);
            for (int i = 0; i < 60 * 45; i++)
            {
                m.Update(1f / 60f, -1, 0f);
            }

            Assert.That(m.Of(0), Is.EqualTo(before * 0.5f).Within(0.02f), "a la vida media cae a la mitad");
        }

        [Test]
        public void ASave_CreditsTheAttackingTeam_AndAGoalShiftsTheBalance()
        {
            var m = new MatchMomentum(new MomentumConfig());
            m.OnEvent(MatchEventType.Save, 1); // el arquero del equipo 1 ataja: atacaba el 0
            Assert.That(m.Of(0), Is.GreaterThan(0f));
            Assert.That(m.Of(1), Is.EqualTo(0f));

            m.OnEvent(MatchEventType.Goal, 1);
            Assert.That(m.Balance, Is.LessThan(0f), "tras el gol del 1 domina el 1");
            Assert.That(m.Of(0), Is.EqualTo(0f), "el gol le quita el empuje al rival");
        }

        [Test]
        public void HoldingTheBallInTheFinalThird_BuildsMomentumSlowly()
        {
            var cfg = new MomentumConfig();
            var m = new MatchMomentum(cfg);
            for (int i = 0; i < 60 * 10; i++)
            {
                m.Update(1f / 60f, 0, cfg.FinalThirdProgress + 0.1f);
            }

            Assert.That(m.Of(0), Is.GreaterThan(0.1f));
            Assert.That(m.Of(1), Is.EqualTo(0f));
        }

        [Test]
        public void TheEngineKeepsItsOwnMomentum_ThatNeverChangesTheMatch()
        {
            MatchEngine e = SubstitutionTests.NewMatch(5);
            e.TestBeginOpenPlay();
            for (int i = 0; i < 60 * 30; i++)
            {
                e.Tick();
            }

            Assert.That(e.Momentum.Balance, Is.InRange(-1f, 1f));
            var snapshot = new MatchSnapshot();
            snapshot.CopyFrom(e);
            Assert.That(snapshot.MomentumBalance, Is.EqualTo(e.Momentum.Balance));
        }
    }
}
