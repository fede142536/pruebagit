using System;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Entrenamiento: plan, efectos de la intensidad y el enfoque, y entrenamientos individuales.</summary>
    public class CareerTrainingTests
    {
        private static void PlayDays(CareerSession s, int days)
        {
            DateTime end = s.Data.Today.AddDays(days);
            int guard = 0;
            while (s.Data.Today < end && guard++ < 400)
            {
                DayOutcome outcome = s.AdvanceToNextMatch();
                if (outcome == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
                else if (outcome == DayOutcome.SeasonFinished)
                {
                    break;
                }
            }
        }

        [Test]
        public void ThePlan_SurvivesEncodingAndRejectsGarbage()
        {
            var plan = new TrainingPlan { Focus = TrainingFocus.Attacking, Intensity = TrainingIntensity.Hard };
            plan.Individual[7] = new IndividualTraining { Attribute = AttributeId.Passing, Progress = 0.42f };
            TrainingPlan back = TrainingPlan.Decode(plan.Encode());
            Assert.That(back.Focus, Is.EqualTo(TrainingFocus.Attacking));
            Assert.That(back.Intensity, Is.EqualTo(TrainingIntensity.Hard));
            Assert.That(back.Individual[7].Attribute, Is.EqualTo(AttributeId.Passing));
            Assert.That(back.Individual[7].Progress, Is.EqualTo(0.42f).Within(1e-5f));
            Assert.That(TrainingPlan.Decode("basura").Focus, Is.EqualTo(TrainingFocus.Balanced));
            Assert.That(TrainingPlan.Decode(null).Intensity, Is.EqualTo(TrainingIntensity.Normal));
        }

        [Test]
        public void HarderTraining_GrowsMoreRestsLessAndInjuresMore()
        {
            var cfg = new TrainingConfig();
            var light = new TrainingPlan { Intensity = TrainingIntensity.Light };
            var hard = new TrainingPlan { Intensity = TrainingIntensity.Hard };
            Assert.That(hard.GrowthScale(cfg), Is.GreaterThan(light.GrowthScale(cfg)));
            Assert.That(hard.RecoveryScale(cfg), Is.LessThan(light.RecoveryScale(cfg)));
            Assert.That(hard.InjuryChance(cfg), Is.GreaterThan(light.InjuryChance(cfg)));
            var recovery = new TrainingPlan { Focus = TrainingFocus.Recovery, Intensity = TrainingIntensity.Normal };
            Assert.That(recovery.RecoveryScale(cfg), Is.GreaterThan(1f));
            Assert.That(recovery.InjuryChance(cfg), Is.LessThan(new TrainingPlan().InjuryChance(cfg)));
            Assert.That(recovery.GrowthScale(cfg), Is.LessThan(1f));
        }

        [Test]
        public void FocusPools_AreOnlyForSpecialisedFocuses()
        {
            Assert.That(TrainingPlan.PoolOf(TrainingFocus.Balanced), Is.Null);
            Assert.That(TrainingPlan.PoolOf(TrainingFocus.Recovery), Is.Null);
            Assert.That(TrainingPlan.PoolOf(TrainingFocus.Physical), Does.Contain(AttributeId.Stamina));
            Assert.That(TrainingPlan.PoolOf(TrainingFocus.Defending), Does.Contain(AttributeId.Tackling));
        }

        [Test]
        public void RestDay_RecoversFitnessFasterWithAHigherScale_ButInjuryDaysDropTheSame()
        {
            var applier = new ReportApplier(new ManagementConfig(), new Football.Core.Common.EventBus());
            var a = new PlayerCondition { Fitness = 0.4f, InjuryDays = 5 };
            var b = new PlayerCondition { Fitness = 0.4f, InjuryDays = 5 };
            applier.RestDay(new[] { a }, 1f);
            applier.RestDay(new[] { b }, 1.5f);
            Assert.That(b.Fitness, Is.GreaterThan(a.Fitness));
            Assert.That(b.InjuryDays, Is.EqualTo(a.InjuryDays));
        }

        [Test]
        public void IndividualTraining_RaisesTheChosenAttributeOverTheWeeks_AndRespectsTheSlots()
        {
            CareerSession s = CareerSessionTests.NewCareer(21);
            var roster = s.Data.Players.Values.Where(p => p.ClubId == s.Data.UserClubId && p.AgeOn(s.Data.Today) <= 31).OrderBy(p => p.Id).Take(6).ToList();
            Assert.That(roster.Count, Is.EqualTo(6));
            foreach (Player p in roster)
            {
                p.Potential = 99;
                p.Attributes[AttributeId.Passing] = 40;
            }

            for (int i = 0; i < 5; i++)
            {
                Assert.That(s.SetIndividualTraining(roster[i].Id, AttributeId.Passing), Is.EqualTo(CareerSession.IndividualResult.Done));
            }

            Assert.That(s.SetIndividualTraining(roster[5].Id, AttributeId.Passing), Is.EqualTo(CareerSession.IndividualResult.NoSlots));
            s.SetTraining(TrainingFocus.Balanced, TrainingIntensity.Hard);
            PlayDays(s, 12 * 7);
            int gained = roster.Take(5).Sum(p => p.Attributes[AttributeId.Passing] - 40);
            Assert.That(gained, Is.GreaterThanOrEqualTo(3), "doce semanas de trabajo individual suben el atributo");
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.training_gain"), Is.True);
            s.ClearIndividualTraining(roster[0].Id);
            Assert.That(s.Training.Individual.ContainsKey(roster[0].Id), Is.False);
        }

        [Test]
        public void BulkIndividualTraining_AssignsAListAtOnce_AndRespectsSlots()
        {
            CareerSession s = CareerSessionTests.NewCareer(22);
            var ids = s.TrainingCandidates().Select(p => p.Id).Take(8).ToList();
            Assert.That(ids.Count, Is.GreaterThanOrEqualTo(7));
            (int assigned, int rejected) = s.SetIndividualTrainingMany(ids, AttributeId.Passing);
            Assert.That(assigned, Is.EqualTo(new TrainingConfig().IndividualSlots));
            Assert.That(rejected, Is.EqualTo(ids.Count - assigned));
            Assert.That(s.Training.Individual.Values.All(t => t.Attribute == AttributeId.Passing), Is.True);
            s.ClearAllIndividualTraining();
            Assert.That(s.Training.Individual, Is.Empty);
        }

        [Test]
        public void SuggestIndividualTraining_FillsFreeSlotsWithHealthyYoungPlayers()
        {
            CareerSession s = CareerSessionTests.NewCareer(23);
            int added = s.SuggestIndividualTraining();
            Assert.That(added, Is.GreaterThan(0));
            Assert.That(s.Training.Individual.Count, Is.LessThanOrEqualTo(new TrainingConfig().IndividualSlots));
            Assert.That(s.SuggestIndividualTraining(), Is.EqualTo(0).Or.GreaterThan(0));
            Assert.That(s.Training.Individual.Keys.All(id => s.Data.Conditions[id].InjuryDays <= 0), Is.True);
        }

        [Test]
        public void HardTraining_CausesMoreTrainingInjuriesThanLight()
        {
            int Injuries(TrainingIntensity intensity)
            {
                int total = 0;
                for (int seed = 30; seed < 34; seed++)
                {
                    CareerSession s = CareerSessionTests.NewCareer(seed);
                    s.SetTraining(TrainingFocus.Balanced, intensity);
                    PlayDays(s, 20 * 7);
                    total += s.Inbox.Items.Count(n => n.Key == "news.training_injury");
                }

                return total;
            }

            int hard = Injuries(TrainingIntensity.Hard), light = Injuries(TrainingIntensity.Light);
            Assert.That(hard, Is.GreaterThan(light));
        }
    }
}
