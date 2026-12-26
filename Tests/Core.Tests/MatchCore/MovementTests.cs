using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Movimiento fluido: el cuerpo tiene peso al girar, el que llegó a su lugar se queda y nadie cambia de idea en cada pase.</summary>
    [TestFixture]
    public class MovementTests
    {
        private const float Dt = 1f / 60f;

        private static MatchPlayer Runner(PlayerConfig c, float speed)
        {
            MatchPlayer p = MatchEngineTests.NewEngine(1).Players[9];
            p.Halt();
            p.Pos = Vec2.Zero;
            p.Heading = 0f;
            p.Speed = speed;
            p.SpeedFactor = 1f;
            return p;
        }

        [Test]
        public void ARunner_TurnsWithWeight_AndDoesNotOvershoot([Values(45f, 90f, 170f)] float degrees)
        {
            var c = new PlayerConfig();
            MatchPlayer p = Runner(c, 7f);
            float wanted = degrees * MathUtil.Deg2Rad, before = 0f, farthest = 0f, took = 0f;
            for (int i = 0; i < 120; i++)
            {
                p.Target = p.Pos + Vec2.FromAngle(wanted) * 20f;
                PlayerMotion.Step(p, Dt, c);
                Assert.That(MathF.Abs(p.TurnVelocity - before), Is.LessThanOrEqualTo(c.TurnAcceleration * Dt * 1.001f), "el giro no aparece de golpe");
                before = p.TurnVelocity;
                farthest = MathF.Max(farthest, p.Heading);
                took = MathUtil.AngleDiff(wanted, p.Heading) > 0.25f ? (i + 1) * Dt : took;
            }

            Assert.That(farthest, Is.LessThan(wanted + 0.1f), "no se pasa de largo y vuelve");
            Assert.That(took, Is.InRange(0.12f, 0.9f), "gira como una persona: ni al instante ni como un camión");
        }

        [Test]
        public void FasterMeansAWiderCurve_AndTheAlertPlayerAnswersSooner()
        {
            var c = new PlayerConfig();
            float Turned(float speed, float agility)
            {
                MatchPlayer p = Runner(c, speed);
                p.Agility = agility;
                for (int i = 0; i < 12; i++)
                {
                    p.Speed = speed;
                    PlayerMotion.Turn(p, MathF.PI * 0.5f - p.Heading, 1f, Dt, c);
                }

                return p.Heading;
            }

            Assert.That(Turned(8f, 1f), Is.LessThan(Turned(3f, 1f)));
            Assert.That(Turned(5f, c.AlertAgility), Is.GreaterThan(Turned(5f, 1f)));
        }

        [Test]
        public void HeWhoArrived_DoesNotStartAgainForAStep()
        {
            var c = new PlayerConfig();
            float Walked(float startRadius)
            {
                MatchPlayer p = Runner(c, 0f);
                p.Target = p.Pos;
                float walked = 0f;
                for (int i = 0; i < 600; i++)
                {
                    p.Target = new Vec2(i / 30 % 2 == 0 ? 0f : 0.6f, 0f); // el puesto se corre un poco, para un lado y para el otro
                    PlayerMotion.Step(p, Dt, c, 1f, startRadius);
                    walked += p.Speed * Dt;
                }

                return walked;
            }

            Assert.That(Walked(0f), Is.GreaterThan(2f), "sin tolerancia va y viene");
            Assert.That(Walked(c.StartRadius), Is.EqualTo(0f));

            MatchPlayer far = Runner(c, 0f);
            far.Settled = true;
            far.Target = new Vec2(c.StartRadius + 0.5f, 0f);
            for (int i = 0; i < 120; i++)
            {
                PlayerMotion.Step(far, Dt, c, 1f, c.StartRadius);
            }

            Assert.That(Vec2.Distance(far.Pos, far.Target), Is.LessThan(c.StopRadius + 0.05f), "si de verdad se corrió, va hasta el lugar");
        }

        [Test]
        public void InAMatch_NobodyShakes()
        {
            // Por minuto en juego de cada uno: cuántas veces gira a un lado y al otro en menos de medio segundo. Antes, 57 los jugadores y 162 los arqueros.
            double[] flips = new double[2], minutes = new double[2];
            for (ulong seed = 1; seed <= 2; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                var before = new float[e.Players.Length];
                var side = new int[e.Players.Length];
                var since = new int[e.Players.Length];
                bool ready = false;
                for (int t = 0; t < 60 * 150; t++)
                {
                    e.Tick();
                    bool counts = ready && e.Phase == MatchPhase.Playing;
                    for (int i = 0; i < e.Players.Length; i++)
                    {
                        MatchPlayer p = e.Players[i];
                        float turn = MathUtil.AngleDiff(p.Heading, before[i]) / MathUtil.Deg2Rad * 60f;
                        before[i] = p.Heading;
                        if (!counts)
                        {
                            side[i] = 0;
                            continue;
                        }

                        int who = p.IsKeeper ? 1 : 0, now = MathF.Abs(turn) < 40f ? 0 : MathF.Sign(turn);
                        minutes[who] += 1.0 / 3600;
                        if (now != 0)
                        {
                            flips[who] += side[i] != 0 && now != side[i] && t - since[i] < 30 ? 1 : 0;
                            side[i] = now;
                            since[i] = t;
                        }
                    }

                    ready = e.Phase == MatchPhase.Playing;
                }
            }

            TestContext.Out.WriteLine($"jugadores {flips[0] / minutes[0]:0.0} · arqueros {flips[1] / minutes[1]:0.0}");
            Assert.That(flips[0] / minutes[0], Is.LessThan(42), "jugadores");
            Assert.That(flips[1] / minutes[1], Is.LessThan(25), "arqueros");
        }
    }
}
