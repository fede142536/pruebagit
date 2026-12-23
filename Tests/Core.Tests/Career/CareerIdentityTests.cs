using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Cada club de la computadora juega a algo reconocible y el informe del rival lo cuenta.</summary>
    public class CareerIdentityTests
    {
        private static List<ClubIdentity> All(CareerSession s) => s.Data.Clubs.Select(c => s.IdentityOf(c.Id)).ToList();

        [Test]
        public void Clubs_HaveDifferentIdentities_AndTheyAreSaved()
        {
            CareerSession s = CareerSessionTests.NewCareer(601);
            List<ClubIdentity> all = All(s);
            Assert.That(all.Select(i => i.Style).Distinct().Count(), Is.GreaterThanOrEqualTo(3));
            Assert.That(all.Count(i => i.SetPieces), Is.InRange(1, all.Count / 2));
            Assert.That(s.Data.Ops.Blobs["identity"].Split(';').Length, Is.EqualTo(s.Data.Clubs.Count));
        }

        [Test]
        public void AnOldSave_WithoutIdentities_GetsThemFromTheSquads()
        {
            CareerSession s = CareerSessionTests.NewCareer(602);
            s.Data.Ops.Blobs.Remove("identity");
            s.TestForgetIdentities();
            List<ClubIdentity> all = All(s);
            Assert.That(all.Select(i => i.Style).Distinct().Count(), Is.GreaterThanOrEqualTo(3));
            Assert.That(s.Data.Ops.Blobs.ContainsKey("identity"), Is.True);
        }

        [Test]
        public void TheRivalPlaysWithItsIdentity_AndTheReportWarnsAboutIt()
        {
            CareerSession s = CareerSessionTests.NewCareer(603);
            int guard = 0;
            while (guard++ < 100 && s.AdvanceToNextMatch() != DayOutcome.UserMatchToday)
            {
            }

            int rival = s.NextOpponentId();
            ClubIdentity identity = s.IdentityOf(rival);
            identity.Style = "High Press";
            identity.SetPieces = true;
            s.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
            MatchTeamSetup setup = home.Name == s.Data.Club(rival).Name ? home : away;
            Assert.That(setup.Style.Name, Is.EqualTo("High Press"));
            Assert.That(setup.SetPieceSpecialist, Is.True);
            Assert.That(setup.FreeKicks, Is.EqualTo(FreeKickRoutine.Cross));
            RivalReport r = s.RivalReportFor(rival);
            Assert.That(r.Advice.Select(a => a.Key), Does.Contain("rival.advice.style_highpress").And.Contain("rival.advice.set_pieces"));
        }

        [Test]
        public void EveryStyle_HasItsNameAndItsAdvice_InBothLanguages()
        {
            foreach (string lang in new[] { "es", "en" })
            {
                string text = File.ReadAllText(StringTableTests.Find("Data", "locale", "ui." + lang + ".json"));
                foreach (TeamStyle style in new MatchConfig().Styles)
                {
                    Assert.That(text, Does.Contain("\"style." + style.Name + "\""));
                    if (style.Name != "Balanced")
                    {
                        Assert.That(text, Does.Contain("\"rival.advice.style_" + style.Name.Replace(" ", string.Empty).ToLowerInvariant() + "\""));
                    }
                }
            }
        }
    }
}
