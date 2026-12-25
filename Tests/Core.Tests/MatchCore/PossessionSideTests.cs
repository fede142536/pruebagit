using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Qué botones ve el usuario: los de ataque o los de defensa.</summary>
    [TestFixture]
    public sealed class PossessionSideTests
    {
        private const int Mine = 0, Rival = 1, Nobody = PossessionSide.Nobody;
        private const float Grace = 0.5f, Step = 0.1f;

        private static PossessionSide Start(bool attacking)
        {
            var side = new PossessionSide(Mine, Grace);
            side.Reset(attacking);
            return side;
        }

        [Test]
        public void TheCarrierDecidesAtOnce()
        {
            PossessionSide side = Start(true);
            Assert.That(side.Update(Rival, Rival, Nobody, Step), Is.False);
            Assert.That(side.Update(Mine, Mine, Nobody, Step), Is.True);
        }

        [Test]
        public void MyPassInFlightKeepsAttacking()
        {
            PossessionSide side = Start(true);
            for (int i = 0; i < 30; i++)
            {
                Assert.That(side.Update(Nobody, Mine, Nobody, Step), Is.True);
            }
        }

        [Test]
        public void AShortDeflectionDoesNotChangeTheButtons()
        {
            PossessionSide side = Start(true);
            for (int i = 0; i < 4; i++)
            {
                Assert.That(side.Update(Nobody, Rival, Nobody, Step), Is.True);
            }

            Assert.That(side.Update(Mine, Mine, Nobody, Step), Is.True);
            Assert.That(side.Update(Nobody, Rival, Nobody, Step), Is.True, "la espera empieza de nuevo después de recuperarlo");
        }

        [Test]
        public void ALooseBallTheRivalTouchedEndsTheAttack()
        {
            PossessionSide side = Start(true);
            bool attacking = true;
            for (int i = 0; i < 6; i++)
            {
                attacking = side.Update(Nobody, Rival, Nobody, Step);
            }

            Assert.That(attacking, Is.False, "suelta y del rival: hacen falta CAMBIAR y PRESIÓN");
        }

        [Test]
        public void TouchingTheRivalsBallIsStillDefending()
        {
            PossessionSide side = Start(false);
            for (int i = 0; i < 30; i++)
            {
                Assert.That(side.Update(Nobody, Mine, Nobody, Step), Is.False);
            }
        }

        [Test]
        public void RestartsBelongToWhoeverTakesThem()
        {
            PossessionSide side = Start(true);
            Assert.That(side.Update(Nobody, Mine, Rival, Step), Is.False, "mi remate salió: saca el arquero rival");
            Assert.That(side.Update(Nobody, Rival, Mine, Step), Is.True, "la tiró afuera el rival: saco yo");
        }
    }
}
