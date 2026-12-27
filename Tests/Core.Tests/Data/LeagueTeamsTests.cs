using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Data
{
    /// <summary>Los clubes de las cinco ligas vivas (D-314): completos, válidos, sin nombres repetidos y con camisetas que se distinguen.</summary>
    public class LeagueTeamsTests
    {
        private const int Sample = 14, MinSquad = 18, MaxSquad = 40;

        private static TeamDefinition[] Load(string file) =>
            JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", file)), new JsonSerializerOptions { IncludeFields = true }).Teams;

        private static TeamDefinition[] Foreign() => Load("continental.json").Concat(Load("leagues.json")).ToArray();

        private static TeamDefinition[] League(string country) => Foreign().Where(t => t.League == country && !t.LowerDivision).ToArray();

        private static double Strength(TeamDefinition t) => t.Players.OrderByDescending(p => p.Rating).Take(Sample).Average(p => p.Rating);

        [Test]
        public void EveryClub_IsValid_CanFormItsTeam_AndTheUnityCopyIsUpToDate()
        {
            string copy = TeamBuilderTests.RepoFile("Game", "Assets", "Football", "Resources", "leagues.json");
            Assert.That(copy, Is.Not.Null, "falta la copia para Unity: ejecutar Tools/build-core.sh");
            Assert.That(File.ReadAllText(copy), Is.EqualTo(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", "leagues.json"))), "copia desactualizada: ejecutar Tools/build-core.sh");
            foreach (TeamDefinition t in Load("leagues.json"))
            {
                Assert.That(TeamBuilder.Validate(t), Is.Null, t.Name);
                Assert.That(t.IsForeign, Is.True, t.Name);
                Assert.That(TeamBuilder.PickLineup(t, TeamBuilder.ParseFormation(t.Formation)), Has.None.EqualTo(-1), t.Name);
                Assert.That(t.Players.Length, Is.InRange(MinSquad, MaxSquad), t.Name);
                Assert.That(t.Players.Select(p => p.Name), Is.Unique, t.Name);
                Assert.That(t.Players.Where(p => p.Number > 0).Select(p => p.Number), Is.Unique, t.Name + ": dorsal repetido");
                Assert.That(t.Club, Is.Not.Null, t.Name);
                Assert.That(t.Club.Stadium, Is.Not.Empty, t.Name);
                Assert.That(t.Club.Capacity, Is.GreaterThan(1000), t.Name);
            }
        }

        [Test]
        public void TheFiveLeagues_HaveEveryClubOfTheirFirstDivision()
        {
            var clubs = new Dictionary<string, int> { ["Brasil"] = 20, ["Uruguay"] = 16, ["España"] = 20, ["Inglaterra"] = 20, ["Italia"] = 20 };
            foreach (WorldLeagueRules rules in new WorldLeaguesConfig().Leagues)
            {
                Assert.That(League(rules.Country), Has.Length.EqualTo(clubs[rules.Country]), rules.Name);
            }
        }

        [Test]
        public void NoTwoClubsShareAName_NorTwoSquadsAPlayerOfTheirLeague()
        {
            Assert.That(Load("argentina.json").Concat(Foreign()).Select(t => t.Name.ToUpperInvariant()), Is.Unique);
            foreach (string country in new[] { "España", "Inglaterra", "Italia" }) // un cedido figura solo en el club donde juega
            {
                string[] repeated = League(country).SelectMany(t => t.Players.Where(p => p.Name.Contains(' ')).Select(p => p.Name)).GroupBy(n => n).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
                Assert.That(repeated, Is.Empty, country);
            }
        }

        [Test]
        public void TheBestPlayer_OfEveryClub_StartsTheMatch()
        {
            foreach (WorldLeagueRules rules in new WorldLeaguesConfig().Leagues)
            {
                foreach (TeamDefinition t in League(rules.Country))
                {
                    int[] eleven = TeamBuilder.PickLineup(t, TeamBuilder.ParseFormation(t.Formation));
                    int best = t.Players.Max(p => p.Rating);
                    Assert.That(eleven.Any(i => t.Players[i].Rating == best), Is.True, t.Name + ": la formación deja a su figura en el banco");
                }
            }

            foreach ((string club, string star) in new[] { ("Real Madrid", "Jude Bellingham"), ("Flamengo", "Giorgian de Arrascaeta"), ("Napoli", "Kevin De Bruyne") })
            {
                TeamDefinition t = Foreign().Single(x => x.Name == club);
                Assert.That(TeamBuilder.PickLineup(t, TeamBuilder.ParseFormation(t.Formation)).Select(i => t.Players[i].Name), Has.Member(star), club);
            }
        }

        [Test]
        public void EveryPlayer_ShowsHisRating_EvenAboveTheScaleOfHisPosition()
        {
            foreach (TeamDefinition t in Foreign())
            {
                foreach (PlayerDefinition p in t.Players)
                {
                    Position role = TeamBuilder.ParsePosition(p.Position);
                    var attributes = new AttributeSet();
                    RosterFactory.FillAttributesExact(PlayerCards.RandomFor(p.Name), p.Rating, role, attributes);
                    Assert.That(RosterFactory.DisplayRating(attributes, role), Is.EqualTo(p.Rating).Within(1.01f), t.Name + ": " + p.Name);
                    Assert.That(role != Position.Goalkeeper || attributes[AttributeId.Pace] < 90, Is.True, p.Name + ": un arquero no corre como un puntero");
                }
            }

            TeamDefinition madrid = Foreign().Single(t => t.Name == "Real Madrid");
            PlayerMatchView keeper = TeamBuilder.Build(madrid, new MatchConfig(), new SeededRandom(1)).Players[0];
            Assert.That(RosterFactory.DisplayRating(keeper.Attributes, Position.Goalkeeper), Is.EqualTo(madrid.Players.Where(p => p.Position == "POR").Max(p => p.Rating)).Within(1.01f), "en el amistoso, la misma media que en el selector");
        }

        [Test]
        public void TheLevels_KeepTheirOrder()
        {
            TeamDefinition[] all = Load("argentina.json").Concat(Foreign()).ToArray();
            double Of(string name) => Strength(all.Single(t => t.Name == name));
            Assert.That(Of("Real Madrid"), Is.GreaterThan(Of("Flamengo") + 5));
            Assert.That(Of("Flamengo"), Is.GreaterThan(Of("Boca Juniors")));
            Assert.That(Of("Boca Juniors"), Is.GreaterThan(Of("Peñarol")));
            Assert.That(Of("Peñarol"), Is.GreaterThan(Of("Progreso") + 5));
            Assert.That(all.SelectMany(t => t.Players).Max(p => p.Rating), Is.LessThanOrEqualTo(93));
        }

        [Test]
        public void EveryMatchOfEveryLeague_AndEveryFriendlyWithTheArgentineFirstDivision_HasKitsThatCanBeToldApart()
        {
            TeamDefinition[] argentines = Load("argentina.json").Take(30).ToArray();
            var confusing = new List<string>();
            void Check(TeamDefinition home, TeamDefinition away)
            {
                if (!KitContrast.Choose(home, away).IsClear)
                {
                    confusing.Add(home.Name + " - " + away.Name);
                }
            }

            foreach (WorldLeagueRules rules in new WorldLeaguesConfig().Leagues)
            {
                TeamDefinition[] league = League(rules.Country);
                foreach (TeamDefinition home in league)
                {
                    foreach (TeamDefinition away in league.Where(t => t != home))
                    {
                        Check(home, away);
                    }

                    foreach (TeamDefinition visitor in argentines)
                    {
                        Check(home, visitor);
                        Check(visitor, home);
                    }
                }
            }

            Assert.That(confusing, Is.Empty, string.Join("; ", confusing.Take(40)));
        }
    }
}
