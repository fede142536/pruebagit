using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using Football.Core.MatchSim;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Repliegue, peso de los atributos y cansancio real (D-342 a D-344): en el partido, en el resultado rápido y entre partidos.</summary>
    public sealed class RealFatigueTests
    {
        private static MatchEngine Engine(ulong seed, MatchConfig cfg, Action<MatchTeamSetup> home = null)
        {
            var rng = new SeededRandom(seed);
            IRandom squads = rng.Fork("teams");
            MatchTeamSetup a = RosterFactory.CreateTeam(squads.Fork("a"), "A", 72f, Formations.F442, cfg.Styles[0]);
            MatchTeamSetup b = RosterFactory.CreateTeam(squads.Fork("b"), "B", 72f, Formations.F442, cfg.Styles[0]);
            foreach (PlayerMatchView v in a.Players.Concat(b.Players))
            {
                v.Attributes[AttributeId.Stamina] = 70;
            }

            home?.Invoke(a);
            return new MatchEngine(cfg, rng.Fork("engine"), a, b, 2, 2);
        }

        /// <summary>Energía media al final por puesto (central, lateral, volante central, de banda, delantero) jugando todo el partido.</summary>
        private static Dictionary<Position, float> EnergyAtTheEnd(float halfSeconds, int matches)
        {
            var sum = new Dictionary<Position, (float Total, int Count)>();
            Parallel.For(0, matches, s =>
            {
                var cfg = new MatchConfig();
                cfg.Rules.HalfDuration = halfSeconds;
                MatchEngine e = Engine((ulong)(900 + s), cfg);
                for (int guard = 0; !e.IsFinished && guard < 200000; guard++)
                {
                    e.Tick();
                }

                lock (sum)
                {
                    foreach (MatchPlayer p in e.Players.Where(p => !p.SentOff && !p.Injured))
                    {
                        sum.TryGetValue(p.Role, out (float Total, int Count) t);
                        sum[p.Role] = (t.Total + p.Stamina, t.Count + 1);
                    }
                }
            });
            return sum.ToDictionary(x => x.Key, x => x.Value.Total / x.Value.Count);
        }

        [Test]
        public void Energy_DependsOnTheRole_NotOnHowLongTheHalfIs_AndTheQuickResultAgrees()
        {
            Dictionary<Position, float> shortHalf = EnergyAtTheEnd(120f, 24), longHalf = EnergyAtTheEnd(300f, 12);
            var quick = new MatchSimConfig();
            foreach (KeyValuePair<Position, float> x in shortHalf)
            {
                TestContext.Out.WriteLine($"{x.Key}: {x.Value:P0} con tiempos de 2 min, {longHalf[x.Key]:P0} con tiempos de 5");
                Assert.That(longHalf[x.Key], Is.EqualTo(x.Value).Within(0.09f), x.Key + ": la duración elegida no cambia el cansancio");
                var view = new PlayerMatchView { Role = x.Key, Fitness = 1f };
                view.Attributes[AttributeId.Stamina] = 70;
                Assert.That(quick.StaminaAfter(view, 1f), Is.EqualTo(0.5f * (x.Value + longHalf[x.Key])).Within(0.09f), x.Key + ": el resultado rápido cansa parecido");
            }

            float outfield = shortHalf.Where(x => x.Key != Position.Goalkeeper).Average(x => x.Value);
            Assert.That(outfield, Is.InRange(0.55f, 0.75f), "nadie termina fundido ni entero");
            Assert.That(shortHalf[Position.CenterBack], Is.GreaterThan(shortHalf[Position.LeftMidfielder] + 0.1f), "los de banda corren más que los centrales");
            Assert.That(shortHalf[Position.Goalkeeper], Is.GreaterThan(0.9f));
        }

        [Test]
        public void QuickResult_ATiredTeamLosesGround()
        {
            float Difference(float fitness)
            {
                var cfg = new MatchConfig();
                float diff = 0f;
                for (int s = 0; s < 3000; s++)
                {
                    var rng = new SeededRandom((ulong)s);
                    MatchTeamSetup a = RosterFactory.CreateTeam(rng.Fork("a"), "A", 72f, Formations.F442, cfg.Styles[0]);
                    MatchTeamSetup b = RosterFactory.CreateTeam(rng.Fork("b"), "B", 72f, Formations.F442, cfg.Styles[0]);
                    foreach (PlayerMatchView v in a.Players)
                    {
                        v.Fitness = fitness;
                    }

                    MatchReport r = QuickMatchSimulator.Play(a, b, rng, new MatchSimConfig(), new ReportConfig());
                    diff += r.Teams[0].Goals - r.Teams[1].Goals;
                }

                return diff / 3000f;
            }

            Assert.That(Difference(0.6f), Is.LessThan(Difference(1f) - 0.15f));
        }

        [Test]
        public void ThreeASide_KeepsItsOwnFatigue()
        {
            MatchConfig full = new MatchConfig(), indoor = MatchConfig.CreateIndoor();
            Assert.That(indoor.Player.StaminaDrainSprint, Is.GreaterThan(full.Player.StaminaDrainSprint));
            Assert.That(indoor.Player.TiredPace, Is.EqualTo(0f));
        }

        [Test]
        public void Recovery_IsFastAtFirst_AndSlowerForVeterans()
        {
            var applier = new ReportApplier(new ManagementConfig(), new EventBus());
            float After(int days, int age)
            {
                var c = new PlayerCondition { PlayerId = 1, Fitness = 0.45f };
                for (int d = 0; d < days; d++)
                {
                    applier.RestDay(new[] { c }, 1f, _ => age);
                }

                return c.Fitness;
            }

            Assert.That(After(3, 26), Is.InRange(0.75f, 0.9f), "a los tres días todavía se nota");
            Assert.That(After(5, 26), Is.GreaterThan(0.9f));
            Assert.That(After(7, 26), Is.GreaterThanOrEqualTo(0.99f), "en una semana está entero");
            Assert.That(After(1, 26) - 0.45f, Is.GreaterThan(After(4, 26) - After(3, 26)), "lo último es lo que más cuesta");
            Assert.That(After(3, 35), Is.LessThan(After(3, 26) - 0.03f), "un veterano tarda más");
            Assert.That(After(3, 19), Is.GreaterThan(After(3, 26)));
        }

        [Test]
        public void AutomaticLineup_RestsTheTired_ButTheElevenChosenByTheCoachStays()
        {
            var squad = new List<Player>();
            var conditions = new Dictionary<int, PlayerCondition>();
            foreach (var slot in Formations.F442.Slots)
            {
                for (int k = 0; k < 2; k++)
                {
                    var p = new Player { Id = squad.Count + 1, FirstName = "J", LastName = "J" + squad.Count, Position = slot.Role };
                    foreach (AttributeId id in AttributeSet.All)
                    {
                        p.Attributes[id] = k == 0 ? 74 : 71;
                    }

                    squad.Add(p);
                    conditions[p.Id] = new PlayerCondition { PlayerId = p.Id };
                }
            }

            Player star = squad[18], mate = squad[19];
            float weight = new ManagementConfig().TiredPoints;
            MatchPreparation.Lineup Pick(string chosen) => MatchPreparation.Resolve("X", squad, conditions, Formations.F442, chosen, tiredPoints: weight);
            MatchPreparation.Lineup rested = Pick(null);
            Assert.That(rested.Starters, Does.Contain(star));
            conditions[star.Id].Fitness = 0.6f;
            Assert.That(Pick(null).Starters, Does.Not.Contain(star).And.Contain(mate), "descansa el cansado si hay otro parecido");
            conditions[star.Id].Fitness = 0.95f;
            Assert.That(Pick(null).Starters, Does.Contain(star), "por poco cansancio no se cambia");
            conditions[star.Id].Fitness = 0.6f;
            string mine = MatchPreparation.FormatLineup(rested.Starters.Select(p => p.Id).ToList(), rested.Bench.Select(p => p.Id).ToList());
            Assert.That(Pick(mine).Starters.Select(p => p.Id), Is.EqualTo(rested.Starters.Select(p => p.Id)), "el once que eligió el DT no se toca");
        }

        [Test]
        public void Midfielders_GetBehindTheBall_WhenTheRivalAttacks()
        {
            int behind = 0, all = 0;
            Parallel.For(0, 60, s =>
            {
                MatchEngine e = Engine((ulong)(300 + s), new MatchConfig());
                int b = 0, n = 0, settled = 0;
                for (int tick = 0; !e.IsFinished && tick < 200000; tick++)
                {
                    e.Tick();
                    MatchPlayer o = e.Owner;
                    float x = o == null ? 0f : e.Teams[o.Team].AttackDirection * o.Pos.X;
                    settled = e.Phase == MatchPhase.Playing && o != null && x > e.Pitch.HalfLength - 32f ? settled + 1 : 0;
                    if (settled < 90 || tick % 15 != 0)
                    {
                        continue;
                    }

                    foreach (MatchPlayer p in e.Teams[1 - o.Team].Players.Where(p => !p.SentOff && p.Role >= Position.DefensiveMidfielder && p.Role <= Position.RightMidfielder))
                    {
                        n++;
                        b += e.Teams[o.Team].AttackDirection * p.Pos.X > x - 3f ? 1 : 0;
                    }
                }

                lock (typeof(RealFatigueTests))
                {
                    behind += b;
                    all += n;
                }
            });
            TestContext.Out.WriteLine($"volantes entre la pelota y su arco: {100f * behind / all:0} % de {all}");
            Assert.That(all, Is.GreaterThan(100));
            Assert.That((float)behind / all, Is.GreaterThan(0.41f), "con 400 partidos da 45 %; con pocos varía unos puntos");
        }

        [Test]
        public void GoodFinishers_ScoreMore()
        {
            int Goals(int skill)
            {
                int goals = 0;
                Parallel.For(0, 120, s =>
                {
                    MatchEngine e = Engine((ulong)(5000 + s), new MatchConfig(), team =>
                    {
                        foreach (PlayerMatchView v in team.Players.Where(v => v.Role != Position.Goalkeeper))
                        {
                            v.Attributes[AttributeId.Finishing] = v.Attributes[AttributeId.Shooting] = v.Attributes[AttributeId.Composure] = skill;
                        }
                    });
                    for (int guard = 0; !e.IsFinished && guard < 200000; guard++)
                    {
                        e.Tick();
                    }

                    System.Threading.Interlocked.Add(ref goals, e.Teams[0].Stats.Goals);
                });
                return goals;
            }

            int poor = Goals(40), good = Goals(90);
            TestContext.Out.WriteLine($"goles en 120 partidos: definición 40 = {poor}, definición 90 = {good}");
            Assert.That(good, Is.GreaterThan(poor * 1.25f));
        }
    }
}
