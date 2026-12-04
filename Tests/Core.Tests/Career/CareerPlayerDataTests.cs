using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Los jugadores del archivo de equipos salen iguales en cada partida: misma media, misma edad y mismos atributos.</summary>
    public class CareerPlayerDataTests
    {
        [Test]
        public void ThePlayersAreTheSameInEveryCareer_AndShowTheRatingOfTheFile()
        {
            CareerSession a = CareerSessionTests.NewCareer(7), b = CareerSessionTests.NewCareer(8);
            int compared = 0;
            foreach (var pa in a.Data.Players.Values.Where(p => p.ClubId.HasValue))
            {
                var pb = b.Data.Players.Values.FirstOrDefault(x => x.FirstName == pa.FirstName && x.LastName == pa.LastName && x.ClubId == pa.ClubId);
                if (pb == null)
                {
                    continue;
                }

                if (a.Data.Conditions[pa.Id].InReserve)
                {
                    continue; // los juveniles los juveniles se generan según la cantera y el técnico juvenil de cada partida: aquí se comparan los jugadores del archivo; sus nombres sí son fijos por club, el nivel y la edad dependen de la cantera y del técnico juvenil de cada partida
                }

                compared++;
                Assert.That(pb.AgeOn(b.Data.Today), Is.EqualTo(pa.AgeOn(a.Data.Today)), pa.LastName + ": edad");
                Assert.That((int)Math.Round(RosterFactory.DisplayRating(pb.Attributes, pb.Position)), Is.EqualTo((int)Math.Round(RosterFactory.DisplayRating(pa.Attributes, pa.Position))), pa.LastName + ": media");
                Assert.That(pb.Attributes.Equals(pa.Attributes) || AttributesEqual(pa, pb), Is.True, pa.LastName + ": atributos");
            }

            Assert.That(compared, Is.GreaterThan(100));
        }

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
