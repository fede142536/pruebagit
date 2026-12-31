using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Movimiento sin balón: con la pelota en poder de su equipo, los demás buscan un espacio donde se les pueda pasar (D-294).</summary>
    public sealed class OffBallTests
    {
        private const int Center = 6; // volante central del 4-4-2

        /// <summary>Cancha de once con todos lejos de la jugada: el equipo 0 tiene la pelota en el medio.</summary>
        private static MatchEngine Open(ulong seed, bool human, out MatchPlayer owner)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            for (int i = 0; i < e.Players.Length; i++)
            {
                MatchPlayer p = e.Players[i];
                e.TestPlace(p, new Vec2(p.Team == 0 ? -40f * dir : 45f * dir, -30f + 2.7f * i));
                p.Anchor = p.Target = p.Pos;
            }

            e.Teams[0].OffsideLine = dir * 45f;
            e.SetHuman(0, human);
            owner = e.Teams[0].Players[7];
            e.TestPlace(owner, Vec2.Zero);
            e.TestGiveBall(owner);
            return e;
        }

        private static MatchPlayer At(MatchEngine e, int team, int index, float x, float y)
        {
            MatchPlayer p = e.Teams[team].Players[index];
            var spot = new Vec2(e.Teams[0].AttackDirection * x, y);
            e.TestPlace(p, spot);
            p.Anchor = p.Target = spot;
            return p;
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AMidfielderHiddenBehindARival_MovesWhereThePassGetsThrough(bool human)
        {
            MatchEngine e = Open(3, human, out _);
            MatchPlayer mid = At(e, 0, Center, 14f, 0f);
            At(e, 1, 6, 8f, 0f); // justo en el camino del pase
            Vec2 spot = e.TestFindSpace(mid);
            float before = MathUtil.DistancePointSegment(e.Teams[1].Players[6].Pos, e.Ball.Pos.Horizontal, mid.Pos, out _);
            float after = MathUtil.DistancePointSegment(e.Teams[1].Players[6].Pos, e.Ball.Pos.Horizontal, spot, out _);
            Assert.That(before, Is.LessThan(0.5f));
            Assert.That(after, Is.GreaterThan(2f), "se corre a un costado: ya se le puede pasar");
        }

        [Test]
        public void TwoMates_DoNotGoToTheSameSpace()
        {
            MatchEngine e = Open(3, false, out _);
            MatchPlayer first = At(e, 0, 9, 18f, 3f), second = At(e, 0, 10, 18f, -3f);
            At(e, 1, 3, 22f, 0f);
            first.Target = e.TestFindSpace(first);
            second.Target = e.TestFindSpace(second);
            Assert.That(Vec2.Distance(first.Target, second.Target), Is.GreaterThan(6f));
        }

        [Test]
        public void TheFullbackOnTheBallSide_GoesForward_AndTheOtherStays()
        {
            MatchEngine e = Open(3, false, out MatchPlayer owner);
            float dir = e.Teams[0].AttackDirection;
            MatchPlayer left = At(e, 0, 1, 5f, 28f * dir), right = At(e, 0, 4, 5f, -28f * dir);
            e.TestPlace(owner, new Vec2(dir * 15f, 18f * dir)); // la pelota está sobre la izquierda
            e.TestGiveBall(owner);
            Assert.That(dir * (e.TestFindSpace(left).X - left.Anchor.X), Is.GreaterThan(4f), "el de ese lado pasa por afuera");
            Assert.That(e.TestFindSpace(right), Is.EqualTo(right.Anchor), "el otro cuida la espalda");
        }

        [Test]
        public void ADefensiveDuty_KeepsHimHome()
        {
            MatchEngine e = Open(3, false, out _);
            MatchPlayer left = At(e, 0, 1, 5f, 28f * e.Teams[0].AttackDirection);
            Assert.That(e.TestFindSpace(left), Is.Not.EqualTo(left.Anchor));
            Assert.That(e.SetDuty(0, 1, PlayerDuty.Defensive), Is.True);
            Assert.That(e.TestFindSpace(left), Is.EqualTo(left.Anchor), "el lateral defensivo no sube");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void WhenTheCarrierCanLookUp_SomeoneBreaksBehindTheLine_Onside(bool human)
        {
            Assert.That(BreakRuns(human, 0f, out int early), Is.GreaterThanOrEqualTo(9));
            Assert.That(early, Is.Zero, "pica sin pasarse de la línea");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AnImpatientForward_SometimesBreaksTooEarly_ButOnlyInTheAiTeam(bool human)
        {
            Assert.That(BreakRuns(human, 100f, out int early), Is.GreaterThanOrEqualTo(9));
            Assert.That(early, human ? Is.Zero : Is.GreaterThanOrEqualTo(9), "de ahí salen los offsides de la IA; a la persona no se los regala un compañero");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void LosingPossession_CancelsTheCoordinatedRun_AndStartsCounterPress(bool human)
        {
            MatchEngine e = Open(3, human, out MatchPlayer owner);
            TeamState team = e.Teams[0];
            MatchPlayer runner = team.Players[9], support = team.Players[10];
            e.TestReceive(owner);
            team.BreakRunner = runner;
            team.BreakSupport = support;
            runner.RunOrderTimer = 2f;

            e.TestReceive(e.Teams[1].Players[6]);

            Assert.That(team.BreakRunner, Is.Null);
            Assert.That(team.BreakSupport, Is.Null);
            Assert.That(runner.RunOrderTimer, Is.Zero);
            Assert.That(team.CounterPressTimer, Is.EqualTo(e.Config.Ai.CounterPressSeconds));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ProtectingALateLead_KeepsTheDefenceNarrower(bool human)
        {
            MatchEngine e = Open(3, human, out _);
            TeamState team = e.Teams[0];
            MatchPlayer back = team.Players[1];
            e.TestSetClock(2, 85f);
            MatchPlayer opponent = At(e, 1, 8, -15f, 25f);
            e.TestGiveBall(opponent);
            Vec2 level = e.TestAnchor(back, false);
            team.Stats.Goals++;
            Vec2 ahead = e.TestAnchor(back, false);
            Assert.That(MathF.Abs(ahead.Y), Is.LessThan(MathF.Abs(level.Y)));
            Assert.That(team.AttackDirection * ahead.X, Is.LessThan(team.AttackDirection * level.X));

            if (human)
            {
                e.SetTactics(0, Mentality.Attacking, PressLevel.Normal);
                Vec2 manual = e.TestAnchor(back, false);
                team.Stats.Goals--;
                Assert.That(e.TestAnchor(back, false), Is.EqualTo(manual), "la táctica manual sigue teniendo prioridad");
            }
        }

        /// <summary>Cuántas rupturas se largan en diez jugadas y cuántas de ellas salen antes de tiempo.</summary>
        private static int BreakRuns(bool human, float impatience, out int early)
        {
            int started = early = 0;
            for (ulong seed = 1; seed <= 10; seed++)
            {
                MatchEngine e = Open(seed, human, out MatchPlayer owner);
                e.Config.OffBall.BreakEarlyChance = impatience;
                float dir = e.Teams[0].AttackDirection;
                owner.ActionTimer = owner.OwnerTimer = 1000f; // se queda con la pelota y mira
                for (int i = 1; i <= 4; i++)
                {
                    At(e, 1, i, 28f, -24f + 12f * (i - 0.5f)).DecisionTimer = 1000f; // línea de cuatro, quieta
                }

                for (int i = 5; i < 11; i++)
                {
                    At(e, 1, i, -20f, 20f + i).DecisionTimer = 1000f; // los demás, lejos
                }

                At(e, 0, 9, 22f, 4f);
                At(e, 0, 10, 22f, -8f);
                for (int i = 0; i < 60 * 3; i++)
                {
                    e.Tick();
                    MatchPlayer runner = e.Teams[0].BreakRunner;
                    if (runner != null && runner.RunOrderTimer > 0f)
                    {
                        started++;
                        early += dir * runner.RunOrderTarget.X > dir * e.Teams[0].OffsideLine + 0.01f ? 1 : 0;
                        Assert.That(runner, Is.Not.SameAs(owner));
                        TeamState team = e.Teams[0];
                        Assert.That(team.BreakSupport, Is.Not.Null.And.Not.SameAs(runner).And.Not.SameAs(owner));
                        Assert.That(team.BreakSupport, Is.Not.SameAs(team.Controlled));
                        Assert.That(dir * (team.BreakSupportTarget.X - owner.Pos.X), Is.LessThan(0f), "queda de apoyo por detrás");
                        Assert.That(Vec2.Distance(team.BreakSupportTarget, owner.Pos), Is.LessThan(14f));
                        break;
                    }
                }
            }

            return started;
        }

        [Test]
        public void InAWholeMatch_BothTeamsBreak_AndMostPlayersKeepMoving()
        {
            var breaks = new int[2];
            var last = new float[2];
            double moving = 0, samples = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                for (int tick = 0; tick < 60 * 60 * 15 && !e.IsFinished; tick++)
                {
                    e.Tick();
                    for (int t = 0; t < 2; t++)
                    {
                        breaks[t] += e.Teams[t].BreakTimer > last[t] ? 1 : 0;
                        last[t] = e.Teams[t].BreakTimer;
                    }

                    if (tick % 30 != 0 || e.Phase != MatchPhase.Playing || e.Owner == null || e.Pitch.HalfLength + e.Teams[e.Owner.Team].AttackDirection * e.Owner.Pos.X < 40f)
                    {
                        continue;
                    }

                    foreach (MatchPlayer p in e.Teams[e.Owner.Team].Players)
                    {
                        if (p != e.Owner && !p.IsKeeper && !p.SentOff && p.Role != Position.CenterBack)
                        {
                            samples++;
                            moving += p.Velocity.Length > 2.5f ? 1 : 0;
                        }
                    }
                }
            }

            TestContext.WriteLine($"rupturas {breaks[0]} y {breaks[1]} en 4 partidos; {100 * moving / samples:0} % en movimiento");
            Assert.That(Math.Min(breaks[0], breaks[1]), Is.GreaterThan(8), "la usan los dos equipos");
            Assert.That(moving / samples, Is.GreaterThan(0.7), "sin la pelota no se quedan parados (antes, 65 %)");
        }
    }
}
