using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Common;
using Football.Core.Competitions;
using Football.Core.Domain;
using Football.Core.Management;

namespace Football.Core.Career
{
    // Pretemporada: vacaciones, trabajo de cada semana y forma física con la que se llega al debut (los torneos y los amistosos, en CareerSession.PreSeasonMatches).
    // En las vacaciones cada jugador pierde forma; el trabajo la devuelve y cansa. La energía de un jugador nunca pasa de su forma menos el cansancio del plantel.
    // Los demás clubes hacen siempre una preparación normal: su energía sale de la fecha y no se guarda. Con el campeonato en marcha todos llegan a pleno en
    // unas semanas. Hay dos por año: la de verano, antes del Apertura, y la de mitad de año, entre el último partido del club y el Clausura (junio y julio); el
    // Nacional B no para. Los clubes europeos tienen una sola, en junio y julio. Se guarda en OperationsState.Blobs: "pre" (el plan) y "pre.shape" (la forma de cada jugador del usuario mientras no esté a pleno).
    public sealed partial class CareerSession
    {
        private const string PreKey = "pre", PreShapeKey = "pre.shape";
        private const int PreFields = 7, PreShapeFields = 2;
        private readonly Dictionary<int, float> _shape = new Dictionary<int, float>();
        private PreSeasonPlan _pre;

        private PreSeasonConfig PreCfg => _cfg.Career.PreSeason;

        /// <summary>Parámetros de la pretemporada (para mostrarlos).</summary>
        public PreSeasonConfig PreSeasonSettings => _cfg.Career.PreSeason;

        /// <summary>Plan de la última pretemporada, la de verano o la de mitad de año (null si la persona no tenía club o se sumó con el campeonato empezado).</summary>
        public PreSeasonPlan PreSeason => _pre;

        /// <summary>La pretemporada está en curso: todavía no llegó el primer partido oficial.</summary>
        public bool PreSeasonActive => _pre != null && Data.Today < _pre.Opener;

        /// <summary>El plantel está de vacaciones.</summary>
        public bool OnHoliday => PreSeasonActive && Data.Today < _pre.Return;

        /// <summary>Día del primer partido oficial de una temporada.</summary>
        /// <param name="season">Temporada.</param>
        public DateTime OpenerOf(int season) => new DateTime(season, _cfg.Career.SeasonStartMonth, _cfg.Career.SeasonStartDay);

        // ------------------------------------------------------------------ receso de mitad de año

        /// <summary>
        /// El receso de una división a mitad de año: desde cuándo se descansa y primera fecha después (null si no hay o es muy corto). En Primera es entre el Apertura y
        /// el Clausura; en el Nacional B, entre las dos ruedas si se juega en zonas (con menos clubes se juega de corrido).
        /// </summary>
        private (DateTime From, DateTime Opener)? MidYearBreak(bool second)
        {
            if (Data.TournamentOnly)
            {
                return null;
            }

            if (second)
            {
                return SecondDivisionBreak();
            }

            int apertura = CompetitionInfo.IdOf(Data.Season, TournamentKind.Apertura), playoff = CompetitionInfo.IdOf(Data.Season, TournamentKind.AperturaPlayoff);
            int clausura = CompetitionInfo.IdOf(Data.Season, TournamentKind.Clausura);
            DateTime last = DateTime.MinValue, opener = DateTime.MaxValue;
            foreach (Fixture f in Data.Fixtures)
            {
                if (f.CompetitionId == clausura)
                {
                    opener = f.Date < opener ? f.Date : opener;
                }
                else if (f.CompetitionId == apertura || f.CompetitionId == playoff)
                {
                    last = f.Date > last ? f.Date : last;
                }
            }

            if (opener == DateTime.MaxValue || last == DateTime.MinValue)
            {
                return null;
            }

            return BreakBetween(last, opener);
        }

        private (DateTime From, DateTime Opener)? BreakBetween(DateTime last, DateTime opener)
        {
            DateTime from = opener.AddDays(-PreCfg.MidYearDays);
            from = from > last ? from : last;
            return (opener - from).TotalDays < PreCfg.MidYearMinDays ? ((DateTime, DateTime)?)null : (from, opener);
        }

        // Sale del calendario y no del formato: las partidas empezadas con una sola rueda, o de corrido, no tienen receso.
        private (DateTime From, DateTime Opener)? SecondDivisionBreak()
        {
            int id = CompetitionInfo.IdOf(Data.Season, TournamentKind.NacionalB);
            DateTime previous = DateTime.MaxValue;
            foreach (DateTime day in Data.Fixtures.Where(f => f.CompetitionId == id).Select(f => f.Date).Distinct().OrderBy(d => d))
            {
                if (previous < day && (day - previous).TotalDays >= PreCfg.MidYearMinDays)
                {
                    return BreakBetween(previous, day);
                }

                previous = day;
            }

            return null;
        }

        // Le queda al club algún partido oficial antes de un día: la liga, las fases finales, la copa nacional o las continentales.
        private bool PlaysBefore(DateTime day) => Data.Fixtures.Any(f => !f.IsPlayed && f.Date < day && Involves(f, Data.UserClubId))
            || _cups.Any(c => !c.Finished && c.TeamOfClub(Data.UserClubId) is int mine && mine >= 0 && c.MatchesOf(mine).Any(m => !m.Played && m.Date < day));

        /// <summary>Primera fecha para la que hoy se puede preparar el club: el Apertura o, en el receso y sin partidos en el medio, el Clausura (null si está compitiendo).</summary>
        private DateTime? NextOpener()
        {
            if (Data.TournamentOnly || !HasClub)
            {
                return null;
            }

            DateTime summer = OpenerOf(Data.Season);
            if (Data.Today < summer)
            {
                return summer;
            }

            if (InSecondDivision(Data.UserClubId))
            {
                return SecondDivisionBreak()?.Opener is DateTime second && CanPrepareFor(second) ? second : (DateTime?)null;
            }

            int clausura = CompetitionInfo.IdOf(Data.Season, TournamentKind.Clausura);
            List<Fixture> mine = Data.Fixtures.Where(f => f.CompetitionId == clausura && Involves(f, Data.UserClubId)).ToList();
            if (mine.Count == 0)
            {
                return null;
            }

            // Manda lo que le queda al club: sin partidos ni cruces por jugar, se prepara desde el día siguiente; si sigue en carrera en algo, no.
            DateTime opener = Data.Fixtures.Where(f => f.CompetitionId == clausura).Min(f => f.Date);
            return CanPrepareFor(opener) && !MayStillPlayPlayoffs(TournamentKind.Apertura) ? opener : (DateTime?)null;
        }

        private bool CanPrepareFor(DateTime opener) =>
            Data.Today < opener && (opener - Data.Today).TotalDays <= PreCfg.MidYearMaxDays && !PlaysBefore(opener);

        // Los cruces se arman ronda por ronda: el club puede tener partidos por delante que todavía no están en el calendario.
        private bool MayStillPlayPlayoffs(TournamentKind regular)
        {
            CompetitionInfo phase = Data.Competitions.Find(c => c.Id == CompetitionInfo.IdOf(Data.Season, regular));
            if (phase == null || !HasPlayoffs(phase))
            {
                return false;
            }

            int playoffId = CompetitionInfo.IdOf(Data.Season, PlayoffKindOf(regular));
            List<Fixture> played = Data.Fixtures.Where(f => f.CompetitionId == playoffId).ToList();
            if (played.Count == 0)
            {
                return Data.Competitions.All(c => c.Id != playoffId); // terminó la fase regular o está por terminar: falta saber quiénes clasifican
            }

            int round = played.Max(f => f.Round);
            List<Fixture> last = played.Where(f => f.Round == round).ToList();
            Fixture own = last.Find(f => Involves(f, Data.UserClubId));
            return own != null && (!own.IsPlayed || last.Count > 1 && Knockout.Winner(own, new SeededRandom(Mix(own.Id * 31L))) == Data.UserClubId);
        }

        // Todos los días: cuando el club terminó el primer semestre, empieza su pretemporada de mitad de año.
        private void MidYearDay()
        {
            if (!PreSeasonActive && Data.Today >= OpenerOf(Data.Season) && NextOpener() is DateTime opener && (opener - Data.Today).TotalDays >= PreCfg.MidYearMinDays)
            {
                BeginPreSeason();
            }
        }

        // ------------------------------------------------------------------ plan

        /// <summary>Empieza la pretemporada del club del usuario: vacaciones y trabajo por defecto, e invitaciones a torneos.</summary>
        private void BeginPreSeason()
        {
            DateTime? next = NextOpener();
            bool midYear = next > OpenerOf(Data.Season);
            if (midYear)
            {
                _pre = null; // los partidos del verano ya jugados siguen en el calendario del año
                _shape.Clear();
            }
            else
            {
                ClosePreSeason();
            }

            if (next == null)
            {
                return;
            }

            DateTime opener = next.Value;
            int days = (int)(opener - Data.Today.Date).TotalDays;

            PreSeasonConfig c = PreCfg;
            bool working = days <= DaysPerWeek * c.FirstCareerWeeks; // carrera nueva, o un DT que llega con el plantel ya trabajando
            int weeks = working ? c.FirstCareerWeeks
                : Math.Max(c.Weeks[0], Math.Min(Math.Min(c.DefaultMaxWeeks, c.Weeks[1]), (days - c.DefaultHolidayDays + DaysPerWeek / 2) / DaysPerWeek));
            DateTime back = opener.AddDays(-DaysPerWeek * weeks);
            _pre = new PreSeasonPlan { MidYear = midYear, Opener = opener, Return = back, HolidayStart = working ? back.AddDays(-c.FirstCareerHolidayDays) : Data.Today.Date };
            _pre.Weeks.AddRange(DefaultWeeks(weeks));
            if (Data.Today.Date == back)
            {
                MeasureReturn();
            }

            LimitEnergy(false);
            SyncWeekFocus();
            _inbox.Post(working ? "news.pre_work" : midYear ? "news.pre_mid" : "news.pre_start", Num(working ? days : _pre.HolidayDays), Num(weeks));
            InviteToCups(working);
        }

        private void ClosePreSeason()
        {
            _pre = null;
            _shape.Clear();
            _preCups.Clear();
            _preMatches.Clear();
            _pendingPre = null;
            SyncWeekFocus();
        }

        private IEnumerable<TrainingFocus> DefaultWeeks(int weeks)
        {
            TrainingFocus[] plan = PreCfg.DefaultPlan;
            for (int i = 0; i < weeks; i++)
            {
                yield return weeks >= plan.Length ? plan[Math.Max(0, i - (weeks - plan.Length))] : plan[i]; // con pocas semanas, primero lo físico
            }
        }

        /// <summary>Se puede volver a trabajar con esta cantidad de semanas por delante: solo se decide durante las vacaciones.</summary>
        /// <param name="weeks">Semanas de preparación.</param>
        public bool CanPrepare(int weeks)
        {
            if (!OnHoliday || weeks < PreCfg.Weeks[0] || weeks > PreCfg.Weeks[1])
            {
                return false;
            }

            DateTime back = _pre.Opener.AddDays(-DaysPerWeek * weeks);
            return back > Data.Today.Date && (back - RestingSince()).TotalDays >= PreCfg.MinHolidayDays
                && !_preMatches.Any(m => !m.Played && m.Involves(Data.UserClubId) && m.Date < back.AddDays(PreCfg.FirstMatchDay));
        }

        // El plantel descansa desde su último partido oficial, aunque la temporada se cierre después (el reducido del Nacional).
        private DateTime RestingSince()
        {
            DateTime last = Data.Fixtures.Where(f => f.IsPlayed && Involves(f, Data.UserClubId)).Select(f => f.Date).DefaultIfEmpty(_pre.HolidayStart).Max();
            return last < _pre.HolidayStart ? last : _pre.HolidayStart;
        }

        /// <summary>Elige cuántas semanas de preparación hay: el resto son vacaciones. Las semanas que se suman o se quitan son las primeras.</summary>
        /// <param name="weeks">Semanas de preparación.</param>
        /// <returns>Falso si no se puede (ver <see cref="CanPrepare"/>).</returns>
        public bool SetPreparationWeeks(int weeks)
        {
            if (!CanPrepare(weeks))
            {
                return false;
            }

            while (_pre.Weeks.Count > weeks)
            {
                _pre.Weeks.RemoveAt(0);
            }

            while (_pre.Weeks.Count < weeks)
            {
                _pre.Weeks.Insert(0, PreCfg.DefaultPlan[0]);
            }

            _pre.Return = _pre.Opener.AddDays(-DaysPerWeek * weeks);
            _pre.Confirmed = true;
            return true;
        }

        /// <summary>Primer día de una semana de preparación.</summary>
        /// <param name="week">Semana, desde 0.</param>
        public DateTime WeekStart(int week) => _pre.Return.AddDays(DaysPerWeek * week);

        /// <summary>Se puede cambiar el trabajo de una semana: la que está en curso y las que vienen.</summary>
        /// <param name="week">Semana, desde 0.</param>
        public bool CanChangeWeek(int week) => PreSeasonActive && week >= 0 && week < _pre.Weeks.Count && WeekStart(week + 1) > Data.Today;

        /// <summary>Elige el trabajo de una semana.</summary>
        /// <param name="week">Semana, desde 0.</param>
        /// <param name="focus">En qué se trabaja.</param>
        /// <returns>Falso si la semana ya pasó.</returns>
        public bool SetWeekFocus(int week, TrainingFocus focus)
        {
            if (!CanChangeWeek(week))
            {
                return false;
            }

            _pre.Weeks[week] = focus;
            _pre.Confirmed = true;
            SyncWeekFocus();
            return true;
        }

        /// <summary>La persona vio el plan y está de acuerdo: deja de figurar entre los asuntos por resolver.</summary>
        public void ConfirmPreSeason()
        {
            if (_pre != null)
            {
                _pre.Confirmed = true;
            }
        }

        private float PreSeasonRisk => PreSeasonActive ? PreCfg.InjuryScale : 1f;

        private TrainingFocus FocusOn(DateTime day) =>
            _pre.Weeks[Math.Max(0, Math.Min(_pre.Weeks.Count - 1, (int)((day.Date - _pre.Return).TotalDays / DaysPerWeek)))];

        // En la pretemporada manda el trabajo de la semana y no el plan de entrenamiento del año, que queda como estaba para cuando empiece el campeonato.
        private void SyncWeekFocus()
        {
            if (!PreSeasonActive)
            {
                _training.WeekFocus = null;
                return;
            }

            TrainingFocus focus = OnHoliday ? TrainingFocus.Balanced : FocusOn(Data.Today);
            _training.WeekFocus = focus;
            _training.WeekIntensity = OnHoliday ? TrainingIntensity.Light : (TrainingIntensity)PreCfg.Intensity[(int)focus];
        }

        // ------------------------------------------------------------------ forma física

        /// <summary>
        /// Energía máxima un día de los jugadores de los demás clubes de la división del usuario: hacen una pretemporada normal y llegan a pleno en las primeras
        /// semanas del campeonato.
        /// </summary>
        /// <param name="day">Día.</param>
        public float RivalEnergyOn(DateTime day) => LeagueEnergyOn(day, HasClub && InSecondDivision(Data.UserClubId));

        private bool InSecondDivision(int clubId) => Data.PrimeraSize > 0 && clubId > 0 && Data.Club(clubId)?.Division == 2;

        private float LeagueEnergyOn(DateTime day, bool second)
        {
            if (Data.TournamentOnly)
            {
                return 1f;
            }

            DateTime opener = OpenerOf(Data.Season);
            if (day > opener && MidYearBreak(second) is (DateTime from, DateTime clausura) && day > from)
            {
                opener = clausura;
            }

            return EnergyAround(day, opener, PreCfg.FirstCareerWeeks);
        }

        // Antes de la primera fecha sube con las semanas de trabajo; después, de a poco hasta estar a pleno.
        private float EnergyAround(DateTime day, DateTime opener, int weeks)
        {
            PreSeasonConfig c = PreCfg;
            float days = (float)(day.Date - opener).TotalDays;
            return days >= 0f ? AfterDays(c.RivalEnergy, c.SeasonRemaining, days)
                : MathUtil.Lerp(c.RivalEnergyBefore, c.RivalEnergy, MathUtil.Clamp01(1f + days / (DaysPerWeek * weeks)));
        }

        /// <summary>Energía máxima un día de los jugadores de cualquier club: los europeos están a pleno en enero y se preparan entre junio y agosto; los demás van con Primera.</summary>
        /// <param name="clubId">Club de la partida o de afuera.</param>
        /// <param name="day">Día.</param>
        public float ClubEnergyOn(int clubId, DateTime day)
        {
            WorldLeagueRules rules = clubId < 0 && _outside?.ClubOf(clubId) is OutsideClub club ? WorldRulesOf(club.Team) : null;
            if (rules == null || rules.Continent != WorldLeaguesConfig.Europe || Data.TournamentOnly)
            {
                return LeagueEnergyOn(day, InSecondDivision(clubId));
            }

            DateTime opener = WorldLeague.StartOf(rules, day.Year);
            if ((opener - day).TotalDays > PreCfg.EuropeOffDays)
            {
                opener = WorldLeague.StartOf(rules, day.Year - 1); // está compitiendo
            }

            return EnergyAround(day, opener, PreCfg.EuropeWeeks);
        }

        // De lo que falta para estar a pleno queda una parte por semana.
        private static float AfterDays(float shape, float remainingPerWeek, float days) => 1f - (1f - shape) * (float)Math.Pow(remainingPerWeek, days / DaysPerWeek);

        /// <summary>Forma física que pierde un jugador en unas vacaciones: más con los años y menos con mucha resistencia.</summary>
        private float HolidayLoss(Player p, int days)
        {
            PreSeasonConfig c = PreCfg;
            float age = 1f + c.AgeLossPerYear * Math.Max(0, p.AgeOn(Data.Today) - c.AgeLossFrom);
            float stamina = 1f + c.StaminaLossSpread * (0.5f - MathUtil.Skill01(p.Attributes[AttributeId.Stamina]));
            return Math.Min(c.MaxLoss, c.LossPerDay * Math.Max(0, days)) * age * stamina;
        }

        private void MeasureReturn()
        {
            _shape.Clear();
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                _shape[p.Id] = Math.Max(PreCfg.MinEnergy, 1f - HolidayLoss(p, _pre.HolidayDays));
            }
        }

        /// <summary>Vuelven de las vacaciones: se mide cómo están y el ánimo depende de cuánto descansaron.</summary>
        private void ReturnFromHoliday()
        {
            PreSeasonConfig c = PreCfg;
            MeasureReturn();
            for (int g = 0; g < _training.Drill.Length; g++)
            {
                _training.Drill[g] *= _pre.MidYear ? c.MidYearDrillKept : 0f; // lo que se había puesto a punto se pierde: todo en el verano, una parte a mitad de año
            }

            float morale = _pre.HolidayDays < c.ShortHolidayDays ? c.ShortHolidayMorale : _pre.HolidayDays >= c.LongHolidayDays ? c.LongHolidayMorale : 0f;
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                PlayerCondition cond = Data.Conditions[p.Id];
                cond.Morale = MathUtil.Clamp(cond.Morale + morale, 0f, 100f);
            }

            _inbox.Post(morale < 0f ? "news.pre_back_short" : "news.pre_back", Num(_pre.HolidayDays), Percent(SquadShape()));
        }

        private static string Percent(float value) => ((int)Math.Round(value * 100f)).ToString(CultureInfo.InvariantCulture);

        /// <summary>Un día de forma física: después del descanso diario, la energía de cada uno queda limitada por cómo está.</summary>
        private void ShapeDay()
        {
            if (Data.TournamentOnly)
            {
                return;
            }

            if (_pre != null && Data.Today == _pre.Return)
            {
                ReturnFromHoliday();
            }

            SyncWeekFocus();
            LimitEnergy(true);
            if (_pre != null && Data.Today == _pre.Opener)
            {
                _inbox.Post("news.pre_end", Percent(SquadEnergy()), Percent(RivalEnergyOn(Data.Today)));
            }
        }

        private void LimitEnergy(bool dayPassed)
        {
            PreSeasonConfig c = PreCfg;
            float primera = LeagueEnergyOn(Data.Today, false), second = LeagueEnergyOn(Data.Today, true);
            float rivals = InSecondDivision(Data.UserClubId) ? second : primera;
            float load = _pre?.Load ?? 0f;
            if (Math.Min(primera, second) >= c.FullShape && _shape.Count == 0)
            {
                return; // ya están todos a pleno
            }

            var mine = new HashSet<int>();
            bool holiday = OnHoliday, active = PreSeasonActive, full = true;
            TrainingFocus focus = active && !holiday ? FocusOn(Data.Today) : TrainingFocus.Balanced;
            foreach (Player p in FullRoster(Data.UserClubId))
            {
                mine.Add(p.Id);
                PlayerCondition cond = Data.Conditions[p.Id];
                if (holiday)
                {
                    cond.Fitness = Math.Min(cond.Fitness, 1f - HolidayLoss(p, (int)(Data.Today - _pre.HolidayStart).TotalDays));
                    continue;
                }

                if (!_shape.TryGetValue(p.Id, out float shape))
                {
                    shape = rivals; // recién llegado: viene de la pretemporada de otro club
                }
                else if (dayPassed && cond.InjuryDays <= 0 && cond.AwayDays <= 0)
                {
                    shape = AfterDays(shape, active ? c.Remaining[(int)focus] : c.SeasonRemaining, 1f);
                }

                _shape[p.Id] = shape;
                full &= shape >= c.FullShape;
                cond.Fitness = Math.Min(cond.Fitness, Math.Max(c.MinEnergy, shape - load));
            }

            if (Math.Min(primera, second) < c.FullShape)
            {
                var lower = new HashSet<int>(Data.Clubs.Where(x => InSecondDivision(x.Id)).Select(x => x.Id));
                foreach (PlayerCondition cond in Data.Conditions.Values)
                {
                    if (!mine.Contains(cond.PlayerId))
                    {
                        bool below = Data.Players.TryGetValue(cond.PlayerId, out Player p) && p.ClubId.HasValue && lower.Contains(p.ClubId.Value);
                        cond.Fitness = Math.Min(cond.Fitness, below ? second : primera);
                    }
                }
            }

            if (rivals >= c.FullShape && full && !active)
            {
                _shape.Clear();
            }

            if (dayPassed && _pre != null && !holiday)
            {
                _pre.Load = LoadAfterDay(_pre.Load, active, focus);
            }
        }

        private float LoadAfterDay(float load, bool working, TrainingFocus focus)
        {
            PreSeasonConfig c = PreCfg;
            return load * (float)Math.Pow(working ? c.LoadKept[(int)focus] : c.SeasonLoadKept, 1f / DaysPerWeek) + (working ? c.Load[(int)focus] / DaysPerWeek : 0f);
        }

        private List<Player> FirstTeam()
        {
            List<Player> squad = Squad(Data.UserClubId);
            return squad.Count > 0 ? squad : FullRoster(Data.UserClubId);
        }

        /// <summary>Forma física media del plantel (0 a 1), sin contar el cansancio.</summary>
        public float SquadShape()
        {
            List<Player> squad = FirstTeam();
            return squad.Count == 0 ? 1f : squad.Average(p => _shape.TryGetValue(p.Id, out float s) ? s
                : OnHoliday ? 1f - HolidayLoss(p, (int)(Data.Today - _pre.HolidayStart).TotalDays) : RivalEnergyOn(Data.Today));
        }

        /// <summary>Energía media que tiene hoy el plantel descansado (0 a 1): su forma menos el cansancio de la pretemporada.</summary>
        public float SquadEnergy() => Math.Max(PreCfg.MinEnergy, SquadShape() - (_pre?.Load ?? 0f));

        /// <summary>
        /// Energía media con la que el plantel llegaría al debut si se cumple el plan, con los viajes de los torneos aceptados y sin contar el ritmo que dan los partidos.
        /// </summary>
        /// <returns>De 0 a 1; la de los rivales es <see cref="PreSeasonConfig.RivalEnergy"/>.</returns>
        public float OpenerForecast()
        {
            if (!PreSeasonActive)
            {
                return SquadEnergy();
            }

            PreSeasonConfig c = PreCfg;
            float shape = OnHoliday ? 1f - FirstTeam().Select(p => HolidayLoss(p, _pre.HolidayDays)).DefaultIfEmpty(0f).Average() : SquadShape();
            float load = OnHoliday ? 0f : _pre.Load;
            for (DateTime day = (OnHoliday ? _pre.Return : Data.Today).AddDays(1); day <= _pre.Opener; day = day.AddDays(1))
            {
                bool working = day < _pre.Opener;
                TrainingFocus focus = FocusOn(day);
                shape = AfterDays(shape, working ? c.Remaining[(int)focus] : c.SeasonRemaining, 1f);
                load = LoadAfterDay(load, working, focus) + _preCups.Count(x => x.State == PreSeasonCupState.Accepted && x.Abroad && x.FirstDay == day) * c.TravelLoad;
            }

            return Math.Max(c.MinEnergy, shape - load);
        }

        // ------------------------------------------------------------------ guardado

        private void SyncPreSeason()
        {
            if (_pre == null)
            {
                Data.Ops.Blobs.Remove(PreKey);
            }
            else
            {
                Data.Ops.Blobs[PreKey] = string.Join("|", Data.Season.ToString(Inv), _pre.HolidayStart.Ticks.ToString(Inv), _pre.Return.Ticks.ToString(Inv), _pre.Opener.Ticks.ToString(Inv),
                    _pre.Load.ToString("R", Inv), _pre.Confirmed ? "1" : "0", string.Join(",", _pre.Weeks.Select(w => ((int)w).ToString(Inv))));
            }

            if (_shape.Count == 0)
            {
                Data.Ops.Blobs.Remove(PreShapeKey);
            }
            else
            {
                Data.Ops.Blobs[PreShapeKey] = string.Join(";", _shape.OrderBy(s => s.Key).Select(s => s.Key.ToString(Inv) + "|" + s.Value.ToString("R", Inv)));
            }

            SyncPreSeasonMatches();
        }

        private void RestorePreSeason()
        {
            _pre = null;
            _shape.Clear();
            foreach (string[] f in Records(PreKey, PreFields))
            {
                if (int.Parse(f[0], Inv) != Data.Season)
                {
                    continue;
                }

                var plan = new PreSeasonPlan
                {
                    HolidayStart = new DateTime(long.Parse(f[1], Inv)), Return = new DateTime(long.Parse(f[2], Inv)), Opener = new DateTime(long.Parse(f[3], Inv)),
                    Load = float.Parse(f[4], NumberStyles.Float, Inv), Confirmed = f[5] == "1"
                };
                plan.MidYear = plan.Opener > OpenerOf(Data.Season);
                plan.Weeks.AddRange(f[6].Split(',').Select(w => (TrainingFocus)int.Parse(w, Inv)).Where(w => Enum.IsDefined(typeof(TrainingFocus), w)));
                _pre = plan.Weeks.Count > 0 ? plan : null;
            }

            foreach (string[] f in Records(PreShapeKey, PreShapeFields))
            {
                _shape[int.Parse(f[0], Inv)] = MathUtil.Clamp01(float.Parse(f[1], NumberStyles.Float, Inv));
            }

            RestorePreSeasonMatches();
            SyncWeekFocus();
        }

        // Partida guardada antes de que existiera la pretemporada, con el campeonato sin empezar: arranca con los días que quedan.
        private void StartMissingPreSeason()
        {
            if (_pre == null && HasClub && Data.Fixtures.Count > 0 && Data.Today < OpenerOf(Data.Season))
            {
                BeginPreSeason();
            }
        }
    }
}
