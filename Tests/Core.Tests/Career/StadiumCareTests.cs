using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Management;
using Football.Core.Tests.Data;
using NUnit.Framework;

namespace Football.Core.Tests.Career
{
    /// <summary>Mantenimiento del estadio: pintura, colores y tribunas de pie o con plateas (D-357).</summary>
    public class StadiumCareTests
    {
        private const long Rich = 900_000_000_000;
        private const int Left = 1 << (int)StandSide.Left, Right = 1 << (int)StandSide.Right, Far = 1 << (int)StandSide.Far;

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

        // Un partido en casa con la misma demanda y el mismo precio.
        private static AttendanceResult Crowd(float shabby, float extra) => MatchAttendanceCalculator.Compute(
            new AttendanceInput { Capacity = 50000, ParkingSpaces = 3000, Price = new AttendanceConfig().ReferencePrice, Importance = MatchImportance.Regular, Reputation = 70, OpponentReputation = 60, Form = 0.5f, FanMood = 0.5f, Shabby = shabby, TicketExtra = extra }, new AttendanceConfig());

        // Pasan los días hasta que termina la obra de pintura.
        private static void PlayUntilPainted(CareerSession s)
        {
            for (int day = 0; day < 120 && s.UserStadium.ActiveWork(RemodelCategory.Look) != null; day++)
            {
                if (s.AdvanceDay() == DayOutcome.UserMatchToday)
                {
                    s.SimulateUserMatch();
                }
            }

            Assert.That(s.UserStadium.ActiveWork(RemodelCategory.Look), Is.Null, "la obra termina");
        }

        [Test]
        public void Painting_CostsMoney_TakesWeeks_AndLeavesTheColoursAndTheStandsAsAsked()
        {
            CareerSession s = New("Banfield");
            Assert.That(s.UserStanding, Is.EqualTo(Left | Right), "las cabeceras son populares");
            Assert.That(s.UserPaint.Upkeep, Is.LessThan(1f), "nadie recibe un estadio recién pintado");
            int capacity = s.UserStadium.Capacity;
            StandRows rows = s.UserStands;
            StandPaint wanted = s.UserPaint.Clone();
            wanted.Seats = "#C9202B";
            wanted.Wall = "Second";
            wanted.Standing = Right;
            PaintQuote q = s.QuotePaint(wanted.Standing);
            Assert.That(q.Changed, Is.EqualTo(Left));
            Assert.That(q.Seats, Is.LessThan(0), "sentados entran menos");
            Assert.That(q.Ticket, Is.GreaterThan(0f), "y pagan más");
            Assert.That(q.Cost, Is.GreaterThan(s.QuotePaint(s.UserStanding).Cost), "cambiar una tribuna sale más que solo pintar");
            Assert.That(s.PaintStadium(wanted), Is.EqualTo(RemodelResult.Ok));
            Assert.That(s.Data.Finances[s.Data.UserClubId].Cash, Is.EqualTo(Rich - q.Cost));
            Assert.That(s.UserStanding, Is.EqualTo(Left | Right), "hasta terminar no cambia");
            Assert.That(StadiumRemodelingSystem.UsableCapacity(s.UserStadium, new StadiumConfig()), Is.LessThan(capacity), "esa tribuna queda clausurada");
            Assert.That(s.PaintStadium(wanted), Is.EqualTo(RemodelResult.CategoryBusy));
            Assert.That(s.WorksInProgress().Any(w => w.Kind == (int)RemodelCategory.Look), "aparece en las obras");

            s = Reload(s);
            Assert.That(s.UserStadium.ActiveWork(RemodelCategory.Look).Paint.Seats, Is.EqualTo("#C9202B"), "lo contratado se guarda");
            PlayUntilPainted(s);
            Assert.That(s.UserStanding, Is.EqualTo(Right));
            Assert.That(s.UserPaint.Seats, Is.EqualTo("#C9202B"));
            Assert.That(s.UserPaint.Wall, Is.EqualTo("Second"));
            Assert.That(s.UserPaint.Upkeep, Is.GreaterThan(0.95f));
            Assert.That(s.UserStadium.Capacity, Is.EqualTo(capacity + q.Seats));
            Assert.That(s.UserStands.Left, Is.EqualTo(rows.Left), "poner butacas no achica la tribuna");
            Assert.That(s.Inbox.Items.Any(n => n.Key == "news.stadium_painted"));

            CareerSession back = Reload(s);
            Assert.That(back.UserStanding, Is.EqualTo(Right));
            Assert.That(back.UserPaint.SameColors(s.UserPaint));
            Assert.That(back.UserPaint.Upkeep, Is.EqualTo(s.UserPaint.Upkeep).Within(0.001f));
            Assert.That(back.UserStadium.ShapeCapacity, Is.EqualTo(capacity));
            Assert.That(back.QuotePaint(Left | Right).Seats, Is.EqualTo(-q.Seats).Within(2), "se puede volver atrás y entra la misma gente");
        }

        [Test]
        public void AnAllSeaterGround_CanGetTerraces_AndBoxesStayAsTheyAre()
        {
            CareerSession boca = New("Boca Juniors");
            Assert.That(boca.QuotePaint(Left | Right | Far).Changed, Is.Zero, "los palcos no se cambian");
            PaintQuote seated = boca.QuotePaint(0), standing = boca.QuotePaint(Left | Right | 1 << (int)StandSide.Near);
            Assert.That(seated.Seats, Is.LessThan(0));
            Assert.That(standing.Seats, Is.GreaterThan(0));
            Assert.That(standing.Ticket, Is.LessThan(0f));
            Assert.That(StadiumStylesTests.Load().Of("Arsenal de Londres").Seated || StadiumStylesTests.Load().Clubs.Any(c => c.Seated), "en Europa, todo con butacas");
        }

        [Test]
        public void ThePaintWearsOut_AndAShabbyGround_LosesFans()
        {
            var c = new StadiumConfig();
            var s = new StadiumState { Capacity = 30000 };
            Assert.That(StadiumCareSystem.CrowdLoss(s, c), Is.Zero);
            int warnings = 0, weeks = 0;
            for (; s.Paint.Upkeep > 0.3f; weeks++)
            {
                warnings += StadiumCareSystem.Wear(s, c.UpkeepPerWeek + c.UpkeepPerMatch * 0.4f, c) ? 1 : 0;
            }

            Assert.That(warnings, Is.EqualTo(1), "avisa una sola vez");
            Assert.That(weeks, Is.InRange(70, 200), "aguanta entre un año y medio y cuatro");
            float loss = StadiumCareSystem.CrowdLoss(s, c);
            Assert.That(loss, Is.GreaterThan(0f).And.LessThan(c.WornCrowd));
            AttendanceResult full = Crowd(0f, 0f), shabby = Crowd(loss, 0f), dearer = Crowd(0f, 0.2f);
            Assert.That(shabby.Spectators, Is.LessThan(full.Spectators));
            Assert.That(dearer.Spectators, Is.EqualTo(full.Spectators), "las plateas valen más sin espantar a nadie");
            Assert.That(dearer.Revenue, Is.EqualTo(full.Revenue * 1.2).Within(full.Revenue * 0.001));
        }

        [Test]
        public void SeatsInsteadOfTerraces_PayMore_AndCheerLess()
        {
            var c = new StadiumConfig();
            float[] shares = StadiumCareSystem.Shares(new StandRows(10, 10, 10, 10, false));
            Assert.That(shares.Sum(), Is.EqualTo(1f).Within(0.001f));
            int ends = Left | Right;
            Assert.That(StadiumCareSystem.TicketScale(shares, ends, ends, c), Is.EqualTo(1f));
            Assert.That(StadiumCareSystem.TicketScale(shares, ends, 0, c), Is.InRange(1.1f, 1.6f));
            Assert.That(StadiumCareSystem.StandingCrowd(shares, 0, c), Is.Zero);
            Assert.That(StadiumCareSystem.StandingCrowd(shares, ends, c), Is.InRange(0.3f, 0.7f));
            var s = new StadiumState { Capacity = 40000 };
            PaintQuote q = StadiumCareSystem.Quote(s, shares, ends, ends, 0, c);
            double income = (s.Capacity + q.Seats) * (1.0 + q.Ticket) / s.Capacity;
            Assert.That(income, Is.InRange(1.0, 1.35), "a cancha llena rinde algo más, no el doble");
        }

        [Test]
        public void ColoursThatMakeNoSense_AreNotAccepted()
        {
            foreach (string good in new StadiumConfig().Palette)
            {
                Assert.That(StandPaint.IsColor(good), good);
            }

            foreach (string bad in new[] { null, "rojo", "#12", "#GGGGGG", "#1234567" })
            {
                Assert.That(StandPaint.IsColor(bad), Is.False, bad);
            }
        }
    }
}
