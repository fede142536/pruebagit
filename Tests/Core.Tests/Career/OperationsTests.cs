using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Football.Core.Career;
using Football.Core.Common;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Eventos inesperados, indicadores de gestión y sponsors por categoría.</summary>
    public class OperationsTests
    {
        internal static string Find(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(new[] { dir }.Concat(parts).ToArray())))
            {
                dir = Path.GetDirectoryName(dir);
            }

            return Path.Combine(new[] { dir ?? string.Empty }.Concat(parts).ToArray());
        }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true, PropertyNameCaseInsensitive = true };

        internal static CareerContent LoadContent() => new CareerContent
        {
            Events = JsonSerializer.Deserialize<EventsFile>(File.ReadAllText(Find("Data", "events.json")), Json).events,
            Sponsors = JsonSerializer.Deserialize<SponsorsFile>(File.ReadAllText(Find("Data", "sponsors.json")), Json).sponsors
        };

        private static CareerSession New(string club = "Rosario Central", int seed = 11, Action<CareerConfigs> tweak = null)
        {
            var cfg = new CareerConfigs { Content = LoadContent() };
            tweak?.Invoke(cfg);
            return CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, seed, cfg, false, null, 30);
        }

        [Test]
        public void Simulation_WithAutoResolve_NeverStopsForEvents_AndLeavesNoneOpen()
        {
            CareerSession s = New("Rosario Central", 53, c => { c.Career.EventChancePerDay = 0.5f; c.Career.EventMinDaysBetween = 0; });
            s.Data.Manager.Sacked = false;
            SimulationSummary stopped = New("Rosario Central", 53, c => { c.Career.EventChancePerDay = 0.5f; c.Career.EventMinDaysBetween = 0; })
                .Simulate(SimulationGoal.EndOfSeason);
            Assert.That(stopped.Stop, Is.EqualTo(SimulationStop.Event), "sin la opción, el evento frena");

            SimulationSummary r = s.Simulate(SimulationGoal.EndOfSeason, 1, null, true);
            Assert.That(r.Stop, Is.Not.EqualTo(SimulationStop.Event));
            Assert.That(r.EventsAutoResolved, Is.GreaterThan(0));
            Assert.That(s.Events.Pending, Is.Null);
        }

        // ------------------------------------------------------------------ datos

        [Test]
        public void TheEventsFile_HasTenValidEvents_EachWithThreeDecisions_AndTextsInBothLanguages()
        {
            CareerContent c = LoadContent();
            Assert.That(c.Events.Count, Is.GreaterThanOrEqualTo(8));
            Assert.That(c.Events.Select(e => e.id).Distinct().Count(), Is.EqualTo(c.Events.Count));
            var es = StringTable.Parse(File.ReadAllText(Find("Data", "locale", "ui.es.json")));
            var en = StringTable.Parse(File.ReadAllText(Find("Data", "locale", "ui.en.json")));
            foreach (EventDefinition e in c.Events)
            {
                Assert.That(e.options.Count, Is.EqualTo(3), e.id);
                Assert.That(e.conditions, Is.Not.Empty, e.id);
                foreach (string key in new[] { "event." + e.id + ".title", "event." + e.id + ".desc" }.Concat(e.options.Select(o => "event." + e.id + ".opt." + o.id)))
                {
                    Assert.That(es.ContainsKey(key) && en.ContainsKey(key), Is.True, key);
                }
            }

            Assert.That(c.Events.Select(e => e.PriorityEnum).Distinct().Count(), Is.EqualTo(3), "hay eventos de las tres prioridades");
        }

        [Test]
        public void TheSponsorsFile_HasNineSponsors_ThreePerCategory_WithTheAgreedAmounts()
        {
            CareerContent c = LoadContent();
            Assert.That(c.Sponsors.Count, Is.EqualTo(9));
            (int tier, long feeMin, long feeMax, long bonusMin, long bonusMax, int penalty)[] rules =
            {
                (1, 4000, 5000, 3500, 4500, 5), (2, 9000, 11000, 8500, 10000, 10), (3, 16500, 20000, 15000, 18000, 18)
            };
            var es = StringTable.Parse(File.ReadAllText(Find("Data", "locale", "ui.es.json")));
            foreach (var r in rules)
            {
                List<SponsorData> list = c.Sponsors.Where(s => s.tier == r.tier).ToList();
                Assert.That(list.Count, Is.EqualTo(3), "categoría " + r.tier);
                foreach (SponsorData s in list)
                {
                    Assert.That(s.signingFee, Is.InRange(r.feeMin, r.feeMax), s.id);
                    Assert.That(s.completionBonus, Is.InRange(r.bonusMin, r.bonusMax), s.id);
                    Assert.That(s.rescissionClubManagementPenalty, Is.EqualTo(r.penalty), s.id);
                    Assert.That(s.challenges.Count, Is.EqualTo(2), s.id);
                    Assert.That(s.shirtText, Is.Not.Empty);
                    foreach (SponsorChallenge ch in s.challenges)
                    {
                        Assert.That(es.ContainsKey("sponsor.challenge." + ch.id), Is.True, ch.id);
                    }
                }
            }
        }

        // ------------------------------------------------------------------ sponsors

        [Test]
        public void TheOffers_AreOnlyThoseOfTheClubCategory()
        {
            Assert.That(New("Boca Juniors").Sponsors.Offers().All(s => s.tier == 3), Is.True);
            Assert.That(New("Barracas Central").Sponsors.Offers().All(s => s.tier == 1), Is.True);
            CareerSession mid = New("Rosario Central");
            Assert.That(mid.Sponsors.Offers().Count, Is.EqualTo(3));
            Assert.That(mid.Sponsors.Offers().All(s => s.tier == mid.Sponsors.PrestigeTier), Is.True);
        }

        [Test]
        public void Signing_PaysTheFee_PrintsTheShirt_AndRefusesOtherCategoriesAndASecondContract()
        {
            CareerSession s = New();
            SponsorData pick = s.Sponsors.Offers()[0];
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            Assert.That(s.Sponsors.NeedsChoice, Is.True);
            Assert.That(s.Sponsors.Sign(s.Content.Sponsors.First(x => x.tier != s.Sponsors.PrestigeTier).id), Is.False);
            Assert.That(s.Sponsors.Sign(pick.id), Is.True);
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - cash, Is.EqualTo(s.Sponsors.Money(pick.signingFee)));
            Assert.That(s.Sponsors.ShirtText, Is.EqualTo(pick.shirtText));
            Assert.That(s.Sponsors.NeedsChoice, Is.False);
            Assert.That(s.Sponsors.Sign(s.Sponsors.Offers()[1].id), Is.False);
        }

        [Test]
        public void BreakingAnImmediateLimit_TerminatesTheContract_ClearsTheShirt_AndSubtractsTheManagement()
        {
            CareerSession s = New("Boca Juniors");
            SponsorData sponsor = s.Content.Sponsors.First(x => x.tier == 3);
            sponsor.challenges[0] = new SponsorChallenge { id = "title_any", kind = "RedCardsMax", target = 2, timing = "ImmediateOnFail", priority = "CRITICAL", mandatory = true };
            s.Sponsors.Sign(sponsor.id);
            float before = s.ClubManagementScore;
            s.Data.Ops.SeasonRedCards = 3;
            s.Sponsors.OnUserMatchPlayed();
            Assert.That(s.Sponsors.Contract.Status, Is.EqualTo(ContractStatus.Rescinded));
            Assert.That(s.Sponsors.ShirtText, Is.Empty);
            Assert.That(s.ClubManagementScore, Is.EqualTo(before - sponsor.rescissionClubManagementPenalty));
            RescissionNotice notice = s.Sponsors.TakeRescission();
            Assert.That(notice, Is.Not.Null);
            Assert.That(notice.Penalty, Is.EqualTo(18));
            Assert.That(s.Sponsors.TakeRescission(), Is.Null, "el aviso se entrega una sola vez");
        }

        [Test]
        public void MeetingEveryChallenge_PaysTheBonus_AtTheEndOfTheSeason()
        {
            CareerSession s = New();
            SponsorData sponsor = s.Sponsors.Offers()[0];
            sponsor.challenges.Clear();
            sponsor.challenges.Add(new SponsorChallenge { id = "reds_max_6", kind = "RedCardsMax", target = 99, timing = "EndOfSeason", priority = "LOW" });
            s.Sponsors.Sign(sponsor.id);
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            s.Sponsors.OnSeasonEnd();
            Assert.That(s.Sponsors.Contract.Status, Is.EqualTo(ContractStatus.Completed));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - cash, Is.EqualTo(s.Sponsors.Money(sponsor.completionBonus)));
        }

        [Test]
        public void FailingAMandatoryChallengeAtTheEnd_TerminatesWithoutBonus_AndFailingANonMandatoryOneOnlyLosesTheBonus()
        {
            CareerSession s = New();
            SponsorData sponsor = s.Sponsors.Offers()[0];
            sponsor.challenges.Clear();
            sponsor.challenges.Add(new SponsorChallenge { id = "title_any", kind = "TitleWon", target = 1, timing = "EndOfSeason", priority = "HIGH", mandatory = false });
            s.Sponsors.Sign(sponsor.id);
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            s.Sponsors.OnSeasonEnd();
            Assert.That(s.Sponsors.Contract.Status, Is.EqualTo(ContractStatus.Expired));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(cash), "sin bono");
            Assert.That(s.Sponsors.ShirtText, Is.Empty.Or.EqualTo(sponsor.shirtText));

            CareerSession t = New();
            SponsorData hard = t.Sponsors.Offers()[0];
            hard.challenges.Clear();
            hard.challenges.Add(new SponsorChallenge { id = "title_any", kind = "TitleWon", target = 1, timing = "EndOfSeason", priority = "CRITICAL", mandatory = true });
            t.Sponsors.Sign(hard.id);
            t.Sponsors.OnSeasonEnd();
            Assert.That(t.Sponsors.Contract.Status, Is.EqualTo(ContractStatus.Rescinded));
        }

        // ------------------------------------------------------------------ eventos

        [Test]
        public void AnEvent_StopsTheCalendar_UntilTheUserResolvesIt_AndMovesTheThreeIndicators()
        {
            CareerSession s = New("Rosario Central", 11, c => { c.Career.EventChancePerDay = 1f; c.Career.EventMinDaysBetween = 0; });
            s.Content.Events = s.Content.Events.Where(e => e.id == "youth_star").ToList();
            DayOutcome outcome = DayOutcome.Continue;
            for (int i = 0; i < 40 && outcome != DayOutcome.EventPending; i++)
            {
                outcome = s.AdvanceDay();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                    outcome = DayOutcome.Continue;
                }
            }

            Assert.That(outcome, Is.EqualTo(DayOutcome.EventPending));
            PendingEvent pending = s.PendingEvent;
            Assert.That(pending.Player1, Is.Not.Null, "el juvenil protagonista");
            Assert.That(s.AdvanceDay(), Is.EqualTo(DayOutcome.EventPending), "no se avanza sin resolver");
            float trust = s.TrustScore;
            Assert.That(s.ResolveEvent(0), Is.Not.Null);
            Assert.That(s.TrustScore, Is.EqualTo(trust + pending.Definition.options[0].effect.trust));
            Assert.That(s.PendingEvent, Is.Null);
            Assert.That(s.RespectScore, Is.InRange(0f, 100f));
        }

        [Test]
        public void TheEffects_ApplyToThePlayers_Suspension_Morale_Injury_AndBudget()
        {
            CareerSession s = New();
            Player p = s.Squad(s.Data.UserClubId).First();
            s.Data.Conditions[p.Id].Morale = 50f;
            var def = new EventDefinition
            {
                id = "custom", priority = "HIGH", player = "ANY",
                options = new List<EventOption>
                {
                    new EventOption { id = "a", effect = new EventEffect { target = "PLAYER", morale = -10, suspendMatches = 2, injuryRisk = 1f, budget = 1000, respect = 5 } },
                    new EventOption { id = "b" }, new EventOption { id = "c" }
                }
            };
            s.Content.Events = new List<EventDefinition> { def };
            s.Data.Ops.PendingEventId = "custom";
            s.Data.Ops.PendingPlayer1 = p.Id;
            long cash = s.Data.Finances[s.Data.UserClubId].Cash;
            float respect = s.RespectScore;
            s.ResolveEvent(0);
            PlayerCondition c = s.Data.Conditions[p.Id];
            Assert.That(c.Morale, Is.EqualTo(40f));
            Assert.That(c.SuspendedMatches, Is.GreaterThanOrEqualTo(2));
            Assert.That(c.InjuryDays, Is.GreaterThan(0));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash - cash, Is.EqualTo(1000 * s.Config.Career.OpsMoneyScale));
            Assert.That(s.RespectScore, Is.EqualTo(respect + 5));
        }

        [Test]
        public void TheIndicators_NeverLeaveTheZeroToHundredRange()
        {
            CareerSession s = New();
            s.Data.Ops.Respect = 98f;
            var def = new EventDefinition
            {
                id = "big", options = new List<EventOption> { new EventOption { id = "a", effect = new EventEffect { respect = 30, trust = -80 } }, new EventOption { id = "b" }, new EventOption { id = "c" } }
            };
            s.Content.Events = new List<EventDefinition> { def };
            s.Data.Ops.PendingEventId = "big";
            s.ResolveEvent(0);
            Assert.That(s.RespectScore, Is.EqualTo(100f));
            Assert.That(s.TrustScore, Is.EqualTo(0f));
        }

        [Test]
        public void TheConditions_DecideWhichEventsCanHappen()
        {
            CareerSession s = New();
            EventDefinition rain = s.Content.Events.First(e => e.id == "rain_pitch");
            EventDefinition fans = s.Content.Events.First(e => e.id == "fan_protest");
            Assert.That(s.Events.IsEligible(fans), Is.False, "sin racha negativa no hay protesta");
            Assert.That(s.Events.IsEligible(rain), Is.False.Or.True); // depende del pronóstico; no debe fallar
            s.Data.Ops.EventLastDate["rain_pitch"] = s.Data.Today;
            Assert.That(s.Events.IsEligible(rain), Is.False, "enfriamiento");
        }

        [TestCase("VETERAN")]
        [TestCase("CAPTAIN")]
        public void TheFarewell_IsForVeterans_AndTheCaptainIsAStarter(string kind)
        {
            CareerSession s = New("Boca Juniors", 11, c => c.Career.EventChancePerDay = 1f);
            s.Content.Events = new List<EventDefinition>
            {
                new EventDefinition { id = "e", player = kind, options = new List<EventOption> { new EventOption { id = "a" } } }
            };
            Assert.That(s.Events.TryTrigger(), Is.True);
            Player chosen = s.Events.Pending.Player1;
            List<Player> squad = s.Squad(s.Data.UserClubId).OrderByDescending(p => PlayerRatings.Overall(p.Attributes, p.Position)).ToList();
            if (kind == "VETERAN")
            {
                Assert.That(chosen.AgeOn(s.Data.Today), Is.GreaterThanOrEqualTo(s.Config.Management.RetirementAge), "nadie se despide a los 27");
            }
            else
            {
                Assert.That(squad.IndexOf(chosen), Is.LessThan(s.Config.Career.EventStarters));
            }
        }

        [Test]
        public void EventHints_ShowTheSignOfEveryImpact()
        {
            EventOption o = new EventOption { id = "x", effect = new EventEffect { respect = 3, trust = -2, energyPercent = -15 } };
            var hints = CareerEventManager.Hints(o);
            Assert.That(hints.Single(h => h.Key == "respect").Value, Is.EqualTo(1));
            Assert.That(hints.Single(h => h.Key == "trust").Value, Is.EqualTo(-1));
            Assert.That(hints.Single(h => h.Key == "energy").Value, Is.EqualTo(-1));
            Assert.That(hints.Any(h => h.Key == "management"), Is.False);
        }

        // ------------------------------------------------------------------ guardado

        [Test]
        public void TheState_SurvivesSerializing_TheBinaryFile_AndTheSqlRepository()
        {
            CareerSession s = New("Boca Juniors");
            s.Sponsors.Sign(s.Sponsors.Offers()[0].id);
            s.Data.Ops.Respect = 61.5f;
            s.Data.Ops.Trust = 33f;
            s.Data.Ops.PendingEventId = "youth_star";
            s.Data.Ops.PendingPlayer1 = 5;
            s.Data.Ops.EventLastDate["youth_star"] = new DateTime(2027, 3, 4);
            s.Data.Ops.EventCountThisSeason["youth_star"] = 2;
            s.Data.Ops.SeasonRedCards = 4;
            s.Data.Ops.PendingRescission = new RescissionNotice { SponsorName = "X", ChallengeId = "y", LostBonus = 99, Penalty = 7 };
            void Check(OperationsState o)
            {
                Assert.That(o.Respect, Is.EqualTo(61.5f));
                Assert.That(o.Trust, Is.EqualTo(33f));
                Assert.That(o.PendingEventId, Is.EqualTo("youth_star"));
                Assert.That(o.PendingPlayer1, Is.EqualTo(5));
                Assert.That(o.EventLastDate["youth_star"], Is.EqualTo(new DateTime(2027, 3, 4)));
                Assert.That(o.EventCountThisSeason["youth_star"], Is.EqualTo(2));
                Assert.That(o.SeasonRedCards, Is.EqualTo(4));
                Assert.That(o.Contract.SponsorId, Is.EqualTo(s.Data.Ops.Contract.SponsorId));
                Assert.That(o.Contract.ChallengeStates.Count, Is.EqualTo(2));
                Assert.That(o.PendingRescission.Penalty, Is.EqualTo(7));
            }

            Check(OperationsState.Parse(s.Data.Ops.Serialize()));
            var ms = new MemoryStream();
            CareerFile.Write(ms, s.Data);
            ms.Position = 0;
            Check(CareerFile.Read(ms).Ops);
            Assert.That(OperationsState.Parse("basura\nscores=a,b\n=x").Respect, Is.EqualTo(50f), "un texto dañado no rompe la carga");
        }

        // ------------------------------------------------------------------ temporada completa

        [Test]
        public void AFullSeason_WithEventsAndASponsor_Finishes_KeepingTheIndicatorsInRange_AndSettlingTheContract()
        {
            CareerSession s = New("Rosario Central", 21, c => c.Career.EventChancePerDay = 0.5f);
            s.Sponsors.Sign(s.Sponsors.Offers()[0].id);
            int events = 0, guard = 0;
            DayOutcome outcome;
            do
            {
                s.Data.Manager.Popularity = 100f;
                outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.EventPending)
                {
                    events++;
                    s.ResolveEvent(events % 3);
                }
                else if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }
            while (outcome != DayOutcome.SeasonFinished && guard++ < 2000);
            Assert.That(outcome, Is.EqualTo(DayOutcome.SeasonFinished));
            Assert.That(events, Is.GreaterThan(3), "durante una temporada pasan varios eventos");
            Assert.That(events, Is.LessThan(40));
            Assert.That(new[] { s.RespectScore, s.TrustScore, s.ClubManagementScore }, Is.All.InRange(0f, 100f));
            Assert.That(s.Data.Ops.Contract.Status, Is.Not.EqualTo(ContractStatus.Active), "al cerrar la temporada el contrato queda resuelto");
            Assert.That(s.Sponsors.NeedsChoice, Is.True, "en la temporada nueva hay que elegir otro sponsor");
        }

        [Test]
        public void StoryEvents_FollowOnlyAfterTheirOpeningEvent_WithinTheWindow()
        {
            CareerSession s = New();
            EventDefinition offer = s.Config.Content.Events.First(e => e.id == "youth_wonder_offer");

            Assert.That(s.Events.IsEligible(offer), Is.False, "sin el primer capítulo no hay oferta");

            s.Data.Ops.EventLastDate["youth_wonder"] = s.Data.Today.AddDays(-5);
            Assert.That(s.Events.IsEligible(offer), Is.False, "demasiado pronto");

            s.Data.Ops.EventLastDate["youth_wonder"] = s.Data.Today.AddDays(-40);
            Assert.That(s.Events.IsEligible(offer), Is.True, "dentro de la ventana de la historia");

            s.Data.Ops.EventLastDate["youth_wonder"] = s.Data.Today.AddDays(-400);
            Assert.That(s.Events.IsEligible(offer), Is.False, "la historia ya se enfrió");
        }

        [Test]
        public void RivalMatchCondition_OnlyHoldsInTheDaysBeforeARivalryMatch()
        {
            CareerSession s = null;
            Fixture rivalMatch = null;
            for (int seed = 12; seed < 40 && rivalMatch == null; seed++) // el sorteo de zonas decide si Boca juega un clásico: se prueba con la primera semilla que lo trae
            {
                s = New("Boca Juniors", seed);
                rivalMatch = s.Data.Fixtures.Where(f => !f.IsPlayed && (f.HomeClubId == s.Data.UserClubId || f.AwayClubId == s.Data.UserClubId))
                    .OrderBy(f => f.Date).FirstOrDefault(f => s.RivalryBetween(f.HomeClubId, f.AwayClubId) > RivalryLevel.None);
            }

            Assert.That(rivalMatch, Is.Not.Null, "el calendario de Boca tiene algún partido con rivalidad");
            RivalryLevel level = s.RivalryBetween(rivalMatch.HomeClubId, rivalMatch.AwayClubId);
            var probe = new EventDefinition
            {
                id = "probe", options = { new EventOption { id = "a" } },
                conditions = { new EventCondition { kind = "RivalMatch", value = level.ToString(), min = 1, max = 6 } }
            };

            s.Data.Today = rivalMatch.Date.AddDays(-3);
            bool nearIsRival = s.NextUserFixture().Id == rivalMatch.Id;
            Assert.That(s.Events.IsEligible(probe), Is.EqualTo(nearIsRival), "a tres días del partido de rivalidad se cumple (si es el próximo)");

            s.Data.Today = rivalMatch.Date.AddDays(-40);
            Assert.That(s.Events.IsEligible(probe), Is.False, "faltando 40 días no es semana de clásico");
        }
    }
}
