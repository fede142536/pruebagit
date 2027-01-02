using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using Football.Core.MatchSim;

namespace Football.Core.Career
{
    /// <summary>Qué pasó al avanzar un día.</summary>
    public enum DayOutcome
    {
        /// <summary>Día normal: se puede seguir avanzando.</summary>
        Continue,
        /// <summary>Hoy juega el club del usuario: hay que jugarlo (motor 3D) o simularlo antes de seguir.</summary>
        UserMatchToday,
        /// <summary>Terminó la temporada (descensos, clasificados, retiros y juveniles ya aplicados).</summary>
        SeasonFinished,
        /// <summary>La directiva despidió al DT: la carrera terminó.</summary>
        ManagerSacked,
        /// <summary>Hay un evento inesperado esperando la respuesta del usuario (<see cref="CareerSession.PendingEvent"/>).</summary>
        EventPending
    }

    /// <summary>Parámetros de todos los sistemas de la carrera, leídos de <c>Data/balance/</c>.</summary>
    public sealed class CareerConfigs
    {
        /// <summary>Calendario, pases, descensos y valores iniciales.</summary>
        public CareerConfig Career = new CareerConfig();
        /// <summary>Economía.</summary>
        public FinanceConfig Finance = new FinanceConfig();
        /// <summary>Plantel, mercado, vestuario y cantera.</summary>
        public ManagementConfig Management = new ManagementConfig();
        /// <summary>Simulador rápido.</summary>
        public MatchSimConfig Sim = new MatchSimConfig();
        /// <summary>Notas de los jugadores.</summary>
        public ReportConfig Report = new ReportConfig();
        /// <summary>Partido en tiempo real (estilos de juego).</summary>
        public MatchConfig Match = new MatchConfig();
        /// <summary>Eventos inesperados y sponsors (archivos <c>events.json</c> y <c>sponsors.json</c>).</summary>
        public CareerContent Content = new CareerContent();
        /// <summary>Cómo es el estadio de cada club (<c>stadiums.json</c>): cuántas bandejas tiene cada tribuna.</summary>
        public StadiumStyles Stadiums = new StadiumStyles();
    }

    /// <summary>Fila de la tabla de promedios.</summary>
    public struct AverageRow
    {
        /// <summary>Club.</summary>
        public int ClubId;
        /// <summary>Puntos por partido en las temporadas que cuentan.</summary>
        public float Average;
        /// <summary>Puntos sumados en esas temporadas.</summary>
        public int Points;
        /// <summary>Partidos jugados en esas temporadas.</summary>
        public int Played;
    }

    /// <summary>
    /// Orquestador del modo carrera: avanza el calendario día a día (<see cref="SeasonClock"/>) y conecta todos los sistemas
    /// por el bus de eventos. Cada día: recuperación física, partidos de la fecha (simulador rápido para los ajenos; el del
    /// usuario se juega en 3D o se simula), finanzas semanales y mensuales, obras, informes de ojeadores, ofertas de rivales
    /// con el libro de pases abierto, vestuario y buzón. Al terminar la temporada: descensos por promedios, clasificados a la
    /// copa por la tabla anual, retiros (los veteranos pueden pasar al cuerpo técnico) y juveniles nuevos.
    /// Todo el azar sale de la semilla de la partida y de la fecha, así el resultado no depende de cuándo se guardó.
    /// </summary>
    public sealed partial class CareerSession : IWageBill
    {
        private const int MaxDaysToNextMatch = 400;
        private const int DaysPerWeek = 7;
        private const int WeeksPerYear = 52;
        private const int ClubValueFromCash = 3;
        private const int ReputationStepForQualifying = 3;
        private const int ReputationStepForRelegation = 8;
        private const int MinReputation = 1;
        private const int MaxReputation = 100;

        private readonly CareerConfigs _cfg;
        private readonly EventBus _bus = new EventBus();
        private readonly SimClock _simClock;
        private readonly SeasonClock _clock;
        private readonly FinanceSystem _finance;
        private readonly ScoutingSystem _scouting;
        private readonly TransferMarket _market;
        private readonly YouthIntake _youth;
        private readonly DressingRoom _dressing;
        private readonly Inbox _inbox;
        private readonly LivingHistory _history;
        private readonly ReportApplier _applier;
        private readonly Dictionary<int, int> _scoutAssignments = new Dictionary<int, int>();
        private readonly List<PendingOffer> _offers = new List<PendingOffer>();
        private readonly Formation _aiFormation;
        private IRandom _dayRng;

        /// <summary>Estado completo de la partida (lo que se guarda).</summary>
        public CareerData Data { get; }

        /// <summary>Partido del usuario que se juega hoy y todavía no tiene resultado (null si no hay).</summary>
        public Fixture PendingUserFixture { get; private set; }

        /// <summary>Ofertas de rivales por jugadores del usuario, pendientes de respuesta.</summary>
        public IReadOnlyList<PendingOffer> Offers => _offers;

        /// <summary>Buzón del usuario.</summary>
        public Inbox Inbox => _inbox;

        /// <summary>Sistema de finanzas (presupuestos, obras, asistencia).</summary>
        public FinanceSystem Finance => _finance;

        /// <summary>Conocimiento de los ojeadores.</summary>
        public ScoutingSystem Scouting => _scouting;

        /// <summary>Mercado de pases.</summary>
        public TransferMarket Market => _market;

        /// <summary>Historia del club: récords y salón de la fama.</summary>
        public LivingHistory History => _history;

        /// <summary>Jugadores seguidos por un ojeador y días que faltan para su informe.</summary>
        public IReadOnlyDictionary<int, int> ScoutAssignments => _scoutAssignments;

        /// <summary>Arma la sesión sobre un estado nuevo o cargado.</summary>
        /// <param name="data">Estado de la partida.</param>
        /// <param name="configs">Parámetros.</param>
        public CareerSession(CareerData data, CareerConfigs configs)
        {
            Data = data ?? throw new ArgumentNullException(nameof(data));
            _cfg = configs ?? throw new ArgumentNullException(nameof(configs));
            if (IsFree(data))
            {
                data.UserClubId = 0; // el DT está sin club: el que figura guardado es solo una referencia
            }

            _aiFormation = TeamBuilder.ParseFormation(_cfg.Career.Formation);
            _simClock = new SimClock(data.Today);
            SeedAnnouncedCompetitions();
            // La semana contable cierra cada domingo: depende solo de la fecha, igual en una partida nueva y en una cargada.
            _clock = new SeasonClock(_simClock, _bus, ((int)data.Today.DayOfWeek + DaysPerWeek - 1) % DaysPerWeek);
            _finance = new FinanceSystem(_cfg.Finance, this, _bus);
            foreach (Club club in data.Clubs)
            {
                _finance.Register(data.Finances[club.Id], data.Facilities[club.Id]);
            }

            _scouting = new ScoutingSystem(_cfg.Management);
            foreach ((int clubId, int playerId, float knowledge) in data.Scouting)
            {
                _scouting.Restore(clubId, playerId, knowledge);
            }

            _market = new TransferMarket(_cfg.Management, (player, rating) => CompetitivePerformance(player.Id, rating));
            int nextPlayer = data.Players.Keys.Where(id => !OutsideMarket.Owns(id)).DefaultIfEmpty(0).Max() + 1; // los de afuera de la liga tienen su propia numeración
            if (data.Ops.Blobs.TryGetValue(YouthNextIdKey, out string savedNext) && int.TryParse(savedNext, NumberStyles.Integer, CultureInfo.InvariantCulture, out int saved))
            {
                nextPlayer = OutsideMarket.Owns(saved) ? nextPlayer : Math.Max(nextPlayer, saved); // la partida cargada sigue numerando igual que la que se guardó
            }

            int nextStaff = data.Staff.Count == 0 ? 1 : data.Staff.Max(s => s.Id) + 1;
            _youth = new YouthIntake(_cfg.Management, _bus, nextPlayer);
            _dressing = new DressingRoom(_cfg.Management, _bus);
            _inbox = new Inbox(data.UserClubId, _bus, () => Data.Today, ClubOfPlayer, NewsAccepted);
            _inbox.Restore(data.News);
            _inbox.MarkReadBefore(data.Today.AddDays(-_cfg.Career.NewsFreshDays));
            RepairClubValues();
            RestoreElite();
            RestorePending();
            _history = new LivingHistory(_cfg.Management, _bus, nextStaff);
            foreach (RecordEntry r in data.Records)
            {
                _history.RestoreRecord(r);
            }

            foreach (KeyValuePair<int, int> g in data.CareerGoals)
            {
                _history.RestoreCareerGoals(g.Key, g.Value);
            }

            foreach (KeyValuePair<int, CardStats> st in data.SeasonStats.Where(x => x.Value.Goals > 0))
            {
                _history.RestoreSeasonGoals(data.Season, st.Key, st.Value.Goals);
            }

            if (data.TournamentOnly)
            {
                data.Manager.Sacked = false; // en un torneo suelto no hay directiva que eche a nadie (antes sí lo hacía)
            }

            foreach (int id in data.HallOfFame)
            {
                _history.RestoreHallOfFame(id);
            }

            _applier = new ReportApplier(_cfg.Management, _bus);
            _bus.Subscribe<MonthClosed>(OnMonthClosed);
            _bus.Subscribe<WeekPassed>(OnWeekPassed);
            _dayRng = DayRandom();
            UpgradeYouthScale();
            if (!data.TournamentOnly && !data.Conditions.Values.Any(c => c.InReserve))
            {
                SeedInitialReserve(); // una partida nueva (o guardada antes de existir la reserva) empieza con juveniles de 16 a 19 años en la reserva de cada club
            }

            PrepareCoaches();
            EnsureStaff();
            PendingUserFixture = UserFixtureToday();
        }

        // ------------------------------------------------------------------ partida nueva

        /// <summary>
        /// Crea una partida nueva con los clubes de un archivo de equipos (por ejemplo <c>Data/teams/argentina.json</c>).
        /// La edad, el potencial y los atributos detallados de cada jugador se generan a partir de su media, con la semilla.
        /// </summary>
        /// <param name="db">Equipos y clásicos.</param>
        /// <param name="userTeam">Nombre del club del usuario.</param>
        /// <param name="season">Temporada inicial (año).</param>
        /// <param name="seed">Semilla de la partida.</param>
        /// <param name="configs">Parámetros.</param>
        /// <param name="tournamentOnly">Modo Torneo: un solo campeonato a una rueda, sin temporadas siguientes.</param>
        /// <param name="manager">Director técnico del usuario (null = uno sin nombre).</param>
        /// <param name="primeraSize">Clubes de Primera (los mejores por su puesto de la tabla anual anterior o, sin dato, por la media del plantel); los demás juegan el Nacional B. 0 o todos los clubes = una sola división.</param>
        /// <param name="country">País de la liga que se juega; null = la argentina.</param>
        /// <param name="startAt">Fecha de llegada a una liga nueva, si la temporada ya empezó.</param>
        /// <param name="initialOffers">Arranque sin club con ofertas iniciales según prestigio.</param>
        public static CareerSession NewGame(TeamDatabase db, string userTeam, int season, int seed, CareerConfigs configs, bool tournamentOnly = false,
            ManagerProfile manager = null, int primeraSize = 0, string country = null, DateTime? startAt = null, bool initialOffers = true)
        {
            CareerConfig cc = configs.Career;
            TeamDefinition[] everyone = db.Teams; // los de otras ligas no juegan la liga argentina: son rivales de copa y venden jugadores
            db = new TeamDatabase { Source = db.Source, Updated = db.Updated, Notes = db.Notes, Rivalries = db.Rivalries, FreeAgents = db.FreeAgents, Teams = db.Teams.Where(t => country == null ? !t.IsForeign : PlaysIn(t, country)).ToArray() };
            var rng = new SeededRandom((ulong)(uint)seed);
            var market = new TransferMarket(configs.Management);
            // La carrera empieza con el plantel de vuelta de las vacaciones, unas semanas antes del debut; el Torneo, en la semana del primer partido.
            DateTime start = new DateTime(season, cc.SeasonStartMonth, cc.SeasonStartDay).AddDays(tournamentOnly ? -cc.DaysBetweenRounds : -DaysPerWeek * cc.PreSeason.FirstCareerWeeks);
            if (db.Teams.Length < 2) throw new ArgumentException("No hay suficientes clubes para esta liga.", nameof(country));
            var data = new CareerData { Seed = seed, Season = season, Today = startAt ?? start, TournamentOnly = tournamentOnly, Manager = manager ?? new ManagerProfile() };
            data.Supporters.Relation = cc.Supporters.StartingRelation;
            data.Tactics.Formation = cc.Formation;
            data.Ops.Respect = data.Ops.Trust = data.Ops.Management = cc.OpsScoreStart;
            int nextPlayer = 1, nextStaff = 1;
            var strength = new Dictionary<int, double>(); // para repartir las divisiones
            for (int t = 0; t < db.Teams.Length; t++)
            {
                TeamDefinition def = db.Teams[t];
                Club club = CreateCareerClub(data, configs, def, t + 1, 1, country, start, rng, market, ref nextPlayer, ref nextStaff);
                strength[club.Id] = ClubStrength(def);
                if (def.Name == userTeam)
                {
                    data.UserClubId = club.Id;
                }
            }

            if (data.UserClubId == 0 && (userTeam != null || tournamentOnly))
            {
                throw new ArgumentException("El club del usuario no está en el archivo: " + userTeam, nameof(userTeam));
            }

            if (data.UserClubId == 0) data.Ops.Blobs[FreeKey] = data.Today.Ticks.ToString(Inv);

            foreach (Club c in data.Clubs)
            {
                FixShirtNumbers(data, c.Id);
            }

            // Jugadores libres del archivo: sin club ni contrato, se ven en el mercado y se firman sin transferencia.
            IRandom freeRng = rng.Fork("libres");
            foreach (PlayerDefinition pd in db.FreeAgents ?? Array.Empty<PlayerDefinition>())
            {
                Player free = CreatePlayer(pd, nextPlayer++, 0, start, freeRng, cc);
                free.ClubId = null;
                free.ShirtNumber = 0;
                data.Players[free.Id] = free;
                data.Conditions[free.Id] = new PlayerCondition { PlayerId = free.Id };
            }

            if (!tournamentOnly && primeraSize > 0 && primeraSize < data.Clubs.Count)
            {
                if (primeraSize < 2 || data.Clubs.Count - primeraSize < cc.MinSecondDivisionClubs)
                {
                    throw new ArgumentException("Con " + primeraSize + " clubes en Primera quedan menos de " + cc.MinSecondDivisionClubs + " en el Nacional B.", nameof(primeraSize));
                }

                int placed = 0;
                foreach (Club c in data.Clubs.OrderByDescending(c => IsBig(db.Teams[c.Id - 1])).ThenByDescending(c => strength[c.Id]).ThenBy(c => c.Id))
                {
                    c.Division = ++placed <= primeraSize ? 1 : 2;
                }

                data.PrimeraSize = primeraSize;
            }

            foreach (RivalryDefinition r in db.Rivalries)
            {
                Club a = data.Clubs.Find(c => c.Name == r.TeamA), b = data.Clubs.Find(c => c.Name == r.TeamB);
                if (a != null && b != null && Enum.TryParse(r.Level, true, out RivalryLevel level))
                {
                    data.Rivalries.Add(new ClubRivalry { ClubA = a.Id, ClubB = b.Id, Level = level, Name = r.Name });
                }
            }

            var session = new CareerSession(data, configs);
            session.SetMarketTeams(everyone);
            session.SeedContinental(data.Clubs.Where(c => data.PrimeraSize == 0 || c.Division == 1).OrderByDescending(c => strength[c.Id]).Select(c => c.Id).ToList());
            session.AssignIdentities(data.Clubs.Select(c => c.Id).ToList(), data.Clubs.ToDictionary(c => c.Id, c => db.Teams[c.Id - 1].Style ?? BalancedStyle),
                data.Clubs.ToDictionary(c => c.Id, c => db.Teams[c.Id - 1].Formation ?? string.Empty));
            session.StartSeason();
            session.StartGuide();
            if (!session.HasClub && initialOffers)
            {
                session.AddJobOffers(c => session.ReputationOf(c.Id) <= session.Prestige + session.CallReach, JobOfferReason.Vacancy);
                if (session.JobOffers.Count == 0)
                {
                    int entry = data.Clubs.Where(c => c.Division != CupGuestDivision).OrderBy(c => session.ReputationOf(c.Id)).First().Id;
                    session.AddJobOffers(c => c.Id == entry, JobOfferReason.Vacancy);
                }
                session.SyncJobs();
            }

            return session;
        }

        /// <summary>
        /// Fuerza de un club para repartir las divisiones: su puesto en la tabla anual anterior (<see cref="ClubInfo.AnnualRank"/>, mejor cuanto menor)
        /// o, sin dato, la media de sus mejores jugadores.
        /// </summary>
        /// <param name="def">Club del archivo de equipos.</param>
        public static double ClubStrength(TeamDefinition def) =>
            def.Club != null && def.Club.AnnualRank > 0
                ? 1000.0 - def.Club.AnnualRank
                : def.Players.OrderByDescending(x => x.Rating).Take(TeamBuilder.MinPlayers).Average(x => x.Rating);

        /// <summary>
        /// Clubes de una modalidad: «Fútbol vintage» usa todos (Primera de <see cref="VintageFirstDivision"/> + Nacional con el resto); el modo clásico
        /// y el Torneo usan solo los que no son <see cref="TeamDefinition.VintageOnly"/>.
        /// </summary>
        /// <param name="db">Archivo completo de equipos.</param>
        /// <param name="vintage">true = Fútbol vintage.</param>
        public static TeamDatabase PoolFor(TeamDatabase db, bool vintage)
        {
            return new TeamDatabase
            {
                Source = db.Source, Updated = db.Updated, Notes = db.Notes, Rivalries = db.Rivalries, FreeAgents = db.FreeAgents,
                Teams = db.Teams.Where(t => !t.IsForeign && (vintage || !t.VintageOnly)).ToArray()
            };
        }

        /// <summary>Uno de los cinco grandes: siempre arranca en Primera, aunque la tabla del año anterior no le alcance (baja el peor de los demás).</summary>
        /// <param name="def">Club del archivo de equipos.</param>
        public static bool IsBig(TeamDefinition def) => BoardExpectations.ParseTier(def.Club?.Tier) == ClubTier.Big;

        /// <summary>Clubes de Primera en «Fútbol vintage».</summary>
        public const int VintageFirstDivision = 20;

        /// <summary>División (1 = Primera, 2 = Nacional B) que le toca a cada club del archivo con <paramref name="primeraSize"/> clubes en Primera; todos 1 si no hay divisiones.</summary>
        /// <param name="db">Archivo de equipos.</param>
        /// <param name="primeraSize">Clubes de Primera (0 o todos = una sola división).</param>
        public static int[] PreviewDivisions(TeamDatabase db, int primeraSize)
        {
            var result = Enumerable.Repeat(1, db.Teams.Length).ToArray();
            if (primeraSize <= 0 || primeraSize >= db.Teams.Length)
            {
                return result;
            }

            int placed = 0;
            foreach (int t in Enumerable.Range(0, db.Teams.Length).OrderByDescending(t => IsBig(db.Teams[t])).ThenByDescending(t => ClubStrength(db.Teams[t])).ThenBy(t => t))
            {
                result[t] = ++placed <= primeraSize ? 1 : 2;
            }

            return result;
        }

        private static readonly string[] StaffNames =
        {
            "Carlos Medina", "Jorge Ibáñez", "Raúl Ferreyra", "Néstor Gallo", "Hugo Ledesma", "Oscar Paz", "Daniel Correa",
            "Miguel Arce", "Ricardo Sosa", "Alberto Ruiz", "Sergio Luna", "Mario Benítez", "Pablo Quiroga", "Héctor Vera"
        };

        private static Player CreatePlayer(PlayerDefinition pd, int id, int clubId, DateTime today, IRandom rng, CareerConfig cc)
        {
            string full = (pd.Name ?? string.Empty).Trim();
            int space = full.IndexOf(' '); // nombre de pila = primera palabra; el resto es el apellido completo («Di Lollo», «Martínez Quarta»)
            space = space > 0 && PersonName.IsSuffix(full.Substring(space + 1)) ? -1 : space; // «Vinícius Júnior» no se llama «Júnior» en las listas
            rng.NextInt(19, 34); // se sortea igual que antes para no mover el resto del azar de la partida
            int age = pd.Age > 0 ? pd.Age : PlayerCards.AgeOf(full); // sin edad en el archivo, la misma de siempre para ese jugador (como en los amistosos)
            int birthDay = PlayerCards.RandomFor(full).Fork("nacimiento").NextInt(0, 365); // el día de nacimiento tampoco cambia entre partidas
            Position position = TeamBuilder.ParsePosition(pd.Position);
            var p = new Player
            {
                Id = id, ClubId = clubId, FirstName = space > 0 ? full.Substring(0, space) : string.Empty,
                LastName = space > 0 ? full.Substring(space + 1) : full,
                BirthDate = PlayerCards.BirthOf(full, today.AddYears(-age).AddDays(-birthDay)), Position = position, JoinedOn = today,
                Personality = (PersonalityTrait)rng.NextInt(0, Enum.GetValues(typeof(PersonalityTrait)).Length), ShirtNumber = pd.Number,
                Nationality = string.IsNullOrWhiteSpace(pd.Nationality) ? "ARG" : pd.Nationality.Trim().ToUpperInvariant()
            };
            rng.NextInt(0, 365); // mantiene el consumo de azar anterior
            if (!PlayerProfile.TryRead(pd, p.Attributes))
            {
                RosterFactory.FillAttributesExact(PlayerCards.RandomFor(full), pd.Rating, position, p.Attributes);
            }

            // El potencial va en la misma escala que el crecimiento (PlayerRatings.Overall, unos puntos sobre la media que se muestra), como el de los juveniles;
            // con la media del archivo, la mayoría de los jóvenes reales arrancaba ya «en su techo» y nunca crecía.
            float overall = PlayerRatings.Overall(p.Attributes, position);
            p.Potential = (int)Math.Min(AttributeScale.Max, Math.Round(overall) + Math.Max(0, cc.PotentialGrowthAge - age) * cc.PotentialPerYoungYear);
            int fixedPotential = PlayerProfile.GrowthPotential(pd, p.Attributes, position); // el potencial escrito en el archivo (D-180), si lo trae
            if (fixedPotential >= 0 && pd.Age > 0) // sin edad en el archivo la carrera la sortea, así que el potencial se deduce de esa edad
            {
                p.Potential = Math.Max(fixedPotential, (int)Math.Round(overall));
            }

            return p;
        }

        private static Club CreateCareerClub(CareerData data, CareerConfigs configs, TeamDefinition def, int clubId,
            int division, string country, DateTime start, IRandom rng, TransferMarket market, ref int nextPlayer, ref int nextStaff)
        {
            CareerConfig cc = configs.Career;
            int season = data.Season;
            var club = new Club
            {
                Id = clubId, Division = division, Name = def.Name, ShortName = def.ShortName ?? def.Name, Country = country ?? TeamDefinition.ArgentineLeague,
                PrimaryColor = def.Home.Shirt, SecondaryColor = def.Home.Secondary
            };
            data.Clubs.Add(club);
            IRandom teamRng = rng.Fork("club" + club.Id);
            foreach (PlayerDefinition pd in def.Players)
            {
                Player p = CreatePlayer(pd, nextPlayer++, club.Id, start, teamRng, cc);
                long wage = market.WageDemand(p, PlayingTimePromise.Regular);
                p.Contract = new Contract
                {
                    WeeklyWage = wage, ExpiresOn = new DateTime(season + teamRng.NextInt(cc.ContractYears[0], cc.ContractYears[1] + 1) - 1, 12, 31),
                    ReleaseClause = (long)(market.Value(p, start) * (double)cc.ReleaseClauseFactor)
                };
                data.Players[p.Id] = p;
                data.Conditions[p.Id] = new PlayerCondition { PlayerId = p.Id };
            }

            float rating = (float)def.Players.OrderByDescending(x => x.Rating).Take(TeamBuilder.MinPlayers).Average(x => x.Rating);
            int reputation = (int)MathUtil.Clamp(50f + (rating - cc.ReputationPivotRating) * cc.ReputationPerRating, MinReputation, MaxReputation);
            long wages = data.Players.Values.Where(p => p.ClubId == club.Id).Sum(p => p.Contract.WeeklyWage);
            // El mercado pide el mismo sueldo en todos lados; un club chico no lo puede pagar. Se ajusta la masa salarial a lo que el club factura.
            double expectedRevenue = (double)cc.RevenuePerReputation * Math.Max(1, reputation - cc.RevenueFloorReputation);
            double wageScale = Math.Min(cc.MaxWageScale, Math.Max(cc.MinWageScale, expectedRevenue * cc.WageToRevenue / WeeksPerYear / Math.Max(1L, wages)));
            foreach (Player p in data.Players.Values.Where(p => p.ClubId == club.Id))
            {
                p.Contract.WeeklyWage = (long)(p.Contract.WeeklyWage * wageScale);
            }

            wages = data.Players.Values.Where(p => p.ClubId == club.Id).Sum(p => p.Contract.WeeklyWage);
            // Presupuestos del archivo (estimaciones propias por club) o, si faltan, fórmulas por reputación.
            ClubInfo info = def.Club ?? new ClubInfo();
            long transfer = info.TransferBudget > 0 ? info.TransferBudget * cc.PesosPerDollar : (long)(reputation * cc.CashPerReputation * (double)cc.TransferBudgetShare);
            long cash = Math.Max(reputation * cc.CashPerReputation, transfer); // la caja nunca es menos que lo que se puede gastar en fichajes
            long weeklyWages = Math.Max(info.AnnualWageBudget / WeeksPerYear, (long)(wages * (double)cc.WageBudgetMargin));
            data.Finances[club.Id] = new ClubFinances
            {
                ClubId = club.Id, Cash = cash, TransferBudget = transfer, WeeklyWageBudget = weeklyWages,
                Members = reputation * cc.MembersPerReputation,
                TicketPrice = MatchAttendanceCalculator.PriceOf(TicketLevel.Normal, cc.Attendance), Reputation = reputation
            };
            ClubTier tier = BoardExpectations.ParseTier(info.Tier);
            data.ClubInfos[club.Id] = new ClubInfo
            {
                Founded = info.Founded, Stadium = info.Stadium, Capacity = info.Capacity, TransferBudget = transfer,
                AnnualWageBudget = weeklyWages * WeeksPerYear, ClubValue = info.ClubValue > 0 ? info.ClubValue * cc.PesosPerDollar : cash * ClubValueFromCash,
                Tier = tier.ToString(), History = info.History
            };
            data.Stadiums[club.Id] = new StadiumState
            {
                Name = string.IsNullOrEmpty(info.Stadium) ? def.Name : info.Stadium,
                Capacity = info.Capacity > 0 ? info.Capacity : configs.Finance.StadiumCapacity[0],
                ParkingSpaces = info.ParkingSpaces > 0 ? info.ParkingSpaces : cc.InitialParking[(int)tier],
                Pitch = Enum.TryParse(info.Pitch, true, out PitchCondition pitch) ? pitch : (PitchCondition)cc.InitialPitch[(int)tier]
            };
            club.TransferBudget = data.Finances[club.Id].TransferBudget;
            club.WageBudget = data.Finances[club.Id].WeeklyWageBudget;
            data.Facilities[club.Id] = new ClubFacilities { ClubId = club.Id };
            foreach (StaffRole role in new[] { StaffRole.Manager, StaffRole.Scout, StaffRole.Physio, StaffRole.YouthCoach })
            {
                int ability = (int)MathUtil.Clamp(cc.StaffAbilityPivot + (reputation - 50) / 10 + teamRng.NextInt(-2, 3), 1, 20);
                data.Staff.Add(new StaffMember
                {
                    Id = nextStaff++, ClubId = club.Id, Role = role, Ability = ability, WeeklyWage = ability * cc.StaffWagePerAbility,
                    Name = StaffNames[(club.Id * 7 + (int)role) % StaffNames.Length]
                });
            }
            return club;
        }

        // ------------------------------------------------------------------ calendario

        /// <summary>
        /// Arma el Apertura y el Clausura de la temporada en curso. Con pocos clubes, todos contra todos; desde
        /// <see cref="CareerConfig.ZoneSplitFrom"/> clubes, dos zonas (cabezas de serie por reputación en serpentina) más los cruces
        /// interzonales, para que la temporada entre en el año. El Clausura repite el Apertura con la localía invertida.
        /// </summary>
        public void StartSeason()
        {
            CareerConfig cc = _cfg.Career;
            ResetOperationsForSeason();
            int season = Data.Season;
            bool divisions = Data.PrimeraSize > 0 && !Data.TournamentOnly;
            List<int> ids = Data.Clubs.Where(c => c.Division == 1).Select(c => c.Id).ToList(); // los de Primera (todos, sin divisiones)
            var first = new DateTime(season, cc.SeasonStartMonth, cc.SeasonStartDay);
            int aperturaId = CompetitionInfo.IdOf(season, TournamentKind.Apertura);
            int clausuraId = CompetitionInfo.IdOf(season, TournamentKind.Clausura);
            Data.Competitions.Add(new CompetitionInfo { Id = aperturaId, Name = (AbroadRules?.Name ?? "Apertura") + " " + season, Season = season, Kind = TournamentKind.Apertura });
            List<Fixture> apertura = ids.Count >= cc.ZoneSplitFrom
                ? FixtureGenerator.TwoZones(aperturaId, ids.OrderByDescending(c => Data.Finances[c].Reputation).ThenBy(c => c).ToList(), first,
                    cc.DaysBetweenRounds, new SeededRandom(Mix(season)))
                : FixtureGenerator.RoundRobin(aperturaId, ids, first, cc.DaysBetweenRounds, false, new SeededRandom(Mix(season)));
            int nextId = Data.Fixtures.Count == 0 ? 1 : Data.Fixtures.Max(f => f.Id) + 1;
            DateTime clausuraStart = ClausuraStart(first, apertura);
            foreach (Fixture f in apertura)
            {
                f.Id = nextId++;
                Data.Fixtures.Add(f);
            }

            AnnounceRetirements();
            _training.SeasonGains.Clear();
            foreach (Player p in Data.Players.Values)
            {
                if (p.ClubId.HasValue && Data.Conditions.TryGetValue(p.Id, out PlayerCondition start))
                {
                    start.SeasonStartRating = (int)Math.Round(PlayerRatings.Overall(p.Attributes, p.Position));
                }
            }

            Data.SeasonStartCash = HasClub ? Data.Finances[Data.UserClubId].Cash : 0L;
            if (Data.TournamentOnly)
            {
                return; // Torneo: una sola rueda
            }

            PostExpiringContractsNews();

            Data.Competitions.Add(new CompetitionInfo { Id = clausuraId, Name = (AbroadRules == null ? "Clausura" : AbroadRules.Name + " · 2") + " " + season, Season = season, Kind = TournamentKind.Clausura });
            StartCup(first, ref nextId);
            if (divisions)
            {
                StartSecondDivision(first, ref nextId);
            }

            foreach (Fixture f in apertura)
            {
                Data.Fixtures.Add(new Fixture
                {
                    Id = nextId++, CompetitionId = clausuraId, Round = f.Round, Group = f.Group, HomeClubId = f.AwayClubId, AwayClubId = f.HomeClubId,
                    Date = clausuraStart.AddDays((f.Round - 1) * cc.DaysBetweenRounds)
                });
            }

            StartContinentalCups();
            StartSupercopas(first, ref nextId);
            BeginPreSeason();
        }

        // El Clausura arranca a fines de julio, después del receso. Con tantas fechas que no entrarían en el año, antes, pero siempre con un receso mínimo.
        private DateTime ClausuraStart(DateTime first, List<Fixture> apertura)
        {
            CareerConfig cc = _cfg.Career;
            DateTime last = apertura.Max(f => f.Date), latest = first.AddDays(cc.ClausuraLastDay) - (last - first);
            DateTime start = first.AddDays(cc.ClausuraFirstDay), soonest = last.AddDays(cc.BreakBetweenTournaments);
            start = start < latest ? start : latest;
            return start > soonest ? start : soonest;
        }

        /// <summary>Nacional B: los clubes de segunda juegan a dos ruedas desde la primera fecha del año; todos contra todos o, si son muchos, en dos zonas con cruces.</summary>
        private void StartSecondDivision(DateTime first, ref int nextId)
        {
            List<int> second = Data.Clubs.Where(c => c.Division == 2).Select(c => c.Id).ToList();
            if (second.Count < 2)
            {
                return;
            }

            int id = CompetitionInfo.IdOf(Data.Season, TournamentKind.NacionalB);
            Data.Competitions.Add(new CompetitionInfo { Id = id, Name = "Nacional B " + Data.Season, Season = Data.Season, Kind = TournamentKind.NacionalB });
            var rng = new SeededRandom(Mix(Data.Season * 7L + 1));
            foreach (Fixture f in second.Count >= _cfg.Career.ZoneSplitFrom ? TwoWheelsOfZones(id, second, first, rng)
                : FixtureGenerator.RoundRobin(id, second, first, _cfg.Career.DaysBetweenRounds, true, rng))
            {
                f.Id = nextId++;
                Data.Fixtures.Add(f);
            }
        }

        // Nacional grande (25 a 29 clubes): dos zonas más cruces, como Primera, para que entre en el año. La segunda rueda repite la primera con la localía
        // invertida y arranca a fines de julio, igual que el Clausura.
        private List<Fixture> TwoWheelsOfZones(int id, List<int> clubs, DateTime first, IRandom rng)
        {
            int days = _cfg.Career.DaysBetweenRounds;
            List<Fixture> wheel = FixtureGenerator.TwoZones(id, clubs.OrderByDescending(c => Data.Finances[c].Reputation).ThenBy(c => c).ToList(), first, days, rng);
            int rounds = wheel.Max(f => f.Round), weeks = Math.Max(rounds - 1, _cfg.Career.SecondDivisionWheelWeeks);
            foreach (Fixture f in wheel)
            {
                f.Date = first.AddDays(OffsetOf(f.Round)); // siempre el día de la fecha; las semanas de más quedan libres, repartidas
            }

            DateTime again = ClausuraStart(first, wheel);
            return wheel.Concat(wheel.Select(f => new Fixture
            {
                CompetitionId = id, Round = f.Round + rounds, Group = f.Group, HomeClubId = f.AwayClubId, AwayClubId = f.HomeClubId, Date = again.AddDays(OffsetOf(f.Round))
            })).ToList();

            int OffsetOf(int round) => (round - 1) * weeks / Math.Max(1, rounds - 1) * days;
        }

        /// <summary>
        /// Avanza un día. Si hoy juega el usuario y su partido no tiene resultado, no avanza y devuelve
        /// <see cref="DayOutcome.UserMatchToday"/>.
        /// </summary>
        public DayOutcome AdvanceDay()
        {
            if (Events.Pending != null)
            {
                return DayOutcome.EventPending; // hay que resolver el evento antes de seguir
            }

            if (Data.Manager.Sacked)
            {
                return DayOutcome.ManagerSacked;
            }

            if (PendingUserFixture != null)
            {
                return DayOutcome.UserMatchToday;
            }

            _clock.Advance(1); // semanas y meses: finanzas, obras, vestuario
            Data.Today = _simClock.Today;
            _dayRng = DayRandom();
            DealsDay();
            CompleteAgreedDeals();
            DropFallenOffers();
            _inbox.MarkReadBefore(Data.Today.AddDays(-_cfg.Career.NewsFreshDays));
            RestAllSquads();
            PitchDay();
            ShapeDay();
            TravelDay(); // después del tope de la puesta a punto: si no, en enero el viaje no se notaría
            InternationalDay();
            DeadlineDay();
            DerbyWeekNotice();
            MidSeasonCheckpoint();
            ResolveTalks();
            if (Data.Today.DayOfWeek == DayOfWeek.Monday)
            {
                WeeklyScouting();
                ShortlistWeek();
                AiTransfersWeek();
                AiFreeSigningsWeek();
                RefillShortSquads();
                DebtWeek();
                if (HasClub)
                {
                    RecruitingWeek();
                    StaffWeek();
                    PressWeek();
                }

                if (Data.Today.Day <= 7)
                {
                    AiManagersMonth();
                }

                _training.LastGains.Clear(); // el informe de la semana empieza de cero
                YouthWeek();
                if (HasClub)
                {
                    TrainingWeek();
                    RivalOffers();
                }

                foreach (Club c in Data.Clubs)
                {
                    FixShirtNumbers(Data, c.Id); // los canteranos y los fichados reciben dorsal
                }
            }

            // También los de días anteriores que hubieran quedado sin jugar: con uno pendiente, la temporada no termina nunca.
            foreach (Fixture f in Data.Fixtures.Where(f => f.Date <= Data.Today && !f.IsPlayed).ToList())
            {
                if (Involves(f, Data.UserClubId))
                {
                    continue;
                }

                Play(f, null);
            }

            AdvanceCup();
            AdvancePlayoffs();
            AdvancePromotion();
            CheckCompetitionEnds();
            TickContinental();
            TickWorld(true);
            PreSeasonDay();
            ReviewSupporters();
            CoachMarketDay();
            if (Data.Manager.Sacked)
            {
                return DayOutcome.ManagerSacked;
            }

            PendingUserFixture = UserFixtureToday();
            if (PendingUserFixture != null)
            {
                return DayOutcome.UserMatchToday;
            }

            if (SeasonFixtures().All(f => f.IsPlayed) && ContinentalFinished())
            {
                if (Data.TournamentOnly)
                {
                    FinishTournament();
                    return DayOutcome.SeasonFinished;
                }

                EndSeason();
                return Data.Manager.Sacked ? DayOutcome.ManagerSacked : DayOutcome.SeasonFinished;
            }

            MidYearDay();
            Sponsors.CheckMidSeason();
            return HasClub && Events.TryTrigger() ? DayOutcome.EventPending : DayOutcome.Continue;
        }

        /// <summary>Avanza hasta el próximo partido del usuario (o el fin de temporada).</summary>
        public DayOutcome AdvanceToNextMatch()
        {
            for (int i = 0; i < MaxDaysToNextMatch; i++)
            {
                DayOutcome outcome = AdvanceDay();
                if (outcome != DayOutcome.Continue)
                {
                    return outcome;
                }
            }

            return DayOutcome.Continue;
        }

        /// <summary>Próximo partido del usuario sin jugar (null si no quedan en la temporada).</summary>
        public Fixture NextUserFixture() =>
            Data.Fixtures.Where(f => !f.IsPlayed && Involves(f, Data.UserClubId)).OrderBy(f => f.Date).FirstOrDefault();

        // ------------------------------------------------------------------ partidos

        /// <summary>Equipos listos para el motor 3D del partido de hoy del usuario (local y visitante).</summary>
        /// <param name="home">Local.</param>
        /// <param name="away">Visitante.</param>
        public void PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away)
        {
            Fixture f = PendingUserFixture ?? throw new InvalidOperationException("Hoy no juega el usuario.");
            EnsurePlayableSquad();
            if (_pendingMatch != null)
            {
                PrepareContinentalMatch(out home, out away);
                return;
            }

            if (_pendingPre != null)
            {
                PreparePreSeasonMatch(out home, out away);
                return;
            }

            home = Setup(f.HomeClubId, !Neutral(f));
            away = Setup(f.AwayClubId, false);
            home.HomeSupport = HomeSupport(f);
            ApplyTrip(f, home, away);
        }

        /// <summary>Carga el resultado del partido que el usuario jugó en 3D (el informe del motor en tiempo real).</summary>
        /// <param name="report">Informe de <c>MatchEngine.BuildReport()</c>.</param>
        public void CompleteUserMatch(MatchReport report)
        {
            Fixture f = PendingUserFixture ?? throw new InvalidOperationException("Hoy no juega el usuario.");
            if (_pendingMatch != null)
            {
                FinishContinental(report ?? throw new ArgumentNullException(nameof(report)));
                return;
            }

            if (_pendingPre != null)
            {
                FinishPreSeason(report ?? throw new ArgumentNullException(nameof(report)));
                return;
            }

            Play(f, report ?? throw new ArgumentNullException(nameof(report)));
            PendingUserFixture = null;
            AdvanceCup();
            AdvancePlayoffs();
            AdvancePromotion();
            CheckCompetitionEnds();
        }

        /// <summary>Simula con el simulador rápido el partido de hoy del usuario.</summary>
        public MatchReport SimulateUserMatch()
        {
            Fixture f = PendingUserFixture ?? throw new InvalidOperationException("Hoy no juega el usuario.");
            if (_pendingMatch != null)
            {
                return FinishContinental(null);
            }

            if (_pendingPre != null)
            {
                return FinishPreSeason(null);
            }

            EnsurePlayableSquad();
            MatchReport report = Play(f, null);
            PendingUserFixture = null;
            AdvanceCup();
            AdvancePlayoffs();
            AdvancePromotion();
            CheckCompetitionEnds();
            return report;
        }

        private MatchReport Play(Fixture f, MatchReport report)
        {
            if (report == null)
            {
                MatchTeamSetup home = Setup(f.HomeClubId, !Neutral(f)), away = Setup(f.AwayClubId, false);
                home.HomeSupport = HomeSupport(f);
                ApplyTrip(f, home, away);
                report = QuickMatchSimulator.Play(home, away, _dayRng.Fork("f" + f.Id), _cfg.Sim, _cfg.Report, ForecastOf(f).Weather, ConditionsOf(f));
            }

            if (IsCup(f) && !CopaArgentinaMatch(f) && report.HomeGoals == report.AwayGoals && !report.ExtraTime && report.Shootout == null)
            {
                SimulateExtraTime(f, report); // eliminación directa empatada: prórroga de dos tiempos de 15 minutos
            }

            if (report.ExtraTime)
            {
                Data.Ops.ExtraTimeFixtures.Add(f.Id);
            }

            MatchImportance importance = ImportanceOf(f);
            long price = TicketPriceFor(f);
            AttendanceResult crowd = MatchAttendanceCalculator.Compute(AttendanceInputFor(f, importance, price), _cfg.Career.Attendance);
            f.HomeGoals = report.HomeGoals;
            f.AwayGoals = report.AwayGoals;
            float injuryFactor = Neutral(f) ? 1f : _cfg.Career.Stadium.InjuryFactor[(int)Data.Stadiums[f.HomeClubId].Pitch] * MathUtil.Lerp(1f, _cfg.Career.PitchCare.InjuryScale, PitchWearOf(f.HomeClubId));
            for (int side = 0; side < 2; side++)
            {
                int clubId = side == 0 ? f.HomeClubId : f.AwayClubId;
                Dictionary<int, PlayerCondition> squadConditions = SquadConditions(clubId);
                _applier.Apply(report, side, squadConditions, Data.Facilities[clubId][FacilityKind.Medical].Level, _dayRng.Fork("a" + f.Id + side));
                ScaleNewInjuries(report.Teams[side], squadConditions, injuryFactor * (clubId == Data.UserClubId ? StaffInjuryLength : 1f)); // también cuentan el campo y, en el club propio, el médico
                if (clubId == Data.UserClubId)
                {
                    _dressing.RecordMatch(report.Teams[side]);
                    Data.Ops.SeasonRedCards += report.Teams[side].Players.Sum(pl => pl.Stats.Reds);
                }
            }

            if (IsCup(f) && f.HomeGoals == f.AwayGoals)
            {
                ResolveShootout(f, report); // sigue el empate: tanda de penales
            }

            _history.RecordMatch(report, f.HomeClubId, f.AwayClubId, Data.Season);
            AddSeasonStats(report);
            if (!Neutral(f))
            {
                _bus.Publish(new HomeMatchPlayed
                {
                    Date = Data.Today, ClubId = f.HomeClubId, OpponentReputation = Data.Finances[f.AwayClubId].Reputation,
                    Rivalry = RivalryBetween(f.HomeClubId, f.AwayClubId), Spectators = Math.Max(1, crowd.Spectators), TicketPrice = (long)(price * (double)TicketScaleOf(f.HomeClubId))
                });
                long extras = StadiumRemodelingSystem.MatchdayExtras(Data.Stadiums[f.HomeClubId], crowd.Spectators, _cfg.Career.Stadium);
                if (extras > 0)
                {
                    Data.Finances[f.HomeClubId].Record(Data.Today, FinanceCategory.Matchday, extras);
                }

                if (f.HomeClubId == Data.UserClubId)
                {
                    WearPaint(_cfg.Career.Stadium.UpkeepPerMatch * crowd.Ratio);
                }

            }

            AfterMatch(f, report, importance, price, crowd);
            AfterMatchday(f, report);
            if (Involves(f, Data.UserClubId))
            {
                Sponsors.OnUserMatchPlayed(); // rojas y clásicos perdidos rescinden el contrato en el acto
                _inbox.Post("news.result", Data.Club(f.HomeClubId).Name, Num(report.HomeGoals), Num(report.AwayGoals), Data.Club(f.AwayClubId).Name);
            }

            return report;
        }

        private void AddSeasonStats(MatchReport report)
        {
            for (int t = 0; t < report.Teams.Length; t++)
            {
                foreach (PlayerReport p in report.Teams[t].Players)
                {
                    if (p.Minutes <= 0f || !Data.Players.ContainsKey(p.PlayerId))
                    {
                        continue;
                    }

                    AddActions(report, t, p);
                    if (!Data.SeasonStats.TryGetValue(p.PlayerId, out CardStats s))
                    {
                        s = new CardStats();
                        Data.SeasonStats[p.PlayerId] = s;
                    }

                    s.Matches++;
                    s.Goals += p.Stats.Goals;
                    s.Assists += p.Stats.Assists;
                    if (p.Rating > 0f)
                    {
                        s.RatingSum += p.Rating;
                        s.Rated++;
                    }
                }
            }
        }

        /// <summary>Ficha de un jugador: carta, atributos, puestos, estado y estadísticas de la temporada.</summary>
        /// <param name="playerId">Jugador.</param>
        public PlayerCardInfo Card(int playerId)
        {
            Player p = Data.Players[playerId];
            Data.Conditions.TryGetValue(playerId, out PlayerCondition c);
            Data.SeasonStats.TryGetValue(playerId, out CardStats s);
            PlayerCardInfo card = PlayerCards.FromPlayer(p, c, s, Data.Today);
            card.MarketValue = MarketValueOf(p);
            return card;
        }

        // Las partidas viejas guardaron el valor del club en dólares (como viene en el archivo) y no en pesos: se convierte una sola vez al abrirlas.
        private void RepairClubValues()
        {
            foreach (ClubInfo info in Data.ClubInfos.Values)
            {
                if (info.ClubValue > 0 && info.ClubValue < _cfg.Career.MinClubValuePesos)
                {
                    info.ClubValue *= _cfg.Career.PesosPerDollar;
                }
            }
        }

        private MatchTeamSetup Setup(int clubId, bool home)
        {
            Club club = Data.Club(clubId);
            bool user = clubId == Data.UserClubId;
            UserTactics tactics = user ? PlanInUse.Tactics : null;
            ClubIdentity identity = user ? null : IdentityOf(clubId);
            Formation formation = user ? UserFormation() : TeamBuilder.ParseFormation(identity.Formation);
            List<Player> squad = MatchSquad(clubId);
            if (AvailableIn(squad) < formation.Slots.Length)
            {
                EnsurePlayableSquad(clubId, formation.Slots.Length);
                squad = MatchSquad(clubId);
            }

            MatchTeamSetup setup = MatchPreparation.Prepare(club.Name, squad, Data.Conditions, formation, user ? UserStyle() : StyleOf(identity), home,
                _cfg.Management, tactics?.Lineup, MaxForeignersPerMatch, HomePlayerNationality);
            if (user && !string.IsNullOrEmpty(tactics.DefensiveFormation))
            {
                Formation defensive = TeamBuilder.ParseFormation(tactics.DefensiveFormation);
                setup.DefensiveFormation = defensive.Slots.Length == formation.Slots.Length ? defensive : null;
            }

            if (user)
            {
                setup.Takers = ChosenTakers();
                TacticInstructions plays = PlanInUse.Instructions;
                setup.Corners = plays.Corners;
                setup.FreeKicks = plays.FreeKicks;
                setup.Marking = plays.Marking;
                foreach (PlayerMatchView view in setup.Players.Concat(setup.Bench))
                {
                    _training.ApplyDrill(view, _cfg.Career.Training); // lo que se trabajó en la semana se nota en la cancha
                }
            }
            else
            {
                ApplyAiManager(setup, clubId);
                ApplySetPieces(setup, identity.SetPieces);
            }

            int other = PendingOrNextOpponent(clubId);
            setup.Rivalry = other > 0 ? RivalryBetween(clubId, other) : RivalryLevel.None;
            return setup;
        }

        /// <summary>
        /// Alineación que saldría hoy: la elegida por el DT (con los lesionados y sancionados reemplazados) o la automática.
        /// </summary>
        public MatchPreparation.Lineup UserLineup() => LineupOf(PlanInUse, Data.Conditions);

        /// <summary>
        /// Once y banco de un plan, para dibujarlos en la pantalla de alineación. El once inicial elegido se muestra como lo armó el DT, también con los
        /// lesionados y sancionados: el partido los reemplaza y al volver recuperan su lugar. El de un partido y el automático, con los que pueden jugar.
        /// </summary>
        /// <param name="plan">Plan.</param>
        public MatchPreparation.Lineup LineupOf(UserPlan plan) => LineupOf(plan, plan.OnlyForMatch || !plan.HasCustomLineup ? Data.Conditions : NobodyOut);

        private static readonly Dictionary<int, PlayerCondition> NobodyOut = new Dictionary<int, PlayerCondition>();

        // Entre partido y partido el plantel también puede quedar corto (contratos que se vencen, ventas, lesiones): sin completarlo no hay once que mostrar.
        private MatchPreparation.Lineup LineupOf(UserPlan plan, IReadOnlyDictionary<int, PlayerCondition> conditions)
        {
            EnsurePlayableSquad();
            return MatchPreparation.Resolve(Data.Club(Data.UserClubId).Name, MatchSquad(Data.UserClubId), conditions, FormationOf(plan), plan.Tactics.Lineup,
                MaxForeignersPerMatch, HomePlayerNationality, _cfg.Management.TiredPoints);
        }

        /// <summary>Si la alineación que sale hoy la eligió el DT (false = la arma la computadora).</summary>
        public bool HasCustomLineup => PlanInUse.HasCustomLineup;

        /// <summary>
        /// Guarda la alineación elegida: un titular por puesto de la formación y el banco. Rechaza ids que no sean del plantel, repetidos o
        /// una cantidad de titulares distinta de los puestos.
        /// </summary>
        /// <param name="starterIds">Ids de los titulares, uno por puesto.</param>
        /// <param name="benchIds">Ids de los suplentes (hasta <see cref="MatchPreparation.BenchSize"/>).</param>
        /// <param name="plan">Plan que cambia (null = el once inicial).</param>
        /// <returns>Verdadero si quedó guardada.</returns>
        public bool SetUserLineup(IReadOnlyList<int> starterIds, IReadOnlyList<int> benchIds, UserPlan plan = null)
        {
            plan = plan ?? BasePlan;
            var squad = new HashSet<int>(MatchSquad(Data.UserClubId).Select(p => p.Id));
            var all = starterIds.Concat(benchIds).ToList();
            if (starterIds.Count != FormationOf(plan).Slots.Length || benchIds.Count > MatchPreparation.BenchSize
                || all.Any(id => !squad.Contains(id)) || all.Distinct().Count() != all.Count || ForeignAmong(all) > MaxForeignersPerMatch)
            {
                return false;
            }

            plan.Tactics.Lineup = MatchPreparation.FormatLineup(starterIds, benchIds);
            return true;
        }

        /// <summary>Vuelve a la alineación automática.</summary>
        /// <param name="plan">Plan que cambia (null = el once inicial).</param>
        public void ClearUserLineup(UserPlan plan = null) => (plan ?? BasePlan).Tactics.Lineup = string.Empty;

        /// <summary>Formación con balón del usuario en el partido de hoy.</summary>
        public Formation UserFormation() => FormationOf(PlanInUse);

        /// <summary>Formación con balón de un plan.</summary>
        /// <param name="plan">Plan.</param>
        public static Formation FormationOf(UserPlan plan) => TeamBuilder.ParseFormation(plan.Tactics.Formation);

        /// <summary>Estilo del usuario con los roles por línea aplicados.</summary>
        public TeamStyle UserStyle()
        {
            UserPlan plan = PlanInUse;
            TeamStyle style = TeamBuilder.ParseStyle(plan.Tactics.Style, _cfg.Match).Clone();
            style.FullbackDuty = plan.Tactics.FullbackDuty == PlayerDuty.Auto ? style.FullbackDuty : plan.Tactics.FullbackDuty; // automático: el del estilo (antes lo borraba)
            style.MidfieldDuty = plan.Tactics.MidfieldDuty == PlayerDuty.Auto ? style.MidfieldDuty : plan.Tactics.MidfieldDuty;
            style.StrikerDuty = plan.Tactics.StrikerDuty == PlayerDuty.Auto ? style.StrikerDuty : plan.Tactics.StrikerDuty;
            ApplyInstructions(style, plan.Instructions);
            return style;
        }

        /// <summary>
        /// Empuje de la hinchada local en un partido (0–1): cuánto se llena la cancha y cuánta gente entra. Una cancha chica repleta también se siente,
        /// pero menos que un estadio grande lleno.
        /// </summary>
        /// <param name="f">Partido entre clubes de la carrera.</param>
        public float HomeSupport(Fixture f)
        {
            if (Neutral(f)) return 0f;
            return MathUtil.Clamp01(ChantScaleOf(f.HomeClubId) * SupportOf(MatchAttendanceCalculator.Compute(AttendanceInputFor(f, ImportanceOf(f), TicketPriceFor(f)), _cfg.Career.Attendance)));
        }

        private float SupportOf(AttendanceResult crowd)
        {
            float size = MathUtil.Clamp01(crowd.Spectators / (float)Math.Max(1, _cfg.Career.FullSupportSpectators));
            return MathUtil.Clamp01(crowd.Ratio * (_cfg.Career.SmallGroundSupport + (1f - _cfg.Career.SmallGroundSupport) * size));
        }

        private int PendingOrNextOpponent(int clubId)
        {
            Fixture f = Data.Fixtures.Where(x => !x.IsPlayed && Involves(x, clubId)).OrderBy(x => x.Date).FirstOrDefault();
            return f == null ? 0 : f.HomeClubId == clubId ? f.AwayClubId : f.HomeClubId;
        }

        // ------------------------------------------------------------------ tablas

        /// <summary>Torneo en juego (el Apertura hasta que termina, después el Clausura).</summary>
        public CompetitionInfo CurrentTournament() => DivisionTournament(UserDivision);

        /// <summary>Tabla del torneo en juego (desempate argentino).</summary>
        public List<Standing> TournamentTable() => Table(f => f.CompetitionId == CurrentTournament().Id);

        /// <summary>Tabla anual: Apertura y Clausura de la temporada en curso sumados.</summary>
        public List<Standing> AnnualTable() => AnnualTable(Data.Season);

        /// <summary>Tabla anual de una temporada (la en curso o una ya jugada).</summary>
        /// <param name="season">Temporada (año).</param>
        public List<Standing> AnnualTable(int season) => AnnualTable(season, UserDivision);

        /// <summary>Tabla anual de una división: Apertura y Clausura sumados (Primera) o el Nacional B (segunda).</summary>
        /// <param name="season">Temporada (año).</param>
        /// <param name="division">1 = Primera, 2 = Nacional B.</param>
        public List<Standing> AnnualTable(int season, int division) =>
            Table(f => f.CompetitionId / 10 == season && (division == 2 ? KindOf(f) == TournamentKind.NacionalB : IsFirstDivisionLeague(f)));

        /// <summary>División del club del usuario, o del último que dirigió si está sin club (1 si no hay divisiones).</summary>
        public int UserDivision => Data.PrimeraSize > 0 && !Data.TournamentOnly ? (HasClub ? Data.Club(Data.UserClubId) : LastClub)?.Division ?? 1 : 1;

        private static TournamentKind KindOf(Fixture f) => (TournamentKind)(f.CompetitionId % 10);

        private static bool IsFirstDivisionLeague(Fixture f) => KindOf(f) == TournamentKind.Apertura || KindOf(f) == TournamentKind.Clausura;

        /// <summary>Partido de una liga (Primera o Nacional B); las copas y los partidos por el ascenso no.</summary>
        private static bool IsLeague(Fixture f) => IsFirstDivisionLeague(f) || KindOf(f) == TournamentKind.NacionalB;

        /// <summary>Clubes de Primera esta temporada (todos si no hay divisiones).</summary>
        private List<int> PrimeraIds() => Data.Clubs.Where(c => c.Division == 1).Select(c => c.Id).ToList();

        /// <summary>Tabla de promedios: puntos por partido de las últimas temporadas (la en curso incluida). Los últimos de esta tabla son los que descienden.</summary>
        public List<AverageRow> AveragesTable()
        {
            AveragesTable averages = BuildAverages();
            return AveragesOrder(averages, Data.Season).Select(id =>
            {
                (int points, int played) = averages.Totals(id, Data.Season);
                return new AverageRow { ClubId = id, Average = averages.Average(id, Data.Season), Points = points, Played = played };
            }).ToList();
        }

        /// <summary>
        /// Clubes de Primera de mejor a peor promedio. A igual promedio queda más abajo el peor ubicado en la tabla anual: el mismo orden vale para la tabla que se ve,
        /// los descensos y la promoción.
        /// </summary>
        private List<int> AveragesOrder(AveragesTable averages, int season)
        {
            List<int> annual = AnnualTable(season, 1).Select(s => s.ClubId).ToList();
            return PrimeraIds().OrderByDescending(id => averages.Average(id, season)).ThenBy(id => annual.Contains(id) ? annual.IndexOf(id) : int.MaxValue).ThenBy(id => id).ToList();
        }

        private List<Standing> Table(Func<Fixture, bool> filter) => Ranked(Data.Fixtures.Where(filter).ToList());

        private List<Standing> Ranked(List<Fixture> all)
        {
            // Los clubes de la tabla son los que juegan esas fechas (en dos divisiones, cada una tiene la suya).
            IEnumerable<int> members = all.SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }).Distinct();
            var table = new LeagueTable(all.Count == 0 ? Data.Clubs.Where(c => c.Division != CupGuestDivision).Select(c => c.Id) : members, LeagueTable.ArgentineOrder);
            foreach (Fixture f in all.Where(f => f.IsPlayed))
            {
                table.Add(f);
            }

            ApplyPenalties(table, all);
            return table.Ranked();
        }

        private AveragesTable BuildAverages()
        {
            // Solo cuentan los puntos en Primera y desde el último ascenso: lo que un club sumó en el Nacional B no lo protege.
            var averages = new AveragesTable(_cfg.Career.AveragesSeasons);
            var cameUp = new HashSet<int>();
            foreach (int season in Data.Competitions.Select(c => c.Season).Distinct().OrderByDescending(s => s).Take(_cfg.Career.AveragesSeasons))
            {
                foreach (Standing s in Table(f => f.CompetitionId / 10 == season && IsFirstDivisionLeague(f)).Where(s => s.Played > 0 && !cameUp.Contains(s.ClubId)))
                {
                    averages.Record(s.ClubId, season, s.Points, s.Played);
                }

                cameUp.UnionWith(Data.Fixtures.Where(f => f.CompetitionId == CompetitionInfo.IdOf(season, TournamentKind.NacionalB)).SelectMany(f => new[] { f.HomeClubId, f.AwayClubId }));
            }

            return averages;
        }

        // ------------------------------------------------------------------ fin de temporada

        /// <summary>El torneo (modo Torneo) ya terminó: no quedan partidos.</summary>
        public bool TournamentOver => Data.TournamentOnly && SeasonFixtures().All(f => f.IsPlayed);

        /// <summary>Campeón del torneo en juego o del último terminado (el primero de la tabla).</summary>
        public int ChampionId() => TournamentTable().First().ClubId;

        private bool _championAnnounced;

        private void FinishTournament()
        {
            if (_championAnnounced || Data.News.Concat(_inbox.Chronological).Any(n => n.Key == "news.champion"))
            {
                return;
            }

            _championAnnounced = true;
            _inbox.Post("news.champion", Data.Club(ChampionId()).Name);
        }

        private void EndSeason()
        {
            CareerConfig cc = _cfg.Career;
            if (HasClub)
            {
                ReviewSeasonWithTheBoard();
            }

            Data.Talks.Clear(); // las negociaciones de renovación no pasan de una temporada a la otra
            Sponsors.OnSeasonEnd(); // se evalúan los desafíos y se cobra el bono o se rescinde antes de cerrar nada (con la tabla y la división de la temporada que termina)
            if (HasClub)
            {
                RecordRecap();
                ArchivePlayerStats();
            }

            if (HasDivisions)
            {
                int division = UserDivision;
                ApplyDivisionChanges();
                AdaptDemandToDivision(division);
            }
            else
            {
                List<int> down = RelegatedNow(out int byAverages);
                for (int i = 0; i < down.Count; i++)
                {
                    Relegate(down[i], i < byAverages);
                }
            }

            AssignContinentalSlots();
            ContinentalSlots next = Continental(Data.Season + 1);
            if (next.Libertadores.Count == 0)
            {
                foreach (Standing s in AnnualTable(Data.Season, 1).Take(cc.CupQualifiers)) // antes de las copas continentales: la copa internacional genérica
                {
                    ClubFinances fin = Data.Finances[s.ClubId];
                    fin.Reputation = Math.Min(MaxReputation, fin.Reputation + ReputationStepForQualifying);
                    _inbox.Post("news.qualified", Data.Club(s.ClubId).Name);
                }
            }
            else
            {
                foreach (int clubId in next.Libertadores.Concat(next.Sudamericana))
                {
                    ClubFinances fin = Data.Finances[clubId];
                    fin.Reputation = Math.Min(MaxReputation, fin.Reputation + (next.Libertadores.Contains(clubId) ? ReputationStepForQualifying : ReputationStepForQualifying / 2));
                }
            }

            AgeOutReserve(); // los que superan la edad de la reserva firman contrato de primera o se van
            ProcessLoansAtSeasonEnd(); // los prestados vuelven (o se compran) antes de los retiros y los contratos
            ExpireBuybacks();
            List<Player> active = Data.Players.Values.Where(p => p.ClubId > 0).ToList(); // los de afuera de la liga no se simulan
            List<Player> retired = _history.SeasonEnd(active, Data.Today, _dayRng.Fork("retiros"), out List<StaffMember> newStaff,
                p => Data.Conditions.TryGetValue(p.Id, out PlayerCondition rc) && rc.RetiringAtEnd); // se retiran los que avisaron al empezar la temporada
            foreach (Player p in retired)
            {
                foreach (StaffMember s in newStaff.Where(s => s.FormerPlayerId == p.Id))
                {
                    // Se queda en su club solo si el puesto está libre (y nunca como DT del club del usuario, que es el usuario); si no, pasa a la bolsa
                    // de técnicos libres. Antes se sumaba siempre y los clubes acumulaban DT (y sueldos) sin límite.
                    bool taken = Data.Staff.Any(x => x.ClubId == p.ClubId && x.Role == s.Role) || (s.Role == StaffRole.Manager && (p.ClubId == Data.UserClubId || (p.ClubId > 0 && VacancyOf(p.ClubId.Value) != null))); // el club sin DT ya está buscando el suyo
                    s.ClubId = taken ? null : p.ClubId;
                    s.WeeklyWage = s.Ability * cc.StaffWagePerAbility;
                    Data.Staff.Add(s);
                }

                p.ClubId = null;
                p.Contract = null;
                Data.Ops.Retired.Add(p.Id);
            }

            ProcessExpiredContracts();
            ReleaseOutsidersWithPreContract();
            CompletePreContracts();

            foreach (Club club in Data.Clubs)
            {
                AddYouthIntake(club, "cantera" + club.Id, 0, ContractEnd(cc.YouthContractYears + 1)); // el contrato corre desde la temporada que viene
            }

            PromoteAiYouth();
            TrimReserves();
            ReleaseSurplusPlayers();
            RefillAiSquads();
            BalanceAiBudgets();
            ForgetSoldAbroad();
            RenewBudget();

            foreach (PlayerCondition c in Data.Conditions.Values)
            {
                c.SeasonMinutes = 0f;
                c.AccumulatedYellows = 0; // la cuenta de amarillas empieza de nuevo con cada temporada; las fechas de sanción se cumplen igual
                c.DevMinutesMark = 0f;
                c.RetiringAtEnd = false;
            }

            Data.SeasonStats.Clear();
            _seasonActions.Clear();
            CloseReserveLeague();
            Data.ReserveStats.Clear();

            _inbox.Post("news.season_end", Data.Season.ToString(CultureInfo.InvariantCulture));
            Data.Season++;
            RefreshOutsiders();
            SeasonCoachChanges();
            StartSeason();
            CompleteAgreedDeals(); // si la temporada nueva arranca con el libro abierto, los que estaban acordados ya se ven en el plantel
        }

        /// <summary>
        /// Los contratos no vencen, así que sin esto los planteles crecerían con cada camada de juveniles. Los clubes de la computadora
        /// sueltan al excedente sobre <see cref="CareerConfig.MaxAiSquadSize"/> (los de menor nivel, sin dejar menos arqueros que
        /// <see cref="CareerConfig.MinAiGoalkeepers"/>); pasan a ser jugadores libres. El club del usuario no se toca.
        /// </summary>
        private void ReleaseSurplusPlayers()
        {
            CareerConfig cc = _cfg.Career;
            foreach (Club club in Data.Clubs.Where(c => c.Id != Data.UserClubId))
            {
                List<Player> squad = FullRoster(club.Id); // la reserva también paga sueldos
                int goalkeepers = squad.Count(p => p.Position == Position.Goalkeeper);
                foreach (Player p in squad.OrderBy(Projection).ThenBy(x => x.Id).ToList())
                {
                    if (squad.Count <= cc.MaxAiSquadSize)
                    {
                        break;
                    }

                    if (AgreedDealOf(p.Id) != null)
                    {
                        continue; // ya tiene un pase acordado: no lo pueden soltar
                    }

                    if (p.Position == Position.Goalkeeper)
                    {
                        if (goalkeepers <= cc.MinAiGoalkeepers)
                        {
                            continue;
                        }

                        goalkeepers--;
                    }

                    p.ClubId = null;
                    p.Contract = null;
                    LeaveReserve(p.Id); // libre: ya no es juvenil de ninguna reserva
                    squad.Remove(p);
                }
            }
        }

        // ------------------------------------------------------------------ ojeadores y mercado

        /// <summary>Manda al ojeador del club a seguir a un jugador ajeno y lo suma a la lista de ojeo; el informe llega en <see cref="CareerConfig.ScoutDays"/> días.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <returns>Falso si el jugador es propio o ya se lo sigue.</returns>
        public bool SendScout(int playerId)
        {
            Player p = PlayerOf(playerId);
            if (p == null || p.ClubId == Data.UserClubId || _scoutAssignments.ContainsKey(playerId))
            {
                return false;
            }

            BringIn(playerId);
            _scoutAssignments[playerId] = _cfg.Career.ScoutDays;
            AddToShortlist(playerId); // lo que se manda a mirar queda en la lista de ojeo, para encontrarlo cuando llega el informe (con la lista llena, el ojeador va igual)
            return true;
        }

        private void WeeklyScouting()
        {
            const int week = 7;
            int ability = StaffAbility(StaffRole.Scout);
            foreach (int playerId in _scoutAssignments.Keys.ToList())
            {
                if (!Data.Players.TryGetValue(playerId, out Player p))
                {
                    _scoutAssignments.Remove(playerId); // se retiró mientras lo miraban
                    continue;
                }

                int days = Math.Min(week, _scoutAssignments[playerId]);
                _scouting.Scout(Data.UserClubId, playerId, days, ability);
                _scoutAssignments[playerId] -= days;
                if (_scoutAssignments[playerId] <= 0)
                {
                    _scoutAssignments.Remove(playerId);
                    _inbox.Post("news.scout_report", FullName(p), Num((int)Math.Round(_scouting.Knowledge(Data.UserClubId, playerId) * 100f)));
                }
            }
        }

        /// <summary>
        /// Oferta del usuario por un jugador de otro club. El precio depende del perfil del que vende, de la importancia del jugador en ese plantel, de su contrato y de si es
        /// el clásico rival. Con «aceptada» queda arreglado con el club (<see cref="AgreementOf"/>) y falta el jugador (<see cref="NegotiateTerms"/>).
        /// </summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="fee">Monto total ofrecido.</param>
        /// <param name="counter">Contraoferta del vendedor (si la hay).</param>
        /// <param name="instalments">Verdadero para pagar una parte al firmar y el resto en cuotas (sale más caro).</param>
        /// <param name="sellOnShare">Parte de una venta futura que se queda el que vende (0 a 1): baja el precio.</param>
        public OfferResponse MakeOffer(int playerId, long fee, out long counter, bool instalments = false, float sellOnShare = 0f)
        {
            counter = 0;
            int parts = instalments ? DealCfg.Instalments : 0;
            if (CheckOffer(playerId, fee, parts) != OfferBlock.None)
            {
                return OfferResponse.Rejected;
            }

            Player p = PlayerOf(playerId);
            var offer = new TransferOffer { PlayerId = playerId, BuyerClubId = Data.UserClubId, SellerClubId = p.ClubId.Value, Fee = fee, Instalments = parts, SellOnShare = sellOnShare };
            long ask = AskingPriceOf(p);
            OfferResponse response = _market.Evaluate(offer, p, instalments ? WithInstalments(ask) : ask, out counter);
            return response == OfferResponse.Accepted ? Agree(offer) : response;
        }

        /// <summary>Por qué una oferta ni siquiera se presenta: ya tiene un pase acordado, jugador propio o más de lo que hay en el presupuesto de fichajes.</summary>
        /// <param name="playerId">Jugador.</param>
        /// <param name="fee">Monto ofrecido.</param>
        /// <param name="instalments">Cuotas posteriores al primer pago (0 = al contado).</param>
        public OfferBlock CheckOffer(int playerId, long fee, int instalments = 0)
        {
            Player p = PlayerOf(playerId);
            if (p == null || !p.ClubId.HasValue || p.ClubId == Data.UserClubId || LoanOf(playerId) != null || RetiresBeforeTheWindow(p))
            {
                return OfferBlock.NotForSale;
            }

            if (AgreedDealOf(playerId) != null)
            {
                return OfferBlock.AlreadyAgreed;
            }

            if (IsBannedFromSigning(Data.UserClubId))
            {
                return OfferBlock.Banned;
            }

            if (WouldBreakForeignQuota(p, Data.UserClubId))
            {
                return OfferBlock.ForeignQuota;
            }

            if (WouldRefuseToCome(p))
            {
                return OfferBlock.NotInterested;
            }

            long now = DueNow(fee, instalments);
            if (now + AgentCommissionOnFee(p, fee) > SpendableOnTransfers(Data.UserClubId)) // con la comisión del representante
            {
                return OfferBlock.OverBudget;
            }

            return instalments > 0 && OwedOnTransfers + fee - now > Data.Finances[Data.UserClubId].Cash * (double)DealCfg.MaxDebtShare ? OfferBlock.TooMuchDebt : OfferBlock.None;
        }

        /// <summary>Lo que un club puede gastar hoy en fichajes: su presupuesto, pero nunca más que la plata que tiene en la caja, menos lo comprometido en pases acordados.</summary>
        /// <param name="clubId">Club.</param>
        public long SpendableOnTransfers(int clubId)
        {
            ClubFinances f = Data.Finances[clubId];
            return Math.Max(0L, Math.Min(f.TransferBudget, f.Cash) - CommittedOnTransfers(clubId));
        }

        /// <summary>El jugador es extranjero: su nacionalidad no es la del campeonato (<see cref="CareerConfig.HomeNationality"/>).</summary>
        /// <param name="p">Jugador.</param>
        public bool IsForeign(Player p) => !string.IsNullOrEmpty(p.Nationality) && !string.Equals(p.Nationality, HomePlayerNationality, StringComparison.OrdinalIgnoreCase);

        private string HomePlayerNationality => CareerCountry switch
        {
            "España" => "ESP", "Inglaterra" => "ENG", "Italia" => "ITA", "Francia" => "FRA", "Alemania" => "GER",
            "Brasil" => "BRA", "Uruguay" => "URU", "Chile" => "CHI", "Colombia" => "COL", "Ecuador" => "ECU",
            "Paraguay" => "PAR", "Perú" => "PER", "Bolivia" => "BOL", "Venezuela" => "VEN", "México" => "MEX",
            _ => _cfg.Career.HomeNationality
        };

        /// <summary>Extranjeros con contrato en un club.</summary>
        /// <param name="clubId">Club.</param>
        public int ForeignCount(int clubId) => Data.Players.Values.Count(p => p.ClubId == clubId && IsForeign(p));

        /// <summary>Máximo de extranjeros con contrato por club.</summary>
        public int MaxForeigners => HasForeignQuota ? _cfg.Career.MaxForeignersPerClub : int.MaxValue;

        /// <summary>Está vigente el cupo de extranjeros de las ligas argentinas del juego.</summary>
        public bool HasForeignQuota => CareerCountry == TeamDefinition.ArgentineLeague;

        /// <summary>Máximo de extranjeros en la planilla de un partido.</summary>
        public int MaxForeignersPerMatch => HasForeignQuota ? _cfg.Career.MaxForeignersPerMatch : int.MaxValue; // el cupo es una regla de la liga argentina

        /// <summary>Fichar a este jugador rompería el cupo de extranjeros del club (ya tiene el máximo, contando los pases acordados, y el jugador no es argentino).</summary>
        /// <param name="p">Jugador que llegaría.</param>
        /// <param name="clubId">Club que lo ficha.</param>
        public bool WouldBreakForeignQuota(Player p, int clubId) => HasForeignQuota && IsForeign(p) && p.ClubId != clubId
            && ForeignCount(clubId) + _agreed.Count(d => d.Offer.BuyerClubId == clubId && Data.Players.TryGetValue(d.Offer.PlayerId, out Player q) && IsForeign(q)) >= _cfg.Career.MaxForeignersPerClub;

        /// <summary>Cantidad de extranjeros entre unos jugadores (para la planilla del partido).</summary>
        /// <param name="ids">Ids de jugadores.</param>
        public int ForeignAmong(IEnumerable<int> ids) => ids.Count(id => Data.Players.TryGetValue(id, out Player p) && IsForeign(p));

        /// <summary>Usa la cláusula de rescisión: el club no puede negarse y queda arreglado con él; falta el jugador (<see cref="NegotiateTerms"/>).</summary>
        /// <param name="playerId">Jugador.</param>
        /// <returns>Falso si no hay cláusula, ya tiene un pase acordado, no quiere venir o no alcanza el presupuesto.</returns>
        public bool PayReleaseClause(int playerId)
        {
            Player p = PlayerOf(playerId);
            long clause = p?.Contract?.ReleaseClause ?? 0;
            if (clause <= 0 || CheckOffer(playerId, clause) != OfferBlock.None)
            {
                return false;
            }

            Agree(new TransferOffer { PlayerId = playerId, BuyerClubId = Data.UserClubId, SellerClubId = p.ClubId.Value, Fee = clause });
            return true;
        }

        private void Transfer(TransferOffer offer, TransferLogKind kind = TransferLogKind.Sale)
        {
            Player p = Data.Players[offer.PlayerId];
            Settle(offer, p);
            if (offer.BuyerClubId == Data.UserClubId)
            {
                PayAgent(p, AgentCommissionOnFee(p, offer.Fee)); // el representante cobra aparte, de la caja
            }

            LogTransfer(kind, p, offer.SellerClubId, offer.BuyerClubId, offer.Fee);
            LeavesClub(p, offer.SellerClubId);
            p.ClubId = offer.BuyerClubId;
            LeaveReserve(p.Id); // en el club nuevo no es juvenil de su reserva
            p.JoinedOn = Data.Today;
            p.ShirtNumber = 0;
            FixShirtNumbers(Data, offer.BuyerClubId);
            if (offer.BuyerClubId == Data.UserClubId)
            {
                Data.Signings.Add(new SigningRecord { PlayerId = p.Id, Name = FullName(p), Fee = offer.Fee, Date = Data.Today });
            }
            if (p.Contract != null)
            {
                p.Contract.ReleaseClause = (long)(offer.Fee * (double)_cfg.Career.ReleaseClauseFactor);
            }

            _bus.Publish(new TransferCompleted { PlayerId = p.Id, BuyerClubId = offer.BuyerClubId, SellerClubId = offer.SellerClubId, Fee = offer.Fee });
        }

        // ------------------------------------------------------------------ club

        /// <summary>Plantel de primera de un club (sin los juveniles de la reserva).</summary>
        public List<Player> Squad(int clubId) => Data.Players.Values.Where(p => p.ClubId == clubId && !IsInReserve(p.Id)).OrderBy(p => p.Id).ToList();

        /// <summary>Perfil de mercado de un club (comprador, vendedor de juveniles o defensivo), fijo por club.</summary>
        public static ClubProfile ProfileOf(int clubId) => (ClubProfile)(Math.Abs(clubId) % Enum.GetValues(typeof(ClubProfile)).Length);

        /// <summary>Clásico entre dos clubes.</summary>
        public RivalryLevel RivalryBetween(int a, int b) =>
            Data.Rivalries.Find(r => (r.ClubA == a && r.ClubB == b) || (r.ClubA == b && r.ClubB == a))?.Level ?? RivalryLevel.None;

        private const string YouthNextIdKey = "youth_next_id";

        /// <summary>Copia en <see cref="Data"/> el estado de los sistemas que viven en memoria (buzón, ojeadores, historia).</summary>
        public void SyncData()
        {
            SyncPending();
            Data.Ops.Blobs[YouthNextIdKey] = _youth.NextId.ToString(CultureInfo.InvariantCulture);
            SyncElite();
            Data.News.Clear();
            Data.News.AddRange(_inbox.Chronological);
            Data.Scouting.Clear();
            Data.Scouting.AddRange(_scouting.Entries);
            Data.Records.Clear();
            Data.Records.AddRange(_history.Records);
            Data.CareerGoals.Clear();
            foreach (KeyValuePair<int, int> g in _history.AllCareerGoals)
            {
                Data.CareerGoals[g.Key] = g.Value;
            }

            Data.HallOfFame.Clear();
            Data.HallOfFame.AddRange(_history.HallOfFame);
            foreach (Club club in Data.Clubs)
            {
                club.TransferBudget = Data.Finances[club.Id].TransferBudget;
                club.WageBudget = Data.Finances[club.Id].WeeklyWageBudget;
            }
        }

        private const string EliteKey = "elite_points";

        /// <summary>Guarda los puntos de élite de las figuras (<see cref="AttributeSet.Elite"/>): «jugador:puntos» separados por comas.</summary>
        private void SyncElite()
        {
            string text = string.Join(",", Data.Players.Values.Where(p => p.Attributes.Elite > 0).OrderBy(p => p.Id).Select(p => Num(p.Id) + ":" + Num(p.Attributes.Elite)));
            if (text.Length > 0)
            {
                Data.Ops.Blobs[EliteKey] = text;
            }
            else
            {
                Data.Ops.Blobs.Remove(EliteKey);
            }
        }

        private void RestoreElite()
        {
            if (!Data.Ops.Blobs.TryGetValue(EliteKey, out string text))
            {
                return;
            }

            foreach (string item in text.Split(','))
            {
                int colon = item.IndexOf(':');
                if (colon > 0 && int.TryParse(item.Substring(0, colon), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id)
                    && int.TryParse(item.Substring(colon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int points)
                    && Data.Players.TryGetValue(id, out Player p))
                {
                    p.Attributes.Elite = points;
                }
            }
        }

        // ------------------------------------------------------------------ auxiliares

        private void OnMonthClosed(MonthClosed e)
        {
            MonthlyClubReview(e.Date);
            if (!HasClub)
            {
                return;
            }

            _dressing.MonthlyReview(Data.UserClubId, Squad(Data.UserClubId), SquadConditions(Data.UserClubId), e.Date);
            DressingMonth();
        }

        private Dictionary<int, PlayerCondition> SquadConditions(int clubId) =>
            Data.Players.Values.Where(p => p.ClubId == clubId).ToDictionary(p => p.Id, p => Data.Conditions[p.Id]);

        private IEnumerable<Fixture> SeasonFixtures() => Data.Fixtures.Where(f => f.CompetitionId / 10 == Data.Season);

        private Fixture TodaysUserFixture() =>
            Data.Fixtures.FirstOrDefault(f => f.Date == Data.Today && !f.IsPlayed && Involves(f, Data.UserClubId));

        private static bool Involves(Fixture f, int clubId) => f.HomeClubId == clubId || f.AwayClubId == clubId;

        private int? ClubOfPlayer(int playerId) => Data.Players.TryGetValue(playerId, out Player p) ? p.ClubId : null;

        private IRandom DayRandom() => new SeededRandom(Mix(Data.Today.Ticks / TimeSpan.TicksPerDay));

        private ulong Mix(long value) => HashUtil.SplitMix64Mix((ulong)(uint)Data.Seed << 32 ^ (ulong)value);

        private static string FullName(Player p) => (p.FirstName + " " + p.LastName).Trim();

        private static string Num(long value) => value.ToString(CultureInfo.InvariantCulture);
    }
}
