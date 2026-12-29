using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Management;
using Football.Core.Tests.Data;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Bandejas nuevas tribuna por tribuna (D-347).</summary>
    public class StandPlanTests
    {
        private const long Rich = 900_000_000_000;

        private static CareerConfigs Configs() => new CareerConfigs { Stadiums = StadiumStylesTests.Load() };

        private static CareerSession New(string club)
        {
            CareerSession s = CareerSession.NewGame(CareerSessionTests.Argentina(), club, 2027, 5, Configs(), false, null, 30);
            s.Data.Finances[s.Data.UserClubId].Cash = Rich;
            return s;
        }

        private static CareerSession Reload(CareerSession s)
        {
            s.SyncData();
            var ms = new MemoryStream();
            CareerFile.Write(ms, s.Data);
            ms.Position = 0;
            return new CareerSession(CareerFile.Read(ms), Configs());
        }

        private static void Finish(CareerSession s)
        {
            RemodelWork w = s.UserStadium.ActiveWork(RemodelCategory.Stands);
            StadiumState state = s.UserStadium;
            var done = new System.Collections.Generic.List<RemodelWork>();
            for (int i = w.RemainingWeeks; i > 0; i--)
            {
                StadiumRemodelingSystem.AdvanceWeek(state, new StadiumConfig(), done);
            }

            Assert.That(done, Has.Count.EqualTo(1));
        }

        [Test]
        public void SeveralTraysInOneWork_AddTheirSeats_AndOnlyThoseStandsGrow()
        {
            CareerSession s = New("Banfield");
            int[] before = s.StandTrays(), add = { 1, 0, 2, 0 };
            StandRows rows = s.UserStands;
            int capacity = s.UserStadium.Capacity;
            StandQuote q = s.QuoteStands(add);
            Assert.That(before, Is.All.EqualTo(1));
            Assert.That(q.Trays, Is.EqualTo(3));
            Assert.That(s.BuildStands(add), Is.EqualTo(RemodelResult.Ok));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(Rich - q.Cost));
            Assert.That(s.StandTrays(), Is.EqualTo(before), "hasta terminar no se ve");
            Assert.That(s.BuildStands(new[] { 0, 1, 0, 0 }), Is.EqualTo(RemodelResult.CategoryBusy));
            Finish(s);
            Assert.That(s.UserStadium.Capacity, Is.EqualTo(capacity + q.Seats));
            Assert.That(s.StandTrays(), Is.EqualTo(new[] { 2, 1, 3, 1 }));
            Assert.That(s.UserStands.Right, Is.EqualTo(rows.Right), "las que no se tocaron quedan igual");
            Assert.That(s.UserStands.Left, Is.GreaterThan(s.UserStands.Far));
        }

        [Test]
        public void ThePlanAndWhatWasBuilt_SurviveSaving()
        {
            CareerSession s = New("Banfield");
            s.BuildStands(new[] { 0, 1, 1, 0 });
            CareerSession back = Reload(s);
            Assert.That(back.UserStadium.ActiveWork(RemodelCategory.Stands).Plan, Is.EqualTo(new[] { 0, 1, 1, 0 }));
            Assert.That(back.UserStadium.ActiveWork(RemodelCategory.Stands).Seats, Is.EqualTo(s.QuoteStands(new[] { 0, 1, 1, 0 }).Seats));
            RemodelWork w = back.UserStadium.ActiveWork(RemodelCategory.Stands);
            w.RemainingWeeks = 1;
            for (int day = 0; day < 8 && back.UserStadium.Built.Total == 0; day++)
            {
                if (back.AdvanceDay() == DayOutcome.UserMatchToday)
                {
                    back.SimulateUserMatch();
                }
            }

            Assert.That(back.Inbox.Items.Any(n => n.Key == "news.stands_built"));
            Assert.That(Reload(back).StandTrays(), Is.EqualTo(new[] { 1, 2, 2, 1 }));
        }

        [Test]
        public void Boxes_TakeFloorsInsteadOfTrays_AndFullStandsTakeNoMore()
        {
            CareerSession s = New("Boca Juniors");
            Assert.That(s.IsBoxStand(StandSide.Far), "los palcos no son una tribuna");
            Assert.That(s.StandTrays(), Is.EqualTo(new[] { 1, 3, 3, 3 }));
            Assert.That(s.BuildStands(new[] { 3, 0, 0, 0 }), Is.EqualTo(RemodelResult.InvalidTier), "más pisos de los que entran");
            Assert.That(s.BuildStands(new[] { 0, 0, 2, 0 }), Is.EqualTo(RemodelResult.InvalidTier), "más bandejas de las que entran");
            Assert.That(s.BuildStands(new int[StandBuild.Sides]), Is.EqualTo(RemodelResult.InvalidTier), "sin elegir nada");
            StandRows rows = s.UserStands;
            Assert.That(s.QuoteStands(new[] { 1, 0, 0, 0 }).Seats, Is.LessThan(s.QuoteStands(new[] { 0, 1, 0, 0 }).Seats), "un piso de palcos suma pocos lugares");
            Assert.That(s.BuildStands(new[] { 2, 1, 1, 1 }), Is.EqualTo(RemodelResult.Ok));
            Finish(s);
            Assert.That(s.StandTrays(), Is.EqualTo(new[] { 3, 4, 4, 4 }));
            Assert.That(s.UserStands.Far, Is.EqualTo(rows.Far), "del lado de los palcos la platea queda igual");
        }

        [Test]
        public void EveryClub_CanFillItsStadium_UpToFourTraysOnEachStand()
        {
            StadiumStyles styles = StadiumStylesTests.Load();
            foreach (string club in styles.Clubs.Select(c => c.Club).Concat(new[] { "Club sin archivo" }))
            {
                StadiumStyle style = styles.Of(club);
                foreach (int capacity in new[] { 6000, 20000, 32000, 39000, 41000, 57000, 85000 })
                {
                    StandRows was = styles.Rows(style, capacity);
                    for (int side = 0; side < StandBuild.Sides; side++)
                    {
                        for (int more = 1; was.TraysOf((StandSide)side) + more <= styles.MostTrays && !StadiumStyles.IsBoxes(style, (StandSide)side); more++)
                        {
                            var built = new StandBuild { Seats = 4000 * more };
                            built.Trays[side] = more;
                            StandRows now = styles.Rows(style, capacity + built.Seats, built);
                            for (int i = 0; i < StandBuild.Sides; i++)
                            {
                                int expected = was.TraysOf((StandSide)i) + built.Trays[i];
                                Assert.That(now.TraysOf((StandSide)i), Is.EqualTo(expected), $"{club} {capacity}: {(StandSide)i} con {more} en {(StandSide)side}");
                            }
                        }
                    }
                }
            }
        }

        [Test]
        public void MoreStandsInWork_CloseMoreSeats_AndTakeLonger()
        {
            CareerSession s = New("Banfield");
            StandQuote one = s.QuoteStands(new[] { 1, 0, 0, 0 }), two = s.QuoteStands(new[] { 1, 1, 0, 0 });
            Assert.That(two.Weeks, Is.GreaterThan(one.Weeks).And.LessThan(one.Weeks * 2), "se hacen a la vez");
            Assert.That(two.Closed, Is.GreaterThan(one.Closed));
            s.BuildStands(new[] { 1, 1, 0, 0 });
            Assert.That(StadiumRemodelingSystem.UsableCapacity(s.UserStadium, new StadiumConfig()), Is.EqualTo((int)(s.UserStadium.Capacity * (1f - two.Closed))));
        }
    }
}
