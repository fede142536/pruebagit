using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.Persistence;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Reclutamiento de divisiones inferiores: reclutadores, viajes, informes, firma y pedido de salida a los 18.</summary>
    public class RecruitingTests
    {
        private static CareerSession New() =>
            CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);

        private static void Rich(CareerSession s) => s.Data.Finances[s.Data.UserClubId].Record(s.Data.Today, FinanceCategory.Prizes, 5_000_000_000L);

        private static Recruiter Hire(CareerSession s, int experience, int opinion)
        {
            Recruiter r = s.AvailableRecruiters.First();
            r.Experience = experience;
            r.Opinion = opinion;
            r.Home = "la_pampa"; // fija: ninguna prueba viaja ahí salvo la de la provincia de origen
            Assert.That(s.HireRecruiter(r.Id), Is.EqualTo(RecruitResult.Done));
            return r;
        }

        /// <summary>Avanza hasta que el viaje termine y el primer lunes posterior entregue el informe.</summary>
        private static void RunUntilReport(CareerSession s, int months)
        {
            int most = (int)((s.Data.Today.AddMonths(months).AddDays(8) - s.Data.Today).TotalDays / 7) + 1;
            for (int w = 0; w < most && s.ActiveTrips.Count > 0; w++)
            {
                Weeks(s, 1); // hasta el informe y no más: con las semanas, otros clubes se llevan candidatos
            }
        }

        /// <summary>Avanza semanas corriendo solo el paso semanal del reclutamiento (simular la liga entera haría las pruebas lentísimas).</summary>
        private static void Weeks(CareerSession s, int weeks)
        {
            for (int i = 0; i < weeks; i++)
            {
                s.Data.Today = s.Data.Today.AddDays(7);
                s.RecruitingWeek();
            }
        }

        [Test]
        public void Hiring_IsLimitedToFive_AndFiringFreesASlot()
        {
            CareerSession s = New();
            foreach (Recruiter r in s.AvailableRecruiters.Take(5).ToList())
            {
                Assert.That(s.HireRecruiter(r.Id), Is.EqualTo(RecruitResult.Done));
            }

            Assert.That(s.HiredRecruiters.Count, Is.EqualTo(5));
            Assert.That(s.HireRecruiter(s.AvailableRecruiters.First().Id), Is.EqualTo(RecruitResult.TooManyRecruiters));
            Assert.That(s.FireRecruiter(s.HiredRecruiters[0].Id), Is.EqualTo(RecruitResult.Done));
            Assert.That(s.HireRecruiter(s.AvailableRecruiters.First().Id), Is.EqualTo(RecruitResult.Done));
            Assert.That(s.HireRecruiter(9999), Is.EqualTo(RecruitResult.NotFound));
        }

        [Test]
        public void Wage_GrowsWithStars_AndTripCostWithMonths()
        {
            CareerSession s = New();
            var low = new Recruiter { Experience = 0, Opinion = 0 };
            var high = new Recruiter { Experience = 5, Opinion = 5 };
            Assert.That(s.RecruiterWage(high), Is.GreaterThan(s.RecruiterWage(low)));
            Assert.That(s.TripCost(12), Is.EqualTo(s.TripCost(3) * 4));
            Assert.That(s.ExpectedCandidates(high, 12), Is.GreaterThan(s.ExpectedCandidates(low, 12)));
            Assert.That(s.ExpectedCandidates(high, 12), Is.GreaterThan(s.ExpectedCandidates(high, 3)));
        }

        [Test]
        public void StartTrip_ChargesExpenses_AndValidatesInput()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 3, 3);
            long before = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.StartRecruitTrip(r.Id, "caba", 5), Is.EqualTo(RecruitResult.Invalid));
            Assert.That(s.StartRecruitTrip(r.Id, "narnia", 6), Is.EqualTo(RecruitResult.Invalid));
            Assert.That(s.StartRecruitTrip(r.Id, "salta", 6), Is.EqualTo(RecruitResult.Done));
            Assert.That(before - s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(s.TripCost(6)));
            Assert.That(s.IsOnTrip(r.Id), Is.True);
            Assert.That(s.StartRecruitTrip(r.Id, "salta", 3), Is.EqualTo(RecruitResult.Busy));
            Assert.That(s.StartRecruitTrip(12345, "salta", 3), Is.EqualTo(RecruitResult.NotFound));
        }

        [Test]
        public void StartTrip_WithoutMoney_IsRefused()
        {
            CareerSession s = New();
            Recruiter r = Hire(s, 3, 3);
            ClubFinances f = s.Data.Finances[s.Data.UserClubId];
            f.Record(s.Data.Today, FinanceCategory.Prizes, -(f.Cash + 1));
            Assert.That(s.StartRecruitTrip(r.Id, "salta", 12), Is.EqualTo(RecruitResult.NoMoney));
            Assert.That(s.IsOnTrip(r.Id), Is.False);
        }

        [Test]
        public void Report_ArrivesWhenTheTripEnds_WithAgedProspectsAndRanges()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 4, 4);
            Assert.That(s.StartRecruitTrip(r.Id, "tucuman", 3), Is.EqualTo(RecruitResult.Done));
            Weeks(s, 1);
            Assert.That(s.Prospects, Is.Empty);
            RunUntilReport(s, 3);
            Assert.That(s.ActiveTrips, Is.Empty);
            Assert.That(s.Prospects.Count, Is.EqualTo(s.ExpectedCandidates(r, 3)));
            RecruitingConfig rc = s.Recruiting;
            foreach (RecruitProspect p in s.Prospects)
            {
                int age = p.Player.AgeOn(s.Data.Today);
                Assert.That(age, Is.InRange(rc.MinProspectAge, rc.MaxProspectAge + 1));
                Assert.That(p.Province, Is.EqualTo("tucuman"));
                Assert.That(p.PotentialLow, Is.LessThanOrEqualTo(p.PotentialHigh));
                Assert.That(p.Player.ClubId, Is.Null);
            }
        }

        [Test]
        public void MoreExperience_BringsMoreCandidates_AndMoreOpinion_BringsBetterOnes()
        {
            double Mean(int exp, int op, out int count)
            {
                CareerSession s = New();
                Rich(s);
                Recruiter r = Hire(s, exp, op);
                s.StartRecruitTrip(r.Id, "buenos_aires", 12);
                RunUntilReport(s, 12);
                count = s.Prospects.Count;
                return s.Prospects.Average(p => p.Player.Potential);
            }

            double lowMean = Mean(1, 0, out int lowCount);
            double highMean = Mean(5, 5, out int highCount);
            Assert.That(highCount, Is.GreaterThan(lowCount));
            Assert.That(highMean, Is.GreaterThan(lowMean));
        }

        [Test]
        public void SignProspect_AddsAYouthContractToTheReserve_UntilTheCap()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 5, 5);
            s.StartRecruitTrip(r.Id, "cordoba", 12);
            RunUntilReport(s, 12);
            RecruitProspect first = s.Prospects.First();
            int id = first.Player.Id;
            Assert.That(s.SignProspect(id), Is.EqualTo(RecruitResult.Done));
            Assert.That(s.IsInReserve(id), Is.True);
            Assert.That(s.OriginOf(id), Is.EqualTo("cordoba"));
            Assert.That(s.Data.Players[id].Contract.WeeklyWage, Is.GreaterThan(0));
            Assert.That(s.Prospects.Any(p => p.Player.Id == id), Is.False);
            Assert.That(s.SignProspect(id), Is.EqualTo(RecruitResult.NotFound));

            while (s.ReserveSquad(s.Data.UserClubId).Count < s.Data.Players.Count && s.Prospects.Count > 0 && s.ReserveSquad(s.Data.UserClubId).Count < 24)
            {
                Assert.That(s.SignProspect(s.Prospects.First().Player.Id), Is.EqualTo(RecruitResult.Done));
            }

            if (s.ReserveSquad(s.Data.UserClubId).Count >= 24 && s.Prospects.Count > 0)
            {
                Assert.That(s.SignProspect(s.Prospects.First().Player.Id), Is.EqualTo(RecruitResult.ReserveFull));
            }
        }

        [Test]
        public void Prospects_ExpireIfNotSigned()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 3, 3);
            s.StartRecruitTrip(r.Id, "chaco", 3);
            RunUntilReport(s, 3);
            Assert.That(s.Prospects, Is.Not.Empty);
            Weeks(s, s.Recruiting.ProspectValidDays / 7 + 2);

            Assert.That(s.Prospects, Is.Empty);
        }

        [Test]
        public void FifteenYearOlds_CannotBePromotedButSixteenCan()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 5, 5);
            s.StartRecruitTrip(r.Id, "santa_fe", 12);
            RunUntilReport(s, 12);
            RecruitProspect kid = s.Prospects.OrderBy(p => p.Player.BirthDate).Last();
            kid.Player.BirthDate = s.Data.Today.AddYears(-15).AddDays(-20);
            s.SignProspect(kid.Player.Id);
            Assert.That(s.CanPromote(kid.Player.Id), Is.EqualTo(SquadMove.TooYoung));
            kid.Player.BirthDate = s.Data.Today.AddYears(-16).AddDays(-20);
            Assert.That(s.CanPromote(kid.Player.Id), Is.EqualTo(SquadMove.Done));
        }

        private static Player ReservePlayerAged18(CareerSession s)
        {
            Player p = s.ReserveSquad(s.Data.UserClubId).FirstOrDefault();
            if (p == null)
            {
                Rich(s);
                Recruiter r = Hire(s, 5, 5);
                s.StartRecruitTrip(r.Id, "jujuy", 12);
                RunUntilReport(s, 12);
                s.SignProspect(s.Prospects.First().Player.Id);
                p = s.ReserveSquad(s.Data.UserClubId).First();
            }

            p.BirthDate = s.Data.Today.AddYears(-18).AddDays(-3);
            return p;
        }

        [Test]
        public void At18_AReservePlayerEventuallyAsksToLeave_AndCanBeOfferedAContractOrLetGo()
        {
            CareerSession s = New();
            Player p = ReservePlayerAged18(s);
            s.Recruiting.LeaveRequestChance = s.Recruiting.LeaveChanceMax = 1f; // la frecuencia se prueba aparte: aquí interesa qué pasa con el pedido
            for (int i = 0; i < 60 && s.LeaveRequests.All(l => l.PlayerId != p.Id); i++)
            {
                Weeks(s, 1);
            }

            Assert.That(s.LeaveRequests.Any(l => l.PlayerId == p.Id), Is.True);
            Assert.That(s.LeaveRequests.Count, Is.LessThanOrEqualTo(s.Recruiting.MaxOpenLeaveRequests));
            Assert.That(s.LetYouthGo(p.Id), Is.EqualTo(RecruitResult.Done));
            Assert.That(s.LeaveRequests.Any(l => l.PlayerId == p.Id), Is.False);
            Assert.That(s.FullRoster(s.Data.UserClubId).Contains(p), Is.EqualTo(s.AgreedDealOf(p.Id) != null), "se va en el momento, o cuando abra el libro de pases si ficha por otro club");
        }

        [Test]
        public void OfferContract_EitherPromotesOrReleases()
        {
            CareerSession s = New();
            Player p = ReservePlayerAged18(s);
            s.Recruiting.LeaveRequestChance = s.Recruiting.LeaveChanceMax = 1f; // la frecuencia se prueba aparte: aquí interesa qué pasa con el pedido
            for (int i = 0; i < 60 && s.LeaveRequests.All(l => l.PlayerId != p.Id); i++)
            {
                Weeks(s, 1);
            }

            Assert.That(s.LeaveRequests.Any(l => l.PlayerId == p.Id), Is.True);
            RecruitResult result = s.OfferProfessionalContract(p.Id);
            Assert.That(result, Is.EqualTo(RecruitResult.Accepted).Or.EqualTo(RecruitResult.Refused));
            if (result == RecruitResult.Accepted)
            {
                Assert.That(s.IsInReserve(p.Id), Is.False);
                Assert.That(s.FullRoster(s.Data.UserClubId).Contains(p), Is.True);
            }
            else
            {
                Assert.That(s.FullRoster(s.Data.UserClubId).Contains(p), Is.False);
            }

            Assert.That(s.OfferProfessionalContract(p.Id), Is.EqualTo(RecruitResult.NotFound));
        }

        [Test]
        public void LeaveChance_DropsWithMoraleMinutesAndReputation_AndStaysWithinLimits()
        {
            CareerSession s = New();
            Player p = ReservePlayerAged18(s);
            PlayerCondition c = s.Data.Conditions[p.Id];
            ClubFinances club = s.Data.Finances[s.Data.UserClubId];
            c.Morale = 50f;
            c.SeasonMinutes = 0f;
            club.Reputation = 50;
            float normal = s.LeaveChance(p);
            Assert.That(normal, Is.EqualTo(s.Recruiting.LeaveRequestChance).Within(1e-5f));
            c.Morale = 80f;
            Assert.That(s.LeaveChance(p), Is.LessThan(normal), "contento");
            c.Morale = 20f;
            Assert.That(s.LeaveChance(p), Is.GreaterThan(normal), "descontento");
            c.Morale = 50f;
            c.SeasonMinutes = 900f;
            Assert.That(s.LeaveChance(p), Is.LessThan(normal), "con minutos en primera");
            c.SeasonMinutes = 0f;
            club.Reputation = 80;
            Assert.That(s.LeaveChance(p), Is.LessThan(normal), "club grande");
            club.Reputation = 1;
            c.Morale = 0f;
            Assert.That(s.LeaveChance(p), Is.InRange(normal, s.Recruiting.LeaveChanceMax));
        }

        [Test]
        public void VisiblePotentialRange_AlwaysContainsTheRealPotential_WithoutBeingExact()
        {
            CareerSession s = New();
            foreach (Player p in s.ReserveSquad(s.Data.UserClubId))
            {
                (int low, int high) = s.VisiblePotentialRange(p);
                Assert.That((int)System.Math.Round(Football.Core.MatchCore.RosterFactory.ShownPotential(p)), Is.InRange(low, high));
                Assert.That(high, Is.GreaterThan(low));
            }
        }

        [Test]
        public void SortedProspects_FollowsTheReportAndKeepsEveryone()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 5, 2);
            s.StartRecruitTrip(r.Id, "salta", 12);
            Assert.That(s.TripOf(r.Id).Province, Is.EqualTo("salta"));
            RunUntilReport(s, 12);
            Assert.That(s.TripOf(r.Id), Is.Null);
            Assert.That(s.SortedProspects(ProspectSort.Potential).Select(p => p.PotentialLow + p.PotentialHigh), Is.Ordered.Descending);
            Assert.That(s.SortedProspects(ProspectSort.Rating).Select(p => p.EstimatedOverall), Is.Ordered.Descending);
            Assert.That(s.SortedProspects(ProspectSort.Age).Select(p => p.Player.BirthDate), Is.Ordered.Descending);
            Assert.That(s.SortedProspects(ProspectSort.Position).Select(p => (int)p.Player.Position), Is.Ordered);
            Assert.That(s.SortedProspects(ProspectSort.Expiry).Select(p => p.ValidUntil), Is.Ordered);
            foreach (ProspectSort sort in Enum.GetValues(typeof(ProspectSort)))
            {
                Assert.That(s.SortedProspects(sort), Is.EquivalentTo(s.Prospects));
            }
        }

        [Test]
        public void ATripWithAPosition_BringsFewerCandidatesButMostlyOfThatPosition()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 5, 3);
            int general = s.ExpectedCandidates(r, 12, "salta", null), focused = s.ExpectedCandidates(r, 12, "salta", Position.Striker);
            Assert.That(focused, Is.LessThan(general));
            s.StartRecruitTrip(r.Id, "salta", 12, Position.Striker);
            RunUntilReport(s, 12);
            Assert.That(s.Prospects.Count, Is.EqualTo(focused));
            Assert.That(s.Prospects.Count(p => p.Player.Position == Position.Striker), Is.GreaterThanOrEqualTo(s.FocusedCandidates(focused)));
        }

        [Test]
        public void InTheHomeProvince_TheRecruiterBringsMoreAndBetterCandidates()
        {
            double Mean(string home, out int count)
            {
                CareerSession s = New();
                Rich(s);
                Recruiter r = Hire(s, 3, 3);
                r.Home = home;
                s.StartRecruitTrip(r.Id, "salta", 12);
                RunUntilReport(s, 12);
                count = s.Prospects.Count;
                return s.Prospects.Take(12).Average(p => p.Player.Potential);
            }

            double away = Mean("chubut", out int awayCount), home = Mean("salta", out int homeCount);
            Assert.That(homeCount, Is.GreaterThan(awayCount));
            Assert.That(home, Is.GreaterThan(away));
        }

        [Test]
        public void Travelling_GivesExperienceStars_UpToFive()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 4, 3);
            long wage = s.RecruiterWage(r);
            s.StartRecruitTrip(r.Id, "salta", 12);
            RunUntilReport(s, 12);
            Assert.That(r.Experience, Is.EqualTo(4), "12 meses no alcanzan");
            s.StartRecruitTrip(r.Id, "salta", 6);
            RunUntilReport(s, 6);
            Assert.That(r.Experience, Is.EqualTo(5));
            Assert.That(s.RecruiterWage(r), Is.GreaterThan(wage));
            for (int i = 0; i < 2; i++)
            {
                s.StartRecruitTrip(r.Id, "salta", 12);
                RunUntilReport(s, 12);
            }

            Assert.That(r.Experience, Is.EqualTo(5));
        }

        [Test]
        public void RivalClubs_TakeGoodCandidatesAfterTheGraceDays_ButNeverWeakOnes()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 5, 4);
            s.StartRecruitTrip(r.Id, "salta", 12);
            while (s.Prospects.Count == 0)
            {
                Weeks(s, 1);
            }

            List<RecruitProspect> all = s.Prospects;
            Assert.That(all.All(p => s.RivalChance(p) == 0f), Is.True, "días de gracia");
            RecruitProspect star = all[0], weak = all[1];
            star.PotentialLow = 85;
            star.PotentialHigh = 93;
            weak.PotentialLow = 45;
            weak.PotentialHigh = 53;
            Assert.That(s.InterestIn(star), Is.EqualTo(RivalInterest.High));
            Assert.That(s.InterestIn(weak), Is.EqualTo(RivalInterest.None));
            s.Recruiting.RivalChanceMax = s.Recruiting.RivalChancePerPoint = 1f;
            Weeks(s, 3);
            Assert.That(s.Prospects, Has.No.Member(star));
            Assert.That(s.Prospects, Has.Member(weak));
            Assert.That(star.Player.ClubId, Is.Not.Null.And.Not.EqualTo(s.Data.UserClubId));
            Assert.That(s.IsInReserve(star.Player.Id), Is.True, "sigue su carrera en la reserva del otro club");
            Assert.That(s.SignProspect(star.Player.Id), Is.EqualTo(RecruitResult.NotFound));
            Assert.That(s.Inbox.Chronological.Any(n => n.Key == "news.recruit_rival"), Is.True);
        }

        [Test]
        public void AYoungsterWhoLeaves_JoinsAnotherClubThatPaysCompensation_OrIsFreeIfNobodyCan()
        {
            foreach (bool rich in new[] { true, false })
            {
                CareerSession s = New();
                Player p = ReservePlayerAged18(s);
                p.JoinedOn = s.Data.Today.AddYears(-2).AddDays(-20);
                s.Recruiting.LeaveRequestChance = s.Recruiting.LeaveChanceMax = 1f;
                for (int i = 0; i < 60 && s.LeaveRequests.All(l => l.PlayerId != p.Id); i++)
                {
                    Weeks(s, 1);
                }

                foreach (ClubFinances f in s.Data.Finances.Values)
                {
                    f.Cash = rich ? 50_000_000_000L : 0L;
                }

                long fee = s.YouthCompensation(p), total = s.Data.Finances.Values.Sum(f => f.Cash);
                Assert.That(fee, Is.GreaterThanOrEqualTo(2 * s.Recruiting.CompensationPerYear));
                ClubFinances mine = s.Data.Finances[s.Data.UserClubId];
                long before = mine.Cash;
                Assert.That(s.LetYouthGo(p.Id), Is.EqualTo(RecruitResult.Done));
                Assert.That(mine.Cash - before, Is.EqualTo(rich ? fee : 0L));
                Assert.That(s.Data.Finances.Values.Sum(f => f.Cash), Is.EqualTo(total), "el dinero solo cambia de manos");
                Assert.That(p.ClubId.HasValue, Is.EqualTo(rich));
                Assert.That(p.ClubId, Is.Not.EqualTo(s.Data.UserClubId));
            }
        }

        [Test]
        public void SavesFromBeforeHomesAndPositions_StillLoad()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 4, 2);
            s.StartRecruitTrip(r.Id, "salta", 6, Position.Striker);
            s.SyncData();
            string Old(string key) => string.Join(";", s.Data.Ops.Blobs[key].Split(';').Select(x => string.Join("|", x.Split('|').Take(5))));
            s.Data.Ops.Blobs["recruiters"] = Old("recruiters");
            s.Data.Ops.Blobs["rtrips"] = Old("rtrips");
            s.TestLoadPending();
            Assert.That(s.HiredRecruiters.Single().Name, Is.EqualTo(r.Name));
            Assert.That(s.Recruiting.ProvinceKeys, Has.Member(s.HiredRecruiters.Single().Home));
            Assert.That(s.ActiveTrips.Single().Focus, Is.Null);
        }

        [Test]
        public void Recruiting_IsDeterministic_ForTheSameSeed()
        {
            string Snapshot()
            {
                CareerSession s = New();
                Rich(s);
                Recruiter r = Hire(s, 3, 3);
                s.StartRecruitTrip(r.Id, "mendoza", 6);
                RunUntilReport(s, 6);
                return string.Join(";", s.Prospects.Select(p => p.Player.Id + ":" + p.Player.FirstName + p.Player.LastName + ":" + p.PotentialLow + "-" + p.PotentialHigh));
            }

            Assert.That(Snapshot(), Is.EqualTo(Snapshot()));
        }

        [Test]
        public void TheRecruitingState_SurvivesSaveAndLoad()
        {
            CareerSession s = New();
            Rich(s);
            Recruiter r = Hire(s, 4, 2);
            s.StartRecruitTrip(r.Id, "misiones", 3);
            RunUntilReport(s, 3);
            Recruiter r2 = s.AvailableRecruiters.First();
            s.HireRecruiter(r2.Id);
            s.StartRecruitTrip(r2.Id, "formosa", 9, Position.Striker);
            s.SignProspect(s.Prospects.First().Player.Id);
            s.SyncData();
            var buffer = new System.IO.MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            var t = new CareerSession(CareerFile.Read(buffer), new CareerConfigs());
            Assert.That(t.HiredRecruiters.Select(x => x.Id + x.Name + x.Experience + x.Opinion), Is.EqualTo(s.HiredRecruiters.Select(x => x.Id + x.Name + x.Experience + x.Opinion)));
            Assert.That(t.ActiveTrips.Select(x => x.Province + x.End + x.Focus), Is.EqualTo(s.ActiveTrips.Select(x => x.Province + x.End + x.Focus)));
            Assert.That(t.HiredRecruiters.Select(x => x.Home + x.MonthsTravelled), Is.EqualTo(s.HiredRecruiters.Select(x => x.Home + x.MonthsTravelled)));
            Assert.That(t.Prospects.Select(x => x.Player.Id + "" + x.PotentialLow + x.PotentialHigh), Is.EqualTo(s.Prospects.Select(x => x.Player.Id + "" + x.PotentialLow + x.PotentialHigh)));
            Assert.That(t.OriginOf(s.ReserveSquad(s.Data.UserClubId).Last().Id), Is.EqualTo(s.OriginOf(s.ReserveSquad(s.Data.UserClubId).Last().Id)));
        }
    }
}
