using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Lista de ojeo y objetivos de fichaje.</summary>
    public class CareerShortlistTests
    {
        private static Player Foreign(CareerSession s) =>
            s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId && p.Contract != null && (p.Contract.ExpiresOn - s.Data.Today).TotalDays > 400);

        [Test]
        public void Add_Remove_AndLimits()
        {
            CareerSession s = CareerSessionTests.NewCareer(101);
            Player mine = s.Data.Players.Values.First(p => p.ClubId == s.Data.UserClubId);
            Player other = Foreign(s);
            Assert.That(s.AddToShortlist(mine.Id), Is.False, "no se ojea a los propios");
            Assert.That(s.AddToShortlist(other.Id, 1, 5000), Is.True);
            Assert.That(s.AddToShortlist(other.Id), Is.False, "no se repite");
            Assert.That(s.IsOnShortlist(other.Id), Is.True);
            Assert.That(s.SetTarget(other.Id, 3, 0), Is.True);
            Assert.That(s.Shortlist[0].Priority, Is.EqualTo(3));
            Assert.That(s.RemoveFromShortlist(other.Id), Is.True);
            Assert.That(s.Shortlist, Is.Empty);

            s.Config.Career.Shortlist.MaxEntries = 2;
            var many = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId).Take(3).ToList();
            Assert.That(s.AddToShortlist(many[0].Id), Is.True);
            Assert.That(s.AddToShortlist(many[1].Id), Is.True);
            Assert.That(s.AddToShortlist(many[2].Id), Is.False, "lista llena");
        }

        [Test]
        public void SendingTheScout_PutsThePlayerOnTheList_WithItsProgress()
        {
            CareerSession s = CareerSessionTests.NewCareer(108);
            Player p = Foreign(s);
            Assert.That(s.ScoutingOf(p.Id).DaysLeft, Is.EqualTo(-1), "nadie lo mira");
            float before = s.ScoutingOf(p.Id).Knowledge;
            Assert.That(s.SendScout(p.Id), Is.True);
            Assert.That(s.IsOnShortlist(p.Id), Is.True, "ojear lo suma a la lista");
            Assert.That(s.ScoutingOf(p.Id).DaysLeft, Is.EqualTo(s.Config.Career.ScoutDays));
            Assert.That(s.SendScout(p.Id), Is.False, "ya lo están mirando");
            for (int week = 0; week < 3; week++)
            {
                s.TestWeeklyScouting();
            }

            Assert.That(s.ScoutingOf(p.Id).DaysLeft, Is.EqualTo(-1), "el informe ya llegó");
            Assert.That(s.ScoutingOf(p.Id).Knowledge, Is.GreaterThan(before));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.scout_report"), Is.True);
            Assert.That(s.IsOnShortlist(p.Id), Is.True, "sigue en la lista cuando llega el informe");
        }

        [Test]
        public void WithTheListFull_TheScoutGoesAnyway()
        {
            CareerSession s = CareerSessionTests.NewCareer(109);
            s.Config.Career.Shortlist.MaxEntries = 0;
            Player p = Foreign(s);
            Assert.That(s.SendScout(p.Id), Is.True);
            Assert.That(s.IsOnShortlist(p.Id), Is.False);
        }

        [Test]
        public void ListSortsByPriority()
        {
            CareerSession s = CareerSessionTests.NewCareer(102);
            var ps = s.Data.Players.Values.Where(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId).Take(3).ToList();
            s.AddToShortlist(ps[0].Id, 3);
            s.AddToShortlist(ps[1].Id, 1);
            s.AddToShortlist(ps[2].Id, 2);
            Assert.That(s.Shortlist.Select(e => e.Priority), Is.EqualTo(new[] { 1, 2, 3 }));
        }

        [Test]
        public void AWeekAfterTheContractGetsShort_TheTargetIsAnnouncedOnce()
        {
            CareerSession s = CareerSessionTests.NewCareer(103);
            Player p = Foreign(s);
            s.AddToShortlist(p.Id);
            Assert.That(s.StateOf(p), Is.EqualTo(TargetState.AtClub));
            p.Contract.ExpiresOn = s.Data.Today.AddDays(60);
            Assert.That(s.StateOf(p), Is.EqualTo(TargetState.Expiring));
            s.TestShortlistWeek();
            s.TestShortlistWeek();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.target_expiring"), Is.EqualTo(1));
        }

        [Test]
        public void ATargetThatBecomesFree_IsAnnounced_AndSigningRemovesIt()
        {
            CareerSession s = CareerSessionTests.NewCareer(104);
            Player p = Foreign(s);
            s.AddToShortlist(p.Id);
            p.ClubId = null;
            s.TestShortlistWeek();
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.target_free"), Is.True);
            p.ClubId = s.Data.UserClubId;
            s.TestShortlistWeek();
            Assert.That(s.IsOnShortlist(p.Id), Is.False);
        }

        [Test]
        public void ThePriceAlertFiresOnlyWhenValueIsUnderTheLimit()
        {
            CareerSession s = CareerSessionTests.NewCareer(105);
            Player p = Foreign(s);
            long value = s.MarketValueOf(p);
            s.AddToShortlist(p.Id, 1, value / 2);
            s.TestShortlistWeek();
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.target_price"), Is.False);
            s.SetTarget(p.Id, 1, value + 1);
            s.TestShortlistWeek();
            s.TestShortlistWeek();
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.target_price"), Is.EqualTo(1));
        }

        [Test]
        public void TheListSurvivesSavingAndLoading()
        {
            CareerSession s = CareerSessionTests.NewCareer(106);
            Player p = Foreign(s);
            s.AddToShortlist(p.Id, 1, 12345);
            string saved = s.Data.Ops.Blobs["shortlist"];
            s.RemoveFromShortlist(p.Id);
            Assert.That(s.Shortlist, Is.Empty);
            s.Data.Ops.Blobs["shortlist"] = saved;
            s.TestLoadPending();
            Assert.That(s.Shortlist.Count, Is.EqualTo(1));
            Assert.That(s.Shortlist[0].PlayerId, Is.EqualTo(p.Id));
            Assert.That(s.Shortlist[0].Priority, Is.EqualTo(1));
            Assert.That(s.Shortlist[0].TargetPrice, Is.EqualTo(12345));
        }
    }
}
