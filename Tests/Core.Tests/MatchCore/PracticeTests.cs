using System;
using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Modo Entrenamiento: práctica libre, tiros libres y penales en la cancha cerrada.</summary>
    public class PracticeTests
    {
        private const int Minute = 60 * 60;

        private static MatchEngine Practice(PracticeDrill drill, ulong seed = 1, bool human = false)
        {
            MatchConfig config = MatchConfig.CreateIndoor();
            config.ApplyPractice();
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            var e = new MatchEngine(config, rng.Fork("engine"), RosterFactory.CreateTeam(teams, "H", 70f, Formations.Indoor3, config.Styles[0]),
                RosterFactory.CreateTeam(teams, "A", 70f, Formations.IndoorKeeper, config.Styles[0]));
            e.SetHuman(0, human);
            e.BeginPractice(drill);
            return e;
        }

        private static void Run(MatchEngine e, int ticks, Action each = null)
        {
            for (int i = 0; i < ticks; i++)
            {
                e.Tick();
                each?.Invoke();
            }
        }

        [TestCase(PracticeDrill.FreeKicks, 0.10f, 0.60f)]
        [TestCase(PracticeDrill.Penalties, 0.55f, 0.90f)]
        public void Drills_RepeatByThemselves_WithReasonableScoring(PracticeDrill drill, float min, float max)
        {
            int goals = 0, attempts = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                MatchEngine e = Practice(drill, seed);
                Run(e, 8 * Minute);
                goals += e.PracticeGoals;
                attempts += e.PracticeAttempts;
                Assert.That(e.IsFinished, Is.False, "la práctica no termina sola");
                Assert.That(e.HalfElapsed, Is.EqualTo(0f), "el reloj no corre");
            }

            TestContext.Out.WriteLine(drill + ": " + goals + "/" + attempts + " = " + goals / (float)attempts);
            Assert.That(attempts, Is.GreaterThan(150));
            Assert.That(goals / (float)attempts, Is.InRange(min, max));
        }

        [TestCase(PracticeDrill.FreeKicks, 0.10f, 0.60f)]
        [TestCase(PracticeDrill.Penalties, 0.55f, 0.92f)]
        public void APersonWhoAimsAtTheSides_ScoresAReasonableShare(PracticeDrill drill, float min, float max)
        {
            for (float power = 0.5f; power <= 0.95f; power += 0.2f)
            {
                int goals = 0, attempts = 0;
                for (ulong seed = 1; seed <= 4; seed++)
                {
                    MatchEngine e = Practice(drill, seed, true);
                    Run(e, 8 * Minute, () => e.SetInput(0, e.AwaitingHumanRestart
                        ? new MatchInput { Shoot = true, ShootPower = power, Move = new Vec2(0.6f, e.PracticeAttempts % 2 == 0 ? 0.8f : -0.8f) }
                        : default));
                    goals += e.PracticeGoals;
                    attempts += e.PracticeAttempts;
                }

                TestContext.Out.WriteLine("persona " + drill + " fuerza " + power.ToString("F1") + ": " + goals + "/" + attempts + " = " + goals / (float)attempts);
                Assert.That(goals / (float)attempts, Is.InRange(min, max), "fuerza " + power);
            }
        }

        [Test]
        public void FreePractice_GivesTheBallBack_AndNeverStops()
        {
            MatchEngine e = Practice(PracticeDrill.Free, 3);
            int rivalStreak = 0, worst = 0;
            Run(e, 10 * Minute, () =>
            {
                rivalStreak = e.Owner != null && e.Owner.Team == 1 ? rivalStreak + 1 : 0;
                worst = Math.Max(worst, rivalStreak);
            });
            TestContext.Out.WriteLine("libre: " + e.PracticeGoals + "/" + e.PracticeAttempts);
            Assert.That(worst, Is.LessThan(90), "el arquero devuelve la pelota enseguida");
            Assert.That(e.PracticeGoals, Is.GreaterThan(5));
            Assert.That(e.PracticeAttempts, Is.GreaterThan(e.PracticeGoals));
            Assert.That(e.Players.All(p => p.Stamina > 0.99f), Is.True, "nadie se cansa");
        }

        [Test]
        public void EachDrill_UsesOnlyThePlayersItNeeds()
        {
            int OnPitch(MatchEngine e, int team) => e.Teams[team].Players.Count(p => !p.SentOff);
            MatchEngine free = Practice(PracticeDrill.Free), kicks = Practice(PracticeDrill.FreeKicks), penalties = Practice(PracticeDrill.Penalties);
            Assert.That((OnPitch(free, 0), OnPitch(free, 1)), Is.EqualTo((3, 1)));
            Assert.That((OnPitch(kicks, 0), OnPitch(kicks, 1)), Is.EqualTo((1, 3)));
            Assert.That((OnPitch(penalties, 0), OnPitch(penalties, 1)), Is.EqualTo((1, 1)));
        }

        [TestCase(PracticeDrill.FreeKicks)]
        [TestCase(PracticeDrill.Penalties)]
        public void ThePerson_TakesEveryKick_WithNoTimeLimit_AndTakersRotate(PracticeDrill drill)
        {
            MatchEngine e = Practice(drill, 5, true);
            Run(e, Minute);
            Assert.That(e.AwaitingHumanRestart, Is.True, "espera a la persona todo lo que haga falta");
            Assert.That(e.PracticeAttempts, Is.EqualTo(0));
            var takers = new System.Collections.Generic.HashSet<int>();
            for (int kick = 1; kick <= 3; kick++)
            {
                for (int guard = 0; !e.AwaitingHumanRestart && guard < Minute; guard++)
                {
                    e.Tick();
                }

                takers.Add(e.Taker.Index);
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.7f, Move = new Vec2(0.8f, 0.4f) });
                e.Tick();
                e.SetInput(0, default);
                for (int guard = 0; e.PracticeAttempts < kick && guard < Minute; guard++)
                {
                    e.Tick();
                }

                Assert.That(e.PracticeAttempts, Is.EqualTo(kick));
            }

            Assert.That(takers.Count, Is.EqualTo(3), "patean los tres por turno");
        }

        [Test]
        public void RandomInputs_NeverBreakThePractice()
        {
            foreach (PracticeDrill drill in Enum.GetValues(typeof(PracticeDrill)))
            {
                MatchEngine e = Practice(drill, 9, true);
                var rng = new SeededRandom(77);
                Run(e, 4 * Minute, () =>
                {
                    float r = rng.NextFloat();
                    e.SetInput(0, new MatchInput
                    {
                        Move = new Vec2(rng.NextFloat() * 2f - 1f, rng.NextFloat() * 2f - 1f), Pass = r < 0.02f, Shoot = r > 0.98f, ShootPower = 0.6f,
                        Cross = r > 0.4f && r < 0.41f, Through = r > 0.5f && r < 0.51f, Clear = r > 0.6f && r < 0.61f
                    });
                    Assert.That(float.IsNaN(e.Ball.Pos.X), Is.False);
                    Assert.That(e.Phase, Is.Not.EqualTo(MatchPhase.Finished));
                });
                Assert.That(e.PracticeAttempts, Is.GreaterThan(3), drill.ToString());
            }
        }
    }
}
