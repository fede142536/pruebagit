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
        public void Clubs_PlayDifferentFormations_AndTheFileOnesAreRespected()
        {
            CareerSession s = CareerSessionTests.NewCareer(605);
            List<IGrouping<string, ClubIdentity>> used = All(s).GroupBy(i => i.Formation).ToList();
            TestContext.WriteLine(string.Join(", ", used.OrderByDescending(g => g.Count()).Select(g => g.Key + ": " + g.Count())));
            Assert.That(used.Count, Is.EqualTo(Formations.All.Length), "se ven los cinco dibujos en la liga");
            Assert.That(used.Max(g => g.Count()), Is.LessThanOrEqualTo(s.Data.Clubs.Count / 2), "y ninguno la domina");
            Dictionary<string, string> file = CareerSessionTests.Argentina().Teams.Where(t => t.Formation != "4-4-2").ToDictionary(t => t.Name, t => t.Formation);
            foreach (Club club in s.Data.Clubs.Where(c => file.ContainsKey(c.Name)))
            {
                Assert.That(s.IdentityOf(club.Id).Formation, Is.EqualTo(file[club.Name]), club.Name);
            }
        }

        [Test]
        public void TheRivalLinesUpWithItsFormation_AndTheReportExplainsIt()
        {
            CareerSession s = CareerSessionTests.NewCareer(606);
            int guard = 0;
            while (guard++ < 100 && s.AdvanceToNextMatch() != DayOutcome.UserMatchToday)
            {
            }

            int rival = s.NextOpponentId();
            s.IdentityOf(rival).Formation = "3-5-2";
            s.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
            MatchTeamSetup setup = home.Name == s.Data.Club(rival).Name ? home : away;
            Assert.That(setup.Formation.Name, Is.EqualTo("3-5-2"));
            RivalReport r = s.RivalReportFor(rival);
            Assert.That(r.Formation, Is.EqualTo("3-5-2"));
            Assert.That(r.Advice.Select(a => a.Key), Does.Contain("rival.advice.formation_352"));
        }

        [Test]
        public void ASaveFromWhenEverybodyPlayed442_KeepsItsStyles_AndGetsFormations()
        {
            CareerSession s = CareerSessionTests.NewCareer(607);
            Dictionary<int, string> styles = s.Data.Clubs.ToDictionary(c => c.Id, c => s.IdentityOf(c.Id).Style);
            s.Data.Ops.Blobs["identity"] = string.Join(";", s.Data.Ops.Blobs["identity"].Split(';').Select(r => r.Substring(0, r.LastIndexOf('|'))));
            s.TestForgetIdentities();
            Assert.That(s.Data.Clubs.All(c => s.IdentityOf(c.Id).Style == styles[c.Id]), Is.True);
            Assert.That(All(s).Select(i => i.Formation).Distinct().Count(), Is.GreaterThanOrEqualTo(4));
            Dictionary<int, string> formations = s.Data.Clubs.ToDictionary(c => c.Id, c => s.IdentityOf(c.Id).Formation);
            s.TestForgetIdentities();
            Assert.That(s.Data.Clubs.All(c => s.IdentityOf(c.Id).Formation == formations[c.Id]), Is.True, "quedan guardadas");
        }

        [Test]
        public void TheUser_SeesTheRatingOfEveryFormation()
        {
            CareerSession s = CareerSessionTests.NewCareer(608);
            foreach (Formation f in Formations.All)
            {
                Assert.That(s.FormationRating(f.Name), Is.InRange(40f, 95f), f.Name);
            }
        }

        [Test]
        public void EveryFormation_IsExplained_InBothLanguages()
        {
            foreach (string lang in new[] { "es", "en" })
            {
                string text = File.ReadAllText(StringTableTests.Find("Data", "locale", "ui." + lang + ".json"));
                foreach (Formation f in Formations.All)
                {
                    string id = f.Name.Replace("-", string.Empty);
                    foreach (string key in new[] { "formation." + id + ".idea", "formation." + id + ".strong", "formation." + id + ".weak", "rival.advice.formation_" + id })
                    {
                        Assert.That(text, Does.Contain("\"" + key + "\""));
                    }
                }
            }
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
