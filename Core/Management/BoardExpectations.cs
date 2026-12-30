using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Jerarquía de un club (define las expectativas de su directiva).</summary>
    public enum ClubTier
    {
        /// <summary>Club grande (Boca, River, Racing, Independiente, San Lorenzo).</summary>
        Big,
        /// <summary>Club de media tabla.</summary>
        Mid,
        /// <summary>Club en desarrollo.</summary>
        Development
    }

    /// <summary>Categoría de un objetivo de la directiva.</summary>
    public enum ObjectiveCategory
    {
        /// <summary>Posición final en el torneo local.</summary>
        NationalSuccess,
        /// <summary>Clasificar a la copa continental (tabla anual).</summary>
        ContinentalSuccess,
        /// <summary>Minutos para juveniles (sub-21).</summary>
        YouthDevelopment,
        /// <summary>Cuidar la caja.</summary>
        Finances,
        /// <summary>Llenar el estadio (asistencia media).</summary>
        BrandExposure,
        /// <summary>Ascender a Primera (clubes de la segunda división).</summary>
        Promotion,
        /// <summary>No descender (clubes chicos de Primera).</summary>
        Survival
    }

    /// <summary>Prioridad de un objetivo (1 = crítica).</summary>
    public enum ObjectivePriority
    {
        /// <summary>1 · Crítica.</summary>
        Critical = 1,
        /// <summary>2 · Alta.</summary>
        High = 2,
        /// <summary>3 · Media.</summary>
        Medium = 3,
        /// <summary>4 · Baja.</summary>
        Low = 4
    }

    /// <summary>Un objetivo de la directiva para la temporada.</summary>
    public sealed class BoardObjective
    {
        /// <summary>Categoría.</summary>
        public ObjectiveCategory Category;
        /// <summary>Prioridad.</summary>
        public ObjectivePriority Priority;
        /// <summary>Excluyente: está en el contrato del DT y, si no se cumple al cerrar la temporada, la directiva lo despide.</summary>
        public bool Required;
        /// <summary>Meta medible: puesto máximo, 1 = clasificar, ascender o no descender, fracción de minutos juveniles, caja final / inicial o asistencia media.</summary>
        public float Target;
    }

    /// <summary>Datos de la temporada con los que se mide el avance de los objetivos.</summary>
    public struct BoardSnapshot
    {
        /// <summary>Puesto actual en la tabla anual (1 = primero).</summary>
        public int Position;
        /// <summary>Clubes en la tabla.</summary>
        public int Clubs;
        /// <summary>Puestos que clasifican a la copa continental.</summary>
        public int QualifyingPlaces;
        /// <summary>Fracción de los minutos jugados por sub-21.</summary>
        public float YouthMinutesShare;
        /// <summary>Caja actual dividida por la caja al empezar la temporada.</summary>
        public float CashRatio;
        /// <summary>Ocupación media del estadio en los partidos de local (0–1; negativa si todavía no hubo).</summary>
        public float AverageAttendance;
        /// <summary>Puestos que ascienden (0 si no se juega la segunda división) y si ya ganó la promoción.</summary>
        public int PromotionPlaces;
        /// <summary>Ganó la promoción a Primera.</summary>
        public bool WonPromotion;
        /// <summary>Puesto en la tabla de los promedios (0 = sin datos) y último puesto que se salva.</summary>
        public int SurvivalPlace, SafePlaces;
        /// <summary>Perdió la promoción: desciende aunque no haya terminado entre los últimos.</summary>
        public bool LostPromotion;
    }

    /// <summary>Parámetros de la directiva y de la popularidad del DT (en <c>career.json</c>).</summary>
    [Serializable]
    public sealed class BoardConfig
    {
        /// <summary>Puesto exigido por jerarquía (grande, media, desarrollo), como parte de los clubes de la división: 0,22 de 30 clubes es quedar entre los 7 primeros.</summary>
        public float[] NationalShare = { 0.22f, 0.53f, 0.75f };
        /// <summary>Puesto con el que la gente siente que su equipo anda bien, por jerarquía: por encima va más público; por debajo, menos.</summary>
        public int[] FansPlace = { 3, 8, 12 };
        /// <summary>Parte de los clubes, en la segunda división.</summary>
        public float[] SecondDivisionShare = { 0.07f, 0.35f, 0.7f };
        /// <summary>Fracción de minutos para sub-21 por jerarquía.</summary>
        public float[] YouthTarget = { 0.05f, 0.1f, 0.15f };
        /// <summary>Caja final / inicial exigida por jerarquía.</summary>
        public float[] FinanceTarget = { 0.75f, 0.9f, 1.0f };
        /// <summary>Ocupación media del estadio exigida por jerarquía.</summary>
        public float[] AttendanceTarget = { 0.85f, 0.72f, 0.6f };
        /// <summary>Edad máxima de un juvenil.</summary>
        public int YouthAge = 21;
        /// <summary>Premio de la directiva por cada objetivo cumplido, como fracción del presupuesto de fichajes, según su prioridad (crítica, alta, media, baja).</summary>
        public float[] ObjectiveRewardShare = { 0.20f, 0.12f, 0.08f, 0.04f };
        /// <summary>Puntos de popularidad que mueve cada prioridad al cerrar la temporada (crítica, alta, media, baja).</summary>
        public float[] PriorityWeight = { 15f, 10f, 5f, 2f };
        /// <summary>Popularidad por victoria, empate y derrota.</summary>
        public float[] ResultPopularity = { 1f, 0f, -1.5f };
        /// <summary>Cuánto pesa una derrota según la jerarquía: a un club chico se le perdona más que a uno grande.</summary>
        public float[] LossWeight = { 1f, 0.7f, 0.5f };
        /// <summary>Popularidad extra por ganar o perder un clásico.</summary>
        public float ClassicWin = 3f, ClassicLoss = 4f;
        /// <summary>Popularidad mensual por salud financiera: por cada 10 % de caja sobre o bajo la inicial.</summary>
        public float FinancePerTenPercent = 0.5f;
        /// <summary>Por debajo de esta popularidad la directiva despide al DT. Con cero, no despide nunca: tampoco por no cumplir el contrato.</summary>
        public float FireThreshold = 25f;
    }

    /// <summary>
    /// Expectativas de la directiva: genera los 5 objetivos de la temporada según la jerarquía del club y mide su avance.
    /// También mueve la popularidad del DT (resultados, clásicos, finanzas y objetivos).
    /// </summary>
    public static class BoardExpectations
    {
        // Qué objetivo es excluyente (posición en la lista: 0 = puesto en la tabla, 1 = copas, ascenso o permanencia) por jerarquía, en Primera y en la segunda.
        private static readonly int[][] RequiredByTier = { new[] { 0, 0, 1 }, new[] { 1, 0, 0 } };

        private static readonly ObjectivePriority[][] PriorityByTier =
        {
            // Grande: ganar es crítico; la cantera, baja.
            new[] { ObjectivePriority.Critical, ObjectivePriority.High, ObjectivePriority.Low, ObjectivePriority.Medium, ObjectivePriority.Medium },
            // Media tabla: pelear arriba y cuidar la plata.
            new[] { ObjectivePriority.High, ObjectivePriority.Medium, ObjectivePriority.Medium, ObjectivePriority.High, ObjectivePriority.Medium },
            // En desarrollo: la caja es crítica y la cantera, alta.
            new[] { ObjectivePriority.High, ObjectivePriority.Low, ObjectivePriority.High, ObjectivePriority.Critical, ObjectivePriority.Low }
        };

        /// <summary>Jerarquía a partir del texto del archivo de equipos.</summary>
        public static ClubTier ParseTier(string tier) =>
            Enum.TryParse(tier, true, out ClubTier t) ? t : ClubTier.Mid;

        /// <summary>Puesto en la tabla que se le pide a un club de esa jerarquía.</summary>
        /// <param name="tier">Jerarquía.</param>
        /// <param name="clubs">Clubes de la división.</param>
        /// <param name="c">Parámetros.</param>
        /// <param name="division">1 = Primera, 2 = segunda división.</param>
        public static int PlaceFor(ClubTier tier, int clubs, BoardConfig c, int division = 1) =>
            Math.Max(1, Math.Min(clubs, (int)Math.Ceiling(clubs * (division == 2 ? c.SecondDivisionShare : c.NationalShare)[(int)tier])));

        /// <summary>Los 5 objetivos de la temporada, ordenados por prioridad. Uno es excluyente, según la jerarquía del club y la división.</summary>
        /// <param name="tier">Jerarquía.</param>
        /// <param name="clubs">Clubes de la división.</param>
        /// <param name="c">Parámetros.</param>
        /// <param name="division">1 = Primera, 2 = segunda división.</param>
        public static List<BoardObjective> Generate(ClubTier tier, int clubs, BoardConfig c, int division = 1)
        {
            bool second = division == 2;
            int k = (int)tier;
            ObjectivePriority[] p = PriorityByTier[k];
            var list = new List<BoardObjective>
            {
                new BoardObjective { Category = ObjectiveCategory.NationalSuccess, Priority = p[0], Target = PlaceFor(tier, clubs, c, division) },
                new BoardObjective { Category = second ? ObjectiveCategory.Promotion : tier == ClubTier.Development ? ObjectiveCategory.Survival : ObjectiveCategory.ContinentalSuccess, Priority = p[1], Target = 1f },
                new BoardObjective { Category = ObjectiveCategory.YouthDevelopment, Priority = p[2], Target = c.YouthTarget[k] },
                new BoardObjective { Category = ObjectiveCategory.Finances, Priority = p[3], Target = c.FinanceTarget[k] },
                new BoardObjective { Category = ObjectiveCategory.BrandExposure, Priority = p[4], Target = c.AttendanceTarget[k] }
            };
            Require(list, list[RequiredByTier[second ? 1 : 0][k]]);
            return list;
        }

        /// <summary>Deja un solo objetivo excluyente (con prioridad crítica) y ordena la lista: primero el excluyente y después por prioridad.</summary>
        /// <param name="list">Objetivos de la temporada.</param>
        /// <param name="required">El excluyente (tiene que estar en la lista).</param>
        public static void Require(List<BoardObjective> list, BoardObjective required)
        {
            foreach (BoardObjective o in list)
            {
                o.Required = ReferenceEquals(o, required);
            }

            required.Priority = ObjectivePriority.Critical;
            list.Sort((a, b) => a.Required != b.Required ? (a.Required ? -1 : 1) : a.Priority != b.Priority ? a.Priority.CompareTo(b.Priority) : a.Category.CompareTo(b.Category));
        }

        /// <summary>Avance de un objetivo de 0 a 1 (1 = cumplido).</summary>
        public static float Progress(BoardObjective o, BoardSnapshot s)
        {
            switch (o.Category)
            {
                case ObjectiveCategory.NationalSuccess:
                    if (s.Position <= 0)
                    {
                        return 0f;
                    }

                    return s.Position <= o.Target ? 1f : MathUtil.Clamp01((s.Clubs - s.Position) / Math.Max(1f, s.Clubs - o.Target));
                case ObjectiveCategory.ContinentalSuccess:
                    return s.Position > 0 && s.Position <= s.QualifyingPlaces ? 1f
                        : s.Position <= 0 ? 0f : MathUtil.Clamp01((s.Clubs - s.Position) / Math.Max(1f, s.Clubs - s.QualifyingPlaces));
                case ObjectiveCategory.Promotion:
                    return s.WonPromotion || (s.Position > 0 && s.Position <= s.PromotionPlaces) ? 1f
                        : s.Position <= 0 ? 0f : MathUtil.Clamp01((s.Clubs - s.Position) / Math.Max(1f, s.Clubs - s.PromotionPlaces));
                case ObjectiveCategory.Survival:
                    return s.LostPromotion || s.SurvivalPlace <= 0 ? 0f
                        : s.SurvivalPlace <= s.SafePlaces ? 1f : MathUtil.Clamp01((s.Clubs - s.SurvivalPlace) / Math.Max(1f, s.Clubs - s.SafePlaces));
                case ObjectiveCategory.YouthDevelopment:
                    return MathUtil.Clamp01(s.YouthMinutesShare / Math.Max(0.001f, o.Target));
                case ObjectiveCategory.Finances:
                    return MathUtil.Clamp01(s.CashRatio / Math.Max(0.001f, o.Target));
                default:
                    return s.AverageAttendance < 0f ? 0f : MathUtil.Clamp01(s.AverageAttendance / Math.Max(0.001f, o.Target));
            }
        }

        /// <summary>Popularidad tras un partido (resultado y clásicos).</summary>
        /// <param name="popularity">Popularidad actual.</param>
        /// <param name="goalsFor">Goles a favor.</param>
        /// <param name="goalsAgainst">Goles en contra.</param>
        /// <param name="classic">Fue un clásico.</param>
        /// <param name="c">Parámetros.</param>
        public static float AfterMatch(float popularity, int goalsFor, int goalsAgainst, bool classic, BoardConfig c, ClubTier tier = ClubTier.Big)
        {
            int result = goalsFor > goalsAgainst ? 0 : goalsFor == goalsAgainst ? 1 : 2;
            float delta = c.ResultPopularity[result] * (result == 2 ? c.LossWeight[(int)tier] : 1f);
            if (classic && result != 1)
            {
                delta += result == 0 ? c.ClassicWin : -c.ClassicLoss;
            }

            return MathUtil.Clamp(popularity + delta, 0f, 100f);
        }

        /// <summary>Popularidad tras el cierre de mes (salud financiera).</summary>
        public static float AfterMonth(float popularity, float cashRatio, BoardConfig c) =>
            MathUtil.Clamp(popularity + (cashRatio - 1f) * 10f * c.FinancePerTenPercent, 0f, 100f);

        /// <summary>Popularidad al cerrar la temporada según los objetivos (cumplidos suman la mitad del peso, fallidos restan).</summary>
        public static float AfterSeason(float popularity, IReadOnlyList<BoardObjective> objectives, BoardSnapshot s, BoardConfig c)
        {
            foreach (BoardObjective o in objectives)
            {
                float weight = c.PriorityWeight[(int)o.Priority - 1];
                float progress = Progress(o, s);
                popularity += progress >= 1f ? weight * 0.5f : -weight * (1f - progress);
            }

            return MathUtil.Clamp(popularity, 0f, 100f);
        }

        /// <summary>Premio en presupuesto de fichajes por los objetivos cumplidos al cerrar la temporada.</summary>
        /// <param name="objectives">Objetivos de la temporada.</param>
        /// <param name="s">Datos con los que se mide el avance.</param>
        /// <param name="c">Parámetros de la directiva.</param>
        /// <param name="transferBudget">Presupuesto de fichajes actual (el premio es una fracción de él).</param>
        /// <param name="met">Cuántos objetivos se cumplieron.</param>
        public static long Reward(IReadOnlyList<BoardObjective> objectives, BoardSnapshot s, BoardConfig c, long transferBudget, out int met)
        {
            met = 0;
            double share = 0.0;
            foreach (BoardObjective o in objectives)
            {
                if (Progress(o, s) >= 1f)
                {
                    met++;
                    share += c.ObjectiveRewardShare[(int)o.Priority - 1];
                }
            }

            return (long)(Math.Max(0L, transferBudget) * share);
        }

        /// <summary>La directiva despide al DT si la popularidad cae bajo el umbral.</summary>
        public static bool ShouldFire(float popularity, BoardConfig c) => popularity < c.FireThreshold;
    }
}
