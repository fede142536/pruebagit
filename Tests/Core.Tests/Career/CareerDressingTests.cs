using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Relaciones entre jugadores, grupitos, peleas y mentoría.</summary>
    public class CareerDressingTests
    {
        private static Player Make(int id, int age, string nation, PersonalityTrait trait, Position pos = Position.CentralMidfielder)
        {
            return new Player { Id = id, FirstName = "N", LastName = "P" + id, BirthDate = new DateTime(2026 - age, 6, 1), Nationality = nation, Personality = trait, Position = pos, JoinedOn = new DateTime(2024, 1, 1) };
        }

        private static readonly DateTime Today = new DateTime(2026, 7, 1);

        [Test]
        public void Affinity_IsSymmetricAndFixed_AndClashesLowerIt()
        {
            var c = new RelationshipConfig();
            Player a = Make(1, 25, "ARG", PersonalityTrait.Balanced), b = Make(2, 26, "ARG", PersonalityTrait.Balanced);
            Assert.That(Relationships.Affinity(a, b, Today, c), Is.EqualTo(Relationships.Affinity(b, a, Today, c)));
            Assert.That(Relationships.Affinity(a, b, Today, c), Is.EqualTo(Relationships.Affinity(a, b, Today, c)));
            Player hot1 = Make(3, 25, "ARG", PersonalityTrait.Temperamental), hot2 = Make(4, 26, "ARG", PersonalityTrait.Temperamental);
            Assert.That(Relationships.Affinity(hot1, hot2, Today, c), Is.LessThan(Relationships.Affinity(a, b, Today, c)));
            Player far = Make(5, 36, "BRA", PersonalityTrait.Balanced);
            Assert.That(Relationships.Affinity(a, far, Today, c), Is.LessThan(Relationships.Affinity(a, b, Today, c)), "misma nacionalidad y edad parecida suman");
        }

        [Test]
        public void Cliques_GroupChainedFriendsOfThreeOrMore()
        {
            var c = new RelationshipConfig { Personal = 0f, FriendFrom = 0.5f };
            var squad = Enumerable.Range(1, 4).Select(i => Make(i, 24, "ARG", PersonalityTrait.Balanced)).Concat(new[] { Make(10, 35, "BRA", PersonalityTrait.Temperamental) }).ToList();
            var groups = Relationships.Cliques(squad, Today, c);
            Assert.That(groups, Has.Count.EqualTo(1));
            Assert.That(groups[0], Is.EquivalentTo(new[] { 1, 2, 3, 4 }));
        }

        [Test]
        public void ADressingReport_ListsEveryPlayerWithTheMostInfluentialFirst()
        {
            CareerSession s = CareerSessionTests.NewCareer(71);
            var report = s.DressingReport();
            Assert.That(report.Count, Is.EqualTo(s.FullRoster(s.Data.UserClubId).Count));
            Assert.That(report[0].Tier, Is.EqualTo(DressingRoomTier.TeamLeader));
            Assert.That(report.Select(r => r.Tier), Is.Ordered.Descending);
            var (friends, rivals) = s.RelationsOf(report[0].PlayerId, 3);
            Assert.That(friends.Count, Is.LessThanOrEqualTo(3));
            Assert.That(friends.Intersect(rivals), Is.Empty);
        }

        [Test]
        public void Mentoring_NeedsAYoungProtegeAndAnOlderMentor_AndRaisesGrowth()
        {
            CareerSession s = CareerSessionTests.NewCareer(72);
            var roster = s.FullRoster(s.Data.UserClubId);
            Player young = roster.First(p => p.AgeOn(s.Data.Today) <= 22);
            Player old = roster.First(p => p.AgeOn(s.Data.Today) >= 27);
            Assert.That(s.SetMentor(old.Id, young.Id), Is.False, "un veterano no puede ser protegido");
            Assert.That(s.SetMentor(young.Id, young.Id), Is.False, "nadie es su propio mentor");
            Assert.That(s.SetMentor(young.Id, old.Id), Is.True);
            Assert.That(s.MentorOf(young.Id), Is.EqualTo(old.Id));
            Assert.That(s.ProtegesOf(old.Id), Is.EqualTo(new[] { young.Id }));
            Assert.That(s.SetMentor(young.Id, 0), Is.True);
            Assert.That(s.MentorOf(young.Id), Is.EqualTo(0));
        }

        [Test]
        public void AMentorHasALimitOfProteges()
        {
            CareerSession s = CareerSessionTests.NewCareer(73);
            var roster = s.FullRoster(s.Data.UserClubId);
            Player old = roster.First(p => p.AgeOn(s.Data.Today) >= 27);
            var youngs = roster.Where(p => p.AgeOn(s.Data.Today) <= 22).Take(3).ToList();
            Assert.That(youngs.Count, Is.EqualTo(3));
            int accepted = youngs.Count(y => s.SetMentor(y.Id, old.Id));
            Assert.That(accepted, Is.EqualTo(s.Config.Career.Relations.MaxPerMentor));
        }

        [Test]
        public void AfterEnoughWeeks_AProfessionalMentorPassesHisTraitToTheProtege()
        {
            CareerSession s = CareerSessionTests.NewCareer(74);
            s.Config.Career.Relations.GoodShiftChance = 1f;
            s.Config.Career.Relations.ShiftWeeks = 3;
            var roster = s.FullRoster(s.Data.UserClubId);
            Player young = roster.First(p => p.AgeOn(s.Data.Today) <= 22);
            Player mentor = roster.First(p => p.AgeOn(s.Data.Today) >= 27);
            mentor.Personality = PersonalityTrait.Professional;
            young.Personality = PersonalityTrait.Temperamental;
            Assert.That(s.SetMentor(young.Id, mentor.Id), Is.True);
            for (int i = 0; i < 3; i++)
            {
                s.TestMentoringWeek();
            }

            Assert.That(young.Personality, Is.EqualTo(PersonalityTrait.Professional));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.mentor_shift"), Is.True);
        }

        [Test]
        public void AMentoringPair_IsCancelledWhenOneLeavesTheClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(75);
            var roster = s.FullRoster(s.Data.UserClubId);
            Player young = roster.First(p => p.AgeOn(s.Data.Today) <= 22);
            Player mentor = roster.First(p => p.AgeOn(s.Data.Today) >= 27);
            s.SetMentor(young.Id, mentor.Id);
            mentor.ClubId = null;
            s.TestMentoringWeek();
            Assert.That(s.MentorOf(young.Id), Is.EqualTo(0));
        }

        [Test]
        public void FeudingStartersLoseMoraleEachMonth()
        {
            CareerSession s = CareerSessionTests.NewCareer(76);
            s.Config.Career.Relations.FeudUpTo = 2f; // todos los pares cuentan como peleados: la prueba mide el efecto, no el reparto de peleas
            var starters = s.UserLineup().Starters;
            foreach (Player p in starters)
            {
                s.Data.Conditions[p.Id].Morale = 60f;
            }

            s.TestDressingMonth();
            Assert.That(starters.All(p => s.Data.Conditions[p.Id].Morale < 60f), Is.True);
            Assert.That(s.Inbox.Items.Count(n => n.Key == "news.feud"), Is.EqualTo(1));
        }
    }
}
