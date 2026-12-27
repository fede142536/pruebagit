using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>El arquero que sale a achicar: por orden de la persona o solo, en el mano a mano (D-300).</summary>
    public sealed class KeeperRushTests
    {
        // Un delantero visitante se va solo contra el arquero local; los demás vienen de atrás.
        private static MatchEngine Breakaway(ulong seed, float from, out MatchPlayer keeper, out MatchPlayer striker, bool human = true)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.TestBeginOpenPlay();
            float end = e.Teams[0].DefendedEnd, half = e.Pitch.HalfLength;
            foreach (MatchPlayer p in e.Players)
            {
                if (!p.IsKeeper)
                {
                    e.TestPlace(p, new Vec2(end * (half - from - 12f - p.Index % 5 * 3f), (p.Index % 11 - 5) * 5f));
                }
            }

            keeper = e.Players[0];
            e.TestPlace(keeper, new Vec2(end * (half - 2.5f), 0f));
            striker = e.Teams[1].Players[10];
            e.TestPlace(striker, new Vec2(end * (half - from), 0f));
            striker.Heading = end > 0f ? 0f : MathF.PI;
            e.TestGiveBall(striker);
            e.SetHuman(0, human);
            return e;
        }

        private static float OffLine(MatchEngine e, MatchPlayer keeper) => Vec2.Distance(keeper.Pos, e.Pitch.GoalCenter(e.Teams[0].DefendedEnd));

        [Test]
        public void WhileThePersonAsks_TheKeeperComesOut_AndGoesBackWhenReleased()
        {
            MatchEngine waits = Breakaway(3, 33f, out MatchPlayer still, out _), comes = Breakaway(3, 33f, out MatchPlayer keeper, out _);
            comes.Teams[0].Controlled = comes.Players[5];
            Assert.That(comes.KeeperCanRush(0), Is.True);
            for (int i = 0; i < 60; i++)
            {
                comes.SetInput(0, new MatchInput { Rush = true });
                comes.Tick();
                waits.Tick();
            }

            Assert.That(OffLine(comes, keeper), Is.GreaterThan(OffLine(waits, still) + 1.5f), "sale en el momento, sin esperar a que el rival llegue al área");
            Assert.That(comes.Teams[0].Controlled, Is.Not.SameAs(keeper), "la persona sigue con su jugador");

            MatchEngine back = Breakaway(3, 33f, out MatchPlayer returns, out MatchPlayer striker);
            back.TestPlace(returns, new Vec2(back.Teams[0].DefendedEnd * 40f, 0f));
            striker.ActionTimer = striker.OwnerTimer = 1e6f;                  // el rival la tiene parado
            striker.Target = striker.Pos;
            striker.SpeedFactor = 0f;
            for (int i = 0; i < 240; i++)
            {
                back.Tick();
            }

            Assert.That(OffLine(back, returns), Is.LessThan(6f), "sin la orden vuelve a su arco");
        }

        [Test]
        public void ItOnlyWorksNearHisGoal_AndWithoutTheBall()
        {
            MatchEngine e = Breakaway(4, 60f, out MatchPlayer keeper, out _);
            Assert.That(e.KeeperCanRush(0), Is.False, "la pelota está en la mitad de la cancha");
            float before = OffLine(e, keeper);
            for (int i = 0; i < 30; i++)
            {
                e.SetInput(0, new MatchInput { Rush = true });
                e.Tick();
            }

            Assert.That(OffLine(e, keeper), Is.LessThan(before + 3f));
            e.TestGiveBall(e.Players[5]);
            Assert.That(e.KeeperCanRush(0), Is.False, "la tiene tu equipo");
        }

        [Test]
        public void ComingOutInTime_SavesMoreThanWaiting([Values(0UL, 500UL)] ulong first)
        {
            const int n = 200;
            int waiting = 0, coming = 0;
            for (ulong seed = first; seed < first + n; seed++)
            {
                for (int mode = 0; mode < 2; mode++)
                {
                    MatchEngine e = Breakaway(9000 + seed, 28f, out _, out _);
                    for (int i = 0; i < 480 && e.Phase == MatchPhase.Playing && (e.Owner == null || e.Owner.Team == 1); i++)
                    {
                        e.SetInput(0, new MatchInput { Rush = mode == 1 });
                        e.Tick();
                    }

                    if (e.Teams[1].Stats.Goals > 0)
                    {
                        waiting += 1 - mode;
                        coming += mode;
                    }
                }
            }

            TestContext.WriteLine($"mano a mano: gol {100 * waiting / n} % esperando, {100 * coming / n} % saliendo");
            Assert.That(coming, Is.LessThan(waiting * 0.8f), "salir a tapar vale la pena");
            Assert.That(coming, Is.GreaterThan(n / 6), "pero no es infalible: se la pican o lo gambetean");
        }

        [Test]
        public void AChipGoesOverTheKeeperWhoCameOut()
        {
            int over = 0;
            const int n = 60;
            for (ulong seed = 1; seed <= n; seed++)
            {
                MatchEngine e = Breakaway(seed, 17f, out MatchPlayer keeper, out MatchPlayer striker, false);
                e.SetHuman(1, true);
                e.Teams[1].Controlled = striker;
                e.TestPlace(keeper, striker.Pos + new Vec2(e.Teams[0].DefendedEnd * 5.5f, 0f));
                striker.ActionTimer = 0f;
                e.SetInput(1, new MatchInput { Shoot = true, Lob = true, ShootPower = 0.6f });
                float height = 0f;
                for (int i = 0; i < 150 && e.Phase == MatchPhase.Playing && e.Owner != keeper; i++)
                {
                    e.Tick();
                    if (MathF.Abs(e.Ball.Pos.X - keeper.Pos.X) < 0.6f)
                    {
                        height = MathF.Max(height, e.Ball.Pos.Z);
                    }
                }

                over += height > e.Config.Saves.StandingHeight + e.Config.Saves.JumpReach ? 1 : 0;
            }

            Assert.That(over, Is.GreaterThan(n * 7 / 10), "el globo le pasa por encima de las manos: antes le llegaba a la cara");
        }
    }
}
