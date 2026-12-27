using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Penales a mano (D-271): la persona patea los suyos con la mira y ataja los del rival eligiendo a dónde se tira.</summary>
    public class PenaltyTests
    {
        private static MatchEngine Penalty(ulong seed, int team, bool human = true)
        {
            MatchEngine e = MatchEngineTests.NewEngine(seed);
            e.SetHuman(0, human);
            e.TestBeginOpenPlay();
            e.TestStartSetPiece(RestartKind.Penalty, team, e.Pitch.PenaltySpot(e.Teams[team].AttackDirection));
            return e;
        }

        private static void Until(MatchEngine e, Func<bool> done, float seconds, Func<MatchInput> input = null)
        {
            for (int i = 0; i < 60 * seconds && !done(); i++)
            {
                if (input != null)
                {
                    e.SetInput(0, input());
                }

                e.Tick();
            }
        }

        private static MatchInput Aim(float side, float height, bool shoot = false, float power = 0.6f, bool dive = false) =>
            new MatchInput { HasAim = true, AimSide = side, AimHeight = height, Shoot = shoot, ShootPower = shoot ? power : 0f, Dive = dive };

        private enum End { Goal, Saved, Off }

        /// <summary>Mira que deja la pelota en ese lugar del arco, medido como antes: −1 y 1 pegado a los palos, 0 al ras y 1 debajo del travesaño.</summary>
        internal static MatchInput On(MatchEngine e, float side, float height, float power)
        {
            e.PenaltyAim(side, height, out float y, out float z);
            e.TakeAim(1f, 1f, out float far, out float top);
            float low = e.Config.Penalty.AimLow;
            return Aim(y / far, (z - low) / (top - low), true, power);
        }

        /// <summary>Durante la carrera frena la aguja a esa distancia del medio del verde (en fracción de la barra).</summary>
        internal static MatchInput StopAt(MatchEngine e, float off = 0f)
        {
            PrecisionBar bar = e.Precision;
            return new MatchInput { Strike = bar.Visible && !bar.Struck && bar.Needle >= bar.Spot + off };
        }

        /// <summary>La persona patea con esa mira y esa fuerza.</summary>
        private static End Take(ulong seed, float side, float height, float power, out MatchEngine e)
        {
            e = Penalty(seed, 0);
            MatchEngine m = e;
            Until(e, () => m.AwaitingHumanRestart, 15f);
            Assert.That(e.AwaitingHumanRestart, Is.True, "el penal del partido lo patea la persona");
            e.SetInput(0, On(e, side, height, power));
            Until(e, () => m.Phase == MatchPhase.Playing, 4f, () => StopAt(m, 0.05f)); // un poco tarde: como juega una persona
            return Outcome(e, 0);
        }

        private static End Outcome(MatchEngine e, int kicking)
        {
            int goals = e.Teams[kicking].Stats.Goals, saves = e.Teams[1 - kicking].Stats.Saves;
            for (int i = 0; i < 60 * 3; i++)
            {
                e.Tick();
                if (e.Teams[kicking].Stats.Goals > goals)
                {
                    return End.Goal;
                }

                if (e.Teams[1 - kicking].Stats.Saves > saves)
                {
                    return End.Saved;
                }
            }

            return End.Off;
        }

        [Test]
        public void ThePerson_TakesThePenaltyOfTheMatch_WhenTheyWant()
        {
            MatchEngine e = Penalty(1, 0);
            float minute = e.Minute;
            Until(e, () => e.PenaltyToTake(0) && e.AwaitingHumanRestart, 15f);
            Assert.That(e.PenaltyScene, Is.True);
            float clock = e.Minute;
            Until(e, () => e.Phase != MatchPhase.SetPiece, 10f, () => Aim(0.5f, 0.5f));
            Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece), "nadie patea por ella");
            Assert.That(e.Minute, Is.EqualTo(clock), "apuntar no cuesta minutos");
            foreach (MatchPlayer p in e.Players.Where(p => p != e.Taker && !p.IsKeeper))
            {
                Assert.That(e.Pitch.InPenaltyArea(e.Teams[0].AttackDirection, p.Pos), Is.False, "los demás, fuera del área");
            }
        }

        /// <summary>Con el partido andando y después de cada gol, el remate pedido desde que aparece el botón nunca se pierde.</summary>
        [Test]
        public void AShotIsNeverLost_WhateverTheTeamsWereDoing()
        {
            int lost = 0;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(seed);
                e.SetHuman(0, true);
                for (int k = 0; k < 4; k++)
                {
                    Until(e, () => e.Phase == MatchPhase.Playing, 90f);
                    Until(e, () => false, 0.7f);
                    Until(e, () => e.Phase == MatchPhase.Playing, 90f);
                    e.TestStartSetPiece(RestartKind.Penalty, 0, e.Pitch.PenaltySpot(e.Teams[0].AttackDirection));
                    Until(e, () => e.PenaltyToTake(0), 30f);
                    Until(e, () => false, 0.8f, () => Aim(0.7f, 0.3f));
                    Until(e, () => false, 0.45f, () => new MatchInput { HasAim = true, AimSide = 0.7f, AimHeight = 0.3f, ShootHeld = true });
                    e.SetInput(0, Aim(0.7f, 0.3f, true, 0.6f));
                    Until(e, () => e.PenaltyRunUp, 3f, () => Aim(-0.7f, 0.9f));
                    lost += e.PenaltyRunUp ? 0 : 1;
                    Until(e, () => e.Phase == MatchPhase.Playing, 40f);
                    Until(e, () => false, 2f);
                }
            }

            Assert.That(lost, Is.Zero, "remates perdidos");
        }

        /// <summary>El botón que venía apretado de la jugada no patea el penal.</summary>
        [Test]
        public void AButtonCarriedFromThePlay_DoesNotTakeThePenalty()
        {
            MatchEngine e = Penalty(4, 0);
            e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.8f });
            Until(e, () => e.PenaltyRunUp, 8f, () => Aim(0f, 0.4f));
            Assert.That(e.PenaltyRunUp, Is.False);
            Assert.That(e.AwaitingHumanRestart, Is.True, "sigue esperando a la persona");
        }

        [TestCase(0.9f, 0.1f)]
        [TestCase(-0.9f, 0.6f)]
        [TestCase(0f, 0.9f)]
        public void TheBallGoesWhereTheReticleIs(float side, float height)
        {
            MatchEngine e = Penalty(2, 0);
            Until(e, () => e.AwaitingHumanRestart, 15f);
            Vec2 from = e.Taker.Pos;
            e.SetInput(0, On(e, side, height, 0.4f));
            Until(e, () => e.Phase == MatchPhase.Playing, 4f, () => StopAt(e));
            Assert.That(Vec2.Distance(from, e.LastToucher.Pos), Is.GreaterThan(2f), "tomó carrera");
            e.PenaltyAim(side, height, out float y, out float z);
            float dir = e.Teams[0].AttackDirection;
            Vec3 at = e.Ball.Pos;
            for (int i = 0; i < 120 && e.Ball.Pos.X * dir < e.Pitch.HalfLength - 1.4f && e.Phase == MatchPhase.Playing; i++)
            {
                e.Tick();
                at = e.Ball.Pos;
            }

            Assert.That(at.Y, Is.EqualTo(y).Within(0.45f));
            Assert.That(at.Z, Is.EqualTo(z).Within(0.45f));
        }

        [Test]
        public void Placement_Pays_AndPowerIsARisk()
        {
            float[] Rates(float side, float height, float power, int n = 400)
            {
                var r = new float[3];
                for (ulong s = 1; s <= (ulong)n; s++)
                {
                    r[(int)Take(s, s % 2 == 0 ? side : -side, height, power, out _)] += 100f / n;
                }

                TestContext.Out.WriteLine($"mira {side:0.0}/{height:0.0} fuerza {power:0.0}: gol {r[0]:0}% atajado {r[1]:0}% afuera {r[2]:0}%");
                return r;
            }

            float[] corner = Rates(0.95f, 0.15f, 0.6f), soft = Rates(0.95f, 0.15f, 0.02f), hard = Rates(0.95f, 0.85f, 1f), near = Rates(0.45f, 0.4f, 0.5f);
            Rates(0f, 0.5f, 0.6f);
            Assert.That(corner[0], Is.InRange(70f, 92f), "bien puesto entra casi siempre");
            Assert.That(near[0], Is.LessThan(corner[0] - 5f), "cerca del arquero, menos");
            Assert.That(soft[1], Is.GreaterThan(corner[1]), "suave le da tiempo");
            Assert.That(hard[2], Is.GreaterThan(corner[2] + 5f), "a toda fuerza y al ángulo se puede ir");
        }

        [Test]
        public void TheKeeper_DivesWhereThePersonChooses()
        {
            int saved = 0, goals = 0, off = 0, n = 600, hinted = 0;
            var rng = new SeededRandom(9);
            for (ulong seed = 1; seed <= (ulong)n; seed++)
            {
                MatchEngine e = Penalty(seed, 1);
                Until(e, () => e.PenaltyRunUp, 15f);
                Assert.That(e.PenaltyToSave(0), Is.True);
                float side = rng.NextFloat() < 0.5f ? -0.75f : 0.75f;
                e.SetInput(0, Aim(side, 0.4f, dive: true));
                Until(e, () => e.Phase == MatchPhase.Playing, 4f);
                MatchPlayer keeper = e.Teams[0].Players[0];
                float start = keeper.Pos.Y;
                End end = Outcome(e, 1);
                saved += end == End.Saved ? 1 : 0;
                goals += end == End.Goal ? 1 : 0;
                off += end == End.Off ? 1 : 0;
                hinted += keeper.DiveSide == MathF.Sign(side) ? 1 : 0;
                _ = start;
            }

            TestContext.Out.WriteLine($"adivinando un palo: gol {100f * goals / n:0}% atajado {100f * saved / n:0}% afuera {100f * off / n:0}%; fue a su lado {100f * hinted / n:0}%");
            Assert.That(100f * saved / n, Is.InRange(16f, 32f));
            Assert.That(100f * hinted / n, Is.GreaterThan(97f));
        }

        /// <summary>Llevar el joystick a fondo (lo natural en el teléfono) no puede ser peor que apuntar justo: el arquero llega hasta donde llega.</summary>
        [Test]
        public void TheStickPushedAllTheWay_SavesLikeAGoodAim()
        {
            int Saves(float side, int n = 600)
            {
                int saved = 0;
                for (ulong seed = 1; seed <= (ulong)n; seed++)
                {
                    MatchEngine e = Penalty(seed, 1);
                    Until(e, () => e.PenaltyRunUp, 15f);
                    e.SetInput(0, Aim(seed % 2 == 0 ? side : -side, 0.4f, dive: true));
                    Until(e, () => e.Phase == MatchPhase.Playing, 4f);
                    saved += Outcome(e, 1) == End.Saved ? 1 : 0;
                }

                return 100 * saved / n;
            }

            int good = Saves(0.75f), full = Saves(1f);
            TestContext.Out.WriteLine($"apuntando a 0,75: ataja {good}%; con el joystick a fondo: {full}%");
            Assert.That(full, Is.GreaterThanOrEqualTo(good - 5));
        }

        [Test]
        public void ReadingTheBody_SavesMore_AndStandingStillSavesLittle()
        {
            int Saves(int mode, int n = 500)
            {
                int saved = 0;
                for (ulong seed = 1; seed <= (ulong)n; seed++)
                {
                    MatchEngine e = Penalty(seed, 1);
                    Until(e, () => e.PenaltyRunUp, 15f);
                    float dir = e.Teams[1].AttackDirection, side = 0f;
                    Until(e, () => e.Phase == MatchPhase.Playing, 4f, () =>
                    {
                        if (mode == 0 || e.Taker == null)
                        {
                            return default;
                        }

                        Vec2 look = Vec2.FromAngle(e.Taker.Heading);
                        side = look.Y > 0.12f ? 0.75f : look.Y < -0.12f ? -0.75f : 0f;
                        return Aim(side, 0.4f, dive: true);
                    });
                    saved += Outcome(e, 1) == End.Saved ? 1 : 0;
                    _ = dir;
                }

                TestContext.Out.WriteLine($"{(mode == 0 ? "quieto" : "leyendo el cuerpo")}: {100f * saved / n:0}%");
                return 100 * saved / n;
            }

            int still = Saves(0), reading = Saves(1);
            Assert.That(still, Is.LessThan(14));
            Assert.That(reading, Is.InRange(28, 52));
        }

        [Test]
        public void ALateOrder_StillDives()
        {
            MatchEngine e = Penalty(5, 1);
            Until(e, () => e.Phase == MatchPhase.Playing, 15f);
            for (int i = 0; i < 9; i++)
            {
                e.Tick();
            }

            e.SetInput(0, Aim(0.8f, 0.3f, dive: true));
            Until(e, () => e.Teams[0].Players[0].Action == PlayerAction.Dive, 1f);
            Assert.That(e.Teams[0].Players[0].Action, Is.EqualTo(PlayerAction.Dive));
            Assert.That(e.Teams[0].Players[0].DiveSide, Is.EqualTo(1f));
        }

        [Test]
        public void TheRival_LearnsWhereYouAlwaysShoot()
        {
            int Goals(bool always)
            {
                int goals = 0;
                for (ulong seed = 1; seed <= 90; seed++)
                {
                    MatchEngine e = MatchEngineTests.NewEngine(seed);
                    e.SetHuman(0, true);
                    e.TestBeginOpenPlay();
                    for (int k = 0; k < 6; k++)
                    {
                        e.TestStartSetPiece(RestartKind.Penalty, 0, e.Pitch.PenaltySpot(e.Teams[0].AttackDirection));
                        Until(e, () => e.AwaitingHumanRestart, 15f);
                        e.SetInput(0, On(e, always || k % 2 == 0 ? 0.9f : -0.9f, 0.2f, 0.6f));
                        Until(e, () => e.Phase == MatchPhase.Playing, 4f, () => StopAt(e));
                        goals += Outcome(e, 0) == End.Goal ? 1 : 0;
                        e.TestBeginOpenPlay();
                    }
                }

                return goals;
            }

            int varied = Goals(false), always = Goals(true);
            TestContext.Out.WriteLine($"variando {varied}, siempre al mismo palo {always} de 540");
            Assert.That(always, Is.LessThan(varied));
        }
    }
}
