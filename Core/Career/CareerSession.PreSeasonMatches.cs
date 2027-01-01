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
    // Partidos de la pretemporada: invitaciones a torneos cortos (cada una con sus rivales y un premio que depende de ellos) y amistosos contra cualquier club.
    // No cuentan para nada oficial: ni tabla, ni estadísticas, ni tarjetas. Dejan plata, ritmo, química y cansancio. El partido de la persona es «virtual», como
    // los de las copas continentales, con su propio rango de identificadores. Se guarda en OperationsState.Blobs: "pre.cups" y "pre.matches".
    public sealed partial class CareerSession
    {
        private const string PreCupsKey = "pre.cups", PreMatchesKey = "pre.matches";
        private const int PreCupFields = 14, PreMatchFields = 13, PreIdsPerSeason = 100, PreFixtureBase = 1_000_000, PreRivalPlayerId = -60_000;
        private readonly List<PreSeasonCup> _preCups = new List<PreSeasonCup>();
        private readonly List<PreSeasonMatch> _preMatches = new List<PreSeasonMatch>();
        private PreSeasonMatch _pendingPre;
        private DateTime _invitedOn;

        /// <summary>El partido es de pretemporada: amistoso o de un torneo de verano.</summary>
        /// <param name="f">Partido.</param>
        public static bool IsPreSeason(Fixture f) => f != null && IsPreSeason(f.Id);

        /// <summary>El partido de hoy es de pretemporada.</summary>
        public bool PendingIsPreSeason => _pendingPre != null;

        /// <summary>Partido de pretemporada que muestra un partido «virtual» del usuario (null si no lo es).</summary>
        /// <param name="f">Partido.</param>
        public PreSeasonMatch PreSeasonMatchOf(Fixture f) => IsPreSeason(f) ? _preMatches.Find(m => FixtureIdOf(m) == f.Id) : null;

        /// <summary>Torneo de un partido de pretemporada (null si es un amistoso).</summary>
        /// <param name="m">Partido.</param>
        public PreSeasonCup PreSeasonCupOf(PreSeasonMatch m) => m == null || m.CupId == 0 ? null : _preCups.Find(c => c.Id == m.CupId);

        /// <summary>Partidos del club del usuario en la última pretemporada, por fecha.</summary>
        public List<PreSeasonMatch> UserPreSeasonMatches() => _preMatches.Where(m => m.Involves(Data.UserClubId) && Current(m.Date)).OrderBy(m => m.Date).ToList();

        // Es de la última pretemporada: a mitad de año, los partidos y torneos del verano quedan solo en el calendario.
        private bool Current(DateTime day) => _pre == null || day >= _pre.HolidayStart;

        /// <summary>Todos los partidos de un torneo, por fecha.</summary>
        /// <param name="cup">Torneo.</param>
        public List<PreSeasonMatch> MatchesOf(PreSeasonCup cup) => _preMatches.Where(m => m.CupId == cup.Id).OrderBy(m => m.Date).ThenBy(m => m.Id).ToList();

        /// <summary>Torneos aceptados de esta pretemporada, por fecha.</summary>
        public List<PreSeasonCup> JoinedPreSeasonCups() =>
            _preCups.Where(c => (c.State == PreSeasonCupState.Accepted || c.State == PreSeasonCupState.Finished) && Current(c.FirstDay)).OrderBy(c => c.FirstDay).ToList();

        /// <summary>Invitaciones que esperan respuesta, de la que vence antes a la que vence después.</summary>
        public List<PreSeasonCup> PreSeasonOffers() => PreSeasonActive
            ? _preCups.Where(c => c.State == PreSeasonCupState.Offered && c.OfferedOn <= Data.Today && c.Deadline >= Data.Today).OrderBy(c => c.Deadline).ThenBy(c => c.Id).ToList()
            : new List<PreSeasonCup>();

        /// <summary>Próximo partido del usuario: el de hoy, o el primero entre los de pretemporada y los oficiales de las ligas (null si no quedan).</summary>
        public Fixture NextUserMatch()
        {
            if (PendingUserFixture != null)
            {
                return PendingUserFixture;
            }

            PreSeasonMatch pre = _preMatches.Where(m => !m.Played && m.Involves(Data.UserClubId)).OrderBy(m => m.Date).FirstOrDefault();
            return pre != null ? FixtureOf(pre) : NextOfficialMatch(); // también las copas continentales: si no, la tarjeta de la central se salteaba el partido de entre semana
        }

        /// <summary>Los próximos partidos confirmados del club, con pretemporada y copas continentales.</summary>
        public List<Fixture> UserMatchSchedule(int count)
        {
            int clubId = Data.UserClubId;
            IEnumerable<Fixture> domestic = Data.Fixtures.Where(f => !f.IsPlayed && f.Date >= Data.Today.Date && Involves(f, clubId));
            IEnumerable<Fixture> friendly = _preMatches.Where(m => !m.Played && m.Date >= Data.Today.Date && m.Involves(clubId)).Select(FixtureOf);
            IEnumerable<Fixture> cups = _cups.Where(c => !c.Finished).SelectMany(c =>
            {
                int mine = c.TeamOfClub(clubId);
                return mine < 0 ? Enumerable.Empty<Fixture>() : c.MatchesOf(mine)
                    .Where(m => !m.Played && m.Date >= Data.Today.Date)
                    .Select(m => FixtureOf(c, m));
            });
            IEnumerable<Fixture> pending = PendingUserFixture == null ? Enumerable.Empty<Fixture>() : new[] { PendingUserFixture };
            return pending.Concat(domestic).Concat(friendly).Concat(cups).GroupBy(f => f.Id).Select(g => g.First())
                .OrderBy(f => f.Date).ThenBy(f => f.Id).Take(count).ToList();
        }

        /// <summary>Partido de pretemporada del club en un día (null si no hay).</summary>
        /// <param name="day">Día.</param>
        public Fixture PreSeasonFixtureOn(DateTime day)
        {
            PreSeasonMatch m = _preMatches.Find(x => x.Date == day.Date && x.Involves(Data.UserClubId));
            return m == null ? null : FixtureOf(m);
        }

        /// <summary>El identificador es el de un partido de pretemporada (ver <see cref="IsPreSeason(Fixture)"/>).</summary>
        /// <param name="fixtureId">Identificador.</param>
        public static bool IsPreSeason(int fixtureId) => fixtureId <= -PreFixtureBase;

        private static int FixtureIdOf(PreSeasonMatch m) => -(PreFixtureBase + m.Id);

        private static Fixture FixtureOf(PreSeasonMatch m) => new Fixture
        {
            Id = FixtureIdOf(m), CompetitionId = 0, Round = m.Round, Date = m.Date, HomeClubId = m.HomeClubId, AwayClubId = m.AwayClubId,
            HomeGoals = m.Played ? m.HomeGoals : (int?)null, AwayGoals = m.Played ? m.AwayGoals : (int?)null,
            HomePenalties = m.HomePenalties + m.AwayPenalties > 0 ? m.HomePenalties : (int?)null, AwayPenalties = m.HomePenalties + m.AwayPenalties > 0 ? m.AwayPenalties : (int?)null
        };

        /// <summary>Partidos del club para el calendario de una temporada: los de las pretemporadas (si es la de ahora) y los oficiales, por fecha.</summary>
        /// <param name="season">Temporada (año).</param>
        public List<Fixture> CalendarFixtures(int season)
        {
            List<Fixture> all = UserFixtures(season);
            if (season == Data.Season)
            {
                // Las copas tienen su propio motor y guardado. Proyectarlas solo
                // para mostrar el calendario evita simular dos veces un partido.
                foreach (ContinentalCup cup in _cups.Where(c => c.Season == season))
                {
                    int mine = cup.TeamOfClub(Data.UserClubId);
                    if (mine >= 0)
                    {
                        all.AddRange(cup.MatchesOf(mine).Select(m => FixtureOf(cup, m)));
                    }
                }

                all = _preMatches.Where(m => m.Involves(Data.UserClubId)).Select(FixtureOf).Concat(all).OrderBy(f => f.Date).ToList();
            }

            return all;
        }

        /// <summary>Dónde se juega un partido de pretemporada: capacidad de la cancha y qué parte se llena. Los torneos van en una cancha neutral, más llena cuanto más prestigio juntan los dos.</summary>
        /// <param name="f">Partido de pretemporada.</param>
        /// <param name="capacity">Lugares.</param>
        /// <returns>Ocupación (0 a 1).</returns>
        public float PreSeasonCrowd(Fixture f, out int capacity)
        {
            PreSeasonMatch m = PreSeasonMatchOf(f);
            if (m == null || m.CupId == 0)
            {
                capacity = Data.Stadiums.TryGetValue(f.HomeClubId, out StadiumState stadium) ? stadium.Capacity : ForeignCapacity(ReputationOf(f.HomeClubId));
                return FriendlyCrowd(f.HomeClubId, f.AwayClubId).Ratio;
            }

            capacity = PreCfg.CupCapacity;
            return MathUtil.Clamp01(PreCfg.CupCrowd + PreCfg.CupCrowdPerReputation * (ReputationOf(f.HomeClubId) + ReputationOf(f.AwayClubId)) * 0.5f);
        }

        private int ForeignCapacity(int reputation) => (int)(PreCfg.CapacityBase + PreCfg.CapacityPerReputation * reputation * reputation);

        private Fixture PreSeasonFixtureToday()
        {
            _pendingPre = HasClub ? _preMatches.Find(m => !m.Played && m.Date == Data.Today && m.Involves(Data.UserClubId)) : null;
            return _pendingPre == null ? null : FixtureOf(_pendingPre);
        }

        /// <summary>El partido que juega hoy la persona: primero la liga y la copa nacional, después las copas continentales y por último la pretemporada.</summary>
        private Fixture UserFixtureToday()
        {
            Fixture f = TodaysUserFixture() ?? ContinentalFixtureToday();
            if (f == null)
            {
                return PreSeasonFixtureToday();
            }

            _pendingPre = null;
            return f;
        }

        private int NextPreSeasonId() =>
            Math.Max(Data.Season * PreIdsPerSeason, _preCups.Select(c => c.Id).Concat(_preMatches.Select(m => m.Id)).DefaultIfEmpty(0).Max()) + 1;

        // ------------------------------------------------------------------ nivel y prestigio de cualquier club

        /// <summary>Nivel de un club de la partida o de afuera: la media de sus 14 mejores jugadores de hoy.</summary>
        /// <param name="clubId">Club.</param>
        public float LevelOf(int clubId)
        {
            if (clubId > 0)
            {
                return ContinentalStrength(clubId);
            }

            OutsideClub outside = _outside?.ClubOf(clubId);
            if (outside != null)
            {
                return ForeignStrength(outside.Team);
            }

            ContinentalTeam rival = _cups.SelectMany(c => c.Teams.Where((t, i) => t.ClubId < 0 && ForeignClubId(c.Kind, i) == clubId)).FirstOrDefault();
            return rival?.Strength ?? _cfg.Career.ReputationPivotRating;
        }

        /// <summary>Prestigio de un club (1 a 100): el que lleva la partida o, si es de afuera, el que le toca por su nivel.</summary>
        /// <param name="clubId">Club.</param>
        public int ReputationOf(int clubId)
        {
            if (Data.Finances.TryGetValue(clubId, out ClubFinances fin))
            {
                return fin.Reputation;
            }

            CareerConfig cc = _cfg.Career;
            return (int)MathUtil.Clamp(NeutralReputation + (LevelOf(clubId) - cc.ReputationPivotRating) * cc.ReputationPerRating, MinReputation, MaxReputation);
        }

        private const int NeutralReputation = 50;

        // ------------------------------------------------------------------ fechas

        private DateTime FirstMatchDay()
        {
            DateTime ready = _pre.Return.AddDays(PreCfg.FirstMatchDay), window = _pre.Opener.AddDays(-(_pre.MidYear ? PreCfg.MidYearWindowDays : PreCfg.WindowDays));
            return ready > window ? ready : window;
        }

        private IEnumerable<DateTime> BusyDays()
        {
            foreach (PreSeasonMatch m in _preMatches.Where(m => m.CupId == 0 && m.Involves(Data.UserClubId)))
            {
                yield return m.Date;
            }

            foreach (DateTime day in _preCups.Where(c => c.State == PreSeasonCupState.Accepted || c.State == PreSeasonCupState.Finished).SelectMany(c => c.MatchDays(PreCfg)))
            {
                yield return day;
            }
        }

        /// <summary>Si se puede jugar un partido de pretemporada un día: el plantel ya trabajó unos días, no hay otro partido cerca y falta para el debut.</summary>
        /// <param name="day">Día.</param>
        public PreSeasonAnswer CanPlayOn(DateTime day)
        {
            if (!PreSeasonActive)
            {
                return PreSeasonAnswer.Closed;
            }

            if (day < FirstMatchDay())
            {
                return PreSeasonAnswer.Holiday;
            }

            if (day > _pre.Opener.AddDays(-PreCfg.QuietDays))
            {
                return PreSeasonAnswer.TooLate;
            }

            return BusyDays().Any(d => Math.Abs((d - day).TotalDays) < PreCfg.MinRestDays) ? PreSeasonAnswer.Busy : PreSeasonAnswer.Done;
        }

        /// <summary>Si se puede arreglar un amistoso para un día.</summary>
        /// <param name="day">Día.</param>
        public PreSeasonAnswer CanArrangeOn(DateTime day)
        {
            PreSeasonAnswer answer = CanPlayOn(day);
            if (answer != PreSeasonAnswer.Done)
            {
                return answer;
            }

            return _preMatches.Count(m => m.CupId == 0 && Current(m.Date)) >= PreCfg.MaxFriendlies ? PreSeasonAnswer.Full
                : day < Data.Today.AddDays(PreCfg.NoticeDays) ? PreSeasonAnswer.TooLate : PreSeasonAnswer.Done;
        }

        /// <summary>Días en los que hoy se puede arreglar un amistoso.</summary>
        public List<DateTime> FriendlyDays()
        {
            var days = new List<DateTime>();
            for (DateTime day = PreSeasonActive ? FirstMatchDay() : DateTime.MaxValue; PreSeasonActive && day < _pre.Opener; day = day.AddDays(1))
            {
                if (CanArrangeOn(day) == PreSeasonAnswer.Done)
                {
                    days.Add(day);
                }
            }

            return days;
        }

        // ------------------------------------------------------------------ amistosos

        /// <summary>
        /// Cuánto dejaría un amistoso. De local se cobra la entrada y se le paga una parte al visitante; de visitante se cobra esa parte. La parte crece con el
        /// prestigio del que visita: traer a un grande llena la cancha y cuesta más.
        /// </summary>
        /// <param name="rivalId">Rival.</param>
        /// <param name="home">Se juega en la cancha propia.</param>
        public FriendlyQuote QuoteFriendly(int rivalId, bool home)
        {
            PreSeasonConfig c = PreCfg;
            int host = home ? Data.UserClubId : rivalId, visitor = home ? rivalId : Data.UserClubId;
            AttendanceResult crowd = FriendlyCrowd(host, visitor);
            float share = MathUtil.Clamp(c.VisitorShare + c.VisitorSharePerPoint * (ReputationOf(visitor) - ReputationOf(host)), c.VisitorShareMin, c.VisitorShareMax);
            var quote = new FriendlyQuote { Spectators = crowd.Spectators, Gate = crowd.Revenue, VisitorFee = (long)(crowd.Revenue * (double)share) };
            quote.Income = home ? quote.Gate - quote.VisitorFee + StadiumRemodelingSystem.MatchdayExtras(Data.Stadiums[host], crowd.Spectators, _cfg.Career.Stadium) : quote.VisitorFee;
            return quote;
        }

        private AttendanceResult FriendlyCrowd(int host, int visitor)
        {
            PreSeasonConfig c = PreCfg;
            AttendanceConfig ac = _cfg.Career.Attendance;
            int rival = ReputationOf(visitor), reputation = ReputationOf(host);
            bool inside = Data.Stadiums.TryGetValue(host, out StadiumState stadium), user = host == Data.UserClubId;
            var input = new AttendanceInput
            {
                Capacity = inside ? StadiumRemodelingSystem.UsableCapacity(stadium, _cfg.Career.Stadium) : ForeignCapacity(reputation),
                ParkingSpaces = inside ? stadium.ParkingSpaces : 0, Price = ac.ReferencePrice, Importance = MatchImportance.Regular, Reputation = reputation, OpponentReputation = rival,
                Form = NeutralMood, FanMood = user ? Data.Supporters.Relation / 100f : NeutralMood, SupporterUnrest = user ? Data.Supporters.Unrest : 0f
            };
            float marquee = 1f + c.MarqueeBonus * MathUtil.Clamp01((rival - c.MarqueeFrom) / (float)Math.Max(1, MaxReputation - c.MarqueeFrom));
            AttendanceResult crowd = MatchAttendanceCalculator.Compute(input, ac);
            float full = MathUtil.Clamp01(ac.BaseAccessCap + ac.AccessPerParkingSpace * input.ParkingSpaces);
            crowd.Ratio = Math.Min(full, crowd.Ratio * c.Demand * marquee);
            crowd.Spectators = (int)(input.Capacity * crowd.Ratio);
            crowd.Revenue = crowd.Spectators * (long)(ac.ReferencePrice * (double)c.TicketShare);
            return crowd;
        }

        /// <summary>Arregla un amistoso contra cualquier club.</summary>
        /// <param name="rivalId">Rival (de la partida o de afuera).</param>
        /// <param name="home">Se juega en la cancha propia.</param>
        /// <param name="day">Día.</param>
        /// <returns>Si quedó arreglado o por qué no.</returns>
        public PreSeasonAnswer ArrangeFriendly(int rivalId, bool home, DateTime day)
        {
            PreSeasonAnswer answer = rivalId == Data.UserClubId || Data.Club(rivalId) == null ? PreSeasonAnswer.Closed : CanArrangeOn(day.Date);
            if (answer != PreSeasonAnswer.Done)
            {
                return answer;
            }

            _preMatches.Add(new PreSeasonMatch
            {
                Id = NextPreSeasonId(), Date = day.Date, HomeClubId = home ? Data.UserClubId : rivalId, AwayClubId = home ? rivalId : Data.UserClubId,
                Income = QuoteFriendly(rivalId, home).Income
            });
            _pre.Confirmed = true;
            return PreSeasonAnswer.Done;
        }

        /// <summary>Se puede cancelar un amistoso: hasta el día anterior.</summary>
        /// <param name="m">Partido.</param>
        public bool CanCancel(PreSeasonMatch m) => m != null && m.CupId == 0 && !m.Played && m.Date > Data.Today;

        /// <summary>Cancela un amistoso arreglado.</summary>
        /// <param name="matchId">Partido.</param>
        /// <returns>Falso si ya no se puede.</returns>
        public bool CancelFriendly(int matchId)
        {
            PreSeasonMatch m = _preMatches.Find(x => x.Id == matchId);
            return CanCancel(m) && _preMatches.Remove(m);
        }

        // ------------------------------------------------------------------ torneos

        /// <summary>Prepara las invitaciones de la pretemporada: torneos distintos, sin repetir rivales, que van llegando con los días.</summary>
        /// <param name="working">El plantel ya está trabajando (carrera nueva o DT recién llegado).</param>
        private void InviteToCups(bool working)
        {
            if (_outside == null)
            {
                return;
            }

            _invitedOn = Data.Today;
            PreSeasonConfig c = PreCfg;
            IRandom rng = new SeededRandom(Mix(Data.Season * 53L + 11)).Fork((_pre.MidYear ? "receso" : "pretemporada") + Data.UserClubId);
            int reputation = ReputationOf(Data.UserClubId);
            var used = new HashSet<int> { Data.UserClubId };
            int[] arrivals = working ? c.FirstOfferDays : c.OfferDays;
            PreSeasonPeriod other = _pre.MidYear ? PreSeasonPeriod.Summer : PreSeasonPeriod.MidYear;
            List<PreSeasonCupTemplate> pool = c.Cups.Where(t => reputation >= t.MinReputation && t.Period != other).OrderBy(_ => rng.NextInt(0, int.MaxValue)).ToList();
            pool = pool.Where(t => !t.Abroad).Take(1).Concat(pool.Where(t => t.Abroad).Take(1)).Concat(pool).Distinct().ToList(); // siempre uno cerca y, si el club tiene nombre, uno lejos
            for (int i = 0, sent = 0; i < pool.Count && sent < c.CupOffers; i++)
            {
                PreSeasonCup cup = Invite(pool[i], Data.Today.AddDays(arrivals[Math.Min(sent, arrivals.Length - 1)]), used, reputation, rng);
                if (cup != null)
                {
                    _preCups.Add(cup);
                    sent++;
                }
            }
        }

        /// <summary>
        /// Una partida nueva se crea con los clubes de su liga y recibe después los de otros países: las invitaciones de ese primer día se arman de nuevo con todos.
        /// </summary>
        private void InviteWithEveryone()
        {
            if (PreSeasonActive && _invitedOn == Data.Today && _preMatches.Count == 0 && _preCups.All(c => c.State == PreSeasonCupState.Offered))
            {
                _preCups.Clear();
                InviteToCups((_pre.Opener - Data.Today).TotalDays <= DaysPerWeek * PreCfg.FirstCareerWeeks);
            }
        }

        private PreSeasonCup Invite(PreSeasonCupTemplate template, DateTime offered, HashSet<int> used, int reputation, IRandom rng)
        {
            PreSeasonConfig c = PreCfg;
            var cup = new PreSeasonCup { Id = NextPreSeasonId(), Key = template.Key, Format = template.Format, Abroad = template.Abroad, OfferedOn = offered };
            float mine = LevelOf(Data.UserClubId);
            cup.ClubIds.Add(Data.UserClubId);
            int rivals = template.Format == PreSeasonFormat.Duel ? 1 : template.Format == PreSeasonFormat.Triangular ? 2 : 3;
            for (int r = 0; r < rivals; r++)
            {
                int rival = PickRival(template.Countries[r % template.Countries.Length], mine, cup.ClubIds, used, rng);
                if (rival == 0)
                {
                    return null; // faltan clubes de ese país en los datos
                }

                cup.ClubIds.Add(rival);
            }

            int length = (int)(cup.LastDay(c) - cup.FirstDay).TotalDays;
            DateTime from = _pre.Opener.AddDays(-(_pre.MidYear ? c.MidYearCupWindowDays : c.CupWindowDays)), answer = offered.AddDays(c.ReplyDays + 1), to = _pre.Opener.AddDays(-c.QuietDays - length);
            from = from < answer ? answer : from;
            if (from > to)
            {
                return null; // ya no hay tiempo de jugarlo antes del debut
            }

            cup.FirstDay = from.AddDays(rng.NextInt(0, (int)(to - from).TotalDays + 1));
            cup.Deadline = cup.FirstDay.AddDays(-c.ReplyDays);
            used.UnionWith(cup.ClubIds);

            // El premio sale de los rivales: cuanto más prestigio traen, más paga el organizador. El nombre del club propio también pesa.
            double level = cup.Rivals.Average(id => ReputationOf(id)) / MaxReputation, name = 0.5 + 0.5 * reputation / MaxReputation;
            double purse = c.PurseUsd * level * level * name * template.Prize * (1.0 + c.PurseNoise * (2.0 * rng.NextFloat() - 1.0));
            cup.Fee = PreSeasonMoney(purse * c.FeeShare);
            cup.Prize = PreSeasonMoney(purse);
            cup.SecondPrize = template.Format == PreSeasonFormat.Duel ? 0L : PreSeasonMoney(purse * c.SecondShare);
            return cup;
        }

        private long PreSeasonMoney(double usd) => Math.Max(PreCfg.PurseStepUsd, (long)Math.Round(usd / PreCfg.PurseStepUsd) * PreCfg.PurseStepUsd) * _cfg.Career.PesosPerDollar;

        // Un rival del país pedido, de un nivel parecido al del club (o el que más se le acerque), que no esté en otra invitación.
        private int PickRival(string country, float mine, List<int> here, HashSet<int> used, IRandom rng)
        {
            bool argentine = country == TeamDefinition.ArgentineLeague;
            List<(int Id, float Level)> all = _outside.Clubs.Where(o => argentine ? o.Argentine : !o.Argentine && string.Equals(o.Club.Country, country, StringComparison.OrdinalIgnoreCase))
                .Select(o => o.Club.Id).Concat(argentine ? Data.Clubs.Select(x => x.Id) : Enumerable.Empty<int>()).Where(id => !used.Contains(id) && !here.Contains(id))
                .Select(id => (id, LevelOf(id))).OrderBy(x => x.Item1).ToList();
            float Away((int Id, float Level) x) => Math.Max(0f, Math.Max(mine - PreCfg.RivalsBelow - x.Level, x.Level - mine - PreCfg.RivalsAbove));
            List<(int Id, float Level)> fair = all.Where(x => Away(x) <= 0f).ToList();
            return all.Count == 0 ? 0 : (fair.Count > 0 ? fair[rng.NextInt(0, fair.Count)] : all.OrderBy(Away).ThenBy(x => x.Id).First()).Id;
        }

        /// <summary>Si se puede aceptar una invitación: la respuesta es la del primer día del torneo que choca con el calendario.</summary>
        /// <param name="cup">Invitación.</param>
        public PreSeasonAnswer CanJoin(PreSeasonCup cup)
        {
            if (!PreSeasonOffers().Contains(cup))
            {
                return PreSeasonAnswer.Closed;
            }

            return cup.MatchDays(PreCfg).Select(CanPlayOn).FirstOrDefault(a => a != PreSeasonAnswer.Done);
        }

        /// <summary>Acepta una invitación: el torneo queda en el calendario.</summary>
        /// <param name="cupId">Torneo.</param>
        /// <returns>Si quedó agendado o por qué no.</returns>
        public PreSeasonAnswer JoinCup(int cupId)
        {
            PreSeasonCup cup = _preCups.Find(c => c.Id == cupId);
            PreSeasonAnswer answer = cup == null ? PreSeasonAnswer.Closed : CanJoin(cup);
            if (answer != PreSeasonAnswer.Done)
            {
                return answer;
            }

            cup.State = PreSeasonCupState.Accepted;
            _pre.Confirmed = true;
            int me = cup.ClubIds[0];
            switch (cup.Format)
            {
                case PreSeasonFormat.Duel:
                    AddCupMatch(cup, me, cup.ClubIds[1], 1, cup.FirstDay, true);
                    break;
                case PreSeasonFormat.Triangular:
                    AddCupMatch(cup, me, cup.ClubIds[1], 1, cup.FirstDay, false);
                    AddCupMatch(cup, cup.ClubIds[1], cup.ClubIds[2], 2, cup.FirstDay.AddDays(PreCfg.TriangularGapDays), false);
                    AddCupMatch(cup, me, cup.ClubIds[2], 3, cup.FirstDay.AddDays(2 * PreCfg.TriangularGapDays), false);
                    break;
                default:
                    AddCupMatch(cup, me, cup.ClubIds[1], 1, cup.FirstDay, false);
                    AddCupMatch(cup, cup.ClubIds[2], cup.ClubIds[3], 1, cup.FirstDay, false);
                    break;
            }

            return PreSeasonAnswer.Done;
        }

        /// <summary>Rechaza una invitación.</summary>
        /// <param name="cupId">Torneo.</param>
        /// <returns>Falso si ya no estaba.</returns>
        public bool DeclineCup(int cupId)
        {
            PreSeasonCup cup = PreSeasonOffers().Find(c => c.Id == cupId);
            if (cup == null)
            {
                return false;
            }

            cup.State = PreSeasonCupState.Rejected;
            return true;
        }

        // En un torneo lejos el rival figura como local: es su gente la que llena la tribuna.
        private void AddCupMatch(PreSeasonCup cup, int first, int second, int round, DateTime day, bool final)
        {
            bool swap = cup.Abroad && first == Data.UserClubId;
            _preMatches.Add(new PreSeasonMatch
            {
                Id = NextPreSeasonId(), Date = day, HomeClubId = swap ? second : first, AwayClubId = swap ? first : second, CupId = cup.Id, Round = round, Final = final
            });
        }

        /// <summary>Se define en ese partido: con empate va directo a los penales, sin prórroga.</summary>
        /// <param name="m">Partido.</param>
        private bool NeedsWinner(PreSeasonMatch m) => m.CupId != 0 && PreSeasonCupOf(m)?.Format != PreSeasonFormat.Triangular;

        /// <summary>El partido de hoy, si queda igualado, va directo a los penales (los torneos de verano no tienen prórroga).</summary>
        public bool PendingStraightToPenalties => _pendingPre != null && NeedsWinner(_pendingPre);

        /// <summary>Un día de pretemporada: llegan y vencen invitaciones, y se juegan los partidos ajenos de los torneos aceptados.</summary>
        private void PreSeasonDay()
        {
            if (_pre == null || _preCups.Count == 0)
            {
                return;
            }

            foreach (PreSeasonCup cup in _preCups)
            {
                if (cup.State == PreSeasonCupState.Offered && cup.OfferedOn == Data.Today)
                {
                    AnnounceOffer(cup);
                }
                else if (cup.State == PreSeasonCupState.Offered && cup.Deadline < Data.Today)
                {
                    cup.State = PreSeasonCupState.Expired;
                }
                else if (cup.State == PreSeasonCupState.Accepted && cup.FirstDay == Data.Today)
                {
                    PayPreSeason(cup.Fee);
                    _pre.Load += cup.Abroad ? PreCfg.TravelLoad : 0f;
                }
            }

            foreach (PreSeasonMatch m in _preMatches.Where(m => !m.Played && m.Date <= Data.Today && !m.Involves(Data.UserClubId)).ToList())
            {
                PreSeasonCup cup = PreSeasonCupOf(m);
                IRandom rng = _dayRng.Fork("verano" + m.Id);
                float home = LevelOf(m.HomeClubId), away = LevelOf(m.AwayClubId);
                (m.HomeGoals, m.AwayGoals) = ContinentalCup.Score(home, away, _cfg.Career.Continental.Rules, rng);
                Settle(m, home, away, rng);
                AdvancePreSeasonCup(cup);
            }
        }

        private void AnnounceOffer(PreSeasonCup cup) =>
            _inbox.Post("news.pre_offer", cup.NameKey, string.Join(", ", cup.Rivals.Select(id => Data.Club(id).Name.Split('(')[0].Trim())), Num(cup.Fee + cup.Prize), Num(DaysUntil(cup.Deadline)));

        // Anota que se jugó y, si hace falta un ganador, lo define por penales.
        private void Settle(PreSeasonMatch m, float home, float away, IRandom rng)
        {
            m.Played = true;
            if (NeedsWinner(m) && m.HomeGoals == m.AwayGoals && m.HomePenalties == m.AwayPenalties)
            {
                (m.HomePenalties, m.AwayPenalties) = ContinentalCup.PenaltyScore(home - away, _cfg.Career.Continental.Rules, rng);
            }
        }

        private void PayPreSeason(long amount)
        {
            if (amount > 0)
            {
                Data.Finances[Data.UserClubId].Record(Data.Today, FinanceCategory.Friendlies, amount);
            }
        }

        /// <summary>Con lo jugado hasta hoy: arma la final y el tercer puesto de un cuadrangular, o cierra el torneo y paga los premios.</summary>
        private void AdvancePreSeasonCup(PreSeasonCup cup)
        {
            List<PreSeasonMatch> matches = MatchesOf(cup);
            if (cup.State != PreSeasonCupState.Accepted || matches.Any(m => !m.Played))
            {
                return;
            }

            if (cup.Format == PreSeasonFormat.Quadrangular && matches.Count == 2)
            {
                int LoserOf(PreSeasonMatch m) => m.WinnerId == m.HomeClubId ? m.AwayClubId : m.HomeClubId;
                PreSeasonMatch mine = matches.Find(m => m.Involves(Data.UserClubId)), other = matches.Find(m => m != mine);
                bool through = mine.WinnerId == Data.UserClubId;
                DateTime day = cup.LastDay(PreCfg);
                AddCupMatch(cup, mine.WinnerId, other.WinnerId, 2, day, true);
                AddCupMatch(cup, LoserOf(mine), LoserOf(other), 2, day, false);
                _inbox.Post(through ? "news.pre_final" : "news.pre_third", cup.NameKey, Data.Club(through ? other.WinnerId : LoserOf(other)).Name);
                return;
            }

            if (cup.Format == PreSeasonFormat.Triangular)
            {
                List<int> table = TriangularTable(cup).Select(r => r.ClubId).ToList();
                cup.ChampionClubId = table[0];
                cup.RunnerUpClubId = table[1];
            }
            else
            {
                PreSeasonMatch final = matches.Find(m => m.Final);
                cup.ChampionClubId = final.WinnerId;
                cup.RunnerUpClubId = final.HomeClubId == final.WinnerId ? final.AwayClubId : final.HomeClubId;
            }

            FinishPreSeasonCup(cup);
        }

        private void FinishPreSeasonCup(PreSeasonCup cup)
        {
            cup.State = PreSeasonCupState.Finished;
            if (cup.ChampionClubId == Data.UserClubId)
            {
                PayPreSeason(cup.Prize);
                foreach (Player p in FullRoster(Data.UserClubId))
                {
                    PlayerCondition cond = Data.Conditions[p.Id];
                    cond.Morale = MathUtil.Clamp(cond.Morale + PreCfg.WinMorale, 0f, 100f);
                }

                Data.Manager.Popularity = Math.Min(100f, Data.Manager.Popularity + PreCfg.WinPopularity);
                _inbox.Post("news.pre_champion", cup.NameKey, Num(cup.Prize));
            }
            else if (cup.RunnerUpClubId == Data.UserClubId && cup.SecondPrize > 0)
            {
                PayPreSeason(cup.SecondPrize);
                _inbox.Post("news.pre_second", cup.NameKey, Data.Club(cup.ChampionClubId).Name, Num(cup.SecondPrize));
            }
            else
            {
                _inbox.Post("news.pre_cup_end", cup.NameKey, Data.Club(cup.ChampionClubId).Name);
            }
        }

        /// <summary>Tabla de un triangular con lo jugado hasta ahora: puntos, diferencia de gol, goles a favor y, si siguen iguales, el orden del sorteo.</summary>
        /// <param name="cup">Torneo.</param>
        public List<Standing> TriangularTable(PreSeasonCup cup) => TriangularTable(cup, null);

        private List<Standing> TriangularTable(PreSeasonCup cup, Fixture today)
        {
            var rows = cup.ClubIds.Select(id => new Standing { ClubId = id }).ToList();
            foreach (PreSeasonMatch m in MatchesOf(cup))
            {
                bool now = today != null && FixtureIdOf(m) == today.Id;
                if (!m.Played && !now)
                {
                    continue;
                }

                int hg = now ? today.HomeGoals ?? 0 : m.HomeGoals, ag = now ? today.AwayGoals ?? 0 : m.AwayGoals;
                Count(rows.Find(r => r.ClubId == m.HomeClubId), hg, ag);
                Count(rows.Find(r => r.ClubId == m.AwayClubId), ag, hg);
            }

            return rows.OrderByDescending(r => r.Points).ThenByDescending(r => r.GoalsFor - r.GoalsAgainst).ThenByDescending(r => r.GoalsFor)
                .ThenBy(r => cup.ClubIds.IndexOf(r.ClubId)).ToList();
        }

        private static void Count(Standing row, int goalsFor, int goalsAgainst)
        {
            row.Played++;
            row.Won += goalsFor > goalsAgainst ? 1 : 0;
            row.Drawn += goalsFor == goalsAgainst ? 1 : 0;
            row.Lost += goalsFor < goalsAgainst ? 1 : 0;
            row.GoalsFor += goalsFor;
            row.GoalsAgainst += goalsAgainst;
        }

        /// <summary>Torneo de verano que gana la persona si el partido de hoy termina así: la clave de su nombre en los textos, o null.</summary>
        private string PreSeasonTitleWith(int userGoals, int rivalGoals, bool won)
        {
            PreSeasonCup cup = PreSeasonCupOf(_pendingPre);
            if (cup == null)
            {
                return null;
            }

            if (cup.Format != PreSeasonFormat.Triangular)
            {
                return won && _pendingPre.Final ? cup.NameKey : null;
            }

            Fixture today = FixtureOf(_pendingPre);
            bool home = today.HomeClubId == Data.UserClubId;
            today.HomeGoals = home ? userGoals : rivalGoals;
            today.AwayGoals = home ? rivalGoals : userGoals;
            return MatchesOf(cup).All(m => m.Played || m == _pendingPre) && TriangularTable(cup, today)[0].ClubId == Data.UserClubId ? cup.NameKey : null;
        }

        // ------------------------------------------------------------------ partido de la persona

        /// <summary>Rival de un partido de pretemporada: el plantel de hoy del club, con la energía que tienen los demás a esta altura.</summary>
        private MatchTeamSetup PreSeasonRival(int clubId, bool home)
        {
            if (clubId > 0)
            {
                return Setup(clubId, home);
            }

            IRandom rng = new SeededRandom(Mix(Data.Season * 1009L - clubId));
            OutsideClub club = _outside?.ClubOf(clubId);
            MatchTeamSetup setup = club != null ? RealForeignSetup(TeamToday(club.Team), rng, PreRivalPlayerId) : GenericSetup(Data.Club(clubId).Name, LevelOf(clubId), rng, PreRivalPlayerId);
            return AtMost(setup, ClubEnergyOn(clubId, Data.Today));
        }

        private static MatchTeamSetup AtMost(MatchTeamSetup setup, float energy)
        {
            foreach (PlayerMatchView p in setup.Players.Concat(setup.Bench ?? Array.Empty<PlayerMatchView>()))
            {
                p.Fitness = Math.Min(p.Fitness, energy);
            }

            return setup;
        }

        private void PreparePreSeasonMatch(out MatchTeamSetup home, out MatchTeamSetup away)
        {
            PreSeasonMatch m = _pendingPre;
            bool userHome = m.HomeClubId == Data.UserClubId, neutral = m.CupId != 0;
            int rivalId = userHome ? m.AwayClubId : m.HomeClubId;
            MatchTeamSetup user = Setup(Data.UserClubId, userHome && !neutral), rival = PreSeasonRival(rivalId, !userHome && !neutral);
            user.Rivalry = rival.Rivalry = rivalId > 0 ? RivalryBetween(Data.UserClubId, rivalId) : RivalryLevel.None;
            home = userHome ? user : rival;
            away = userHome ? rival : user;
            home.HomeSupport = neutral ? 0f : SupportOf(FriendlyCrowd(m.HomeClubId, m.AwayClubId));
        }

        /// <summary>Cierra el partido de pretemporada de la persona: resultado, desgaste, lesiones, ritmo y química del plantel, ingresos y el torneo que sigue.</summary>
        private MatchReport FinishPreSeason(MatchReport report)
        {
            PreSeasonMatch m = _pendingPre;
            Fixture f = PendingUserFixture;
            IRandom rng = _dayRng.Fork("verano" + m.Id);
            if (report == null)
            {
                EnsurePlayableSquad();
                PreparePreSeasonMatch(out MatchTeamSetup home, out MatchTeamSetup away);
                report = QuickMatchSimulator.Play(home, away, rng, _cfg.Sim, _cfg.Report, ForecastOf(f).Weather, ConditionsOf(f));
            }

            f.HomeGoals = m.HomeGoals = report.HomeGoals;
            f.AwayGoals = m.AwayGoals = report.AwayGoals;
            if (report.Shootout != null)
            {
                m.HomePenalties = report.Shootout.HomeGoals;
                m.AwayPenalties = report.Shootout.AwayGoals;
                LastShootout = report.Shootout;
                LastShootoutFixtureId = f.Id;
                LastShootoutHomeClubId = f.HomeClubId;
                LastShootoutAwayClubId = f.AwayClubId;
            }

            Settle(m, LevelOf(m.HomeClubId), LevelOf(m.AwayClubId), rng);
            if (m.HomePenalties + m.AwayPenalties > 0)
            {
                f.HomePenalties = m.HomePenalties;
                f.AwayPenalties = m.AwayPenalties;
            }

            int side = m.HomeClubId == Data.UserClubId ? 0 : 1;
            _applier.Apply(report, side, SquadConditions(Data.UserClubId), Data.Facilities[Data.UserClubId][FacilityKind.Medical].Level, _dayRng.Fork("a" + f.Id), true);
            _dressing.RecordMatch(report.Teams[side]);
            GainRhythm(report.Teams[side]);
            AfterMatchday(f, report);
            AnnouncePreSeasonResult(m);
            if (m.CupId == 0)
            {
                PayPreSeason(m.Income);
            }

            PendingUserFixture = null;
            _pendingPre = null;
            if (m.CupId != 0)
            {
                AdvancePreSeasonCup(PreSeasonCupOf(m));
            }

            return report;
        }

        // Jugar da ritmo: a cada uno le acorta un poco lo que le falta para estar a pleno, según los minutos.
        private void GainRhythm(TeamReport team)
        {
            foreach (PlayerReport p in team.Players)
            {
                if (_shape.TryGetValue(p.PlayerId, out float shape))
                {
                    _shape[p.PlayerId] = 1f - (1f - shape) * (float)Math.Pow(PreCfg.MatchRemaining, MathUtil.Clamp01(p.Minutes / FullMatchMinutes));
                }
            }
        }

        private const float FullMatchMinutes = 90f;

        private void AnnouncePreSeasonResult(PreSeasonMatch m)
        {
            string Goals(int goals, int penalties) => Num(goals) + (m.HomePenalties + m.AwayPenalties > 0 ? " (" + Num(penalties) + ")" : string.Empty);
            string home = Data.Club(m.HomeClubId).Name, away = Data.Club(m.AwayClubId).Name, hg = Goals(m.HomeGoals, m.HomePenalties), ag = Goals(m.AwayGoals, m.AwayPenalties);
            PreSeasonCup cup = PreSeasonCupOf(m);
            if (cup == null)
            {
                _inbox.Post("news.pre_friendly", home, hg, ag, away, Num(m.Income));
            }
            else
            {
                _inbox.Post("news.pre_cup_result", cup.NameKey, home, hg, ag, away);
            }
        }

        // ------------------------------------------------------------------ guardado

        private void SyncPreSeasonMatches()
        {
            void Store(string key, IEnumerable<string> records)
            {
                string text = string.Join(";", records);
                if (text.Length == 0)
                {
                    Data.Ops.Blobs.Remove(key);
                }
                else
                {
                    Data.Ops.Blobs[key] = text;
                }
            }

            Store(PreCupsKey, _preCups.Select(c => string.Join("|", c.Id.ToString(Inv), c.Key, ((int)c.Format).ToString(Inv), ((int)c.State).ToString(Inv), c.Abroad ? "1" : "0",
                c.OfferedOn.Ticks.ToString(Inv), c.Deadline.Ticks.ToString(Inv), c.FirstDay.Ticks.ToString(Inv), c.Fee.ToString(Inv), c.Prize.ToString(Inv), c.SecondPrize.ToString(Inv),
                c.ChampionClubId.ToString(Inv), c.RunnerUpClubId.ToString(Inv), string.Join(",", c.ClubIds.Select(id => id.ToString(Inv))))));
            Store(PreMatchesKey, _preMatches.Select(m => string.Join("|", m.Id.ToString(Inv), m.Date.Ticks.ToString(Inv), m.HomeClubId.ToString(Inv), m.AwayClubId.ToString(Inv), m.CupId.ToString(Inv),
                m.Round.ToString(Inv), m.Final ? "1" : "0", m.Played ? "1" : "0", m.HomeGoals.ToString(Inv), m.AwayGoals.ToString(Inv), m.HomePenalties.ToString(Inv), m.AwayPenalties.ToString(Inv),
                m.Income.ToString(Inv))));
        }

        private void RestorePreSeasonMatches()
        {
            _preCups.Clear();
            _preMatches.Clear();
            if (_pre == null)
            {
                return;
            }

            foreach (string[] f in Records(PreCupsKey, PreCupFields))
            {
                var cup = new PreSeasonCup
                {
                    Id = int.Parse(f[0], Inv), Key = f[1], Format = (PreSeasonFormat)int.Parse(f[2], Inv), State = (PreSeasonCupState)int.Parse(f[3], Inv), Abroad = f[4] == "1",
                    OfferedOn = new DateTime(long.Parse(f[5], Inv)), Deadline = new DateTime(long.Parse(f[6], Inv)), FirstDay = new DateTime(long.Parse(f[7], Inv)),
                    Fee = long.Parse(f[8], Inv), Prize = long.Parse(f[9], Inv), SecondPrize = long.Parse(f[10], Inv), ChampionClubId = int.Parse(f[11], Inv), RunnerUpClubId = int.Parse(f[12], Inv)
                };
                cup.ClubIds.AddRange(f[13].Split(',').Select(x => int.Parse(x, Inv)));
                _preCups.Add(cup);
            }

            foreach (string[] f in Records(PreMatchesKey, PreMatchFields))
            {
                _preMatches.Add(new PreSeasonMatch
                {
                    Id = int.Parse(f[0], Inv), Date = new DateTime(long.Parse(f[1], Inv)), HomeClubId = int.Parse(f[2], Inv), AwayClubId = int.Parse(f[3], Inv), CupId = int.Parse(f[4], Inv),
                    Round = int.Parse(f[5], Inv), Final = f[6] == "1", Played = f[7] == "1", HomeGoals = int.Parse(f[8], Inv), AwayGoals = int.Parse(f[9], Inv),
                    HomePenalties = int.Parse(f[10], Inv), AwayPenalties = int.Parse(f[11], Inv), Income = long.Parse(f[12], Inv)
                });
            }

            // Un partido cuyo rival ya no está entre los datos (cambió el archivo de equipos) no se puede jugar.
            _preMatches.RemoveAll(m => Data.Club(m.HomeClubId) == null || Data.Club(m.AwayClubId) == null);
            _preCups.RemoveAll(c => c.ClubIds.Any(id => Data.Club(id) == null));
        }

        /// <summary>Clubes de afuera que hay que guardar con la partida: los de los partidos y las invitaciones de esta pretemporada.</summary>
        private IEnumerable<int> PreSeasonClubs() => _preMatches.SelectMany(m => new[] { m.HomeClubId, m.AwayClubId }).Concat(_preCups.SelectMany(c => c.ClubIds));
    }
}
