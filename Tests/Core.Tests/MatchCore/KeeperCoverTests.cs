using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El arquero tapa el arco esté donde esté la pelota y sale a los centros solo cuando llega (D-365, D-366).</summary>
    public sealed class KeeperCoverTests
    {
        private static MatchEngine Engine(ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            return e;
        }

        private static Vec2 Anchor(MatchEngine e, float x, float y)
        {
            TeamState team = e.Teams[1];
            e.TestPlaceBall(new Vec3(team.DefendedEnd * x, y, 0f), Vec3.Zero, null);
            Vec2 at = e.TestKeeperAnchor(team.Players[0]);
            return new Vec2(e.Pitch.HalfLength - at.X * team.DefendedEnd, at.Y); // profundidad desde la línea y costado
        }

        [Test]
        public void Corner_KeeperWaitsNearTheMiddleOfTheGoal_InFrontOfTheLine([Values(-1f, 1f)] float side)
        {
            MatchEngine e = Engine(3);
            Vec2 at = Anchor(e, e.Pitch.HalfLength, side * e.Pitch.HalfWidth);
            Assert.That(at.X, Is.InRange(0.8f, 2f), "delante de la línea");
            Assert.That(MathF.Abs(at.Y), Is.LessThan(1f), "en el medio del arco, no en el palo");
            Assert.That(at.Y * side, Is.GreaterThanOrEqualTo(0f), "apenas hacia donde está la pelota");
        }

        [Test]
        public void WhereverTheBallIs_TheKeeperStandsBetweenThePostsAndOffTheLine()
        {
            MatchEngine e = Engine(4);
            foreach (int skill in new[] { 10, 50, 95 })
            {
                e.Teams[1].Players[0].Attr[AttributeId.GoalkeeperPositioning] = skill;
                for (float x = -e.Pitch.HalfLength; x <= e.Pitch.HalfLength; x += 3f)
                {
                    for (float y = -e.Pitch.HalfWidth; y <= e.Pitch.HalfWidth; y += 2f)
                    {
                        Vec2 at = Anchor(e, x, y);
                        Assert.That(MathF.Abs(at.Y), Is.LessThan(e.Pitch.GoalHalfWidth), $"entre los palos con la pelota en {x};{y}");
                        Assert.That(at.X, Is.InRange(0.5f, 4f), $"delante de la línea y no adelantado con la pelota en {x};{y}");
                    }
                }
            }
        }

        [Test]
        public void ShotFromATightAngle_KeeperCoversHisPost()
        {
            MatchEngine e = Engine(5);
            Vec2 at = Anchor(e, e.Pitch.HalfLength - 1.5f, 8f);
            Assert.That(at.Y, Is.GreaterThan(1f), "de cerca y al costado tapa el palo de ese lado");
        }

        [Test]
        public void Cross_KeeperComesOutOnlyIfItDropsNearHisGoal()
        {
            Assert.That(TargetFor(4f), Is.GreaterThan(3f), "cae en el área chica: sale a descolgarla");
            Assert.That(TargetFor(13f), Is.LessThan(3.5f), "cae lejos: espera el cabezazo en su arco");

            float TargetFor(float fromGoal)
            {
                MatchEngine e = Engine(6);
                MatchPlayer keeper = e.Teams[1].Players[0];
                float end = e.Teams[1].DefendedEnd;
                Vec2 goal = e.Pitch.GoalCenter(end);
                for (int i = 1; i < e.Teams[1].Players.Length; i++)
                {
                    e.TestPlace(e.Teams[1].Players[i], new Vec2(-end * 20f, i * 3f - 15f));
                }

                e.TestPlace(keeper, new Vec2(goal.X - end * 1.2f, 0.4f));
                e.TestCross(e.Teams[0].Players[9], new Vec3(goal.X - end * fromGoal, 20f, 2f), new Vec3(0f, -12.5f, 8f)); // baja frente al arco
                keeper.DecisionTimer = 0f;
                e.Tick();
                return Vec2.Distance(keeper.Target, goal);
            }
        }
    }
}
