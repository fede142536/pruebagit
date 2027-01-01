using System;
using Football.Core.Common;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Recepción moviendo el joystick: antes alcanzaba un paso para que el pase le pasara a un metro (0 % recibidos corriendo al costado).</summary>
    public sealed class ReceptionTests
    {
        private const int Passes = 120, StickAfter = 12; // la persona tarda dos décimas en mover el joystick
        private const float Seconds = 6f;

        [TestCase(0f, 0f, false, TestName = "Reception_StandingStill")]
        [TestCase(180f, 1f, false, TestName = "Reception_TowardsTheBall")]
        [TestCase(135f, 1f, false, TestName = "Reception_TowardsTheBallAndAside")]
        [TestCase(90f, 1f, false, TestName = "Reception_Aside")]
        [TestCase(90f, 1f, true, TestName = "Reception_AsideSprinting")]
        [TestCase(90f, 0.4f, false, TestName = "Reception_BarelyAside")]
        [TestCase(45f, 1f, false, TestName = "Reception_ForwardAndAside")]
        [TestCase(0f, 1f, false, TestName = "Reception_Forward")]
        [TestCase(0f, 1f, true, TestName = "Reception_ForwardSprinting")]
        public void ReceivesThePass_WhereverTheStickPoints(float degrees, float size, bool sprint)
        {
            int got = 0, played = 0;
            double seconds = 0;
            for (ulong seed = 1; seed <= Passes; seed++)
            {
                if (!Play(seed, degrees, size, sprint, out bool received, out int ticks, out _))
                {
                    continue;
                }

                played++;
                got += received ? 1 : 0;
                seconds += received ? ticks / 60.0 : 0;
            }

            TestContext.Out.WriteLine($"recibe {got} de {played}, tarda {seconds / Math.Max(1, got):0.00} s");
            Assert.That(played, Is.GreaterThan(Passes / 2));
            Assert.That(got / (double)played, Is.GreaterThanOrEqualTo(0.95));
            Assert.That(seconds / got, Is.LessThan(1.8), "no se escapa de la pelota");
        }

        [Test]
        public void StickForward_ReceivesItOnTheRunFurtherAhead()
        {
            double still = 0, forward = 0;
            for (ulong seed = 1; seed <= Passes; seed++)
            {
                if (Play(seed, 0f, 0f, false, out bool a, out _, out float near) && Play(seed, 0f, 1f, true, out bool b, out _, out float far) && a && b)
                {
                    still += near;
                    forward += far;
                }
            }

            TestContext.Out.WriteLine($"quieto a {still / Passes:0.0} m del pasador; hacia adelante a {forward / Passes:0.0} m");
            Assert.That(forward / Passes, Is.GreaterThan(still / Passes + 2.0));
        }

        /// <summary>Pase real de la persona a un compañero, sin rivales cerca; el ángulo del joystick se mide desde la línea del pase.</summary>
        private static bool Play(ulong seed, float degrees, float size, bool sprint, out bool received, out int ticks, out float along)
        {
            var rng = new SeededRandom(seed * 7919 + 5);
            MatchEngine e = Alone(seed, out MatchPlayer passer, out MatchPlayer receiver);
            received = false;
            ticks = 0;
            along = 0f;
            float line = rng.NextFloat() * 2f * MathF.PI, distance = 8f + 14f * rng.NextFloat();
            Vec2 way = Vec2.FromAngle(line), from = way * (-0.5f * distance);
            e.TestPlace(passer, from);
            e.TestPlace(receiver, from + way * distance);
            receiver.Heading = rng.NextFloat() * 6.28f;
            receiver.Speed = 3f * rng.NextFloat();
            passer.Heading = line;
            e.TestGiveBall(passer);
            e.Teams[0].Controlled = passer;
            e.SetInput(0, new MatchInput { Move = way, Pass = true });
            Vec2 stick = Vec2.FromAngle(line + (rng.NextFloat() < 0.5f ? 1f : -1f) * degrees * MathF.PI / 180f) * size;
            bool left = false;
            for (int i = 0; i < Seconds * 60f; i++)
            {
                e.Tick();
                if (!left)
                {
                    left = e.Owner == null;
                    if (left && e.TestPassTarget != receiver)
                    {
                        return false;
                    }

                    continue;
                }

                if (++ticks > StickAfter)
                {
                    e.SetInput(0, new MatchInput { Move = stick, Sprint = sprint });
                }

                if (e.Owner != null || e.Phase != MatchPhase.Playing)
                {
                    received = e.Owner == receiver;
                    along = Vec2.Dot(receiver.Pos - from, way);
                    return true;
                }
            }

            return true;
        }

        private static MatchEngine Alone(ulong seed, out MatchPlayer passer, out MatchPlayer receiver)
        {
            MatchEngine e = SubstitutionTests.NewMatch(seed);
            e.TestBeginOpenPlay();
            passer = e.Teams[0].Players[6];
            receiver = e.Teams[0].Players[7];
            foreach (MatchPlayer p in e.Players)
            {
                if (p != passer && p != receiver)
                {
                    e.TestPlace(p, new Vec2(p.Team == 0 ? -40f : 44f, p.Slot * 5f - 25f));
                }
            }

            return e;
        }

        [Test]
        public void FirstTouch_UsesTheStickAndKeepsTheBallCloseWithoutIt()
        {
            (float y, float offset) Receive(Vec2 stick)
            {
                MatchEngine e = Alone(5, out MatchPlayer passer, out MatchPlayer receiver);
                e.Config.Player.MiscontrolChance = 0f;
                e.TestPlace(passer, new Vec2(-9f, 0f));
                e.TestPlace(receiver, Vec2.Zero);
                receiver.Heading = 0f;
                e.Teams[0].Controlled = receiver;
                e.TestPlaceBall(new Vec3(-3f, 0f, 0f), new Vec3(10f, 0f, 0f), passer);
                e.TestMarkPass(passer, receiver);
                for (int i = 0; i < 70 && e.Owner == null; i++)
                {
                    e.SetInput(0, new MatchInput { Move = stick });
                    e.Tick();
                }
                Assert.That(e.Owner, Is.SameAs(receiver));
                for (int i = 0; i < 10; i++) e.Tick();
                Vec2 touch = e.Ball.Pos.Horizontal - receiver.Pos;
                return (touch.Y, touch.Length);
            }

            var quiet = Receive(Vec2.Zero);
            var turn = Receive(new Vec2(0f, 1f));
            Assert.That(turn.y - quiet.y, Is.GreaterThan(0.13f));
            Assert.That(quiet.offset, Is.LessThan(turn.offset));
        }

        [Test]
        public void HardPassFromATeammate_IsStillControlled()
        {
            int got = 0;
            for (ulong seed = 1; seed <= 60; seed++)
            {
                MatchEngine e = Alone(seed, out MatchPlayer passer, out MatchPlayer p);
                e.TestPlace(passer, new Vec2(-20f, 0f));
                e.TestPlace(p, new Vec2(0f, 0f));
                e.Teams[0].Controlled = p;
                e.TestPlaceBall(new Vec3(-8f, 0f, 0.11f), new Vec3(18f, 0f, 0f), passer);
                e.TestMarkPass(passer, p);
                for (int i = 0; i < 60 && e.Owner == null; i++)
                {
                    e.SetInput(0, new MatchInput { Move = new Vec2(0f, 1f) });
                    e.Tick();
                }

                got += e.Owner == p ? 1 : 0;
            }

            Assert.That(got, Is.GreaterThanOrEqualTo(48), "recibe un pase fuerte (18 m/s)");
        }

        [Test]
        public void LooseBallOneStepAway_IsCollectedOnTheWay()
        {
            MatchEngine e = LooseBall(false, out MatchPlayer p);
            Assert.That(Run(e, p, new Vec2(1f, 0f), 60), Is.True, "corre hacia adelante y la pelota cruza a metro y medio");
        }

        [Test]
        public void LooseBall_StickPointingAway_IsLeftAlone()
        {
            MatchEngine e = LooseBall(false, out MatchPlayer p);
            p.Heading = MathF.PI;
            Assert.That(Run(e, p, new Vec2(-1f, 0f), 45), Is.False);
            Assert.That(p.Pos.X, Is.LessThan(-1.5f), "va para donde apunta el joystick");
        }

        [Test]
        public void RivalPass_IsNotCutByItself()
        {
            MatchEngine e = LooseBall(true, out MatchPlayer p);
            Run(e, p, new Vec2(1f, 0f), 20);
            Assert.That(p.Pos.Y, Is.EqualTo(0f).Within(0.05f), "para cortar un pase del rival hay que ir con el joystick");
        }

        private static MatchEngine LooseBall(bool rivalPass, out MatchPlayer p)
        {
            MatchEngine e = Alone(7, out MatchPlayer passer, out p);
            e.TestPlace(passer, new Vec2(-30f, 20f));
            e.TestPlace(p, new Vec2(0f, 0f));
            p.Heading = 0f;
            e.Teams[0].Controlled = p;
            MatchPlayer rival = e.Teams[1].Players[5];
            e.TestPlaceBall(new Vec3(3f, 2.6f, 0.11f), new Vec3(0f, -1.5f, 0f), rival);
            if (rivalPass)
            {
                e.TestMarkPass(rival, e.Teams[1].Players[6]);
            }

            return e;
        }

        private static bool Run(MatchEngine e, MatchPlayer p, Vec2 stick, int ticks)
        {
            for (int i = 0; i < ticks && e.Owner != p; i++)
            {
                e.SetInput(0, new MatchInput { Move = stick });
                e.Tick();
            }

            return e.Owner == p;
        }

        [Test]
        public void ReceiverInOffside_CanLetItGo()
        {
            MatchEngine e = Alone(9, out MatchPlayer passer, out MatchPlayer p);
            e.TestPlace(passer, new Vec2(-20f, 0f));
            e.TestPlace(p, new Vec2(0f, 0f));
            e.Teams[0].Controlled = p;
            e.TestPlaceBall(new Vec3(-10f, 0f, 0.11f), new Vec3(12f, 0f, 0f), passer);
            e.TestMarkPass(passer, p);
            e.TestFlagOffside(p);
            Run(e, p, new Vec2(0f, 1f), 50);
            Assert.That(p.Pos.Y, Is.GreaterThan(2f), "se desentiende: manda el joystick");
        }
    }
}
