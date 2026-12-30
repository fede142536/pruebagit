using System;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Presupuesto de pintar el estadio y cambiar tribunas de pie por plateas (o al revés).</summary>
    public struct PaintQuote
    {
        /// <summary>Costo.</summary>
        public long Cost;
        /// <summary>Semanas de obra.</summary>
        public int Weeks;
        /// <summary>Lugares que suma (negativo si quedan menos).</summary>
        public int Seats;
        /// <summary>Tribunas que cambian de tipo: un bit por <see cref="StandSide"/>.</summary>
        public int Changed;
        /// <summary>Parte de la capacidad clausurada durante la obra (0–1).</summary>
        public float Closed;
        /// <summary>Lo que cambia el valor medio de la entrada (0,1 = 10 % más).</summary>
        public float Ticket;
    }

    /// <summary>
    /// Mantenimiento del estadio (D-357): la pintura se gasta con las semanas y los partidos y, si se deja caer, va menos gente; pintar la deja como nueva y permite elegir los
    /// colores. En la misma obra una tribuna de pie se puede pasar a platea: entra menos gente, que paga más y alienta menos; y al revés.
    /// </summary>
    public static class StadiumCareSystem
    {
        /// <summary>Largo de un lateral y de una cabecera (m), para repartir los lugares.</summary>
        private const float LateralLength = 105f, EndLength = 68f;

        /// <summary>Superficie relativa de cada tribuna, por <see cref="StandSide"/> (suman 1).</summary>
        /// <param name="rows">Escalones.</param>
        public static float[] Shares(StandRows rows)
        {
            var shares = new float[StandBuild.Sides];
            float sum = 0f;
            for (int i = 0; i < shares.Length; i++)
            {
                shares[i] = rows.Of((StandSide)i) * (i >= (int)StandSide.Left ? EndLength : LateralLength);
                sum += shares[i];
            }

            for (int i = 0; i < shares.Length; i++)
            {
                shares[i] /= Math.Max(1f, sum);
            }

            return shares;
        }

        private static bool Stands(int mask, int side) => (mask & 1 << side) != 0;

        /// <summary>Lugares del estadio con otras tribunas de pie, en proporción a los de hoy.</summary>
        private static double Room(float[] shares, int standing, StadiumConfig c)
        {
            double room = 0;
            for (int i = 0; i < shares.Length; i++)
            {
                room += shares[i] * (Stands(standing, i) ? 1f : c.SeatedRoom);
            }

            return room;
        }

        private static double Price(float[] shares, int standing, StadiumConfig c)
        {
            double paid = 0;
            for (int i = 0; i < shares.Length; i++)
            {
                paid += shares[i] * (Stands(standing, i) ? 1f : c.SeatedRoom * c.SeatedPrice);
            }

            return paid / Room(shares, standing, c);
        }

        /// <summary>Valor medio de la entrada respecto del estadio tal como era (1 = igual): las plateas valen más.</summary>
        /// <param name="shares">Reparto (<see cref="Shares"/>).</param>
        /// <param name="built">Tribunas de pie que traía el estadio.</param>
        /// <param name="standing">Las de hoy.</param>
        /// <param name="c">Parámetros.</param>
        public static float TicketScale(float[] shares, int built, int standing, StadiumConfig c) => built == standing ? 1f : (float)(Price(shares, standing, c) / Price(shares, built, c));

        /// <summary>Parte de la gente que mira de pie, la que más alienta (0–1).</summary>
        /// <param name="shares">Reparto.</param>
        /// <param name="standing">Tribunas de pie.</param>
        /// <param name="c">Parámetros.</param>
        public static float StandingCrowd(float[] shares, int standing, StadiumConfig c)
        {
            double people = 0;
            for (int i = 0; i < shares.Length; i++)
            {
                people += Stands(standing, i) ? shares[i] : 0f;
            }

            return (float)(people / Room(shares, standing, c));
        }

        /// <summary>Presupuesto de dejar el estadio como se pide.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="shares">Reparto.</param>
        /// <param name="built">Tribunas de pie que traía.</param>
        /// <param name="now">Las de hoy.</param>
        /// <param name="wanted">Las que se quieren.</param>
        /// <param name="c">Parámetros.</param>
        public static PaintQuote Quote(StadiumState s, float[] shares, int built, int now, int wanted, StadiumConfig c)
        {
            var q = new PaintQuote { Changed = now ^ wanted, Weeks = c.PaintWeeks, Cost = Round(s.Capacity * c.PaintPerPlace) };
            double room = Room(shares, now, c), places = s.Capacity / room; // lugares si todo fuera de pie
            q.Seats = (int)Math.Round(places * Room(shares, wanted, c)) - s.Capacity;
            for (int i = 0; i < shares.Length; i++)
            {
                if (Stands(q.Changed, i))
                {
                    q.Cost += Round((long)(places * shares[i]) * c.ConvertPerPlace);
                    q.Weeks += c.ConvertWeeks;
                    q.Closed += c.ClosedShareDuringStands;
                }
            }

            q.Ticket = TicketScale(shares, built, wanted, c) / TicketScale(shares, built, now, c) - 1f;
            return q;
        }

        private const long RoundTo = 1_000_000;

        private static long Round(long cost) => (cost + RoundTo / 2) / RoundTo * RoundTo;

        /// <summary>Contrata la obra: la paga y la deja en curso.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="finances">Caja del club.</param>
        /// <param name="target">Cómo va a quedar.</param>
        /// <param name="q">Presupuesto (<see cref="Quote"/>).</param>
        /// <param name="date">Fecha (para el libro contable).</param>
        public static RemodelResult Contract(StadiumState s, ClubFinances finances, StandPaint target, PaintQuote q, DateTime date)
        {
            if (s.ActiveWork(RemodelCategory.Look) != null)
            {
                return RemodelResult.CategoryBusy;
            }

            if (!StandPaint.IsColor(target.Wall) || !StandPaint.IsColor(target.Seats) || !StandPaint.IsColor(target.Accent))
            {
                return RemodelResult.InvalidTier;
            }

            if (finances.Cash < q.Cost)
            {
                return RemodelResult.NoMoney;
            }

            finances.Record(date, FinanceCategory.Construction, -q.Cost);
            s.Works.Add(new RemodelWork
            {
                Category = RemodelCategory.Look, Tier = 1, TotalWeeks = q.Weeks, RemainingWeeks = q.Weeks, Cost = q.Cost, Paint = target.Clone(), Changed = q.Changed, Seats = q.Seats
            });
            return RemodelResult.Ok;
        }

        /// <summary>Terminó la obra: colores nuevos, pintura fresca y las tribunas cambiadas.</summary>
        internal static void Finish(StadiumState s, RemodelWork w)
        {
            if (w.Paint != null)
            {
                s.Paint.Wall = w.Paint.Wall;
                s.Paint.Seats = w.Paint.Seats;
                s.Paint.Accent = w.Paint.Accent;
                s.Paint.Standing = w.Paint.Standing;
                s.Capacity += w.Seats;
                s.ConvertedSeats += w.Seats;
            }

            s.Paint.Upkeep = 1f;
        }

        /// <summary>La pintura se gasta. Mientras la están haciendo, no.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="amount">Cuánto (0–1).</param>
        /// <param name="c">Parámetros.</param>
        /// <returns>Verdadero si con esto empezó a notarse (<see cref="StadiumConfig.WornFrom"/>).</returns>
        public static bool Wear(StadiumState s, float amount, StadiumConfig c)
        {
            if (s.ActiveWork(RemodelCategory.Look) != null)
            {
                return false;
            }

            float before = s.Paint.Upkeep;
            s.Paint.Upkeep = Math.Max(0f, before - amount);
            return before >= c.WornFrom && s.Paint.Upkeep < c.WornFrom;
        }

        /// <summary>Lo que espanta un estadio venido abajo: 0 si la pintura está bien, hasta <see cref="StadiumConfig.WornCrowd"/>.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="c">Parámetros.</param>
        public static float CrowdLoss(StadiumState s, StadiumConfig c) => c.WornCrowd * MathUtil.Clamp01((c.WornFrom - s.Paint.Upkeep) / Math.Max(0.01f, c.WornFrom));
    }
}
