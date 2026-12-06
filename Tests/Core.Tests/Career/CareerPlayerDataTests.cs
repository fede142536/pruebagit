using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Los jugadores salen iguales en cada partida (los del archivo de equipos y los juveniles de la reserva inicial): misma media, misma edad y mismos atributos.</summary>
    public class CareerPlayerDataTests
    {
        [Test]
        public void ThePlayersAreTheSameInEveryCareer_AndShowTheRatingOfTheFile()
        {
            CareerSession a = CareerSessionTests.NewCareer(7), b = CareerSessionTests.NewCareer(8);
            int compared = 0;
            foreach (var pa in a.Data.Players.Values.Where(p => p.ClubId.HasValue && !a.Data.Conditions[p.Id].InReserve))
            {
                var pb = b.Data.Players.Values.FirstOrDefault(x => x.FirstName == pa.FirstName && x.LastName == pa.LastName && x.ClubId == pa.ClubId);
                if (pb == null)
                {
                    continue;
                }

                compared++;
                Assert.That(pb.AgeOn(b.Data.Today), Is.EqualTo(pa.AgeOn(a.Data.Today)), pa.LastName + ": edad");
                Assert.That((int)Math.Round(RosterFactory.DisplayRating(pb.Attributes, pb.Position)), Is.EqualTo((int)Math.Round(RosterFactory.DisplayRating(pa.Attributes, pa.Position))), pa.LastName + ": media");
                Assert.That(pb.Attributes.Equals(pa.Attributes) || AttributesEqual(pa, pb), Is.True, pa.LastName + ": atributos");
            }

            Assert.That(compared, Is.GreaterThan(100));
            // La reserva inicial: los juveniles pueden repetir nombre dentro de un club, así que se compara la lista entera (club, nombre, edad, media, potencial).
            Assert.That(ReserveSignature(b), Is.EqualTo(ReserveSignature(a)), "la reserva inicial tiene los mismos juveniles en cada partida");
        }

        [Test]
        public void YoungRealPlayers_StartBelowTheirPotential_SoTheyCanGrow()
        {
            CareerSession s = CareerSessionTests.NewCareer(11);
            var young = s.Data.Players.Values.Where(p => p.ClubId.HasValue && !s.Data.Conditions[p.Id].InReserve && p.AgeOn(s.Data.Today) <= 22).ToList();
            Assert.That(young.Count, Is.GreaterThan(50));
            int room = young.Count(p => p.Potential > Football.Core.Domain.PlayerRatings.Overall(p.Attributes, p.Position));
            Assert.That(room, Is.EqualTo(young.Count), "el potencial va en la escala del crecimiento: todo joven del archivo tiene margen");
        }

        private static string[] ReserveSignature(CareerSession s) =>
            s.Data.Players.Values.Where(p => p.ClubId.HasValue && s.Data.Conditions[p.Id].InReserve)
                .Select(p => p.ClubId + "|" + p.FirstName + " " + p.LastName + "|" + p.AgeOn(s.Data.Today) + "|"
                             + Math.Round(RosterFactory.DisplayRating(p.Attributes, p.Position)) + "|" + p.Potential)
                .OrderBy(x => x, StringComparer.Ordinal).ToArray();

        private static bool AttributesEqual(Football.Core.Domain.Player a, Football.Core.Domain.Player b)
        {
            foreach (var id in Football.Core.Domain.AttributeSet.All)
            {
                if (a.Attributes[id] != b.Attributes[id])
                {
                    return false;
                }
            }

            return true;
        }
    }
}
