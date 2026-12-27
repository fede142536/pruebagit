using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.Tests.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests
{
    /// <summary>Apellidos que se muestran en la cancha, el once y la espalda (D-317).</summary>
    public class PersonNameTests
    {
        [TestCase("Kevin De Bruyne", "De Bruyne")]
        [TestCase("Virgil van Dijk", "van Dijk")]
        [TestCase("Hernán de la Fuente", "de la Fuente")]
        [TestCase("Alexis Mac Allister", "Mac Allister")]
        [TestCase("Vinícius Jr.", "Vinícius Jr.")]
        [TestCase("Luiz Júnior", "Luiz Júnior")]
        [TestCase("Leandro Paredes", "Paredes")]
        [TestCase("K. Giménez", "Giménez")]
        [TestCase("De Bruyne", "De Bruyne")]
        [TestCase("Pelé", "Pelé")]
        [TestCase("  ", "")]
        [TestCase(null, "")]
        public void Surname_KeepsParticlesAndSuffixes(string name, string expected) => Assert.That(PersonName.Surname(name), Is.EqualTo(expected));

        [TestCase("Çalhanoğlu", "CALHANOGLU")]
        [TestCase("Militão", "MILITAO")]
        [TestCase("Kadıoğlu", "KADIOGLU")]
        [TestCase("Højlund", "HOJLUND")]
        [TestCase("Núñez", "NUNEZ")]
        public void Plain_WritesTheShirt(string name, string expected) => Assert.That(PersonName.Plain(name), Is.EqualTo(expected));

        [Test]
        public void EveryName_OfTheTeams_CanGoOnAShirt()
        {
            foreach (string file in new[] { "argentina.json", "leagues.json", "continental.json" })
            {
                TeamDatabase db = JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(TeamBuilderTests.RepoFile("Data", "teams", file)), new JsonSerializerOptions { IncludeFields = true });
                foreach (PlayerDefinition p in db.Teams.SelectMany(t => t.Players))
                {
                    string shown = TeamBuilder.DisplayName(p);
                    Assert.That(PersonName.IsSuffix(shown), Is.False, p.Name);
                    Assert.That(PersonName.Plain(PersonName.Surname(shown)).All(c => (c >= 'A' && c <= 'Z') || c == ' ' || c == '-' || c == '.' || c == '\''), Is.True, p.Name + " → " + PersonName.Plain(shown));
                }
            }
        }
    }
}
