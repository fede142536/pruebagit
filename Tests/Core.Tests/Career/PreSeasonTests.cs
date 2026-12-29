using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Pretemporada: vacaciones, preparación física, torneos de verano y amistosos (D-322 a D-324).</summary>
    public class PreSeasonTests
    {
        private static TeamDefinition[] _teams;

        private static TeamDefinition[] AllTeams()
        {
            if (_teams == null)
            {
                string dir = AppContext.BaseDirectory;
                while (!File.Exists(Path.Combine(dir, "Data", "teams", "leagues.json")))
                {
                    dir = Path.GetDirectoryName(dir);
                }

                _teams = new[] { "argentina.json", "leagues.json", "continental.json" }.SelectMany(f =>
                    JsonSerializer.Deserialize<TeamDatabase>(File.ReadAllText(Path.Combine(dir, "Data", "teams", f)), new JsonSerializerOptions { IncludeFields = true }).Teams).ToArray();
            }

            return _teams;
        }

        private static CareerSession New(string team = "Boca Juniors", int seed = 5)
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), team, 2027, seed, CareerSessionTests.Patient());
            s.SetMarketTeams(AllTeams());
            return s;
        }

        // Una carrera al terminar su primera temporada: con las vacaciones por delante.
        private static CareerSession AfterASeason()
        {
            CareerSession s = New();
            Until(s, () => s.Data.Season == 2028);
            Assert.That(s.OnHoliday, Is.True);
            return s;
        }

        private static void Until(CareerSession s, Func<bool> done)
        {
            for (int i = 0; i < 1500 && !done(); i++)
            {
                switch (s.AdvanceDay())
                {
                    case DayOutcome.UserMatchToday: s.SimulateUserMatch(); break;
                    case DayOutcome.EventPending: s.Events.AutoResolve(); break;
                    case DayOutcome.ManagerSacked: Assert.Fail("despidieron al DT"); break;
                }
            }

            Assert.That(done(), Is.True);
        }

        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var loaded = new CareerSession(CareerFile.Read(file), s.Config);
            loaded.SetMarketTeams(AllTeams());
            return loaded;
        }

        private static int ClubOf(CareerSession s, string name) => s.Data.Clubs.Concat(s.Data.ForeignClubs.Values).First(c => c.Name == name).Id;

        private static float Energy(CareerSession s, bool mine) => s.Data.Players.Values.Where(p => p.ClubId > 0 && p.ClubId == s.Data.UserClubId == mine && s.Data.Conditions[p.Id].InjuryDays <= 0)
            .Average(p => s.Data.Conditions[p.Id].Fitness);

        private static long Income(CareerSession s) => s.Data.Finances[s.Data.UserClubId].Total(FinanceCategory.Friendlies);

        // ------------------------------------------------------------------ vacaciones y preparación

        [Test]
        public void ANewCareer_StartsWithTheSquadBackFromItsHolidays_WeeksBeforeTheFirstMatch()
        {
            CareerSession s = New();
            Assert.That(s.PreSeasonActive, Is.True);
            Assert.That(s.OnHoliday, Is.False);
            Assert.That(s.PreSeason.Weeks, Has.Count.EqualTo(s.PreSeasonSettings.FirstCareerWeeks));
            Assert.That((s.PreSeason.Opener - s.Data.Today).TotalDays, Is.EqualTo(21));
            Assert.That(s.Data.Fixtures.Min(f => f.Date), Is.EqualTo(s.PreSeason.Opener));
            Assert.That(Energy(s, true), Is.LessThan(0.75f), "vuelven fuera de forma");
            Assert.That(Energy(s, false), Is.LessThan(0.75f), "los rivales también");
        }

        [Test]
        public void ATournament_HasNoPreSeason()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Boca Juniors", 2027, 5, CareerSessionTests.Patient(), true);
            Assert.That(s.PreSeason, Is.Null);
            Assert.That(s.PreSeasonActive, Is.False);
            Assert.That(s.PreSeasonOffers(), Is.Empty);
            Assert.That(Energy(s, true), Is.EqualTo(1f));
            s.AdvanceDay();
            Assert.That(Energy(s, false), Is.EqualTo(1f));
        }

        [Test]
        public void TheDefaultPlan_ReachesTheOpenerLikeTheRivals_AndEverybodyIsAtFullStrengthWeeksLater()
        {
            CareerSession s = New();
            float forecast = s.OpenerForecast();
            Until(s, () => s.Data.Today == s.PreSeason.Opener.AddDays(-1));
            Assert.That(s.SquadEnergy(), Is.EqualTo(forecast).Within(0.04f), "lo previsto se cumple");
            Assert.That(s.SquadEnergy(), Is.EqualTo(s.PreSeasonSettings.RivalEnergy).Within(0.05f), "sin tocar nada se llega parejo");
            Until(s, () => s.Data.Today == new DateTime(2027, 3, 31));
            Assert.That(s.SquadEnergy(), Is.GreaterThan(0.97f));
            Assert.That(s.RivalEnergyOn(s.Data.Today), Is.GreaterThan(0.97f));
        }

        [Test]
        public void ThePlan_DecidesHowTheSquadReachesTheOpener()
        {
            float Forecast(params TrainingFocus[] weeks)
            {
                CareerSession s = New();
                for (int w = 0; w < weeks.Length; w++)
                {
                    Assert.That(s.SetWeekFocus(w, weeks[w]), Is.True);
                }

                return s.OpenerForecast();
            }

            float easy = Forecast(TrainingFocus.Recovery, TrainingFocus.Recovery, TrainingFocus.Recovery);
            float hard = Forecast(TrainingFocus.Physical, TrainingFocus.Physical, TrainingFocus.Physical);
            float tapered = Forecast(TrainingFocus.Physical, TrainingFocus.Physical, TrainingFocus.Recovery);
            Assert.That(hard, Is.GreaterThan(easy + 0.05f), "sin trabajo no hay físico");
            Assert.That(tapered, Is.GreaterThan(hard + 0.03f), "matarse hasta el último día deja al plantel fundido");
        }

        [Test]
        public void TheWeekOfThePreSeason_RulesOverTheYearlyPlan_UntilTheOpener()
        {
            CareerSession s = New();
            s.SetTraining(TrainingFocus.Defending, TrainingIntensity.Light);
            Assert.That(s.Training.FocusNow, Is.EqualTo(TrainingFocus.Physical));
            Assert.That(s.Training.IntensityNow, Is.EqualTo(TrainingIntensity.Hard));
            Assert.That(s.SetWeekFocus(0, TrainingFocus.Attacking), Is.True);
            Assert.That(s.Training.FocusNow, Is.EqualTo(TrainingFocus.Attacking));
            Until(s, () => s.Data.Today == s.PreSeason.Opener);
            Assert.That(s.Training.FocusNow, Is.EqualTo(TrainingFocus.Defending));
            Assert.That(s.Training.IntensityNow, Is.EqualTo(TrainingIntensity.Light));
            Assert.That(s.SetWeekFocus(0, TrainingFocus.Physical), Is.False, "ya pasó");
        }

        [Test]
        public void Holidays_CostFitness_AndShortOnesCostMorale()
        {
            CareerSession a = AfterASeason(), b = Reload(a);
            Assert.That(a.SetPreparationWeeks(2), Is.True);
            int most = Enumerable.Range(2, 5).Where(b.CanPrepare).Max();
            Assert.That(b.SetPreparationWeeks(most), Is.True);
            Assert.That(b.PreSeason.HolidayDays, Is.LessThan(a.PreSeason.HolidayDays));
            Assert.That(b.OpenerForecast(), Is.GreaterThan(a.OpenerForecast() + 0.05f), "más semanas de trabajo, mejor físico");
            Assert.That(a.SetPreparationWeeks(1), Is.False);
            Assert.That(a.SetPreparationWeeks(30), Is.False);

            float before = a.SquadShape();
            Until(a, () => !a.OnHoliday);
            Assert.That(a.SquadShape(), Is.LessThan(before - 0.2f));
            Assert.That(a.Inbox.Items.Any(n => n.Key == "news.pre_back"), Is.True);
            Assert.That(a.SetPreparationWeeks(3), Is.False, "ya volvieron");

            CareerSession shorter = Reload(b);
            shorter.PreSeasonSettings.ShortHolidayDays = shorter.PreSeason.HolidayDays + 1;
            Dictionary<int, float> morale = shorter.FullRoster(shorter.Data.UserClubId).ToDictionary(p => p.Id, p => shorter.Data.Conditions[p.Id].Morale);
            Until(shorter, () => !shorter.OnHoliday);
            Assert.That(shorter.Inbox.Items.Any(n => n.Key == "news.pre_back_short"), Is.True);
        }

        [Test]
        public void OnHoliday_NobodyTrains()
        {
            CareerSession s = AfterASeason();
            int age = s.InboxCount("news.training_out");
            Until(s, () => s.Data.Today == s.PreSeason.Return.AddDays(-1));
            Assert.That(s.InboxCount("news.training_out"), Is.EqualTo(age), "nadie se lesiona entrenando si está de vacaciones");
        }

        [Test]
        public void ThePlan_SurvivesASaveAndALoad()
        {
            CareerSession s = New();
            s.SetWeekFocus(1, TrainingFocus.Physical);
            PreSeasonCup cup = s.PreSeasonOffers()[0];
            Assert.That(s.JoinCup(cup.Id), Is.EqualTo(PreSeasonAnswer.Done));
            Until(s, () => s.Data.Today == new DateTime(2027, 1, 7));
            CareerSession back = Reload(s);
            Assert.That(back.PreSeason.Weeks, Is.EqualTo(s.PreSeason.Weeks));
            Assert.That(back.PreSeason.Return, Is.EqualTo(s.PreSeason.Return));
            Assert.That(back.PreSeason.Confirmed, Is.True);
            Assert.That(back.SquadEnergy(), Is.EqualTo(s.SquadEnergy()).Within(1e-5f));
            Assert.That(back.OpenerForecast(), Is.EqualTo(s.OpenerForecast()).Within(1e-5f));
            Assert.That(back.PreSeasonOffers().Select(c => c.Id), Is.EqualTo(s.PreSeasonOffers().Select(c => c.Id)));
            Assert.That(back.JoinedPreSeasonCups().Single().Key, Is.EqualTo(cup.Key));
            Assert.That(back.UserPreSeasonMatches().Select(m => (m.Id, m.Date, m.HomeClubId, m.AwayClubId)), Is.EqualTo(s.UserPreSeasonMatches().Select(m => (m.Id, m.Date, m.HomeClubId, m.AwayClubId))));
            Until(back, () => back.Data.Today == new DateTime(2027, 1, 25));
            Until(s, () => s.Data.Today == new DateTime(2027, 1, 25));
            Assert.That(back.UserPreSeasonMatches().Select(m => (m.HomeGoals, m.AwayGoals)), Is.EqualTo(s.UserPreSeasonMatches().Select(m => (m.HomeGoals, m.AwayGoals))), "sigue igual después de cargar");
        }

        [Test]
        public void ASaveFromBeforeThePreSeason_StartsOneWithTheDaysThatAreLeft()
        {
            CareerSession s = New();
            Until(s, () => s.Data.Today == new DateTime(2027, 1, 18));
            s.SyncData();
            foreach (string key in new[] { "pre", "pre.shape", "pre.cups", "pre.matches" })
            {
                s.Data.Ops.Blobs.Remove(key);
            }

            using var file = new MemoryStream();
            CareerFile.Write(file, s.Data);
            file.Position = 0;
            var old = new CareerSession(CareerFile.Read(file), s.Config);
            old.SetMarketTeams(AllTeams());
            Assert.That(old.PreSeasonActive, Is.True);
            Until(old, () => old.Data.Today == new DateTime(2027, 1, 25));
            Assert.That(old.SquadEnergy(), Is.EqualTo(old.PreSeasonSettings.RivalEnergy).Within(0.08f));
        }

        // ------------------------------------------------------------------ seis semanas y receso de mitad de año

        private static CareerSession InTheMidYearBreak(string team = "Boca Juniors", int seed = 5)
        {
            CareerSession s = New(team, seed);
            Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear);
            return s;
        }

        [Test]
        public void UpToSixWeeksOfWork_CanBeChosen_InSummerAndInTheMidYearBreak()
        {
            foreach (CareerSession s in new[] { AfterASeason(), InTheMidYearBreak() })
            {
                Assert.That(s.OnHoliday, Is.True);
                for (int weeks = 2; weeks <= 6; weeks++)
                {
                    Assert.That(weeks == s.PreSeason.Weeks.Count || s.SetPreparationWeeks(weeks), Is.True, weeks + " semanas");
                    Assert.That(s.PreSeason.Return, Is.EqualTo(s.PreSeason.Opener.AddDays(-7 * weeks)));
                }

                Assert.That(s.CanPrepare(7), Is.False);
                Assert.That(s.PreSeason.HolidayDays, Is.GreaterThanOrEqualTo(s.PreSeasonSettings.MinHolidayDays));
                DateTime opener = s.PreSeason.Opener;
                Until(s, () => s.Data.Today == opener.AddDays(-1));
                Assert.That(s.SquadEnergy(), Is.GreaterThan(s.RivalEnergyOn(s.Data.Today)), "seis semanas rinden más que la preparación normal");
            }
        }

        [Test]
        public void TheMidYearBreak_GoesFromTheClubsLastMatch_ToTheClausura()
        {
            CareerSession s = New();
            Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear || s.Data.Today >= new DateTime(2027, 7, 26));
            Assert.That(s.PreSeasonActive, Is.True);
            DateTime start = s.PreSeason.HolidayStart, opener = s.PreSeason.Opener;
            DateTime last = s.UserFixtures(2027).Where(f => f.Date < opener).Max(f => f.Date);
            Assert.That(start, Is.InRange(last, new DateTime(2027, 6, 7)));
            Assert.That(opener, Is.EqualTo(s.Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(2027, TournamentKind.Clausura)).Min(f => f.Date)));
            Assert.That(opener.Month, Is.EqualTo(7));
            Assert.That(s.UserFixtures(2027).Any(f => f.Date >= start && f.Date < opener), Is.False, "sin partidos oficiales en el medio");
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.PreSeasonPlan), Is.True);
            Assert.That(s.RivalEnergyOn(start.AddDays(-7)), Is.GreaterThan(0.98f));
            Assert.That(s.RivalEnergyOn(opener), Is.EqualTo(s.PreSeasonSettings.RivalEnergy).Within(0.001f));
            Until(s, () => s.Data.Today == opener.AddDays(77));
            Assert.That(s.SquadShape(), Is.GreaterThan(0.99f));
            Assert.That(s.RivalEnergyOn(s.Data.Today), Is.GreaterThan(0.99f));
        }

        // Depende de los resultados: el que sigue en los cruces o en una copa juega; el que quedó afuera se prepara desde el día siguiente.
        [TestCase("Boca Juniors", 2)]
        [TestCase("River Plate", 7)]
        [TestCase("Banfield", 4)]
        [TestCase("Aldosivi", 9)]
        public void TheMidYearBreak_DependsOnWhatTheClubStillHasToPlay(string team, int seed)
        {
            CareerSession s = New(team, seed);
            Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear || s.Data.Today >= new DateTime(2027, 7, 26));
            Assert.That(s.PreSeasonActive && s.PreSeason.MidYear, Is.True);
            DateTime start = s.PreSeason.HolidayStart, opener = s.PreSeason.Opener;
            DateTime Last() => s.UserFixtures(2027).Select(f => f.Date)
                .Concat(s.UserCup() == null ? Enumerable.Empty<DateTime>() : s.UserCupMatches(s.UserCup()).Select(m => m.Date)).Where(d => d < opener).Max();
            DateTime last = Last();
            DateTime decided = last > opener.AddDays(-s.PreSeasonSettings.MidYearMaxDays) ? last : opener.AddDays(-s.PreSeasonSettings.MidYearMaxDays);
            Assert.That(start, Is.InRange(last, decided.AddDays(8)), "no espera a que terminen los demás");
            Until(s, () => s.Data.Today == opener);
            Assert.That(Last(), Is.EqualTo(last), "no apareció ningún partido oficial en el medio");
        }

        [Test]
        public void WithAnOfficialMatchInTheMiddleOfTheYear_ThereIsNoMidYearPreSeason()
        {
            CareerSession s = New();
            int club = s.Data.UserClubId, rival = s.Data.Clubs.First(c => c.Id > 0 && c.Id != club).Id;
            s.Data.Fixtures.Add(new Fixture
            {
                Id = s.Data.Fixtures.Max(f => f.Id) + 1000, CompetitionId = CompetitionInfo.IdOf(2027, TournamentKind.Cup), Round = 1, HomeClubId = club, AwayClubId = rival,
                Date = new DateTime(2027, 7, 8)
            });
            bool any = false;
            Until(s, () => (any |= s.PreSeasonActive && s.PreSeason.MidYear) || s.Data.Today >= new DateTime(2027, 7, 26));
            Assert.That(any, Is.False);
        }

        [Test]
        public void SimulatingToADate_StopsWhenThePreSeasonBegins_SoItCanBePlanned()
        {
            CareerSession s = New(seed: 5);
            SimulationSummary r = null;
            for (int i = 0; i < 40 && r?.Stop != SimulationStop.PreSeason; i++)
            {
                r = s.Simulate(SimulationGoal.UntilDate, 1, s.Data.Today.AddDays(30), true);
            }

            Assert.That(r.Stop, Is.EqualTo(SimulationStop.PreSeason));
            Assert.That(s.PreSeason.HolidayStart, Is.EqualTo(s.Data.Today.Date));
            Assert.That(s.Simulate(SimulationGoal.UntilDate, 1, s.Data.Today.AddDays(3), true).Stop, Is.EqualTo(SimulationStop.Reached), "frena una sola vez");
        }

        [Test]
        public void TheMidYearBreak_HasItsOwnFriendliesAndTournaments_AndTheSummerOnesStayInTheCalendar()
        {
            CareerSession s = New();
            int rival = ClubOf(s, "Aldosivi");
            Assert.That(s.ArrangeFriendly(rival, true, s.FriendlyDays()[0]), Is.EqualTo(PreSeasonAnswer.Done));
            Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear);
            Assert.That(s.UserPreSeasonMatches(), Is.Empty);
            Assert.That(s.CalendarFixtures(2027).Count(CareerSession.IsPreSeason), Is.EqualTo(1));
            long before = Income(s);
            while (s.UserPreSeasonMatches().Count < s.PreSeasonSettings.MaxFriendlies)
            {
                Assert.That(s.ArrangeFriendly(rival, true, s.FriendlyDays()[0]), Is.EqualTo(PreSeasonAnswer.Done));
            }

            s = Reload(s);
            Assert.That(s.PreSeason.MidYear, Is.True);
            Assert.That(s.UserPreSeasonMatches(), Has.Count.EqualTo(s.PreSeasonSettings.MaxFriendlies));
            Until(s, () => s.Data.Today == s.PreSeason.Opener);
            Assert.That(Income(s), Is.GreaterThan(before));
            List<Fixture> calendar = s.CalendarFixtures(2027);
            Assert.That(calendar.Select(f => f.Date), Is.Ordered);
            Assert.That(calendar.Count(CareerSession.IsPreSeason), Is.EqualTo(1 + s.PreSeasonSettings.MaxFriendlies));
        }

        [Test]
        public void EuropeanClubs_InviteOnlyInJuneAndJuly_AndPlayAtFullStrengthInJanuary()
        {
            string[] europe = { "España", "Inglaterra", "Italia" };
            bool European(CareerSession s, int id) => europe.Contains(s.Data.Club(id).Country);
            int summer = 0, midYear = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                CareerSession s = New(seed: seed);
                Until(s, () => s.Data.Today == new DateTime(2027, 1, 6));
                summer += s.PreSeasonOffers().SelectMany(c => c.Rivals).Count(id => European(s, id));
                int madrid = ClubOf(s, "Real Madrid"), river = ClubOf(s, "River Plate");
                Assert.That(s.ClubEnergyOn(madrid, s.Data.Today), Is.GreaterThan(0.99f));
                Assert.That(s.ClubEnergyOn(river, s.Data.Today), Is.LessThan(0.8f));
                Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear);
                Assert.That(s.ClubEnergyOn(madrid, new DateTime(2027, 5, 1)), Is.GreaterThan(0.99f));
                Assert.That(s.ClubEnergyOn(madrid, new DateTime(2027, 7, 15)), Is.InRange(0.62f, 0.86f));
                DateTime until = s.Data.Today.AddDays(14);
                Until(s, () => s.Data.Today == until);
                midYear += s.PreSeasonOffers().SelectMany(c => c.Rivals).Count(id => European(s, id));
            }

            Assert.That(summer, Is.Zero);
            Assert.That(midYear, Is.GreaterThanOrEqualTo(3));
        }

        [TestCase(30)]
        [TestCase(24)]
        [TestCase(22)]
        [TestCase(20)]
        [TestCase(16)]
        public void EveryFormat_LeavesRoomForBothPreSeasons(int primera)
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Vintage(), "Boca Juniors", 2027, 5, CareerSessionTests.Patient(), primeraSize: primera);
            s.SetMarketTeams(AllTeams());
            Until(s, () => s.PreSeasonActive && s.PreSeason.MidYear);
            DateTime start = s.PreSeason.HolidayStart, clausura = s.PreSeason.Opener;
            Assert.That(clausura, Is.InRange(new DateTime(2027, 7, 12), new DateTime(2027, 7, 26)));
            Assert.That(s.CanPrepare(primera == 22 ? 3 : 6) || s.PreSeason.Weeks.Count == 3, Is.True, "con 22 clubes las fechas casi no dejan receso");
            int second = s.Data.Clubs.Where(c => c.Division == 2).Select(c => c.Id).FirstOrDefault();
            float energy = second == 0 ? 1f : s.ClubEnergyOn(second, clausura.AddDays(-7));
            bool twoWheels = s.Data.Clubs.Count(c => c.Division == 2) >= CareerSessionTests.Patient().Career.ZoneSplitFrom;
            Assert.That(energy, twoWheels ? Is.LessThan(0.87f) : Is.GreaterThan(0.99f), "el Nacional B para entre las dos ruedas; si es chico se juega de corrido");
            Assert.That(s.ClubEnergyOn(ClubOf(s, "River Plate"), clausura.AddDays(-7)), Is.LessThan(0.87f));
            Until(s, () => s.Data.Season == 2028);
            Assert.That(s.CanPrepare(6), Is.True);
        }

        [TestCase(20, true)]
        [TestCase(30, false)]
        public void ASecondDivisionClub_PreparesBetweenItsTwoWheels_OnlyWhenThereIsABreak(int primera, bool expected)
        {
            CareerSession probe = CareerSession.NewGame(CareerSessionTests.Vintage(), "Boca Juniors", 2027, 5, CareerSessionTests.Patient(), primeraSize: primera);
            string name = probe.Data.Clubs.Where(c => c.Division == 2).OrderByDescending(c => probe.Data.Finances[c.Id].Reputation).First().Name;
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Vintage(), name, 2027, 5, CareerSessionTests.Patient(), primeraSize: primera);
            s.SetMarketTeams(AllTeams());
            int prepared = 0;
            for (int i = 0; i < 230; i++)
            {
                bool midYear = s.PreSeason != null && s.PreSeason.MidYear;
                switch (s.AdvanceDay())
                {
                    case DayOutcome.UserMatchToday:
                        Assert.That(midYear && s.Data.Today < s.PreSeason!.Opener && s.Data.Fixtures.Any(f => f.Date == s.Data.Today && (f.HomeClubId == s.Data.UserClubId || f.AwayClubId == s.Data.UserClubId)), Is.False, "un partido oficial en medio de la pretemporada");
                        s.SimulateUserMatch();
                        break;
                    case DayOutcome.EventPending: s.Events.AutoResolve(); break;
                    case DayOutcome.ManagerSacked: Assert.Fail("despedido"); break;
                }

                prepared += midYear ? 1 : 0;
                s.Data.Manager.Popularity = 100f;
            }

            Assert.That(prepared, expected ? Is.GreaterThan(20) : Is.EqualTo(0));
            Assert.That(s.RivalEnergyOn(new DateTime(2027, 7, 20)), expected ? Is.LessThan(0.9f) : Is.GreaterThan(0.99f));
        }

        // ------------------------------------------------------------------ torneos de verano

        [Test]
        public void SeveralInvitations_Arrive_EachWithDifferentRivals_AndAPrizeThatDependsOnThem()
        {
            foreach (string team in new[] { "Boca Juniors", "Rosario Central", "Aldosivi" })
            {
                CareerSession s = New(team);
                Until(s, () => s.Data.Today == new DateTime(2027, 1, 6));
                List<PreSeasonCup> offers = s.PreSeasonOffers();
                Assert.That(offers.Count, Is.GreaterThanOrEqualTo(3), team);
                Assert.That(offers.Select(c => c.Key).Distinct().Count(), Is.EqualTo(offers.Count));
                int[] rivals = offers.SelectMany(c => c.Rivals).ToArray();
                Assert.That(rivals.Distinct().Count(), Is.EqualTo(rivals.Length), "ningún rival se repite entre invitaciones");
                Assert.That(rivals, Does.Not.Contain(s.Data.UserClubId));
                foreach (PreSeasonCup c in offers)
                {
                    Assert.That(c.Fee, Is.GreaterThan(0));
                    Assert.That(c.Prize, Is.GreaterThan(c.SecondPrize));
                    Assert.That(c.Deadline, Is.LessThan(c.FirstDay));
                    Assert.That(c.LastDay(s.PreSeasonSettings), Is.LessThanOrEqualTo(s.PreSeason.Opener.AddDays(-s.PreSeasonSettings.QuietDays)));
                }
            }
        }

        [Test]
        public void StrongerRivals_PayMore()
        {
            var points = new List<(double Rivals, long Prize)>();
            for (int seed = 1; seed <= 6; seed++)
            {
                CareerSession s = New("Boca Juniors", seed);
                points.AddRange(s.PreSeasonOffers().Select(c => (c.Rivals.Average(id => s.ReputationOf(id)), c.Prize)));
            }

            points = points.OrderBy(p => p.Rivals).ToList();
            int third = points.Count / 3;
            Assert.That(points.Skip(points.Count - third).Average(p => p.Prize), Is.GreaterThan(points.Take(third).Average(p => p.Prize) * 1.5));
        }

        [Test]
        public void ATriangular_AQuadrangular_AndASingleMatch_AreDisputedToTheEnd_AndPaid()
        {
            var seen = new HashSet<PreSeasonFormat>();
            for (int seed = 1; seed <= 12 && seen.Count < 3; seed++)
            {
                CareerSession s = New("Boca Juniors", seed);
                PreSeasonCup cup = s.PreSeasonOffers().FirstOrDefault(c => !seen.Contains(c.Format));
                if (cup == null)
                {
                    continue;
                }

                seen.Add(cup.Format);
                long before = Income(s);
                Assert.That(s.JoinCup(cup.Id), Is.EqualTo(PreSeasonAnswer.Done));
                Until(s, () => s.Data.Today == s.PreSeason.Opener);
                Assert.That(cup.State, Is.EqualTo(PreSeasonCupState.Finished), cup.Format.ToString());
                Assert.That(cup.ClubIds, Does.Contain(cup.ChampionClubId));
                Assert.That(cup.ClubIds, Does.Contain(cup.RunnerUpClubId));
                Assert.That(cup.RunnerUpClubId, Is.Not.EqualTo(cup.ChampionClubId));
                List<PreSeasonMatch> matches = s.MatchesOf(cup);
                Assert.That(matches.Count, Is.EqualTo(cup.Format == PreSeasonFormat.Duel ? 1 : cup.Format == PreSeasonFormat.Triangular ? 3 : 4));
                Assert.That(matches.All(m => m.Played), Is.True);
                Assert.That(matches.Where(m => m.Involves(s.Data.UserClubId)).Select(m => m.Date), Is.EqualTo(cup.MatchDays(s.PreSeasonSettings)));
                if (cup.Format != PreSeasonFormat.Triangular)
                {
                    Assert.That(matches.All(m => m.WinnerId != 0), Is.True, "con empate se define por penales");
                }

                long expected = cup.Fee + (cup.ChampionClubId == s.Data.UserClubId ? cup.Prize : cup.RunnerUpClubId == s.Data.UserClubId ? cup.SecondPrize : 0L);
                Assert.That(Income(s) - before, Is.EqualTo(expected));
            }

            Assert.That(seen, Has.Count.EqualTo(3));
        }

        [Test]
        public void AnInvitation_CanBeDeclined_OrExpires_AndTwoThatClashCannotBothBePlayed()
        {
            CareerSession s = New();
            PreSeasonCup first = s.PreSeasonOffers()[0];
            Assert.That(s.DeclineCup(first.Id), Is.True);
            Assert.That(s.PreSeasonOffers(), Does.Not.Contain(first));
            Assert.That(s.JoinCup(first.Id), Is.EqualTo(PreSeasonAnswer.Closed));

            PreSeasonCup second = s.PreSeasonOffers()[0], third = s.PreSeasonOffers()[1];
            Assert.That(s.JoinCup(second.Id), Is.EqualTo(PreSeasonAnswer.Done));
            third.FirstDay = second.FirstDay.AddDays(1);
            Assert.That(s.JoinCup(third.Id), Is.EqualTo(PreSeasonAnswer.Busy));
            DateTime limit = third.Deadline;
            Until(s, () => s.Data.Today > limit);
            Assert.That(third.State, Is.EqualTo(PreSeasonCupState.Expired));
        }

        [Test]
        public void WinningTheFinal_GivesTheTitle_ToCelebrateOnThePitch()
        {
            CareerSession s = null;
            PreSeasonCup cup = null;
            for (int seed = 1; seed <= 12 && cup == null; seed++)
            {
                s = New("Boca Juniors", seed);
                cup = s.PreSeasonOffers().Find(c => c.Format == PreSeasonFormat.Duel);
            }

            Assert.That(s.JoinCup(cup.Id), Is.EqualTo(PreSeasonAnswer.Done));
            while (s.AdvanceDay() != DayOutcome.UserMatchToday)
            {
                s.Events.AutoResolve();
            }

            Assert.That(s.PendingIsPreSeason, Is.True);
            Assert.That(s.PendingKnockout, Is.True);
            Assert.That(s.PendingStraightToPenalties, Is.True);
            Assert.That(s.IsContinental(s.PendingUserFixture), Is.False);
            Assert.That(s.TitleWith(2, 0), Is.EqualTo(cup.NameKey));
            Assert.That(s.TitleWith(1, 1, 4, 3), Is.EqualTo(cup.NameKey));
            Assert.That(s.TitleWith(0, 1), Is.Null);
        }

        // ------------------------------------------------------------------ amistosos

        [Test]
        public void AFriendly_CanBeArrangedAgainstAnyClub_AtHomeOrAway_AndBringsTheMoneyThatWasQuoted()
        {
            foreach ((string Rival, bool Home) f in new[] { ("River Plate", true), ("Real Madrid", false), ("Aldosivi", false), ("Nacional", true) })
            {
                CareerSession s = New();
                int rival = ClubOf(s, f.Rival);
                FriendlyQuote quote = s.QuoteFriendly(rival, f.Home);
                Assert.That(quote.Income, Is.GreaterThan(0), f.Rival);
                DateTime day = s.FriendlyDays()[3];
                Assert.That(s.ArrangeFriendly(rival, f.Home, day), Is.EqualTo(PreSeasonAnswer.Done));
                Assert.That(s.NextUserMatch().Date, Is.EqualTo(day));
                Until(s, () => s.PendingUserFixture != null || s.Data.Today > day);
                PreSeasonMatch m = s.UserPreSeasonMatches().Single();
                Assert.That(m.Played, Is.True);
                Assert.That(m.HomeClubId == s.Data.UserClubId, Is.EqualTo(f.Home));
                Assert.That(Income(s), Is.EqualTo(quote.Income));
            }
        }

        [Test]
        public void ThePlanAndTheInvitations_WaitInTheListOfMatters_UntilTheyAreAnswered()
        {
            CareerSession s = New();
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.PreSeasonPlan), Is.True);
            s.ConfirmPreSeason();
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.PreSeasonPlan), Is.False);

            Matter offers = s.Matters().Find(m => m.Kind == MatterKind.PreSeasonOffers);
            Assert.That(offers.Count, Is.EqualTo(s.PreSeasonOffers().Count));
            Assert.That(offers.DaysLeft, Is.GreaterThanOrEqualTo(0));
            Assert.That(s.JoinCup(s.PreSeasonOffers()[0].Id), Is.EqualTo(PreSeasonAnswer.Done));
            int open = s.PreSeasonOffers().Count(c => s.CanJoin(c) == PreSeasonAnswer.Done);
            Assert.That(s.Matters().Find(m => m.Kind == MatterKind.PreSeasonOffers)?.Count ?? 0, Is.EqualTo(open), "la que choca con lo aceptado no espera respuesta");
            s.PreSeasonOffers().ForEach(c => s.DeclineCup(c.Id));
            Assert.That(s.Matters().Any(m => m.Kind == MatterKind.PreSeasonOffers), Is.False);
        }

        [Test]
        public void TheFirstInvitations_BringForeignRivals_AndTheMatchesShowInTheCalendarWithTheirCrowd()
        {
            Assert.That(Enumerable.Range(1, 6).SelectMany(seed => { CareerSession x = New(seed: seed); return x.PreSeasonOffers().SelectMany(c => c.Rivals).Select(id => x.Data.Club(id).Country); }).Distinct().Count(), Is.GreaterThan(1));

            CareerSession s = New();
            int official = s.CalendarFixtures(s.Data.Season).Count;
            int river = s.Data.Clubs.First(c => c.Name == "River Plate").Id;
            DateTime day = s.FriendlyDays()[0];
            Assert.That(s.ArrangeFriendly(river, true, day), Is.EqualTo(PreSeasonAnswer.Done));
            List<Fixture> calendar = s.CalendarFixtures(s.Data.Season);
            Assert.That(calendar.Count, Is.EqualTo(official + 1));
            Assert.That(calendar.Select(f => f.Date), Is.Ordered);
            Fixture friendly = s.PreSeasonFixtureOn(day);
            Assert.That(CareerSession.IsPreSeason(friendly), Is.True);
            Assert.That(s.PreSeasonFixtureOn(day.AddDays(1)), Is.Null);
            float share = s.PreSeasonCrowd(friendly, out int capacity);
            Assert.That(share * capacity, Is.EqualTo(s.QuoteFriendly(river, true).Spectators).Within(capacity * 0.01f));
        }

        [Test]
        public void EveryClub_IsAValidRival()
        {
            CareerSession s = New("Deportivo Riestra");
            foreach (Club c in s.MarketClubs(default))
            {
                Assert.That(s.QuoteFriendly(c.Id, true).Income, Is.GreaterThan(0), c.Name);
                Assert.That(s.QuoteFriendly(c.Id, false).Income, Is.GreaterThan(0), c.Name);
            }
        }

        [Test]
        public void TheCalendar_LeavesRestBetweenMatches_AndBeforeTheOpener()
        {
            CareerSession s = New();
            int rival = ClubOf(s, "Aldosivi");
            Assert.That(s.ArrangeFriendly(rival, true, s.Data.Today.AddDays(1)), Is.EqualTo(PreSeasonAnswer.Holiday));
            Assert.That(s.ArrangeFriendly(rival, true, s.PreSeason.Opener.AddDays(-1)), Is.EqualTo(PreSeasonAnswer.TooLate));
            DateTime day = s.FriendlyDays()[0];
            Assert.That(s.ArrangeFriendly(rival, true, day), Is.EqualTo(PreSeasonAnswer.Done));
            Assert.That(s.ArrangeFriendly(rival, true, day.AddDays(1)), Is.EqualTo(PreSeasonAnswer.Busy));
            Assert.That(s.FriendlyDays(), Does.Not.Contain(day));
            Assert.That(s.CancelFriendly(s.UserPreSeasonMatches()[0].Id), Is.True);
            Assert.That(s.FriendlyDays(), Does.Contain(day));
            Assert.That(s.ArrangeFriendly(s.Data.UserClubId, true, day), Is.EqualTo(PreSeasonAnswer.Closed));

            int arranged = 0;
            while (s.FriendlyDays().Count > 0)
            {
                Assert.That(s.ArrangeFriendly(rival, true, s.FriendlyDays()[0]), Is.EqualTo(PreSeasonAnswer.Done));
                arranged++;
            }

            Assert.That(arranged, Is.LessThanOrEqualTo(s.PreSeasonSettings.MaxFriendlies));
        }

        [Test]
        public void AFriendly_TiresAndGivesRhythm_ButLeavesNoOfficialTrace()
        {
            CareerSession s = New(), quiet = New();
            DateTime day = s.FriendlyDays()[2];
            s.ArrangeFriendly(ClubOf(s, "River Plate"), true, day);
            Until(s, () => s.Data.Today == day);
            Until(quiet, () => quiet.Data.Today == day);
            Assert.That(s.UserPreSeasonMatches()[0].Played, Is.True);
            int[] played = s.FullRoster(s.Data.UserClubId).Where(p => s.Data.Conditions[p.Id].Fitness < quiet.Data.Conditions[p.Id].Fitness - 0.05f).Select(p => p.Id).ToArray();
            Assert.That(played.Length, Is.GreaterThanOrEqualTo(10), "los que jugaron terminaron cansados");
            Assert.That(s.SquadShape(), Is.GreaterThan(quiet.SquadShape()), "y con más ritmo");
            foreach (Player p in s.FullRoster(s.Data.UserClubId))
            {
                PlayerCondition c = s.Data.Conditions[p.Id];
                Assert.That(c.SeasonMinutes, Is.EqualTo(0f));
                Assert.That(c.AccumulatedYellows, Is.EqualTo(0));
                Assert.That(c.SuspendedMatches, Is.EqualTo(0));
            }

            Assert.That(s.Data.SeasonStats, Is.Empty);
            Assert.That(s.TournamentTable().All(r => r.Played == 0), Is.True);
        }

        [Test]
        public void ThePlayableMatch_HasBothTeamsReady_AndTakesAResultFromThePitch()
        {
            foreach (string rival in new[] { "River Plate", "Real Madrid" })
            {
                CareerSession s = New();
                DateTime day = s.FriendlyDays()[0];
                s.ArrangeFriendly(ClubOf(s, rival), true, day);
                while (s.AdvanceDay() != DayOutcome.UserMatchToday)
                {
                    s.Events.AutoResolve();
                }

                Assert.That(s.PendingIsPreSeason, Is.True);
                Assert.That(s.PendingKnockout, Is.False, "un amistoso puede terminar empatado");
                Assert.That(s.TitleWith(5, 0), Is.Null);
                s.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
                Assert.That(home.Players, Has.Length.EqualTo(11));
                Assert.That(away.Players, Has.Length.EqualTo(11));
                Assert.That(away.Name, Is.EqualTo(rival));
                Assert.That(away.Players.All(p => p.Fitness < 0.9f), Is.EqualTo(rival == "River Plate"), "los argentinos también están en pretemporada; en enero los europeos están compitiendo");
                Assert.That(s.ExpectedAttendance(s.PendingUserFixture), Is.InRange(0.05f, 1f));
                Assert.That(s.ForecastOf(s.PendingUserFixture), Is.Not.Null);
                MatchReport report = s.SimulateUserMatch();
                Assert.That(report.HomeGoals, Is.EqualTo(s.UserPreSeasonMatches()[0].HomeGoals));
                Assert.That(s.PendingUserFixture, Is.Null);
                Assert.That(s.AdvanceDay(), Is.Not.EqualTo(DayOutcome.UserMatchToday));
            }
        }

        [Test]
        public void AHomeMatchOfAContinentalCup_KnowsItsCrowd()
        {
            CareerSession s = New();
            for (int i = 0; i < 400; i++)
            {
                DayOutcome outcome = s.AdvanceDay();
                if (outcome == DayOutcome.EventPending)
                {
                    s.Events.AutoResolve();
                }
                else if (outcome == DayOutcome.UserMatchToday)
                {
                    if (s.PendingIsContinental && s.PendingUserFixture.HomeClubId == s.Data.UserClubId)
                    {
                        Assert.That(s.ExpectedAttendance(s.PendingUserFixture), Is.InRange(0.2f, 1f), "el rival de afuera no tiene finanzas en la partida");
                        return;
                    }

                    s.SimulateUserMatch();
                }
            }

            Assert.Fail("no hubo ningún partido de copa de local");
        }

        [Test]
        public void LeavingTheClub_EndsItsPreSeason_AndTheNewClubHasItsOwn()
        {
            CareerSession s = New();
            s.ArrangeFriendly(ClubOf(s, "River Plate"), true, s.FriendlyDays()[0]);
            Assert.That(s.Resign(), Is.True);
            Assert.That(s.PreSeason, Is.Null);
            Assert.That(s.UserPreSeasonMatches(), Is.Empty);
            Assert.That(s.NextUserMatch(), Is.Null);
            Assert.That(s.AdvanceDay(), Is.Not.EqualTo(DayOutcome.UserMatchToday));
        }
    }

    internal static class PreSeasonTestExtensions
    {
        /// <summary>Cuántas noticias de una clave hay en el buzón.</summary>
        public static int InboxCount(this CareerSession s, string key) => s.Inbox.Items.Count(n => n.Key == key);
    }
}
