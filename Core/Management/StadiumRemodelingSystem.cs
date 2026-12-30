using System;
using System.Collections.Generic;
using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;

namespace Football.Core.Management
{
    /// <summary>Categoría de obra del estadio.</summary>
    public enum RemodelCategory
    {
        /// <summary>Tribunas (capacidad).</summary>
        Stands,
        /// <summary>Estacionamiento y accesos.</summary>
        Parking,
        /// <summary>Equipamiento: césped, drenaje e iluminación.</summary>
        Equipment,
        /// <summary>Servicios: gastronomía, palcos y sanidad.</summary>
        Services,
        /// <summary>Tienda del club: camisetas y merchandising.</summary>
        Shop,
        /// <summary>Mantenimiento: pintura, colores y tribunas de pie o con plateas (<see cref="StadiumCareSystem"/>); no tiene niveles.</summary>
        Look
    }

    /// <summary>Estado del campo de juego.</summary>
    public enum PitchCondition
    {
        /// <summary>Malo.</summary>
        Bad,
        /// <summary>Regular.</summary>
        Regular,
        /// <summary>Bueno.</summary>
        Good,
        /// <summary>Muy bueno.</summary>
        VeryGood,
        /// <summary>Excelente.</summary>
        Excellent
    }

    /// <summary>Resultado de contratar una obra.</summary>
    public enum RemodelResult
    {
        /// <summary>Contratada.</summary>
        Ok,
        /// <summary>Ya hay una obra en curso en esa categoría.</summary>
        CategoryBusy,
        /// <summary>Ese nivel ya está hecho (o no existe).</summary>
        InvalidTier,
        /// <summary>No alcanza la caja.</summary>
        NoMoney
    }

    /// <summary>Una obra en curso.</summary>
    public sealed class RemodelWork
    {
        /// <summary>Categoría.</summary>
        public RemodelCategory Category;
        /// <summary>Nivel o magnitud (1–3).</summary>
        public int Tier;
        /// <summary>Semanas totales.</summary>
        public int TotalWeeks;
        /// <summary>Semanas que faltan.</summary>
        public int RemainingWeeks;
        /// <summary>Costo pagado.</summary>
        public long Cost;
        /// <summary>Bandejas nuevas de cada tribuna, por <see cref="StandSide"/> (null = una obra de tribunas anterior a D-347 o de otra categoría).</summary>
        public int[] Plan;
        /// <summary>Lugares que suma ese plan (en una de mantenimiento puede restar).</summary>
        public int Seats;
        /// <summary>Cómo va a quedar pintado, en una obra de mantenimiento.</summary>
        public StandPaint Paint;
        /// <summary>Tribunas que cambian de tipo en una obra de mantenimiento: un bit por <see cref="StandSide"/>.</summary>
        public int Changed;

        /// <summary>Avance de 0 a 1.</summary>
        public float Progress => TotalWeeks <= 0 ? 1f : 1f - (float)RemainingWeeks / TotalWeeks;
    }

    /// <summary>Estado del estadio de un club (se guarda con la partida).</summary>
    public sealed class StadiumState
    {
        /// <summary>Nombre del estadio.</summary>
        public string Name = string.Empty;
        /// <summary>Capacidad definitiva (las tribunas en obra no suman hasta terminar).</summary>
        public int Capacity;
        /// <summary>Bandejas construidas en la carrera.</summary>
        public readonly StandBuild Built = new StandBuild();
        /// <summary>Pintura y tipo de cada tribuna.</summary>
        public readonly StandPaint Paint = new StandPaint();
        /// <summary>La pintura ya se está gastando: es, o fue, el estadio de la persona.</summary>
        public bool Tracked;
        /// <summary>Lugares ganados (o perdidos) al cambiar tribunas de pie por plateas.</summary>
        public int ConvertedSeats;
        /// <summary>Capacidad que tendría sin esos cambios: es la que decide cuántos escalones se ven, porque poner butacas no achica la tribuna.</summary>
        public int ShapeCapacity => Capacity - ConvertedSeats;
        /// <summary>Plazas de estacionamiento.</summary>
        public int ParkingSpaces;
        /// <summary>Nivel de estacionamiento y accesos hecho (0–3).</summary>
        public int ParkingLevel;
        /// <summary>Nivel de equipamiento hecho (0–3).</summary>
        public int EquipmentLevel;
        /// <summary>Nivel de servicios hecho (0–3).</summary>
        public int ServicesLevel;
        /// <summary>Nivel de la tienda del club (0 = no tiene, hasta 3).</summary>
        public int ShopLevel;
        /// <summary>Estado del campo.</summary>
        public PitchCondition Pitch = PitchCondition.Regular;
        /// <summary>Obras en curso (una por categoría como máximo).</summary>
        public readonly List<RemodelWork> Works = new List<RemodelWork>();

        /// <summary>Obra en curso de una categoría, o null.</summary>
        public RemodelWork ActiveWork(RemodelCategory category) => Works.Find(w => w.Category == category);

        /// <summary>Nivel hecho de una categoría (las tribunas no tienen nivel: se pueden ampliar varias veces).</summary>
        public int LevelOf(RemodelCategory category) =>
            category == RemodelCategory.Parking ? ParkingLevel : category == RemodelCategory.Equipment ? EquipmentLevel
            : category == RemodelCategory.Services ? ServicesLevel : category == RemodelCategory.Shop ? ShopLevel : 0;
    }

    /// <summary>Parámetros de las obras (en <c>career.json</c>). Índices: [categoría × 3 + nivel − 1].</summary>
    [Serializable]
    public sealed class StadiumConfig
    {
        /// <summary>Costo de cada obra (tribunas chica/media/grande, parking 1/2/3, equipamiento 1/2/3, servicios 1/2/3, tienda 1/2/3).</summary>
        public long[] Cost =
        {
            4_000_000_000, 10_000_000_000, 18_000_000_000,
            800_000_000, 2_000_000_000, 4_500_000_000,
            500_000_000, 1_500_000_000, 3_500_000_000,
            700_000_000, 2_500_000_000, 6_000_000_000,
            900_000_000, 3_000_000_000, 6_000_000_000
        };
        /// <summary>Semanas mínimas de obra.</summary>
        public int[] WeeksMin = { 16, 32, 48, 10, 20, 32, 6, 14, 24, 8, 18, 30, 6, 14, 24 };
        /// <summary>Semanas máximas de obra.</summary>
        public int[] WeeksMax = { 20, 36, 52, 10, 20, 32, 6, 14, 24, 8, 18, 30, 6, 14, 24 };
        /// <summary>Asientos que suma cada ampliación de tribunas.</summary>
        public int[] StandSeats = { 4000, 8000, 12000 };
        /// <summary>Plazas que suma cada nivel de estacionamiento.</summary>
        public int[] ParkingSpaces = { 1000, 2500, 5000 };
        /// <summary>Lugares que suma cada bandeja: segunda, tercera y cuarta de un lateral; segunda, tercera y cuarta de una cabecera; y un piso de palcos.</summary>
        public int[] TraySeats = { 5000, 4000, 3200, 3500, 2800, 2300, 900 };
        /// <summary>Costo de cada bandeja, en el mismo orden.</summary>
        public long[] TrayCost = { 6_000_000_000, 5_600_000_000, 5_200_000_000, 4_200_000_000, 3_900_000_000, 3_700_000_000, 2_600_000_000 };
        /// <summary>Semanas de obra de cada bandeja, en el mismo orden.</summary>
        public int[] TrayWeeks = { 22, 28, 34, 18, 24, 30, 16 };
        /// <summary>Varias bandejas se hacen a la vez: además de la más larga, cada una de las otras suma esta parte de sus semanas.</summary>
        public float ExtraTrayWeeks = 0.35f;
        /// <summary>Fracción de la capacidad clausurada mientras hay obra en las tribunas, por cada tribuna en obra.</summary>
        public float ClosedShareDuringStands = 0.08f;
        /// <summary>Gasto extra por espectador según el nivel de servicios (0–3).</summary>
        public long[] SecondaryPerSpectator = { 0, 1500, 2500, 3500 };
        /// <summary>Gasto extra por espectador según el nivel de estacionamiento (0–3).</summary>
        public long[] ParkingPerSpectator = { 0, 300, 700, 1200 };
        /// <summary>Ingreso fijo por partido de local de los palcos (servicios nivel 3).</summary>
        public long CorporatePerMatch = 120_000_000;
        /// <summary>Ventas mensuales de la tienda del club según su nivel (0–3), por punto de reputación.</summary>
        public long[] MerchPerReputation = { 0, 1_200_000, 4_000_000, 7_000_000 };
        /// <summary>Nivel de servicios que antes traía la tienda, y nivel de tienda que conservan las partidas de entonces.</summary>
        public int ShopFromOldServices = 2;
        /// <summary>Pintar todo el estadio: costo por lugar y semanas.</summary>
        public long PaintPerPlace = 9_000;
        /// <summary>Semanas que lleva pintarlo.</summary>
        public int PaintWeeks = 3;
        /// <summary>Pasar una tribuna de pie a platea o al revés: costo por lugar.</summary>
        public long ConvertPerPlace = 110_000;
        /// <summary>Semanas que suma cada tribuna que se cambia.</summary>
        public int ConvertWeeks = 5;
        /// <summary>Gente que entra sentada donde de pie entraba una persona.</summary>
        public float SeatedRoom = 0.65f;
        /// <summary>Lo que vale una platea si la popular vale 1.</summary>
        public float SeatedPrice = 1.8f;
        /// <summary>Cuánto cambia el aliento si toda la gente pasa de sentada a parada.</summary>
        public float StandingChant = 0.3f;
        /// <summary>Estado de la pintura al hacerse cargo de un club (0–1).</summary>
        public float UpkeepStart = 0.8f;
        /// <summary>Pintura que se gasta por semana.</summary>
        public float UpkeepPerWeek = 0.004f;
        /// <summary>Pintura que se gasta en cada partido de local, a cancha llena.</summary>
        public float UpkeepPerMatch = 0.009f;
        /// <summary>Por debajo de este estado se nota y empieza a ir menos gente.</summary>
        public float WornFrom = 0.5f;
        /// <summary>Público que se pierde como mucho por un estadio venido abajo.</summary>
        public float WornCrowd = 0.12f;
        /// <summary>Colores que se ofrecen para pintar, además del original («» = el de siempre; «Shirt» y «Second», los del club).</summary>
        public string[] Palette = { "", "Shirt", "Second", "#F2F2F2", "#8D929C", "#22242B", "#1747C4", "#62B5E8", "#C9202B", "#F4C414", "#1F8A3D", "#E8701A", "#6B2FA0" };
        /// <summary>Multiplicador de los días de lesión según el estado del campo (malo … excelente).</summary>
        public float[] InjuryFactor = { 1.2f, 1.05f, 1f, 0.9f, 0.82f };
    }

    /// <summary>Presupuesto de un plan de tribunas.</summary>
    public struct StandQuote
    {
        /// <summary>Bandejas nuevas en total.</summary>
        public int Trays;
        /// <summary>Lugares que suma.</summary>
        public int Seats;
        /// <summary>Costo.</summary>
        public long Cost;
        /// <summary>Semanas de obra.</summary>
        public int Weeks;
        /// <summary>Parte de la capacidad clausurada durante la obra (0–1).</summary>
        public float Closed;
    }

    /// <summary>Aviso de obra terminada.</summary>
    public struct StadiumWorkCompleted
    {
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Categoría.</summary>
        public RemodelCategory Category;
        /// <summary>Nivel.</summary>
        public int Tier;
    }

    /// <summary>
    /// Remodelación del estadio: cinco categorías con tres niveles de magnitud; cuanto más grande la obra, más cuesta y más
    /// semanas tarda. Se paga al contratar, solo puede haber una obra por categoría y cada semana descuenta una semana a
    /// todas las obras; al llegar a cero se aplica la mejora (capacidad, plazas, estado del campo o servicios).
    /// </summary>
    public static class StadiumRemodelingSystem
    {
        /// <summary>Índice de una obra en las tablas de la configuración.</summary>
        public static int Index(RemodelCategory category, int tier) => (int)category * 3 + tier - 1;

        /// <summary>Costo de una obra.</summary>
        public static long CostOf(RemodelCategory category, int tier, StadiumConfig c) => c.Cost[Index(category, tier)];

        /// <summary>Costo total de varias obras seleccionadas.</summary>
        public static long Quote(IEnumerable<(RemodelCategory Category, int Tier)> works, StadiumConfig c)
        {
            long total = 0;
            foreach ((RemodelCategory category, int tier) in works)
            {
                total += CostOf(category, tier, c);
            }

            return total;
        }

        /// <summary>El nivel se puede contratar (las tribunas siempre; el resto, solo niveles todavía no hechos).</summary>
        public static bool IsAvailable(StadiumState s, RemodelCategory category, int tier) =>
            tier >= 1 && tier <= 3 && category != RemodelCategory.Look && (category == RemodelCategory.Stands || tier > s.LevelOf(category));

        private const int HigherTrays = 3; // segunda, tercera y cuarta

        /// <summary>Presupuesto de agregar bandejas.</summary>
        /// <param name="current">Bandejas que ya tiene cada tribuna, por <see cref="StandSide"/>.</param>
        /// <param name="add">Bandejas nuevas de cada una.</param>
        /// <param name="boxes">En qué lados lo que se agrega son pisos de palcos.</param>
        /// <param name="c">Parámetros.</param>
        public static StandQuote QuoteStands(int[] current, int[] add, bool[] boxes, StadiumConfig c)
        {
            var q = new StandQuote();
            int longest = 0, sum = 0, stands = 0;
            for (int side = 0; side < StandBuild.Sides; side++)
            {
                stands += add[side] > 0 ? 1 : 0;
                for (int i = 0; i < add[side]; i++)
                {
                    int k = boxes[side] ? 2 * HigherTrays : (side >= (int)StandSide.Left ? HigherTrays : 0) + Math.Max(0, Math.Min(HigherTrays - 1, current[side] + i - 1));
                    q.Trays++;
                    q.Seats += c.TraySeats[k];
                    q.Cost += c.TrayCost[k];
                    longest = Math.Max(longest, c.TrayWeeks[k]);
                    sum += c.TrayWeeks[k];
                }
            }

            q.Weeks = longest + (int)Math.Round((sum - longest) * c.ExtraTrayWeeks);
            q.Closed = stands * c.ClosedShareDuringStands;
            return q;
        }

        /// <summary>Contrata un plan de tribunas: lo paga y lo deja en curso como una sola obra.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="finances">Caja del club.</param>
        /// <param name="current">Bandejas que ya tiene cada tribuna.</param>
        /// <param name="add">Bandejas nuevas de cada una.</param>
        /// <param name="most">Bandejas que puede tener cada una como mucho.</param>
        /// <param name="boxes">En qué lados lo que se agrega son pisos de palcos.</param>
        /// <param name="date">Fecha (para el libro contable).</param>
        /// <param name="c">Parámetros.</param>
        public static RemodelResult ContractStands(StadiumState s, ClubFinances finances, int[] current, int[] add, int[] most, bool[] boxes, DateTime date, StadiumConfig c)
        {
            if (s.ActiveWork(RemodelCategory.Stands) != null)
            {
                return RemodelResult.CategoryBusy;
            }

            for (int i = 0; i < StandBuild.Sides; i++)
            {
                if (add[i] < 0 || add[i] > 0 && current[i] + add[i] > most[i])
                {
                    return RemodelResult.InvalidTier;
                }
            }

            StandQuote q = QuoteStands(current, add, boxes, c);
            if (q.Trays == 0)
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
                Category = RemodelCategory.Stands, Tier = Math.Min(q.Trays, 3), TotalWeeks = q.Weeks, RemainingWeeks = q.Weeks, Cost = q.Cost,
                Plan = (int[])add.Clone(), Seats = q.Seats
            });
            return RemodelResult.Ok;
        }

        /// <summary>Contrata una obra: la paga y la deja en curso.</summary>
        /// <param name="s">Estadio.</param>
        /// <param name="finances">Caja del club.</param>
        /// <param name="category">Categoría.</param>
        /// <param name="tier">Nivel o magnitud (1–3).</param>
        /// <param name="date">Fecha (para el libro contable).</param>
        /// <param name="rng">Azar para la duración dentro de su rango.</param>
        /// <param name="c">Parámetros.</param>
        public static RemodelResult Contract(StadiumState s, ClubFinances finances, RemodelCategory category, int tier, DateTime date, IRandom rng,
            StadiumConfig c)
        {
            if (s.ActiveWork(category) != null)
            {
                return RemodelResult.CategoryBusy;
            }

            if (!IsAvailable(s, category, tier))
            {
                return RemodelResult.InvalidTier;
            }

            int k = Index(category, tier);
            long cost = c.Cost[k];
            if (finances.Cash < cost)
            {
                return RemodelResult.NoMoney;
            }

            finances.Record(date, FinanceCategory.Construction, -cost);
            int weeks = rng.NextInt(c.WeeksMin[k], c.WeeksMax[k] + 1);
            s.Works.Add(new RemodelWork { Category = category, Tier = tier, TotalWeeks = weeks, RemainingWeeks = weeks, Cost = cost });
            return RemodelResult.Ok;
        }

        /// <summary>Pasa una semana: descuenta a cada obra y aplica las terminadas (se devuelven en <paramref name="completed"/>).</summary>
        public static void AdvanceWeek(StadiumState s, StadiumConfig c, List<RemodelWork> completed)
        {
            completed.Clear();
            for (int i = s.Works.Count - 1; i >= 0; i--)
            {
                RemodelWork w = s.Works[i];
                if (--w.RemainingWeeks > 0)
                {
                    continue;
                }

                Apply(s, w, c);
                s.Works.RemoveAt(i);
                completed.Add(w);
            }
        }

        private static void Apply(StadiumState s, RemodelWork w, StadiumConfig c)
        {
            switch (w.Category)
            {
                case RemodelCategory.Stands:
                    s.Capacity += w.Plan != null ? w.Seats : c.StandSeats[w.Tier - 1];
                    if (w.Plan != null)
                    {
                        s.Built.Add(w.Plan, w.Seats);
                    }

                    break;
                case RemodelCategory.Parking:
                    s.ParkingSpaces += c.ParkingSpaces[w.Tier - 1];
                    s.ParkingLevel = Math.Max(s.ParkingLevel, w.Tier);
                    break;
                case RemodelCategory.Equipment:
                    s.EquipmentLevel = Math.Max(s.EquipmentLevel, w.Tier);
                    s.Pitch = (PitchCondition)Math.Max((int)s.Pitch, (int)PitchCondition.Regular + w.Tier);
                    break;
                case RemodelCategory.Look:
                    StadiumCareSystem.Finish(s, w);
                    break;
                case RemodelCategory.Shop:
                    s.ShopLevel = Math.Max(s.ShopLevel, w.Tier);
                    break;
                default:
                    s.ServicesLevel = Math.Max(s.ServicesLevel, w.Tier);
                    break;
            }
        }

        /// <summary>Capacidad habilitada hoy (con el sector en obra clausurado mientras se amplían las tribunas).</summary>
        public static int UsableCapacity(StadiumState s, StadiumConfig c)
        {
            RemodelWork work = s.ActiveWork(RemodelCategory.Stands);
            int stands = 0;
            for (int i = 0; work?.Plan != null && i < work.Plan.Length; i++)
            {
                stands += work.Plan[i] > 0 ? 1 : 0;
            }

            stands = work != null ? Math.Max(1, stands) : 0;
            for (int changed = s.ActiveWork(RemodelCategory.Look)?.Changed ?? 0; changed != 0; changed >>= 1)
            {
                stands += changed & 1;
            }

            return (int)(s.Capacity * (1f - stands * c.ClosedShareDuringStands));
        }

        /// <summary>Ingreso complementario de un partido de local (gastronomía y estacionamiento por espectador, más palcos).</summary>
        public static long MatchdayExtras(StadiumState s, int spectators, StadiumConfig c) =>
            spectators * (c.SecondaryPerSpectator[s.ServicesLevel] + c.ParkingPerSpectator[s.ParkingLevel])
            + (s.ServicesLevel >= 3 ? c.CorporatePerMatch : 0);
    }
}
