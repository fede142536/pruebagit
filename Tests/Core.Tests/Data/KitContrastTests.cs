using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Data;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Data
{
    /// <summary>Camisetas que no se confunden y nombres que se entienden en las tarjetas (D-237).</summary>
    public class KitContrastTests
    {
        private const int FirstDivision = 30;
        private const float Tolerance = 0.001f;

        private static KitDefinition Kit(string shirt, string second, string pattern) => new KitDefinition { Shirt = shirt, Secondary = second, Pattern = pattern };

        private static TeamDefinition[] Load(string file)
        {
            string path = TeamBuilderTests.RepoFile("Data", "teams", file);
            return JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(path), new JsonSerializerOptions { IncludeFields = true }).Teams;
        }

        private static TeamDefinition Team(IEnumerable<TeamDefinition> teams, string name) => teams.Single(t => t.Name == name);

        [Test]
        public void SameStripesInTheOppositeOrder_AreTheSameShirt()
        {
            Assert.That(KitContrast.Difference(Kit("#E30613", "#FFFFFF", "Stripes"), Kit("#FFFFFF", "#E30613", "Stripes")), Is.EqualTo(0f).Within(Tolerance));
        }

        [Test]
        public void Difference_IsSymmetric_AndCountsHowMuchClothEachColourCovers()
        {
            KitDefinition black = Kit("#000000", "#FFFFFF", "Solid"), white = Kit("#FFFFFF", "#000000", "Solid"), halves = Kit("#000000", "#FFFFFF", "Halves");
            float full = KitContrast.Difference(black, white);
            Assert.That(full, Is.EqualTo(1.732f).Within(Tolerance));
            Assert.That(KitContrast.Difference(black, halves), Is.EqualTo(full / 2f).Within(Tolerance));
            KitDefinition band = Kit("#0A2A6B", "#FFC20E", "Band"), sash = Kit("#FFFFFF", "#D7001E", "Sash");
            Assert.That(KitContrast.Difference(band, sash), Is.EqualTo(KitContrast.Difference(sash, band)).Within(Tolerance));
        }

        [Test]
        public void EveryMatchOfTheFirstDivision_HasTwoTeamsThatCanBeToldApart()
        {
            TeamDefinition[] teams = Load("argentina.json").Take(FirstDivision).ToArray();
            foreach (TeamDefinition home in teams)
            {
                foreach (TeamDefinition away in teams.Where(t => t != home))
                {
                    KitPairing kits = KitContrast.Choose(home, away);
                    Assert.That(kits.IsClear, Is.True, $"{home.Name} - {away.Name}: {kits.Difference:0.00}");
                    KitPairing friendly = KitContrast.Choose(home, away, 0, 1);
                    Assert.That(friendly.IsClear, Is.True, $"amistoso {home.Name} - {away.Name}: {friendly.Difference:0.00}");
                }
            }
        }

        [Test]
        public void TheHomeTeamKeepsItsShirt_UnlessNothingElseWorks()
        {
            TeamDefinition[] teams = Load("argentina.json");
            TeamDefinition boca = Team(teams, "Boca Juniors"), river = Team(teams, "River Plate"), rosario = Team(teams, "Rosario Central");
            KitPairing classic = KitContrast.Choose(boca, river);
            Assert.That((classic.First, classic.Second), Is.EqualTo((0, 0)), "Boca y River se distinguen con las titulares");
            KitPairing alike = KitContrast.Choose(boca, rosario);
            Assert.That((alike.First, alike.Second), Is.EqualTo((0, 1)), "contra otro azul y amarillo cambia el visitante");

            var navy = new TeamDefinition { Name = "A", Home = Kit("#0A2A6B", "#FFFFFF", "Solid"), Away = Kit("#FFFFFF", "#0A2A6B", "Solid") };
            var alwaysNavy = new TeamDefinition { Name = "B", Home = Kit("#0B2A6F", "#FFFFFF", "Solid"), Away = Kit("#0A2A60", "#FFFFFF", "Solid") };
            KitPairing forced = KitContrast.Choose(navy, alwaysNavy);
            Assert.That((forced.First, forced.Second), Is.EqualTo((1, 0)), "si al visitante no le sirve ninguna, cambia el local");
        }

        [Test]
        public void ThePreferredShirts_AreRespectedWhenTheyWork()
        {
            TeamDefinition[] teams = Load("argentina.json");
            KitPairing chosen = KitContrast.Choose(Team(teams, "Boca Juniors"), Team(teams, "Independiente"), 0, 1);
            Assert.That((chosen.First, chosen.Second), Is.EqualTo((0, 1)));
        }

        [Test]
        public void CardNames_FitAndAreNotAnAcronym_AndNoTwoClubsShareOne()
        {
            var seen = new HashSet<string>();
            foreach (TeamDefinition t in Load("argentina.json").Concat(Load("continental.json")).Concat(Load("leagues.json")))
            {
                Assert.That(t.CardName.Length, Is.LessThanOrEqualTo(TeamDefinition.CardLength), t.Name + ": no entra en la tarjeta");
                Assert.That(t.CardName, Is.Not.EqualTo(t.ShortName), t.Name + ": repite la sigla");
                Assert.That(seen.Add(t.CardName.ToUpperInvariant()), Is.True, t.Name + ": otro club ya se llama " + t.CardName);
            }
        }
    }
}
