using Football.Core.Data;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.MatchCore;
using Football.Core.MatchSim;

namespace Football.Core.Career
{
    // Cupos de Argentina en la Copa Libertadores y la Sudamericana (etapa 1: clasificaciones; los grupos y cruces llegan en la etapa 2).
    // Se guardan como texto en OperationsState.Blobs ("continental.<temporada>") y viajan por los dos formatos de guardado.
    public sealed partial class CareerSession
    {
        private const string ContinentalKeyPrefix = "continental.";

        /// <summary>Clasificados de una temporada a las copas continentales (listas vacías si todavía no se repartieron o la temporada es anterior a las copas).</summary>
        /// <param name="season">Temporada en que se juegan las copas.</param>
        public ContinentalSlots Continental(int season) =>
            ContinentalQualification.Decode(season, Data.Ops.Blobs.TryGetValue(ContinentalKeyPrefix + season.ToString(CultureInfo.InvariantCulture), out string text) ? text : string.Empty);

        /// <summary>Copa continental del club del usuario en una temporada: 1 = Libertadores, 2 = Sudamericana, 0 = ninguna.</summary>
        /// <param name="season">Temporada.</param>
        public int UserContinentalCup(int season) => Continental(season).CupOf(Data.UserClubId);

        /// <summary>
        /// Primera temporada: sin resultados anteriores en el juego, los cupos salen del orden de la tabla anual previa (la fuerza de cada club en el
        /// archivo de datos), que es una estimación nuestra y no la lista oficial.
        /// </summary>
        /// <param name="previousAnnualOrder">Clubes de Primera de mejor a peor según la tabla anual previa.</param>
        private void SeedContinental(IReadOnlyList<int> previousAnnualOrder)
        {
            ContinentalConfig cfg = _cfg.Career.Continental;
            if (Data.Season >= cfg.FirstSeason && !Data.TournamentOnly && !Data.Ops.Blobs.ContainsKey(ContinentalKeyPrefix + Data.Season.ToString(CultureInfo.InvariantCulture)))
            {
                StoreContinental(ContinentalQualification.Compute(Data.Season, cfg, previousAnnualOrder, new int[0]), false);
            }
        }

        /// <summary>Al cerrar la temporada reparte los cupos de la siguiente: campeones del Apertura, del Clausura y de la Copa, y la tabla anual.</summary>
        private void AssignContinentalSlots()
        {
            ContinentalConfig cfg = _cfg.Career.Continental;
            int next = Data.Season + 1;
            if (next < cfg.FirstSeason || Data.TournamentOnly)
            {
                return;
            }

            List<int> annual = AnnualTable(Data.Season, 1).Select(s => s.ClubId).ToList();
            int cupChampion = ChampionOf(Data.Season, TournamentKind.Cup);
            StoreContinental(ContinentalQualification.Compute(next, cfg, annual,
                new[] { ChampionOf(Data.Season, TournamentKind.Apertura), ChampionOf(Data.Season, TournamentKind.Clausura), cupChampion },
                extraEligibleChampion: CareerCountry == TeamDefinition.ArgentineLeague ? cupChampion : 0), true);
        }

        private void StoreContinental(ContinentalSlots slots, bool announce)
        {
            Data.Ops.Blobs[ContinentalKeyPrefix + slots.Season.ToString(CultureInfo.InvariantCulture)] = ContinentalQualification.Encode(slots);
            if (!announce)
            {
                return;
            }

            string year = slots.Season.ToString(CultureInfo.InvariantCulture);
            foreach (int id in slots.Libertadores)
            {
                _inbox.Post(id == Data.UserClubId ? "news.user_libertadores" : "news.libertadores", Data.Club(id).Name, year);
            }

            _inbox.Post(slots.Sudamericana.Contains(Data.UserClubId) ? "news.user_sudamericana" : "news.sudamericana",
                string.Join(", ", slots.Sudamericana.Select(id => Data.Club(id).Name)), year);
        }

        private readonly List<ContinentalCup> _cups = new List<ContinentalCup>();
        private const string CupKeyPrefix = "cup";

        /// <summary>Copas continentales de la temporada en curso (vacío si no hay o la temporada es anterior a 2027).</summary>
        public IReadOnlyList<ContinentalCup> ContinentalCups => _cups;

        /// <summary>Nombre de una copa.</summary>
        /// <param name="kind">Copa.</param>
        public static string ContinentalName(ContinentalKind kind) => kind == ContinentalKind.Libertadores ? "Copa Libertadores" : "Copa Sudamericana";

        /// <summary>Todas las copas terminaron (o no hay): la temporada puede cerrarse.</summary>
        private bool ContinentalFinished() => _cups.All(c => c.Finished);

        /// <summary>Fuerza de un club del juego en la escala de las copas: media de sus 14 mejores jugadores.</summary>
        private float ContinentalStrength(int clubId)
        {
            List<float> ratings = Squad(clubId).Select(p => RosterFactory.DisplayRating(p.Attributes, p.Position)).OrderByDescending(r => r).Take(14).ToList(); // la misma escala que la fuerza de los extranjeros
            return ratings.Count == 0 ? 55f : ratings.Average();
        }

        private IReadOnlyList<TeamDefinition> _foreignTeams = Array.Empty<TeamDefinition>();

        /// <summary>
        /// Clubes de otras ligas con plantel real (importados de un Excel): reemplazan a los equipos genéricos de relleno de igual nombre y se suman a los de su
        /// copa. No se guardan en la partida; al cargarla se vuelven a dar, y las copas ya sorteadas conservan sus participantes.
        /// </summary>
        /// <param name="teams">Clubes de otras ligas (los que no lo son se ignoran).</param>
        public void SetForeignTeams(IEnumerable<TeamDefinition> teams) => _foreignTeams = (teams ?? Enumerable.Empty<TeamDefinition>()).Where(t => t != null && t.IsForeign && t.Players != null && t.Players.Length >= TeamBuilder.MinPlayers).ToArray();

        /// <summary>El plantel de hoy de un club de otra liga: sin los que se vendieron y con los años que pasaron.</summary>
        private TeamDefinition TeamToday(TeamDefinition t) => _outside == null ? t : _outside.TeamIn(t, Data.Season);

        /// <summary>Fuerza de un club de otra liga en la escala de las copas: media de sus 14 mejores jugadores.</summary>
        private float ForeignStrength(TeamDefinition t) => (float)TeamToday(t).Players.OrderByDescending(p => p.Rating).Take(14).Average(p => p.Rating);

        /// <summary>
        /// Participantes de otras ligas de una copa: primero los clasificados con plantel real, después los genéricos de la configuración (sin repetir nombre) y, si aun
        /// así faltan, los más fuertes que se quedaron afuera de las ligas que dan cupos.
        /// </summary>
        private IEnumerable<ContinentalTeam> ForeignPool(ContinentalConfig cfg, int cup)
        {
            ContinentalTeam Entry(TeamDefinition t) => new ContinentalTeam { Name = t.Name, Country = t.League.Trim(), Strength = ForeignStrength(t) };
            var real = _foreignTeams.Where(t => WorldCupIndex(t) == cup).Select(Entry).ToList();
            var taken = new HashSet<string>(_foreignTeams.Select(t => t.Name), StringComparer.OrdinalIgnoreCase);
            IEnumerable<ForeignClub> generic = cfg.Clubs.Where(c => c.Cup == cup && !taken.Contains(c.Name)).Concat(cfg.Clubs.Where(c => c.Cup != cup && !taken.Contains(c.Name)).OrderByDescending(c => c.Strength));
            IEnumerable<ContinentalTeam> spare = _foreignTeams.Where(t => WorldCupIndex(t) < 0 && GivesCupSpots(t) && !_cups.Any(c => c.Teams.Any(x => x.Name == t.Name)))
                .Select(Entry).OrderByDescending(t => t.Strength);
            return real.Concat(generic.Select(c => new ContinentalTeam { Name = c.Name, Country = c.Country, Strength = c.Strength })).Concat(spare);
        }

        /// <summary>Arma las dos copas de la temporada: clasificados argentinos más extranjeros hasta 32, sorteo de grupos y fechas.</summary>
        private void StartContinentalCups()
        {
            _cups.Clear();
            ContinentalConfig cfg = _cfg.Career.Continental;
            if (Data.Season < cfg.FirstSeason || Data.TournamentOnly || AbroadRules != null)
            {
                return;
            }

            FinishWorldQualifiers();
            ContinentalSlots slots = Continental(Data.Season);
            DateTime start = new DateTime(Data.Season, _cfg.Career.SeasonStartMonth, _cfg.Career.SeasonStartDay);
            for (int k = 0; k < 2; k++)
            {
                List<int> argentine = k == 0 ? slots.Libertadores : slots.Sudamericana;
                if (argentine.Count == 0)
                {
                    continue;
                }

                var teams = argentine.Select(id => new ContinentalTeam { Name = Data.Club(id).Name, Country = "Argentina", Strength = ContinentalStrength(id), ClubId = id }).ToList();
                // Los de esta copa primero; si faltan (menos de seis argentinos), se completa con los más fuertes de la otra.
                teams.AddRange(ForeignPool(cfg, k).Take(32 - teams.Count));

                var cup = new ContinentalCup((ContinentalKind)k, Data.Season, teams, start, cfg.Rules, new SeededRandom(Mix(Data.Season * 31L + k)));
                _cups.Add(cup);
                RegisterForeignClubs();
                int mine = cup.TeamOfClub(Data.UserClubId);
                if (mine >= 0)
                {
                    int group = cup.Groups.FindIndex(g => g.Contains(mine));
                    string rivals = string.Join(", ", cup.Groups[group].Where(t => t != mine).Select(t => cup.Teams[t].Name));
                    _inbox.Post("news.cont_draw", Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind), ((char)('A' + group)).ToString(), rivals);
                }
            }
        }

        /// <summary>
        /// Juega los partidos de hoy de las copas por la fuerza de los equipos, menos el del usuario (lo juega la persona: queda pendiente, ver
        /// <see cref="ContinentalFixtureToday"/>) salvo que ese día tenga liga o copa nacional, que tienen prioridad y entonces se simula.
        /// </summary>
        private void TickContinental()
        {
            foreach (ContinentalCup cup in _cups.Where(c => !c.Finished).ToList())
            {
                List<ContinentalMatch> today = cup.MatchesOn(Data.Today);
                if (today.Count == 0)
                {
                    continue;
                }

                Common.IRandom rng = _dayRng.Fork("continental" + (int)cup.Kind);
                int mine = cup.TeamOfClub(Data.UserClubId);
                ContinentalStage before = cup.Stage;
                bool wasIn = mine >= 0 && cup.Alive().Contains(mine);
                bool userBusy = TodaysUserFixture() != null;
                foreach (ContinentalMatch m in today)
                {
                    bool userMatch = mine >= 0 && (m.Home == mine || m.Away == mine);
                    if (userMatch && !userBusy)
                    {
                        continue; // lo juega la persona
                    }

                    cup.Simulate(m, rng, m.Stage == ContinentalStage.Final ? 0f : AltitudeEdge(ClubIdOf(cup, m.Home), ClubIdOf(cup, m.Away)));
                    if (userMatch)
                    {
                        AnnounceContinentalResult(cup, m);
                        PayMatchPrize(cup, m, mine);
                    }
                }

                cup.Advance();
                AfterContinentalAdvance(cup, mine, wasIn, before);
            }
        }

        private void AfterContinentalAdvance(ContinentalCup cup, int mine, bool wasIn, ContinentalStage before)
        {
            if (cup.Stage != before)
            {
                AnnounceContinentalProgress(cup, mine, wasIn);
            }

            if (!cup.Finished)
            {
                return;
            }

            ContinentalTeam champion = cup.Teams[cup.Champion];
            if (champion.ClubId == Data.UserClubId)
            {
                _inbox.Post("news.user_cont_champion", ContinentalName(cup.Kind));
                PayContinentalPrize(cup, _cfg.Career.Continental.Rules.ChampionUsd);
            }
            else
            {
                _inbox.Post("news.cont_champion", champion.Name, ContinentalName(cup.Kind));
                if (mine >= 0 && wasIn)
                {
                    _inbox.Post("news.cont_runner_up", Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind));
                }
            }

            if (champion.ClubId >= 0)
            {
                RaiseReputation(champion.ClubId, _cfg.Career.Continental.Rules.ReputationChampion);
            }
        }

        private void AnnounceContinentalResult(ContinentalCup cup, ContinentalMatch m)
        {
            bool shootout = m.HomePenalties + m.AwayPenalties > 0;
            _inbox.Post("news.cont." + m.Stage.ToString().ToLowerInvariant(), ContinentalName(cup.Kind), cup.Teams[m.Home].Name,
                m.HomeGoals.ToString(Inv) + (shootout ? " (" + m.HomePenalties.ToString(Inv) + ")" : string.Empty),
                m.AwayGoals.ToString(Inv) + (shootout ? " (" + m.AwayPenalties.ToString(Inv) + ")" : string.Empty), cup.Teams[m.Away].Name);
        }

        private void AnnounceContinentalProgress(ContinentalCup cup, int mine, bool wasIn)
        {
            ContinentalRules rules = _cfg.Career.Continental.Rules;
            foreach (int team in cup.Alive().Where(t => cup.Teams[t].ClubId >= 0))
            {
                RaiseReputation(cup.Teams[team].ClubId, rules.ReputationPerRound);
            }

            if (mine < 0 || !wasIn)
            {
                return;
            }

            if (cup.Alive().Contains(mine))
            {
                _inbox.Post("news.cont_advance." + cup.Stage.ToString().ToLowerInvariant(), Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind));
                int index = (int)cup.Stage - 1;
                if (index >= 0 && index < rules.RoundUsd.Length)
                {
                    PayContinentalPrize(cup, rules.RoundUsd[index]);
                }
            }
            else
            {
                _inbox.Post("news.cont_out", Data.Club(Data.UserClubId).Name, ContinentalName(cup.Kind));
            }
        }

        // ------------------------------------------------------------------ consultas para la pantalla

        /// <summary>Copa continental en la que juega el club del usuario esta temporada (null si no juega ninguna).</summary>
        public ContinentalCup UserCup() => _cups.FirstOrDefault(c => c.TeamOfClub(Data.UserClubId) >= 0);

        /// <summary>Partidos de la copa del club del usuario, por fecha.</summary>
        /// <param name="cup">Copa.</param>
        public List<ContinentalMatch> UserCupMatches(ContinentalCup cup) => cup.MatchesOf(cup.TeamOfClub(Data.UserClubId)).OrderBy(m => m.Date).ToList();

        // ------------------------------------------------------------------ partido del usuario

        private ContinentalCup _pendingCup;
        private ContinentalMatch _pendingMatch;

        /// <summary>Identificador (negativo) con que un equipo extranjero de una copa aparece como club en los partidos del usuario.</summary>
        private static int ForeignClubId(ContinentalKind kind, int team) => -(1 + (int)kind * 100 + team);

        private int ClubIdOf(ContinentalCup cup, int team) => cup.Teams[team].ClubId >= 0 ? cup.Teams[team].ClubId : ForeignClubId(cup.Kind, team);

        /// <summary>Da de alta como clubes (solo para mostrar su nombre) los rivales extranjeros de las copas en juego.</summary>
        private void RegisterForeignClubs()
        {
            foreach (int id in Data.ForeignClubs.Keys.Where(id => !OutsideMarket.IsOutsideClub(id)).ToList())
            {
                Data.ForeignClubs.Remove(id);
            }

            foreach (ContinentalCup cup in _cups)
            {
                for (int i = 0; i < cup.Teams.Count; i++)
                {
                    if (cup.Teams[i].ClubId < 0)
                    {
                        string name = cup.Teams[i].Name;
                        Data.ForeignClubs[ForeignClubId(cup.Kind, i)] = new Club
                        {
                            Id = ForeignClubId(cup.Kind, i), Name = name, ShortName = name.Replace(" ", string.Empty).ToUpperInvariant().Substring(0, Math.Min(3, name.Replace(" ", string.Empty).Length)),
                            Country = cup.Teams[i].Country
                        };
                    }
                }
            }
        }

        /// <summary>El partido es de una copa continental (partido «virtual» del usuario, que no está en el calendario de las ligas).</summary>
        /// <param name="f">Partido.</param>
        public bool IsContinental(Fixture f) => f != null && f.Id < 0 && !IsPreSeason(f);

        /// <summary>El partido de hoy es de una copa continental.</summary>
        public bool PendingIsContinental => _pendingMatch != null;

        /// <summary>El partido de hoy define una eliminatoria (copa nacional, fase final, vuelta o final continental, torneo de verano): si queda igualado va a la prórroga y a los penales.</summary>
        public bool PendingKnockout =>
            PendingUserFixture != null && (_pendingPre != null ? NeedsWinner(_pendingPre) : _pendingMatch != null ? ContinentalCup.IsDecider(_pendingMatch) : IsCup(PendingUserFixture));

        /// <summary>Goles de ventaja del usuario de los partidos anteriores de la serie (la ida), para el global de la vuelta.</summary>
        public int PendingAggregateLead
        {
            get
            {
                if (_pendingMatch == null)
                {
                    return 0;
                }

                int lead = _pendingCup.HomeLead(_pendingMatch);
                return _pendingMatch.Home == _pendingCup.TeamOfClub(Data.UserClubId) ? lead : -lead;
            }
        }

        /// <summary>Título de un partido de la copa continental en curso («Copa Libertadores · fase de grupos · fecha 3»).</summary>
        /// <param name="f">Partido virtual.</param>
        public string ContinentalTitle(Fixture f)
        {
            if (!IsContinental(f)) return string.Empty;
            foreach (ContinentalCup cup in _cups)
            {
                ContinentalMatch match = cup.Matches.FirstOrDefault(m => ContinentalId(cup, m) == f.Id && m.Date == f.Date);
                if (match != null)
                {
                    return ContinentalName(cup.Kind) + "|" + match.Stage.ToString().ToLowerInvariant() + "|" + match.Leg.ToString(Inv);
                }
            }

            return string.Empty;
        }

        private Fixture ContinentalFixtureToday()
        {
            _pendingCup = null;
            _pendingMatch = null;
            foreach (ContinentalCup cup in _cups.Where(c => !c.Finished))
            {
                int mine = cup.TeamOfClub(Data.UserClubId);
                ContinentalMatch m = mine < 0 ? null : cup.MatchesOn(Data.Today).FirstOrDefault(x => x.Home == mine || x.Away == mine);
                if (m != null)
                {
                    _pendingCup = cup;
                    _pendingMatch = m;
                    return FixtureOf(cup, m);
                }
            }

            return null;
        }

        private static int ContinentalId(ContinentalCup cup, ContinentalMatch m) => -(m.Id + (int)cup.Kind * 1000);

        private Fixture FixtureOf(ContinentalCup cup, ContinentalMatch m) => new Fixture
        {
            Id = ContinentalId(cup, m), CompetitionId = 0, Round = m.Leg, Date = m.Date,
            HomeClubId = ClubIdOf(cup, m.Home), AwayClubId = ClubIdOf(cup, m.Away),
            HomeGoals = m.Played ? m.HomeGoals : (int?)null, AwayGoals = m.Played ? m.AwayGoals : (int?)null,
            HomePenalties = m.Played && m.HomePenalties + m.AwayPenalties > 0 ? m.HomePenalties : (int?)null,
            AwayPenalties = m.Played && m.HomePenalties + m.AwayPenalties > 0 ? m.AwayPenalties : (int?)null
        };

        /// <summary>Equipo extranjero con plantel de relleno: jugadores genéricos de la fuerza del club (identificadores negativos, para no chocar con los reales).</summary>
        private MatchTeamSetup ForeignSetup(ContinentalCup cup, int team)
        {
            ContinentalTeam t = cup.Teams[team];
            var rng = new SeededRandom(Mix(Data.Season * 997L + (int)cup.Kind * 101 + team));
            int baseId = -(10000 + ((int)cup.Kind * 100 + team) * 100);
            TeamDefinition real = _foreignTeams.FirstOrDefault(d => string.Equals(d.Name, t.Name, StringComparison.OrdinalIgnoreCase));
            if (real != null)
            {
                return RealForeignSetup(TeamToday(real), rng, baseId);
            }

            return GenericSetup(t.Name, t.Strength, rng, baseId);
        }

        /// <summary>Equipo de relleno para un club sin plantel en los datos: jugadores genéricos de su nivel, con identificadores negativos.</summary>
        private MatchTeamSetup GenericSetup(string name, float strength, Common.IRandom rng, int baseId)
        {
            ClubIdentity identity = ForeignIdentity(name);
            MatchTeamSetup setup = RosterFactory.CreateTeam(rng, name, strength, TeamBuilder.ParseFormation(identity.Formation), StyleOf(identity));
            ApplySetPieces(setup, identity.SetPieces);
            for (int i = 0; i < setup.Players.Length; i++)
            {
                setup.Players[i].Id = baseId - i;
            }

            Position[] benchRoles = { Position.Goalkeeper, Position.CenterBack, Position.CenterBack, Position.CentralMidfielder, Position.CentralMidfielder, Position.Striker, Position.Striker };
            setup.Bench = new PlayerMatchView[benchRoles.Length];
            for (int i = 0; i < benchRoles.Length; i++)
            {
                var view = new PlayerMatchView { Id = baseId - setup.Players.Length - i, Name = name + " S" + (i + 1), Number = setup.Players.Length + 1 + i, Role = benchRoles[i] };
                RosterFactory.FillAttributes(rng, strength - 3f, benchRoles[i], view.Attributes);
                setup.Bench[i] = view;
            }

            return setup;
        }

        /// <summary>Equipo extranjero con su plantel real: once y banco elegidos como en un amistoso, con identificadores negativos para no chocar con los del juego.</summary>
        private MatchTeamSetup RealForeignSetup(TeamDefinition def, Common.IRandom rng, int baseId)
        {
            MatchTeamSetup setup = TeamBuilder.Build(def, _cfg.Match, rng);
            ApplySetPieces(setup, ForeignIdentity(def.Name).SetPieces);
            int next = baseId;
            foreach (PlayerMatchView p in setup.Players)
            {
                p.Id = next--;
            }

            foreach (PlayerMatchView p in setup.Bench ?? Array.Empty<PlayerMatchView>())
            {
                p.Id = next--;
            }

            return setup;
        }

        private void PrepareContinentalMatch(out MatchTeamSetup home, out MatchTeamSetup away)
        {
            int mine = _pendingCup.TeamOfClub(Data.UserClubId);
            bool userHome = _pendingMatch.Home == mine;
            MatchTeamSetup user = Setup(Data.UserClubId, userHome);
            user.Rivalry = RivalryLevel.None;
            MatchTeamSetup foreign = AtMost(ForeignSetup(_pendingCup, userHome ? _pendingMatch.Away : _pendingMatch.Home), LeagueEnergyOn(Data.Today, true)); // los demás países también vuelven del receso
            home = userHome ? user : foreign;
            away = userHome ? foreign : user;
            home.HomeSupport = _pendingMatch.Stage == ContinentalStage.Final ? 0f : _cfg.Career.ContinentalHomeSupport;
            ApplyTrip(PendingUserFixture, home, away);
        }

        /// <summary>
        /// Cierra el partido continental del usuario (jugado en 3D con <paramref name="report"/> o simulado si es null): resultado, prórroga y penales si hace falta,
        /// efecto en el plantel del usuario, premios, avisos y la fase que sigue.
        /// </summary>
        private MatchReport FinishContinental(MatchReport report)
        {
            ContinentalCup cup = _pendingCup;
            ContinentalMatch m = _pendingMatch;
            Fixture f = PendingUserFixture;
            int mine = cup.TeamOfClub(Data.UserClubId);
            bool userHome = m.Home == mine;
            Common.IRandom rng = _dayRng.Fork("cont" + f.Id);
            if (report == null)
            {
                EnsurePlayableSquad();
                PrepareContinentalMatch(out MatchTeamSetup home, out MatchTeamSetup away);
                report = QuickMatchSimulator.Play(home, away, rng, _cfg.Sim, _cfg.Report, ForecastOf(f).Weather, ConditionsOf(f));
                if (cup.TieStillOpen(m, report.HomeGoals, report.AwayGoals))
                {
                    SimulateExtraTime(f, report); // global igualado: prórroga de dos tiempos de 15 minutos
                }
            }

            bool wasIn = cup.Alive().Contains(mine);
            ContinentalStage before = cup.Stage;
            cup.Record(m, report.HomeGoals, report.AwayGoals);
            if (report.Shootout != null)
            {
                m.HomePenalties = report.Shootout.HomeGoals;
                m.AwayPenalties = report.Shootout.AwayGoals;
                LastShootout = report.Shootout;
                LastShootoutFixtureId = f.Id;
                LastShootoutHomeClubId = f.HomeClubId;
                LastShootoutAwayClubId = f.AwayClubId;
            }
            else
            {
                cup.ResolvePenalties(m, rng);
            }

            int side = userHome ? 0 : 1;
            Dictionary<int, PlayerCondition> squadConditions = SquadConditions(Data.UserClubId);
            _applier.Apply(report, side, squadConditions, Data.Facilities[Data.UserClubId][FacilityKind.Medical].Level, _dayRng.Fork("a" + f.Id));
            _dressing.RecordMatch(report.Teams[side]);
            Data.Ops.SeasonRedCards += report.Teams[side].Players.Sum(pl => pl.Stats.Reds);
            AddSeasonStats(report);
            _history.RecordGoals(report, Data.Season, Data.Players.ContainsKey);
            if (report.ExtraTime)
            {
                Data.Ops.ExtraTimeFixtures.Add(f.Id);
            }

            AfterMatchday(f, report);
            AnnounceContinentalResult(cup, m);
            PayMatchPrize(cup, m, mine);
            PendingUserFixture = null;
            _pendingCup = null;
            _pendingMatch = null;
            cup.Advance();
            AfterContinentalAdvance(cup, mine, wasIn, before);
            return report;
        }

        private void PayMatchPrize(ContinentalCup cup, ContinentalMatch m, int mine)
        {
            ContinentalRules rules = _cfg.Career.Continental.Rules;
            if (m.Stage != ContinentalStage.Group)
            {
                return;
            }

            long usd = m.Leg == 1 ? rules.StartFeeUsd : 0L;
            int mineGoals = m.Home == mine ? m.HomeGoals : m.AwayGoals, theirs = m.Home == mine ? m.AwayGoals : m.HomeGoals;
            usd += mineGoals > theirs ? rules.GroupWinUsd : mineGoals == theirs ? rules.GroupDrawUsd : 0L;
            PayContinentalPrize(cup, usd);
        }

        private void PayContinentalPrize(ContinentalCup cup, long usd)
        {
            if (usd <= 0)
            {
                return;
            }

            double factor = cup.Kind == ContinentalKind.Sudamericana ? _cfg.Career.Continental.Rules.SudamericanaPrizeFactor : 1.0;
            long amount = (long)(usd * factor * _cfg.Career.PesosPerDollar);
            Data.Finances[Data.UserClubId].Record(Data.Today, FinanceCategory.Prizes, amount);
        }

        private void RaiseReputation(int clubId, int amount)
        {
            if (amount > 0 && Data.Finances.TryGetValue(clubId, out ClubFinances fin))
            {
                fin.Reputation = Math.Min(MaxReputation, fin.Reputation + amount);
            }
        }

        private void SyncContinental()
        {
            for (int k = 0; k < 2; k++)
            {
                ContinentalCup cup = _cups.Find(c => (int)c.Kind == k);
                if (cup != null)
                {
                    Data.Ops.Blobs[CupKeyPrefix + k.ToString(Inv)] = cup.Encode();
                }
                else
                {
                    Data.Ops.Blobs.Remove(CupKeyPrefix + k.ToString(Inv));
                }
            }
        }

        private void RestoreContinental()
        {
            _cups.Clear();
            for (int k = 0; k < 2; k++)
            {
                if (Data.Ops.Blobs.TryGetValue(CupKeyPrefix + k.ToString(Inv), out string text))
                {
                    ContinentalCup cup = ContinentalCup.Decode(text, _cfg.Career.Continental.Rules);
                    if (cup != null)
                    {
                        _cups.Add(cup);
                    }
                }
            }

            RegisterForeignClubs();
        }
    }
}
