using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Rescisión de contratos: cuesta plata, achica el plantel y resiente al vestuario, a los socios y a la directiva.</summary>
    public sealed class ReleaseTests
    {
        private static CareerSession Rich(int seed = 21)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            s.Data.Finances[s.Data.UserClubId].Cash = 100_000_000_000;
            return s;
        }

        private static List<Player> ByLevel(CareerSession s) =>
            s.Squad(s.Data.UserClubId).Where(p => p.Position != Position.Goalkeeper).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList();

        [Test]
        public void ReleasingAPlayer_CostsMoney_FreesTheWage_AndHurtsSquadFansAndBoard()
        {
            CareerSession s = Rich();
            Player star = ByLevel(s)[0];
            int squad = s.Squad(s.Data.UserClubId).Count;
            long cash = s.Data.Finances[s.Data.UserClubId].Cash, wages = s.WeeklyWages(s.Data.UserClubId), wage = star.Contract.WeeklyWage;
            float relation = s.Data.Supporters.Relation, unrest = s.Data.Supporters.Unrest, popularity = s.Data.Manager.Popularity;
            Dictionary<int, float> morale = s.Squad(s.Data.UserClubId).ToDictionary(p => p.Id, p => s.Data.Conditions[p.Id].Morale);
            ReleaseTerms terms = s.ReleaseTermsFor(star.Id);

            Assert.That(s.ReleasePlayer(star.Id), Is.EqualTo(ReleaseCheck.Allowed));
            Assert.That(s.IsFreeAgent(star), Is.True);
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.EqualTo(squad - 1));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(cash - terms.Cost));
            Assert.That(terms.Cost, Is.GreaterThan(wage * 8 - 1), "por lo menos ocho semanas");
            Assert.That(s.WeeklyWages(s.Data.UserClubId), Is.EqualTo(wages - wage));
            Assert.That(s.Data.Supporters.Relation, Is.EqualTo(relation - terms.Fans).Within(0.01f));
            Assert.That(s.Data.Supporters.Unrest, Is.GreaterThan(unrest));
            Assert.That(s.Data.Manager.Popularity, Is.EqualTo(popularity - terms.Board).Within(0.01f));
            Assert.That(s.Squad(s.Data.UserClubId).All(p => s.Data.Conditions[p.Id].Morale < morale[p.Id] || morale[p.Id] <= 0f), Is.True, "lo sienten todos");
            Assert.That(s.Inbox.Items[0].Key, Is.EqualTo("news.player_released"));
            Assert.That(s.UserLineup().Starters.Any(p => p.Id == star.Id), Is.False);
        }

        [Test]
        public void AStar_HurtsMoreThanAFringePlayer_AndEachReleaseHurtsMore()
        {
            CareerSession s = Rich();
            List<Player> squad = ByLevel(s);
            ReleaseTerms star = s.ReleaseTermsFor(squad[0].Id), fringe = s.ReleaseTermsFor(squad[squad.Count - 1].Id);
            Assert.That(star.Fans, Is.GreaterThan(fringe.Fans * 3f));
            Assert.That(star.Squad, Is.GreaterThan(fringe.Squad * 2f));
            Assert.That(star.Board, Is.GreaterThan(fringe.Board));

            float before = s.ReleaseTermsFor(squad[1].Id).Fans;
            s.ReleasePlayer(squad[squad.Count - 1].Id);
            Assert.That(s.ReleaseTermsFor(squad[1].Id).Fans, Is.GreaterThan(before * 1.1f), "la segunda rescisión de la temporada cae peor");
        }

        [Test]
        public void ItCannotLeaveTheSquadShort_NorWithoutGoalkeepers_NorSpendWhatIsNotThere()
        {
            CareerSession s = Rich();
            Player rival = s.Squad(s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id)[0];
            Assert.That(s.ReleasePlayer(rival.Id), Is.EqualTo(ReleaseCheck.NotYours));

            ReleaseCheck last = ReleaseCheck.Allowed;
            for (int guard = 0; guard < 60 && last != ReleaseCheck.NotEnoughGoalkeepers; guard++)
            {
                last = s.ReleasePlayer(s.Squad(s.Data.UserClubId).First(p => p.Position == Position.Goalkeeper).Id);
            }

            Assert.That(last, Is.EqualTo(ReleaseCheck.NotEnoughGoalkeepers));
            Assert.That(s.Squad(s.Data.UserClubId).Count(p => p.Position == Position.Goalkeeper), Is.EqualTo(2));
            for (int guard = 0; guard < 60 && last != ReleaseCheck.SquadTooSmall; guard++)
            {
                last = s.ReleasePlayer(ByLevel(s).Last().Id);
            }

            Assert.That(last, Is.EqualTo(ReleaseCheck.SquadTooSmall));
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.EqualTo(18));
            Assert.That(s.UserLineup().Starters, Has.Count.EqualTo(11), "siempre queda un once");

            CareerSession poor = CareerSessionTests.NewCareer(21);
            poor.Data.Finances[poor.Data.UserClubId].Cash = 1;
            Assert.That(poor.ReleasePlayer(ByLevel(poor)[0].Id), Is.EqualTo(ReleaseCheck.NoCash));
        }

        [Test]
        public void AReleasedPlayer_DoesNotComeBackThisSeason_EvenAfterLoading()
        {
            CareerSession s = Rich();
            Player p = ByLevel(s).Last();
            s.ReleasePlayer(p.Id);
            Assert.That(s.SignFreeAgent(p.Id, 1), Is.EqualTo(ContractOutcome.Resentful));
            Assert.That(s.NegotiateFreeAgent(p.Id, 1_000_000_000, 1, PlayingTimePromise.Star).Outcome, Is.EqualTo(ContractOutcome.Resentful));
            Assert.That(OperationsState.Parse(s.Data.Ops.Serialize()).Blobs["released"], Does.EndWith("|" + p.Id));
        }

        [Test]
        public void OffersAndListingsOfTheReleasedPlayer_GoAway()
        {
            CareerSession s = Rich();
            Player p = ByLevel(s)[3];
            s.Data.Listings[p.Id] = new TransferListing { PlayerId = p.Id, ForSale = true };
            Assert.That(s.ReleasePlayer(p.Id), Is.EqualTo(ReleaseCheck.Allowed));
            Assert.That(s.Data.Listings.ContainsKey(p.Id), Is.False);
            Assert.That(s.Offers.Any(o => o.Offer.PlayerId == p.Id), Is.False);
        }
    }

    /// <summary>Asuntos por resolver y lectura del buzón: ningún aviso se pierde.</summary>
    public sealed class MattersTests
    {
        [Test]
        public void ASupportersRequest_StaysUntilItIsAnswered()
        {
            CareerSession s = CareerSessionTests.NewCareer(22);
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Supporters), Is.False);
            s.Data.Supporters.PendingFixtureId = s.Data.Fixtures.First(f => f.HomeClubId == s.Data.UserClubId && !f.IsPlayed).Id;
            s.Data.Supporters.PendingSuggestedPrice = 5000;
            s.Inbox.MarkAllRead();
            Matter m = s.Matters().Single(x => x.Kind == MatterKind.Supporters);
            Assert.That(m.Amount, Is.EqualTo(5000));
            Assert.That(m.DaysLeft, Is.GreaterThanOrEqualTo(0));
            s.AnswerSupporters(true);
            Assert.That(s.Matters().Any(x => x.Kind == MatterKind.Supporters), Is.False);
        }

        [Test]
        public void AChosenStarterWhoCannotPlay_IsAMatter()
        {
            CareerSession s = CareerSessionTests.NewCareer(23);
            MatchPreparation.Lineup l = s.UserLineup();
            Assert.That(s.SetUserLineup(l.Starters.Select(p => p.Id).ToList(), l.Bench.Select(p => p.Id).ToList()), Is.True);
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Unavailable), Is.False);
            int id = l.Starters[4].Id;
            s.Data.Conditions[id].InjuryDays = 12;
            Matter m2 = s.Matters().Single(m => m.Kind == MatterKind.Unavailable);
            Assert.That(m2.PlayerId, Is.EqualTo(id));
            s.ClearUserLineup();
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Unavailable), Is.False, "la automática ya lo reemplazó");
        }

        [Test]
        public void ExpiringContracts_AreAMatter_WhenTheEndIsNear()
        {
            CareerSession s = CareerSessionTests.NewCareer(24);
            Assert.That(s.ExpiringContracts(), Is.Not.Empty);
            s.Data.Today = new DateTime(s.Data.Season, 2, 1);
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.Expiring), Is.False);
            s.Data.Today = new DateTime(s.Data.Season, 11, 1);
            Matter m2 = s.Matters().Single(m => m.Kind == MatterKind.Expiring);
            Assert.That(m2.Count, Is.EqualTo(s.ExpiringContracts().Count));
            Assert.That(m2.DaysLeft, Is.EqualTo(60));
        }

        [Test]
        public void UnreadNews_SkipsTheMinorOnes_AndTheVeryOldOnes()
        {
            CareerSession s = CareerSessionTests.NewCareer(25);
            s.Inbox.MarkAllRead();
            s.Inbox.Post("news.board_review", "50");
            s.Inbox.Post("news.record", "x", "1", "2");
            Assert.That(s.Inbox.Unread, Is.EqualTo(1));
            s.Inbox.MarkReadBefore(s.Data.Today);
            Assert.That(s.Inbox.Unread, Is.EqualTo(1), "la de hoy sigue nueva");
            s.Inbox.MarkReadBefore(s.Data.Today.AddDays(1));
            Assert.That(s.Inbox.Unread, Is.EqualTo(0));
        }
    }
}
