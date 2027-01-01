using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using Football.Core.Persistence;
using Microsoft.Data.Sqlite;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Lo que se cambia antes de jugar vale solo para ese partido: el siguiente arranca otra vez con el once inicial (D-285).</summary>
    public class CareerMatchPlanTests
    {
        private static CareerSession OnMatchday(out int[] eleven, out int[] bench)
        {
            CareerSession s = CareerSessionTests.NewCareer(5);
            s.Config.Career.Training.InjuryChance = new[] { 0f, 0f, 0f };
            MatchPreparation.Lineup auto = s.UserLineup();
            eleven = auto.Starters.Select(p => p.Id).ToArray();
            bench = auto.Bench.Select(p => p.Id).ToArray();
            Assert.That(s.SetUserLineup(eleven, bench), Is.True);
            s.AdvanceToNextMatch();
            Assert.That(s.PendingUserFixture, Is.Not.Null);
            return s;
        }

        private static MatchTeamSetup Mine(CareerSession s)
        {
            s.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
            return s.PendingUserFixture.HomeClubId == s.Data.UserClubId ? home : away;
        }

        [Test]
        public void ALineupSlotCanBePreviewedBeforeChangingTheEleven()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            UserPlan draft = s.OpenMatchPlan();
            int[] other = eleven.ToArray();
            (other[8], bench[2]) = (bench[2], other[8]);
            s.SaveLineupSlot(1, draft, other, bench);
            s.DropMatchPlan();

            Assert.That(s.PreviewLineupSlot(1).Starters.Select(p => p.Id), Is.EqualTo(other));
            Assert.That(s.PreviewLineupSlot(2), Is.Null);
            Assert.That(s.MatchPlan, Is.Null);
            Assert.That(s.UserLineup().Starters.Select(p => p.Id), Is.EqualTo(eleven));
            var fixtures = s.UserMatchSchedule(2);
            Assert.That(fixtures, Has.Count.EqualTo(2));
            Assert.That(fixtures[0].Id, Is.EqualTo(s.PendingUserFixture.Id));
            Assert.That(fixtures[1].Date, Is.GreaterThanOrEqualTo(fixtures[0].Date));
        }

        [Test]
        public void ASuspendedPlayer_DoesNotPlay_AndServesTheBan()
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), "Rosario Central", 2027, 5, new CareerConfigs(), false, null, 30);
            s.AdvanceToNextMatch();
            int starter = Mine(s).Players[5].Id;
            PlayerCondition c = s.Data.Conditions[starter];
            c.AccumulatedYellows = new CareerConfigs().Management.YellowLimit - 1;
            Assert.That(s.IsOneYellowAway(starter), Is.True);
            Assert.That(Mine(s).Players.Any(p => p.Id == starter), Is.True, "el apercibido puede jugar");
            c.SuspendedMatches = 1;
            Assert.That(s.IsOneYellowAway(starter), Is.False);
            MatchTeamSetup mine = Mine(s);
            Assert.That(mine.Players.Concat(mine.Bench).Any(p => p.Id == starter), Is.False);
            s.SimulateUserMatch();
            Assert.That(c.SuspendedMatches, Is.Zero, "cumplió la fecha");
        }

        // Cambia un titular por un suplente, el dibujo, el estilo, el ritmo y el que patea los córners, solo para hoy.
        private static int[] ChangeForToday(CareerSession s, int[] eleven, int[] bench)
        {
            UserPlan today = s.OpenMatchPlan();
            Assert.That(today.OnlyForMatch, Is.True);
            int[] starters = eleven.ToArray(), subs = bench.ToArray();
            (starters[10], subs[3]) = (subs[3], starters[10]);
            Assert.That(s.SetUserLineup(starters, subs, today), Is.True);
            today.Tactics.Formation = "4-3-3";
            today.Tactics.Style = "High Press";
            s.SetInstructions(1f, 0f, true, false, 0f, today);
            s.SetTakers(TakerDuty.Corners, new[] { starters[4] }, today);
            s.SetSetPieces(CornerRoutine.NearPost, FreeKickRoutine.Shoot, SetPieceMarking.ManToMan, today);
            s.TidyMatchPlan();
            return starters;
        }

        [Test]
        public void WhatIsChangedBeforeAMatch_IsUsedInThatMatch_AndTheNextOneStartsFromTheFixedEleven()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            string style = s.Data.Tactics.Style, shape = s.Data.Tactics.Formation;
            int[] today = ChangeForToday(s, eleven, bench);

            MatchTeamSetup mine = Mine(s);
            Assert.That(mine.Players.Select(p => p.Id), Is.EqualTo(today), "hoy sale lo que elegí antes de jugar");
            Assert.That(mine.Formation.Name, Is.EqualTo("4-3-3"));
            Assert.That(mine.Style.CounterAttack, Is.True);
            Assert.That(mine.Takers[(int)TakerDuty.Corners], Is.EqualTo(new[] { today[4] }));
            Assert.That((mine.Corners, mine.FreeKicks, mine.Marking), Is.EqualTo((CornerRoutine.NearPost, FreeKickRoutine.Shoot, SetPieceMarking.ManToMan)));

            s.SimulateUserMatch();
            Assert.That(s.MatchPlan, Is.Null);
            foreach (PlayerCondition c in s.Data.Conditions.Values)
            {
                c.InjuryDays = 0;
                c.SuspendedMatches = 0;
            }

            s.AdvanceToNextMatch();
            foreach (PlayerCondition c in s.Data.Conditions.Values)
            {
                c.InjuryDays = 0;
                c.SuspendedMatches = 0;
            }

            mine = Mine(s);
            Assert.That(mine.Players.Select(p => p.Id), Is.EqualTo(eleven), "el siguiente arranca con el once inicial");
            Assert.That(mine.Formation.Name, Is.EqualTo(shape));
            Assert.That(s.Data.Tactics.Style, Is.EqualTo(style));
            Assert.That(mine.Style.CounterAttack, Is.False);
            Assert.That(mine.Takers[(int)TakerDuty.Corners], Is.Null);
            Assert.That(mine.Corners, Is.EqualTo(CornerRoutine.Mixed));
        }

        [Test]
        public void ThePlanOfTheMatch_SurvivesSavingAndLoading([Values(false, true)] bool sql)
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            int[] today = ChangeForToday(s, eleven, bench);
            s.TestSavePending();
            CareerData loaded;
            if (sql)
            {
                using (var db = new SqliteConnection("Data Source=:memory:"))
                {
                    db.Open();
                    SqliteConnectionSetup.Apply(db);
                    Migrator.Default.MigrateToLatest(db);
                    var repo = new SqlCareerRepository(db);
                    repo.Save(s.Data);
                    loaded = repo.Load();
                }
            }
            else
            {
                var buffer = new MemoryStream();
                CareerFile.Write(buffer, s.Data);
                buffer.Position = 0;
                loaded = CareerFile.Read(buffer);
            }

            var again = new CareerSession(loaded, s.Config);
            Assert.That(again.MatchPlan, Is.Not.Null);
            Assert.That(Mine(again).Players.Select(p => p.Id), Is.EqualTo(today));
            Assert.That(Mine(again).Corners, Is.EqualTo(CornerRoutine.NearPost));
            Assert.That(again.LineupOf(again.BasePlan).Starters.Select(p => p.Id), Is.EqualTo(eleven));
        }

        [Test]
        public void APlanSavedByAnOlderVersion_StillLoads()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            int[] today = ChangeForToday(s, eleven, bench);
            s.TestSavePending();
            string[] f = s.Data.Ops.Blobs["matchplan"].Split('|');
            Assert.That(f.Length, Is.EqualTo(17));
            s.Data.Ops.Blobs["matchplan"] = string.Join("|", f.Take(13).Append(f[16])); // sin las tres jugadas de pelota parada
            var again = new CareerSession(s.Data, s.Config);
            Assert.That(again.MatchPlan, Is.Not.Null);
            Assert.That(Mine(again).Players.Select(p => p.Id), Is.EqualTo(today));
            Assert.That(Mine(again).Takers[(int)TakerDuty.Corners], Is.EqualTo(new[] { today[4] }));
            Assert.That(Mine(again).Corners, Is.EqualTo(CornerRoutine.Mixed));
        }

        [Test]
        public void OpeningItWithoutChanges_LeavesNothing_AndTheFixedElevenStillRulesToday()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            s.OpenMatchPlan();
            s.TidyMatchPlan();
            Assert.That(s.MatchPlan, Is.Null);

            int[] starters = eleven.ToArray(), subs = bench.ToArray();
            (starters[9], subs[2]) = (subs[2], starters[9]);
            Assert.That(s.SetUserLineup(starters, subs), Is.True);
            Assert.That(Mine(s).Players.Select(p => p.Id), Is.EqualTo(starters), "un cambio del once inicial también vale hoy");
        }

        [Test]
        public void ThePlanOfTheMatch_CanBeDropped()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            ChangeForToday(s, eleven, bench);
            s.DropMatchPlan();
            Assert.That(Mine(s).Players.Select(p => p.Id), Is.EqualTo(eleven));
        }

        [Test]
        public void AnInjuredStarter_KeepsHisPlaceInTheFixedEleven()
        {
            CareerSession s = OnMatchday(out int[] eleven, out int[] bench);
            s.Data.Conditions[eleven[7]].InjuryDays = 20;
            Assert.That(s.UserLineup().Starters.Any(p => p.Id == eleven[7]), Is.False, "hoy no puede jugar");
            int[] shown = s.LineupOf(s.BasePlan).Starters.Select(p => p.Id).ToArray();
            Assert.That(shown, Is.EqualTo(eleven), "pero el once inicial lo sigue mostrando en su puesto");

            (shown[1], shown[2]) = (shown[2], shown[1]); // otro cambio cualquiera no lo borra
            Assert.That(s.SetUserLineup(shown, s.LineupOf(s.BasePlan).Bench.Select(p => p.Id).ToArray()), Is.True);
            s.Data.Conditions[eleven[7]].InjuryDays = 0;
            Assert.That(s.UserLineup().Starters[7].Id, Is.EqualTo(eleven[7]), "vuelve solo a su lugar");
        }

        [Test]
        public void WithoutAMatchToday_ItOpensTheFixedEleven()
        {
            CareerSession s = CareerSessionTests.NewCareer(5);
            while (s.PendingUserFixture != null)
            {
                s.SimulateUserMatch();
            }

            Assert.That(s.OpenMatchPlan().OnlyForMatch, Is.False);
        }
    }
}
