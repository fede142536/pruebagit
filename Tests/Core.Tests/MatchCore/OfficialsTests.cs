using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.MatchSim;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Árbitros con estilo, VAR, césped gastado y altura (D-333 a D-336).</summary>
    public class OfficialsTests
    {
        private static MatchConditions Under(MatchConfig cfg, RefereeStyle style, bool var = false)
        {
            var c = new MatchConditions { Var = var };
            cfg.Referees.Appoint(c, new RefereeProfile("Prueba", "Argentina", style));
            return c;
        }

        private static MatchEngine Play(ulong seed, MatchConfig cfg, MatchConditions conditions, float homeSupport = 0.8f, float awayDrain = 1f)
        {
            MatchEngine e = Create(seed, cfg, conditions, homeSupport, awayDrain);
            for (int i = 0; i < 60000 && !e.IsFinished; i++)
            {
                e.Tick();
            }

            Assert.That(e.IsFinished, Is.True);
            return e;
        }

        private static MatchEngine Create(ulong seed, MatchConfig cfg, MatchConditions conditions, float homeSupport = 0.8f, float awayDrain = 1f)
        {
            var rng = new SeededRandom(seed);
            MatchTeamSetup home = RosterFactory.CreateTeam(rng, "Local", 68f, Formations.F442, cfg.Styles[0]), away = RosterFactory.CreateTeam(rng, "Visita", 68f, Formations.F433, cfg.Styles[0]);
            home.HomeSupport = homeSupport;
            away.StaminaDrain = awayDrain;
            return new MatchEngine(cfg, rng.Fork("engine"), home, away) { Conditions = conditions };
        }

        [Test]
        public void TheStyleOfTheReferee_ChangesFoulsAndCards()
        {
            const int matches = 48;
            var fouls = new int[4];
            var yellows = new int[4];
            System.Threading.Tasks.Parallel.For(0, 4 * matches, i =>
            {
                var cfg = new MatchConfig();
                MatchEngine e = Play((ulong)(i / 4 + 1), cfg, Under(cfg, (RefereeStyle)(i % 4)));
                System.Threading.Interlocked.Add(ref fouls[i % 4], e.Teams.Sum(t => t.Stats.Fouls));
                System.Threading.Interlocked.Add(ref yellows[i % 4], e.Teams.Sum(t => t.Stats.Yellows));
            });
            Assert.That(fouls[(int)RefereeStyle.Lenient], Is.LessThan(fouls[0] * 0.9f), "el que deja jugar cobra menos");
            Assert.That(yellows[(int)RefereeStyle.Lenient], Is.LessThan(yellows[0] * 0.8f));
            Assert.That(yellows[(int)RefereeStyle.Strict], Is.GreaterThan(yellows[0] * 1.25f), "el tarjetero amonesta más");
        }

        [Test]
        public void AHomer_LeansTowardsTheHomeTeam_OnlyIfThereIsOne()
        {
            MatchConditions c = Under(new MatchConfig(), RefereeStyle.Homer);
            Assert.That(c.FoulsFor(true, false), Is.LessThan(c.FoulsFor(false, false)));
            Assert.That(c.CardsFor(true, false), Is.LessThan(c.CardsFor(false, false)));
            Assert.That(c.FoulsFor(true, true), Is.EqualTo(c.FoulsFor(false, true)), "en cancha neutral no hay a quién favorecer");
        }

        [Test]
        public void TheRoster_HasEveryStyle_AndANeutralRefereeForInternationalMatches()
        {
            var cfg = new RefereeConfig();
            Assert.That(cfg.Roster.Where(r => r.Country == "Argentina").Select(r => r.Style).Distinct().Count(), Is.EqualTo(4));
            Assert.That(cfg.Roster.Select(r => r.Name), Is.Unique);
            for (ulong s = 1; s < 60; s++)
            {
                Assert.That(cfg.Pick(new SeededRandom(s), "Argentina").Country, Is.EqualTo("Argentina"));
                Assert.That(cfg.Pick(new SeededRandom(s), null, "Argentina", "Ecuador").Country, Is.Not.EqualTo("Argentina").And.Not.EqualTo("Ecuador"));
                Assert.That(cfg.Pick(new SeededRandom(s), "Narnia"), Is.Not.Null);
            }
        }

        // Un VAR que revisa todo y da vuelta casi todo: si algo queda mal contado, aparece.
        private static MatchConfig Zealous()
        {
            var cfg = new MatchConfig();
            cfg.Var.FineOffside = 100f;
            cfg.Var.OffsideMargin = -100f;
            cfg.Var.OffsideMemory = 1000f;
            cfg.Var.SoftPenaltyReview = cfg.Var.SoftPenaltyOverturn = cfg.Var.EdgeError = cfg.Var.YellowReview = 1f;
            cfg.Var.EdgeMetres = 4f;
            cfg.Cards.Red = cfg.Cards.RedSlideBehind = 0.15f;
            cfg.Var.RedReview = 1f;
            return cfg;
        }

        [Test]
        public void WhateverTheVarDecides_TheNumbersAddUp()
        {
            var seen = new int[4];
            var annulled = 0;
            for (ulong seed = 1; seed <= 14; seed++)
            {
                MatchConfig cfg = Zealous();
                MatchEngine e = Create(seed, cfg, Under(cfg, RefereeStyle.Balanced, true));
                bool shown = false;
                for (int i = 0; i < 70000 && !e.IsFinished; i++)
                {
                    e.Tick();
                    if (e.VerdictShown && !shown)
                    {
                        seen[(int)e.Review.Subject]++;
                    }

                    shown = e.VerdictShown;
                }

                Assert.That(e.IsFinished, Is.True, "semilla " + seed);
                int goals = 0;
                var byTeam = new int[2];
                for (int i = 0; i < e.Events.Count; i++)
                {
                    goals += e.Events[i].Type == MatchEventType.Goal ? 1 : 0;
                    byTeam[System.Math.Max(0, e.Events[i].Team)] += e.Events[i].Type == MatchEventType.Goal ? 1 : 0;
                    annulled += e.Events[i].Type == MatchEventType.GoalAnnulled ? 1 : 0;
                }

                MatchReport report = e.BuildReport();
                Assert.That(byTeam, Is.EqualTo(new[] { report.HomeGoals, report.AwayGoals }));
                for (int t = 0; t < 2; t++)
                {
                    int own = report.Teams[t].Players.Sum(p => p.Stats.Goals) + report.Teams[1 - t].Players.Sum(p => p.Stats.OwnGoals);
                    Assert.That(own, Is.EqualTo(byTeam[t]), "los goles de los jugadores son los del marcador");
                    Assert.That(report.Teams[t].Players.Sum(p => p.Stats.Assists), Is.LessThanOrEqualTo(byTeam[t]));
                    Assert.That(report.Teams[t].Players.Sum(p => p.Stats.Yellows), Is.EqualTo(report.Teams[t].Stats.Yellows));
                    Assert.That(report.Teams[t].Players.Sum(p => p.Stats.Reds), Is.EqualTo(report.Teams[t].Stats.Reds));
                    Assert.That(report.Teams[t].Players.All(p => p.Stats.Fouls >= 0 && p.Stats.Goals >= 0 && p.Stats.Assists >= 0), Is.True);
                }

                Assert.That(report.Shots.Count(s => s.Goal), Is.LessThanOrEqualTo(goals));
            }

            Assert.That(annulled, Is.GreaterThan(5));
            Assert.That(seen[(int)VarSubject.Offside], Is.GreaterThan(0));
            Assert.That(seen[(int)VarSubject.PenaltyPlace], Is.GreaterThan(0));
            Assert.That(seen[(int)VarSubject.RedCard], Is.GreaterThan(0));
        }

        private static MatchEngine UntilReview(ulong seed, MatchConfig cfg)
        {
            MatchEngine e = Create(seed, cfg, Under(cfg, RefereeStyle.Balanced, true));
            for (int i = 0; i < 70000 && !e.IsFinished && !e.Reviewing; i++)
            {
                e.Tick();
            }

            return e;
        }

        [Test]
        public void AReview_StopsTheClock_IsShort_AndATapSkipsIt()
        {
            MatchConfig cfg = Zealous();
            MatchEngine e = UntilReview(3, cfg);
            Assert.That(e.Reviewing, Is.True);
            float minute = e.Minute;
            int waited = 0;
            while (e.Phase == MatchPhase.Review && waited < 5000)
            {
                e.Tick();
                waited++;
            }

            Assert.That(e.Minute, Is.EqualTo(minute).Within(0.05f), "el reloj no corre");
            Assert.That(waited / (float)cfg.TickRate, Is.LessThanOrEqualTo((cfg.Var.WaitSeconds + cfg.Var.VerdictSeconds + 0.2f) * System.Math.Max(1f, e.Pace)));

            MatchConfig again = Zealous();
            MatchEngine skip = UntilReview(3, again);
            waited = 0;
            while (skip.Phase == MatchPhase.Review && waited < 5000)
            {
                skip.SetInput(0, new MatchInput { SkipWait = true });
                skip.Tick();
                waited++;
            }

            Assert.That(waited, Is.LessThan(5), "tocando la pantalla sigue enseguida");
        }

        [Test]
        public void AMatchSavedDuringAReview_KeepsTheDecision()
        {
            int checkedMatches = 0;
            for (ulong seed = 1; seed < 20 && checkedMatches < 6; seed++)
            {
                MatchConfig cfg = Zealous();
                MatchEngine e = UntilReview(seed, cfg);
                if (!e.Reviewing)
                {
                    continue; // un partido sin nada para revisar
                }

                checkedMatches++;
                byte[] picture = e.TakePicture();
                MatchEngine back = Create(seed, Zealous(), e.Conditions);
                Assert.That(back.RestorePicture(picture), Is.True);
                Assert.That(back.Reviewing, Is.True);
                Assert.That(back.Review.Subject, Is.EqualTo(e.Review.Subject));
                Assert.That(back.Review.Overturned, Is.EqualTo(e.Review.Overturned));
                while (back.Phase == MatchPhase.Review)
                {
                    back.Tick();
                }

                while (e.Phase == MatchPhase.Review)
                {
                    e.Tick();
                }

                Assert.That(back.CurrentRestart.Kind, Is.EqualTo(e.CurrentRestart.Kind));
                Assert.That(back.CurrentRestart.Team, Is.EqualTo(e.CurrentRestart.Team));
                Assert.That(back.Teams.Select(t => t.Stats.Goals), Is.EqualTo(e.Teams.Select(t => t.Stats.Goals)));
            }

            Assert.That(checkedMatches, Is.EqualTo(6));
        }

        [Test]
        public void WithoutVar_NothingIsReviewed()
        {
            var cfg = Zealous();
            Assert.That(Play(3, cfg, Under(cfg, RefereeStyle.Balanced)).Reviews, Is.Zero);
        }

        [Test]
        public void AWornPitch_BrakesTheBall_AndSpoilsThePasses()
        {
            int good = 0, bad = 0;
            System.Threading.Tasks.Parallel.For(1, 13, i =>
            {
                var fine = new MatchConfig();
                var worn = new MatchConfig();
                var c = new MatchConditions { PitchWear = 1f };
                worn.ApplyConditions(c);
                Assert.That(worn.Ball.RollDeceleration, Is.GreaterThan(fine.Ball.RollDeceleration));
                System.Threading.Interlocked.Add(ref good, Accuracy(Play((ulong)i, fine, new MatchConditions())));
                System.Threading.Interlocked.Add(ref bad, Accuracy(Play((ulong)i, worn, c)));
            });
            Assert.That(bad, Is.LessThan(good));
        }

        private static int Accuracy(MatchEngine e) => 1000 * e.Teams.Sum(t => t.Stats.PassesCompleted) / e.Teams.Sum(t => t.Stats.Passes);

        [Test]
        public void Altitude_TiresTheVisitor()
        {
            var cfg = new MatchConfig();
            Assert.That(cfg.Altitude.Strain(25f), Is.Zero);
            Assert.That(cfg.Altitude.Strain(3640f), Is.GreaterThan(0.9f));
            float Left(float drain) => Enumerable.Range(1, 6).Average(s => Play((ulong)s, new MatchConfig(), new MatchConditions(), awayDrain: drain)
                .Teams[1].Players.Where(p => !p.IsKeeper && p.MinuteOn <= 0f).Average(p => p.Stamina));
            Assert.That(Left(1.4f), Is.LessThan(Left(1f)));
        }

        [Test]
        public void TheQuickSimulator_FeelsTheSameThings()
        {
            var cfg = new MatchConfig();
            var sim = new MatchSimConfig();
            float[] Sum(MatchConditions c, float drain)
            {
                var s = new float[5];
                for (ulong i = 1; i <= 500; i++)
                {
                    var rng = new SeededRandom(i);
                    MatchTeamSetup home = RosterFactory.CreateTeam(rng, "L", 68f, Formations.F442, cfg.Styles[0]), away = RosterFactory.CreateTeam(rng, "V", 68f, Formations.F442, cfg.Styles[0]);
                    home.HomeSupport = 0.8f;
                    away.StaminaDrain = drain;
                    MatchReport r = QuickMatchSimulator.Play(home, away, rng.Fork("sim"), sim, cfg.Report, MatchWeather.Sunny, c);
                    s[0] += r.Teams.Sum(t => t.Stats.Yellows);
                    s[1] += r.Teams[0].Stats.Yellows;
                    s[2] += r.Teams[1].Stats.Yellows;
                    s[3] += r.Teams.Sum(t => t.Stats.PassesCompleted) / (float)r.Teams.Sum(t => t.Stats.Passes);
                    s[4] += r.HomeGoals - r.AwayGoals;
                }

                return s;
            }

            float[] normal = Sum(null, 1f);
            Assert.That(Sum(Under(cfg, RefereeStyle.Strict), 1f)[0], Is.GreaterThan(normal[0] * 1.3f));
            Assert.That(Sum(Under(cfg, RefereeStyle.Lenient), 1f)[0], Is.LessThan(normal[0] * 0.75f));
            float[] homer = Sum(Under(cfg, RefereeStyle.Homer), 1f);
            Assert.That(homer[1], Is.LessThan(homer[2]));
            Assert.That(Sum(new MatchConditions { PitchWear = 1f }, 1f)[3], Is.LessThan(normal[3]));
            Assert.That(Sum(null, 1.4f)[4], Is.GreaterThan(normal[4]), "en la altura gana más el local");
        }
    }
}
