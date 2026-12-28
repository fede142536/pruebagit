using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Defender al que encara y niveles de dificultad que se notan: ya no alcanza con gambetear a todos (D-268).</summary>
    public sealed class RunnerDefenseTests
    {
        private const int Levels = 5, MatchesPerLevel = 20, MaxParallel = 3;

        // El equipo 0 (persona) lleva la pelota hacia el arco; los demás, lejos salvo los que se piden.
        private static MatchEngine Run(Vec2 owner, params Vec2[] defenders)
        {
            MatchEngine e = MatchEngineTests.NewEngine(11);
            e.SetHuman(0, true);
            e.TestBeginOpenPlay();
            float dir = e.Teams[0].AttackDirection;
            foreach (MatchPlayer p in e.Players)
            {
                if (!p.IsKeeper)
                {
                    e.TestPlace(p, new Vec2(-dir * 45f, p.Index % 11 * 4f - 20f)); // todos superados
                }
            }

            for (int i = 0; i < defenders.Length; i++)
            {
                e.TestPlace(e.Teams[1].Players[6 + i], new Vec2(dir * defenders[i].X, defenders[i].Y)); // volantes y delanteros
            }

            MatchPlayer runner = e.Teams[0].Players[9];
            e.TestPlace(runner, new Vec2(dir * owner.X, owner.Y));
            runner.Heading = dir > 0f ? 0f : MathF.PI;
            runner.Speed = 5f;
            e.TestGiveBall(runner);
            return e;
        }

        private static void Advance(MatchEngine e, float seconds)
        {
            for (int i = 0; i < seconds * e.Config.TickRate; i++)
            {
                e.SetInput(0, new MatchInput { Move = new Vec2(e.Teams[0].AttackDirection, 0f), Sprint = true });
                e.Tick();
            }
        }

        [Test]
        public void TheOneBetweenTheRunnerAndTheGoal_StepsUp_NotTheBeatenOne()
        {
            MatchEngine e = Run(new Vec2(0f, 0f), new Vec2(-2f, 0f), new Vec2(9f, 1f));
            MatchPlayer beaten = e.Teams[1].Players[6], ahead = e.Teams[1].Players[7];
            Advance(e, 0.2f);
            Assert.That(e.Teams[1].Presser, Is.SameAs(ahead), "sale el que está del lado del arco");
            Assert.That(e.Teams[1].Presser, Is.Not.SameAs(beaten), "aunque el superado esté más cerca");
        }

        [Test]
        public void HeStandsUpToTheRunner_InsteadOfBackingOffAllTheWay()
        {
            MatchEngine e = Run(new Vec2(0f, 0f), new Vec2(12f, 0f));
            MatchPlayer defender = e.Teams[1].Players[6];
            float dir = e.Teams[0].AttackDirection;
            bool lunged = false;
            for (int i = 0; i < 180 && !lunged; i++)
            {
                Advance(e, 1f / e.Config.TickRate);
                lunged = defender.WantsTackle || defender.Action == PlayerAction.Tackle || e.Owner == null || e.Owner.Team == 1;
            }

            Assert.That(lunged, Is.True, "le sale");
            Assert.That(dir * e.Ball.Pos.X, Is.LessThan(20f), "mucho antes de llegar al área");
        }

        [Test]
        public void TheOthersCloseDown_RunningInsteadOfWatching()
        {
            MatchEngine e = Run(new Vec2(12f, 0f), new Vec2(22f, 0f), new Vec2(26f, 14f));
            MatchPlayer other = e.Teams[1].Players[7];
            float wide = MathF.Abs(other.Pos.Y);
            Advance(e, 1f);
            Assert.That(MathF.Abs(other.Pos.Y), Is.LessThan(wide - 2f), "se cierra hacia el medio");
        }

        [Test]
        public void RunningWithTheBall_IsALittleSlowerThanWithoutIt()
        {
            MatchEngine e = Run(new Vec2(-20f, 0f));
            MatchPlayer runner = e.Owner;
            Advance(e, 2f);
            Assert.That(e.Owner, Is.SameAs(runner));
            Assert.That(runner.Speed / runner.TopSpeed, Is.InRange(0.8f, 0.96f));
        }

        [Test]
        public void TheLevelChangesTheRival_NotYourTeammates()
        {
            for (int level = 0; level < Levels; level++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(3, homeDifficulty: level, awayDifficulty: level);
                e.SetHuman(0, true);
                DifficultyProfile mates = e.Teams[0].Difficulty, usual = e.Config.Difficulties[e.Config.MatesLevel], chosen = e.Config.Difficulties[level];
                Assert.That(mates.ReactionScale, Is.EqualTo(usual.ReactionScale));
                Assert.That(mates.PassErrorScale, Is.EqualTo(usual.PassErrorScale));
                Assert.That(mates.PlayerErrorScale, Is.EqualTo(chosen.PlayerErrorScale), "las ayudas a la persona sí son las del nivel");
                Assert.That(mates.PassAssist, Is.EqualTo(chosen.PassAssist));
                Assert.That(e.Teams[1].Difficulty, Is.SameAs(chosen));
            }
        }

        [Test]
        public void EveryLevelIsHarderThanTheOneBefore_InEveryWay()
        {
            DifficultyProfile[] d = new MatchConfig().Difficulties;
            for (int i = 1; i < d.Length; i++)
            {
                Assert.That(d[i].Duel, Is.GreaterThan(d[i - 1].Duel));
                Assert.That(d[i].KeeperSave, Is.GreaterThan(d[i - 1].KeeperSave));
                Assert.That(d[i].LoseBall, Is.LessThan(d[i - 1].LoseBall));
                Assert.That(d[i].ReactionScale, Is.LessThan(d[i - 1].ReactionScale));
                Assert.That(d[i].PressScale, Is.GreaterThan(d[i - 1].PressScale));
            }
        }

        /// <summary>
        /// Una persona simulada que solo gambetea: antes ganaba siempre en todos los niveles. Ahora gana en los fáciles, en
        /// Profesional le cuesta y en Leyenda pierde casi siempre.
        /// </summary>
        [Test]
        public void DribblingPastEveryone_WorksInTheEasyLevels_AndNotInTheHardOnes()
        {
            var forUs = new int[Levels];
            var against = new int[Levels];
            var runs = new int[Levels];
            var inBox = new int[Levels];
            Parallel.For(0, Levels * MatchesPerLevel, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel }, k =>
            {
                int level = k % Levels;
                MatchEngine e = MatchEngineTests.NewEngine(300 + (ulong)(k / Levels), homeDifficulty: level, awayDifficulty: level);
                e.SetHuman(0, true);
                var solo = new SoloRunner(e, 900 + (ulong)k);
                solo.Play();
                Interlocked.Add(ref forUs[level], e.Teams[0].Stats.Goals);
                Interlocked.Add(ref against[level], e.Teams[1].Stats.Goals);
                Interlocked.Add(ref runs[level], solo.Runs);
                Interlocked.Add(ref inBox[level], solo.ReachedBox);
            });

            float Diff(int level) => (forUs[level] - against[level]) / (float)MatchesPerLevel;
            TestContext.Progress.WriteLine("solo gambeteando, diferencia de gol por nivel: " + string.Join(" / ", Enumerable.Range(0, Levels).Select(l => $"{Diff(l):0.0}"))
                                           + "; llega al área: " + string.Join(" / ", Enumerable.Range(0, Levels).Select(l => $"{inBox[l] / (float)runs[l]:P0}")));
            Assert.That(Diff(0), Is.GreaterThan(3f), "en Principiante gana cómodo");
            Assert.That(Diff(1), Is.InRange(1f, Diff(0) - 1f));
            Assert.That(Diff(2), Is.InRange(-1.5f, 3.8f), "en Profesional ya cuesta (presiona todo el partido sin demora: ninguna persona lo hace)");
            Assert.That(Diff(2), Is.LessThan(Diff(1) - 1.5f));
            Assert.That(Diff(4), Is.LessThan(MathF.Min(0f, Diff(2) - 1.5f)), "en Leyenda pierde");
            Assert.That(inBox[2] / (float)runs[2], Is.LessThan(0.15f), "de lejos y solo, casi nunca llega al área (antes, más de un tercio de las veces)");
        }
    }
}
