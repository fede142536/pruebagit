using System;
using System.Linq;
using Football.Core.Common;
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
            Assert.That(seconds, Is.LessThan(e.Config.Ai.KeeperMaxHold + 1f), "ni se queda con ella");
            Assert.That(e.LastToucher.Team, Is.EqualTo(0));
        }
    }
}
