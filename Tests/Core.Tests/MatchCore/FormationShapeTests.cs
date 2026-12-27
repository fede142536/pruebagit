using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Cada formación se siente distinta y ninguna gana sola (D-295): todas contra todas, con planteles iguales.</summary>
    public class FormationShapeTests
    {
        private const int Pairs = 12; // de ida y de vuelta, por cruce

        /// <summary>Lo que hizo una formación en el torneo.</summary>
        private sealed class Row
        {
            public double Points, Matches, OneTwos, Passes, Wide, InBox, Attacks;
        }

        private static readonly Lazy<Dictionary<string, Row>> League = new Lazy<Dictionary<string, Row>>(Play);

        private static Dictionary<string, Row> Play()
        {
            Formation[] all = Formations.All;
            Dictionary<string, Row> table = all.ToDictionary(f => f.Name, f => new Row());
            var jobs = new List<(int Home, int Away, int Seed)>();
            for (int i = 0; i < all.Length; i++)
            {
                for (int j = 0; j < all.Length; j++)
                {
                    for (int s = 0; i != j && s < Pairs; s++)
                    {
                        jobs.Add((i, j, s));
                    }
                }
            }

            Parallel.ForEach(jobs, job =>
            {
                var cfg = new MatchConfig();
                var rng = new SeededRandom((ulong)(job.Seed * 1000 + 17 + Math.Min(job.Home, job.Away) * 10 + Math.Max(job.Home, job.Away)));
                IRandom squads = rng.Fork("teams");
                var e = new MatchEngine(cfg, rng.Fork("engine"), RosterFactory.CreateTeam(squads.Fork("a"), "A", 74f, all[job.Home], cfg.Styles[0]),
                    RosterFactory.CreateTeam(squads.Fork("b"), "B", 74f, all[job.Away], cfg.Styles[0]), 2, 2);
                var rows = new[] { new Row(), new Row() };
                Watch(e, rows);
                lock (table)
                {
                    for (int t = 0; t < 2; t++)
                    {
                        Row to = table[all[t == 0 ? job.Home : job.Away].Name];
                        int own = e.Teams[t].Stats.Goals, rival = e.Teams[1 - t].Stats.Goals;
                        to.Points += own > rival ? 3 : own == rival ? 1 : 0;
                        to.Matches++;
                        to.Passes += e.Teams[t].Stats.Passes;
                        to.OneTwos += rows[t].OneTwos;
                        to.Wide += rows[t].Wide;
                        to.InBox += rows[t].InBox;
                        to.Attacks += rows[t].Attacks;
                    }
                }
            });
            return table;
        }

        private static void Watch(MatchEngine e, Row[] rows)
        {
            MatchPlayer runner = null;
            for (int guard = 0; e.Phase != MatchPhase.Finished && guard < 60 * 60 * 20; guard++)
            {
                e.Tick();
                if (e.OneTwoRunner != null && e.OneTwoRunner != runner)
                {
                    rows[e.OneTwoRunner.Team].OneTwos++;
                }

                runner = e.OneTwoRunner;
                if (e.Phase != MatchPhase.Playing || e.Owner == null)
                {
                    continue;
                }

                MatchPlayer owner = e.Owner;
                float progress = (e.Teams[owner.Team].AttackDirection * owner.Pos.X / e.Pitch.HalfLength + 1f) * 0.5f;
                if (progress > 0.66f && guard % 30 == 0)
                {
                    rows[owner.Team].Attacks++;
                    rows[owner.Team].Wide += Math.Abs(owner.Pos.Y) > e.Pitch.HalfWidth * 0.5f ? 1 : 0;
                    rows[owner.Team].InBox += e.Teams[owner.Team].Players.Count(p => !p.SentOff && e.Pitch.InPenaltyArea(e.Teams[owner.Team].AttackDirection, p.Pos));
                }
            }
        }

        [Test]
        public void EveryFormation_HasItsOwnProfile()
        {
            var cfg = new MatchConfig();
            Assert.That(cfg.Shapes.Select(s => s.Name), Is.EquivalentTo(Formations.All.Select(f => f.Name)));
        }

        [Test]
        public void NoFormation_WinsByItself_AndNoneIsUseless()
        {
            foreach (KeyValuePair<string, Row> f in League.Value)
            {
                double points = f.Value.Points / f.Value.Matches;
                TestContext.WriteLine($"{f.Key}: {points:0.00} puntos, {f.Value.OneTwos / f.Value.Matches:0.0} paredes, {f.Value.Passes / f.Value.Matches:0} pases, {f.Value.InBox / f.Value.Attacks:0.00} en el área, por afuera {100 * f.Value.Wide / f.Value.Attacks:0} %");
                Assert.That(points, Is.InRange(1.05, 1.7), f.Key); // con planteles iguales el promedio es 1,35; con 96 partidos el azar mueve ±0,25
            }
        }

        [Test]
        public void TheDiamond_PassesMore_AndPlaysMoreOneTwos_ThroughTheMiddle()
        {
            Row diamond = League.Value["4-3-1-2"];
            foreach (KeyValuePair<string, Row> other in League.Value.Where(k => k.Key != "4-3-1-2"))
            {
                Assert.That(diamond.OneTwos / diamond.Matches, Is.GreaterThan(1.5 * other.Value.OneTwos / other.Value.Matches), other.Key);
                Assert.That(diamond.Passes / diamond.Matches, Is.GreaterThan(1.1 * other.Value.Passes / other.Value.Matches), other.Key);
                Assert.That(diamond.Wide / diamond.Attacks, Is.LessThan(other.Value.Wide / other.Value.Attacks), other.Key);
            }
        }

        [Test]
        public void TheWingers_AttackDownTheFlanks_AndFillTheBox()
        {
            Row wingers = League.Value["4-3-3"];
            foreach (KeyValuePair<string, Row> other in League.Value.Where(k => k.Key != "4-3-3"))
            {
                Assert.That(wingers.InBox / wingers.Attacks, Is.GreaterThan(other.Value.InBox / other.Value.Attacks), other.Key);
                Assert.That(wingers.Wide / wingers.Attacks, Is.GreaterThan(other.Value.Wide / other.Value.Attacks), other.Key);
            }
        }

        [Test]
        public void ChangingTheFormation_DuringTheMatch_ChangesHowTheTeamPlays()
        {
            var cfg = new MatchConfig();
            var rng = new SeededRandom(5);
            var e = new MatchEngine(cfg, rng.Fork("engine"), RosterFactory.CreateTeam(rng.Fork("a"), "A", 74f, Formations.F442, cfg.Styles[0]),
                RosterFactory.CreateTeam(rng.Fork("b"), "B", 74f, Formations.F442, cfg.Styles[0]), 2, 2);
            MatchPlayer fullback = e.Teams[0].Players[1];
            float press = e.Teams[0].Style.PressIntensity, width = Math.Abs(e.TestAnchor(fullback, true).Y);
            Assert.That(e.SetFormation(0, Formations.F433), Is.True);
            Assert.That(e.Teams[0].Style.PressIntensity, Is.GreaterThan(press));
            Assert.That(Math.Abs(e.TestAnchor(fullback, true).Y), Is.GreaterThan(width));
            Assert.That(e.SetFormation(0, Formations.F442), Is.True);
            Assert.That(e.Teams[0].Style.PressIntensity, Is.EqualTo(press).Within(1e-4f), "volver al dibujo anterior deja todo como estaba");
            Assert.That(e.SetDefensiveFormation(0, Formations.F433), Is.True);
            Assert.That(e.Teams[0].Style.PressIntensity, Is.GreaterThan(press), "sin la pelota manda el dibujo defensivo");
            Assert.That(Math.Abs(e.TestAnchor(fullback, true).Y), Is.EqualTo(width).Within(1e-3f), "y con la pelota, el otro");
        }
    }
}
