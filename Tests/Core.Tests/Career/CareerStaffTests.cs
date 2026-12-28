using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Cuerpo técnico del usuario: puestos, candidatos, despidos, cursos y lo que le aporta al plantel (D-332).</summary>
    public class CareerStaffTests
    {
        private static CareerSession New() => CareerSessionTests.NewCareer();

        private static ClubFinances Money(CareerSession s) => s.Data.Finances[s.Data.UserClubId];

        private static void Set(CareerSession s, StaffRole role, int ability) => s.StaffIn(role).Ability = ability;

        [Test]
        public void NewCareer_HasEveryBasicRoleFilled_AndCandidatesForAll()
        {
            CareerSession s = New();
            foreach (StaffRole role in CareerSession.ManagedRoles)
            {
                Assert.That(s.StaffIn(role) != null, Is.EqualTo(role != StaffRole.Psychologist), role.ToString());
                Assert.That(s.StaffCandidates(role), Has.Count.EqualTo(new StaffConfig().CandidatesPerRole), role.ToString());
            }

            Assert.That(s.Data.Staff.Select(x => x.Id).Distinct().Count(), Is.EqualTo(s.Data.Staff.Count), "identificadores sin repetir");
            Assert.That(s.WeeklyWages(s.Data.UserClubId), Is.LessThanOrEqualTo(Money(s).WeeklyWageBudget), "los puestos nuevos no pasan el tope de sueldos");
        }

        [Test]
        public void Hiring_ReplacesTheOneInTheRole_PayingHisSeverance()
        {
            CareerSession s = New();
            Money(s).WeeklyWageBudget = long.MaxValue / 4;
            StaffMember old = s.StaffIn(StaffRole.Scout), next = s.StaffCandidates(StaffRole.Scout)[0];
            long cash = Money(s).Cash, severance = s.SeveranceOf(old);
            Assert.That(severance, Is.GreaterThan(0));
            Assert.That(s.HireStaff(next.Id), Is.EqualTo(StaffResult.Done));
            Assert.That(s.StaffIn(StaffRole.Scout), Is.SameAs(next));
            Assert.That(s.Data.Staff, Has.No.Member(old));
            Assert.That(Money(s).Cash, Is.EqualTo(cash - severance));
            Assert.That(s.HireStaff(next.Id), Is.EqualTo(StaffResult.NotFound), "ya trabaja en el club");
        }

        [Test]
        public void Hiring_NeedsRoomInTheWageBudget_AndFiringNeedsCash()
        {
            CareerSession s = New();
            Money(s).WeeklyWageBudget = s.WeeklyWages(s.Data.UserClubId);
            Assert.That(s.HireStaff(s.StaffCandidates(StaffRole.Psychologist)[0].Id), Is.EqualTo(StaffResult.OverWageBudget));
            Money(s).Cash = 0;
            Assert.That(s.FireStaff(s.StaffIn(StaffRole.Physio).Id), Is.EqualTo(StaffResult.NoCash));
            Assert.That(s.StaffIn(StaffRole.Physio), Is.Not.Null);
        }

        [Test]
        public void Firing_LeavesTheRoleEmpty_AndHurtsOnlyIfHeWasRespected()
        {
            CareerSession s = New();
            float Morale() => s.Squad(s.Data.UserClubId).Average(p => s.Data.Conditions[p.Id].Morale);
            Set(s, StaffRole.Physio, 5);
            float before = Morale();
            Assert.That(s.FireStaff(s.StaffIn(StaffRole.Physio).Id), Is.EqualTo(StaffResult.Done));
            Assert.That(Morale(), Is.EqualTo(before));
            Assert.That(s.StaffIn(StaffRole.Physio), Is.Null);
            Assert.That(s.StaffAbility(StaffRole.Physio), Is.EqualTo(new StaffConfig().VacantAbility));
            Set(s, StaffRole.AssistantCoach, 17);
            Assert.That(s.FireStaff(s.StaffIn(StaffRole.AssistantCoach).Id), Is.EqualTo(StaffResult.Done));
            Assert.That(Morale(), Is.LessThan(before));
        }

        [Test]
        public void Course_AddsOnePoint_AndStopsAtTheCeiling()
        {
            CareerSession s = New();
            Money(s).Cash = Money(s).WeeklyWageBudget = long.MaxValue / 8;
            StaffMember coach = s.StaffIn(StaffRole.AssistantCoach);
            int start = coach.Ability, ceiling = s.CeilingOf(coach);
            Assert.That(ceiling, Is.GreaterThan(start));
            for (int ability = start; ability < ceiling; ability++)
            {
                long wage = coach.WeeklyWage;
                Assert.That(s.TrainStaff(coach.Id), Is.EqualTo(StaffResult.Done));
                Assert.That(s.TrainStaff(coach.Id), Is.EqualTo(StaffResult.AlreadyStudying));
                Assert.That(s.CourseWeeksLeft(coach), Is.EqualTo(new StaffConfig().CourseWeeks));
                s.StaffWeek();
                Assert.That(coach.Ability, Is.EqualTo(ability), "todavía no terminó");
                s.Data.Today = s.Data.Today.AddDays(7 * new StaffConfig().CourseWeeks);
                s.StaffWeek();
                Assert.That(coach.Ability, Is.EqualTo(ability + 1));
                Assert.That(coach.WeeklyWage, Is.GreaterThan(wage));
            }

            Assert.That(s.TrainStaff(coach.Id), Is.EqualTo(StaffResult.AtCeiling));
        }

        [Test]
        public void EveryRole_WeighsOnTheSquad_AndIsNeutralAtTheAverage()
        {
            CareerSession s = New();
            foreach (StaffRole role in CareerSession.ManagedRoles.Where(r => s.StaffIn(r) != null))
            {
                Set(s, role, 10);
            }

            Assert.That(s.CoachingGrowth(false), Is.EqualTo(1f));
            Assert.That(s.CoachingGrowth(true), Is.EqualTo(1f));
            Assert.That(s.StaffRecovery, Is.EqualTo(1f));
            Assert.That(s.StaffInjuryChance, Is.EqualTo(1f));
            Assert.That(s.StaffInjuryLength, Is.EqualTo(1f));
            Assert.That(s.StaffMoraleLift(20f), Is.EqualTo(0f), "sin psicólogo");
            float growth = s.TrainingEffects().Growth, recovery = s.TrainingEffects().Recovery, injury = s.TrainingEffects().Injury;
            Set(s, StaffRole.AssistantCoach, 18);
            Assert.That(s.TrainingEffects().Growth, Is.GreaterThan(growth));
            Assert.That(s.CoachingGrowth(true), Is.EqualTo(1f), "a los arqueros los entrena el suyo");
            Set(s, StaffRole.GoalkeeperCoach, 18);
            Assert.That(s.CoachingGrowth(true), Is.GreaterThan(1f));
            Set(s, StaffRole.FitnessCoach, 18);
            Assert.That(s.TrainingEffects().Recovery, Is.GreaterThan(recovery));
            Assert.That(s.TrainingEffects().Injury, Is.LessThan(injury));
            Set(s, StaffRole.Physio, 18);
            Assert.That(s.StaffInjuryLength, Is.LessThan(1f));
            Money(s).WeeklyWageBudget = long.MaxValue / 4;
            s.HireStaff(s.StaffCandidates(StaffRole.Psychologist)[0].Id);
            Assert.That(s.StaffMoraleLift(20f), Is.GreaterThan(s.StaffMoraleLift(50f)));
            Assert.That(s.StaffMoraleLift(80f), Is.EqualTo(0f), "al que está bien no lo cambia");
        }

        [Test]
        public void ShownEffects_ImproveWithAbility_InEveryRole()
        {
            CareerSession s = New();
            foreach (StaffRole role in CareerSession.ManagedRoles)
            {
                int low = s.StaffEffect(role, 5).First, high = s.StaffEffect(role, 18).First;
                bool less = role == StaffRole.Physio || role == StaffRole.Scout; // días de lesión y semanas del informe: menos es mejor
                Assert.That(less ? low - high : high - low, Is.GreaterThan(0), role.ToString());
            }
        }

        [Test]
        public void Candidates_ChangeWithTime_AndAnEmptyRoleIsNotRefilled()
        {
            CareerSession s = New();
            var before = new HashSet<int>(CareerSession.ManagedRoles.SelectMany(r => s.StaffCandidates(r)).Select(x => x.Id));
            s.FireStaff(s.StaffIn(StaffRole.Scout).Id);
            s.Data.Today = s.Data.Today.AddDays(new StaffConfig().PoolRefreshDays + 1);
            s.StaffWeek();
            Assert.That(CareerSession.ManagedRoles.SelectMany(r => s.StaffCandidates(r)).Any(x => before.Contains(x.Id)), Is.False);
            Assert.That(s.StaffIn(StaffRole.Scout), Is.Null);
        }

        [Test]
        public void SaveAndLoad_KeepsStaffCoursesAndCandidates_AndOldSavesGetTheMissingRoles()
        {
            CareerSession s = New();
            Money(s).Cash = Money(s).WeeklyWageBudget = long.MaxValue / 8;
            StaffMember coach = s.StaffIn(StaffRole.AssistantCoach);
            int ceiling = s.CeilingOf(coach);
            s.TrainStaff(coach.Id);
            s.FireStaff(s.StaffIn(StaffRole.Scout).Id);
            s.SyncData();
            CareerSession back = new CareerSession(Copy(s.Data), new CareerConfigs());
            StaffMember same = back.StaffIn(StaffRole.AssistantCoach);
            Assert.That(same.Id, Is.EqualTo(coach.Id));
            Assert.That(back.CeilingOf(same), Is.EqualTo(ceiling));
            Assert.That(back.CourseWeeksLeft(same), Is.EqualTo(s.CourseWeeksLeft(coach)));
            Assert.That(back.StaffIn(StaffRole.Scout), Is.Null, "el puesto que se dejó vacío sigue vacío");
            Assert.That(back.StaffCandidates(StaffRole.Physio).Select(x => x.Id), Is.EqualTo(s.StaffCandidates(StaffRole.Physio).Select(x => x.Id)));

            CareerData old = Copy(s.Data); // una partida de antes: sin estos datos y sin los puestos nuevos
            old.Ops.Blobs.Remove("staff");
            old.Ops.Blobs.Remove("staff_pool");
            old.Staff.RemoveAll(x => x.ClubId == old.UserClubId && x.Role != StaffRole.Physio);
            CareerSession upgraded = new CareerSession(old, new CareerConfigs());
            Assert.That(upgraded.StaffIn(StaffRole.GoalkeeperCoach), Is.Not.Null);
            Assert.That(upgraded.StaffIn(StaffRole.Scout), Is.Not.Null);
        }

        private static CareerData Copy(CareerData data)
        {
            using (var stream = new MemoryStream())
            {
                CareerFile.Write(stream, data);
                stream.Position = 0;
                return CareerFile.Read(stream);
            }
        }
    }
}
