using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Córner de la persona (D-288): la carga lleva el centro del primer palo al segundo y cae donde marca el aro. Antes casi todos caían antes del
    /// primer palo y PASE la mandaba fuerte y por el piso a un defensor.
    /// </summary>
    public class HumanCornerTests
    {
        private const int Corners = 60;

        private static MatchEngine Waiting(ulong seed, float side = 1f, bool freeKick = false)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            e.TestStartSetPiece(freeKick ? RestartKind.FreeKick : RestartKind.Corner, 0,
                freeKick ? new Vec2(dir * 34f, side * 27f) : new Vec2(dir * e.Pitch.HalfLength, side * e.Pitch.HalfWidth));
            for (int i = 0; i < 60 * 12 && !e.AwaitingHumanRestart; i++)
            {
                e.Tick();
            }

            Assert.That(e.AwaitingHumanRestart, Is.True);
            return e;
        }

        /// <summary>Metros desde el palo más cercano al córner hacia el otro, a la altura de la cabeza (NaN si salió rasante).</summary>
        private static float[] Drops(MatchInput order, float side = 1f, bool freeKick = false)
        {
            var drops = new float[Corners];
            for (int s = 0; s < Corners; s++)
            {
                MatchEngine e = Waiting((ulong)s + 1, side, freeKick);
                e.SetInput(0, order);
                for (int i = 0; i < 240 && e.Phase != MatchPhase.Playing; i++)
                {
                    e.Tick();
                    e.SetInput(0, default);
                }

                drops[s] = BallPhysics.DropTo(e.Ball, e.Config.Ball, e.Config.Aerial.ContactHeight, 1f / 60f, out Vec2 at, out _) ? e.Pitch.GoalHalfWidth - side * at.Y : float.NaN;
            }

            return drops;
        }

        [TestCase(1f, false)]
        [TestCase(-1f, false)]
        [TestCase(1f, true)]
        public void TheCharge_TakesTheCrossFromTheNearPostToTheFarPost(float side, bool freeKick)
        {
            float[] near = Drops(new MatchInput { Cross = true, CrossPower = 0.15f }, side, freeKick), middle = Drops(new MatchInput { Cross = true, CrossPower = 0.5f }, side, freeKick),
                far = Drops(new MatchInput { Cross = true, CrossPower = 0.85f }, side, freeKick);
            TestContext.Out.WriteLine($"desde el primer palo: poca carga {near.Average():F1} m · media {middle.Average():F1} · mucha {far.Average():F1} (el segundo palo está a 7,3)");
            Assert.That(near.Average(), Is.InRange(-2f, 2.2f), "al primer palo");
            Assert.That(middle.Average(), Is.InRange(2.4f, 5f), "al medio");
            Assert.That(far.Average(), Is.InRange(5.6f, 9.5f), "al segundo palo");
        }

        [Test]
        public void Pass_InACorner_IsAlsoACross_NotAHardBallAlongTheGround()
        {
            float[] tap = Drops(new MatchInput { Pass = true }), held = Drops(new MatchInput { Pass = true, PassPower = 0.85f });
            Assert.That(tap.Count(float.IsNaN), Is.Zero, "un toque de PASE va por arriba a un compañero");
            Assert.That(held.Count(float.IsNaN), Is.Zero);
            Assert.That(held.Average(), Is.GreaterThan(5.6f), "y cargado llega al segundo palo");
        }

        [Test]
        public void TheRing_ShowsWhereTheCrossDrops()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = Waiting(seed);
                Assert.That(e.TryGetCrossSpot(0, 0.8f, out Vec2 spot), Is.True);
                Assert.That(e.TryGetCrossSpot(1, 0.8f, out _), Is.False, "solo el que saca");
                e.SetInput(0, new MatchInput { Cross = true, CrossPower = 0.8f });
                for (int i = 0; i < 240 && e.Phase != MatchPhase.Playing; i++)
                {
                    e.Tick();
                    e.SetInput(0, default);
                }

                BallPhysics.DropTo(e.Ball, e.Config.Ball, e.Config.Aerial.ContactHeight, 1f / 60f, out Vec2 at, out _);
                Assert.That(Vec2.Distance(at, spot), Is.LessThan(4f), $"semilla {seed}: marcaba {spot.X:F1} {spot.Y:F1} y cayó en {at.X:F1} {at.Y:F1}");
            }
        }
    }
}
