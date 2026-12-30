using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Mantenimiento del estadio (D-357): pintura, colores y tribunas de pie o con plateas. Se guarda en OperationsState.Blobs ("paint.now" y "paint.plan":
    // club|paredes|butacas|segundo|estado o tribunas que cambian|de pie|lugares) y viaja por los dos formatos de guardado sin cambiar su esquema. Solo se gasta el del club de la persona.
    public sealed partial class CareerSession
    {
        private const string PaintKey = "paint.now", PaintPlanKey = "paint.plan";
        private const int PaintFields = 7;

        /// <summary>Pintura y tribunas de hoy del estadio del usuario.</summary>
        public StandPaint UserPaint
        {
            get
            {
                Track(UserStadium);
                return UserStadium.Paint;
            }
        }

        /// <summary>Colores que se ofrecen para pintar.</summary>
        public string[] PaintPalette => _cfg.Career.Stadium.Palette;

        /// <summary>Estado de la pintura por debajo del cual va menos gente.</summary>
        public float WornPaint => _cfg.Career.Stadium.WornFrom;

        /// <summary>Tribunas del estadio del usuario en las que hoy se mira de pie: un bit por <see cref="StandSide"/>.</summary>
        public int UserStanding => StandingOf(Data.UserClubId);

        /// <summary>Presupuesto de pintar y dejar de pie esas tribunas.</summary>
        /// <param name="standing">Un bit por <see cref="StandSide"/>.</param>
        public PaintQuote QuotePaint(int standing) =>
            StadiumCareSystem.Quote(UserStadium, SharesOf(Data.UserClubId), BuiltStanding(Data.UserClubId), UserStanding, Allowed(standing), _cfg.Career.Stadium);

        /// <summary>Contrata la pintura y los cambios de tribunas.</summary>
        /// <param name="target">Cómo tiene que quedar.</param>
        /// <returns>Resultado.</returns>
        public RemodelResult PaintStadium(StandPaint target)
        {
            StandPaint wanted = target.Clone();
            int standing = Allowed(target.Standing == StandPaint.AsBuilt ? UserStanding : target.Standing);
            wanted.Standing = standing == BuiltStanding(Data.UserClubId) ? StandPaint.AsBuilt : standing;
            RemodelResult result = StadiumCareSystem.Contract(UserStadium, Data.Finances[Data.UserClubId], wanted, QuotePaint(standing), Data.Today);
            SyncPaint();
            return result;
        }

        // Donde hay palcos no hay tribuna que cambiar.
        private int Allowed(int standing)
        {
            for (int i = 0; i < StandBuild.Sides; i++)
            {
                standing &= IsBoxStand((StandSide)i) ? ~(1 << i) : ~0;
            }

            return standing;
        }

        private StadiumStyle StyleOf(int clubId) => _cfg.Stadiums.Of(Data.Club(clubId).Name);

        private int BuiltStanding(int clubId) => StandPaint.StandingOf(StyleOf(clubId), null);

        private int StandingOf(int clubId) => StandPaint.StandingOf(StyleOf(clubId), Data.Stadiums[clubId].Paint);

        private float[] SharesOf(int clubId)
        {
            StadiumState s = Data.Stadiums[clubId];
            return StadiumCareSystem.Shares(_cfg.Stadiums.Rows(StyleOf(clubId), s.ShapeCapacity, s.Built));
        }

        private float TicketScaleOf(int clubId) => Data.Stadiums[clubId].Paint.Standing == StandPaint.AsBuilt ? 1f
            : StadiumCareSystem.TicketScale(SharesOf(clubId), BuiltStanding(clubId), StandingOf(clubId), _cfg.Career.Stadium);

        // Más gente de pie que la que traía el estadio alienta más; con plateas, menos.
        private float ChantScaleOf(int clubId)
        {
            StadiumConfig c = _cfg.Career.Stadium;
            if (!Data.Stadiums.TryGetValue(clubId, out StadiumState s) || s.Paint.Standing == StandPaint.AsBuilt)
            {
                return 1f;
            }

            float[] shares = SharesOf(clubId);
            return 1f + c.StandingChant * (StadiumCareSystem.StandingCrowd(shares, StandingOf(clubId), c) - StadiumCareSystem.StandingCrowd(shares, BuiltStanding(clubId), c));
        }

        private void Track(StadiumState s)
        {
            if (!s.Tracked)
            {
                s.Tracked = true;
                s.Paint.Upkeep = Math.Min(s.Paint.Upkeep, _cfg.Career.Stadium.UpkeepStart);
            }
        }

        private void WearPaint(float amount)
        {
            if (!HasClub)
            {
                return;
            }

            Track(UserStadium);
            if (StadiumCareSystem.Wear(UserStadium, amount, _cfg.Career.Stadium))
            {
                _inbox.Post("news.stadium_faded", UserStadium.Name);
            }

            SyncPaint();
        }

        private void SyncPaint()
        {
            Data.Ops.Blobs[PaintKey] = string.Join(";", Data.Stadiums.Where(s => s.Value.Tracked || s.Value.Paint.Standing != StandPaint.AsBuilt).OrderBy(s => s.Key)
                .Select(s => PaintText(s.Key, s.Value.Paint, s.Value.Paint.Upkeep.ToString("0.0000", CultureInfo.InvariantCulture), s.Value.ConvertedSeats)));
            Data.Ops.Blobs[PaintPlanKey] = string.Join(";", Data.Stadiums.Where(s => s.Value.ActiveWork(RemodelCategory.Look)?.Paint != null).OrderBy(s => s.Key)
                .Select(s => (s.Key, Work: s.Value.ActiveWork(RemodelCategory.Look))).Select(s => PaintText(s.Key, s.Work.Paint, s.Work.Changed.ToString(Inv), s.Work.Seats)));
        }

        private static string PaintText(int club, StandPaint p, string number, int seats) =>
            string.Join("|", club.ToString(Inv), p.Wall, p.Seats, p.Accent, number, p.Standing.ToString(Inv), seats.ToString(Inv));

        private void RestorePaint()
        {
            foreach (string[] f in Records(PaintKey, PaintFields))
            {
                if (Data.Stadiums.TryGetValue(int.Parse(f[0], Inv), out StadiumState s))
                {
                    ReadPaint(f, s.Paint);
                    s.Paint.Upkeep = float.Parse(f[4], CultureInfo.InvariantCulture);
                    s.ConvertedSeats = int.Parse(f[6], Inv);
                    s.Tracked = true;
                }
            }

            foreach (string[] f in Records(PaintPlanKey, PaintFields))
            {
                RemodelWork work = Data.Stadiums.TryGetValue(int.Parse(f[0], Inv), out StadiumState s) ? s.ActiveWork(RemodelCategory.Look) : null;
                if (work != null)
                {
                    work.Paint = new StandPaint();
                    ReadPaint(f, work.Paint);
                    work.Changed = int.Parse(f[4], Inv);
                    work.Seats = int.Parse(f[6], Inv);
                }
            }
        }

        private static void ReadPaint(IReadOnlyList<string> f, StandPaint p)
        {
            p.Wall = StandPaint.IsColor(f[1]) ? f[1] : string.Empty;
            p.Seats = StandPaint.IsColor(f[2]) ? f[2] : string.Empty;
            p.Accent = StandPaint.IsColor(f[3]) ? f[3] : string.Empty;
            p.Standing = int.Parse(f[5], Inv);
        }
    }
}
