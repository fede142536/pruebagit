using System.Collections.Generic;
using System;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Lo que rodea a cada partido de la carrera: árbitro, VAR, césped, viajes y altura (D-333 a D-336), y el torneo de reserva (D-337).</summary>
    public class MatchdayTests
    {
        private static CareerSession New(string club = "Boca Juniors", int seed = 5) =>
            CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, seed, new CareerConfigs(), false, null, 30);

        private static CareerSession RoundTrip(CareerSession s)
        {
            s.SyncData();
            var ms = new MemoryStream();
            CareerFile.Write(ms, s.Data);
            ms.Position = 0;
            return new CareerSession(CareerFile.Read(ms), new CareerConfigs());
        }

        private static void PlayUntil(CareerSession s, Func<bool> done, int days = 330)
        {
            for (int i = 0; i < days && !done(); i++)
            {
                switch (s.AdvanceDay())
                {
                    case DayOutcome.UserMatchToday: s.SimulateUserMatch(); break;
                    case DayOutcome.EventPending: s.Events.Resolve(0); break;
                }
            }
        }

        [Test]
        public void TheReferee_IsAlwaysTheSameForAMatch_AndChangesBetweenMatches()
        {
            CareerSession s = New();
            var league = s.Data.Fixtures.Where(f => s.HasVar(f)).Take(80).ToList();
            Assert.That(league.Select(f => s.RefereeOf(f).Name), Is.EqualTo(league.Select(f => s.RefereeOf(f).Name)));
            Assert.That(league.Select(f => s.RefereeOf(f).Name).Distinct().Count(), Is.GreaterThan(6));
            Assert.That(league.All(f => s.RefereeOf(f).Country == "Argentina"), Is.True);
            s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 3, new CareerConfigs(), false, null, 20);
            Fixture b = s.Data.Fixtures.First(f => !s.HasVar(f));
            Assert.That(s.Data.Club(b.HomeClubId).Division, Is.EqualTo(2), "en el Nacional B no hay VAR");
        }

        [Test]
        public void TheRefereeHistory_CountsTheMatchesOfTheUser_AndIsSaved()
        {
            CareerSession s = New();
            int played = 0;
            PlayUntil(s, () => (played = s.Data.Fixtures.Count(f => f.IsPlayed && (f.HomeClubId == s.Data.UserClubId || f.AwayClubId == s.Data.UserClubId))) >= 5);
            CareerSession back = RoundTrip(s);
            var all = s.Config.Match.Referees.Roster.Select(r => s.RefereeHistory(r.Name)).Where(r => r != null).ToList();
            Assert.That(all.Sum(r => r.Played), Is.GreaterThanOrEqualTo(played));
            Assert.That(all.All(r => back.RefereeHistory(r.Name).Played == r.Played && back.RefereeHistory(r.Name).Yellows == r.Yellows), Is.True);
        }

        [Test]
        public void ThePitch_WearsWithEveryHomeMatch_AndRecoversWithTime()
        {
            CareerSession s = New();
            PlayUntil(s, () => s.PitchWearOf(s.Data.UserClubId) > 0f);
            float worn = s.PitchWearOf(s.Data.UserClubId);
            Assert.That(worn, Is.GreaterThan(0.03f));
            Assert.That(RoundTrip(s).PitchWearOf(s.Data.UserClubId), Is.EqualTo(worn).Within(0.001f));
            s.AdvanceDay();
            Assert.That(s.PitchWearOf(s.Data.UserClubId), Is.LessThan(worn));
        }

        [Test]
        public void ABetterPitch_EndsTheYearLessWorn_AndNobodyPlaysOnMudAllYear()
        {
            CareerSession s = New();
            var bad = s.Data.Clubs.Where(c => c.Id % 2 == 0).Select(c => c.Id).ToList();
            foreach (Club c in s.Data.Clubs)
            {
                s.Data.Stadiums[c.Id].Pitch = c.Id % 2 == 0 ? PitchCondition.Bad : PitchCondition.Excellent;
            }

            double badSum = 0, goodSum = 0;
            int days = 0;
            float worst = 0f;
            PlayUntil(s, () =>
            {
                days++;
                badSum += bad.Average(id => s.PitchWearOf(id));
                goodSum += s.Data.Clubs.Where(c => c.Id % 2 != 0).Average(c => s.PitchWearOf(c.Id));
                worst = Math.Max(worst, s.Data.Clubs.Max(c => s.PitchWearOf(c.Id)));
                return s.Data.Today.Month == 10;
            });
            TestContext.WriteLine($"malo {badSum / days:0.000} excelente {goodSum / days:0.000} peor {worst:0.00}");
            Assert.That(badSum, Is.GreaterThan(goodSum * 2.0));
            Assert.That(goodSum / days, Is.LessThan(0.1));
            Assert.That(badSum / days, Is.InRange(0.12, 0.6));
        }

        [Test, Explicit("medición: cómo quedan las canchas de verdad en el año")]
        public void Measure_PitchesOfARealYear()
        {
            CareerSession s = New();
            int month = 0;
            PlayUntil(s, () =>
            {
                if (s.Data.Today.Month != month)
                {
                    month = s.Data.Today.Month;
                    float[] w = s.Data.Clubs.Select(c => s.PitchWearOf(c.Id)).OrderBy(x => x).ToArray();
                    TestContext.WriteLine($"malo mes {month}: mediana {w[15]:0.00} peor {w[29]:0.00} sobre 0,45: {w.Count(x => x >= 0.45f)} Boca {s.PitchWearOf(s.Data.UserClubId):0.00} campos {string.Join("", s.Data.Stadiums.Values.GroupBy(x => x.Pitch).Select(g => " " + g.Key + g.Count()))}");
                }

                return false;
            }, 340);
        }

        [Test]
        public void Reseeding_IsPaidOnce_AndBringsThePitchBack()
        {
            CareerSession s = New();
            Assert.That(s.Reseed(), Is.False, "impecable no hace falta");
            PlayUntil(s, () => s.PitchWearOf(s.Data.UserClubId) > 0f);
            s.Data.Finances[s.Data.UserClubId].Record(s.Data.Today, FinanceCategory.Prizes, s.ReseedCost * 2);
            long before = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.Reseed(), Is.True);
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(before - s.ReseedCost));
            Assert.That(s.Reseed(), Is.False, "ya se está haciendo");
            Assert.That(RoundTrip(s).ReseedDaysLeft, Is.EqualTo(s.ReseedDaysLeft));
            PlayUntil(s, () => s.ReseedDaysLeft == 0, 40);
            Assert.That(s.ReseedDaysLeft, Is.Zero);
            Assert.That(s.Inbox.Chronological.Any(n => n.Key == "news.pitch_fresh"), Is.True);
        }

        [Test]
        public void EveryListedClub_IsInTheRightPlace()
        {
            var t = new TravelConfig();
            TravelPlace home = t.PlaceOf("Boca Juniors", null);
            Assert.That(home.City, Is.EqualTo("Buenos Aires"));
            Assert.That(home.KmTo(t.PlaceOf("LDU Quito", "Ecuador")), Is.InRange(4100f, 4600f));
            Assert.That(home.KmTo(t.PlaceOf("Belgrano", null)), Is.InRange(600f, 700f));
            Assert.That(t.PlaceOf("Bolívar", "Bolivia").Altitude, Is.GreaterThan(3500f));
            Assert.That(t.PlaceOf("Un club nuevo", "Paraguay").City, Is.EqualTo("Asunción"));
            Assert.That(t.Places.All(p => home.KmTo(p) < 8000f && p.Altitude >= 0f && p.City.Length > 0), Is.True);
            foreach (ForeignClub c in new ContinentalConfig().Clubs)
            {
                Assert.That(t.PlaceOf(c.Name, c.Country), Is.Not.SameAs(t.Home), c.Name);
            }

        }

        [Test]
        public void ALongTrip_TiresTheVisitor_AndACharterHelps()
        {
            var energy = new float[2];
            foreach (TripPlan plan in new[] { TripPlan.Normal, TripPlan.Charter })
            {
                CareerSession s = New();
                PlayUntil(s, () => s.NextTrip() is TripInfo t && t.Km > 900 && t.CanChange);
                TripInfo trip = s.NextTrip();
                Assert.That(trip, Is.Not.Null);
                Assert.That(trip.Loss[1], Is.LessThan(trip.Loss[0]));
                Assert.That(trip.Cost[1], Is.GreaterThan(0));
                s.Data.Finances[s.Data.UserClubId].Record(s.Data.Today, FinanceCategory.Prizes, trip.Cost[1] * 2);
                Assert.That(s.SetTripPlan(plan), Is.True);
                Assert.That(RoundTrip(s).NextTrip().Plan, Is.EqualTo(plan));
                foreach (PlayerCondition c in s.Data.Conditions.Values)
                {
                    c.Fitness = 1f;
                    c.InjuryDays = 0;
                }

                for (int i = 0; i < 30 && s.Data.Today < trip.Match.Date; i++)
                {
                    if (s.AdvanceDay() == DayOutcome.EventPending) { s.Events.Resolve(0); s.AdvanceDay(); }
                }

                energy[(int)plan] = s.Squad(s.Data.UserClubId).Where(p => s.Data.Conditions[p.Id].Available).Average(p => s.Data.Conditions[p.Id].Fitness);
            }

            Assert.That(energy[1] - energy[0], Is.GreaterThan(0.01f), "con el chárter llegan más enteros");
            Assert.That(energy[0], Is.LessThan(0.98f));
        }

        [Test]
        public void AtAltitude_TheVisitorTiresMore_UnlessItLivesThere()
        {
            var cfg = new CareerConfigs();
            float Drain(string club, int seed)
            {
                CareerSession s = New(club, seed);
                ContinentalCup cup = s.UserCup();
                if (cup == null)
                {
                    return 0f;
                }

                foreach (ContinentalTeam t in cup.Teams.Where(t => t.ClubId < 0))
                {
                    t.Name = "Bolívar";
                    t.Country = "Bolivia";
                }

                foreach (Club c in s.Data.ForeignClubs.Values)
                {
                    c.Name = "Bolívar";
                    c.Country = "Bolivia";
                }

                PlayUntil(s, () => s.PendingUserFixture == null && s.NextOfficialMatch() is Fixture f && s.IsContinental(f) && f.HomeClubId < 0);
                TripInfo trip = s.NextTrip();
                Assert.That(trip.Altitude, Is.GreaterThan(3000));
                Assert.That(trip.AltitudeDrain[(int)TripPlan.Early], Is.LessThan(trip.AltitudeDrain[0]));
                for (int i = 0; i < 40 && s.PendingUserFixture == null; i++)
                {
                    if (s.AdvanceDay() == DayOutcome.EventPending) { s.Events.Resolve(0); }
                }

                Assert.That(s.PendingIsContinental, Is.True);
                s.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
                Assert.That(home.StaminaDrain, Is.EqualTo(1f));
                Assert.That(s.ConditionsOf(s.PendingUserFixture).Altitude, Is.GreaterThan(3000f));
                Assert.That(s.RefereeOf(s.PendingUserFixture).Country, Is.Not.EqualTo("Argentina"));
                return away.StaminaDrain;
            }

            Assert.That(Drain("Boca Juniors", 5), Is.GreaterThan(1.3f));
            Assert.That(cfg.Match.Altitude.Strain(3640f), Is.GreaterThan(0.9f));
        }

        [Test]
        public void TheReserveLeague_IsPlayedByRealKids_AndHasAChampion()
        {
            CareerSession s = New();
            CareerSession back = null;
            PlayUntil(s, () =>
            {
                if (back == null && s.ReserveRoundPlayed == 8)
                {
                    back = RoundTrip(s);
                    Assert.That(back.ReserveTable().Select(x => (x.ClubId, x.Points)), Is.EqualTo(s.ReserveTable().Select(x => (x.ClubId, x.Points))));
                    Assert.That(back.ReserveScorers(10).Select(x => (x.Player.Id, x.Goals)), Is.EqualTo(s.ReserveScorers(10).Select(x => (x.Player.Id, x.Goals))));
                }

                return s.ReserveRounds > 0 && s.ReserveRoundPlayed == s.ReserveRounds;
            }, 360);
            Assert.That(back, Is.Not.Null);
            TestContext.WriteLine($"fechas {s.ReserveRoundPlayed}/{s.ReserveRounds} al {s.Data.Today:dd/MM}; goleador {s.ReserveScorers(1)[0].Goals}");
            Assert.That(s.ReserveRoundPlayed, Is.EqualTo(s.ReserveRounds), "entra en el año");
            Assert.That(s.ReserveTable().Count, Is.EqualTo(s.Data.Clubs.Count(c => c.Division == s.UserDivision)));
            int goals = s.ReserveFixtures.Sum(f => f.HomeGoals.Value + f.AwayGoals.Value);
            Assert.That(goals / (float)s.ReserveFixtures.Count, Is.InRange(2f, 3.6f));
            Assert.That(s.ReserveScorers(1)[0].Goals, Is.InRange(8, 40));
            List<ReserveScorer> all = s.ReserveScorers(int.MaxValue);
            float kids = all.Where(x => s.Data.Conditions[x.Player.Id].InReserve || x.Player.AgeOn(s.Data.Today) <= s.MaxReserveAge + 1).Sum(x => x.Goals) / (float)all.Sum(x => x.Goals);
            TestContext.WriteLine($"goles de los chicos: {kids:P0}");
            Assert.That(kids, Is.GreaterThan(0.5f), "los hacen sobre todo los chicos, no los suplentes de primera");
            Assert.That(s.Inbox.Chronological.Any(n => n.Key == "news.reserve_champion" || n.Key == "news.reserve_title"), Is.True);
        }

        [Test]
        public void AKidWhoScores_AsksForAPlace()
        {
            CareerSession s = New();
            Player p = s.ReserveSquad(s.Data.UserClubId).OrderByDescending(x => PlayerRatings.Overall(x.Attributes, x.Position)).First();
            Assert.That(s.AsksForPlace(s.Squad(s.Data.UserClubId)[0]), Is.EqualTo(ReserveCase.None), "los de primera ya están");
            foreach (AttributeId id in AttributeSet.All)
            {
                p.Attributes[id] = 95;
            }

            Assert.That(s.AsksForPlace(p), Is.EqualTo(ReserveCase.Ready));
        }

        [Test]
        public void ASaveFromBefore_WorksWithoutAnyOfThis()
        {
            CareerSession s = New();
            s.SyncData();
            foreach (string key in new[] { "pitchwear", "reseed", "tripslow", "trip", "referees", "resleague", "resgoals", "resseason" })
            {
                s.Data.Ops.Blobs.Remove(key);
            }

            var ms = new MemoryStream();
            CareerFile.Write(ms, s.Data);
            ms.Position = 0;
            var old = new CareerSession(CareerFile.Read(ms), new CareerConfigs());
            PlayUntil(old, () => old.ReserveRoundPlayed >= 2);
            Assert.That(old.ReserveRoundPlayed, Is.EqualTo(2));
        }
    }
}
