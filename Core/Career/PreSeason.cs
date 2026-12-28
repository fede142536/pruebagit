using System;
using System.Collections.Generic;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>Cómo se juega un torneo de pretemporada.</summary>
    public enum PreSeasonFormat
    {
        /// <summary>Un solo partido por la copa.</summary>
        Duel,
        /// <summary>Tres equipos, todos contra todos.</summary>
        Triangular,
        /// <summary>Cuatro equipos: semifinales, tercer puesto y final.</summary>
        Quadrangular
    }

    /// <summary>En qué quedó la invitación a un torneo de pretemporada.</summary>
    public enum PreSeasonCupState
    {
        /// <summary>Espera respuesta (o todavía no llegó: ver <see cref="PreSeasonCup.OfferedOn"/>).</summary>
        Offered,
        /// <summary>Aceptada: se juega.</summary>
        Accepted,
        /// <summary>Rechazada por la persona.</summary>
        Rejected,
        /// <summary>Venció sin respuesta.</summary>
        Expired,
        /// <summary>Terminó.</summary>
        Finished
    }

    /// <summary>Por qué no se puede agendar un partido o un torneo de pretemporada.</summary>
    public enum PreSeasonAnswer
    {
        /// <summary>Quedó agendado.</summary>
        Done,
        /// <summary>No hay pretemporada en curso o la invitación ya no existe.</summary>
        Closed,
        /// <summary>Ese día el plantel está de vacaciones o recién vuelve.</summary>
        Holiday,
        /// <summary>Está muy cerca del primer partido oficial.</summary>
        TooLate,
        /// <summary>Hay otro partido demasiado cerca.</summary>
        Busy,
        /// <summary>Ya están todos los amistosos que entran en una pretemporada.</summary>
        Full
    }

    /// <summary>En qué pretemporada se juega un torneo.</summary>
    public enum PreSeasonPeriod
    {
        /// <summary>En las dos.</summary>
        Any,
        /// <summary>Solo en la de verano, antes del Apertura.</summary>
        Summer,
        /// <summary>Solo en la de mitad de año, antes del Clausura.</summary>
        MidYear
    }

    /// <summary>Molde de un torneo de pretemporada: de dónde salen los rivales y cuánto pesa el premio.</summary>
    [Serializable]
    public sealed class PreSeasonCupTemplate
    {
        /// <summary>Clave del nombre: <c>pre.cup.&lt;Key&gt;</c> en los textos.</summary>
        public string Key = string.Empty;
        /// <summary>Cómo se juega.</summary>
        public PreSeasonFormat Format;
        /// <summary>Países de los rivales, en el orden en que se reparten los lugares (se repiten si sobran lugares).</summary>
        public string[] Countries = Array.Empty<string>();
        /// <summary>Se juega lejos: el viaje cansa.</summary>
        public bool Abroad;
        /// <summary>Prestigio que tiene que tener el club para que lo inviten.</summary>
        public int MinReputation;
        /// <summary>Multiplicador del premio.</summary>
        public float Prize = 1f;
        /// <summary>Cuándo se juega: los clubes europeos solo salen de gira entre junio y julio, que es cuando preparan su temporada.</summary>
        public PreSeasonPeriod Period;
    }

    /// <summary>
    /// Pretemporada (vive en <c>career.json</c>): vacaciones, trabajo de cada semana, torneos y amistosos. Los arreglos «por enfoque» van en el orden de
    /// <see cref="TrainingFocus"/>: equilibrado, físico, técnico, ataque, defensa y recuperación.
    /// </summary>
    [Serializable]
    public sealed class PreSeasonConfig
    {
        /// <summary>Semanas de preparación con las que empieza una carrera nueva (el plantel ya volvió de las vacaciones).</summary>
        public int FirstCareerWeeks = 3;
        /// <summary>Días de vacaciones que se dan por tomados en una carrera nueva.</summary>
        public int FirstCareerHolidayDays = 19;
        /// <summary>Semanas de preparación que se pueden elegir: mínimo y máximo.</summary>
        public int[] Weeks = { 2, 6 };
        /// <summary>Vacaciones más cortas que se pueden dar.</summary>
        public int MinHolidayDays = 5;
        /// <summary>Vacaciones que propone el plan por defecto, sin pasar de <see cref="DefaultMaxWeeks"/> semanas de preparación.</summary>
        public int DefaultHolidayDays = 21;
        /// <summary>Semanas de preparación máximas del plan por defecto.</summary>
        public int DefaultMaxWeeks = 4;
        /// <summary>Vacaciones más cortas que esto dejan al plantel con menos ganas.</summary>
        public int ShortHolidayDays = 14;
        /// <summary>Desde estos días, el plantel vuelve contento.</summary>
        public int LongHolidayDays = 21;
        /// <summary>Cambio de moral por vacaciones cortas y por vacaciones largas.</summary>
        public float ShortHolidayMorale = -6f, LongHolidayMorale = 4f;

        /// <summary>Los demás clubes de Primera paran, como mucho, estos días antes del Clausura.</summary>
        public int MidYearDays = 56;
        /// <summary>La pretemporada de mitad de año del club empieza cuando no le quedan partidos: desde estos días antes del Clausura (fines de abril)...</summary>
        public int MidYearMaxDays = 90;
        /// <summary>... y no se hace si faltan menos que estos.</summary>
        public int MidYearMinDays = 22;
        /// <summary>Parte de lo que se había puesto a punto entrenando que queda después del receso de mitad de año (en el verano se pierde todo).</summary>
        public float MidYearDrillKept = 0.5f;
        /// <summary>Días antes del Clausura desde los que se juegan amistosos y torneos (es más que en el verano: no están las fiestas en el medio).</summary>
        public int MidYearWindowDays = 35, MidYearCupWindowDays = 28;
        /// <summary>Días antes de su primera fecha desde los que un club europeo está de receso, y semanas que dura su preparación.</summary>
        public int EuropeOffDays = 75, EuropeWeeks = 6;

        /// <summary>Forma física que se pierde por día de vacaciones (1 = a pleno) y lo máximo que se puede perder.</summary>
        public float LossPerDay = 0.018f, MaxLoss = 0.5f;
        /// <summary>Edad desde la que cuesta más volver, y cuánto más se pierde por cada año.</summary>
        public int AgeLossFrom = 29;
        /// <summary>Pérdida extra por año (fracción).</summary>
        public float AgeLossPerYear = 0.025f;
        /// <summary>Diferencia de pérdida entre el de menos y el de más resistencia (fracción).</summary>
        public float StaminaLossSpread = 0.3f;

        /// <summary>Por enfoque: parte de lo que falta para estar a pleno que queda después de una semana de trabajo.</summary>
        public float[] Remaining = { 0.68f, 0.55f, 0.82f, 0.82f, 0.82f, 0.95f };
        /// <summary>Por enfoque: cansancio que suma la semana.</summary>
        public float[] Load = { 0.025f, 0.05f, 0.01f, 0.01f, 0.01f, 0f };
        /// <summary>Por enfoque: parte del cansancio anterior que queda al terminar la semana.</summary>
        public float[] LoadKept = { 0.7f, 0.9f, 0.5f, 0.5f, 0.5f, 0.15f };
        /// <summary>Por enfoque: intensidad con la que se entrena esa semana (0 suave, 1 normal, 2 fuerte).</summary>
        public int[] Intensity = { 1, 2, 1, 1, 1, 0 };
        /// <summary>Multiplicador del riesgo de lesión entrenando en la pretemporada.</summary>
        public float InjuryScale = 1.5f;
        /// <summary>Con el campeonato en marcha: parte de lo que falta para estar a pleno que queda por semana, y parte del cansancio que queda.</summary>
        public float SeasonRemaining = 0.72f, SeasonLoadKept = 0.5f;
        /// <summary>Parte de lo que falta que le queda a quien juega 90 minutos de un partido de pretemporada (suma ritmo).</summary>
        public float MatchRemaining = 0.9f;
        /// <summary>Cansancio que suma un viaje largo.</summary>
        public float TravelLoad = 0.03f;
        /// <summary>Energía de los rivales el día del debut, y tres semanas antes.</summary>
        public float RivalEnergy = 0.86f, RivalEnergyBefore = 0.62f;
        /// <summary>Hasta esta diferencia de energía con los rivales se considera que se llega parejo.</summary>
        public float EvenEnergy = 0.02f;
        /// <summary>Menor energía posible.</summary>
        public float MinEnergy = 0.35f;
        /// <summary>Desde esta forma física se considera que el plantel está a pleno.</summary>
        public float FullShape = 0.995f;
        /// <summary>Trabajo por defecto de las últimas semanas, terminando en la del debut; las anteriores repiten la primera.</summary>
        public TrainingFocus[] DefaultPlan = { TrainingFocus.Physical, TrainingFocus.Balanced, TrainingFocus.Technical };

        /// <summary>Días entre dos partidos de pretemporada, como mínimo.</summary>
        public int MinRestDays = 3;
        /// <summary>Días de trabajo antes del primer partido.</summary>
        public int FirstMatchDay = 4;
        /// <summary>Los partidos se juegan en estos días antes del debut (en las fiestas no se juega).</summary>
        public int WindowDays = 23;
        /// <summary>Días libres de partidos antes del debut.</summary>
        public int QuietDays = 3;
        /// <summary>Días de anticipación para arreglar un amistoso.</summary>
        public int NoticeDays = 2;
        /// <summary>Amistosos que se pueden arreglar en una pretemporada.</summary>
        public int MaxFriendlies = 4;
        /// <summary>Precio de la entrada de un amistoso, como parte del que cobra el local en la liga.</summary>
        public float TicketShare = 0.6f;
        /// <summary>Público de un amistoso, como parte del que iría a un partido de liga contra el mismo rival.</summary>
        public float Demand = 0.55f;
        /// <summary>Prestigio del rival desde el que la visita es un acontecimiento, y cuánto más público lleva la más grande.</summary>
        public int MarqueeFrom = 70;
        /// <summary>Público extra con el rival de más prestigio (fracción).</summary>
        public float MarqueeBonus = 0.6f;
        /// <summary>Parte de la recaudación que se lleva el visitante: con el mismo prestigio y por punto de diferencia.</summary>
        public float VisitorShare = 0.25f, VisitorSharePerPoint = 0.004f;
        /// <summary>Límites de la parte del visitante.</summary>
        public float VisitorShareMin = 0.08f, VisitorShareMax = 0.6f;
        /// <summary>Capacidad estimada del estadio de un club sin ese dato: base y factor por el cuadrado de su prestigio.</summary>
        public int CapacityBase = 6000;
        /// <summary>Lugares por el cuadrado del prestigio.</summary>
        public float CapacityPerReputation = 5.5f;
        /// <summary>Cancha neutral de los torneos: lugares.</summary>
        public int CupCapacity = 40_000;
        /// <summary>Parte que se llena en los torneos, y cuánto suma cada punto del prestigio medio de los dos equipos.</summary>
        public float CupCrowd = 0.35f, CupCrowdPerReputation = 0.007f;

        /// <summary>Invitaciones a torneos por pretemporada.</summary>
        public int CupOffers = 4;
        /// <summary>Días en que llegan las invitaciones, desde el primer día de la pretemporada: después de una temporada y en una carrera nueva.</summary>
        public int[] OfferDays = { 0, 0, 6, 13 };
        /// <summary>Lo mismo en una carrera nueva.</summary>
        public int[] FirstOfferDays = { 0, 0, 0, 2 };
        /// <summary>Días antes del torneo en que vence la invitación.</summary>
        public int ReplyDays = 3;
        /// <summary>Semanas antes del debut desde las que se juegan torneos.</summary>
        public int CupWindowDays = 17;
        /// <summary>Días entre las dos fechas de un cuadrangular, y entre las tres de un triangular.</summary>
        public int CupGapDays = 3;
        /// <summary>Días entre fechas de un triangular (el club juega la primera y la tercera).</summary>
        public int TriangularGapDays = 2;
        /// <summary>Premio del campeón, en dólares, con rivales y club propio del máximo prestigio.</summary>
        public long PurseUsd = 1_200_000;
        /// <summary>Parte del premio que se cobra solo por ir.</summary>
        public float FeeShare = 0.3f;
        /// <summary>Parte del premio que cobra el segundo (además de lo de ir).</summary>
        public float SecondShare = 0.4f;
        /// <summary>Variación al azar del premio (± fracción).</summary>
        public float PurseNoise = 0.1f;
        /// <summary>Redondeo de los premios, en dólares.</summary>
        public long PurseStepUsd = 5_000;
        /// <summary>Diferencia de nivel aceptada entre los rivales de un torneo y el club: por debajo y por encima.</summary>
        public float RivalsBelow = 14f, RivalsAbove = 12f;
        /// <summary>Moral que gana el plantel al ganar un torneo de pretemporada, y popularidad que suma el DT.</summary>
        public float WinMorale = 4f, WinPopularity = 2f;

        /// <summary>Torneos posibles.</summary>
        public PreSeasonCupTemplate[] Cups =
        {
            new PreSeasonCupTemplate { Key = "mar_del_plata", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "Argentina" }, Period = PreSeasonPeriod.Summer },
            new PreSeasonCupTemplate { Key = "cordoba", Format = PreSeasonFormat.Triangular, Countries = new[] { "Argentina" } },
            new PreSeasonCupTemplate { Key = "salta", Format = PreSeasonFormat.Duel, Countries = new[] { "Argentina" }, Prize = 0.8f },
            new PreSeasonCupTemplate { Key = "rio_de_la_plata", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "Uruguay", "Argentina", "Uruguay" } },
            new PreSeasonCupTemplate { Key = "atlantico", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "Brasil", "Uruguay", "Brasil" }, Abroad = true, MinReputation = 45, Prize = 1.1f, Period = PreSeasonPeriod.Summer },
            new PreSeasonCupTemplate { Key = "pacifico", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "Chile", "Colombia", "Ecuador" }, Abroad = true, MinReputation = 35, Prize = 1.1f },
            new PreSeasonCupTemplate { Key = "miami", Format = PreSeasonFormat.Triangular, Countries = new[] { "Inglaterra", "Brasil" }, Abroad = true, MinReputation = 60, Prize = 1.15f, Period = PreSeasonPeriod.MidYear },
            new PreSeasonCupTemplate { Key = "mediterraneo", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "España", "Italia", "España" }, Abroad = true, MinReputation = 60, Prize = 1.2f, Period = PreSeasonPeriod.MidYear },
            new PreSeasonCupTemplate { Key = "madrid", Format = PreSeasonFormat.Duel, Countries = new[] { "España" }, Abroad = true, MinReputation = 55, Period = PreSeasonPeriod.MidYear },
            new PreSeasonCupTemplate { Key = "londres", Format = PreSeasonFormat.Duel, Countries = new[] { "Inglaterra" }, Abroad = true, MinReputation = 55, Period = PreSeasonPeriod.MidYear },
            new PreSeasonCupTemplate { Key = "mendoza", Format = PreSeasonFormat.Quadrangular, Countries = new[] { "Chile", "Argentina", "Argentina" }, Period = PreSeasonPeriod.MidYear }
        };
    }

    /// <summary>Un partido de la pretemporada: amistoso o de un torneo.</summary>
    public sealed class PreSeasonMatch
    {
        /// <summary>Identificador (no se repite entre temporadas).</summary>
        public int Id;
        /// <summary>Día.</summary>
        public DateTime Date;
        /// <summary>Local.</summary>
        public int HomeClubId;
        /// <summary>Visitante.</summary>
        public int AwayClubId;
        /// <summary>Torneo al que pertenece (0 = amistoso).</summary>
        public int CupId;
        /// <summary>Fecha del torneo (desde 1).</summary>
        public int Round = 1;
        /// <summary>Es la final de un torneo (o su único partido).</summary>
        public bool Final;
        /// <summary>Ya se jugó.</summary>
        public bool Played;
        /// <summary>Goles.</summary>
        public int HomeGoals, AwayGoals;
        /// <summary>Penales convertidos en la tanda (0 si no hubo).</summary>
        public int HomePenalties, AwayPenalties;
        /// <summary>Lo que cobra el club por un amistoso: estimado hasta que se juega.</summary>
        public long Income;

        /// <summary>Ganador contando los penales (0 si fue empate).</summary>
        public int WinnerId => HomeGoals + HomePenalties * 0.01 > AwayGoals + AwayPenalties * 0.01 ? HomeClubId
            : HomeGoals + HomePenalties * 0.01 < AwayGoals + AwayPenalties * 0.01 ? AwayClubId : 0;

        /// <summary>Juega un club.</summary>
        /// <param name="clubId">Club.</param>
        public bool Involves(int clubId) => HomeClubId == clubId || AwayClubId == clubId;
    }

    /// <summary>Un torneo de pretemporada: la invitación y, si se acepta, cómo va.</summary>
    public sealed class PreSeasonCup
    {
        /// <summary>Identificador (no se repite entre temporadas).</summary>
        public int Id;
        /// <summary>Nombre: <c>pre.cup.&lt;Key&gt;</c> en los textos.</summary>
        public string Key = string.Empty;
        /// <summary>Cómo se juega.</summary>
        public PreSeasonFormat Format;
        /// <summary>En qué quedó la invitación.</summary>
        public PreSeasonCupState State;
        /// <summary>Se juega lejos: el viaje cansa.</summary>
        public bool Abroad;
        /// <summary>Clubes que juegan, el propio primero.</summary>
        public readonly List<int> ClubIds = new List<int>();
        /// <summary>Día en que llega la invitación.</summary>
        public DateTime OfferedOn;
        /// <summary>Último día para contestar.</summary>
        public DateTime Deadline;
        /// <summary>Primer día de juego.</summary>
        public DateTime FirstDay;
        /// <summary>Lo que se cobra por ir.</summary>
        public long Fee;
        /// <summary>Premio del campeón (además de lo de ir).</summary>
        public long Prize;
        /// <summary>Premio del segundo (además de lo de ir).</summary>
        public long SecondPrize;
        /// <summary>Campeón (0 si no terminó).</summary>
        public int ChampionClubId;
        /// <summary>Segundo (0 si no terminó).</summary>
        public int RunnerUpClubId;

        /// <summary>Clave del nombre en los textos.</summary>
        public string NameKey => "pre.cup." + Key;

        /// <summary>Rivales.</summary>
        public IEnumerable<int> Rivals
        {
            get
            {
                for (int i = 1; i < ClubIds.Count; i++)
                {
                    yield return ClubIds[i];
                }
            }
        }

        /// <summary>Días en que juega el club, si acepta.</summary>
        /// <param name="cfg">Parámetros.</param>
        public DateTime[] MatchDays(PreSeasonConfig cfg) => Format == PreSeasonFormat.Duel ? new[] { FirstDay }
            : new[] { FirstDay, FirstDay.AddDays(Format == PreSeasonFormat.Triangular ? 2 * cfg.TriangularGapDays : cfg.CupGapDays) };

        /// <summary>Último día del torneo.</summary>
        /// <param name="cfg">Parámetros.</param>
        public DateTime LastDay(PreSeasonConfig cfg)
        {
            DateTime[] days = MatchDays(cfg);
            return days[days.Length - 1];
        }
    }

    /// <summary>Cuánto dejaría un amistoso, para decidir antes de arreglarlo.</summary>
    public struct FriendlyQuote
    {
        /// <summary>Público esperado.</summary>
        public int Spectators;
        /// <summary>Recaudación total.</summary>
        public long Gate;
        /// <summary>Lo que se lleva el visitante.</summary>
        public long VisitorFee;
        /// <summary>Lo que le queda al club de la persona.</summary>
        public long Income;
    }

    /// <summary>La pretemporada en curso: cuándo vuelve el plantel, qué trabaja cada semana y con cuánto cansancio carga.</summary>
    public sealed class PreSeasonPlan
    {
        /// <summary>Primer día de vacaciones.</summary>
        public DateTime HolidayStart;
        /// <summary>Día en que el plantel vuelve a trabajar.</summary>
        public DateTime Return;
        /// <summary>Primera fecha del torneo que se prepara.</summary>
        public DateTime Opener;
        /// <summary>Trabajo de cada semana, desde la vuelta.</summary>
        public readonly List<TrainingFocus> Weeks = new List<TrainingFocus>();
        /// <summary>Cansancio acumulado (se descuenta de la energía).</summary>
        public float Load;
        /// <summary>Es la de mitad de año, entre el Apertura y el Clausura.</summary>
        public bool MidYear;
        /// <summary>La persona ya revisó el plan (deja de figurar entre los asuntos por resolver).</summary>
        public bool Confirmed;

        /// <summary>Días de vacaciones.</summary>
        public int HolidayDays => Math.Max(0, (int)(Return - HolidayStart).TotalDays);
    }
}
