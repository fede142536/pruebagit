using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Defender un córner en contra (D-270): DESPEJAR la saca del área y PASE se la da a un compañero, de cabeza o con el pie. La orden vale desde
    /// que el rival acomoda la pelota.
    /// </summary>
    public class ClearingTests
    {
        private const int Seeds = 60;

        /// <summary>Córner del rival con todos en su lugar, a punto de sacarse.</summary>
        private static MatchEngine RivalCorner(ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float end = e.Teams[1].AttackDirection;
            e.TestStartSetPiece(RestartKind.Corner, 1, new Vec2(end * e.Pitch.HalfLength, e.Pitch.HalfWidth));
            for (int i = 0; i < 60 * 15 && !e.BoxRestart; i++)
            {
                e.Tick();
            }

            return e;
        }

        private struct Outcome
        {
            public int Played, Cleared, Passed, Conceded;
        }

        /// <summary>Pide lo mismo apenas se puede y mira qué hizo el primero de la persona que la tocó.</summary>
        private static Outcome Run(MatchInput order)
        {
            var o = new Outcome();
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = RivalCorner(seed);
                float forward = e.Teams[0].AttackDirection;
                int goals = e.Teams[1].Stats.Goals;
                e.SetInput(0, order);
                for (int i = 0; i < 60 * 8 && e.Phase != MatchPhase.GoalPause; i++)
                {
                    e.Tick();
                    MatchPlayer p = e.LastToucher;
                    if (e.Phase == MatchPhase.Playing && p != null && p.Team == 0 && !p.IsKeeper && e.Owner == null && (p.Action == PlayerAction.Header || p.Action == PlayerAction.Kick))
                    {
                        o.Played++;
                        o.Cleared += e.TestPassInFlight ? 0 : 1;
                        o.Passed += e.TestPassInFlight ? 1 : 0;
                        if (!e.TestPassInFlight)
                        {
                            Assert.That(e.Ball.Vel.X * forward, Is.GreaterThan(-6f), "un despeje no va al propio arco");
                        }

                        break;
                    }

                    if (p != null && p.Team == 0 && p.IsKeeper)
                    {
                        break; // la descolgó el arquero
                    }
                }

                o.Conceded += e.Teams[1].Stats.Goals - goals;
            }

            return o;
        }

        [Test]
        public void ARivalCorner_OffersClearing_AndOnlyToTheOneWhoDefends()
        {
            MatchEngine e = RivalCorner(3);
            Assert.That(e.ClearanceChance(0), Is.True);
            Assert.That(e.ClearanceChance(1), Is.False);
            Assert.That(e.HeaderChance(0), Is.False);
            int waited = 0;
            for (; waited < 60 * 10 && e.Phase == MatchPhase.SetPiece; waited++)
            {
                e.Tick();
            }

            TestContext.Out.WriteLine($"hasta que lo tira: {waited / 60f:0.0} s");
        }

        [Test]
        public void Clear_TakesTheBallAway()
        {
            Outcome o = Run(new MatchInput { Clear = true });
            TestContext.Out.WriteLine($"jugadas {o.Played}, despejes {o.Cleared}, goles {o.Conceded}");
            Assert.That(o.Cleared, Is.GreaterThanOrEqualTo(Seeds * 35 / 100), "se despeja seguido");
            Assert.That(o.Passed, Is.LessThanOrEqualTo(o.Played / 8));
            Assert.That(o.Conceded, Is.LessThanOrEqualTo(Seeds * 12 / 100));
        }

        [Test]
        public void Pass_GivesItToATeammate()
        {
            Outcome o = Run(new MatchInput { Pass = true });
            TestContext.Out.WriteLine($"jugadas {o.Played}, pases {o.Passed}, goles {o.Conceded}");
            Assert.That(o.Passed, Is.GreaterThanOrEqualTo(Seeds * 30 / 100));
            Assert.That(o.Cleared, Is.LessThanOrEqualTo(o.Played / 5));
        }

        [Test]
        public void ChangingYourMind_TheLastOrderCounts()
        {
            MatchEngine e = RivalCorner(5);
            e.SetInput(0, new MatchInput { Clear = true });
            e.SetInput(0, new MatchInput { Pass = true });
            Assert.That(e.Teams[0].Input.Pass, Is.True);
            Assert.That(e.Teams[0].Input.Clear, Is.False);
        }

        [Test]
        public void TheJoystickAimsTheClearance_ButNeverAtYourOwnGoal()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                MatchEngine e = LooseBallInTheBox(out MatchPlayer p, out float forward);
                Vec2 stick = new Vec2(forward, side).Normalized;
                e.SetInput(0, new MatchInput { Clear = true, Move = stick });
                Play(e, p, stick);
                Assert.That(MathF.Sign(e.Ball.Vel.Y), Is.EqualTo(MathF.Sign(side)), "va para donde apunta");
            }

            MatchEngine back = LooseBallInTheBox(out MatchPlayer q, out float dir);
            Vec2 home = new Vec2(-dir, 0f);
            back.SetInput(0, new MatchInput { Clear = true, Move = home });
            Play(back, q, home);
            Assert.That(back.Ball.Vel.X * dir, Is.GreaterThan(0f), "apuntando a su arco sale el despeje de siempre");
        }

        [Test]
        public void ALooseBallInYourBox_IsClearedWithoutChasingIt()
        {
            MatchEngine e = LooseBallInTheBox(out MatchPlayer p, out float forward);
            Assert.That(e.ClearanceChance(0), Is.True);
            e.SetInput(0, new MatchInput { Clear = true });
            Play(e, p, Vec2.Zero);
            Assert.That(e.LastToucher, Is.EqualTo(p));
            Assert.That(e.Ball.Vel.X * forward, Is.GreaterThan(5f));
        }

        [Test]
        public void Switch_WithACornerAgainst_TakesSomeoneInTheBox()
        {
            MatchEngine e = RivalCorner(8);
            e.SetInput(0, new MatchInput { Switch = true });
            e.Tick();
            MatchPlayer p = e.Teams[0].Controlled;
            Assert.That(p, Is.Not.Null);
            Assert.That(Vec2.Distance(p.Pos, e.Pitch.PenaltySpot(e.Teams[0].DefendedEnd)), Is.LessThan(12f));
        }

        private static MatchEngine LooseBallInTheBox(out MatchPlayer p, out float forward)
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            forward = e.Teams[0].AttackDirection;
            foreach (MatchPlayer other in e.Players)
            {
                e.TestPlace(other, new Vec2(forward * 30f, other.Index * 2f - 22f));
            }

            p = e.Teams[0].Players[4];
            e.TestPlace(p, new Vec2(-forward * 42f, 2f));
            e.TestPlaceBall(new Vec3(-forward * 42f, 7f, 0.11f), Vec3.Zero, e.Teams[1].Players[9]);
            e.Teams[0].Controlled = p;
            return e;
        }

        private static void Play(MatchEngine e, MatchPlayer p, Vec2 stick)
        {
            for (int i = 0; i < 60 * 3 && e.LastToucher != p; i++)
            {
                e.Tick();
                e.SetInput(0, new MatchInput { Move = stick });
            }

            for (int i = 0; i < 30 && e.Owner == p; i++)
            {
                e.Tick();
            }

            Assert.That(e.LastToucher, Is.EqualTo(p));
        }
    }
}
