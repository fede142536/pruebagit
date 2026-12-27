using System;
using System.Collections.Generic;
using System.Linq;
using Football.Core.Persistence;
using Microsoft.Data.Sqlite;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Correcciones de la auditoría: plantel vacío, retirados, ids de staff y reserva de los libres.</summary>
    public class AuditFixesTests
    {
        private static void PlaySeasons(CareerSession s, int seasons)
        {
            int finished = 0, guard = 0;
            DayOutcome last = DayOutcome.Continue;
            int target = s.Data.Season + seasons;
            while (s.Data.Season < target && guard++ < 8000)
            {
                DayOutcome o = s.AdvanceDay();
                last = o;
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
                else if (o == DayOutcome.ManagerSacked)
                {
                    s.Data.Manager.Sacked = false; // el pasivo seguiría hasta el final: aquí se lo mantiene en el cargo
                }
                else if (o == DayOutcome.SeasonFinished)
                {
                    finished++;
                }
            }

            Assert.That(s.Data.Season, Is.GreaterThanOrEqualTo(target), "último: " + last + " fecha " + s.Data.Today + " cierres " + finished);
        }

        [Test]
        public void AClubLeftWithAFewPlayers_StillPlaysItsMatch_BecauseEmergencySigningsFillTheSquad()
        {
            CareerSession s = OperationsTestsAccess.New();
            foreach (var p in s.Squad(s.Data.UserClubId).Skip(5).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
            }

            foreach (var k in s.ReserveSquad(s.Data.UserClubId).ToList())
            {
                k.ClubId = null;
                k.Contract = null;
            }

            DayOutcome o;
            int guard = 0;
            do
            {
                o = s.AdvanceDay();
                if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
            }
            while (o != DayOutcome.UserMatchToday && guard++ < 200);
            Assert.That(o, Is.EqualTo(DayOutcome.UserMatchToday));
            Assert.DoesNotThrow(() => s.SimulateUserMatch());
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.GreaterThanOrEqualTo(11));
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.emergency_signing"), Is.True);
        }

        [Test]
        public void AClubLeftWithAFewPlayersBetweenMatches_StillHasAnEleven_AndTheMonthCloses()
        {
            CareerSession s = OperationsTestsAccess.New();
            s.Data.Today = new DateTime(s.Data.Today.Year, 5, 30); // libro cerrado, lejos del cierre de temporada
            foreach (Player p in s.FullRoster(s.Data.UserClubId).Skip(8).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
            }

            Assert.That(s.UserLineup().Starters, Has.Count.EqualTo(11), "la pantalla de la carrera pide el once sin que haya partido");
            Assert.That(s.LineupOf(s.BasePlan).Starters.All(p => p != null && p.ClubId == s.Data.UserClubId), Is.True);
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.EqualTo(11), "ficha de urgencia solo a los que faltan");
        }

        [Test]
        public void AnEmergencySigning_IsSomebodyWhoCanPlay()
        {
            CareerSession s = OperationsTestsAccess.New();
            foreach (Player p in s.FullRoster(s.Data.UserClubId).Skip(8).ToList())
            {
                p.ClubId = null;
                p.Contract = null;
            }

            foreach (Player p in s.Data.Players.Values.Where(s.IsFreeAgent).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).Take(5))
            {
                s.Data.Conditions[p.Id].InjuryDays = 40; // los mejores libres están lesionados
            }

            Assert.That(s.UserLineup().Starters.All(p => s.Data.Conditions[p.Id].Available), Is.True);
        }

        [Test]
        public void ContractsThatExpireWithNobodyRenewed_DoNotBreakTheNextMonths()
        {
            CareerSession s = OperationsTestsAccess.New();
            foreach (Player p in s.FullRoster(s.Data.UserClubId))
            {
                p.Contract.ExpiresOn = new DateTime(s.Data.Today.Year, 12, 31);
            }

            int season = s.Data.Season, guard = 0;
            while (s.Data.Today < new DateTime(season + 1, 4, 5) && guard++ < 900 && !s.Data.Manager.Sacked)
            {
                DayOutcome o = s.AdvanceDay();
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
            }

            Assert.That(s.Data.Manager.Sacked || s.Data.Season == season + 1, Is.True, "llegó a la temporada siguiente: " + s.Data.Today);
            Assert.That(s.UserLineup().Starters, Has.Count.EqualTo(11));
        }

        [Test]
        public void TheSqlSave_KeepsLoansListingsAndBuybacks()
        {
            CareerSession s = OperationsTestsAccess.New();
            int user = s.Data.UserClubId;
            int other = s.Data.Clubs.First(c => c.Id != user).Id;
            var ids = s.Data.Players.Values.Where(p => p.ClubId == user).Take(3).Select(p => p.Id).ToList();
            s.Data.Loans.Add(new LoanRecord { PlayerId = ids[0], OwnerClubId = user, BorrowerClubId = other, Start = new DateTime(2027, 2, 3), BorrowerWageShare = 0.6f, Obligation = true, PurchaseFee = 777, MinMinutes = 900f });
            s.Data.Listings[ids[1]] = new TransferListing { PlayerId = ids[1], AskingPrice = 555, ForSale = true, ForLoan = false, Date = new DateTime(2027, 1, 9) };
            s.Data.Buybacks.Add(new BuybackClause { PlayerId = ids[2], ClubId = user, HolderClubId = other, Fee = 999, Expires = new DateTime(2029, 6, 30) });
            s.SyncData();
            using (var db = new SqliteConnection("Data Source=:memory:"))
            {
                db.Open();
                SqliteConnectionSetup.Apply(db);
                Migrator.Default.MigrateToLatest(db);
                var repo = new SqlCareerRepository(db);
                repo.Save(s.Data);
                CareerData d = repo.Load();
                Assert.That(d.Loans.Single().PurchaseFee, Is.EqualTo(777));
                Assert.That(d.Loans.Single().Obligation, Is.True);
                Assert.That(d.Loans.Single().Start, Is.EqualTo(new DateTime(2027, 2, 3)));
                Assert.That(d.Listings[ids[1]].AskingPrice, Is.EqualTo(555));
                Assert.That(d.Buybacks.Single().Fee, Is.EqualTo(999));
                Assert.That(d.Buybacks.Single().Expires, Is.EqualTo(new DateTime(2029, 6, 30)));
            }
        }

        // ------------------------------------------------------------------ tanda de penales

        private static List<ShootoutTaker> Takers(int firstId, int count) => Enumerable.Range(0, count).Select(i => new ShootoutTaker(firstId + i, 0.5f)).ToList();

        private static ShootoutResult Shoot(ulong seed, List<ShootoutTaker> home, List<ShootoutTaker> away) =>
            PenaltyShootout.Run(home, away, 0.5f, 0.5f, new SeededRandom(seed), 5, 0.76f, 0.3f, 0.18f, new[] { 0.45f, 0.95f });

        [Test]
        public void AShootout_FollowsTheRules_ForManySeeds()
        {
            for (ulong seed = 1; seed <= 3000; seed++)
            {
                ShootoutResult r = Shoot(seed, Takers(100, 11), Takers(200, 11));
                Assert.That(r.HomeGoals, Is.Not.EqualTo(r.AwayGoals), "una tanda siempre tiene ganador");
                int[] taken = new int[2], goals = new int[2];
                for (int i = 0; i < r.Kicks.Count; i++)
                {
                    ShootoutKick k = r.Kicks[i];
                    bool last = i == r.Kicks.Count - 1;
                    taken[k.Team]++;
                    goals[k.Team] += k.Scored ? 1 : 0;
                    Assert.That(k.Number, Is.EqualTo(taken[k.Team]));
                    if (!last && taken[0] <= 5 && taken[1] <= 5)
                    {
                        // dentro de los cinco primeros, mientras no se corta, el que pierde todavía alcanza
                        Assert.That(goals[0] <= goals[1] + (5 - taken[1]) && goals[1] <= goals[0] + (5 - taken[0]), Is.True, "se cortó antes de tiempo");
                    }
                }

                if (r.Kicks.Count < 10)
                {
                    int lead = Math.Abs(r.HomeGoals - r.AwayGoals), trailing = r.HomeGoals > r.AwayGoals ? 1 : 0;
                    Assert.That(lead, Is.GreaterThan(5 - taken[trailing]), "terminó antes de los cinco pero todavía se podía empatar");
                }
                else if (r.Kicks.Count > 10)
                {
                    // muerte súbita: una ronda de a un tiro por equipo; solo la última tiene un converso y un fallo
                    for (int round = 6; round <= Math.Max(taken[0], taken[1]); round++)
                    {
                        ShootoutKick h = r.Kicks.First(k => k.Team == 0 && k.Number == round), a = r.Kicks.First(k => k.Team == 1 && k.Number == round);
                        bool lastRound = round == Math.Max(taken[0], taken[1]);
                        Assert.That(h.Scored != a.Scored, Is.EqualTo(lastRound), "la muerte súbita termina en la primera ronda que se desempata");
                    }
                }
            }
        }

        [Test]
        public void AShootout_UsesTheChosenOrder_ThenTheRestInOrderAndWrapsAround()
        {
            List<ShootoutTaker> home = Takers(100, 11);
            home.Reverse(); // el orden elegido es 110, 109, … 100
            ShootoutResult r = Shoot(5, home, Takers(200, 11));
            var homeKicks = r.Kicks.Where(k => k.Team == 0).Select(k => k.PlayerId).ToList();
            Assert.That(homeKicks, Is.EqualTo(home.Take(homeKicks.Count).Select(t => t.PlayerId).ToList()));
            ShootoutResult few = PenaltyShootout.Run(Takers(1, 2), Takers(10, 2), 0.5f, 0.5f, new SeededRandom(9), 5, 0.76f, 0.3f, 0.18f, new[] { 0.45f, 0.95f });
            Assert.That(few.Kicks.Where(k => k.Team == 0).Take(3).Select(k => k.PlayerId), Is.EqualTo(new[] { 1, 2, 1 }), "sin más pateadores se vuelve a empezar la lista");
        }

        [Test]
        public void AStrongTaker_ScoresMoreThanAWeakOne()
        {
            float strong = PenaltyShootout.Chance(0.9f, 0.5f, 0.76f, 0.3f, 0.18f, 0.45f, 0.95f), weak = PenaltyShootout.Chance(0.2f, 0.5f, 0.76f, 0.3f, 0.18f, 0.45f, 0.95f);
            Assert.That(strong, Is.GreaterThan(weak));
            Assert.That(PenaltyShootout.Chance(0.5f, 0.9f, 0.76f, 0.3f, 0.18f, 0.45f, 0.95f), Is.LessThan(PenaltyShootout.Chance(0.5f, 0.2f, 0.76f, 0.3f, 0.18f, 0.45f, 0.95f)));
        }

        [Test]
        public void EveryTiedCupMatch_HasExtraTimeAndAShootoutWithAWinner()
        {
            CareerSession s = OperationsTestsAccess.New();
            int guard = 0, target = s.Data.Season + 2;
            while (s.Data.Season < target && guard++ < 9000)
            {
                DayOutcome o = s.AdvanceDay();
                if (o == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                    s.Data.Manager.Popularity = 100;
                }
                else if (o == DayOutcome.EventPending)
                {
                    s.ResolveEvent(0);
                }
            }

            var cups = s.Data.Fixtures.Where(f => f.IsPlayed && CareerSession.IsCup(f)).ToList();
            Assert.That(cups, Is.Not.Empty);
            var tied = cups.Where(f => f.HomeGoals == f.AwayGoals).ToList();
            Assert.That(tied, Is.Not.Empty, "con tantos cruces alguno termina empatado después de la prórroga");
            foreach (Fixture f in tied)
            {
                Assert.That(f.HomePenalties.HasValue && f.AwayPenalties.HasValue && f.HomePenalties != f.AwayPenalties, Is.True, "tanda con ganador");
                Assert.That(s.WentToExtraTime(f.Id), Is.True, "antes de los penales hubo prórroga");
            }

            Assert.That(cups.Count(f => s.WentToExtraTime(f.Id)), Is.GreaterThan(tied.Count - 1), "hay partidos que se definieron en la prórroga o en la tanda");
        }

        [Test]
        public void TheChosenTakers_GoToTheMatch_AndSurviveSaveAndLoad()
        {
            CareerSession s = OperationsTestsAccess.New();
            var ids = s.Squad(s.Data.UserClubId).Where(p => p.Position != Position.Goalkeeper).Take(4).Select(p => p.Id).ToList();
            Assert.That(s.HasChosenTakers(TakerDuty.Corners), Is.False);
            s.SetTakers(TakerDuty.Corners, new[] { ids[2], ids[2], -77, ids[0] });
            s.SetTakers(TakerDuty.FreeKicks, new[] { ids[3] });
            Assert.That(s.EffectiveTakers(TakerDuty.Corners).Take(2), Is.EqualTo(new[] { ids[2], ids[0] }), "sin repetidos ni ajenos");
            Assert.That(s.EffectiveTakers(TakerDuty.Corners).Count, Is.EqualTo(s.Squad(s.Data.UserClubId).Count), "completado con el resto");
            Assert.That(s.HasChosenTakers(TakerDuty.Penalties), Is.False);

            s.SyncData();
            var buffer = new System.IO.MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            CareerData loaded = CareerFile.Read(buffer);
            Assert.That(loaded.Ops.CornerOrder, Is.EqualTo(new[] { ids[2], ids[0] }));
            Assert.That(loaded.Ops.FreeKickOrder, Is.EqualTo(new[] { ids[3] }));
            Assert.That(loaded.Ops.PenaltyOrder, Is.Empty);

            MatchTeamSetup setup = s.TestSetup(s.Data.UserClubId);
            Assert.That(setup.Takers[(int)TakerDuty.Corners], Is.EqualTo(new[] { ids[2], ids[0] }), "llegan al partido");
            Assert.That(setup.Takers[(int)TakerDuty.Penalties], Is.Null, "sin elegir: automático");
        }

        [Test]
        public void TheSessionState_OffersScoutsAndPenaltyOrder_SurvivesSaveAndLoad()
        {
            CareerSession s = OperationsTestsAccess.New();
            var ids = s.Squad(s.Data.UserClubId).Take(6).Select(p => p.Id).ToList();
            s.SetPenaltyOrder(ids.AsEnumerable().Reverse());
            Player other = s.Data.Players.Values.First(p => p.ClubId.HasValue && p.ClubId != s.Data.UserClubId);
            s.SendScout(other.Id);
            s.SyncData();
            Assert.That(s.Data.Ops.Blobs["scouts"], Does.Contain(other.Id.ToString()));
            var buffer = new System.IO.MemoryStream();
            CareerFile.Write(buffer, s.Data);
            buffer.Position = 0;
            CareerData loaded = CareerFile.Read(buffer);
            Assert.That(loaded.Ops.PenaltyOrder, Is.EqualTo(ids.AsEnumerable().Reverse().ToList()));
            Assert.That(loaded.Ops.Blobs["scouts"], Is.EqualTo(s.Data.Ops.Blobs["scouts"]));
        }

        [Test]
        public void ANewCareer_StartsWithYoungstersInTheReserveOfEveryClub()
        {
            CareerSession s = OperationsTestsAccess.New();
            List<Player> mine = s.ReserveSquad(s.Data.UserClubId);
            Assert.That(mine.Count, Is.GreaterThan(5), "la reserva del usuario no está vacía");
            Assert.That(mine.All(p => p.AgeOn(s.Data.Today) >= 15 && p.AgeOn(s.Data.Today) <= 20), Is.True);
            Assert.That(s.Data.Clubs.All(c => s.ReserveSquad(c.Id).Count > 0), Is.True, "todos los clubes");
            Assert.That(s.Squad(s.Data.UserClubId).Count, Is.GreaterThanOrEqualTo(15), "la reserva no se mezcla con el plantel de primera");
        }

        [Test]
        public void AFreeAgent_AcceptsAFairOffer_AndCountersAnInsultingOne()
        {
            CareerSession s = OperationsTestsAccess.New();
            s.Data.Finances[s.Data.UserClubId].WeeklyWageBudget = long.MaxValue / 4;
            Player free = s.Data.Players.Values.Where(p => s.IsFreeAgent(p) && !s.IsForeign(p)).OrderByDescending(p => p.Attributes[AttributeId.Finishing]).First();
            RenewalDemand want = s.FreeAgentDemand(free);
            CareerSession.FreeAgentReply low = s.NegotiateFreeAgent(free.Id, want.Wage / 4, 1, PlayingTimePromise.Backup);
            Assert.That(low.Outcome, Is.EqualTo(ContractOutcome.Unhappy), "una oferta muy baja se contesta con lo que pide");
            Assert.That(low.CounterWage, Is.EqualTo(want.Wage));
            Assert.That(free.ClubId.HasValue, Is.False);
            CareerSession.FreeAgentReply fair = s.NegotiateFreeAgent(free.Id, low.CounterWage, low.CounterYears, low.CounterRole);
            Assert.That(fair.Outcome, Is.EqualTo(ContractOutcome.Accepted));
            Assert.That(free.ClubId, Is.EqualTo(s.Data.UserClubId));
            Assert.That(free.Contract.WeeklyWage, Is.EqualTo(want.Wage));
        }

        [Test]
        public void TheRetiredList_SurvivesTheTextCodec()
        {
            var ops = new OperationsState();
            ops.Retired.Add(7);
            ops.Retired.Add(300);
            Assert.That(OperationsState.Parse(ops.Serialize()).Retired, Is.EquivalentTo(new[] { 7, 300 }));
        }
    }

    internal static class OperationsTestsAccess
    {
        internal static CareerSession New() => CareerSessionTests.NewCareer(11);
    }
}
