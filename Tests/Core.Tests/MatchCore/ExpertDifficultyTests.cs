using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Los niveles altos frente a una persona con buena mano y mejor plantel, y las faltas que se cobran (D-360, D-361).</summary>
    public sealed class ExpertDifficultyTests
    {
        private const int Matches = 24, MaxParallel = 3, BetterSquad = 8;
        private static readonly string[] Slots =
        {
            "POR", "LI", "DFC", "DFC", "LD", "MC", "MC", "MCO", "EI", "ED", "DC", "POR", "DFC", "MC", "DC", "LI", "LD", "MCD"
        };

        private static MatchEngine NewMatch(int level, ulong seed, int advantage)
        {
            var config = new MatchConfig();
            TeamDefinition Team(string name, int rating) => new TeamDefinition
            {
                Name = name, Formation = "4-3-3", Style = "Balanced",
                Players = Enumerable.Range(0, 18).Select(i => new PlayerDefinition { Name = name + i, Position = Slots[i], Rating = rating + i % 5 }).ToArray()
            };

            TeamDefinition a = Team("A", 70 + advantage), b = Team("B", 70);
            MatchTeamSetup home = TeamBuilder.Build(a, config, new SeededRandom(seed), SquadSelection.Auto(a, Formations.F433));
            MatchTeamSetup away = TeamBuilder.Build(b, config, new SeededRandom(seed + 1), SquadSelection.Auto(b, Formations.F433));
            var e = new MatchEngine(config, new SeededRandom(seed + 2), home, away, 2, level);
            e.SetHuman(0, true);
            return e;
        }

        [Test]
        public void ASkilledPersonWithABetterSquad_CruisesInProfessional_AndSuffersInLegend()
        {
            int[] levels = { 0, 2, 4 };
            var goals = new int[levels.Length];
            var routs = new int[levels.Length];
            Parallel.For(0, Matches * levels.Length, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel }, k =>
            {
                int i = k % levels.Length, m = k / levels.Length;
                MatchEngine e = NewMatch(levels[i], 7000 + (ulong)(m * 7), BetterSquad);
                new ExpertHuman(e, 90 + (ulong)m).Play();
                int difference = e.Teams[0].Stats.Goals - e.Teams[1].Stats.Goals;
                Interlocked.Add(ref goals[i], difference);
                Interlocked.Add(ref routs[i], difference >= 3 ? 1 : 0);
            });

            float Diff(int i) => goals[i] / (float)Matches;
            TestContext.Out.WriteLine($"diferencia de gol en Principiante / Profesional / Leyenda: {Diff(0):0.0} / {Diff(1):0.0} / {Diff(2):0.0}; por tres o más: {routs[0]} / {routs[1]} / {routs[2]} de {Matches}");
            Assert.That(Diff(0), Is.GreaterThan(Diff(1) + 1f));
            Assert.That(Diff(1), Is.GreaterThan(Diff(2) + 1.2f), "de Profesional a Leyenda se nota");
            Assert.That(Diff(2), Is.LessThan(0.8f), "con mejor plantel y buena mano, en Leyenda no sobra nada (antes, casi un gol por partido)");
            Assert.That(routs[2], Is.LessThanOrEqualTo(Matches / 5), "las goleadas en Leyenda son la excepción");
        }

        [Test]
        public void TheHardLevels_MakeUpForAWorseSquad_WithSkill_NotWithSpeed()
        {
            MatchEngine e = NewMatch(4, 5, 16), equal = NewMatch(4, 5, 0), usual = NewMatch(2, 5, 16);
            MatchPlayer rival = e.Teams[1].Players[6], same = equal.Teams[1].Players[6], professional = usual.Teams[1].Players[6];
            Assert.That(rival.Craft, Is.GreaterThan(same.Craft + 0.05f), "contra un plantel mejor juega por encima de lo suyo, desde el saque");
            Assert.That(same.Skill(AttributeId.Tackling), Is.GreaterThan(professional.Skill(AttributeId.Tackling) + 0.05f), "y se nota en lo que sabe hacer");
            Assert.That(rival.Skill(AttributeId.Pace), Is.EqualTo(same.Skill(AttributeId.Pace)), "correr, corre lo mismo");
            Assert.That(rival.Skill(AttributeId.Strength), Is.EqualTo(professional.Skill(AttributeId.Strength)));
            Assert.That(professional.Craft, Is.EqualTo(0f), "en Profesional cada uno juega con lo que tiene");
            Assert.That(e.Teams[0].Players[6].Craft, Is.EqualTo(0f), "tu equipo tampoco cambia");
        }

        [Test]
        public void NobodyFoulsFromAfar_OrWithoutLooking_AndTheWhistleDoesNotComeLate()
        {
            int fouls = 0, blind = 0, far = 0, late = 0;
            Parallel.For(0, 16, new ParallelOptions { MaxDegreeOfParallelism = MaxParallel }, m =>
            {
                MatchEngine e = NewMatch(m % 5, 8000 + (ulong)(m * 11), 0);
                int seen = 0;
                long advantage = -1;
                MatchPhase before = e.Phase;
                var person = new ExpertHuman(e, 40 + (ulong)m);
                person.AfterTick = () =>
                {
                    for (; seen < e.Events.Count; seen++)
                    {
                        MatchEvent ev = e.Events[seen];
                        advantage = ev.Type == MatchEventType.Advantage ? e.TickCount : ev.Type == MatchEventType.Foul || ev.Type == MatchEventType.Offside ? -1 : advantage;
                        if (ev.Type != MatchEventType.Foul)
                        {
                            continue;
                        }

                        MatchPlayer p = e.Players[ev.PlayerIndex];
                        Vec2 to = new Vec2(ev.X, ev.Y) - p.Pos;
                        Interlocked.Increment(ref fouls);
                        Interlocked.Add(ref blind, p.SlideTimer <= 0f && Vec2.Dot(Vec2.FromAngle(p.Heading), to.Normalized) < 0f ? 1 : 0);
                        Interlocked.Add(ref far, p.SlideTimer <= 0f && to.Length > e.Config.Rules.FoulContact + 0.2f ? 1 : 0);
                    }

                    float age = (e.TickCount - advantage) / (float)e.Config.TickRate;
                    if (advantage >= 0 && before == MatchPhase.Playing && e.Phase == MatchPhase.SetPiece && e.CurrentRestart.Kind == RestartKind.FreeKick && age > e.Config.Moves.AdvantageSeconds + 0.1f && age < 3f)
                    {
                        Interlocked.Increment(ref late);
                    }

                    before = e.Phase;
                };
                person.Play();
            });

            TestContext.Out.WriteLine($"{fouls} faltas en 16 partidos; sin mirar {blind}, de lejos {far}, silbadas tarde {late}");
            Assert.That(fouls, Is.GreaterThan(48), "se siguen cobrando faltas");
            Assert.That(blind, Is.LessThanOrEqualTo(fouls / 50), "nadie hace falta de espaldas (antes, una de cada cinco)");
            Assert.That(far, Is.EqualTo(0));
            Assert.That(late, Is.EqualTo(0), "si la ventaja se cumplió, no se vuelve atrás (antes, dos por partido)");
        }
    }
}
