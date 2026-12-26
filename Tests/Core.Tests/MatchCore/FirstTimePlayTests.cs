using System;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>
    /// Tiro y pase de primera (D-241): con la orden ya pedida, el jugador va a buscar el pase y lo juega en el mismo contacto, venga despacio,
    /// fuerte o a media altura, sin pararse a controlarlo.
    /// </summary>
    public class FirstTimePlayTests
    {
        private const int Seeds = 40;

        /// <summary>Un compañero le pasa el balón al delantero, de espaldas al arco y con un marcador cerca.</summary>
        private static MatchEngine Pass(ulong seed, float speed, float height, float wide)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(-dir * (20f + p.Index), p.Index * 2.7f - 30f));
            }

            MatchPlayer striker = e.Teams[0].Players[10], passer = e.Teams[0].Players[8];
            var spot = new Vec2(dir * 35f, 3f);
            var from = new Vec2(dir * 22f, -4f);
            e.TestPlace(e.Teams[1].Players[0], new Vec2(dir * 51f, 0f));
            e.TestPlace(striker, spot);
            e.TestPlace(passer, from);
            e.TestPlace(e.Teams[0].Players[9], new Vec2(dir * 30f, 12f));
            e.TestPlace(e.Teams[1].Players[3], spot + new Vec2(dir * 3.5f, 1.5f));
            striker.Heading = (from - spot).Angle;
            e.Teams[0].Controlled = striker;
            Vec2 way = (spot - from).Normalized;
            Vec2 aim = (spot + new Vec2(-way.Y, way.X) * wide - from).Normalized;
            float flight = Vec2.Distance(spot, from) / speed;
            float rise = height > 0f ? (height - 0.2f) / flight + 0.5f * e.Config.Ball.Gravity * flight : 0f;
            e.TestPlaceBall(new Vec3(from.X, from.Y, height > 0f ? 0.2f : 0.11f), new Vec3(aim.X * speed, aim.Y * speed, rise), passer);
            e.TestMarkPass(passer, striker);
            passer.KickTimer = 0.6f; // recién la soltó
            return e;
        }

        /// <summary>Pasos entre que el balón llega al alcance del jugador y sale pateado por él; -1 si no lo jugó.</summary>
        private static int TicksToPlay(MatchEngine e, MatchInput order, out bool controlled)
        {
            MatchPlayer striker = e.Teams[0].Players[10];
            int arrived = -1;
            controlled = false;
            for (int i = 0; i < 60 * 4 && e.Phase == MatchPhase.Playing; i++)
            {
                e.SetInput(0, i == 0 ? order : new MatchInput { Move = order.Move, ShootHeld = order.ShootHeld });
                e.Tick();
                if (arrived < 0 && Vec2.Distance(e.Ball.Pos.Horizontal, striker.Pos) < 1.2f)
                {
                    arrived = i;
                }

                controlled |= e.Owner == striker;
                if (e.LastToucher == striker && e.Owner == null)
                {
                    return i - Math.Max(arrived, 0);
                }

                if (e.LastToucher != null && e.LastToucher.Team == 1)
                {
                    return -1;
                }
            }

            return -1;
        }

        [TestCase(13f, 0f, 0.8f, true)]
        [TestCase(18f, 0f, 0.6f, true)]
        [TestCase(22f, 0f, 0.4f, true)]   // un pase tan fuerte antes rebotaba en el que lo recibía
        [TestCase(14f, 0.8f, 0.5f, true)] // a media altura
        [TestCase(13f, 0f, 0.8f, false)]
        [TestCase(18f, 0f, 0.6f, false)]
        [TestCase(22f, 0f, 0.4f, false)]
        [TestCase(14f, 0.8f, 0.5f, false)]
        public void TheOrderGivenEarly_IsPlayedAtTheFirstContact(float speed, float height, float wide, bool shoot)
        {
            int played = 0, settled = 0, slowest = 0;
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = Pass(seed, speed, height, wide);
                MatchInput order = shoot ? new MatchInput { Shoot = true, ShootPower = 0.8f } : new MatchInput { Pass = true };
                int ticks = TicksToPlay(e, order, out bool controlled);
                if (ticks < 0)
                {
                    continue;
                }

                played++;
                settled += controlled ? 1 : 0;
                slowest = Math.Max(slowest, ticks);
                Assert.That(e.Teams[0].Stats.Shots, Is.EqualTo(shoot ? 1 : 0), "semilla " + seed);
            }

            TestContext.Out.WriteLine($"{speed} m/s, {height} m: de primera {played}/{Seeds}, controló antes {settled}, lo más lento {slowest / 60f:0.00} s");
            Assert.That(played, Is.GreaterThanOrEqualTo(Seeds * 75 / 100));
            Assert.That(settled, Is.LessThanOrEqualTo(played / 10), "no se para a controlarla");
            Assert.That(slowest / 60f, Is.LessThan(0.35f), "ni a acomodarse");
        }

        [Test]
        public void TheStickAimsTheKick_AndDoesNotTakeThePlayerAwayFromTheBall()
        {
            int played = 0;
            for (ulong seed = 1; seed <= Seeds; seed++)
            {
                MatchEngine e = Pass(seed, 18f, 0f, 0.6f);
                var order = new MatchInput { Shoot = true, ShootPower = 0.8f, Move = new Vec2(e.Teams[0].AttackDirection, 0f) };
                played += TicksToPlay(e, order, out _) >= 0 ? 1 : 0;
            }

            Assert.That(played, Is.GreaterThanOrEqualTo(Seeds * 75 / 100), "apuntar al arco con el joystick ya no lo saca de la jugada");
        }

        [Test]
        public void HoldingShoot_OnTheGround_WaitsForTheRelease()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = Pass(seed, 14f, 0f, 0f);
                for (int i = 0; i < 60 * 2 && e.Phase == MatchPhase.Playing; i++)
                {
                    e.SetInput(0, new MatchInput { ShootHeld = true });
                    e.Tick();
                }

                Assert.That(e.Teams[0].Stats.Shots, Is.Zero, "todavía está cargando la potencia, semilla " + seed);
            }
        }

        [Test]
        public void TheFingerThatHeadedTheBall_DoesNotKickAgainUntilItIsLifted()
        {
            MatchEngine e = MatchEngineTests.NewEngine(3);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            var spot = new Vec2(dir * (e.Pitch.HalfLength - 9f), 0f);
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(dir * (p.Team == 0 ? -20f : 45f), p.Index * 2.7f - 30f)); // los rivales, detrás: nadie en fuera de juego
            }

            e.TestPlace(e.Teams[0].Players[9], spot);
            e.TestPlace(e.Teams[1].Players[0], new Vec2(dir * (e.Pitch.HalfLength - 1f), 0f));
            e.TestCross(e.Teams[0].Players[7], new Vec3(spot.X, 0f, 2.5f), new Vec3(0f, 0f, -2f));
            for (int i = 0; i < 30 && e.LastToucher == e.Teams[0].Players[7]; i++)
            {
                e.SetInput(0, new MatchInput { ShootHeld = true });
                e.Tick();
            }

            Assert.That(e.Teams[0].Stats.Shots, Is.EqualTo(1), "cabeceó con el dedo apretado");
            e.SetInput(0, new MatchInput { ShootHeld = true });
            Assert.That(e.Teams[0].HoldSpent, Is.True, "esa pulsación ya se usó");
            e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.5f });
            Assert.That(e.Teams[0].Input.Shoot, Is.False, "y soltarlo no patea otra vez");
            e.SetInput(0, default);
            e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.5f });
            Assert.That(e.Teams[0].Input.Shoot, Is.True, "una pulsación nueva sí");
        }

        [Test]
        public void AnOldPress_WithALooseBall_IsNotPlayedOnRecovery()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.SetHuman(0, true);
                e.TestBeginOpenPlay();
                foreach (MatchPlayer p in e.Players)
                {
                    e.TestPlace(p, new Vec2(-30f, p.Index * 2.7f - 30f));
                }

                MatchPlayer me = e.Teams[0].Players[7];
                e.TestPlace(me, new Vec2(0f, 0f));
                e.Teams[0].Controlled = me;
                e.TestPlaceBall(new Vec3(9f, 0f, 0.11f), new Vec3(0f, 0f, 0f), e.Teams[1].Players[5]); // suelta: nadie se la pasó
                e.SetInput(0, new MatchInput { Pass = true, Move = new Vec2(1f, 0f) });
                for (int i = 0; i < 60 * 4 && e.Owner != me; i++)
                {
                    e.Tick();
                    e.SetInput(0, new MatchInput { Move = new Vec2(1f, 0f) });
                }

                Assert.That(e.Owner, Is.SameAs(me), "la recuperó y la tiene, semilla " + seed);
                for (int i = 0; i < 30; i++)
                {
                    e.Tick();
                }

                Assert.That(e.LastToucher, Is.SameAs(me));
                Assert.That(e.Teams[0].Input.Pass, Is.False);
            }
        }
    }
}
