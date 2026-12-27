using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Presión, orden al defender y carrera al arco de la IA en cancha de once (D-254 y D-255).</summary>
    public sealed class BlockTests
    {
        private const float Dt = 1f / 60f;

        // La forma de presionar y de volver de antes de D-254, para comparar.
        private static MatchConfig Before()
        {
            var cfg = new MatchConfig();
            BlockConfig b = cfg.Block;
            b.PressCloseDistance = cfg.Ai.PressSprintDistance;
            b.PressMatchSpeed = float.MaxValue;
            b.LineLeaveCost = 0f;
            b.ReceiverPressChance = 0f;
            b.NearMarkBlend = cfg.Ai.MarkBlend;
            b.RecoverRunDistance = b.RecoverSprintDistance = float.MaxValue;
            return cfg;
        }

        // Fracción del tiempo en que el que tiene la pelota juega con un rival a menos de tres metros.
        private static float PressedShare(MatchConfig cfg, int matches)
        {
            long close = 0, all = 0;
            for (int k = 0; k < matches; k++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(700 + (ulong)k, cfg: cfg);
                while (!e.IsFinished)
                {
                    e.Tick();
                    if (e.Phase != MatchPhase.Playing || e.Owner == null || e.Owner.IsKeeper || e.TickCount % 6 != 0)
                    {
                        continue;
                    }

                    all++;
                    Vec2 at = e.Owner.Pos;
                    if (e.Teams[1 - e.Owner.Team].Players.Any(p => !p.SentOff && !p.IsKeeper && Vec2.Distance(p.Pos, at) < 3f))
                    {
                        close++;
                    }
                }
            }

            return close / (float)all;
        }

        [Test]
        public void TheRivalIsOnTopOfTheBallMuchMoreOften()
        {
            float now = PressedShare(new MatchConfig(), 12), before = PressedShare(Before(), 12);
            TestContext.Progress.WriteLine($"con un rival a menos de 3 m: {now:P0} (antes {before:P0})");
            Assert.That(now, Is.GreaterThan(0.5f));
            Assert.That(now, Is.GreaterThan(before + 0.08f));
        }

        [Test]
        public void AMidfielderGoesToTheBall_AndTheCentreBackHoldsTheLine()
        {
            MatchEngine e = MatchEngineTests.NewEngine(5);
            e.TestBeginOpenPlay();
            float dir = e.Teams[1].AttackDirection;
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(-dir * 40f, p.Index % 11 * 2f - 10f)); // lejos de la jugada, del lado del arco del equipo 0
            }

            MatchPlayer owner = e.Teams[0].Players[9];
            var ball = new Vec2(dir * 8f, 0f);
            MatchPlayer back = e.Teams[1].Players.First(p => p.Role == Position.CenterBack);
            MatchPlayer mid = e.Teams[1].Players.First(p => p.Role == Position.CentralMidfielder);
            e.TestPlace(owner, ball);
            e.TestGiveBall(owner);
            e.TestPlace(back, ball + new Vec2(dir * 7f, 0f));
            e.TestPlace(mid, ball + new Vec2(-dir * 10f, 0f));
            e.Tick();
            Assert.That(e.Teams[1].Presser, Is.SameAs(mid), "el volante está más lejos pero el que sale es él");
        }

        // La pelota la tiene el equipo 0 en el medio, con dos rivales a 12 y a 17 metros y los demás lejos: ¿salen los dos?
        private static bool TwoGoOut(bool person, int difficulty)
        {
            var cfg = new MatchConfig();
            var rng = new SeededRandom(5);
            MatchTeamSetup home = RosterFactory.CreateTeam(rng.Fork("home"), "H", 65f, Formations.F442, cfg.Styles[0]);
            // Sin la presión propia de la 4-3-3 (D-295): aquí se mide solo lo que agrega la dificultad.
            MatchTeamSetup away = RosterFactory.CreateTeam(rng.Fork("away"), "A", 65f, Formations.F4231, cfg.Styles[0]);
            var e = new MatchEngine(cfg, rng.Fork("engine"), home, away, awayDifficulty: difficulty);
            e.SetHuman(0, person);
            e.TestBeginOpenPlay();
            float dir = e.Teams[1].AttackDirection;
            foreach (MatchPlayer p in e.Players)
            {
                e.TestPlace(p, new Vec2(dir * 45f, p.Index % 11 * 2f - 10f));
            }

            MatchPlayer owner = e.Teams[0].Players[9];
            MatchPlayer[] rivals = e.Teams[1].Players.Where(p => !p.IsKeeper && p.Role != Position.CenterBack && p.Role != Position.LeftBack && p.Role != Position.RightBack).Take(2).ToArray();
            e.TestPlace(owner, Vec2.Zero);
            e.TestGiveBall(owner);
            e.TestPlace(rivals[0], new Vec2(-dir * 12f, 0f));
            e.TestPlace(rivals[1], new Vec2(0f, 17f));
            e.Tick();
            return e.Teams[1].Presser == rivals[0] && e.Teams[1].Presser2 == rivals[1];
        }

        [Test]
        public void AgainstAPerson_TwoRivalsGoOut_FromProfessionalUp()
        {
            Assert.That(TwoGoOut(true, 2), Is.True, "contra una persona, en Profesional");
            Assert.That(TwoGoOut(false, 2), Is.False, "máquina contra máquina no cambia");
            Assert.That(TwoGoOut(true, 0), Is.False, "en Principiante no aprietan de a dos");
        }

        [Test]
        public void AnAttackerAloneAgainstTheKeeper_RunsAndShoots([Range(1, 12)] int seed)
        {
            MatchEngine e = MatchEngineTests.NewEngine((ulong)seed);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            Vec2 goal = e.Pitch.GoalCenter(dir);
            foreach (MatchPlayer p in e.Players.Where(p => !p.IsKeeper))
            {
                e.TestPlace(p, new Vec2(dir * 5f, (p.Index % 11 - 5) * 5f)); // todos detrás de la pelota
            }

            MatchPlayer striker = e.Teams[0].Players[10];
            e.TestPlace(striker, goal - new Vec2(dir * 30f, 4f));
            e.TestPlace(e.Teams[1].Players[0], goal - new Vec2(dir * 2f, 0f));
            striker.Heading = new Vec2(dir, 0f).Angle;
            e.TestGiveBall(striker);
            int shots = e.Teams[0].Stats.Shots;
            float from = Vec2.Distance(striker.Pos, goal), closest = from;
            for (float t = 0f; t < 8f && e.Teams[0].Stats.Shots == shots && e.Owner?.Team != 1; t += Dt)
            {
                e.Tick();
                closest = Math.Min(closest, Vec2.Distance(striker.Pos, goal));
                Assert.That(e.Owner == null || e.Owner == striker || e.Owner.Team == 1, Is.True, "no la toca a un compañero");
            }

            Assert.That(closest, Is.LessThan(from - 8f), "encara");
            Assert.That(e.Teams[0].Stats.Shots > shots || e.Owner?.Team == 1 || e.Phase != MatchPhase.Playing, Is.True, "termina en remate o se la saca el arquero");
        }

        [Test]
        public void ThreeASide_DoesNotChange()
        {
            ulong Hash(Action<MatchConfig> change)
            {
                MatchConfig cfg = MatchConfig.CreateIndoor();
                change(cfg);
                MatchEngine e = IndoorTests.NewIndoor(77, cfg);
                for (int i = 0; i < 6000; i++)
                {
                    e.Tick();
                }

                return e.StateHash();
            }

            ulong normal = Hash(c => { });
            Assert.That(Hash(c =>
            {
                c.Block = new BlockConfig { PressCloseDistance = 0.1f, ReceiverPressChance = 5f, LineLeaveCost = 90f, HoldRadius = 9f, BallShiftY = 1f };
                c.Carry = new CarryConfig { OpenBonus = 3f, BackPassCost = 30f, ThroughBonus = 5f, AloneTouchScale = 0f };
            }), Is.EqualTo(normal));
        }
    }
}
