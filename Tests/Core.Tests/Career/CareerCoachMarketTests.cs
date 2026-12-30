using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Persistence;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Mercado de técnicos: contrato y sueldo del DT, clubes sin técnico, ofertas, renuncia y carrera sin club.</summary>
    public class CareerCoachMarketTests
    {
        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            return new CareerSession(CareerFile.Read(file), s.Config);
        }

        /// <summary>Avanza un día resolviendo solo lo que lo frena (partidos, eventos y despidos).</summary>
        private static DayOutcome Day(CareerSession s)
        {
            if (s.PendingUserFixture != null)
            {
                s.SimulateUserMatch();
            }

            if (s.PendingEvent != null)
            {
                s.Events.AutoResolve();
            }

            if (s.Data.Manager.Sacked)
            {
                s.StayWithoutClub();
            }

            return s.AdvanceDay();
        }

        private static float Reputation(CareerSession s, int clubId) => s.Data.Finances[clubId].Reputation;

        // Un club de la computadora con cierta reputación respecto del usuario queda sin técnico y decide hoy.
        private static Club MakeVacant(CareerSession s, Func<Club, bool> which)
        {
            Club club = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId && which(c));
            Club other = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId && c.Id != club.Id);
            int id = s.Data.Fixtures.Max(f => f.Id) + 1;
            foreach (Fixture f in s.Data.Fixtures.Where(f => f.IsPlayed).ToList())
            {
                s.Data.Fixtures.Remove(f);
            }

            for (int i = 0; i < 6; i++)
            {
                s.Data.Fixtures.Add(new Fixture { Id = id++, HomeClubId = club.Id, AwayClubId = other.Id, Date = s.Data.Today.AddDays(-30 + i), HomeGoals = 0, AwayGoals = 2, CompetitionId = 1 });
            }

            s.Config.Career.AiWorld.SackChance = 1f;
            s.TestAiManagersMonth();
            CoachVacancy v = s.VacancyOf(club.Id);
            Assert.That(v, Is.Not.Null, "el club echó a su técnico");
            v.CallOn = s.Data.Today;
            return club;
        }

        [Test]
        public void TheUserHasAContract_AndTheClubDoesNotPayAnotherManager()
        {
            CareerSession s = CareerSessionTests.NewCareer(500);
            Assert.That(s.HasClub, Is.True);
            Assert.That(s.MyContract.WeeklyWage, Is.GreaterThan(0));
            Assert.That(s.MyContract.EndSeason, Is.GreaterThanOrEqualTo(s.Data.Season));
            Assert.That(s.MyContract.WeeklyWage, Is.LessThan(s.WeeklyWages(s.Data.UserClubId) / 5), "un sueldo en proporción al club");
            Assert.That(s.Data.Staff.Any(x => x.ClubId == s.Data.UserClubId && x.Role == StaffRole.Manager), Is.False);
            List<string> names = s.Data.Staff.Where(x => x.Role == StaffRole.Manager).Select(x => x.Name).ToList();
            Assert.That(names.Distinct().Count(), Is.EqualTo(names.Count), "no hay dos técnicos con el mismo nombre");
            Assert.That(s.Vacancies, Is.Not.Empty, "el mercado ya está en marcha");
            Assert.That(s.LeaguePlace(s.Data.UserClubId), Is.Zero, "todavía no se jugó nada");

            long before = s.MyContract.Earned, cash = s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget;
            for (int i = 0; i < 7; i++)
            {
                Day(s);
            }

            Assert.That(s.MyContract.Earned, Is.EqualTo(before + s.MyContract.WeeklyWage), "cobra cada semana");
            Assert.That(s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget, Is.EqualTo(cash), "sin tocar el presupuesto del plantel");
        }

        [Test]
        public void BiggerClubsPayMore()
        {
            CareerSession s = CareerSessionTests.NewCareer(501);
            List<Club> byName = s.Data.Clubs.OrderByDescending(c => Reputation(s, c.Id)).ToList();
            Assert.That(byName.Take(5).Average(c => s.WageAt(c.Id)), Is.GreaterThan(1.5 * byName.Skip(byName.Count - 5).Average(c => s.WageAt(c.Id))));
        }

        [Test]
        public void Resigning_LeavesTheManagerFree_TheOldClubKeepsPlaying_AndAnOfferArrives()
        {
            CareerSession s = CareerSessionTests.NewCareer(502);
            int old = s.Data.UserClubId;
            float reputation = s.Data.Manager.Reputation;
            Assert.That(s.Resign(), Is.True);
            Assert.That(s.HasClub, Is.False);
            Assert.That(s.LastClub.Id, Is.EqualTo(old));
            Assert.That(s.Data.Manager.Reputation, Is.LessThan(reputation), "irse con contrato vigente cuesta reputación");
            Assert.That(s.MyContract.WeeklyWage, Is.Zero);
            Assert.That(s.VacancyOf(old), Is.Not.Null, "su club sale a buscar técnico");
            Assert.That(s.Resign(), Is.False, "ya no hay de dónde irse");

            SimulationSummary wait = s.WaitForOffer(60);
            Assert.That(wait.Stop, Is.EqualTo(SimulationStop.JobOffer));
            Assert.That(wait.Days, Is.LessThanOrEqualTo(s.Config.Career.Jobs.Market.WaitMaxDays + 1), "tarde o temprano un club sin técnico llama");
            JobOffer offer = s.JobOffers.Single();
            Assert.That(offer.ClubId, Is.Not.EqualTo(old));
            Assert.That(offer.Reason, Is.EqualTo(JobOfferReason.Vacancy));
            Assert.That(offer.WeeklyWage, Is.GreaterThan(0));
            Assert.That(s.VacancyOf(offer.ClubId), Is.Not.Null, "la oferta es de un club sin técnico");
            Assert.That(s.Matters().Single().Kind, Is.EqualTo(MatterKind.JobOffers));

            for (int i = 0; i < 40; i++)
            {
                Day(s);
            }

            Assert.That(s.Data.Fixtures.Where(f => f.Date <= s.Data.Today && Plays(f, old)).All(f => f.IsPlayed), Is.True, "los partidos del club que dejó se juegan");
            Assert.That(s.Data.Staff.Count(x => x.ClubId == old && x.Role == StaffRole.Manager) + (s.VacancyOf(old) == null ? 0 : 1), Is.EqualTo(1));
        }

        private static bool Plays(Fixture f, int clubId) => f.HomeClubId == clubId || f.AwayClubId == clubId;

        [Test]
        public void ResigningOnMatchDay_TheMatchIsPlayedWithoutHim()
        {
            CareerSession s = CareerSessionTests.NewCareer(503);
            while (s.PendingUserFixture == null)
            {
                Assert.That(s.AdvanceDay(), Is.Not.EqualTo(DayOutcome.ManagerSacked));
                if (s.PendingEvent != null)
                {
                    s.Events.AutoResolve();
                }
            }

            Fixture today = s.PendingUserFixture;
            Assert.That(s.Resign(), Is.True);
            Assert.That(s.PendingUserFixture, Is.Null);
            Assert.That(s.Data.Fixtures.Single(f => f.Id == today.Id).IsPlayed, Is.True);
        }

        [Test]
        public void AcceptingAnOffer_ChangesClubAndSalary_AndBothClubsSortOutTheirManagers()
        {
            CareerSession s = CareerSessionTests.NewCareer(504);
            s.Config.Career.Jobs.Market.EmployedChance = 1f;
            s.Config.Career.Jobs.Market.SettledDays = 0;
            s.Data.Manager.Reputation = 95f;
            int old = s.Data.UserClubId;
            float mine = Reputation(s, old);
            Club bigger = MakeVacant(s, c => Reputation(s, c.Id) > mine);
            s.TestCoachMarketDay();
            JobOffer offer = s.JobOffers.Single(o => o.ClubId == bigger.Id);
            Assert.That(offer.Reason, Is.EqualTo(JobOfferReason.Poached), "un club más grande");
            Assert.That(s.IsBetterClub(offer), Is.True);
            Assert.That(offer.WeeklyWage, Is.GreaterThanOrEqualTo(s.MyContract.WeeklyWage), "nunca ofrece menos de lo que ya cobra");
            Assert.That(offer.Expires, Is.GreaterThan(s.Data.Today));

            long wage = offer.WeeklyWage;
            Assert.That(s.AcceptJob(bigger.Id), Is.True);
            Assert.That(s.Data.UserClubId, Is.EqualTo(bigger.Id));
            Assert.That(s.MyContract.WeeklyWage, Is.EqualTo(wage));
            Assert.That(s.MyContract.End, Is.EqualTo(offer.End));
            Assert.That(s.VacancyOf(bigger.Id), Is.Null);
            Assert.That(s.VacancyOf(old), Is.Not.Null, "el club anterior queda sin técnico");
            Assert.That(s.Data.SeasonStartCash, Is.EqualTo(s.Data.Finances[bigger.Id].Cash), "la caja se mide desde que llega");
            for (int i = 0; i < 35; i++)
            {
                Day(s);
            }

            Assert.That(s.Data.Staff.Count(x => x.ClubId == old && x.Role == StaffRole.Manager), Is.EqualTo(1), "y contrata a otro");
        }

        [Test]
        public void ASmallerClub_OnlyTemptsWithABetterSalary()
        {
            CareerSession s = CareerSessionTests.NewCareer(505);
            s.Config.Career.Jobs.Market.EmployedChance = 1f;
            s.Config.Career.Jobs.Market.SettledDays = 0;
            float mine = Reputation(s, s.Data.UserClubId);
            Club smaller = MakeVacant(s, c => Reputation(s, c.Id) < mine && Reputation(s, c.Id) > mine - 15f);
            s.TestCoachMarketDay();
            JobOffer offer = s.JobOffers.Single(o => o.ClubId == smaller.Id);
            Assert.That(offer.Reason, Is.EqualTo(JobOfferReason.BetterPay));
            Assert.That(s.IsBetterClub(offer), Is.False);
            Assert.That(s.IsBetterPay(offer), Is.True);
            Assert.That(offer.WeeklyWage, Is.GreaterThan(s.MyContract.WeeklyWage));

            s.DeclineJob(smaller.Id);
            s.MyContract.WeeklyWage *= 50; // ya cobra más de lo que ese club puede pagar
            Club another = MakeVacant(s, c => c.Id != smaller.Id && Reputation(s, c.Id) < mine && Reputation(s, c.Id) > mine - 15f);
            s.TestCoachMarketDay();
            Assert.That(s.JobOffers.Any(o => o.ClubId == another.Id), Is.False);
        }

        [Test]
        public void DecliningAnOffer_TheClubHiresSomeoneElse_AndDoesNotInsist()
        {
            CareerSession s = CareerSessionTests.NewCareer(506);
            s.Resign();
            s.WaitForOffer(60);
            int club = s.JobOffers[0].ClubId;
            Assert.That(s.DeclineJob(club), Is.True);
            Assert.That(s.DeclineJob(club), Is.False);
            Assert.That(s.JobOffers.Any(o => o.ClubId == club), Is.False);
            for (int i = 0; i < 8; i++)
            {
                Day(s);
                Assert.That(s.JobOffers.Any(o => o.ClubId == club), Is.False);
            }

            Assert.That(s.Data.Staff.Any(x => x.ClubId == club && x.Role == StaffRole.Manager), Is.True);
        }

        [Test]
        public void AnUnansweredOffer_Expires()
        {
            CareerSession s = CareerSessionTests.NewCareer(507);
            s.Resign();
            s.WaitForOffer(60);
            JobOffer offer = s.JobOffers[0];
            while (s.Data.Today < offer.Expires)
            {
                Day(s);
            }

            Assert.That(s.JobOffers.Contains(offer), Is.False);
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.job_offer_gone"), Is.True);
        }

        [Test]
        public void AskingForMore_WorksOncePerOffer_AndNeverMakesItWorse()
        {
            int better = 0;
            for (int seed = 510; seed < 522; seed++)
            {
                CareerSession s = CareerSessionTests.NewCareer(seed);
                s.Resign();
                s.WaitForOffer(60);
                JobOffer offer = s.JobOffers[0];
                long before = offer.WeeklyWage;
                bool accepted = s.AskForMore(offer.ClubId);
                Assert.That(offer.WeeklyWage, accepted ? Is.GreaterThan(before) : Is.EqualTo(before));
                Assert.That(s.AskForMore(offer.ClubId), Is.False, "una sola vez");
                Assert.That(s.JobOffers.Contains(offer), Is.True, "la oferta sigue en pie");
                better += accepted ? 1 : 0;
            }

            Assert.That(better, Is.InRange(2, 11), "ni siempre ni nunca");
        }

        [Test]
        public void Applying_IsAnsweredInAFewDays_AndOnlyWithinReach()
        {
            CareerSession s = CareerSessionTests.NewCareer(508);
            s.Resign();
            s.Config.Career.Jobs.Market.AppliedChance = 1f;
            Club club = MakeVacant(s, c => c.Id != s.LastClub.Id && s.OutlookOf(c.Id) == ApplyOutlook.Good);
            s.VacancyOf(club.Id).CallOn = s.Data.Today.AddDays(30);
            Assert.That(s.ApplyForJob(club.Id), Is.True);
            Assert.That(s.ApplyForJob(club.Id), Is.False, "una sola postulación por club");
            for (int i = 0; i < s.Config.Career.Jobs.Market.ApplyDays[1]; i++)
            {
                Day(s);
            }

            Assert.That(s.JobOffers.Any(o => o.ClubId == club.Id), Is.True);

            s.Config.Career.Jobs.Market.AppliedChance = 0f;
            Club second = MakeVacant(s, c => c.Id != s.LastClub.Id && c.Id != club.Id && s.VacancyOf(c.Id) == null && s.OutlookOf(c.Id) == ApplyOutlook.Good);
            s.ApplyForJob(second.Id);
            for (int i = 0; i < s.Config.Career.Jobs.Market.ApplyDays[1]; i++)
            {
                Day(s);
            }

            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.job_refused"), Is.True, "contesta también cuando no lo elige");
            Assert.That(s.CanApply(second.Id), Is.False);

            s.Data.Manager.Reputation = 5f;
            s.Data.Finances[s.LastClub.Id].Reputation = 5;
            Club giant = MakeVacant(s, c => s.VacancyOf(c.Id) == null && s.OutlookOf(c.Id) == ApplyOutlook.OutOfReach);
            Assert.That(s.ApplyForJob(giant.Id), Is.False);
        }

        [Test]
        public void ASackedManager_IsPaidOff_AndCanGoOnWithoutAClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(42);
            long earned = s.MyContract.Earned;
            s.Data.Manager.Popularity = 0f;
            while (!s.Data.Manager.Sacked)
            {
                s.Data.Manager.Popularity = 0f;
                s.AdvanceDay();
                if (s.PendingUserFixture != null)
                {
                    s.SimulateUserMatch();
                }
            }

            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.dt_severance"), Is.True);
            Assert.That(s.MyContract.Earned, Is.GreaterThan(earned));
            int offers = s.JobOffers.Count;
            Assert.That(offers, Is.GreaterThan(0));
            Assert.That(s.StayWithoutClub(), Is.True);
            Assert.That(s.Data.Manager.Sacked, Is.False);
            Assert.That(s.HasClub, Is.False);
            Assert.That(s.JobOffers, Has.Count.EqualTo(offers), "las ofertas que le llegaron siguen un tiempo");
            Assert.That(s.JobOffers.All(o => o.Expires > s.Data.Today), Is.True);
            Assert.That(s.AdvanceDay(), Is.Not.EqualTo(DayOutcome.ManagerSacked), "el tiempo sigue");
        }

        [Test]
        public void ACareerWithoutAClub_IsSavedAndGoesOnTheSame()
        {
            CareerSession s = CareerSessionTests.NewCareer(509);
            s.Resign();
            for (int i = 0; i < 12; i++)
            {
                Day(s);
            }

            CareerSession copy = Reload(s);
            Assert.That(copy.HasClub, Is.False);
            Assert.That(copy.LastClub.Id, Is.EqualTo(s.LastClub.Id));
            Assert.That(copy.DaysWithoutClub, Is.EqualTo(12));
            Assert.That(Describe(copy), Is.EqualTo(Describe(s)));
            for (int i = 0; i < 40; i++)
            {
                Day(s);
                Day(copy);
            }

            Assert.That(Describe(copy), Is.EqualTo(Describe(s)), "la partida cargada sigue igual que la original");

            s.SyncData();
            using (var db = new SqliteConnection("Data Source=:memory:"))
            {
                db.Open();
                SqliteConnectionSetup.Apply(db);
                Migrator.Default.MigrateToLatest(db);
                var repo = new SqlCareerRepository(db);
                repo.Save(s.Data);
                Assert.That(Describe(new CareerSession(repo.Load(), s.Config)), Is.EqualTo(Describe(s)), "también en la base de datos");
            }
        }

        private static string Describe(CareerSession s) => string.Join("/", s.Data.Today.ToString("yyyyMMdd"), s.HasClub, s.MyContract.Earned, s.MyContract.End.Ticks, s.DemandNow.ToText(), s.MyContract.Demand.ToText(), s.MyContract.Leaving, s.Proposal == null ? string.Empty : s.Proposal.End.Ticks + s.Proposal.Demand.ToText(),
            string.Join(",", s.JobOffers.Select(o => o.ClubId + ":" + o.WeeklyWage + ":" + o.End.Ticks + ":" + o.Demand.ToText() + ":" + o.Expires.Ticks + ":" + o.Reason + o.Asked)),
            string.Join(",", s.Vacancies.Select(v => v.ClubId + ":" + v.Previous + ":" + v.CallOn.Ticks + ":" + v.Until.Ticks + v.Called + v.Applied + v.Closed)));

        [Test]
        public void SavingWithNoVacancies_DoesNotInventThemWhenLoading()
        {
            CareerSession s = CareerSessionTests.NewCareer(514);
            for (int i = 0; i < 25; i++)
            {
                Day(s);
            }

            s.Config.Career.Jobs.Market.LureChance = 0f; // sin cadenas: contratan de los que están libres
            foreach (CoachVacancy v in s.Vacancies)
            {
                v.Until = s.Data.Today;
                v.Called = true;
            }

            s.TestCoachMarketDay();
            Assert.That(s.Vacancies, Is.Empty, "todos contrataron");
            Assert.That(Reload(s).Vacancies, Is.Empty);
        }

        [Test]
        public void OffersSavedBeforeTheyHadASalary_StillLoad()
        {
            CareerSession s = CareerSessionTests.NewCareer(511);
            int club = s.Data.Clubs.First(c => c.Id != s.Data.UserClubId).Id;
            s.SyncData();
            s.Data.Ops.Blobs["joboffers"] = club + "|1";
            foreach (string key in new[] { "dtcontract", "dtvacancies", "dtfree", "dtlast" })
            {
                s.Data.Ops.Blobs.Remove(key);
            }

            var old = new CareerSession(s.Data, s.Config);
            Assert.That(old.HasClub, Is.True);
            Assert.That(old.MyContract.WeeklyWage, Is.GreaterThan(0), "las carreras de antes reciben su contrato");
            JobOffer offer = old.JobOffers.Single();
            Assert.That(offer.WeeklyWage, Is.GreaterThan(0));
            Assert.That(offer.Reason, Is.EqualTo(JobOfferReason.Poached));
            Assert.That(old.AcceptJob(club), Is.True);
        }

        [Test]
        public void ASeasonCanEnd_WithoutAClub()
        {
            CareerSession s = CareerSessionTests.NewCareer(512);
            s.Resign();
            int season = s.Data.Season, guard = 0;
            while (s.Data.Season == season && guard++ < 500)
            {
                Day(s);
                s.DeclineJobOffers();
            }

            Assert.That(s.Data.Season, Is.EqualTo(season + 1));
            Assert.That(s.HasClub, Is.False);
            Assert.That(s.Sponsors.NeedsChoice, Is.False);
            for (int i = 0; i < 20; i++)
            {
                Day(s);
            }
        }

        [Test]
        public void AContractThatRunsOut_IsRenewed()
        {
            CareerSession s = CareerSessionTests.NewCareer(513);
            s.MyContract.End = new DateTime(s.Data.Season, 12, 31);
            long wage = s.MyContract.WeeklyWage;
            int season = s.Data.Season, guard = 0;
            s.Config.Career.Board.FireThreshold = -1f;
            while (s.Proposal?.Reason != JobOfferReason.Renewal && guard++ < 500)
            {
                s.Data.Manager.Popularity = 90f;
                Day(s);
            }

            Assert.That(s.Proposal.Reason, Is.EqualTo(JobOfferReason.Renewal), "la directiva propone y el DT decide");
            Assert.That(s.SignProposal(), Is.True);
            Assert.That(s.MyContract.EndSeason, Is.GreaterThan(season));
            Assert.That(s.MyContract.WeeklyWage, Is.GreaterThan(wage), "con la directiva conforme, con aumento");
        }

        [Test]
        public void TheEndOfATournamentPlayedWithTheOldClub_IsNotShownAtTheNewOne()
        {
            CareerSession s = CareerSessionTests.NewCareer(500);
            for (int i = 0; i < 300 && !s.HasCeremony; i++)
            {
                Day(s);
            }

            Assert.That(s.HasClub && s.HasCeremony, Is.True, "terminó un torneo dirigiendo al primer club y el cartel espera");
            Assert.That(s.Resign(), Is.True);
            Assert.That(s.HasCeremony, Is.False, "el puesto del club anterior no se presenta como propio en el nuevo");
            Assert.That(Reload(s).HasCeremony, Is.False);
        }

        [Test]
        public void ComingAndGoingForTwoSeasons_NothingBreaks([Values(601, 602, 603)] int seed)
        {
            CareerSession s = CareerSessionTests.NewCareer(seed);
            var rng = new Random(seed); // solo decide qué toca la prueba
            DateTime end = s.Data.Today.AddYears(2);
            int jobs = 0;
            while (s.Data.Today < end)
            {
                Day(s);
                if (s.PendingEvent != null)
                {
                    s.Events.AutoResolve();
                }

                double roll = rng.NextDouble();
                if (roll < 0.03 && s.CanResign)
                {
                    Assert.That(s.Resign(), Is.True);
                }
                else if (roll < 0.25 && s.JobOffers.Count > 0)
                {
                    int club = s.JobOffers[rng.Next(s.JobOffers.Count)].ClubId;
                    s.AskForMore(club);
                    if (rng.Next(3) == 0)
                    {
                        s.DeclineJob(club);
                    }
                    else
                    {
                        Assert.That(s.AcceptJob(club), Is.True);
                        jobs++;
                    }
                }
                else if (roll < 0.35 && s.Vacancies.Count > 0)
                {
                    s.ApplyForJob(s.Vacancies[rng.Next(s.Vacancies.Count)].ClubId);
                }
                else if (roll < 0.36)
                {
                    s = Reload(s);
                }

                foreach (Club c in s.Data.Clubs)
                {
                    int managers = s.Data.Staff.Count(x => x.ClubId == c.Id && x.Role == StaffRole.Manager), vacant = s.VacancyOf(c.Id) == null ? 0 : 1;
                    Assert.That(managers + vacant, Is.EqualTo(c.Id == s.Data.UserClubId ? 0 : 1), c.Name + " el " + s.Data.Today.ToString("dd/MM/yyyy"));
                }

                Assert.That(s.Data.Fixtures.Any(f => !f.IsPlayed && f.Date < s.Data.Today), Is.False, "no quedan partidos viejos sin jugar");
                Assert.That(s.JobOffers.All(o => o.ClubId != s.Data.UserClubId), Is.True);
            }

            Assert.That(jobs, Is.GreaterThan(1));
        }
    }
}
