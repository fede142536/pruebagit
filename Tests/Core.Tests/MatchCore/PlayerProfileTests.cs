using System.Linq;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.MatchCore
{
    /// <summary>Perfiles fijos de jugador (D-180): atributos y potencial escritos en <c>argentina.json</c>.</summary>
    public class PlayerProfileTests
    {
        private static PlayerDefinition[] AllPlayers()
        {
            TeamDatabase db = FirstDivisionFileTests.Load();
            return db.Teams.SelectMany(t => t.Players).Concat(db.FreeAgents).ToArray();
        }

        [Test]
        public void EveryPlayerInTheFile_HasAFixedProfile()
        {
            PlayerDefinition[] players = AllPlayers();
            Assert.That(players, Is.Not.Empty);
            foreach (PlayerDefinition p in players)
            {
                Assert.That(PlayerProfile.TryRead(p, new AttributeSet()), Is.True, p.Name + " sin 24 atributos");
                Assert.That(p.Potential, Is.GreaterThanOrEqualTo(p.Rating), p.Name + ": potencial menor que la media");
            }
        }

        [Test]
        public void TheFixedAttributes_AverageToTheFileRating()
        {
            foreach (PlayerDefinition p in AllPlayers())
            {
                var attrs = new AttributeSet();
                PlayerProfile.TryRead(p, attrs);
                float shown = RosterFactory.DisplayRating(attrs, TeamBuilder.ParsePosition(p.Position));
                Assert.That(shown, Is.EqualTo(p.Rating).Within(1.0f), p.Name + " (" + p.Position + ")");
            }
        }

        [Test]
        public void FormatThenRead_RoundTrips()
        {
            var a = new AttributeSet();
            int v = 20;
            foreach (AttributeId id in AttributeSet.All)
            {
                a[id] = v++;
            }

            var def = new PlayerDefinition { Attrs = PlayerProfile.Format(a) };
            var b = new AttributeSet();
            Assert.That(PlayerProfile.TryRead(def, b), Is.True);
            foreach (AttributeId id in AttributeSet.All)
            {
                Assert.That(b[id], Is.EqualTo(a[id]));
            }
        }

        [Test]
        public void MalformedProfile_IsIgnored()
        {
            Assert.That(PlayerProfile.TryRead(new PlayerDefinition { Attrs = "1 2 3" }, new AttributeSet()), Is.False);
            Assert.That(PlayerProfile.TryRead(new PlayerDefinition { Attrs = string.Empty }, new AttributeSet()), Is.False);
        }

        [Test]
        public void OutOfPosition_ShiftsTheWholeProfileDown()
        {
            PlayerDefinition p = AllPlayers().First(x => x.Position == "DC" && x.Rating >= 70);
            var natural = new AttributeSet();
            PlayerProfile.Fill(p, Position.Striker, Position.Striker, p.Rating, Football.Core.MatchCore.PlayerCards.RandomFor(p.Name), natural);
            var shifted = new AttributeSet();
            PlayerProfile.Fill(p, Position.Striker, Position.CenterBack, p.Rating - 10, Football.Core.MatchCore.PlayerCards.RandomFor(p.Name), shifted);
            Assert.That(shifted[AttributeId.Finishing], Is.EqualTo(natural[AttributeId.Finishing] - 10));
        }

        [Test]
        public void ResearchedPlayers_KeepTheirAnchors()
        {
            PlayerDefinition di = AllPlayers().First(x => x.Name == "Ángel Di María");
            Assert.That(di.Rating, Is.EqualTo(82));
            PlayerDefinition almada = AllPlayers().First(x => x.Name == "Thiago Almada");
            Assert.That(almada.Rating, Is.EqualTo(80));
            Assert.That(almada.Potential, Is.GreaterThan(almada.Rating));
        }
    }
}
