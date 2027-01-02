using Football.Core.Common;
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using Football.Core.MatchSim;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Une la pantalla de carrera con el núcleo: crea o carga la partida (<see cref="CareerFile"/> en la carpeta de datos del
    /// teléfono), guarda sola después de cada partido, y prepara el partido 3D del día con los equipos que arma
    /// <see cref="CareerSession"/>. El usuario siempre juega como el lado 0 del motor; si en el calendario es visitante, el
    /// informe se da vuelta antes de cargarlo. Sin lógica de juego: solo traslada pedidos y resultados.
    /// </summary>
    public sealed class CareerController
    {
        private const string TournamentFileName = "torneo.potrero";
        private static readonly string[] ConfigNames = { "career", "finance", "management", "matchsim" };

        private readonly CareerScreen _screen;
        private bool _tournament;
        private bool _userIsHome;
        private int _slot = 1;

        /// <summary>Partida en curso (null en la elección de club).</summary>
        public CareerSession Session { get; private set; }

        /// <summary>Se pidió jugar el partido de hoy en 3D.</summary>
        public bool PlayRequested { get; private set; }

        /// <summary>Se pidió ver el partido de hoy como espectador (vista táctica).</summary>
        public bool WatchRequested { get; private set; }

        /// <summary>Se pidió volver al menú principal.</summary>
        public bool ExitRequested { get; private set; }

        /// <summary>Crea el controlador.</summary>
        /// <param name="screen">Pantalla de carrera.</param>
        public CareerController(CareerScreen screen)
        {
            _screen = screen;
            _screen.HalfPlayed = () => HasHalfPlayedMatch;
        }

        /// <summary>Abre el modo (elección de club, con la opción de continuar si hay partida guardada).</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="favorite">Club preseleccionado.</param>
        public void Open(bool tournament, int favorite)
        {
            _tournament = tournament;
            Session = null;
            _screen.Configure(Configs().Career);
            if (tournament)
            {
                _screen.ShowStart(true, favorite, File.Exists(SavePath));
                return;
            }

            ShowSlots(favorite);
        }

        /// <summary>Muestra las cinco ranuras de la carrera (pasa antes la carrera única de versiones anteriores a la ranura 1).</summary>
        private void ShowSlots(int favorite)
        {
            string dir = Application.persistentDataPath;
            try
            {
                CareerSlots.MigrateLegacy(dir);
            }
            catch (IOException e)
            {
                Debug.LogWarning("Football: no se pudo pasar la carrera anterior a la ranura 1 (" + e.Message + ")");
            }

            var slots = new CareerSlotSummary[CareerSlots.Count];
            for (int i = 0; i < slots.Length; i++)
            {
                slots[i] = CareerSlots.Summarize(dir, i + 1);
            }

            _screen.ShowStart(false, favorite, false, slots);
        }

        /// <summary>Guarda en silencio (al pausar la aplicación o salir): el sistema puede cerrarla sin aviso.</summary>
        public void AutoSave() => Save(false);

        /// <summary>Vuelve a la pantalla de la partida (después del partido 3D).</summary>
        public void Resume()
        {
            if (Session.Data.Manager.Sacked)
            {
                Sack();
                return;
            }

            _screen.ShowSession(Session);
        }

        /// <summary>
        /// Aspecto del estadio del partido de hoy: la ocupación que calcula el núcleo con el precio y la importancia, los
        /// anillos según la capacidad y los andamios si hay una ampliación en obra.
        /// </summary>
        public StadiumLook MatchStadium()
        {
            Fixture f = Session?.PendingUserFixture;
            if (CareerSession.IsPreSeason(f))
            {
                float crowd = Session.PreSeasonCrowd(f, out int capacity);
                bool known = Session.PreSeasonCupOf(Session.PreSeasonMatchOf(f)) == null && Session.Data.Stadiums.ContainsKey(f.HomeClubId);
                StadiumLook look = known ? StadiumLook.From(Session.Data.Stadiums[f.HomeClubId], crowd) : new StadiumLook { Attendance = crowd, Tiers = StadiumLook.TiersFor(capacity), Capacity = capacity, Club = VenueOf(Session, f) };
                look.Name = VenueOf(Session, f);
                look.Weather = Session.ForecastOf(f).Weather;
                look.Conditions = Session.ConditionsOf(f);
                return look;
            }

            StadiumState neutral = Session?.DomesticCupStadium(f);
            if (neutral != null)
            {
                StadiumLook look = StadiumLook.From(neutral, Session.ExpectedAttendance(f), Session.ForecastOf(f).Weather);
                look.Club = neutral.Name;
                look.Conditions = Session.ConditionsOf(f);
                return look;
            }

            if (f == null || !Session.Data.Stadiums.TryGetValue(f.HomeClubId, out StadiumState stadium))
            {
                StadiumLook other = StadiumLook.Full;
                other.Conditions = f != null ? Session.ConditionsOf(f) : null;
                return other;
            }

            StadiumLook mine = StadiumLook.From(stadium, Session.ExpectedAttendance(f), Session.ForecastOf(f).Weather); // el mismo cielo que anuncia el pronóstico
            mine.Conditions = Session.ConditionsOf(f);
            return mine;
        }

        /// <summary>Dónde se juega un partido: el estadio del local, la sede del torneo de verano o, si no se conoce el estadio, el club.</summary>
        /// <param name="session">Partida.</param>
        /// <param name="f">Partido.</param>
        public static string VenueOf(CareerSession session, Fixture f)
        {
            PreSeasonCup cup = session.PreSeasonCupOf(session.PreSeasonMatchOf(f));
            StadiumState neutral = session.DomesticCupStadium(f);
            if (neutral != null) return neutral.Name + " · " + Locale.Get("career.neutral_venue");
            return cup != null ? Locale.Get("pre.place." + cup.Key)
                : session.Data.Stadiums.TryGetValue(f.HomeClubId, out StadiumState stadium) ? stadium.Name : session.Data.Club(f.HomeClubId).Name;
        }

        /// <summary>Oculta la pantalla.</summary>
        public void Hide() => _screen.Hide();

        /// <summary>Procesa la pantalla y sus pedidos.</summary>
        public void Update()
        {
            PlayRequested = false;
            WatchRequested = false;
            ExitRequested = false;
            _screen.Update();
            switch (_screen.Action)
            {
                case CareerAction.NewGame:
                    _slot = _screen.ChosenSlot;
                    StartNew(_screen.ChosenTeam, _screen.Manager, _screen.PrimeraSize, _screen.AllClubs, _screen.Country);
                    break;
                case CareerAction.InternationalJob:
                    MoveToInternationalJob(_screen.InternationalJobClub);
                    break;
                case CareerAction.Sacked:
                    Sack();
                    break;
                case CareerAction.LoadGame:
                    _slot = _screen.ChosenSlot;
                    Load();
                    break;
                case CareerAction.DeleteSlot:
                    DeleteSlot(_screen.ChosenSlot);
                    break;
                case CareerAction.Play:
                    PlayRequested = Session?.PendingUserFixture != null;
                    break;
                case CareerAction.Watch:
                    WatchRequested = Session?.PendingUserFixture != null;
                    break;
                case CareerAction.AutoSave:
                    Save(false);
                    break;
                case CareerAction.Save:
                    Save(true);
                    break;
                case CareerAction.Exit:
                    if (Session != null)
                    {
                        Save(false);
                    }

                    ExitRequested = true;
                    break;
            }
        }

        // ------------------------------------------------------------------ partido 3D

        /// <summary>Camiseta elegida para el partido de hoy en la pantalla previa: 0 titular, 1 alternativa.</summary>
        public int KitChoice => _screen.KitChoice;

        /// <summary>Pateadores elegidos para la tanda de penales (identificadores en orden; los cinco primeros son los designados).</summary>
        public int[] ShootoutOrder => Session != null ? Session.EffectivePenaltyOrder().ToArray() : null;

        /// <summary>Camiseta del rival elegida en la pantalla previa: 0 titular, 1 alternativa.</summary>
        public int RivalKitChoice => _screen.RivalKitChoice;

        /// <summary>El partido de hoy es una eliminatoria (copa o fase final): un empate a los 90 minutos va a la prórroga y después a los penales.</summary>
        public bool MatchIsKnockout => Session != null && Session.PendingKnockout;

        /// <summary>Goles de ventaja de la persona de la ida de la serie (en la vuelta de una eliminatoria continental): el global decide la prórroga y los penales.</summary>
        public int AggregateLead => Session != null ? Session.PendingAggregateLead : 0;

        /// <summary>Título que gana el club del usuario si el partido de hoy termina así, o null si no da ninguno.</summary>
        /// <param name="goals">Goles del usuario.</param>
        /// <param name="against">Goles del rival.</param>
        /// <param name="penalties">Penales convertidos por el usuario en la tanda.</param>
        /// <param name="penaltiesAgainst">Penales convertidos por el rival.</param>
        public string TitleWith(int goals, int against, int penalties, int penaltiesAgainst)
        {
            string title = Session?.TitleWith(goals, against, penalties, penaltiesAgainst);
            return title != null && title.StartsWith("pre.cup.", StringComparison.Ordinal) ? Locale.Get(title) : title; // los torneos de verano traen la clave de su nombre
        }

        /// <summary>
        /// Texto de la prórroga y de la tanda del último partido jugado (vacío si se definió en los 90 minutos): tanda con cada disparo,
        /// su pateador y el ganador. Se pide después de <see cref="CompleteMatch"/>.
        /// </summary>
        public string ShootoutText()
        {
            ShootoutResult r = Session?.LastShootout;
            if (r == null)
            {
                return string.Empty;
            }

            Club homeClub = Session.Data.Club(Session.LastShootoutHomeClubId), awayClub = Session.Data.Club(Session.LastShootoutAwayClubId);
            if (homeClub == null || awayClub == null)
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder();
            sb.Append(Locale.Get("shootout.title")).Append(": ").Append(CareerText.Format("shootout.penalties", r.HomeGoals, r.AwayGoals)).Append('\n');
            foreach (ShootoutKick k in r.Kicks)
            {
                string surname = Session.Data.Players.TryGetValue(k.PlayerId, out Football.Core.Domain.Player p) ? p.LastName : Locale.Get("shootout.unknown_taker");
                sb.Append(k.Team == 0 ? homeClub.ShortName : awayClub.ShortName).Append(' ').Append(k.Number).Append(". ")
                    .Append(surname).Append(" — ").Append(Locale.Get(k.Scored ? "shootout.kick_ok" : "shootout.kick_miss")).Append('\n');
            }

            sb.Append(CareerText.Format("shootout.winner", (r.Winner == 0 ? homeClub : awayClub).Name));
            return sb.ToString();
        }

        /// <summary>El usuario juega de local el partido preparado con <see cref="PrepareMatch"/>.</summary>
        public bool UserIsHome => _userIsHome;

        /// <summary>
        /// Arma los dos equipos del partido de hoy para el motor 3D: el del usuario primero. Devuelve también las definiciones
        /// del archivo de equipos (nombres y camisetas).
        /// </summary>

        public void PrepareMatch(out MatchTeamSetup user, out MatchTeamSetup rival, out TeamDefinition userTeam, out TeamDefinition rivalTeam)
        {
            Session.PrepareUserMatch(out MatchTeamSetup home, out MatchTeamSetup away);
            Fixture f = Session.PendingUserFixture;
            _userIsHome = f.HomeClubId == Session.Data.UserClubId;
            user = _userIsHome ? home : away;
            rival = _userIsHome ? away : home;
            userTeam = Definition(Session.Data.UserClubId);
            rivalTeam = Definition(_userIsHome ? f.AwayClubId : f.HomeClubId);
        }

        /// <summary>A qué partido de la partida corresponde el que se va a jugar, para poder retomarlo.</summary>
        public MatchBookmark Bookmark() => new MatchBookmark
        {
            Mode = _tournament ? BookmarkMode.Tournament : BookmarkMode.Career, Slot = _tournament ? 0 : _slot,
            FixtureId = Session.PendingUserFixture.Id, Date = Session.PendingUserFixture.Date.Ticks,
            DirectPenalties = Session.CopaArgentinaMatch(Session.PendingUserFixture)
        };

        /// <summary>El partido a medias es el que toca jugar hoy en esta partida.</summary>
        public bool HasHalfPlayedMatch => MatchResume.IsNext(_tournament, _slot, Session);

        /// <summary>El partido a medias de esta partida (ver <see cref="HasHalfPlayedMatch"/>).</summary>
        public MatchBookmark HalfPlayedMatch => MatchResume.Of(_tournament, _slot);

        /// <summary>Abre la partida guardada a la que pertenece un partido a medias.</summary>
        /// <param name="match">Partido a medias.</param>
        /// <returns>Falso si la partida ya no está o no es ese el partido que le toca.</returns>
        public bool Reopen(MatchBookmark match)
        {
            _tournament = match.Mode == BookmarkMode.Tournament;
            _slot = match.Slot;
            Session = null;
            _screen.Configure(Configs().Career);
            Load();
            return HasHalfPlayedMatch;
        }

        /// <summary>Carga el resultado del partido jugado en 3D y guarda.</summary>
        /// <param name="report">Informe del motor (lado 0 = usuario).</param>
        public void CompleteMatch(MatchReport report)
        {
            Session.CompleteUserMatch(_userIsHome ? report : Swapped(report));
            Save(false);
        }

        /// <summary>El usuario salió y dejó el partido pendiente: avisa cómo seguirlo.</summary>
        public void LeaveMatchPending()
        {
            if (HasHalfPlayedMatch)
            {
                _screen.SetStatus(string.Format(Locale.Get("career.left_pending"), HalfPlayedMatch.Minute));
            }
        }

        /// <summary>El usuario abandonó el partido: el resultado se simula para que la temporada siga.</summary>
        public void AbandonMatch()
        {
            if (Session?.PendingUserFixture != null)
            {
                Session.SimulateUserMatch();
                _screen.SetStatus(Locale.Get("career.abandoned"));
                Save(false);
            }
        }

        private static MatchReport Swapped(MatchReport report)
        {
            TeamReport first = report.Teams[0];
            report.Teams[0] = report.Teams[1];
            report.Teams[1] = first;
            for (int i = 0; i < report.Shots.Count; i++)
            {
                ShotRecord s = report.Shots[i];
                s.Team = 1 - s.Team;
                report.Shots[i] = s;
            }

            if (report.Shootout != null)
            {
                // La tanda también se jugó con el usuario como lado 0: se pasa a local y visitante.
                (report.Shootout.HomeGoals, report.Shootout.AwayGoals) = (report.Shootout.AwayGoals, report.Shootout.HomeGoals);
                foreach (ShootoutKick kick in report.Shootout.Kicks)
                {
                    kick.Team = 1 - kick.Team;
                }
            }

            return report;
        }

        private TeamDefinition Definition(int clubId)
        {
            string name = Session.Data.Club(clubId).Name;
            TeamDefinition found = Array.Find(TeamCatalog.AllTeams, t => t.Name == name);
            return found ?? CareerPage.ForeignKits.TeamFor(name, Session.Data.Club(clubId).ShortName);
        }

        // ------------------------------------------------------------------ partida

        private string SavePath => _tournament
            ? Path.Combine(Application.persistentDataPath, TournamentFileName)
            : CareerSlots.PathOf(Application.persistentDataPath, _slot);

        // Despido: en la carrera se sigue sin club, desde el mercado de técnicos; en un torneo suelto no hay adónde ir y la partida termina.
        private void Sack()
        {
            if (Session != null && !Session.Data.TournamentOnly)
            {
                _screen.ShowSession(Session); // la carrera sigue: se abre el mercado de técnicos, con las ofertas que haya o sin club
                return;
            }

            EndCareer();
        }

        private void EndCareer()
        {
            string club = Session.Data.Club(Session.Data.UserClubId).Name;
            try
            {
                File.Delete(SavePath);
            }
            catch (IOException e)
            {
                Debug.LogWarning("Football: no se pudo borrar la partida (" + e.Message + ")");
            }

            Session = null;
            MatchResume.DropStale(_tournament, _slot, null);
            if (_tournament)
            {
                _screen.ShowStart(true, 0, false);
            }
            else
            {
                ShowSlots(0);
            }

            _screen.SetStatus(string.Format(NumberText.Format, Locale.Get("career.sacked_end"), club));
        }

        private void DeleteSlot(int slot)
        {
            try
            {
                CareerSlots.Delete(Application.persistentDataPath, slot);
                MatchResume.DropStale(false, slot, null);
                ShowSlots(0);
                _screen.SetStatus(string.Format(NumberText.Format, Locale.Get("slots.deleted"), slot));
            }
            catch (IOException e)
            {
                Debug.LogException(e);
                _screen.SetStatus(string.Format(NumberText.Format, Locale.Get("career.save_failed"), e.Message));
            }
        }

        private void StartNew(int teamIndex, ManagerProfile manager, int primeraSize, bool allClubs, string country)
        {
            try
            {
                TeamDatabase db = allClubs && !_tournament ? TeamCatalog.VintageDatabase : TeamCatalog.Database;
                int seed = (int)(DateTime.Now.Ticks & int.MaxValue);
                Session = CareerSession.NewGame(db, teamIndex < 0 ? null : TeamCatalog.AllTeams[teamIndex].Name, DateTime.Now.Year, seed, Configs(), _tournament,
                    _tournament ? null : manager, _tournament || country != null ? 0 : primeraSize, country);
                Session.SetMarketTeams(TeamCatalog.AllTeams); // con una sola división, también los del Nacional B
                _screen.ShowSession(Session);
                Save(false);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _screen.SetStatus(e.Message);
            }
        }

        private void MoveToInternationalJob(int clubId)
        {
            try
            {
                CareerSession next = Session.MoveToInternationalJob(TeamCatalog.VintageDatabase, clubId);
                if (next == null)
                {
                    _screen.SetStatus(Locale.Get("jobs.move_failed"));
                    return;
                }

                Session = next;
                _screen.ShowSession(Session);
                Save(false);
                _screen.SetStatus(CareerText.Format("jobs.accepted", Session.Data.Club(Session.Data.UserClubId).Name));
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _screen.SetStatus(Locale.Get("jobs.move_failed"));
            }
        }

        private void Load()
        {
            try
            {
                CareerData data = CareerFile.Load(SavePath);
                if (data == null)
                {
                    return;
                }

                Session = new CareerSession(data, Configs());
                Session.LearnRivalries(TeamCatalog.Database.Rivalries);
                Session.SetMarketTeams(TeamCatalog.AllTeams); // rivales de copa con plantel real y clubes a los que se les puede comprar
                _screen.ShowSession(Session);
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _screen.SetStatus(string.Format(NumberText.Format, Locale.Get("career.save_failed"), e.Message));
            }
        }

        private void Save(bool announce)
        {
            if (Session == null)
            {
                return;
            }

            try
            {
                Session.SyncData();
                CareerFile.Save(SavePath, Session.Data);
                MatchResume.DropStale(_tournament, _slot, Session); // se jugó o se simuló: el partido a medias ya no va
                if (announce)
                {
                    _screen.SetStatus(Locale.Get("career.saved"));
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                _screen.SetStatus(string.Format(NumberText.Format, Locale.Get("career.save_failed"), e.Message));
            }
        }

        /// <summary>Parámetros de la carrera leídos de <c>Resources</c> (copias de <c>Data/balance</c>); si falta uno, los de fábrica.</summary>
        internal static CareerConfigs Configs()
        {
            var configs = new CareerConfigs { Match = BalanceConfig.Create() };
            configs.Report = configs.Match.Report;
            object[] targets = { configs.Career, configs.Finance, configs.Management, configs.Sim };
            for (int i = 0; i < ConfigNames.Length; i++)
            {
                TextAsset text = Resources.Load<TextAsset>(ConfigNames[i]);
                if (text == null)
                {
                    continue;
                }

                try
                {
                    JsonUtility.FromJsonOverwrite(text.text, targets[i]);
                }
                catch (Exception e)
                {
                    Debug.LogWarning("Football: no se pudo leer " + ConfigNames[i] + ".json (" + e.Message + "); se usan los valores de fábrica");
                }
            }

            configs.Content = LoadContent();
            configs.Stadiums = StadiumLook.Styles;
            return configs;
        }

        /// <summary>Eventos inesperados y sponsors (<c>Resources/events.json</c> y <c>sponsors.json</c>); si falta uno, esa parte queda vacía.</summary>
        private static CareerContent LoadContent()
        {
            var content = new CareerContent();
            try
            {
                TextAsset events = Resources.Load<TextAsset>("events");
                if (events != null)
                {
                    content.Events = JsonUtility.FromJson<EventsFile>(events.text).events;
                }

                TextAsset sponsors = Resources.Load<TextAsset>("sponsors");
                if (sponsors != null)
                {
                    content.Sponsors = JsonUtility.FromJson<SponsorsFile>(sponsors.text).sponsors;
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("Football: no se pudieron leer los eventos o sponsors (" + e.Message + ")");
            }

            return content;
        }
    }
}
