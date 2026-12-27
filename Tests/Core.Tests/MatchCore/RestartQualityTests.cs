using System.Linq;
using Football.Core.Common;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Calidad de los saques: pases de la persona seguros y tiro libre con barrera armada y sin estorbos pegados al balón.</summary>
    public class RestartQualityTests
    {
        private static int HumanPassKept(RestartKind kind, int trials)
        {
            int kept = 0;
            for (ulong seed = 1; seed <= (ulong)trials; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(1000 + seed);
                e.TestBeginOpenPlay();
                e.SetHuman(0, true);
                for (int i = 0; i < 600 + (int)(seed * 37 % 1800); i++)
                {
                    e.Tick();
                }

                float dir = e.Teams[0].AttackDirection;
                Vec2 at = kind == RestartKind.GoalKick ? new Vec2(-dir * (e.Pitch.HalfLength - 5.5f), (seed % 2 == 0 ? 1 : -1) * 4f) : Vec2.Zero;
                e.TestStartSetPiece(kind, 0, at);
                bool started = false;
                int t0 = 0;
                for (int t = 0; t < 60 * 40; t++)
                {
                    bool waiting = e.Phase == MatchPhase.SetPiece;
                    var input = new MatchInput();
                    if (waiting && e.AwaitingHumanRestart)
                    {
                        input.Pass = true;
                    }
                    else if (!waiting && e.Teams[0].Controlled != null)
                    {
                        Vec2 d = e.Ball.Pos.Horizontal - e.Teams[0].Controlled.Pos;
                        input.Move = d.Length > 0.5f ? d.Normalized : Vec2.Zero;
                        input.Sprint = true;
                    }

                    e.SetInput(0, input);
                    e.Tick();
                    if (!started && e.Phase == MatchPhase.Playing)
                    {
                        started = true;
                        t0 = t;
                    }

                    if (started && (e.Owner != null || t - t0 > 60 * 8))
                    {
                        kept += e.Owner != null && e.Owner.Team == 0 ? 1 : 0;
                        break;
                    }
                }
            }

            return kept;
        }

        [TestCase(RestartKind.GoalKick)]
        [TestCase(RestartKind.KickOff)]
        public void HumanPass_AtGoalKickAndKickOff_ReachesATeammate(RestartKind kind)
        {
            const int trials = 240; // en 480 saques: 85 % los del medio y 97 % los de arco; con 240 el error típico es 2,3 puntos
            Assert.That(HumanPassKept(kind, trials) * 100 / trials, Is.GreaterThanOrEqualTo(78), "el pase de la persona en el saque llega a un compañero casi siempre");
        }

        [Test]
        public void HumanThrowIn_NeverGoesStraightOut_AndUsuallyReachesATeammate()
        {
            // Antes, sacar cerca de la raya dejaba la pelota afuera en el acto: desaparecía y sacaba el rival (1 de cada 4 apuntando a 80°).
            int thrown = 0, kept = 0;
            foreach (float side in new[] { -1f, 1f })
            {
                foreach (float along in new[] { -80f, -45f, 0f, 45f, 80f })
                {
                    for (ulong seed = 1; seed <= 14; seed++)
                    {
                        MatchEngine e = MatchEngineTests.NewEngine(3000 + seed);
                        e.TestBeginOpenPlay();
                        foreach (MatchPlayer p in e.Players)
                        {
                            e.TestPlace(p, e.TestAnchor(p, p.Team == 0));
                        }

                        e.SetHuman(0, true);
                        var at = new Vec2(-42f + 6f * seed, side * e.Pitch.HalfWidth);
                        e.TestStartSetPiece(RestartKind.ThrowIn, 0, at);
                        MatchPlayer taker = e.Taker;
                        e.TestPlace(taker, at + new Vec2(0f, side * (seed % 2 == 0 ? 3f : -3f))); // llega de afuera o de adentro
                        bool sent = false;
                        for (int t = 0; t < 900 && !(sent && e.Phase == MatchPhase.Playing && e.Owner != null && e.Owner != taker); t++)
                        {
                            var input = new MatchInput();
                            if (!sent && e.AwaitingHumanRestart)
                            {
                                input.Move = Vec2.FromAngle(new Vec2(0f, -side).Angle + along * MathUtil.Deg2Rad);
                                input.Pass = seed % 3 != 0;
                                input.Cross = seed % 3 == 0;
                                input.PassPower = input.CrossPower = 0.4f;
                                sent = true;
                            }

                            e.SetInput(0, input);
                            e.Tick();
                            Assert.That(e.Phase == MatchPhase.SetPiece && e.CurrentRestart.Kind == RestartKind.ThrowIn && e.CurrentRestart.Team == 1, Is.False,
                                "lateral para el rival sin que nadie la tocara: lado " + side + ", " + along + "°, semilla " + seed);
                        }

                        thrown++;
                        kept += e.Owner != null && e.Owner.Team == 0 ? 1 : 0;
                    }
                }
            }

            Assert.That(kept, Is.GreaterThanOrEqualTo((int)(thrown * 0.6f)), "contra una 4-3-3, que marca adelantada (D-295), de " + thrown + " laterales");
        }

        [Test]
        public void DirectFreeKick_TheWallIsSetAndNobodyStandsOnTheBall()
        {
            int ready = 0, cluttered = 0, total = 0;
            for (ulong seed = 1; seed <= 20; seed++)
            {
                MatchEngine e = MatchEngineTests.NewEngine(2000 + seed);
                e.TestBeginOpenPlay();
                for (int i = 0; i < 600; i++)
                {
                    e.Tick();
                }

                float dir = e.Teams[0].AttackDirection;
                Vec2 at = new Vec2(dir * (e.Pitch.HalfLength - 19f), ((int)seed % 5 - 2) * 4f);
                MatchPlayer victim = e.Teams[0].Players[9];
                MatchPlayer fouler = e.Teams[1].Players[3 + (int)(seed % 4)];
                victim.Pos = at;
                fouler.Pos = at + new Vec2(dir * 0.6f, 0.3f);
                e.Ball.PlaceAt(at);
                e.TestCommitFoul(fouler, victim);
                if (e.Phase != MatchPhase.SetPiece)
                {
                    continue;
                }

                total++;
                MatchPlayer taker = e.Taker;
                for (int t = 0; t < 60 * 20; t++)
                {
                    bool was = e.Phase == MatchPhase.SetPiece;
                    MatchPlayer current = e.Taker ?? taker;
                    e.Tick();
                    if (was && e.Phase == MatchPhase.Playing)
                    {
                        var wall = e.Teams[1].Players.Where(p => !p.IsKeeper).Count(p => Vec2.Distance(p.Pos, at) > 7.5f && Vec2.Distance(p.Pos, at) < 11.5f);
                        var rivals = wall >= 3 ? 0 : 1;
                        var mates = e.Teams[0].Players.Where(p => !p.IsKeeper && p != current).Count(p => Vec2.Distance(p.Pos, at) < e.Config.Rules.SetUpClearDistance - 0.3f);
                        ready += rivals == 0 ? 1 : 0;
                        cluttered += mates > 0 ? 1 : 0;
                        break;
                    }
                }
            }

            Assert.That(total, Is.GreaterThan(15));
            Assert.That(ready, Is.GreaterThanOrEqualTo(total - 1), "al patear, la barrera (al menos tres rivales a 7,5–11,5 m) ya está armada");
            Assert.That(cluttered, Is.EqualTo(0), "ningún compañero queda pegado al balón para desviar el tiro");
        }

        [Test]
        public void KickOff_TeammatesWaitStillEachInTheirOwnSpot()
        {
            foreach (Formation formation in Formations.All)
            {
                var cfg = new MatchConfig();
                var rng = new SeededRandom(77);
                IRandom teams = rng.Fork("teams");
                var e = new MatchEngine(cfg, rng.Fork("engine"), RosterFactory.CreateTeam(teams, "H", 65f, formation, cfg.Styles[0]),
                    RosterFactory.CreateTeam(teams, "A", 65f, Formations.F442, cfg.Styles[0]));
                e.SetHuman(0, true); // saca una persona que todavía no tocó nada
                for (int i = 0; i < 60 * 8; i++)
                {
                    e.Tick();
                }

                Assert.That(e.Phase, Is.EqualTo(MatchPhase.SetPiece));
                foreach (MatchPlayer p in e.Players.Where(p => p.Team == 0 && !p.IsKeeper))
                {
                    MatchPlayer mate = e.Players.Where(q => q.Team == 0 && q != p).OrderBy(q => Vec2.Distance(q.Pos, p.Pos)).First();
                    Assert.That(p.Speed, Is.LessThan(0.05f), $"{formation.Name}: el {p.Slot} no se queda quieto; tiene al {mate.Slot} a {Vec2.Distance(p.Pos, mate.Pos):F1} m");
                }
            }
        }
    }
}
