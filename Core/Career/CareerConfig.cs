using System;
using Football.Core.Management;

namespace Football.Core.Career
{
    /// <summary>
    /// Parámetros del modo carrera que no son de economía ni de plantel (esos están en <c>finance.json</c> y
    /// <c>management.json</c>): calendario, ventanas de pases, descensos, clasificación a copas, ojeadores y valores iniciales de
    /// los clubes. Se guarda en <c>Data/balance/career.json</c> (HeadlessSim <c>--dump-career-config</c>).
    /// </summary>
    public sealed class CareerConfig
    {
        /// <summary>Mes de la primera jornada de cada temporada.</summary>
        public int SeasonStartMonth = 1;
        /// <summary>Día de la primera jornada de cada temporada.</summary>
        public int SeasonStartDay = 25;
        /// <summary>Días entre jornadas.</summary>
        public int DaysBetweenRounds = 7;
        /// <summary>Días desde la primera fecha del año hasta la del Clausura (fines de julio): entre medio está el receso.</summary>
        public int ClausuraFirstDay = 182;
        /// <summary>Con muchas fechas el Clausura arranca antes, para que la última caiga como mucho estos días después de la primera del año (fines de noviembre).</summary>
        public int ClausuraLastDay = 308;
        /// <summary>Días que quedan siempre entre la última fecha del Apertura y la primera del Clausura.</summary>
        public int BreakBetweenTournaments = 28;
        /// <summary>Meses con el libro de pases abierto (1 = enero).</summary>
        public int[] TransferWindowMonths = { 1, 2, 7, 8 };
        /// <summary>Con el libro cerrado también llegan ofertas, menos seguido: factor sobre las probabilidades semanales.</summary>
        public float ClosedWindowOfferScale = 0.4f;
        /// <summary>Años de contrato del que se vendió con el libro cerrado y se le vencía el suyo antes de que abriera.</summary>
        public int SoldAheadYears = 2;
        /// <summary>Días que vale una oferta recibida.</summary>
        public int OfferValidDays = 30;
        /// <summary>Probabilidad semanal de que un rival ofrezca por un jugador del usuario con el libro abierto.</summary>
        public float RivalOfferChancePerWeek = 0.3f;
        /// <summary>Fracción del valor de mercado que ofrece un rival (antes de negociar).</summary>
        public float RivalOfferShare = 0.85f;
        /// <summary>Probabilidad semanal (con el libro abierto) de que un club ofrezca por un jugador de la lista de transferibles o cedibles.</summary>
        public float ListedOfferChancePerWeek = 0.5f;
        /// <summary>Lo que paga un club por un jugador que no está en la lista, como múltiplo de su valor de mercado: media y dispersión por perfil de club (comprador, canterano, defensivo).</summary>
        public float[] UnlistedOfferMean = { 1.15f, 0.95f, 0.85f };
        /// <summary>Dispersión (± la mitad) de esa oferta.</summary>
        public float UnlistedOfferSpread = 0.4f;
        /// <summary>Lo que paga un club por un jugador de la lista, como múltiplo del precio pedido: media por perfil de club.</summary>
        public float[] ListedOfferMean = { 1.0f, 0.9f, 0.85f };
        /// <summary>Dispersión (± la mitad) de esa oferta.</summary>
        public float ListedOfferSpread = 0.3f;
        /// <summary>Precio que se pide por defecto al poner a un jugador en la lista: múltiplo de su valor de mercado.</summary>
        public float ListedAskFactor = 1.2f;
        /// <summary>Fracción de las ofertas por jugadores de la lista que son préstamos cuando el jugador está en las dos listas.</summary>
        public float ListedLoanShare = 0.5f;
        /// <summary>Probabilidad de que un préstamo ofrecido traiga compra obligatoria.</summary>
        public float LoanObligationChance = 0.4f;
        /// <summary>Fracción del sueldo que paga el club que recibe un préstamo: mínimo y máximo.</summary>
        public float LoanWageShareMin = 0.5f, LoanWageShareMax = 1f;
        /// <summary>Minutos que tiene que jugar un prestado para que se active la compra obligatoria.</summary>
        public float LoanMinMinutes = 900f;
        /// <summary>Un club presta a quien no está entre sus mejores: puesto del plantel (por media) desde el que acepta ceder.</summary>
        public int LoanLenderRank = 12;
        /// <summary>Cláusula de recompra: el club comprador la acepta si el monto pedido es al menos este múltiplo del precio de la venta.</summary>
        public float BuybackMinFactor = 1.25f;
        /// <summary>Años máximos de una cláusula de recompra.</summary>
        public int BuybackMaxYears = 3;
        /// <summary>Plantel de la media (puesto) a partir del cual un jugador que recibe una oferta ya no se considera titular.</summary>
        public int StarterRank = 14;
        /// <summary>Moral que pierde un jugador al que le rechazan una oferta cuando quería irse, y cuando dudaba.</summary>
        public float RejectWantsOutMorale = 15f, RejectOpenMorale = 6f;
        /// <summary>Moral que gana un jugador al que le rechazan una oferta cuando quería quedarse.</summary>
        public float RejectWantsStayMorale = 4f;
        /// <summary>Moral que pierde quien quería quedarse y se vende igual.</summary>
        public float SoldAgainstWillMorale = 10f;
        /// <summary>Aumento de sueldo con el que se queda un jugador que dudaba (fracción del sueldo actual) y años del contrato nuevo.</summary>
        public float KeepRaise = 0.2f;
        /// <summary>Años del contrato nuevo.</summary>
        public int KeepYears = 3;
        /// <summary>Moral que gana quien se queda con la mejora.</summary>
        public float KeepMoraleBonus = 10f;
        /// <summary>Contraoferta: cuánto más que su primera oferta llega a pagar un club, como fracción, por perfil de club (comprador, canterano, defensivo): lo mínimo y lo máximo.</summary>
        public float[] CounterRoomMin = { 0.12f, 0.05f, 0.03f }, CounterRoomMax = { 0.45f, 0.3f, 0.22f };
        /// <summary>Por mucho que lo quiera, un club no llega a pagar más que este múltiplo de su valor de mercado (salvo que ya lo haya ofrecido).</summary>
        public float CounterMostOverValue = 1.7f;
        /// <summary>En una cesión, puntos del sueldo que puede sumar como mucho el club que lo recibe.</summary>
        public int CounterWagePoints = 40;
        /// <summary>Cuántas veces se sienta a negociar un club: la última respuesta es su última palabra.</summary>
        public int CounterRounds = 3;
        /// <summary>Parte del camino hasta lo pedido (o hasta su límite) que recorre en cada respuesta.</summary>
        public float CounterMeet = 0.6f;
        /// <summary>Pedirle más que este múltiplo de su límite puede hacer que se levante de la mesa, con esta probabilidad.</summary>
        public float CounterWalkAway = 1.35f, CounterWalkAwayChance = 0.65f;
        /// <summary>Cuánto cambia el pedido con cada toque (fracción de la oferta) y puntos de sueldo en una cesión.</summary>
        public float CounterStep = 0.05f;
        /// <summary>Puntos del sueldo que cambia el pedido con cada toque en una cesión.</summary>
        public int CounterWageStep = 10;
        /// <summary>Pedido, como múltiplo de la oferta: hasta el primero suena razonable y hasta el segundo, ambicioso; más arriba, se pueden levantar.</summary>
        public float[] CounterMoods = { 1.12f, 1.4f };
        /// <summary>Clubes que descienden al terminar la temporada (por promedios y por tabla anual).</summary>
        public int RelegatedClubs = 2;
        /// <summary>De ellos, cuántos bajan por los promedios; el resto, por la tabla anual.</summary>
        public int RelegatedByAverages = 1;
        /// <summary>Ingreso anual estimado por punto de reputación sobre el piso (para ajustar la masa salarial inicial al tamaño del club).</summary>
        public long RevenuePerReputation = 330_000_000;
        /// <summary>Reputación por debajo de la cual el ingreso estimado es el mínimo.</summary>
        public int RevenueFloorReputation = 30;
        /// <summary>Qué parte del ingreso estimado se va en sueldos al empezar.</summary>
        public float WageToRevenue = 0.8f;
        /// <summary>Límites del ajuste de sueldos iniciales (1 = tal cual los pide el mercado).</summary>
        public float MinWageScale = 0.4f, MaxWageScale = 1.5f;
        /// <summary>Tope de plantel de los clubes que maneja la computadora: al cerrar la temporada sueltan al excedente (los de menor nivel).</summary>
        public int MaxAiSquadSize = 32;
        /// <summary>Arqueros que un club de la computadora nunca baja al soltar el excedente.</summary>
        public int MinAiGoalkeepers = 3;
        /// <summary>Clubes que se clasifican a la copa internacional por la tabla anual.</summary>
        public int CupQualifiers = 4;
        /// <summary>Por debajo de este valor (en pesos), el valor de un club guardado está en dólares (partidas anteriores a D-208) y se convierte al abrirla.</summary>
        public long MinClubValuePesos = 1_000_000_000L;
        /// <summary>Temporadas que cuenta la tabla de promedios.</summary>
        public int AveragesSeasons = 3;
        /// <summary>Días que tarda un ojeador en entregar su informe.</summary>
        public int ScoutDays = 14;
        /// <summary>Formación con la que juega la IA de cada club.</summary>
        public string Formation = "4-4-2";
        /// <summary>Media del plantel que corresponde a una reputación de 50.</summary>
        public float ReputationPivotRating = 66f;
        /// <summary>Puntos de reputación por punto de media del plantel.</summary>
        public float ReputationPerRating = 4f;
        /// <summary>Fin de temporada, clubes de la computadora: parte de los ingresos corrientes, ya pagado el funcionamiento, que destinan a sueldos.</summary>
        public float AiWageShare = 0.82f;
        /// <summary>Lo mismo si la caja está en rojo: ajustan para salir de la deuda.</summary>
        public float AiDebtWageShare = 0.65f;
        /// <summary>Lo mismo cuando la caja supera un año de ingresos: gastan lo que sobra en el plantel.</summary>
        public float AiRichWageShare = 1.05f;
        /// <summary>Cuánto pueden subir los sueldos de una temporada a otra (1,3 = 30 %).</summary>
        public float AiMaxWageRise = 1.3f;
        /// <summary>Cuánto pueden bajarlos los clubes en deuda (renegocian contratos).</summary>
        public float AiMaxWageCut = 0.6f;
        /// <summary>Rebaja máxima por año de los sueldos de un club sin deuda que paga más de lo que puede sostener: los contratos nuevos se firman más bajos.</summary>
        public float AiWageTrim = 0.9f;
        /// <summary>Dinero en caja inicial por punto de reputación.</summary>
        public long CashPerReputation = 40_000_000;
        /// <summary>Fracción de la caja que se reserva para fichajes al empezar.</summary>
        public float TransferBudgetShare = 0.3f;
        /// <summary>Margen del presupuesto de sueldos sobre la masa salarial inicial.</summary>
        public float WageBudgetMargin = 1.1f;
        /// <summary>Socios por punto de reputación.</summary>
        public int MembersPerReputation = 900;
        /// <summary>Años de contrato iniciales (mínimo y máximo).</summary>
        public int[] ContractYears = { 1, 5 };
        /// <summary>Años del primer contrato de un juvenil que sube de la cantera.</summary>
        public int YouthContractYears = 3;
        /// <summary>Máximo de años de un contrato (alta y renovación).</summary>
        public int MaxContractYears = 5;
        /// <summary>Aumento de sueldo que pide un jugador al renovar, sobre el que cobra (0,10 = 10 %).</summary>
        public float RenewalRaise = 0.10f;
        /// <summary>Moral por debajo de la cual un jugador no quiere renovar.</summary>
        public float RenewalMinMorale = 30f;
        /// <summary>Edades hasta las que se puede firmar 5, 4, 3 y 2 años de renovación (después, un año).</summary>
        public int[] RenewalAgeLimits = { 29, 31, 33, 35 };
        /// <summary>Nacionalidad de los jugadores que no ocupan cupo de extranjeros.</summary>
        public string HomeNationality = "ARG";
        /// <summary>Extranjeros con contrato que puede tener un club (Liga Profesional).</summary>
        public int MaxForeignersPerClub = 6;
        /// <summary>Extranjeros que se pueden anotar en la planilla de un partido (titulares y suplentes).</summary>
        public int MaxForeignersPerMatch = 5;
        /// <summary>Días que tarda un jugador en responder una oferta de renovación (mínimo y máximo).</summary>
        public int[] RenewalThinkDays = { 3, 14 };
        /// <summary>Veces que un jugador contraoferta antes de negarse a renovar.</summary>
        public int RenewalMaxRounds = 3;
        /// <summary>Qué tanto más sueldo pide al renovar según su personalidad (equilibrado, profesional, líder, ambicioso, leal, temperamental).</summary>
        public float[] RenewalWageFactor = { 1.0f, 1.05f, 1.1f, 1.25f, 0.9f, 1.15f };
        /// <summary>Cuánto pesa el sueldo en la decisión de un jugador (equilibrado, profesional, líder, ambicioso, leal, temperamental).</summary>
        public float[] RenewalWageWeight = { 1.0f, 1.0f, 0.9f, 0.8f, 0.7f, 1.1f };
        /// <summary>Cuánto pesan los años de contrato en la decisión.</summary>
        public float[] RenewalYearsWeight = { 0.6f, 0.6f, 0.6f, 0.5f, 0.8f, 0.4f };
        /// <summary>Cuánto pesa el rol prometido (los ambiciosos lo valoran más).</summary>
        public float[] RenewalRoleWeight = { 0.8f, 0.7f, 0.9f, 1.4f, 0.5f, 0.8f };
        /// <summary>Lo máximo que suma pagar de más: ofrecer el doble de sueldo no compra todo.</summary>
        public float RenewalWageBonusCap = 0.5f;
        /// <summary>Si el jugador reclama minutos, el rol pesa esta cantidad de veces más.</summary>
        public float RenewalPlayingTimeBoost = 2f;
        /// <summary>Años de diferencia con los que se agota el peso de los años (de −1 a +1).</summary>
        public float RenewalYearsSpan = 3f;
        /// <summary>Edades hasta las que un jugador pide <see cref="RenewalYearsWanted"/> años mínimos (después, un año).</summary>
        public int[] RenewalYearsByAge = { 23, 27, 30 };
        /// <summary>Años mínimos que pide un jugador de cada tramo de <see cref="RenewalYearsByAge"/>.</summary>
        public int[] RenewalYearsWanted = { 4, 3, 2 };
        /// <summary>Minutos que debe haber jugado el que más jugó del plantel para que se reclame lugar (evita pedidos al comienzo de la temporada).</summary>
        public float RenewalMinSeasonMinutes = 450f;
        /// <summary>Un jugador entre los N mejores del plantel (por media) espera ser titular.</summary>
        public int RenewalStarterRank = 14;
        /// <summary>Si jugó menos que esta parte de los minutos del que más jugó, reclama más lugar.</summary>
        public float RenewalMinutesShare = 0.4f;
        /// <summary>Años que firma un jugador libre en un club de la computadora (de 1 a esta cantidad).</summary>
        public int FreeAgentContractYears = 3;
        /// <summary>Qué parte del sueldo de mercado cobra un jugador libre (sin pase, firma más barato).</summary>
        public float FreeAgentWageFactor = 0.7f;
        /// <summary>Probabilidad de que un club de la computadora renueve a un jugador cuyo contrato vence (los de menor nivel del plantel se van libres).</summary>
        public float AiRenewalChance = 0.75f;
        /// <summary>Plantel mínimo que un club de la computadora completa con jugadores libres al cerrar la temporada.</summary>
        public int MinAiSquadSize = 22;
        /// <summary>Puntos de media por debajo del mejor jugador libre con los que un club de la computadora igual prefiere subir a su canterano.</summary>
        public float AiYouthPreference = 4f;
        /// <summary>Cláusula de rescisión inicial, en veces el valor de mercado.</summary>
        public float ReleaseClauseFactor = 2.5f;
        /// <summary>Capacidad (1–20) del cuerpo técnico inicial de un club de reputación 50.</summary>
        public int StaffAbilityPivot = 10;
        /// <summary>Sueldo semanal de un integrante del cuerpo técnico por punto de capacidad.</summary>
        public long StaffWagePerAbility = 150_000;
        /// <summary>Plazas de estacionamiento iniciales por jerarquía (grande, media, desarrollo).</summary>
        public int[] InitialParking = { 3000, 1500, 600 };
        /// <summary>Estado inicial del campo por jerarquía (2 bueno, 1 regular).</summary>
        public int[] InitialPitch = { 2, 1, 1 };
        /// <summary>Días desde la primera fecha del año hasta cada ronda de la Copa Argentina: a mitad de semana, sin chocar con las copas continentales ni caer en el receso de junio y julio.</summary>
        public int[] CupRoundDays = { 10, 45, 80, 115, 185, 234 };
        /// <summary>Días entre rondas de la copa, si hay más que las previstas.</summary>
        public int CupRoundSpacingDays = 35;
        /// <summary>Fechas finales en las que un partido puede ser «decisivo» o «sin nada en juego».</summary>
        public int DecisiveRounds = 3;
        /// <summary>Partidos que cuenta la racha.</summary>
        public int FormMatches = 5;
        /// <summary>Cantidad de clubes desde la que cada torneo se juega en dos zonas con cruces interzonales (por debajo, todos contra todos).</summary>
        public int ZoneSplitFrom = 24;

        /// <summary>Semanas entre la primera y la última fecha de cada rueda del Nacional B en zonas: las que sobran son fines de semana libres repartidos, para que el receso no dure tres meses.</summary>
        public int SecondDivisionWheelWeeks = 18;
        /// <summary>Cantidades de clubes de Primera entre las que se elige al crear la carrera (la mayor es «todos», sin Nacional B).</summary>
        public int[] PrimeraSizes = { 30, 24, 22, 20, 18, 16 };
        /// <summary>Clubes mínimos del Nacional B (si no, la cantidad de Primera no se ofrece).</summary>
        public int MinSecondDivisionClubs = 6;
        /// <summary>Clubes del Nacional B que ascienden: el campeón y el ganador del reducido.</summary>
        public int PromotedClubs = 2;
        /// <summary>Hasta qué puesto de cada zona del Nacional B se pelea el ascenso (el primero juega la final; los demás, el reducido). Con una sola tabla, cuántos juegan el reducido. Se ajusta a la potencia de dos que entre.</summary>
        public int ReducidoTeams = 8;
        /// <summary>Días entre el último partido del Nacional B y los primeros por el ascenso, y entre las rondas del reducido.</summary>
        public int PlayoffDelayDays = 3, ReducidoSpacingDays = 3;
        /// <summary>Días antes de un partido de local en que los socios revisan el precio.</summary>
        public int SupporterReviewDaysBefore = 3;
        /// <summary>Localía: espectadores con los que la hinchada aprieta al máximo.</summary>
        public int FullSupportSpectators = 40000;
        /// <summary>Localía: empuje de una cancha llena por chica que sea (0–1); el resto depende de cuánta gente va.</summary>
        public float SmallGroundSupport = 0.55f;
        /// <summary>Localía en las copas continentales (0–1); la final es en cancha neutral.</summary>
        public float ContinentalHomeSupport = 0.9f;
        /// <summary>Probabilidad de lluvia de cada mes (enero a diciembre; otoño e invierno más lluviosos).</summary>
        public float[] RainChanceByMonth = { 0.25f, 0.25f, 0.3f, 0.3f, 0.25f, 0.2f, 0.2f, 0.2f, 0.25f, 0.3f, 0.3f, 0.25f };
        /// <summary>Probabilidad de cielo nublado cuando no llueve.</summary>
        public float CloudChance = 0.35f;
        /// <summary>Temperatura media de cada mes (°C, clima templado del Río de la Plata).</summary>
        public float[] MeanTemperatureByMonth = { 25f, 24f, 22f, 18f, 14f, 11f, 10f, 12f, 14f, 17f, 21f, 24f };
        /// <summary>Desvío de la temperatura del día respecto de la media (°C).</summary>
        public float TemperatureSpread = 4f;
        /// <summary>Grados menos cuando llueve.</summary>
        public float RainCooling = 3f;
        /// <summary>Asistencia y precios de entradas.</summary>
        public AttendanceConfig Attendance = new AttendanceConfig();
        /// <summary>Directiva y popularidad del DT.</summary>
        public BoardConfig Board = new BoardConfig();
        /// <summary>Socios.</summary>
        public SupporterConfig Supporters = new SupporterConfig();
        /// <summary>Remodelación del estadio.</summary>
        public StadiumConfig Stadium = new StadiumConfig();
        /// <summary>Selección nacional: fechas FIFA y convocatorias.</summary>
        public InternationalConfig International = new InternationalConfig();
        /// <summary>Viajes y altura.</summary>
        public TravelConfig Travel = new TravelConfig();
        /// <summary>Desgaste y cuidado del césped.</summary>
        public PitchCareConfig PitchCare = new PitchCareConfig();
        /// <summary>Torneo de reserva.</summary>
        public ReserveLeagueConfig ReserveLeague = new ReserveLeagueConfig();
        /// <summary>Prensa y rumores: titulares semanales.</summary>
        public PressConfig Press = new PressConfig();
        /// <summary>Proyectos plurianuales del club.</summary>
        public ProjectConfig Projects = new ProjectConfig();
        /// <summary>Presión de la directiva y los hinchas por el dinero sin invertir.</summary>
        public InvestmentConfig Investment = new InvestmentConfig();
        /// <summary>Cómo se elige a qué juega cada club de la computadora.</summary>
        public IdentityConfig Identity = new IdentityConfig();
        /// <summary>Partidos mínimos para ser «mejor jugador» o «mejor fichaje» en el resumen de temporada.</summary>
        public int RecapMinMatches = 8;
        /// <summary>Revisión de mitad de temporada con la directiva.</summary>
        public CheckpointConfig Checkpoint = new CheckpointConfig();
        /// <summary>Rivalidades y clásicos: efectos del resultado y aviso previo.</summary>
        public DerbyConfig Derbies = new DerbyConfig();
        /// <summary>Asistente técnico: umbrales de sus consejos.</summary>
        public AssistantConfig Assistant = new AssistantConfig();
        /// <summary>Clubes de la computadora con vida propia: traspasos entre ellos y cambios de técnico.</summary>
        public AiWorldConfig AiWorld = new AiWorldConfig();
        /// <summary>Historial del mercado: cuánto se guarda de los demás clubes.</summary>
        public TransferLogConfig TransferLog = new TransferLogConfig();
        /// <summary>Lista de ojeo y objetivos de fichaje.</summary>
        public ShortlistConfig Shortlist = new ShortlistConfig();
        /// <summary>Clubes de afuera de las ligas de la partida que venden jugadores.</summary>
        public OutsideMarketConfig Outside = new OutsideMarketConfig();
        /// <summary>Pretemporada: vacaciones, preparación física, torneos de verano y amistosos.</summary>
        public PreSeasonConfig PreSeason = new PreSeasonConfig();
        /// <summary>Estadísticas de los jugadores.</summary>
        public PlayerStatsConfig PlayerStats = new PlayerStatsConfig();
        /// <summary>Ligas de otros países que se juegan solas mientras corre la carrera.</summary>
        public Football.Core.Competitions.WorldLeaguesConfig World = new Football.Core.Competitions.WorldLeaguesConfig();
        /// <summary>Reclutamiento de juveniles en las provincias.</summary>
        public RecruitingConfig Recruiting = new RecruitingConfig();
        /// <summary>Cómo se negocian los pases.</summary>
        public DealConfig Deals = new DealConfig();
        /// <summary>Presupuesto del club del usuario.</summary>
        public BudgetConfig Budget = new BudgetConfig();
        /// <summary>Consecuencias de vivir con la caja en rojo.</summary>
        public DebtConfig Debt = new DebtConfig();
        /// <summary>Cuerpo técnico del club del usuario: contrataciones, cursos y lo que aporta cada puesto.</summary>
        public StaffConfig Staff = new StaffConfig();
        /// <summary>Representantes, precontratos y cierre de la ventana de pases.</summary>
        public AgentConfig Agents = new AgentConfig();
        /// <summary>Relaciones entre jugadores, grupitos y mentoría.</summary>
        public RelationshipConfig Relations = new RelationshipConfig();
        /// <summary>Días antes de que venzan los contratos en que pasan a la lista de asuntos por resolver.</summary>
        public int ExpiringMatterDays = 150;
        /// <summary>Días que una noticia sin abrir sigue contando como nueva.</summary>
        public int NewsFreshDays = 21;
        /// <summary>Rescisión de contratos: costo para el club y a quién le cae mal.</summary>
        public ReleaseConfig Release = new ReleaseConfig();
        /// <summary>Cuerpo médico: carga de partidos, riesgo de lesión y recuperación apurada.</summary>
        public MedicalConfig Medical = new MedicalConfig();
        /// <summary>Umbrales del análisis posterior al partido.</summary>
        public AnalysisConfig Analysis = new AnalysisConfig();
        /// <summary>Carrera del DT: advertencias, reputación y ofertas de trabajo.</summary>
        public JobConfig Jobs = new JobConfig();
        /// <summary>Entrenamiento del club del usuario.</summary>
        public TrainingConfig Training = new TrainingConfig();
        /// <summary>Medidor de gestión.</summary>
        public RatingConfig Rating = new RatingConfig();
        /// <summary>Cupos de Argentina en las copas continentales.</summary>
        public Football.Core.Competitions.ContinentalConfig Continental = new Football.Core.Competitions.ContinentalConfig();

        // ------------------------------------------------------------------ juveniles y reserva

        /// <summary>Edad mínima para jugar en primera.</summary>
        public int MinFirstTeamAge = 16;
        /// <summary>Edad máxima en la reserva (el año que la superan, firman contrato de primera o se van libres).</summary>
        public int MaxReserveAge = 21;
        /// <summary>Tamaño máximo de la reserva (al cierre de temporada se suelta al excedente de menor potencial).</summary>
        public int MaxReserveSize = 24;
        /// <summary>Tamaño máximo de la reserva de los clubes de la computadora (pagan sus sueldos).</summary>
        public int MaxAiReserveSize = 10;
        /// <summary>Sueldo del juvenil de la reserva respecto del que pediría un profesional.</summary>
        public float YouthWageFactor = 0.35f;
        /// <summary>Años del contrato profesional que se firma al subir a primera.</summary>
        public int PromotedContractYears = 3;
        /// <summary>Titulares de la reserva simulada (juegan 90 minutos por semana).</summary>
        public int ReserveStarters = 14;
        /// <summary>Suplentes de la reserva simulada que juegan <see cref="ReserveBenchMinutes"/> por semana.</summary>
        public int ReserveBench = 4;
        /// <summary>Minutos semanales de los titulares de la reserva.</summary>
        public float ReserveStarterMinutes = 90f;
        /// <summary>Minutos semanales de los suplentes de la reserva.</summary>
        public float ReserveBenchMinutes = 30f;
        /// <summary>Moral a la que tiende un juvenil que juega en la reserva, y a la que tiende el que no juega.</summary>
        public float ReservePlayingMorale = 65f, ReserveIdleMorale = 35f;
        /// <summary>Cuánto se acerca la moral a su objetivo cada semana (0–1).</summary>
        public float ReserveMoraleStep = 0.15f;
        /// <summary>Edad hasta la que el jugador se desarrolla.</summary>
        public int DevMaxAge = 24;
        /// <summary>Puntos de atributo por semana en el mejor caso (joven, jugando, motivado).</summary>
        public float DevPointsPerWeek = 0.6f;
        /// <summary>Factor por edad desde los 16 años (un valor por año; la edad mayor repite el último).</summary>
        public float[] DevAgeFactor = { 1f, 1f, 0.95f, 0.85f, 0.75f, 0.6f, 0.5f, 0.4f, 0.3f };
        /// <summary>Minutos semanales con los que el desarrollo es completo (90 = un partido).</summary>
        public float DevFullMinutes = 90f;
        /// <summary>Desarrollo sin jugar nada, respecto del completo (0–1).</summary>
        public float DevIdleShare = 0.35f;
        /// <summary>Rango del factor de moral: con 0 de moral el primero, con 100 el segundo.</summary>
        public float[] DevMoraleRange = { 0.6f, 1.2f };
        /// <summary>Rango del factor del entrenador de juveniles: con capacidad 1 el primero, con 20 el segundo.</summary>
        public float[] DevCoachRange = { 0.8f, 1.25f };
        /// <summary>Puntos que faltan para el potencial a partir de los cuales el desarrollo se frena.</summary>
        public float DevSlowGap = 10f;
        /// <summary>Error máximo (en puntos) con el que se ve el potencial de un juvenil propio con el peor entrenador; con el mejor casi no hay error.</summary>
        public float PotentialNoise = 10f;
        /// <summary>Media mínima respecto del peor titular de un club de la computadora para que suba un canterano que cumple la edad máxima.</summary>
        public int AiPromoteMargin = 3;
        /// <summary>Puesto en el plantel (de mejor a peor, desde 0) cuyo nivel sirve de vara para subir a un canterano en un club de la computadora.</summary>
        public int AiPromoteRank = 17;

        // ------------------------------------------------------------------ declive y partidos de reserva

        /// <summary>Edad mínima a la que puede empezar el declive; cada jugador arranca entre esa edad y esa edad más <see cref="DeclineOnsetSpread"/> - 1 (al azar, fijo por jugador).</summary>
        public int DeclineMinAge = 30;
        /// <summary>Años entre los que se reparte el comienzo del declive.</summary>
        public int DeclineOnsetSpread = 4;
        /// <summary>Puntos de atributo por semana que pierde en el primer año de declive (con velocidad media).</summary>
        public float DeclinePointsPerWeek = 0.25f;
        /// <summary>Aumento del declive por cada año transcurrido desde que empezó (fracción).</summary>
        public float DeclineAcceleration = 0.25f;
        /// <summary>Rango de la velocidad personal de declive (fija por jugador): mínimo y máximo.</summary>
        public float[] DeclineSpeedRange = { 0.5f, 1.5f };
        /// <summary>Variación semanal al azar del declive (±fracción).</summary>
        public float DeclineWeeklyNoise = 0.5f;
        /// <summary>Fracción de los puntos perdidos que cae en atributos físicos.</summary>
        public float DeclinePhysicalShare = 0.65f;
        /// <summary>Los arqueros declinan más despacio (factor).</summary>
        public float DeclineGoalkeeperFactor = 0.6f;
        /// <summary>Los profesionales declinan más despacio (factor).</summary>
        public float DeclineProfessionalFactor = 0.7f;
        /// <summary>Edad hasta la que un jugador del archivo real tiene margen de crecimiento sobre su nivel actual.</summary>
        public int PotentialGrowthAge = 24;

        /// <summary>Potencial medio que suma (o resta) a la camada anual cada punto de prestigio del club por encima (o por debajo) del promedio de los clubes de la partida.</summary>
        public float YouthPotentialPerPrestige = 0.1f;
        /// <summary>Puntos de potencial por cada año que le falta para <see cref="PotentialGrowthAge"/>.</summary>
        public int PotentialPerYoungYear = 2;

        /// <summary>Jugadores de primera sin convocar (casi sin minutos en la semana) que como máximo se suman al partido de la reserva.</summary>
        public int ReserveFirstTeamMax = 8;
        /// <summary>Minutos del partido de la reserva que juega un jugador de primera sin convocar.</summary>
        public float ReserveFirstTeamMinutes = 90f;
        /// <summary>Minutos en la semana por debajo de los cuales un jugador de primera cuenta como «sin convocar» (los suplentes que no entran también).</summary>
        public float ReserveIdleMinutesBelow = 20f;
        /// <summary>Moral que suma jugar en la reserva a un jugador de primera sin convocar (no pasa del tope de moral).</summary>
        public float ReserveFirstTeamMorale = 2f;
        /// <summary>Estado físico (0–1) que gasta el partido de la reserva a un jugador de primera: es menos que un partido oficial.</summary>
        public float ReserveFirstTeamFitnessCost = 0.04f;
        /// <summary>Probabilidad semanal de que la reserva juegue su partido.</summary>
        public float ReserveMatchChance = 0.6f;
        /// <summary>Probabilidad de gol por partido según la línea del jugador: arquero, defensa, medio y ataque.</summary>
        public float[] ReserveGoalChance = { 0f, 0.03f, 0.08f, 0.22f };
        /// <summary>Probabilidad de asistencia respecto de la de gol.</summary>
        public float ReserveAssistShare = 0.8f;

        // ------------------------------------------------------------------ fases finales

        /// <summary>Clubes de cada zona que pasan a la fase final (se reduce a la potencia de dos más grande que entre en la zona).</summary>
        public int PlayoffTeamsPerZone = 8;
        /// <summary>Días entre el último partido de zonas y la primera ronda de la fase final.</summary>
        public int PlayoffFirstDelayDays = 7;
        /// <summary>Días entre las rondas de la fase final.</summary>
        public int PlayoffRoundSpacingDays = 7;
        /// <summary>Días entre la final del Clausura y el Trofeo de Campeones.</summary>
        public int TrofeoDelayDays = 7;
        /// <summary>Días desde el comienzo de la temporada en que se busca fecha para la Supercopa Argentina y la Supercopa Internacional.</summary>
        public int[] SupercopaDays = { 52, 94 };
        /// <summary>Días sin partido que se les deja a los dos clubes antes y después de una supercopa, y cuántos días se busca un hueco así.</summary>
        public int SupercopaGapDays = 1, SupercopaSearchDays = 60;

        // ------------------------------------------------------------------ rendimiento

        /// <summary>Nota esperada de un jugador de la media pivote (la forma normal es 6).</summary>
        public float ExpectedRatingBase = 6f;
        /// <summary>Nota esperada de más por cada punto de media sobre el pivote.</summary>
        public float ExpectedRatingPerOverall = 0.03f;
        /// <summary>Media a partir de la cual se mide la nota esperada.</summary>
        public float ExpectedRatingPivot = 65f;
        /// <summary>Diferencia entre la forma y la nota esperada que da el efecto completo.</summary>
        public float PerformanceScale = 1.5f;
        /// <summary>Multiplicador del crecimiento de los jóvenes con el peor y con el mejor rendimiento.</summary>
        public float[] GrowthPerformanceRange = { 0.5f, 1.4f };
        /// <summary>Multiplicador del declive de los veteranos con el peor y con el mejor rendimiento.</summary>
        public float[] DeclinePerformanceRange = { 1.4f, 0.6f };
        /// <summary>Puntos de atributo por semana que suben o bajan los jugadores en su madurez (entre el fin del crecimiento y el comienzo del declive) con rendimiento extremo.</summary>
        public float DriftPointsPerWeek = 0.2f;
        /// <summary>Puntos por encima del potencial hasta los que puede subir un jugador maduro que rinde bien.</summary>
        public float DriftOverPotential = 3f;
        /// <summary>Fracción de la baja por mal rendimiento que cae en atributos físicos.</summary>
        public float DriftPhysicalShare = 0.15f;
        /// <summary>Jugadores disponibles con los que un club quiere llegar a un partido: si en primera hay menos, se convoca a los mejores de la reserva.</summary>
        public int EmergencyCallUpTarget = 18;

        // ------------------------------------------------------------------ prórroga y tanda de penales

        /// <summary>Mejora máxima de los atributos de un club de la IA con un ex jugador como técnico (con capacidad 20; con 10 no mejora ni empeora). Los ex jugadores que se retiran dirigen clubes rivales.</summary>
        public float AiManagerMaxBonus = 0.03f;
        /// <summary>Probabilidad base de convertir un penal de la tanda (un pateador de nivel medio contra un arquero de nivel medio).</summary>
        public float ShootoutBaseChance = 0.76f;
        /// <summary>Cuánto suma a la probabilidad la calidad del pateador (por punto de diferencia con 0,5, escala 0 a 1).</summary>
        public float ShootoutTakerWeight = 0.3f;
        /// <summary>Cuánto resta la calidad del arquero (por punto de diferencia con 0,5, escala 0 a 1).</summary>
        public float ShootoutKeeperWeight = 0.18f;
        /// <summary>Piso y techo de la probabilidad de convertir un penal.</summary>
        public float[] ShootoutChanceRange = { 0.45f, 0.95f };
        /// <summary>Penales por equipo antes de la muerte súbita.</summary>
        public int ShootoutKicks = 5;
        /// <summary>Goles esperados de cada equipo en los 30 minutos de la prórroga simulada, respecto de un partido de 90 (el cansancio los baja).</summary>
        public float ExtraTimeGoalShare = 0.28f;

        // ------------------------------------------------------------------ eventos inesperados y sponsors

        /// <summary>Titulares: los mejores N del plantel (para los eventos que piden un titular o un suplente).</summary>
        public int EventStarters = 11;
        /// <summary>Valor inicial de los tres indicadores de gestión.</summary>
        public float OpsScoreStart = 50f;
        /// <summary>Días mínimos entre dos eventos.</summary>
        public int EventMinDaysBetween = 6;
        /// <summary>Probabilidad por día de que se dispare un evento si cumple las condiciones y pasó el tiempo mínimo.</summary>
        public float EventChancePerDay = 0.4f;
        /// <summary>Moneda con la que se muestra el dinero en una carrera nueva: «USD» (dólares) o «ARS» (pesos). Los montos del juego están guardados en pesos y se convierten al mostrarlos.</summary>
        public string DefaultCurrency = "USD";
        /// <summary>Pesos que vale un dólar. Es el único tipo de cambio: pasa a pesos lo que los archivos traen en dólares (presupuesto y valor de los clubes, premios de copas) y muestra el dinero en dólares.</summary>
        public long PesosPerDollar = 1650L;
        /// <summary>Dinero que vale una unidad de los archivos de eventos y sponsors («$4.000» = 4000 unidades).</summary>
        public long OpsMoneyScale = 100000L;
        /// <summary>Días de baja de un jugador lesionado por un evento.</summary>
        public int[] EventInjuryDays = { 7, 21 };
        /// <summary>Puntos de Manejo del Club que da cumplir un contrato de sponsor.</summary>
        public float SponsorCompletionManagement = 3f;
        /// <summary>Puntos de Manejo del Club que cambian al firmar con un sponsor.</summary>
        public float SponsorSignManagement = 1f;
    }

    /// <summary>Carrera del DT: cuándo advierte la directiva, cómo crece su reputación y qué clubes le ofrecen trabajo (viven en <c>career.json</c>).</summary>
    [System.Serializable]
    public sealed class JobConfig
    {
        /// <summary>Por debajo de esta popularidad la directiva advierte al DT (la advertencia se repite recién después de recuperarse).</summary>
        public float WarnPopularity = 40f;
        /// <summary>Cuánto hay que subir sobre el umbral para que una nueva caída vuelva a advertir.</summary>
        public float WarnRecovery = 10f;
        /// <summary>Popularidad mínima, al cerrar la temporada, para que otros clubes ofrezcan trabajo.</summary>
        public float OfferPopularity = 70f;
        /// <summary>Reputación del DT que suma cada objetivo cumplido de la temporada.</summary>
        public float ReputationPerObjective = 2f;
        /// <summary>Reputación del DT que resta cada objetivo incumplido.</summary>
        public float ReputationPerMiss = 1f;
        /// <summary>Reputación del DT por cada título de la temporada.</summary>
        public float ReputationPerTitle = 4f;
        /// <summary>Reputación del DT que se pierde al ser despedido.</summary>
        public float ReputationOnSack = 6f;
        /// <summary>Tras un despido, los clubes ofrecen hasta esta reputación sobre la del DT.</summary>
        public float SackedReach = 4f;
        /// <summary>Con la temporada bien cerrada, los clubes ofrecen hasta esta reputación sobre la del DT.</summary>
        public float PoachReach = 12f;
        /// <summary>Cuántas ofertas llegan como máximo.</summary>
        public int MaxOffers = 3;
        /// <summary>Popularidad con la directiva al empezar en un club nuevo.</summary>
        public float NewJobPopularity = 65f;
        /// <summary>Contrato del DT, clubes sin técnico, ofertas durante el año y carrera sin club.</summary>
        public CoachMarketConfig Market = new CoachMarketConfig();
    }

    /// <summary>Mercado de técnicos (vive en <c>career.json</c>): sueldo del DT, vacantes, ofertas y tiempo sin club.</summary>
    [System.Serializable]
    public sealed class CoachMarketConfig
    {
        /// <summary>Sueldo de un DT como parte de los sueldos semanales del club que dirige.</summary>
        public float WageShare = 0.06f;
        /// <summary>Tope del sueldo de un DT, como parte de los sueldos semanales del club.</summary>
        public float MaxWageShare = 0.12f;
        /// <summary>Cuánto cambia el sueldo por cada punto que el cartel del DT supera (o no alcanza) la reputación del club.</summary>
        public float WagePerReputation = 0.01f;
        /// <summary>Piso y techo de ese ajuste.</summary>
        public float WageFactorMin = 0.8f, WageFactorMax = 1.5f;
        /// <summary>Diferencia propia de cada club (unos pagan más que otros), hacia arriba o hacia abajo.</summary>
        public float WageSpread = 0.12f;
        /// <summary>Los sueldos se redondean a este múltiplo (pesos).</summary>
        public long WageRounding = 10_000;
        /// <summary>Meses de contrato que propone un club: a prueba, normal y largo. Se redondean a fines de junio o de diciembre.</summary>
        public int[] ContractMonths = { 6, 12, 30 };
        /// <summary>Cartel del DT menos reputación del club: por debajo del primero ofrecen un contrato a prueba; por encima del segundo, uno largo.</summary>
        public float[] ContractGap = { -14f, 4f };
        /// <summary>Un contrato dura por lo menos estos meses.</summary>
        public int MinContractMonths = 4;
        /// <summary>Meses que se suman si aceptan un contrato más largo.</summary>
        public int LongerMonths = 12;
        /// <summary>Puestos que aflojan si aceptan exigir menos.</summary>
        public int EaseStep = 3;
        /// <summary>Lo más exigente que puede pedir una renovación, por jerarquía (grande, media, desarrollo).</summary>
        public int[] RaiseFloor = { 2, 5, 9 };
        /// <summary>Parte de la temporada ya jugada desde la que la exigencia tiene en cuenta en qué puesto toma al equipo.</summary>
        public float EaseFrom = 0.2f;
        /// <summary>Días antes del vencimiento en que la directiva conforme propone renovar.</summary>
        public int RenewalNoticeDays = 60;
        /// <summary>Días después del vencimiento que el club espera la respuesta (si no contesta, sigue con lo propuesto).</summary>
        public int RenewalGraceDays = 15;
        /// <summary>Reputación que se pierde cuando no renuevan el contrato por no cumplir.</summary>
        public float ReputationOnNotRenewed = 3f;
        /// <summary>Puestos por encima o por debajo de lo exigido que valen el rendimiento máximo o mínimo.</summary>
        public float PerformancePlaces = 6f;
        /// <summary>Puntos por partido de un equipo que rinde normal, y cuántos de más o de menos valen el máximo o el mínimo.</summary>
        public float[] PerformancePoints = { 1.35f, 0.9f };
        /// <summary>Cuánto pesa el puesto en el rendimiento (el resto, los últimos partidos).</summary>
        public float PerformancePlaceWeight = 0.6f;
        /// <summary>Puntos de reputación que el rendimiento suma o resta al nivel de los clubes que llaman.</summary>
        public float PerformanceReach = 16f;
        /// <summary>Lo mismo hacia abajo: a quien rinde no lo molestan clubes mucho más chicos, por más que paguen.</summary>
        public float PerformancePayReach = 20f;
        /// <summary>Cuánto cambia el rendimiento la probabilidad de que llamen.</summary>
        public float PerformanceChance = 0.6f;
        /// <summary>Por debajo de este rendimiento solo llaman clubes más chicos.</summary>
        public float StrugglingPerformance = -0.35f;
        /// <summary>Por encima de este rendimiento se dice que supera lo pedido.</summary>
        public float ShiningPerformance = 0.35f;
        /// <summary>Popularidad mínima para que la renovación traiga aumento.</summary>
        public float RenewalPopularity = 60f;
        /// <summary>Aumento de esa renovación.</summary>
        public float RenewalRaise = 0.15f;
        /// <summary>Parte de lo que quedaba de contrato que cobra el DT cuando lo echan.</summary>
        public float SeveranceShare = 0.5f;
        /// <summary>Reputación que se pierde al renunciar con contrato vigente.</summary>
        public float ReputationOnResign = 3f;
        /// <summary>Cuánto del nombre del club pesa en el cartel del DT, por encima de su reputación.</summary>
        public float ClubPrestigeShare = 0.4f;
        /// <summary>Un club sin técnico llama a un DT cuyo cartel esté hasta estos puntos por debajo de su reputación.</summary>
        public float Reach = 8f;
        /// <summary>Con una postulación, puntos extra a los que se puede aspirar (con pocas chances).</summary>
        public float LongShotReach = 8f;
        /// <summary>Días entre que un club queda sin técnico y elige a quién llamar (mínimo y máximo).</summary>
        public int[] CallDays = { 3, 10 };
        /// <summary>Días que un club espera la respuesta antes de contratar a otro (mínimo y máximo).</summary>
        public int[] AnswerDays = { 12, 21 };
        /// <summary>Días que tarda en contestar una postulación (mínimo y máximo).</summary>
        public int[] ApplyDays = { 2, 4 };
        /// <summary>Días que tarda un club en contratar a otro después de un rechazo (mínimo y máximo).</summary>
        public int[] MoveOnDays = { 2, 6 };
        /// <summary>Días de plazo de las ofertas que llegan al cerrar la temporada o tras un despido.</summary>
        public int SeasonOfferDays = 30;
        /// <summary>Probabilidad de que un club sin técnico al alcance llame a un DT que está trabajando.</summary>
        public float EmployedChance = 0.5f;
        /// <summary>Probabilidad de que llame a un DT sin club.</summary>
        public float FreeChance = 0.6f;
        /// <summary>Probabilidad de que acepte una postulación al alcance.</summary>
        public float AppliedChance = 0.8f;
        /// <summary>Probabilidad de que acepte una postulación por encima del alcance.</summary>
        public float LongShotChance = 0.25f;
        /// <summary>Popularidad mínima para que un club más grande, o que paga más, llame a un DT que está trabajando.</summary>
        public float EmployedPopularity = 50f;
        /// <summary>Días en el club antes de que otro llame.</summary>
        public int SettledDays = 60;
        /// <summary>Un club más chico tienta con mejor sueldo hasta esta diferencia de reputación.</summary>
        public float PayReach = 25f;
        /// <summary>Cuánto mejora el sueldo actual un club más chico para tentar (mínimo y máximo).</summary>
        public float[] PayRaise = { 1.1f, 1.4f };
        /// <summary>Lo que suma pedir más sueldo.</summary>
        public float AskRaise = 0.15f;
        /// <summary>Probabilidad base de que acepten ese pedido.</summary>
        public float AskChance = 0.5f;
        /// <summary>Cuánto suma a esa probabilidad cada punto del cartel del DT sobre la reputación del club.</summary>
        public float AskChancePerReputation = 0.02f;
        /// <summary>Piso y techo de la probabilidad de que acepten pagar más.</summary>
        public float AskChanceMin = 0.15f, AskChanceMax = 0.85f;
        /// <summary>Días sin club y sin ofertas después de los cuales un club al alcance se queda sin técnico y llama.</summary>
        public int WaitMaxDays = 35;
        /// <summary>Días que un club no vuelve a llamar a un DT que se fue de ahí.</summary>
        public int ReturnDays = 365;
        /// <summary>Vacantes a la vez a partir de las cuales nadie le saca el técnico a otro club.</summary>
        public int MaxVacancies = 6;
        /// <summary>Probabilidad de que un club contrate al técnico de otro más chico (que queda vacante).</summary>
        public float LureChance = 0.3f;
        /// <summary>Diferencia de reputación (mínima y máxima) entre el club que contrata y el que pierde a su técnico.</summary>
        public float[] LureGap = { 5f, 25f };
        /// <summary>Entre cuántos técnicos libres elige un club.</summary>
        public int Shortlist = 5;
        /// <summary>Probabilidad de que un club cambie de técnico al terminar la temporada.</summary>
        public float SeasonChangeChance = 0.08f;
    }

    /// <summary>Cuerpo médico (vive en <c>career.json</c>): cómo se mide la carga de un jugador, su riesgo de lesión y qué pasa si se lo apura.</summary>
    [System.Serializable]
    public sealed class MedicalConfig
    {
        /// <summary>Fracción de la carga que se conserva de una semana a la siguiente (el resto se «enfría»).</summary>
        public float LoadDecay = 0.65f;
        /// <summary>Carga (minutos acumulados con enfriamiento) hasta la que no suma riesgo.</summary>
        public float LoadFree = 120f;
        /// <summary>Carga con la que el riesgo por acumulación es el máximo.</summary>
        public float LoadHigh = 260f;
        /// <summary>Peso del cansancio (estado físico que falta) en el riesgo.</summary>
        public float FitnessWeight = 0.5f;
        /// <summary>Peso de la carga acumulada en el riesgo.</summary>
        public float LoadWeight = 0.3f;
        /// <summary>Peso de la edad (desde los 30 años) en el riesgo.</summary>
        public float AgeWeight = 0.15f;
        /// <summary>Edad desde la que la edad suma riesgo de lesión.</summary>
        public float AgeRiskFrom = 30f;
        /// <summary>Años que tarda la edad en aportar el riesgo máximo.</summary>
        public float AgeRiskSpan = 6f;
        /// <summary>Riesgo extra de quien volvió antes de tiempo.</summary>
        public float RushedRisk = 0.4f;
        /// <summary>Riesgo desde el que se avisa «medio» y «alto».</summary>
        public float MediumRisk = 0.3f, HighRisk = 0.55f;
        /// <summary>Días de baja que quedan tras apurar la recuperación (fracción de los que le quedaban).</summary>
        public float RushKeptShare = 0.5f;
        /// <summary>Días de baja mínimos para poder apurar (con menos no vale la pena).</summary>
        public int RushMinDays = 3;
        /// <summary>Días durante los que una recuperación apurada puede recaer.</summary>
        public int RushWindowDays = 30;
        /// <summary>Probabilidad de recaer en el primer partido que juega tras apurarse.</summary>
        public float RelapseChance = 0.35f;
        /// <summary>Días de baja de una recaída (mínimo y máximo).</summary>
        public int[] RelapseDays = { 14, 28 };
        /// <summary>Cuánto baja la probabilidad de recaída por punto de capacidad del fisioterapeuta.</summary>
        public float PhysioRelapseSaving = 0.02f;
    }

    /// <summary>Proyectos plurianuales (vive en <c>career.json</c>). Índices: complejo de inferiores, alto rendimiento, bandeja del estadio, museo.</summary>
    [System.Serializable]
    public sealed class ProjectConfig
    {
        /// <summary>Etapas de cada proyecto.</summary>
        public int[] Stages = { 3, 3, 4, 2 };
        /// <summary>Semanas de cada etapa.</summary>
        public int[] StageWeeks = { 30, 30, 32, 26 };
        /// <summary>Costo de cada etapa (se paga al empezarla).</summary>
        public long[] StageCost = { 4_000_000_000, 4_500_000_000, 9_000_000_000, 4_000_000_000 };
        /// <summary>Potencial medio que suma a cada camada de juveniles una etapa del complejo.</summary>
        public float YouthPotentialPerStage = 1f;
        /// <summary>Crecimiento extra del plantel por etapa del centro de alto rendimiento.</summary>
        public float GrowthPerStage = 0.06f;
        /// <summary>Baja del riesgo de lesión al entrenar por etapa del centro de alto rendimiento.</summary>
        public float InjuryCutPerStage = 0.1f;
        /// <summary>Lugares que suma cada etapa de la bandeja nueva.</summary>
        public int SeatsPerStage = 5000;
        /// <summary>Prestigio que suma cada etapa del museo.</summary>
        public int ReputationPerStage = 1;
        /// <summary>Ingreso mensual por cada etapa del museo.</summary>
        public long MuseumMonthlyIncome = 60_000_000;
        /// <summary>Crecimiento extra del plantel por cada nivel del predio de entrenamiento sobre el primero.</summary>
        public float GrowthPerTrainingLevel = 0.04f;
    }

    /// <summary>Identidad de los clubes de la computadora (vive en <c>career.json</c>).</summary>
    [System.Serializable]
    public sealed class IdentityConfig
    {
        /// <summary>Jugadores de campo (los mejores) que definen a qué puede jugar un plantel.</summary>
        public int SquadPlayers = 12;
        /// <summary>Cuánto tiene que sobresalir el plantel en los rasgos de un estilo para adoptarlo (desvíos típicos sobre la liga).</summary>
        public float StyleEdge = 0.8f;
        /// <summary>Lo mismo para especializarse en la pelota parada.</summary>
        public float SetPieceEdge = 0.9f;
        /// <summary>Probabilidad de que un equipo extranjero de relleno sea especialista en pelota parada.</summary>
        public float ForeignSetPieceChance = 0.2f;
        /// <summary>Gusto de cada estilo por ciertos dibujos («estilo=dibujo,dibujo»).</summary>
        public string[] StyleFormations = { "Possession=4-3-3,4-2-3-1,3-4-3", "Counter Attack=4-4-2,4-3-1-2", "High Press=4-3-3,4-3-1-2,3-4-3", "Defensive=3-5-2,4-4-2,5-3-2,4-1-4-1", "Balanced=4-2-3-1,4-4-2,4-1-4-1,3-4-3" };
        /// <summary>Puntos de media que vale ese gusto al elegir el dibujo de un club.</summary>
        public float StyleFormationBonus = 0.8f;
        /// <summary>Puntos de media que puede pesar la costumbre de cada club (fija): da variedad entre planteles parecidos.</summary>
        public float FormationHabit = 1.6f;

        /// <summary>Si a un estilo le gusta un dibujo.</summary>
        /// <param name="style">Nombre del estilo.</param>
        /// <param name="formation">Nombre del dibujo.</param>
        public bool Likes(string style, string formation)
        {
            foreach (string entry in StyleFormations)
            {
                int at = entry.IndexOf('=');
                if (at > 0 && string.CompareOrdinal(entry, 0, style, 0, at) == 0 && style.Length == at)
                {
                    return Array.IndexOf(entry.Substring(at + 1).Split(','), formation) >= 0;
                }
            }

            return false;
        }
    }

    /// <summary>Presión por invertir (vive en <c>career.json</c>): cuándo la directiva y los hinchas se quejan de la caja parada.</summary>
    [System.Serializable]
    public sealed class InvestmentConfig
    {
        /// <summary>Meses en el club antes de que empiecen a reclamar.</summary>
        public int GraceMonths = 10;
        /// <summary>Reserva razonable: parte de los ingresos corrientes de un año que se puede guardar sin quejas.</summary>
        public float CushionShare = 0.75f;
        /// <summary>Parte de lo que sobra sobre la reserva que se espera invertir por año en fichajes u obras.</summary>
        public float ExpectedShare = 0.3f;
        /// <summary>Presión que suma un mes sin invertir nada (menos, si se invirtió una parte).</summary>
        public float PressurePerMonth = 9f;
        /// <summary>Presión que baja un mes con la inversión al día.</summary>
        public float ReliefPerMonth = 20f;
        /// <summary>Presión a la que avisa la directiva.</summary>
        public float BoardLevel = 30f;
        /// <summary>Presión a la que protestan los hinchas.</summary>
        public float FansLevel = 60f;
        /// <summary>Presión a la que la directiva exige un plan.</summary>
        public float UltimatumLevel = 90f;
        /// <summary>Relación con los socios que se pierde por mes de protesta.</summary>
        public float FansRelationPerMonth = 2f;
        /// <summary>Popularidad que se pierde por mes desde el reclamo final.</summary>
        public float PopularityPerMonth = 1.5f;
        /// <summary>La popularidad no baja de aquí por este motivo (queda por encima del despido).</summary>
        public float PopularityFloor = 40f;
    }

    /// <summary>Prensa y rumores (vive en <c>career.json</c>): qué titulares salen y cuánto pesan.</summary>
    [System.Serializable]
    public sealed class PressConfig
    {
        /// <summary>Titulares máximos por semana.</summary>
        public int MaxPerWeek = 2;
        /// <summary>Semanas antes de que un mismo titular pueda repetirse.</summary>
        public int CooldownWeeks = 6;
        /// <summary>Victorias seguidas para que la prensa lo destaque.</summary>
        public int WinStreak = 4;
        /// <summary>Partidos sin perder para que la prensa lo destaque.</summary>
        public int UnbeatenStreak = 6;
        /// <summary>Derrotas seguidas que la prensa critica.</summary>
        public int LossStreak = 3;
        /// <summary>Partidos jugados antes de comentar la tabla.</summary>
        public int MinMatches = 6;
        /// <summary>Puestos de abajo que cuentan como crisis.</summary>
        public int RelegationPlaces = 3;
        /// <summary>Popularidad que suma un titular elogioso.</summary>
        public float Praise = 0.7f;
        /// <summary>Popularidad que resta un titular crítico.</summary>
        public float Criticism = 0.8f;
        /// <summary>Cuántos de los mejores jugadores son «figuras» para los rumores.</summary>
        public int StarCount = 5;
        /// <summary>Moral por debajo de la cual una figura habla con la prensa.</summary>
        public float LeakMorale = 30f;
        /// <summary>Probabilidad semanal de cada rumor de fichaje.</summary>
        public float RumorChance = 0.35f;
        /// <summary>Fracción del elogio normal que reciben las rachas invicto (sin llegar a ganar).</summary>
        public float UnbeatenPraiseShare = 0.5f;
        /// <summary>Fracción de la crítica normal que causa una filtración.</summary>
        public float LeakCriticismShare = 0.5f;
        /// <summary>Moral que pierde el jugador que filtró.</summary>
        public float LeakMoraleHit = -1f;
        /// <summary>Edad máxima de las figuras de las que se rumorea.</summary>
        public int RumorMaxAge = 31;
        /// <summary>Cambio de moral de la figura de la que se rumorea.</summary>
        public float RumorMorale = 1f;
    }

    /// <summary>Revisión de mitad de temporada (vive en <c>career.json</c>).</summary>
    [System.Serializable]
    public sealed class CheckpointConfig
    {
        /// <summary>Mes y día de la revisión.</summary>
        public int Month = 7, Day = 1;
        /// <summary>Avance a partir del cual un objetivo se considera «cerca».</summary>
        public float CloseShare = 0.6f;
        /// <summary>Popularidad que pierde el DT por cada objetivo crítico en riesgo.</summary>
        public float CriticalPenalty = 2f;
    }

    /// <summary>Rivalidades (vive en <c>career.json</c>): cuánto pesa un resultado contra un rival histórico, por nivel (rivalidad, derbi, clásico).</summary>
    [System.Serializable]
    public sealed class DerbyConfig
    {
        /// <summary>Moral que gana cada jugador que participó de una victoria.</summary>
        public float[] MoraleWin = { 2f, 3f, 5f };
        /// <summary>Moral que pierde cada jugador que participó de una derrota.</summary>
        public float[] MoraleLoss = { 2f, 4f, 6f };
        /// <summary>Popularidad extra del DT por ganar (además del peso normal del partido).</summary>
        public float[] PopularityWin = { 0.5f, 1f, 1f };
        /// <summary>Popularidad extra que pierde el DT por perder.</summary>
        public float[] PopularityLoss = { 0.5f, 1.5f, 1.5f };
        /// <summary>Días antes del partido en que el buzón avisa que se viene.</summary>
        public int NoticeDays = 7;
    }

    /// <summary>Asistente técnico (vive en <c>career.json</c>): cuántos consejos da y cuándo se activa cada uno.</summary>
    [System.Serializable]
    public sealed class AssistantConfig
    {
        /// <summary>Consejos máximos que muestra.</summary>
        public int MaxTips = 6;
        /// <summary>Cuántos de los mejores jugadores son «figuras».</summary>
        public int KeyPlayers = 14;
        /// <summary>Moral por debajo de la cual una figura está descontenta.</summary>
        public float UnhappyMorale = 35f;
        /// <summary>Días antes del vencimiento del contrato en que avisa de renovar a una figura.</summary>
        public int RenewDays = 300;
        /// <summary>Arqueros disponibles mínimos.</summary>
        public int MinGoalkeepers = 2;
        /// <summary>Jugadores disponibles mínimos por línea (defensa, medio, ataque).</summary>
        public int[] MinPerLine = { 6, 5, 3 };
        /// <summary>Puesto del plantel (por media) al que tiene que llegar un juvenil de la reserva para que lo recomiende subir.</summary>
        public int PromoteRank = 17;
        /// <summary>Parte del presupuesto de sueldos a partir de la cual avisa.</summary>
        public float WageShare = 0.95f;
        /// <summary>Diferencia de media entre la línea más fuerte y la más débil del rival para aconsejar atacarla.</summary>
        public float RivalGap = 3f;
    }

    /// <summary>Clubes de la computadora con vida propia (vive en <c>career.json</c>): traspasos entre ellos y despidos de técnicos.</summary>
    [System.Serializable]
    public sealed class AiWorldConfig
    {
        /// <summary>Traspasos máximos entre clubes de la computadora por semana de ventana.</summary>
        public int DealsPerWeek = 2;
        /// <summary>Intentos por semana (no todo comprador encuentra un jugador).</summary>
        public int AttemptsPerWeek = 6;
        /// <summary>Cuántos de los mejores jugadores del plantel cuentan para el nivel del club.</summary>
        public int LevelSample = 14;
        /// <summary>Cuánto por debajo del nivel del club puede estar el jugador que se busca.</summary>
        public float BelowLevel = 2f;
        /// <summary>Cuánto por encima del nivel del club puede estar.</summary>
        public float AboveLevel = 8f;
        /// <summary>Edad máxima de un jugador que se compra.</summary>
        public int MaxAge = 33;
        /// <summary>Cuántos candidatos (los de mayor media) se sortean.</summary>
        public int Shortlist = 12;
        /// <summary>Piso de lo que se paga, como múltiplo del valor de mercado.</summary>
        public float FeeMin = 0.95f;
        /// <summary>Techo de lo que se paga, como múltiplo del valor de mercado.</summary>
        public float FeeMax = 1.25f;
        /// <summary>Días que un jugador recién llegado no se vuelve a vender.</summary>
        public int SettleDays = 365;
        /// <summary>Hasta qué puesto, ordenando el plantel por media, un jugador es titular para su club, y hasta cuál es figura.</summary>
        public int StarterRank = 11, StarRank = 3;
        /// <summary>Cuánto más caro que un suplente vende un club a un titular y a una figura.</summary>
        public float StarterFee = 1.25f, StarFee = 1.6f;
        /// <summary>Cuánto por debajo del nivel de su club puede estar el que compra a un titular: nadie se va a jugar a un equipo mucho peor.</summary>
        public float StarterStepDown = 1f;
        /// <summary>Titulares por línea (arquero, defensa, medio y ataque): un club solo compra a quien entraría entre los suyos.</summary>
        public int[] StartersPerLine = { 1, 4, 4, 3 };
        /// <summary>Plantel tipo por línea (arquero, defensa, medio y ataque): al completarlo, un club cubre primero la línea en la que más le falta.</summary>
        public int[] SquadPerLine = { 3, 7, 7, 5 };
        /// <summary>Jugadores libres que fichan por semana los clubes de la computadora, entre todos.</summary>
        public int FreeSigningsPerWeek = 4;
        /// <summary>De cuántos libres (los de mayor media) se ocupan cada semana.</summary>
        public int FreeShortlist = 40;
        /// <summary>Cuánto por debajo del nivel del club puede estar un libre para que le sirva.</summary>
        public float FreeBelowLevel = 4f;
        /// <summary>Suplentes por línea (arquero, defensa, medio y ataque) entre los que un libre también sirve, además de los titulares.</summary>
        public int[] FreeBackups = { 1, 2, 2, 2 };
        /// <summary>Jugadores de primera con los que un club ya no suma libres: solo los cambia por alguien del plantel.</summary>
        public int FreeSquadMax = 26;
        /// <summary>Puntos de media que tiene que mejorar un libre al que se va para que el club haga el cambio.</summary>
        public float SwapGain = 4f;
        /// <summary>Años del contrato que firma el jugador en su club nuevo.</summary>
        public int ContractYears = 3;
        /// <summary>Media mínima de un traspaso para que el buzón avise.</summary>
        public float NewsMinOverall = 72f;
        /// <summary>Partidos que se miran para juzgar la racha de un técnico.</summary>
        public int FormMatches = 6;
        /// <summary>Puntos por partido (o menos) que ponen en riesgo a un técnico.</summary>
        public float SackMaxPointsPerGame = 0.7f;
        /// <summary>Probabilidad mensual de que un técnico en riesgo sea despedido.</summary>
        public float SackChance = 0.35f;
        /// <summary>Despidos máximos por mes en toda la liga.</summary>
        public int MaxSacksPerMonth = 2;
        /// <summary>Variación de capacidad del técnico nuevo (si hay que crear uno) respecto del anterior.</summary>
        public int NewAbilitySpread = 2;
    }

    /// <summary>Lista de ojeo (vive en <c>career.json</c>): tamaño y cuándo avisa de un contrato por vencer.</summary>
    [System.Serializable]
    public sealed class ShortlistConfig
    {
        /// <summary>Máximo de jugadores en la lista.</summary>
        public int MaxEntries = 25;
        /// <summary>Días antes del vencimiento del contrato en que se avisa.</summary>
        public int ExpiringDays = 180;
    }

    /// <summary>Reclutamiento de juveniles de las provincias (vive en <c>career.json</c>): reclutadores, viajes, calidad de los informes y salida a los 18 años.</summary>
    [System.Serializable]
    public sealed class RecruitingConfig
    {
        /// <summary>Reclutadores que se pueden tener contratados a la vez.</summary>
        public int MaxRecruiters = 5;
        /// <summary>Reclutadores disponibles para contratar y cada cuántos días se renueva esa lista.</summary>
        public int PoolSize = 8, PoolRefreshDays = 180;
        /// <summary>Duraciones de viaje que se pueden elegir (meses).</summary>
        public int[] TripMonths = { 3, 6, 9, 12 };
        /// <summary>Candidatos que trae un reclutador de experiencia media por cada duración (mismo orden que <see cref="TripMonths"/>).</summary>
        public int[] CandidatesByMonths = { 4, 8, 12, 16 };
        /// <summary>Multiplicador de candidatos con 0 estrellas de experiencia y lo que suma cada estrella (5 estrellas = 1,5).</summary>
        public float ExperienceBaseScale = 0.5f, ExperienceScalePerStar = 0.2f;
        /// <summary>Potencial medio de un candidato sin estrellas de opinión, en una provincia normal y viaje corto.</summary>
        public float BasePotential = 50f;
        /// <summary>Potencial que suma cada estrella de opinión.</summary>
        public float PotentialPerOpinionStar = 2.5f;
        /// <summary>Potencial que suma cada escalón de duración del viaje (3 meses = 0, 6 = 1, 9 = 2, 12 = 3 escalones).</summary>
        public float PotentialPerMonthStep = 1.5f;
        /// <summary>Potencial por cada punto de talento de la provincia sobre 1,0.</summary>
        public float ProvinceTalentScale = 12f;
        /// <summary>Potencial que suma cada nivel de la cantera del club sobre el 1.</summary>
        public float AcademyPotentialPerLevel = 1f;
        /// <summary>Desvío del potencial entre candidatos del mismo viaje.</summary>
        public float PotentialSpread = 8f;
        /// <summary>Edades de los candidatos (años cumplidos).</summary>
        public int MinProspectAge = 15, MaxProspectAge = 17;
        /// <summary>Margen de error de lo que dice el informe (potencial ± y media ±/2) sin estrellas de opinión, lo que resta cada estrella y el mínimo.</summary>
        public float ReportHalfWidthBase = 14f, ReportHalfWidthPerStar = 2.4f, ReportMinHalfWidth = 2f;
        /// <summary>Sueldo semanal base de un reclutador y lo que suma cada estrella (experiencia + opinión).</summary>
        public long RecruiterWageBase = 100_000, RecruiterWagePerStar = 220_000;
        /// <summary>Viáticos por cada mes de viaje (se pagan al salir).</summary>
        public long TripExpensePerMonth = 400_000;
        /// <summary>Días que quedan disponibles los candidatos de un informe antes de que los fiche otro club.</summary>
        public int ProspectValidDays = 90;
        /// <summary>Pedido de una posición: parte de los candidatos que juegan en ella y multiplicador de la cantidad total (buscar algo puntual trae menos gente).</summary>
        public float FocusShare = 0.6f, FocusCandidatesScale = 0.75f;
        /// <summary>En su provincia de origen un reclutador trae más candidatos (multiplicador) y mejores (puntos de potencial).</summary>
        public float HomeCandidatesScale = 1.25f, HomePotentialBonus = 3f;
        /// <summary>Meses de viaje completados que le dan a un reclutador una estrella más de experiencia.</summary>
        public int MonthsPerExperienceStar = 18;
        /// <summary>Días desde el informe en los que ningún otro club ficha a los candidatos.</summary>
        public int RivalGraceDays = 14;
        /// <summary>Probabilidad semanal de que otro club fiche a un candidato: lo que suma cada punto de potencial estimado sobre el umbral, y el máximo.</summary>
        public float RivalPotentialThreshold = 60f, RivalChancePerPoint = 0.006f, RivalChanceMax = 0.15f;
        /// <summary>Probabilidad semanal desde la que el interés de otros clubes se muestra como alto.</summary>
        public float RivalHighInterest = 0.05f;
        /// <summary>Compensación por un juvenil que se va a otro club: parte de su valor de mercado y monto por cada año completo en el club.</summary>
        public float CompensationValueShare = 0.2f;
        /// <summary>Monto de la compensación por cada año completo de formación en el club.</summary>
        public long CompensationPerYear = 1_000_000;
        /// <summary>Edad desde la que un juvenil de la reserva puede pedir la salida.</summary>
        public int LeaveRequestAge = 18;
        /// <summary>Días que tiene el club para ofrecerle contrato antes de que se vaya, probabilidad semanal de un pedido nuevo y pedidos abiertos como máximo.</summary>
        public int LeaveRequestDays = 30;
        /// <summary>Probabilidad semanal de que un juvenil de 18 años o más pida la salida, con moral 50, sin minutos en primera y en un club de prestigio 50.</summary>
        public float LeaveRequestChance = 0.02f;
        /// <summary>Cuánto baja (en proporción) esa probabilidad por cada punto de moral y de prestigio del club sobre 50; por debajo de 50, sube lo mismo.</summary>
        public float LeaveChancePerMorale = 0.012f, LeaveChancePerReputation = 0.01f;
        /// <summary>Minutos en primera en la temporada que dan el descuento completo, y ese descuento (proporción).</summary>
        public float LeaveFullMinutes = 900f, LeaveMinutesDiscount = 0.6f;
        /// <summary>Límites de la probabilidad semanal de pedir la salida.</summary>
        public float LeaveChanceMin = 0.002f, LeaveChanceMax = 0.06f;
        /// <summary>Pedidos de salida abiertos a la vez como máximo.</summary>
        public int MaxOpenLeaveRequests = 3;
        /// <summary>Probabilidad base de que acepte un contrato profesional, cuánto suma la moral (por punto sobre 50), cada nivel de cantera sobre 3, y los límites.</summary>
        public float OfferAcceptBase = 0.45f, OfferAcceptPerMorale = 0.005f, OfferAcceptPerAcademyLevel = 0.05f, OfferAcceptMin = 0.15f, OfferAcceptMax = 0.9f;
        /// <summary>Provincias (claves de texto «province.clave») y su talento relativo (1,0 = normal).</summary>
        public string[] ProvinceKeys =
        {
            "buenos_aires", "caba", "santa_fe", "cordoba", "tucuman", "mendoza", "entre_rios", "misiones", "corrientes", "chaco", "santiago_del_estero", "salta",
            "jujuy", "neuquen", "rio_negro", "chubut", "santa_cruz", "tierra_del_fuego", "la_pampa", "san_luis", "san_juan", "la_rioja", "catamarca", "formosa"
        };

        /// <summary>Talento relativo de cada provincia (mismo orden que <see cref="ProvinceKeys"/>).</summary>
        public float[] ProvinceTalent =
        {
            1.15f, 1.10f, 1.15f, 1.10f, 1.05f, 1.00f, 1.00f, 0.95f, 1.00f, 0.95f, 0.95f, 1.00f,
            0.95f, 0.90f, 0.90f, 0.90f, 0.85f, 0.80f, 0.90f, 0.90f, 0.95f, 0.90f, 0.90f, 0.95f
        };
    }

    /// <summary>Selección nacional (vive en <c>career.json</c>): las fechas FIFA en que se llevan a los mejores jugadores y cómo vuelven.</summary>
    [System.Serializable]
    public sealed class InternationalConfig
    {
        /// <summary>Mes de comienzo de cada fecha FIFA del año.</summary>
        public int[] WindowMonths = { 3, 6, 9, 10, 11 };
        /// <summary>Día del mes en que empieza cada fecha.</summary>
        public int[] WindowStartDays = { 20, 3, 4, 9, 11 };
        /// <summary>Días que dura la convocatoria.</summary>
        public int WindowDays = 9;
        /// <summary>Lista de la selección local por línea: arqueros, defensores, volantes y delanteros.</summary>
        public int[] SquadByLine = { 3, 8, 8, 7 };
        /// <summary>Selecciones de otros países que también convocan (códigos de nacionalidad) y cuántos jugadores de la liga se lleva cada una como máximo.</summary>
        public string[] OtherNations = { "URU", "COL", "PAR", "CHI", "ECU", "PER", "VEN", "BOL", "BRA" };
        /// <summary>Jugadores de la liga que se lleva como máximo cada una de las otras selecciones.</summary>
        public int OtherNationPlayers = 6;
        /// <summary>Jugadores que como máximo pierde cada club, sumando todas las selecciones.</summary>
        public int MaxPerClub = 4;
        /// <summary>Media mínima para ser convocado: por la selección local y por las otras.</summary>
        public int MinOverall = 66, OtherMinOverall = 70;
        /// <summary>Parte de los minutos de su club que tiene que haber jugado para que lo miren (0–1). Cuando el club todavía no jugó <see cref="RegularFromMatches"/> partidos, no se pide.</summary>
        public float RegularShare = 0.5f;
        /// <summary>Partidos del club en la temporada desde los que se mira quién juega.</summary>
        public int RegularFromMatches = 3;
        /// <summary>Puntos de media que valen un punto de forma sobre lo normal y haber jugado todos los minutos.</summary>
        public float FormWeight = 2f, MinutesWeight = 4f;
        /// <summary>Estado físico máximo con el que vuelven (viajan y juegan).</summary>
        public float ReturnFitness = 0.7f;
        /// <summary>Probabilidad de volver lesionado.</summary>
        public float ReturnInjuryChance = 0.06f;
        /// <summary>Días de baja de esa lesión (mínimo y máximo).</summary>
        public int[] InjuryDays = { 5, 21 };
        /// <summary>Moral que suma ser convocado.</summary>
        public float CallupMorale = 3f;
        /// <summary>Goles esperados de la selección por partido de la fecha.</summary>
        public float NationalGoalRate = 1.4f;
    }
}
