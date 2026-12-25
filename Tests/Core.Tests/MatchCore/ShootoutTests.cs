using System.Linq;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Tanda de penales jugada en el motor: reglas, estadísticas del partido intactas y control de la persona.</summary>
    public class ShootoutTests
    {
        private static MatchEngine TiedMatch(ulong seed)
        {
            var cfg = new MatchConfig();
            var rng = new Football.Core.Common.SeededRandom(seed);
            Football.Core.Common.IRandom teams = rng.Fork("teams");
            MatchTeamSetup home = RosterFactory.CreateTeam(teams, "H", 65f, Formations.F442, cfg.Styles[0]);
            MatchTeamSetup away = RosterFactory.CreateTeam(teams, "A", 65f, Formations.F433, cfg.Styles[0]);
            int id = 1000; // identificadores distintos (los de prueba vienen en cero)
            foreach (PlayerMatchView v in home.Players.Concat(away.Players))
            {
                v.Id = id++;
            }

            var e = new MatchEngine(cfg, rng.Fork("engine"), home, away);
            e.TestBeginOpenPlay();
            e.TestForceFinished(); // 0 a 0
            return e;
        }

        private static void PlayOut(MatchEngine e)
        {
            int guard = 0;
            while (!e.IsFinished && guard++ < 60 * 60 * 10)
            {
                e.Tick();
            }

            Assert.That(e.IsFinished, Is.True, "la tanda termina");
        }

        [Test]
        public void AiShootout_FollowsTheRules_AndLeavesTheMatchScoreUntouched()
        {
            for (ulong seed = 1; seed <= 25; seed++)
            {
                MatchEngine e = TiedMatch(seed);
                Assert.That(e.BeginShootout(null, null), Is.True);
                PlayOut(e);

                ShootoutResult r = e.ShootoutResult;
                Assert.That(e.ShootoutDecided, Is.True);
                Assert.That(r.HomeGoals, Is.Not.EqualTo(r.AwayGoals), "hay ganador");
                Assert.That(r.Kicks.Count(k => k.Team == 0 && k.Scored), Is.EqualTo(r.HomeGoals));
                Assert.That(r.Kicks.Count(k => k.Team == 1 && k.Scored), Is.EqualTo(r.AwayGoals));
                Assert.That(e.Teams[0].Stats.Goals + e.Teams[1].Stats.Goals, Is.EqualTo(0), "la tanda no cambia el marcador del partido");
                Assert.That(e.Events.CountOf(MatchEventType.Goal), Is.EqualTo(0));
                Assert.That(e.Events.CountOf(MatchEventType.ShootoutGoal), Is.EqualTo(r.HomeGoals + r.AwayGoals));
                Assert.That(e.Events.CountOf(MatchEventType.ShootoutMiss), Is.EqualTo(r.Kicks.Count - r.HomeGoals - r.AwayGoals));
                Assert.That(r.Kicks[0].Team, Is.EqualTo(0));
                for (int i = 1; i < r.Kicks.Count; i++)
                {
                    Assert.That(r.Kicks[i].Team, Is.EqualTo(1 - r.Kicks[i - 1].Team), "los equipos patean alternados");
                }

                int takenHome = r.Kicks.Count(k => k.Team == 0), takenAway = r.Kicks.Count(k => k.Team == 1);
                Assert.That(takenHome - takenAway, Is.InRange(0, 1));
                if (takenHome >= 5 && takenAway >= 5 && r.Kicks.Count > 10)
                {
                    Assert.That(takenHome, Is.EqualTo(takenAway), "en la muerte súbita se termina por parejas de disparos");
                }

                MatchReport report = e.BuildReport();
                Assert.That(report.Shootout, Is.SameAs(r), "el informe lleva la tanda");
                Assert.That(report.Shots.Count, Is.EqualTo(0), "los penales de la tanda no son remates del partido");
            }
        }

        [Test]
        public void WhoeverDecidesTheShootout_IsHuggedByTheTeam()
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                MatchEngine e = TiedMatch(seed);
                e.BeginShootout(null, null);
                bool hugged = false;
                int winner = -1, guard = 0;
                while (!e.IsFinished && guard++ < 200000)
                {
                    e.Tick();
                    if (e.ShootoutDecided && e.Celebrator != null)
                    {
                        winner = e.Celebrator.Team;
                        hugged |= e.Celebrator.Action == PlayerAction.Hug;
                    }
                }

                Assert.That(winner, Is.EqualTo(e.ShootoutResult.HomeGoals > e.ShootoutResult.AwayGoals ? 0 : 1));
                Assert.That(hugged, Is.True, "el que definió la tanda se abraza con los suyos (semilla " + seed + ")");
            }
        }

        [Test]
        public void TheDesignatedTakers_KickInTheChosenOrder_AndOthersFollowByQuality()
        {
            MatchEngine e = TiedMatch(3);
            int[] chosen = { e.Teams[0].Players[9].PlayerId, e.Teams[0].Players[5].PlayerId, e.Teams[0].Players[7].PlayerId };
            e.BeginShootout(chosen, null);
            PlayOut(e);
            var homeKicks = e.ShootoutResult.Kicks.Where(k => k.Team == 0).Select(k => k.PlayerId).ToList();
            for (int i = 0; i < chosen.Length && i < homeKicks.Count; i++)
            {
                Assert.That(homeKicks[i], Is.EqualTo(chosen[i]), "el pateador número " + (i + 1) + " es el designado");
            }

            Assert.That(homeKicks.Distinct().Count(), Is.EqualTo(homeKicks.Count), "nadie patea dos veces antes de que todos hayan pateado");
        }

        [Test]
        public void ASentOffPlayer_NeverTakesAPenalty()
        {
            MatchEngine e = TiedMatch(4);
            MatchPlayer red = e.Teams[0].Players[10];
            red.SentOff = true;
            e.BeginShootout(new[] { red.PlayerId }, null);
            PlayOut(e);
            Assert.That(e.ShootoutResult.Kicks.Any(k => k.PlayerId == red.PlayerId), Is.False);
        }

        [Test]
        public void ThePersonAims_AndTheKickGoesWhereAimed()
        {
            int scored = 0, kicks = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = TiedMatch(seed);
                e.SetHuman(0, true);
                e.BeginShootout(null, null);
                int guard = 0;
                while (!e.IsFinished && guard++ < 60 * 60 * 10)
                {
                    if (e.AwaitingHumanRestart && e.ShootoutKickingTeam == 0)
                    {
                        // Apunta a un palo (alterna) con fuerza media y patea.
                        float y = kicks % 2 == 0 ? 0.35f : -0.35f;
                        var input = new MatchInput { Move = new Football.Core.Common.Vec2(1f, y), ShootPower = 0.7f, Shoot = true };
                        e.SetInput(0, input);
                    }

                    e.Tick();
                    if (e.ShootoutResult != null)
                    {
                        kicks = e.ShootoutResult.Kicks.Count;
                    }
                }

                Assert.That(e.IsFinished, Is.True);
                scored += e.ShootoutResult.Kicks.Count(k => k.Team == 0 && k.Scored);
            }

            Assert.That(scored, Is.GreaterThan(0), "la persona convierte penales apuntando");
        }

        [Test]
        public void TheStateMachine_MatchesTheRulesOfASuddenDeath()
        {
            var takers = Enumerable.Range(0, 11).Select(i => new ShootoutTaker(i, 0.5f)).ToList();
            var s = new ShootoutState(takers, takers, 5);
            for (int i = 0; i < 5; i++)
            {
                s.Record(true);
                s.Record(true);
            }

            Assert.That(s.Decided, Is.False, "5 a 5: sigue");
            Assert.That(s.InSuddenDeath, Is.True);
            s.Record(true);
            Assert.That(s.Decided, Is.False, "el segundo todavía patea");
            s.Record(false);
            Assert.That(s.Decided, Is.True);
            Assert.That(s.Result.Winner, Is.EqualTo(0));
        }

        [Test, Explicit("sondeo")]
        public void ConversionRate()
        {
            int kicks = 0, goals = 0, matches = 150, long_ = 0;
            for (ulong seed = 1; seed <= (ulong)matches; seed++)
            {
                MatchEngine e = TiedMatch(seed);
                e.BeginShootout(null, null);
                PlayOut(e);
                kicks += e.ShootoutResult.Kicks.Count;
                goals += e.ShootoutResult.Kicks.Count(k => k.Scored);
                long_ += e.ShootoutResult.Kicks.Count > 10 ? 1 : 0;
            }

            TestContext.Out.WriteLine($"CONVERSIÓN {100.0 * goals / kicks:F1}% ; disparos por tanda {kicks / (double)matches:F1}; tandas con muerte súbita {long_} de {matches}");
        }
    }
}
