using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Cabezazos de la persona (D-240): en el centro de jugada, el córner y el tiro libre, TIRO cabecea al arco y PASE la baja de cabeza a un
    /// compañero. La orden vale desde que sale el centro y también con el botón todavía apretado; sin pedirlo, nadie cabecea.
    /// </summary>
    public class HeaderTests
    {
        private const int Seeds = 200;

        private enum Play { OpenCross, Corner, FreeKick }

        private struct Outcome
        {
            public int Headers, Shots, Goals, FirstTouch;
        }

        /// <summary>Un ataque con centro de la persona, hasta que alguien de los que no lo tiraron toca el balón.</summary>
        private static MatchEngine Start(Play play, ulong seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            if (play == Play.OpenCross)
            {
                PlaceTheBox(e, dir);
                MatchPlayer winger = e.Teams[0].Players[8];
                e.TestPlace(winger, new Vec2(dir * 40f, 26f));
                e.TestGiveBall(winger);
                e.Teams[0].Controlled = winger;
                for (int i = 0; i < 12; i++)
                {
                    e.Tick();
                }
            }
            else
            {
                Vec2 at = play == Play.Corner ? new Vec2(dir * e.Pitch.HalfLength, e.Pitch.HalfWidth) : new Vec2(dir * 27f, 22f);
                e.TestStartSetPiece(play == Play.Corner ? RestartKind.Corner : RestartKind.FreeKick, 0, at);
                for (int i = 0; i < 60 * 12 && !e.AwaitingHumanRestart; i++)
                {
                    e.Tick();
                }
            }

            e.SetInput(0, new MatchInput { Cross = true, CrossPower = 0.6f });
            for (int i = 0; i < 60 && !e.HeaderChance(0); i++)
            {
                e.Tick();
                e.SetInput(0, default);
            }

            return e;
        }

        private static void PlaceTheBox(MatchEngine e, float dir)
        {
            MatchPlayer[] own = e.Teams[0].Players, rivals = e.Teams[1].Players;
            e.TestPlace(rivals[0], new Vec2(dir * 51f, 0f));
            for (int i = 1; i < 11; i++)
            {
                e.TestPlace(own[i], new Vec2(dir * (i >= 7 ? 43f : 20f), i * 4f - 34f));
                e.TestPlace(rivals[i], new Vec2(dir * (i <= 4 ? 45f : 25f), i * 6f - 15f));
            }
        }

        private static Outcome Run(Play play, Func<int, MatchInput> order)
        {
            var o = new Outcome();
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = Start(play, seed);
                if (!e.HeaderChance(0))
                {
                    continue;
                }

                MatchPlayer kicker = e.LastToucher;
                int shots = e.Teams[0].Stats.Shots, goals = e.Teams[0].Stats.Goals;
                for (int i = 0; i < 60 * 5 && e.Phase == MatchPhase.Playing && e.LastToucher == kicker; i++)
                {
                    e.SetInput(0, order(i));
                    e.Tick();
                }

                MatchPlayer p = e.LastToucher;
                bool mine = p != null && p != kicker && p.Team == 0 && !p.IsKeeper;
                o.FirstTouch += mine ? 1 : 0;
                o.Headers += mine && e.Owner == null && p.Action == PlayerAction.Header ? 1 : 0;
                o.Shots += e.Teams[0].Stats.Shots - shots;
                for (int i = 0; i < 90 && e.Phase == MatchPhase.Playing; i++)
                {
                    e.SetInput(0, default);
                    e.Tick();
                }

                o.Goals += e.Teams[0].Stats.Goals - goals;
            }

            return o;
        }

        private static MatchInput Once(int tick, MatchInput order) => tick == 0 ? order : default;

        [TestCase((int)Play.OpenCross, 40)]
        [TestCase((int)Play.Corner, 20)]
        [TestCase((int)Play.FreeKick, 30)]
        public void Shoot_HeadsTheCrossAtGoal_FromAnyDelivery(int play, int leastPercent)
        {
            Outcome o = Run((Play)play, i => Once(i, new MatchInput { Shoot = true, ShootPower = 0.6f })); // apenas sale el centro
            TestContext.Out.WriteLine($"{(Play)play}: cabezazos {o.Headers}/{Seeds}, remates {o.Shots}, goles {o.Goals}");
            Assert.That(o.Headers, Is.GreaterThanOrEqualTo(Seeds * leastPercent / 100), "se llega a cabecear seguido");
            Assert.That(o.Shots, Is.GreaterThanOrEqualTo(o.Headers * 85 / 100), "y va al arco (los de muy lejos la bajan)");
            Assert.That(o.Goals, Is.LessThanOrEqualTo(Seeds * 35 / 100), "pero un centro no es medio gol");
        }

        [TestCase((int)Play.OpenCross, 40)]
        [TestCase((int)Play.Corner, 20)]
        [TestCase((int)Play.FreeKick, 30)]
        public void Pass_HeadsItDownToATeammate(int play, int leastPercent)
        {
            Outcome o = Run((Play)play, i => Once(i, new MatchInput { Pass = true }));
            TestContext.Out.WriteLine($"{(Play)play}: pases de cabeza {o.Headers}/{Seeds}");
            Assert.That(o.Headers, Is.GreaterThanOrEqualTo(Seeds * leastPercent / 100));
            Assert.That(o.Shots, Is.Zero, "un pase no es un remate");
        }

        [Test]
        public void TheGreenWindowOpensBeforeTheHeaderAndLetsThePlayerShoot()
        {
            int windows = 0, headers = 0;
            for (ulong seed = 1; seed <= 18; seed++)
            {
                MatchEngine e = Start(Play.OpenCross, seed);
                MatchPlayer kicker = e.LastToucher;
                bool ordered = false;
                for (int frame = 0; frame < 240 && e.HeaderChance(0); frame++)
                {
                    bool go = !ordered && e.HeaderReady(0);
                    if (go) windows++;
                    e.SetInput(0, new MatchInput { Shoot = go });
                    ordered |= go;
                    e.Tick();
                }

                if (ordered && e.LastToucher != null && e.LastToucher != kicker &&
                    e.LastToucher.Team == 0 && e.LastToucher.Action == PlayerAction.Header) headers++;
            }

            Assert.That(windows, Is.GreaterThanOrEqualTo(12));
            Assert.That(headers, Is.GreaterThanOrEqualTo(5));
        }

        [Test]
        public void TheButtonStillPressed_AlsoHeads()
        {
            Outcome o = Run(Play.OpenCross, i => new MatchInput { ShootHeld = true });
            Assert.That(o.Headers, Is.GreaterThanOrEqualTo(Seeds * 40 / 100), "no hay que soltar TIRO justo cuando llega la pelota");
            Assert.That(o.Shots, Is.GreaterThanOrEqualTo(o.Headers));
        }

        [TestCase((int)Play.OpenCross)]
        [TestCase((int)Play.Corner)]
        [TestCase((int)Play.FreeKick)]
        public void WithoutAsking_NobodyHeadsForThePerson(int play)
        {
            Outcome o = Run((Play)play, _ => default);
            TestContext.Out.WriteLine($"{(Play)play}: la bajan {o.FirstTouch}/{Seeds}");
            Assert.That(o.Headers, Is.Zero);
            Assert.That(o.Shots, Is.Zero);
            Assert.That(o.FirstTouch, Is.GreaterThan(0), "la bajan y la controlan");
        }

        [Test]
        public void TheContact_IsAtTheHead_NotAMeterAway()
        {
            int seen = 0;
            float total = 0f;
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = Start(Play.OpenCross, seed);
                if (!e.HeaderChance(0))
                {
                    continue;
                }

                MatchPlayer kicker = e.LastToucher;
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.6f });
                for (int i = 0; i < 60 * 5 && e.Phase == MatchPhase.Playing && e.LastToucher == kicker; i++)
                {
                    e.Tick();
                }

                MatchPlayer p = e.LastToucher;
                if (p == null || p == kicker || p.Action != PlayerAction.Header)
                {
                    continue;
                }

                float away = Vec2.Distance(e.Ball.Pos.Horizontal, p.Pos);
                seen++;
                total += away;
                Assert.That(away, Is.LessThan(1.3f), "semilla " + seed);
                Assert.That(e.Ball.Pos.Z, Is.InRange(e.Config.Aerial.MinHeight - 0.2f, e.Config.Aerial.MaxHeight + 0.2f), "semilla " + seed);
            }

            Assert.That(seen, Is.GreaterThan(Seeds / 3));
            Assert.That(total / seen, Is.LessThan(0.45f), "casi siempre, en la frente");
        }

        [Test]
        public void TheDropSpot_IsWhereTheHeaderHappens()
        {
            int seen = 0;
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = Start(Play.Corner, seed);
                if (!e.HeaderChance(0) || !e.TryGetHeaderSpot(out Vec2 spot))
                {
                    continue;
                }

                MatchPlayer kicker = e.LastToucher;
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.6f });
                for (int i = 0; i < 60 * 5 && e.Phase == MatchPhase.Playing && e.LastToucher == kicker; i++)
                {
                    e.Tick();
                }

                MatchPlayer p = e.LastToucher;
                if (p != null && p != kicker && p.Team == 0 && p.Action == PlayerAction.Header)
                {
                    seen++;
                    Assert.That(Vec2.Distance(spot, p.Pos), Is.LessThan(2.5f), "la marca del césped avisa dónde cae, semilla " + seed);
                }
            }

            Assert.That(seen, Is.GreaterThan(5));
        }

        [Test]
        public void AFreeKickNearTheBox_FindsTheTeammatesInside_AndTheClockWaits()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.SetHuman(0, true);
                e.TestBeginOpenPlay();
                float dir = e.Teams[0].AttackDirection;
                e.TestStartSetPiece(RestartKind.FreeKick, 0, new Vec2(dir * 27f, 22f));
                int ticks = 0;
                for (; ticks < 60 * 12 && !e.AwaitingHumanRestart; ticks++)
                {
                    e.Tick();
                }

                Assert.That(e.AwaitingHumanRestart, Is.True);
                Assert.That(ticks / 60f, Is.LessThan(3f), "sin caminata");
                Assert.That(e.CutCount, Is.EqualTo(1));
                int inBox = e.Teams[0].Players.Count(p => p != e.Taker && dir * p.Pos.X > e.Pitch.HalfLength - 22f && Math.Abs(p.Pos.Y) < 24f);
                Assert.That(inBox, Is.GreaterThanOrEqualTo(4), "los que cabecean ya están en el área");
                float minute = e.Minute;
                for (int i = 0; i < 60 * 4; i++)
                {
                    e.Tick();
                }

                Assert.That(e.Minute, Is.EqualTo(minute), "apuntar no cuesta minutos");
            }
        }

        [Test]
        public void AFarFreeKick_IsPlayedWithoutACut()
        {
            MatchEngine e = MatchEngineTests.NewEngine(4);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            e.TestStartSetPiece(RestartKind.FreeKick, 0, new Vec2(-e.Teams[0].AttackDirection * 20f, 5f));
            for (int i = 0; i < 60 * 12 && !e.AwaitingHumanRestart; i++)
            {
                e.Tick();
            }

            Assert.That(e.CutCount, Is.Zero);
        }
    }
}
