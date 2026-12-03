using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Consejos del asistente técnico.</summary>
    public class CareerAssistantTests
    {
        private static bool Has(CareerSession s, string key) => s.AssistantAdvice().Any(t => t.Key == "assistant." + key);

        [Test]
        public void AlwaysGivesAtLeastOneTip_OrderedByPriority_AndCapped()
        {
            CareerSession s = CareerSessionTests.NewCareer(131);
            var tips = s.AssistantAdvice();
            Assert.That(tips, Is.Not.Empty);
            Assert.That(tips.Count, Is.LessThanOrEqualTo(s.Config.Career.Assistant.MaxTips));
            Assert.That(tips.Select(t => t.Priority), Is.Ordered.Descending);
        }

        [Test]
        public void WithoutHealthyKeepers_ItSaysSo()
        {
            CareerSession s = CareerSessionTests.NewCareer(132);
            foreach (Player p in s.Squad(s.Data.UserClubId).Where(p => p.Position == Position.Goalkeeper))
            {
                s.Data.Conditions[p.Id].InjuryDays = 20;
            }

            Assert.That(Has(s, "thin_gk"), Is.True);
        }

        [Test]
        public void UnhappyStarsAndExpiringContracts_AreFlagged()
        {
            CareerSession s = CareerSessionTests.NewCareer(133);
            Player star = s.Squad(s.Data.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).First();
            Assert.That(Has(s, "unhappy"), Is.False);
            s.Data.Conditions[star.Id].Morale = 5f;
            Assert.That(Has(s, "unhappy"), Is.True);
            star.Contract.ExpiresOn = s.Data.Today.AddDays(100);
            Assert.That(Has(s, "renew"), Is.True);
            star.Contract.ExpiresOn = s.Data.Today.AddDays(1500);
            Assert.That(Has(s, "renew"), Is.False);
        }

        [Test]
        public void AnInjuredStar_IsReported_WithItsName()
        {
            CareerSession s = CareerSessionTests.NewCareer(134);
            Player star = s.Squad(s.Data.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).First();
            s.Data.Conditions[star.Id].InjuryDays = 30;
            var tip = s.AssistantAdvice().First(t => t.Key == "assistant.key_out");
            Assert.That(tip.Args[0], Does.Contain(star.LastName));
        }
    }
}
