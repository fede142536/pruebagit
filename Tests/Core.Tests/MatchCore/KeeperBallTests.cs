using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El arquero con la pelota en las manos: los rivales salen del área y lo dejan sacar (D-284).</summary>
    public sealed class KeeperBallTests
    {
        // El arquero local (de una persona) con la pelota en las manos y tres delanteros rivales encima.
        private static MatchEngine Crowded(out MatchPlayer keeper, bool human = true)
        {
            MatchEngine e = MatchEngineTests.NewEngine(31);
            e.TestBeginOpenPlay();
            keeper = e.Players[0];
            float end = e.Teams[0].DefendedEnd;
            e.TestPlace(keeper, new Vec2(end * 46f, 0f));
            MatchPlayer[] forwards = e.Teams[1].Players.Reverse().Take(3).ToArray();
            for (int i = 0; i < forwards.Length; i++)
            {
                e.TestPlace(forwards[i], new Vec2(end * 44.5f, (i - 1) * 2f));
            }

            e.TestGiveBall(keeper);
            if (human)
            {
                e.SetHuman(0, true);
            }

            return e;
        }

        private static float NearestRival(MatchEngine e, MatchPlayer keeper) =>
            e.Teams[1 - keeper.Team].Players.Where(p => !p.SentOff && !p.IsKeeper).Min(p => Vec2.Distance(p.Pos, keeper.Pos));

        [Test]
        public void TheForwardsLeaveTheArea_AndStayAway()
        {
            MatchEngine e = Crowded(out MatchPlayer keeper);
            for (int i = 0; i < 240; i++)
            {
                e.Tick(); // les lleva unos segundos salir corriendo
            }

            Assert.That(e.Owner, Is.SameAs(keeper), "nadie se la saca");
            for (int i = 0; i < 180; i++)
            {
                e.Tick();
                Assert.That(NearestRival(e, keeper), Is.GreaterThan(e.Config.KeeperBall.RoomToPlay), "le dejan lugar mientras decide");
                Assert.That(e.Teams[1].Players.Any(p => !p.IsKeeper && e.Pitch.InPenaltyArea(e.Teams[0].DefendedEnd, p.Pos)), Is.False, "y esperan afuera del área");
            }
        }

        [Test]
        public void TheReleaseCannotBeBlockedAtHisFeet([Values(9f, 14f, 24f)] float speed)
        {
            MatchEngine e = Crowded(out MatchPlayer keeper);
            e.Tick();
            float dir = -e.Teams[0].DefendedEnd;
            e.TestKickPass(keeper, new Vec3(dir * speed, 0f, 0f)); // con un rival a un metro y medio, justo adelante
            while (Vec2.Distance(e.Ball.Pos.Horizontal, keeper.Pos) < e.Config.KeeperBall.ReleaseRoom - 0.5f)
            {
                e.Tick();
                Assert.That(e.LastToucher, Is.SameAs(keeper), "el saque pasa: no lo tapan encima");
            }
        }

        [Test]
        public void WithTheBallAtHisFeet_TheyStillPressHim()
        {
            MatchEngine e = Crowded(out MatchPlayer keeper);
            keeper.FeetOnly = true; // pase atrás de un compañero: no la puede agarrar
            bool contested = false;
            for (int i = 0; i < 120 && !contested; i++)
            {
                e.Tick();
                contested = e.Owner != keeper || e.Teams[1].Presser != null;
            }

            Assert.That(contested, Is.True);
        }

        [Test]
        public void TheAiKeeper_WaitsForRoom_InsteadOfHittingItAtAForward()
        {
            MatchEngine e = Crowded(out MatchPlayer keeper, false);
            int held = 0;
            while (e.Owner == keeper && held < 600)
            {
                e.Tick();
                held++;
            }

            float seconds = held / 60f;
            Assert.That(seconds, Is.GreaterThan(0.5f), "no la revienta contra el que tiene adelante");
            Assert.That(seconds, Is.LessThan(e.Config.KeeperBall.HoldSeconds), "ni se queda con ella");
            Assert.That(e.LastToucher.Team, Is.EqualTo(0));
        }

        [Test]
        public void HeHasSixSeconds_CountedFromTheCatch_AndThenItGoesByItself([Values] bool human, [Values(1f, 0.75f, 1.4f)] float pace)
        {
            MatchEngine e = Crowded(out MatchPlayer keeper, human);
            e.Config.KeeperBall.RoomToPlay = e.Config.KeeperBall.WaitForRoom = 100f; // que la IA espere todo lo que pueda
            keeper.ActionTimer = 1.2f;                                               // todavía se está levantando de la estirada: también cuenta
            e.Pace = pace; // el partido reproducido más lento o más rápido: los seis segundos son de reloj
            int ticks = 0;
            while (e.Owner == keeper && ticks < 900)
            {
                float left = e.KeeperSecondsLeft(0);
                Assert.That(left, Is.EqualTo(6f - ticks / 60f / pace).Within(0.05f), "la cuenta que se muestra");
                e.Tick();
                ticks++;
            }

            Assert.That(ticks / 60f / pace, Is.EqualTo(6f).Within(0.1f));
            Assert.That(e.Ball.Vel.Length, Is.GreaterThan(5f), "sale jugada, no se le cae");
            Assert.That(e.KeeperSecondsLeft(0), Is.LessThan(0f));
        }

        [Test]
        public void HeCanPutItDown_AndPlayItWithHisFeet_ButNotPickItUpAgain()
        {
            MatchEngine e = Crowded(out MatchPlayer keeper);
            for (int i = 0; i < 180; i++)
            {
                e.Tick(); // que se alejen
            }

            keeper.ActionTimer = 0.4f; // se lo pide mientras todavía se está levantando: la baja apenas puede
            e.SetInput(0, new MatchInput { Drop = true });
            for (int i = 0; i < 24; i++)
            {
                e.Tick();
            }

            float last = e.Ball.Pos.Z;
            for (int i = 0; i < 32; i++)
            {
                e.Tick();
                Assert.That(e.Ball.Pos.Z, Is.LessThanOrEqualTo(last + 1e-3f), "baja de a poco");
                Assert.That(last - e.Ball.Pos.Z, Is.LessThan(0.25f), "sin saltar al piso");
                last = e.Ball.Pos.Z;
            }

            Assert.That(e.Owner, Is.SameAs(keeper));
            Assert.That(last, Is.LessThan(0.05f), "queda en el pie");
            Assert.That(e.KeeperSecondsLeft(0), Is.LessThan(0f), "ya no corre la cuenta");
            float dir = -e.Teams[0].DefendedEnd;
            for (int i = 0; i < 60 && e.Owner == keeper; i++)
            {
                e.SetInput(0, new MatchInput { Move = new Vec2(dir, 0f) });
                e.Tick();
                Assert.That(keeper.FeetOnly && e.Ball.Pos.Z < 0.05f, "la sigue llevando con el pie dentro del área");
            }

            // La deja unos metros adelante sin que la toque nadie: tampoco la puede agarrar.
            e.TestKickPass(keeper, new Vec3(dir * 4f, 0f, 0f));
            for (int i = 0; i < 240 && e.Owner == null; i++)
            {
                e.SetInput(0, new MatchInput { Move = (e.Ball.Pos.Horizontal - keeper.Pos).Normalized });
                e.Tick();
            }

            Assert.That(e.Owner == keeper && !keeper.FeetOnly, Is.False);
        }

        [Test]
        public void WalkingOutOfTheAreaWithTheBall_PutsItDown()
        {
            MatchEngine e = Crowded(out MatchPlayer keeper);
            float dir = -e.Teams[0].DefendedEnd;
            bool wasOut = false;
            e.TestPlace(keeper, new Vec2(-dir * (e.Pitch.HalfLength - e.Config.Pitch.PenaltyAreaDepth + 0.5f), 0f));
            foreach (MatchPlayer p in e.Teams[1].Players)
            {
                e.TestPlace(p, new Vec2(dir * 40f, 0f));
            }

            for (int i = 0; i < 200 && e.Owner == keeper; i++)
            {
                wasOut |= !e.Pitch.InPenaltyArea(-dir, keeper.Pos);
                e.SetInput(0, new MatchInput { Move = new Vec2(wasOut && i > 60 ? -dir : dir, 0f) });
                e.Tick();
            }

            Assert.That(wasOut, Is.True);
            Assert.That(keeper.FeetOnly, Is.True, "salió con la pelota en las manos: al volver al área no la vuelve a agarrar");
        }

        [Test]
        public void TheAiKeeper_SometimesPlaysWithHisFeet_MoreIfHeIsGoodAtIt()
        {
            int Feet(byte distribution)
            {
                int feet = 0;
                for (ulong seed = 1; seed <= 60; seed++)
                {
                    MatchEngine e = MatchEngineTests.NewEngine(seed);
                    e.TestBeginOpenPlay();
                    MatchPlayer keeper = e.Players[0];
                    keeper.Attr[AttributeId.Distribution] = distribution;
                    e.TestPlace(keeper, new Vec2(e.Teams[0].DefendedEnd * 46f, 0f));
                    foreach (MatchPlayer p in e.Teams[1].Players)
                    {
                        e.TestPlace(p, new Vec2(-e.Teams[0].DefendedEnd * 10f, p.Index - 16f));
                    }

                    e.TestGiveBall(keeper);
                    for (int i = 0; i < 240 && e.Owner == keeper && !keeper.FeetOnly; i++)
                    {
                        e.Tick();
                    }

                    feet += e.Owner == keeper && keeper.FeetOnly ? 1 : 0;
                }

                return feet;
            }

            int good = Feet(95), bad = Feet(5);
            Assert.That(good, Is.InRange(15, 40), "la baja una parte de las veces");
            Assert.That(bad, Is.LessThan(good / 2));
        }
    }
}
