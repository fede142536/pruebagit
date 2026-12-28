using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Competitions
{
    /// <summary>Ligas de otros países que se juegan solas (D-314): calendario, resultados creíbles, goleadores y guardado.</summary>
    public class WorldLeagueTests
    {
        private static readonly WorldLeaguesConfig Cfg = new WorldLeaguesConfig();

        private static WorldLeagueRules Rules(string id) => Cfg.Leagues.Single(l => l.Id == id);

        private static WorldLeague New(string id, int clubs, ulong seed = 1, int season = 2026) =>
            new WorldLeague(Rules(id), season, Enumerable.Range(0, clubs).Select(i => "Club " + i), Cfg, seed);

        [Test(Description = "D-318: el sonido de la tribuna depende del continente del dueño de casa")]
        public void EachLeagueKnowsItsContinent()
        {
            string[] europe = Cfg.Leagues.Where(l => l.Continent == WorldLeaguesConfig.Europe).Select(l => l.Country).ToArray();
            Assert.That(europe, Is.EquivalentTo(new[] { "España", "Inglaterra", "Italia" }));
            Assert.That(Cfg.Leagues.All(l => l.Continent == WorldLeaguesConfig.Europe || l.Continent == WorldLeaguesConfig.SouthAmerica));
            foreach (string country in europe)
            {
                Assert.That(Cfg.IsEuropean(country) && Cfg.IsEuropean(" " + country.ToUpperInvariant() + " "), country);
            }

            foreach (string country in new[] { null, "", "Brasil", "Uruguay", "Colombia", "Paraguay" })
            {
                Assert.That(Cfg.IsEuropean(country), Is.False, "los argentinos (sin país) y los demás sudamericanos no: " + country);
            }
        }

        // El «Club 0» es el mejor y el último, el peor: repartidos parejo entre dos fuerzas, con un plantel de once.
        private static Func<string, WorldSquad> Squads(int clubs, float best, float worst)
        {
            var squads = new Dictionary<string, WorldSquad>();
            for (int i = 0; i < clubs; i++)
            {
                float strength = best + (worst - best) * i / (clubs - 1), total = 0f;
                var names = new List<string>();
                var cumulative = new List<float>();
                foreach (Position p in new[] { Position.CenterBack, Position.CenterBack, Position.LeftBack, Position.RightBack, Position.DefensiveMidfielder, Position.CentralMidfielder,
                    Position.CentralMidfielder, Position.AttackingMidfielder, Position.LeftWinger, Position.RightWinger, Position.RightWinger, Position.Striker, Position.Striker })
                {
                    float rating = strength + (names.Count % 3 - 1) * 2f;
                    total += Cfg.ScorerWeights[(int)p] * (float)Math.Exp(Cfg.ScorerRatingFactor * (rating - strength));
                    names.Add(p + " " + names.Count + " de " + i);
                    cumulative.Add(total);
                }

                squads["Club " + i] = new WorldSquad { Strength = strength, Names = names.ToArray(), Cumulative = cumulative.ToArray() };
            }

            return name => squads[name];
        }

        [TestCase("bra", 20)]
        [TestCase("uru", 16)]
        [TestCase("esp", 20)]
        [TestCase("eng", 20)]
        [TestCase("ita", 20)]
        public void TheCalendar_IsHomeAndAway_OnWeekends_AndEndsBeforeTheNextEdition(string id, int clubs)
        {
            for (int season = 2025; season < 2032; season++)
            {
                WorldLeague l = New(id, clubs, 3, season);
                Assert.That(l.Matches, Has.Count.EqualTo(clubs * (clubs - 1)));
                Assert.That(l.Matches.Select(m => (m.HomeClubId, m.AwayClubId)).Distinct().Count(), Is.EqualTo(clubs * (clubs - 1)), "cada cruce, una vez en cada cancha");
                Assert.That(l.Matches.All(m => m.Date.DayOfWeek == DayOfWeek.Saturday || m.Date.DayOfWeek == DayOfWeek.Sunday), Is.True);
                foreach (IGrouping<int, Fixture> round in l.Matches.GroupBy(m => m.Round))
                {
                    Assert.That(round.SelectMany(m => new[] { m.HomeClubId, m.AwayClubId }).Distinct().Count(), Is.EqualTo(clubs), "nadie juega dos veces en una fecha");
                    Assert.That((round.Max(m => m.Date) - round.Min(m => m.Date)).TotalDays, Is.EqualTo(1));
                }

                Assert.That(l.End, Is.EqualTo(WorldLeague.EndOf(l.Rules, season, clubs, Cfg)));
                Assert.That(l.End, Is.LessThan(WorldLeague.StartOf(l.Rules, season + 1).AddDays(-30)), "queda un mes entre una edición y la siguiente");
                if (l.Rules.LibertadoresSpots > 0)
                {
                    Assert.That(l.End, Is.LessThan(new DateTime(season, 12, 1)), "los cupos de las copas se conocen antes de fin de año");
                }
                else
                {
                    Assert.That(l.Start.Month, Is.EqualTo(8));
                    Assert.That(l.End.Month, Is.EqualTo(5), "las europeas van de agosto a mayo");
                }
            }
        }

        [Test]
        public void CatchingUp_GivesTheSameAsPlayingDayByDay()
        {
            Func<string, WorldSquad> squads = Squads(20, 84f, 74f);
            WorldLeague daily = New("eng", 20, 9), atOnce = New("eng", 20, 9);
            for (DateTime day = daily.Start; day <= daily.End; day = day.AddDays(1))
            {
                daily.PlayUntil(day, squads);
            }

            Assert.That(atOnce.PlayUntil(atOnce.End, squads), Is.EqualTo(380));
            Assert.That(daily.Finished && atOnce.Finished, Is.True);
            Assert.That(atOnce.Encode(), Is.EqualTo(daily.Encode()));
        }

        [Test]
        public void ItPlaysOnlyWhatIsDue_AndKnowsTheCurrentRound()
        {
            WorldLeague l = New("bra", 20);
            Assert.That(l.PlayUntil(l.Start.AddDays(-1), Squads(20, 78f, 66f)), Is.Zero);
            Assert.That(l.CurrentRound, Is.EqualTo(1));
            Assert.That(l.PlayUntil(l.Start.AddDays(7), Squads(20, 78f, 66f)), Is.EqualTo(15), "la primera fecha entera y el sábado de la segunda");
            Assert.That(l.CurrentRound, Is.EqualTo(2));
            Assert.That(l.MatchesOfRound(1).All(m => m.IsPlayed), Is.True);
            Assert.That(l.Table().Sum(s => s.Played), Is.EqualTo(30));
        }

        [Test]
        public void SavingAndLoading_KeepsTheTableAndTheScorers_AndGoesOnTheSame()
        {
            Func<string, WorldSquad> squads = Squads(16, 71f, 60f);
            WorldLeague l = New("uru", 16, 5);
            l.PlayUntil(l.Start.AddDays(80), squads);
            string text = l.Encode();
            WorldLeague back = WorldLeague.Decode(text.Split('|'), Cfg, 5);
            Assert.That(back.Encode(), Is.EqualTo(text));
            Assert.That(back.Played, Is.EqualTo(l.Played));
            Assert.That(back.Table().Select(s => (s.ClubId, s.Points, s.GoalDifference)), Is.EqualTo(l.Table().Select(s => (s.ClubId, s.Points, s.GoalDifference))));
            Assert.That(back.TopScorers(5).Select(s => (s.Name, s.Goals)), Is.EqualTo(l.TopScorers(5).Select(s => (s.Name, s.Goals))));
            l.PlayUntil(l.End, squads);
            back.PlayUntil(back.End, squads);
            Assert.That(back.Encode(), Is.EqualTo(l.Encode()));
            Assert.That(text.Contains(';'), Is.False, "el punto y coma separa las ligas en la partida");
        }

        [Test]
        public void ALeagueThatIsNoLongerConfigured_IsIgnored() =>
            Assert.That(WorldLeague.Decode(new[] { "xxx", "2026", "A,B", "", "" }, Cfg, 1), Is.Null);

        [Test]
        public void TheResults_LookLikeARealLeague()
        {
            const int Editions = 60;
            float goals = 0f, champion = 0f, last = 0f, topScorer = 0f, homeWins = 0f;
            int favourite = 0;
            Func<string, WorldSquad> squads = Squads(20, 85f, 73f);
            for (ulong seed = 1; seed <= Editions; seed++)
            {
                WorldLeague l = New("esp", 20, seed);
                l.PlayUntil(l.End, squads);
                goals += l.Matches.Sum(m => m.HomeGoals.Value + m.AwayGoals.Value) / 380f;
                homeWins += l.Matches.Count(m => m.HomeGoals > m.AwayGoals) / 380f;
                champion += l.Table()[0].Points;
                last += l.Table()[19].Points;
                topScorer += l.TopScorers(1)[0].Goals;
                favourite += l.Table()[0].ClubId == 0 ? 1 : 0;
            }

            TestContext.WriteLine($"goles {goals / Editions:0.00} · gana el local {homeWins / Editions:P0} · campeón {champion / Editions:0.0} · último {last / Editions:0.0} · goleador {topScorer / Editions:0.0} · favorito campeón {favourite}/{Editions}");
            Assert.That(goals / Editions, Is.InRange(2.5f, 3f));
            Assert.That(homeWins / Editions, Is.InRange(0.40f, 0.50f));
            Assert.That(champion / Editions, Is.InRange(78f, 92f));
            Assert.That(last / Editions, Is.InRange(18f, 32f));
            Assert.That(topScorer / Editions, Is.InRange(20f, 32f));
            Assert.That(favourite, Is.InRange(Editions / 5, Editions * 4 / 5), "el favorito gana más que nadie, pero no siempre");
        }
    }
}
