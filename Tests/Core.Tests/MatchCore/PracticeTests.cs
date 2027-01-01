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

        private static MatchEngine Practice(PracticeDrill drill, ulong seed = 1, bool human = false, PracticeOptions options = null)
        {
            MatchConfig config = MatchConfig.CreateIndoor();
            config.ApplyPractice();
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            var e = new MatchEngine(config, rng.Fork("engine"), RosterFactory.CreateTeam(teams, "H", 70f, Formations.Indoor3, config.Styles[0]),
                RosterFactory.CreateTeam(teams, "A", 70f, Formations.IndoorKeeper, config.Styles[0]));
            e.SetHuman(0, human);
            e.BeginPractice(drill, options);
            return e;
        }

        [TestCase(PracticeDrill.WallPass)]
        [TestCase(PracticeDrill.CurveShot)]
        public void ShortDrills_ResetAndGiveFeedback(PracticeDrill drill)
        {
            MatchEngine e = Practice(drill, 3, true, new PracticeOptions { Challenge = true });
            Assert.That(e.Challenge.Attempts, Is.EqualTo(5));
            Assert.That(e.Owner, Is.Not.Null);
            if (drill == PracticeDrill.CurveShot)
                e.SetInput(0, new MatchInput { Shoot = true, ShootPower = 0.62f });

            for (int i = 0; i < 60 * 15 && e.PracticeAttempts == 0; i++) e.Tick();
            Assert.That(e.PracticeAttempts, Is.EqualTo(1));
            Assert.That(e.PracticeGoals, Is.Zero);
            Assert.That(e.LastPracticeFeedback, Is.EqualTo(drill == PracticeDrill.WallPass
                ? PracticeFeedback.WallStart : PracticeFeedback.Straight));
        }

        [Test]
        public void WallPractice_CountsTheReturnOnlyAfterTheRunnerReceivesIt()
        {
            MatchEngine e = Practice(PracticeDrill.WallPass, 11, true);
            e.Config.Player.MiscontrolChance = 0f;
            e.Teams[0].Difficulty.PlayerErrorScale = 0f;
            foreach (MatchPlayer rival in e.Teams[1].Players)
                rival.RecoverTimer = 6f;
            MatchPlayer runner = e.Owner;
            MatchPlayer partner = e.Teams[0].Players.First(p => p != runner);
            e.SetInput(0, new MatchInput { OneTwo = true, Move = (partner.Pos - runner.Pos).Normalized });
            e.Tick();

            for (int i = 0; i < 180 && !e.PracticeWallReturn; i++) e.Tick();
            Assert.That(e.PracticeWallReturn, Is.True, "llega el primer pase");
            Assert.That(e.PracticeAttempts, Is.Zero);
            for (int i = 0; i < 20 && e.Owner.ActionTimer > 0f; i++) e.Tick();
            e.SetInput(0, new MatchInput { Pass = true, Move = (runner.Pos - e.Owner.Pos).Normalized });
            for (int i = 0; i < 240 && e.PracticeAttempts == 0; i++) e.Tick();
            Assert.That(e.PracticeAttempts, Is.EqualTo(1));
            Assert.That(e.PracticeGoals, Is.EqualTo(1));
            Assert.That(e.LastPracticeFeedback, Is.EqualTo(PracticeFeedback.WallComplete));
        }

        private static MatchEngine SaveDrill(ulong seed, bool human, bool challenge = false)
        {
            MatchConfig config = MatchConfig.CreateIndoor();
            config.ApplyPractice();
            var rng = new SeededRandom(seed);
            IRandom teams = rng.Fork("teams");
            var e = new MatchEngine(config, rng.Fork("engine"), RosterFactory.CreateTeam(teams, "H", 70f, Formations.IndoorKeeper, config.Styles[0]),
                RosterFactory.CreateTeam(teams, "A", 70f, Formations.IndoorKeeper, config.Styles[0]));
            e.SetHuman(0, human);
            e.BeginPractice(PracticeDrill.SavePenalties, new PracticeOptions { Challenge = challenge });
            return e;
        }

        /// <summary>Atajar penales: patea el rival, uno atrás del otro; adivinar el palo ataja algunos y quedarse parado, casi ninguno.</summary>
        [Test]
        public void SavingPenalties_CountsWhatIsNotAGoal_AndPaysToChooseASide()
        {
            int Saves(int mode, out int attempts)
            {
                int good = 0;
                attempts = 0;
                for (ulong seed = 1; seed <= 12; seed++)
                {
                    MatchEngine e = SaveDrill(seed, true, true);
                    Assert.That(e.Challenge, Is.Not.Null);
                    var hand = new SeededRandom(seed + 50);
                    float side = 0f;
                    int shown = -1;
                    for (int i = 0; i < 60 * 120 && !e.PracticeDone; i++)
                    {
                        if (e.PracticeAttempts != shown)
                        {
                            shown = e.PracticeAttempts;
                            side = hand.NextFloat() < 0.5f ? -0.8f : 0.8f;
                        }

                        if (e.PenaltyToSave(0))
                        {
                            Vec2 look = e.Taker != null ? Vec2.FromAngle(e.Taker.Heading) : default;
                            float read = look.Y > 0.12f ? 0.8f : look.Y < -0.12f ? -0.8f : 0f;
                            e.SetInput(0, mode == 0 ? default : new MatchInput { HasAim = true, AimSide = mode == 1 || e.Taker == null ? side : read, AimHeight = 0.4f, Dive = mode == 1 || e.Taker != null });
                        }

                        e.Tick();
                    }

                    Assert.That(e.PracticeDone, Is.True, "termina el desafío");
                    Assert.That(e.PracticeAttempts, Is.EqualTo(10));
                    good += e.PracticeGoals;
                    attempts += e.PracticeAttempts;
                }

                return good;
            }

            int still = Saves(0, out int n), guessing = Saves(1, out _), reading = Saves(2, out _);
            TestContext.Out.WriteLine($"de {n}: quieto {still}, adivinando {guessing}, leyendo el cuerpo {reading}");
            Assert.That(guessing, Is.GreaterThan(still));
            Assert.That(reading, Is.GreaterThan(guessing));
            Assert.That(10f * reading / n, Is.InRange(3f, 6.5f));
        }

        [Test]
        public void SavingPenalties_NeedsYourKeeper()
        {
            Assert.That(() => Practice(PracticeDrill.SavePenalties), Throws.InvalidOperationException);
            MatchEngine e = SaveDrill(3, true);
            Assert.That(e.PenaltyScene, Is.True);
            Assert.That(e.PenaltyToSave(0), Is.True);
            Assert.That(e.Players.Count(p => !p.SentOff), Is.EqualTo(3), "tu arquero, el que patea y el arquero rival");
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
        [TestCase(PracticeDrill.OneOnOne, 0.25f, 0.75f)]
        [TestCase(PracticeDrill.Defend, 0.25f, 0.80f)]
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

        [TestCase(PracticeDrill.FreeKicks, 0.06f, 0.60f)] // con la palanca, sin mira ni barra: el bombazo ya no le pasa por encima a un arquero adelantado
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
        public void SavingPenalties_KeepsTheRhythm()
        {
            MatchEngine e = SaveDrill(3, true);
            Run(e, Minute);

            Assert.That(e.PracticeAttempts, Is.GreaterThanOrEqualTo(11), "uno cada cinco segundos y medio, como mucho");
        }

        [TestCase(PracticeDrill.Penalties)]
        [TestCase(PracticeDrill.FreeKicks)]
        public void InPractice_TheBallIsReadyAtOnce(PracticeDrill drill)
        {
            MatchEngine e = Practice(drill, 4, true);
            int waited = 0;
            while (!e.AwaitingHumanRestart && waited < Minute)
            {
                e.Tick();
                waited++;
            }

            Assert.That(waited / 60f, Is.LessThan(1f), "ya están todos en su lugar: no hay nada que esperar");
        }

        [Test]
        public void PracticeFreeKicks_WithTheSightAndTheGreen_AreWorthTrying([Values(-1, 0, 1)] int curve)
        {
            int goals = 0, attempts = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                MatchEngine e = Practice(PracticeDrill.FreeKicks, seed, true);
                Run(e, 4 * Minute, () =>
                {
                    e.TakeAim(1f, 1f, out float far, out _);
                    e.SetInput(0, !e.AwaitingHumanRestart ? PenaltyTests.StopAt(e) : new MatchInput
                    {
                        HasAim = true, AimSide = (e.PracticeAttempts % 2 == 0 ? 0.7f : -0.7f) * e.Pitch.GoalHalfWidth / far, AimHeight = 0.4f, Shoot = true, ShootPower = 0.6f, Curve = curve
                    });
                });
                goals += e.PracticeGoals;
                attempts += e.PracticeAttempts;
            }

            TestContext.Out.WriteLine("con mira, comba " + curve + ": " + goals + "/" + attempts + " = " + goals / (float)attempts);
            Assert.That(goals / (float)attempts, Is.InRange(0.2f, 0.55f));
        }

        [TestCase(PracticeDrill.Free)]
        [TestCase(PracticeDrill.OneOnOne)]
        public void TheKeeper_LetsGo_WhenTheStrikerTurnsBack(PracticeDrill drill)
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                MatchEngine e = Practice(drill, seed, true);
                MatchPlayer keeper = e.Teams[1].Players[0];
                float end = e.Teams[1].DefendedEnd, furthest = 0f;
                Vec2 goal = e.Pitch.GoalCenter(end);
                bool back = false;
                Run(e, Minute / 2, () =>
                {
                    MatchPlayer owner = e.Owner != null && e.Owner.Team == 0 ? e.Owner : null;
                    back = owner != null && (back ? Vec2.Distance(owner.Pos, goal) < 19f : Vec2.Distance(owner.Pos, keeper.Pos) < 3.5f);
                    e.SetInput(0, new MatchInput { Move = owner == null ? Vec2.Zero : back ? new Vec2(-end, 0.25f) : (goal - owner.Pos).Normalized });
                    furthest = Math.Max(furthest, Vec2.Distance(keeper.Pos, goal));
                });
                Assert.That(furthest, Is.LessThan(10f), "no persigue al delantero hacia el medio (a 20 m)");
            }
        }

        [Test]
        public void AKeeperWhoDivesAtTheFeetAndMisses_StaysWhereHeFell()
        {
            int falls = 0;
            for (ulong seed = 1; seed <= 6; seed++)
            {
                MatchEngine e = Practice(PracticeDrill.OneOnOne, seed, true);
                MatchPlayer keeper = e.Teams[1].Players[0];
                Vec2 goal = e.Pitch.GoalCenter(e.Teams[1].DefendedEnd), fell = keeper.Pos;
                bool down = false;
                Run(e, Minute, () =>
                {
                    MatchPlayer owner = e.Owner;
                    e.SetInput(0, new MatchInput { Move = owner == null || owner.Team != 0 ? Vec2.Zero : (goal - owner.Pos).Normalized });
                    bool now = keeper.Action == PlayerAction.Rush && e.Phase == MatchPhase.Playing;
                    if (now && !down)
                    {
                        falls++;
                        fell = keeper.Pos;
                    }

                    if (now)
                    {
                        Assert.That(Vec2.Distance(keeper.Pos, fell), Is.LessThan(0.8f), "tirado en el piso no se desliza detrás del delantero");
                    }

                    down = now;
                });
            }

            Assert.That(falls, Is.GreaterThan(10), "se tira a los pies cuando lo encaran");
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
            foreach (PracticeDrill drill in Enum.GetValues(typeof(PracticeDrill)).Cast<PracticeDrill>().Where(d => d != PracticeDrill.Tutorial))
            {
                MatchEngine e = drill == PracticeDrill.SavePenalties ? SaveDrill(9, true) : Practice(drill, 9, true);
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

        [TestCase(PracticeDrill.FreeKicks)]
        [TestCase(PracticeDrill.Penalties)]
        [TestCase(PracticeDrill.OneOnOne)]
        [TestCase(PracticeDrill.Defend)]
        public void AChallenge_StopsAfterItsAttempts(PracticeDrill drill)
        {
            MatchEngine e = Practice(drill, 11, false, new PracticeOptions { Challenge = true });
            Assert.That(e.Challenge, Is.Not.Null);
            Run(e, 10 * Minute);
            Assert.That(e.PracticeDone, Is.True);
            Assert.That(e.PracticeAttempts, Is.EqualTo(e.Challenge.Attempts));
            Assert.That(e.PracticeGoals, Is.InRange(0, e.Challenge.Attempts));
        }

        [Test]
        public void Medals_FollowTheTargets()
        {
            var c = new PracticeChallenge { Bronze = 3, Silver = 5, Gold = 8 };
            Assert.That(new[] { 2, 3, 5, 7, 8, 10 }.Select(c.MedalFor), Is.EqualTo(new[] { 0, 1, 2, 2, 3, 3 }));
            foreach (PracticeChallenge x in new MatchConfig().Practice.Challenges)
            {
                Assert.That(0 < x.Bronze && x.Bronze < x.Silver && x.Silver < x.Gold && x.Gold <= x.Attempts, Is.True, x.Drill.ToString());
            }
        }

        [Test]
        public void TheChosenTaker_KicksEveryTime()
        {
            MatchEngine e = Practice(PracticeDrill.Penalties, 4, false, new PracticeOptions { Taker = 1 });
            Run(e, 2 * Minute, () => Assert.That(e.Teams[0].Players.Single(p => !p.SentOff).Index, Is.EqualTo(1)));
            Assert.That(e.PracticeAttempts, Is.GreaterThan(3));
        }

        [TestCase(PracticeSide.Left, PracticeRange.Near)]
        [TestCase(PracticeSide.Center, PracticeRange.Far)]
        [TestCase(PracticeSide.Right, PracticeRange.Any)]
        public void FreeKicks_ComeFromTheChosenPlace(PracticeSide side, PracticeRange range)
        {
            MatchEngine e = Practice(PracticeDrill.FreeKicks, 6, false, new PracticeOptions { Side = side, Range = range });
            PracticeConfig c = e.Config.Practice;
            float middle = (c.FreeKickMinDistance + c.FreeKickMaxDistance) * 0.5f;
            int seen = 0;
            Run(e, 3 * Minute, () =>
            {
                if (e.Phase != MatchPhase.SetPiece)
                {
                    return;
                }

                seen++;
                float dir = e.Teams[0].AttackDirection;
                Vec2 at = e.CurrentRestart.Position, goal = e.Pitch.GoalCenter(dir);
                float right = -at.Y * dir; // la derecha de quien ataca
                float share = MathF.Atan2(right, MathF.Abs(goal.X - at.X)) * 180f / MathF.PI / c.FreeKickMaxAngleDeg;
                Assert.That(share, side == PracticeSide.Left ? Is.LessThan(-0.32f) : side == PracticeSide.Right ? Is.GreaterThan(0.32f) : Is.InRange(-0.34f, 0.34f));
                float distance = Vec2.Distance(at, goal);
                Assert.That(distance, range == PracticeRange.Near ? Is.LessThan(middle + 0.01f) : range == PracticeRange.Far ? Is.GreaterThan(middle - 0.01f) : Is.LessThan(c.FreeKickMaxDistance + 0.01f));
            });
            Assert.That(seen, Is.GreaterThan(0));
        }

        [Test]
        public void TheTutorial_TeachesEveryLesson_InOrder()
        {
            MatchEngine e = Practice(PracticeDrill.Tutorial, 12, true);
            var seen = new System.Collections.Generic.List<PracticeLesson>();
            for (int tick = 0; tick < 30 * Minute && !e.PracticeDone; tick++)
            {
                if (seen.Count == 0 || seen[seen.Count - 1] != e.Lesson)
                {
                    seen.Add(e.Lesson);
                }

                float dir = e.Teams[0].AttackDirection;
                bool tap = tick % 30 == 0, near = e.Owner != null && e.Owner.Team == 1 && Vec2.Distance(e.Owner.Pos, e.Teams[0].Controlled.Pos) < 1.5f;
                var i = new MatchInput { Move = new Vec2(0.3f * dir, 0f) };
                MatchPlayer me = e.Teams[0].Controlled, mate = e.Teams[0].Players.First(p => p != me);
                Vec2 toMate = (mate.Pos - me.Pos).Normalized; // apunta a un compañero, como haría una persona
                switch (e.Lesson)
                {
                    case PracticeLesson.Pass: i.Pass = tap; i.Move = toMate; break;
                    case PracticeLesson.Skill: i.Skill = tap; break;
                    case PracticeLesson.Shield: i.Shield = true; break;
                    case PracticeLesson.Call: i.Call = tap; i.Move = toMate; break;
                    case PracticeLesson.OneTwo:
                        bool mine = e.OneTwoPartner == me; // ya la recibió: ahora la devuelve
                        i.OneTwo = tap && !mine;
                        i.Pass = tap && mine;
                        i.Move = mine ? Vec2.Zero : toMate;
                        break;
                    case PracticeLesson.Shoot: 
                        Vec2 toGoal = e.Pitch.GoalCenter(dir) - me.Pos;
                        i.Move = toGoal.Normalized;
                        i.Shoot = tap && toGoal.Length < 11f;
                        i.ShootPower = 0.7f;
                        break;
                    case PracticeLesson.Contain: i.Contain = true; break;
                    case PracticeLesson.Charge: i.Press = true; i.Charge = near && tap; break;
                    case PracticeLesson.Slide: i.Press = true; i.Slide = near && tap; break;
                    case PracticeLesson.Recover: i.Press = true; break;
                }

                if (e.Owner == null && e.Lesson < PracticeLesson.Contain)
                {
                    i = new MatchInput { Move = (e.Ball.Pos.Horizontal - me.Pos).Normalized, Sprint = true }; // pelota suelta: a buscarla
                }

                e.SetInput(0, i);
                e.Tick();
            }

            Assert.That(e.PracticeDone, Is.True, "se quedó en " + e.Lesson);
            Assert.That(seen, Is.EqualTo(Enum.GetValues(typeof(PracticeLesson)).Cast<PracticeLesson>()));
        }
    }
}
