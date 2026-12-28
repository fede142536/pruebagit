using Football.Core.Common;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>Lo que pidió la persona en la pantalla de carrera este fotograma.</summary>
    public enum CareerAction
    {
        /// <summary>Nada.</summary>
        None,
        /// <summary>Empezar una partida nueva con el DT y el club elegidos.</summary>
        NewGame,
        /// <summary>Seguir la partida de la ranura elegida.</summary>
        LoadGame,
        /// <summary>Empezar una carrera nueva en una ranura libre (sigue la creación del DT).</summary>
        NewInSlot,
        /// <summary>Borrar la partida de la ranura elegida.</summary>
        DeleteSlot,
        /// <summary>Volver de la creación del DT a la lista de ranuras.</summary>
        BackToSlots,
        /// <summary>Jugar en 3D el partido de hoy.</summary>
        Play,
        /// <summary>Ver en 3D el partido de hoy como espectador (vista táctica: la IA juega por los dos equipos).</summary>
        Watch,
        /// <summary>Guardar.</summary>
        Save,
        /// <summary>Guardar en silencio (tras avanzar un día, un evento o un sponsor).</summary>
        AutoSave,
        /// <summary>Volver al menú principal.</summary>
        Exit,
        /// <summary>Del DT a la elección de club (la resuelve la pantalla).</summary>
        PickClub,
        /// <summary>De la elección de club al DT (la resuelve la pantalla).</summary>
        BackToManager,
        /// <summary>La directiva despidió al DT: se abre el mercado de técnicos y la carrera sigue.</summary>
        Sacked
    }

    /// <summary>
    /// Contenedor del Modo Carrera y del Torneo, armado con UiKit (sin EventSystem) y dentro del área segura. Para una
    /// carrera nueva muestra la creación del DT y la elección de club; durante la partida, una barra de cinco botones abajo
    /// (Central, Plantilla y Táctica, Mercado y Ojeo, Oficina y Objetivos, Finanzas y Estadio) y la cabecera con guardar y
    /// salir. El Torneo usa su elección de club simple y solo Central y Plantilla. No tiene lógica de juego: todo lo hace
    /// <see cref="CareerSession"/>; cada sección es una <see cref="CareerPage"/> (salvo Plantilla y Mercado, que viven acá).
    /// </summary>
    public sealed class CareerScreen : MenuScreenBase, ICareerHost
    {
        private const long Million = 1_000_000;
        private const int SquadRows = 13;
        private const int MarketRows = 11;
        private const int OfferRows = 3;
        private const float FeeStep = 0.1f;
        private const int Sections = 5;
        private const int BarColorOffset = 1; // las pestañas empiezan en el azul del mosaico
        private const int MaxContractYears = 5; // igual que CareerConfig.MaxContractYears
        // Menú de secciones arriba (junto a Guardar y Salir); abajo quedan solo la cabecera del club y la línea de estado.
        private const float BadgeSize = 34f;
        private const float BarY = 1030f, BarHeight = 84f, BarStep = 262f, BarLeft = 40f;
        private const float HeaderY = 24f, StatusY = 23f, StartStatusY = 175f;
        private const float StatusX = 1515f, StatusWidth = 730f, StartStatusWidth = 890f, StatusHeight = 40f; // el pie: a la izquierda el club, a la derecha el aviso, sin pisarse
        // Plantilla y Mercado se diseñaron para toda la pantalla: se achican para dejar lugar a la cabecera y la barra.
        private const float SectionScale = 0.885f;
        private static readonly Vector2 SectionOffset = new Vector2(960f * (1f - SectionScale), 100f);
        private static readonly Vector2 Centre = new Vector2(960f, 540f);

        private readonly Dictionary<string, string> _newsTemplates;
        private readonly Text _header;
        private readonly Text _status;
        private readonly UiButton[] _bar = new UiButton[Sections];
        private readonly UiButton _save, _exit;
        private readonly Transform _squadPanel, _marketPanel;
        private readonly ManagerCreationScreen _managerPage;
        private readonly CareerClubSelectScreen _clubPage;
        private readonly CareerSlotsScreen _slotsPage;
        private readonly CareerHubScreen _hub;
        private readonly CareerObjectivesScreen _office;
        private readonly CareerFinanceScreen _finance;
        private readonly CareerStadiumScreen _stadium;
        private readonly CareerLineupScreen _lineup;
        private readonly CareerCalendarScreen _calendar;
        private readonly CareerHistoryScreen _history;
        private readonly CareerStandingsScreen _standings;
        private readonly CareerTrainingScreen _training;
        private readonly CareerJobsScreen _jobs;
        private readonly CareerReportScreen _reports;
        private readonly CareerMedicalScreen _medical;
        private readonly CareerDressingScreen _dressing;
        private readonly CareerAgentsScreen _agents;
        private readonly CareerShortlistScreen _shortlist;
        private readonly CareerTransferLogScreen _transferLog;
        private readonly CareerWorldLeaguesScreen _world;
        private readonly CareerPreSeasonScreen _preSeason;
        private readonly CareerRecruitingScreen _recruiting;
        private readonly CareerAssistantScreen _assistant;
        private readonly CareerProjectsScreen _projects;
        private readonly CareerWorksScreen _works;
        private readonly CareerRecapScreen _recap;
        private readonly CareerStatsScreen _stats;
        private readonly CareerTileMenu _menu;
        private readonly CareerNotificationsScreen _notifications;
        private readonly CareerMatchOptionsScreen _matchOptions;
        private readonly NewsToast _toast;
        private readonly Image _badge;
        private readonly Text _badgeText;
        private int _newsSeen, _unreadNews;
        private const int MaxToasts = 3;
        private readonly Queue<NewsItem> _toastQueue = new Queue<NewsItem>(); // novedades que faltan anunciar: salen de a una, ninguna se pisa
        private int _toastSummary; // si se juntan muchas (por ejemplo, al simular un mes), un solo aviso dice cuántas hay
        private readonly CareerInboxScreen _inboxPage;
        private readonly CareerContractsScreen _contracts;
        private readonly CareerTransfersScreen _transfers;
        private readonly CareerReserveScreen _reserve;
        private readonly SponsorSelectionUI _sponsor;
        private readonly ReleaseDialog _releaseDialog;
        private readonly ShirtNumberDialog _numberDialog;
        private UiButton _releaseButton;
        private readonly EventPopupUI _popup;
        private CareerSession _session;
        private PlayerCardPanel _card;
        private CareerSection _section;
        private CareerPage _startPage;
        private Vector2 _shift;
        private float _scale = 1f;

        /// <summary>Acción pedida este fotograma.</summary>
        public CareerAction Action { get; private set; }

        /// <inheritdoc />
        public System.Func<bool> HalfPlayed { get; set; } = () => false;

        /// <inheritdoc />
        public GameSettings Settings { get; }

        /// <summary>Club elegido para la partida nueva (índice de <see cref="TeamCatalog.Teams"/>).</summary>
        public int ChosenTeam { get; private set; }

        /// <summary>Clubes de Primera elegidos para la partida nueva (0 = una sola división con todos).</summary>
        public int PrimeraSize { get; private set; }

        /// <summary>País de la liga del torneo nuevo; null en la argentina (la carrera siempre lo es).</summary>
        public string Country { get; private set; }

        /// <summary>true = «Fútbol vintage» (Primera de 20 + Nacional de 29); false = el modo clásico de 30 clubes.</summary>
        public bool Vintage { get; private set; }

        /// <summary>DT de la partida nueva (null en el Torneo).</summary>
        public ManagerProfile Manager { get; private set; }

        /// <inheritdoc />
        public CareerSession Session => _session;

        /// <inheritdoc />
        public PointerInput Input => Pointers;

        // plantel
        private GameObject _alert;
        private Text _alertText;
        private TextGrid _squad;
        private UiButton _cardButton, _numberButton;
        private int _squadSelected; // jugador marcado en el plantel (para ver su ficha o cambiarle el dorsal)
        private UiButton _squadPrev, _squadNext;
        private Text _squadPage;
        private int _squadOffset;
        private UiButton _filterPosition, _filterNation;
        private int _positionFilter, _nationFilter, _sortColumn = -1;
        private bool _sortDescending;
        private List<Player> _squadView = new List<Player>();
        private static readonly string[] PositionGroups = { "all", "gk", "def", "mid", "att" };
        private readonly Text[] _tactic = new Text[6];
        private UiButton _openLineup, _openContracts, _openTransfers, _openReserve, _loanRequest, _loanBuyRequest;

        // mercado
        private CareerMarketFilters _filters;
        private PickerDialog _picker;
        private Transform _resultsPanel;
        private UiButton _openFilters, _openShortlist, _resultsPrev, _resultsNext;
        private Text _resultsTitle, _resultsPage, _targetName, _targetInfo, _targetScouting;
        private int _marketOffset;
        private bool _returnToResults; // se salió de la lista de jugadores a la de ojeo o a los traspasos
        private string _marketTitle = string.Empty;
        private TextGrid _results;
        private readonly List<Player> _found = new List<Player>();
        private int _selected = -1;
        private long _fee;
        private UiButton _scout, _watch, _feeMinus, _feePlus, _offer, _clause;
        private UiButton _signFree, _signYears, _signRole;
        private Text _negWage;
        private int _negPlayer;           // jugador libre al que se le está ofreciendo (al cambiar, se parte de lo que pide)
        private long _negWageValue;
        private PlayingTimePromise _negRole;
        private int _signYearsValue = 3;
        private Text _feeText;
        private readonly Text[] _offerLines = new Text[OfferRows];
        private readonly UiButton[] _review = new UiButton[OfferRows], _accept = new UiButton[OfferRows], _reject = new UiButton[OfferRows];

        // inicio del Torneo

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerScreen(Transform parent, PointerInput pointers, GameSettings settings) : base(parent, pointers, "CarreraUI")
        {
            Settings = settings;
            _newsTemplates = LoadNews();
            _header = UiKit.Label(Root, "Cabecera", new Vector2(590f, HeaderY), new Vector2(1080f, 36f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _status = UiKit.Label(Root, "Estado", new Vector2(StatusX, StatusY), new Vector2(StatusWidth, StatusHeight), string.Empty, 25, UiTheme.AccentText, TextAnchor.MiddleRight); // en la línea de pie, a la derecha: no pisa los botones
            _save = UiKit.Button(Root, "Guardar", new Vector2(1632f, 1030f), new Vector2(160f, 76f), Locale.Get("career.save"), 25, UiTheme.Accent);
            _save.Label.color = UiTheme.OnAccent; // GUARDAR relleno de acento con texto oscuro; SALIR con borde (barra del diseño)
            _exit = UiKit.Button(Root, "Salir", new Vector2(1797f, 1030f), new Vector2(150f, 76f), Locale.Get("career.exit"), 25, UiTheme.Button);

            BuildAlert();
            _hub = new CareerHubScreen(Root, this);
            _squadPanel = SectionGroup("Plantilla");
            BuildSquad(_squadPanel);
            _marketPanel = SectionGroup("Mercado");
            BuildMarket(_marketPanel);
            _office = new CareerObjectivesScreen(Root, this);
            _finance = new CareerFinanceScreen(Root, this);
            _stadium = new CareerStadiumScreen(Root, this);
            _lineup = new CareerLineupScreen(Root, this);
            _calendar = new CareerCalendarScreen(Root, this);
            _history = new CareerHistoryScreen(Root, this);
            _standings = new CareerStandingsScreen(Root, this);
            _training = new CareerTrainingScreen(Root, this);
            _jobs = new CareerJobsScreen(Root, this);
            _reports = new CareerReportScreen(Root, this);
            _medical = new CareerMedicalScreen(Root, this);
            _dressing = new CareerDressingScreen(Root, this);
            _agents = new CareerAgentsScreen(Root, this);
            _shortlist = new CareerShortlistScreen(Root, this);
            _transferLog = new CareerTransferLogScreen(Root, this);
            _world = new CareerWorldLeaguesScreen(Root, this);
            _preSeason = new CareerPreSeasonScreen(Root, this, (title, options, picked, chosen) => _picker.Show(title, options, picked, chosen));
            _recruiting = new CareerRecruitingScreen(Root, this);
            _assistant = new CareerAssistantScreen(Root, this);
            _projects = new CareerProjectsScreen(Root, this);
            _works = new CareerWorksScreen(Root, this);
            _recap = new CareerRecapScreen(Root, this);
            _stats = new CareerStatsScreen(Root, this);
            _menu = new CareerTileMenu(Root, this);
            _notifications = new CareerNotificationsScreen(Root, this);
            _inboxPage = new CareerInboxScreen(Root, this);
            _matchOptions = new CareerMatchOptionsScreen(Root, this);
            _contracts = new CareerContractsScreen(Root, this);
            _transfers = new CareerTransfersScreen(Root, this);
            _reserve = new CareerReserveScreen(Root, this);
            _sponsor = new SponsorSelectionUI(Root, this);
            for (int i = 0; i < Sections; i++)
            {
                _bar[i] = UiKit.Button(Root, "Seccion" + i, new Vector2(BarLeft + BarStep * 0.5f + i * BarStep, BarY), new Vector2(BarStep - 10f, BarHeight),
                    Locale.Get("career.section." + i), 20, UiTheme.Button);
            }

            _badge = UiKit.Panel(Root, "InsigniaNoticias", new Vector2(BarLeft + BarStep - 30f, BarY + BarHeight * 0.5f - 6f), new Vector2(BadgeSize, BadgeSize), UiTheme.Warning, true);
            _badgeText = UiKit.Label(Root, "InsigniaNoticiasTexto", new Vector2(BarLeft + BarStep - 30f, BarY + BarHeight * 0.5f - 6f), new Vector2(BadgeSize, BadgeSize), string.Empty, 23, Color.black);
            _badge.gameObject.SetActive(false);
            _badgeText.gameObject.SetActive(false);
            _popup = new EventPopupUI(Root, this) { Closed = OnPopupClosed }; // después de la barra: su velo también tapa las pestañas
            _toast = new NewsToast(Root);
            _releaseDialog = new ReleaseDialog(Root) { Released = OnSquadChanged };
            _numberDialog = new ShirtNumberDialog(Root) { Changed = OnSquadChanged };
            _picker = new PickerDialog(Root);
            _lineup.CreatePicker(Root);
            _managerPage = new ManagerCreationScreen(Root, this);
            _clubPage = new CareerClubSelectScreen(Root, this, (title, options, picked, chosen) => _picker.Show(title, options, picked, chosen));
            _slotsPage = new CareerSlotsScreen(Root, this);
            _card = new PlayerCardPanel(parent);
        }

        private Transform SectionGroup(string name)
        {
            Transform t = CareerPage.CreateGroup(Root, name);
            t.localScale = new Vector3(SectionScale, SectionScale, 1f);
            ((RectTransform)t).anchoredPosition = SectionOffset;
            t.gameObject.SetActive(false);
            return t;
        }

        /// <summary>Del área de diseño a las coordenadas de Plantilla y Mercado (achicadas).</summary>
        private static Vector2 InSection(Vector2 p) => (p - SectionOffset) / SectionScale;

        /// <summary>Parámetros de la carrera (directiva, precios), para las pantallas que los describen.</summary>
        public void Configure(CareerConfig config)
        {
            CareerText.UseCurrency(config.DefaultCurrency, config.PesosPerDollar); // antes de abrir una carrera también se muestran montos
            _clubPage.Configure(config);
            _office.Configure(config);
            _projects.Configure(config);
            _finance.Configure(config);
        }

        // ------------------------------------------------------------------ ciclo

        /// <summary>Muestra el comienzo: creación del DT (carrera) o elección de club (torneo), con «continuar» si hay partida.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="favorite">Club preseleccionado.</param>
        /// <param name="hasSave">Torneo: hay una partida guardada para continuar.</param>
        /// <param name="slots">Carrera: resumen de cada ranura (null en el Torneo).</param>
        public void ShowStart(bool tournament, int favorite, bool hasSave, CareerSlotSummary[] slots = null)
        {
            _session = null;
            Manager = null;
            ChosenTeam = Mathf.Clamp(favorite, 0, TeamCatalog.ClassicCount - 1);
            HideSections();
            SetTopBarVisible(false);
            _status.text = string.Empty;
            _status.rectTransform.anchoredPosition = new Vector2(Centre.x, StartStatusY); // sobre los botones de abajo
            _status.rectTransform.sizeDelta = new Vector2(StartStatusWidth, StatusHeight);
            _status.alignment = TextAnchor.MiddleCenter;
            _status.transform.SetAsLastSibling(); // los marcos de las páginas de inicio no deben tapar los avisos
            _clubPage.UseFor(tournament, hasSave);
            _clubPage.Select(ChosenTeam);
            if (tournament)
            {
                ShowStartPage(_clubPage); // la misma ficha que en la carrera (D-301)
            }
            else
            {
                _managerPage.Reset(TeamCatalog.Teams[ChosenTeam]);
                _slotsPage.Set(slots);
                ShowStartPage(_slotsPage);
            }

            Show();
        }

        private void ShowStartPage(CareerPage page)
        {
            _slotsPage.SetVisible(page == _slotsPage);
            _managerPage.SetVisible(page == _managerPage);
            _clubPage.SetVisible(page == _clubPage);
            _startPage = page;
        }

        /// <summary>Muestra la partida en curso.</summary>
        /// <param name="session">Sesión.</param>
        public void ShowSession(CareerSession session)
        {
            if (session != _session)
            {
                _hub.ResetTransient(); // la tarjeta de modo y las ceremonias de otra partida no se heredan
            }

            _session = session;
            CareerText.UseCurrency(session.Currency, session.PesosPerDollar);
            _newsSeen = session.Inbox.Chronological.Count;   // lo que ya hay no es «nuevo»: solo avisan las noticias que lleguen de ahora en más
            _toastSummary = 0;
            _toastQueue.Clear();
            _toast.Hide();
            _slotsPage.SetVisible(false);
            _managerPage.SetVisible(false);
            _clubPage.SetVisible(false);
            _startPage = null;
            _status.rectTransform.anchoredPosition = new Vector2(StatusX, StatusY);
            _status.rectTransform.sizeDelta = new Vector2(StatusWidth, StatusHeight);
            _status.alignment = TextAnchor.MiddleRight;
            SetTopBarVisible(true);
            Open(session.Sponsors.NeedsChoice ? CareerSection.Sponsor : CareerSection.Hub); // al empezar (y cada temporada) se elige el sponsor
            Show();
            CheckPopups();
        }

        private void OnPopupClosed()
        {
            Refresh(); // la decisión cambió moral, caja y buzón: se redibuja lo que se ve (y se muestra el próximo popup)
            Action = CareerAction.AutoSave;
        }

        /// <inheritdoc />
        public int KitChoice { get; set; }

        /// <inheritdoc />
        public int RivalKitChoice { get; set; }

        private CareerSection? _back;

        /// <inheritdoc />
        public void OpenFrom(CareerSection section, CareerSection back)
        {
            Open(section);
            _back = back; // después de Open: abrir otra sección no debe borrar el destino de vuelta
        }

        /// <inheritdoc />
        public void OpenMatchLineup(CareerSection back)
        {
            _lineup.ForTheMatch = true;
            OpenFrom(CareerSection.Lineup, back);
        }

        /// <inheritdoc />
        public void OpenStadium(Football.Core.Management.RemodelCategory category, CareerSection back)
        {
            _stadium.ShowCategory(category);
            OpenFrom(CareerSection.Stadium, back);
        }

        /// <inheritdoc />
        public void ShowPlayerCard(int playerId) => _card.Show(_session.Card(playerId));

        /// <inheritdoc />
        public void OpenFacilities(CareerSection back)
        {
            _finance.ShowBudget();
            OpenFrom(CareerSection.Finance, back);
        }

        /// <inheritdoc />
        public CareerSection TakeBack(CareerSection fallback)
        {
            CareerSection target = _back ?? fallback;
            _back = null;
            return target;
        }

        /// <inheritdoc />
        public bool PopupVisible => _popup != null && _popup.Visible;

        /// <inheritdoc />
        public void CheckPopups()
        {
            if (_session == null || _popup.Visible)
            {
                return;
            }

            RescissionNotice notice = _session.Sponsors.TakeRescission();
            if (notice != null)
            {
                _popup.ShowRescission(notice);
            }
            else if (_session.PendingEvent != null)
            {
                _popup.ShowEvent(_session.PendingEvent);
            }
        }

        /// <summary>Mensaje en la línea de estado de abajo.</summary>
        public void SetStatus(string text)
        {
            _status.text = text ?? string.Empty;
            _statusTime = _status.text.Length > 0 ? StatusSeconds : 0f;
        }

        /// <summary>Cartel de alerta en el centro de la pantalla (contorno ámbar); se cierra con un toque.</summary>
        /// <param name="text">Mensaje.</param>
        public void ShowAlert(string text)
        {
            _alertText.text = text;
            _alert.SetActive(true);
            _alert.transform.SetAsLastSibling();
        }

        // El cupo de extranjeros no deja fichar: cuántos hay, cuál es el máximo y cuántos se tienen que ir para que entre uno.
        private void ShowQuotaAlert()
        {
            int foreigners = _session.ForeignCount(_session.Data.UserClubId), max = _session.MaxForeigners;
            ShowAlert(Format("alert.foreign_quota", max, foreigners, Math.Max(1, foreigners - max + 1)));
        }

        private void BuildAlert()
        {
            var go = new GameObject("Alerta", typeof(RectTransform));
            go.transform.SetParent(Root, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = UiKit.Reference;
            rect.anchoredPosition = Vector2.zero;
            rect.pivot = Vector2.zero;
            _alert = go;
            UiKit.Panel(go.transform, "Velo", UiKit.Reference * 0.5f, UiKit.FullScreenSize, new Color(0f, 0f, 0f, 0.6f));
            UiKit.Panel(go.transform, "Borde", new Vector2(960f, 540f), new Vector2(1000f, 360f), UiTheme.Amber);
            UiKit.Panel(go.transform, "Fondo", new Vector2(960f, 540f), new Vector2(992f, 352f), UiTheme.Card);
            UiKit.Label(go.transform, "Titulo", new Vector2(960f, 650f), new Vector2(900f, 60f), Locale.Get("alert.title"), 40, UiTheme.Amber);
            _alertText = UiKit.Label(go.transform, "Texto", new Vector2(960f, 540f), new Vector2(900f, 150f), string.Empty, 28, UiTheme.Text);
            _alertText.horizontalOverflow = HorizontalWrapMode.Wrap;
            UiKit.Label(go.transform, "Cerrar", new Vector2(960f, 435f), new Vector2(900f, 40f), Locale.Get("alert.tap_to_close"), 23, UiTheme.TextDim);
            go.SetActive(false);
        }

        /// <summary>Ranura de la carrera que se crea, se continúa o se borra (1 a <see cref="CareerSlots.Count"/>).</summary>
        public int ChosenSlot { get; private set; } = 1;

        /// <inheritdoc />
        public void SelectSlot(int slot, CareerAction action)
        {
            ChosenSlot = Mathf.Clamp(slot, 1, CareerSlots.Count);
            if (action == CareerAction.NewInSlot)
            {
                _status.text = string.Empty;
                ShowStartPage(_managerPage); // ranura libre: sigue la creación del DT y la elección de club
                return;
            }

            Action = action;
        }

        /// <inheritdoc />
        public void Request(CareerAction action)
        {
            switch (action)
            {
                case CareerAction.PickClub:
                    ManagerProfile p = _managerPage.Profile;
                    Manager = new ManagerProfile
                    {
                        FirstName = p.FirstName, LastName = p.LastName, Nationality = p.Nationality, AvatarIndex = p.AvatarIndex, Outfit = p.Outfit
                    };
                    _status.text = string.Empty;
                    ShowStartPage(_clubPage);
                    break;
                case CareerAction.BackToManager:
                    ShowStartPage(_managerPage);
                    break;
                case CareerAction.BackToSlots:
                    ShowStartPage(_slotsPage);
                    break;
                case CareerAction.NewGame:
                    ChosenTeam = _clubPage.Chosen;
                    PrimeraSize = _clubPage.PrimeraSize;
                    Country = _clubPage.Country;
                    Vintage = _clubPage.Vintage;
                    Action = action;
                    break;
                case CareerAction.AutoSave:
                    RefreshHeader(); // algo cambió (por ejemplo, se simuló un mes): la fecha y la plata del pie, al día
                    Action = action;
                    break;
                default:
                    Action = action;
                    break;
            }
        }

        /// <inheritdoc />
        public void OpenMatter(Matter matter, CareerSection back)
        {
            switch (matter.Kind)
            {
                case MatterKind.Offer:
                    _transfers.ShowOffers();
                    OpenFrom(CareerSection.Transfers, back);
                    break;
                case MatterKind.Supporters:
                    Open(CareerSection.Hub);
                    _hub.ShowRequest();
                    break;
                case MatterKind.JobOffers: OpenFrom(CareerSection.JobOffers, back); break;
                case MatterKind.Unavailable: OpenMatchLineup(back); break; // el lesionado conserva su lugar en el once inicial: se lo reemplaza por hoy
                case MatterKind.LeaveRequest:
                case MatterKind.Prospects: OpenFrom(CareerSection.Recruiting, back); break;
                case MatterKind.PreSeasonOffers:
                case MatterKind.PreSeasonPlan:
                    _preSeason.ShowView(matter.Kind == MatterKind.PreSeasonOffers ? 1 : 0);
                    OpenFrom(CareerSection.PreSeason, back);
                    break;
                default: OpenFrom(CareerSection.Contracts, back); break;
            }
        }

        /// <inheritdoc />
        public void AskRelease(int playerId) => _releaseDialog.Show(_session, playerId);

        private void OnSquadChanged(string text)
        {
            SetStatus(text);
            Refresh();
            Action = CareerAction.AutoSave;
        }

        /// <inheritdoc />
        public void OpenNews(NewsItem item, CareerSection back)
        {
            item.Read = true;
            CareerSection section = InboxText.SectionOf(item.Key);
            if (_session.Data.TournamentOnly)
            {
                section = CareerSection.Standings; // el torneo no tiene las pantallas de gestión
            }

            if (section == CareerSection.Reports)
            {
                _reports.ShowTab(1); // el resultado se amplía en el informe del último partido
            }

            OpenFrom(section, back);
        }

        // Noticias nuevas: las importantes se anuncian de a una con una tarjeta arriba (en la central y en el buzón ya se ven en la lista) y la insignia
        // sobre CENTRAL cuenta las que siguen sin leer. La cuenta sale del buzón guardado: no se pierde al cambiar de pantalla ni al cerrar el juego.
        private void TickNews()
        {
            if (_session == null)
            {
                return;
            }

            IReadOnlyList<NewsItem> all = _session.Inbox.Chronological;
            bool listed = _section == CareerSection.Hub || _section == CareerSection.Inbox;
            if (all.Count != _newsSeen || listed != _newsListed)
            {
                for (int i = _newsSeen; i < all.Count && !listed; i++)
                {
                    if (!NewsCategories.IsMinor(all[i].Key))
                    {
                        _toastQueue.Enqueue(all[i]);
                    }
                }

                if (_toastQueue.Count > MaxToasts)
                {
                    _toastSummary = _toastQueue.Count;
                    _toastQueue.Clear();
                }

                _newsSeen = all.Count;
                _newsListed = listed;
                _unreadNews = _session.Inbox.Unread;
                bool show = _unreadNews > 0 && !listed;
                _badge.gameObject.SetActive(show);
                _badgeText.gameObject.SetActive(show);
                _badgeText.text = _unreadNews > 9 ? "9+" : CareerText.Num(_unreadNews);
            }

            if (listed)
            {
                _toastSummary = 0;
                _toastQueue.Clear();
                _toast.Hide();
                return;
            }

            _toast.Tick(Time.unscaledDeltaTime);
            _statusTime -= Time.unscaledDeltaTime;
            if (_statusTime > 0f)
            {
                return; // la respuesta a lo que se acaba de tocar va en el mismo renglón: primero se lee esa
            }

            if (!_toast.Visible && _toastSummary > 0)
            {
                _toast.ShowMany(_toastSummary);
                _toastSummary = 0;
            }
            else if (!_toast.Visible && _toastQueue.Count > 0)
            {
                NewsItem next = _toastQueue.Dequeue();
                _toast.Show(Locale.Get("news.cat." + (int)NewsCategories.Of(next.Key)), NewsText(next), _toastQueue.Count);
            }
        }

        private bool _newsListed;
        private const float StatusSeconds = 3f; // lo que se deja leer un mensaje de estado antes de que salga una noticia
        private float _statusTime;

        // Pestaña de la barra a la que pertenece una pantalla: 0 central, 1 plantilla, 2 traspasos, 3 oficina, 4 temporada.
        private int TabOf(CareerSection section)
        {
            switch (section)
            {
                case CareerSection.Squad: case CareerSection.Lineup: case CareerSection.Contracts: case CareerSection.Reserve: case CareerSection.Recruiting: case CareerSection.Training: case CareerSection.Medical: case CareerSection.Dressing: case CareerSection.Assistant: case CareerSection.PlayerStats: return 1;
                case CareerSection.Market: case CareerSection.Transfers: case CareerSection.Agents: case CareerSection.Shortlist: case CareerSection.TransferLog: return 2;
                case CareerSection.Office: case CareerSection.Finance: case CareerSection.Stadium: case CareerSection.Projects: case CareerSection.Works: case CareerSection.Notifications: case CareerSection.MatchOptions: case CareerSection.JobOffers: return 3;
                case CareerSection.Calendar: case CareerSection.History: case CareerSection.Recap: case CareerSection.WorldLeagues: case CareerSection.PreSeason: return 4;
                case CareerSection.Menu: return _menu.Tab;
                default: return 0; // central y sponsor
            }
        }

        // Toque en una pestaña: la central abre la central; las demás abren su menú de baldosas.
        private void OpenTab(int tab)
        {
            _back = null; // la barra superior empieza un recorrido nuevo: el «volver» pendiente ya no corresponde
            _returnToResults = false;
            if (tab <= 0)
            {
                Open(CareerSection.Hub);
                return;
            }

            _menu.SetTab(tab);
            Open(CareerSection.Menu);
        }

        /// <summary>Abre los informes en una solapa (0 = rival, 1 = último partido).</summary>
        /// <param name="tab">Solapa.</param>
        public void OpenReports(int tab)
        {
            _reports.ShowTab(tab);
            Open(CareerSection.Reports);
        }

        // Sin club (o recién despedido) solo se puede mirar el mercado de técnicos, las tablas y el buzón: lo demás es del club.
        private bool OnlyTheMarket => _session != null && !_session.Data.TournamentOnly && (!_session.HasClub || _session.Data.Manager.Sacked);

        /// <inheritdoc />
        public void Open(CareerSection section)
        {
            if (OnlyTheMarket && section != CareerSection.Standings && section != CareerSection.WorldLeagues && section != CareerSection.Inbox)
            {
                section = CareerSection.JobOffers;
            }

            if (section == CareerSection.Hub && _session != null && _session.TakeGuideIntro())
            {
                section = CareerSection.Assistant; // primer día de una carrera nueva: la guía, una sola vez
            }

            if (_section == CareerSection.Recap && section == CareerSection.Hub && _session != null && _session.Sponsors.NeedsChoice)
            {
                section = CareerSection.Sponsor; // después del resumen, la temporada nueva empieza por el sponsor
            }

            if ((section == CareerSection.Hub || section == CareerSection.Sponsor) && _session != null && !_session.Data.Manager.Sacked && _session.TakeRecap())
            {
                section = CareerSection.Recap; // terminó una temporada: su resumen, una sola vez
            }

            _section = section;
            _squadPanel.gameObject.SetActive(section == CareerSection.Squad);
            _lineup.SetVisible(section == CareerSection.Lineup);
            _lineup.CloseModal();
            _calendar.SetVisible(section == CareerSection.Calendar);
            _history.SetVisible(section == CareerSection.History);
            _standings.SetVisible(section == CareerSection.Standings);
            _training.SetVisible(section == CareerSection.Training);
            _jobs.SetVisible(section == CareerSection.JobOffers);
            _reports.SetVisible(section == CareerSection.Reports);
            _medical.SetVisible(section == CareerSection.Medical);
            _dressing.SetVisible(section == CareerSection.Dressing);
            _agents.SetVisible(section == CareerSection.Agents);
            _shortlist.SetVisible(section == CareerSection.Shortlist);
            _transferLog.SetVisible(section == CareerSection.TransferLog);
            _world.SetVisible(section == CareerSection.WorldLeagues);
            _preSeason.SetVisible(section == CareerSection.PreSeason);
            _recruiting.SetVisible(section == CareerSection.Recruiting);
            _assistant.SetVisible(section == CareerSection.Assistant);
            _projects.SetVisible(section == CareerSection.Projects);
            _works.SetVisible(section == CareerSection.Works);
            _recap.SetVisible(section == CareerSection.Recap);
            _stats.SetVisible(section == CareerSection.PlayerStats);
            _menu.SetVisible(section == CareerSection.Menu);
            _notifications.SetVisible(section == CareerSection.Notifications);
            _inboxPage.SetVisible(section == CareerSection.Inbox);
            _matchOptions.SetVisible(section == CareerSection.MatchOptions);
            _contracts.SetVisible(section == CareerSection.Contracts);
            _transfers.SetVisible(section == CareerSection.Transfers);
            _reserve.SetVisible(section == CareerSection.Reserve);
            _sponsor.SetVisible(section == CareerSection.Sponsor);
            _marketPanel.gameObject.SetActive(section == CareerSection.Market);
            if (section == CareerSection.Market)
            {
                if (_returnToResults)
                {
                    ShowResultsPage(); // se vuelve de la lista de ojeo o de los traspasos: la búsqueda sigue como estaba
                }
                else
                {
                    ShowFilters(); // primero se elige a quién se busca; los filtros quedan como estaban
                }

                _returnToResults = false;
            }

            _hub.SetVisible(section == CareerSection.Hub);
            _office.SetVisible(section == CareerSection.Office);
            _finance.SetVisible(section == CareerSection.Finance);
            _stadium.SetVisible(section == CareerSection.Stadium);
            int highlighted = TabOf(section);
            for (int i = 0; i < Sections; i++)
            {
                _bar[i].SetVisible(OnlyTheMarket ? i == 0 : _session == null || !_session.Data.TournamentOnly || i <= (int)CareerSection.Squad);
                _bar[i].Background.color = i == highlighted ? UiTheme.MosaicColor(i + BarColorOffset) : UiTheme.Button;
                _bar[i].Label.color = i == highlighted ? UiTheme.OnAccent : UiTheme.TextDim; // pestaña activa rellena con el color de su sección
            }

            Refresh();
        }

        /// <inheritdoc />
        public override void Show()
        {
            base.Show();
            FitSafeArea();
        }

        /// <inheritdoc />
        public override void Hide()
        {
            base.Hide();
            _toast?.Hide();
            _card?.Hide();
            _slotsPage.SetVisible(false);
            _managerPage.SetVisible(false);
        }

        /// <summary>Procesa los toques del fotograma.</summary>
        public void Update()
        {
            Action = CareerAction.None;
            _startPage?.Tick(Time.deltaTime);
            TickNews();
            if (_session != null && _section == CareerSection.Hub && !_card.Visible)
            {
                DateTime day = _session.Data.Today;
                _hub.Tick(Time.unscaledDeltaTime); // avance automático de días
                if (day != _session.Data.Today)
                {
                    RefreshHeader(); // la fecha y la caja del pie avanzan con los días
                }
            }

            if (_session != null && _section == CareerSection.Market)
            {
                _filters.Tick(Time.deltaTime, Pointers);
            }
            if (BackKey)
            {
                if (_session == null && _picker.Visible)
                {
                    _picker.Hide();
                }
                else if (_startPage == _clubPage && _clubPage.ForTournament)
                {
                    Action = CareerAction.Exit;
                }
                else if (_startPage == _clubPage)
                {
                    ShowStartPage(_managerPage);
                }
                else if (_startPage == _managerPage)
                {
                    ShowStartPage(_slotsPage); // atrás desde la creación del DT vuelve a las ranuras
                }
                else if (_session != null && _card.Visible)
                {
                    _card.Hide(); // atrás cierra primero la ficha del jugador
                }
                else if (_session != null && _popup.Visible)
                {
                    // con un aviso abierto, atrás no hace nada: se responde con sus botones
                }
                else if (_session != null && _releaseDialog.Visible)
                {
                    _releaseDialog.Hide();
                }
                else if (_session != null && _numberDialog.Visible)
                {
                    _numberDialog.Hide();
                }
                else if (_session != null && _picker.Visible)
                {
                    _picker.Hide();
                }
                else if (_session != null && _section == CareerSection.Market && !_filters.Visible && _back == null)
                {
                    ShowFilters(); // de la lista de jugadores, atrás vuelve a los filtros
                }
                else if (_session != null && _section == CareerSection.Hub && _hub.CloseModal())
                {
                    // atrás cierra primero la tarjeta abierta de la central
                }
                else if (_session != null && _section == CareerSection.PlayerStats && _stats.CloseModal())
                {
                    // atrás cierra primero la hoja del jugador
                }
                else if (_session != null && _section == CareerSection.Calendar && _calendar.CloseModal())
                {
                    // atrás cierra primero el panel de simulación
                }
                else if (_session != null && _section == CareerSection.Lineup && _lineup.CloseModal())
                {
                    // atrás cierra primero las formaciones
                }
                else if (_session != null && _section == CareerSection.JobOffers && _jobs.CloseModal())
                {
                    // atrás cierra primero la pregunta
                }
                else if (OnlyTheMarket && _section == CareerSection.JobOffers)
                {
                    Action = CareerAction.Exit; // sin club, el mercado de técnicos hace de central
                }
                else if (_session != null && _section != CareerSection.Hub)
                {
                    Open(TakeBack(CareerSection.Hub)); // desde cualquier sección, atrás vuelve (a donde se vino o a la central); solo desde la central se sale
                }
                else
                {
                    Action = CareerAction.Exit;
                }

                return;
            }

            int n = Taps(out Vector2[] taps);
            if (_card.Visible)
            {
                if (n > 0)
                {
                    _card.Hide(); // cualquier toque cierra la ficha
                }

                return;
            }

            for (int t = 0; t < n && Action == CareerAction.None; t++)
            {
                Vector2 p = Local(taps[t]);
                if (_session == null && _picker.Visible)
                {
                    _picker.Tap(p); // modal: la liga del torneo
                    continue;
                }

                if (_session == null)
                {
                    if (_startPage != null)
                    {
                        _startPage.Tap(p);
                    }

                    continue;
                }

                if (_popup.Visible)
                {
                    _popup.Tap(p); // el popup es modal: nada más recibe toques
                    continue;
                }

                if (_releaseDialog.Visible)
                {
                    _releaseDialog.Tap(p); // modal: se libera, se cancela o se cierra
                    continue;
                }

                if (_numberDialog.Visible)
                {
                    _numberDialog.Tap(p); // modal: se elige, se cancela o se cierra
                    continue;
                }

                if (_picker.Visible)
                {
                    _picker.Tap(p); // modal: se elige, se cambia de página o se cierra
                    continue;
                }

                if (_alert.activeSelf)
                {
                    _alert.SetActive(false); // el cartel de alerta se cierra con cualquier toque y no deja pasar el toque
                    continue;
                }

                if (_section == CareerSection.Calendar && _calendar.ModalOpen)
                {
                    _calendar.Tap(p); // el panel de simulación es modal
                    continue;
                }

                if (_section == CareerSection.Lineup && _lineup.ModalOpen)
                {
                    _lineup.Tap(p); // las cinco formaciones son modales
                    continue;
                }

                if (_section == CareerSection.JobOffers && _jobs.ModalOpen)
                {
                    _jobs.Tap(p); // la pregunta (irse del club, renunciar) es modal
                    continue;
                }

                if (_section == CareerSection.Hub && _hub.ModalOpen)
                {
                    _hub.Tap(p); // la tarjeta de modo o el cartel de campeón son modales: ni GUARDAR, ni SALIR, ni la barra
                    continue;
                }

                if (_toast.Contains(p))
                {
                    _toastSummary = 0;
                    _toastQueue.Clear();
                    _toast.Hide();
                    Open(CareerSection.Inbox); // tocar el aviso abre el buzón
                    continue;
                }

                if (_save.Contains(p)) { Action = CareerAction.Save; continue; }
                if (_exit.Contains(p)) { Action = CareerAction.Exit; continue; }
                bool barTapped = false;
                for (int i = 0; i < Sections; i++)
                {
                    if (_bar[i].Root.activeSelf && _bar[i].Contains(p))
                    {
                        OpenTab(i);
                        barTapped = true;
                    }
                }

                if (barTapped)
                {
                    continue;
                }

                switch (_section)
                {
                    case CareerSection.Hub: _hub.Tap(p); break;
                    case CareerSection.Squad: TapSquad(InSection(p)); break;
                    case CareerSection.Market: TapMarket(InSection(p)); break;
                    case CareerSection.Office: _office.Tap(p); break;
                    case CareerSection.Finance: _finance.Tap(p); break;
                    case CareerSection.Stadium: _stadium.Tap(p); break;
                    case CareerSection.Lineup: _lineup.Tap(p); break;
                    case CareerSection.Calendar: _calendar.Tap(p); break;
                    case CareerSection.History: _history.Tap(p); break;
                    case CareerSection.Standings: _standings.Tap(p); break;
                    case CareerSection.Training: _training.Tap(p); break;
                    case CareerSection.JobOffers: _jobs.Tap(p); break;
                    case CareerSection.Reports: _reports.Tap(p); break;
                    case CareerSection.Medical: _medical.Tap(p); break;
                    case CareerSection.Dressing: _dressing.Tap(p); break;
                    case CareerSection.Agents: _agents.Tap(p); break;
                    case CareerSection.Shortlist: _shortlist.Tap(p); break;
                    case CareerSection.TransferLog: _transferLog.Tap(p); break;
                    case CareerSection.WorldLeagues: _world.Tap(p); break;
                    case CareerSection.PreSeason: _preSeason.Tap(p); break;
                    case CareerSection.Recruiting: _recruiting.Tap(p); break;
                    case CareerSection.Assistant: _assistant.Tap(p); break;
                    case CareerSection.Projects: _projects.Tap(p); break;
                    case CareerSection.Works: _works.Tap(p); break;
                    case CareerSection.Recap: _recap.Tap(p); break;
                    case CareerSection.PlayerStats: _stats.Tap(p); break;
                    case CareerSection.Contracts: _contracts.Tap(p); break;
                    case CareerSection.Transfers: _transfers.Tap(p); break;
                    case CareerSection.Reserve: _reserve.Tap(p); break;
                    case CareerSection.Menu: _menu.Tap(p); break;
                    case CareerSection.Notifications: _notifications.Tap(p); break;
                    case CareerSection.Inbox: _inboxPage.Tap(p); break;
                    case CareerSection.MatchOptions: _matchOptions.Tap(p); break;
                    case CareerSection.Sponsor: _sponsor.Tap(p); break;
                }

                RefreshHeader();
            }
        }

        /// <summary>Vuelve a dibujar la sección actual (después de un partido, por ejemplo).</summary>
        public void Refresh()
        {
            if (_session == null)
            {
                return;
            }

            RefreshHeader();
            switch (_section)
            {
                case CareerSection.Hub: _hub.Refresh(); break;
                case CareerSection.Squad: RefreshSquad(); break;
                case CareerSection.Market: RefreshMarket(); break;
                case CareerSection.Office: _office.Refresh(); break;
                case CareerSection.Finance: _finance.Refresh(); break;
                case CareerSection.Stadium: _stadium.Refresh(); break;
                case CareerSection.Lineup: _lineup.Refresh(); break;
                case CareerSection.Calendar: _calendar.Refresh(); break;
                case CareerSection.History: _history.Refresh(); break;
                case CareerSection.Standings: _standings.Refresh(); break;
                case CareerSection.Training: _training.Refresh(); break;
                case CareerSection.JobOffers: _jobs.Refresh(); break;
                case CareerSection.Reports: _reports.Refresh(); break;
                case CareerSection.Medical: _medical.Refresh(); break;
                case CareerSection.Dressing: _dressing.Refresh(); break;
                case CareerSection.Agents: _agents.Refresh(); break;
                case CareerSection.Shortlist: _shortlist.Refresh(); break;
                case CareerSection.TransferLog: _transferLog.Refresh(); break;
                case CareerSection.WorldLeagues: _world.Refresh(); break;
                case CareerSection.PreSeason: _preSeason.Refresh(); break;
                case CareerSection.Recruiting: _recruiting.Refresh(); break;
                case CareerSection.Assistant: _assistant.Refresh(); break;
                case CareerSection.Projects: _projects.Refresh(); break;
                case CareerSection.Works: _works.Refresh(); break;
                case CareerSection.Recap: _recap.Refresh(); break;
                case CareerSection.PlayerStats: _stats.Refresh(); break;
                case CareerSection.Contracts: _contracts.Refresh(); break;
                case CareerSection.Transfers: _transfers.Refresh(); break;
                case CareerSection.Reserve: _reserve.Refresh(); break;
                case CareerSection.Menu: _menu.Refresh(); break;
                case CareerSection.Notifications: _notifications.Refresh(); break;
                case CareerSection.Inbox: _inboxPage.Refresh(); break;
                case CareerSection.MatchOptions: _matchOptions.Refresh(); break;
                case CareerSection.Sponsor: _sponsor.Refresh(); break;
            }

            CheckPopups();
        }

        private void RefreshHeader()
        {
            CareerData d = _session.Data;
            if (!_session.HasClub)
            {
                _header.text = Locale.Get("jobs.free").ToUpperInvariant() + "   ·   " + CareerText.Date(d.Today) + "   ·   " + Locale.Get("manager.dt") + " " + d.Manager.FullName;
                return;
            }

            string manager = d.TournamentOnly || d.Manager.FullName.Length == 0 ? string.Empty : "   ·   " + Locale.Get("manager.dt") + " " + d.Manager.FullName;
            _header.text = d.Club(d.UserClubId).Name.ToUpperInvariant() + "   ·   " + d.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
                           + "   ·   " + CareerText.Money(d.Finances[d.UserClubId].Cash)
                           + "   ·   " + Locale.Get("career.header.transfers") + " " + CareerText.Money(_session.SpendableOnTransfers(d.UserClubId)) + manager;
        }

        private void HideSections()
        {
            _squadPanel.gameObject.SetActive(false);
            _marketPanel.gameObject.SetActive(false);
            _hub.SetVisible(false);
            _office.SetVisible(false);
            _finance.SetVisible(false);
            _stadium.SetVisible(false);
            _lineup.SetVisible(false);
            _calendar.SetVisible(false);
            _history.SetVisible(false);
            _standings.SetVisible(false);
            _training.SetVisible(false);
            _jobs.SetVisible(false);
            _reports.SetVisible(false);
            _medical.SetVisible(false);
            _dressing.SetVisible(false);
            _agents.SetVisible(false);
            _shortlist.SetVisible(false);
            _recruiting.SetVisible(false);
            _assistant.SetVisible(false);
            _projects.SetVisible(false);
            _works.SetVisible(false);
            _recap.SetVisible(false);
            _stats.SetVisible(false);
            _menu.SetVisible(false);
            _notifications.SetVisible(false);
            _inboxPage.SetVisible(false);
            _matchOptions.SetVisible(false);
            _contracts.SetVisible(false);
            _transfers.SetVisible(false);
            _reserve.SetVisible(false);
            _sponsor.SetVisible(false);
            _popup.SetVisible(false);
            _releaseDialog.Hide();
            _numberDialog.Hide();
            _picker.Hide();
            _slotsPage.SetVisible(false);
            _managerPage.SetVisible(false);
            _clubPage.SetVisible(false);
        }

        private void SetTopBarVisible(bool visible)
        {
            foreach (UiButton b in _bar)
            {
                b.SetVisible(visible);
            }

            _save.SetVisible(visible);
            _exit.SetVisible(visible);
            _header.gameObject.SetActive(visible);
        }

        // ------------------------------------------------------------------ plantel y táctica

        private void BuildSquad(Transform p)
        {
            UiTheme.Frame(p, "Plantel", new Vector2(640f, 520f), new Vector2(1200f, 900f));
            _squad = new TextGrid(p, "Jugadores", new Vector2(60f, 940f), 54f, new[] { 215f, 410f, 483f, 556f, 629f, 702f, 775f, 865f, 972f, 1113f },
                new[] { 300f, 70f, 70f, 70f, 70f, 70f, 70f, 104f, 110f, 150f }, SquadRows + 1, 22);
            _squadPrev = UiKit.Button(p, "Anterior", new Vector2(420f, 110f), new Vector2(120f, 64f), "<", 34, UiTheme.Button);
            _squadNext = UiKit.Button(p, "Siguiente", new Vector2(850f, 110f), new Vector2(120f, 64f), ">", 34, UiTheme.Button);
            _squadPage = UiKit.Label(p, "Pagina", new Vector2(640f, 110f), new Vector2(300f, 60f), string.Empty, 24, UiTheme.TextDim);
            _cardButton = UiKit.Button(p, "FichaJugador", new Vector2(200f, 110f), new Vector2(240f, 64f), Locale.Get("career.player_card"), 25, UiTheme.AccentDark);
            _numberButton = UiKit.Button(p, "Dorsal", new Vector2(1080f, 110f), new Vector2(290f, 64f), string.Empty, 25, UiTheme.AccentDark);

            UiTheme.Frame(p, "Tactica", new Vector2(1580f, 520f), new Vector2(600f, 900f));
            UiKit.Label(p, "TacticaTitulo", new Vector2(1580f, 930f), new Vector2(560f, 50f), Locale.Get("career.tactics"), 30, UiTheme.Accent);
            string[] keys = { "career.formation", "career.defensive_formation", "career.style", "career.role.fullbacks", "career.role.midfield", "career.role.strikers" };
            for (int i = 0; i < _tactic.Length; i++)
            {
                float y = 835f - i * 106f;
                UiKit.Label(p, "TacticaNombre" + i, new Vector2(1580f, y + 40f), new Vector2(560f, 40f), Locale.Get(keys[i]), 24, UiTheme.TextDim);
                _tactic[i] = UiKit.Label(p, "Tactica" + i, new Vector2(1580f, y - 6f), new Vector2(520f, 50f), string.Empty, 32, UiTheme.Text);
            }

            _releaseButton = UiKit.Button(p, "Liberar", new Vector2(1580f, 206f), new Vector2(540f, 66f), Locale.Get("release.open"), 26, UiTheme.Danger);
            _filterPosition = UiKit.Button(p, "FiltroPuesto", new Vector2(245f, 176f), new Vector2(380f, 54f), string.Empty, 23, UiTheme.Button);
            _filterNation = UiKit.Button(p, "FiltroNacion", new Vector2(640f, 176f), new Vector2(380f, 54f), string.Empty, 23, UiTheme.Button);
            _openLineup = UiKit.Button(p, "ArmarOnce", new Vector2(1490f, 118f), new Vector2(340f, 68f), Locale.Get("lineup.open"), 25, UiTheme.AccentDark);
            _openReserve = UiKit.Button(p, "Reserva", new Vector2(1035f, 176f), new Vector2(380f, 54f), Locale.Get("reserve.open"), 23, UiTheme.AccentDark);
            _openContracts = UiKit.Button(p, "Contratos", new Vector2(1765f, 118f), new Vector2(190f, 68f), Locale.Get("contracts.open"), 25, UiTheme.AccentDark);
        }

        private static string Arrow(bool on, bool descending) => on ? (descending ? " ▼" : " ▲") : string.Empty;

        /// <summary>Plantel del usuario con el filtro por puesto y nacionalidad y el orden por columna elegidos.</summary>
        private List<Player> SquadView()
        {
            CareerData d = _session.Data;
            IEnumerable<Player> list = _session.Squad(d.UserClubId);
            string group = PositionGroups[_positionFilter];
            if (group != "all")
            {
                list = list.Where(x => PositionGroup(x.Position) == group);
            }

            List<string> nations = SquadNations();
            if (_nationFilter == 1)
            {
                list = list.Where(x => !_session.IsForeign(x));
            }
            else if (_nationFilter == 2)
            {
                list = list.Where(x => _session.IsForeign(x));
            }
            else if (_nationFilter >= 3 && _nationFilter - 3 < nations.Count)
            {
                string code = nations[_nationFilter - 3];
                list = list.Where(x => x.Nationality == code);
            }

            if (_sortColumn >= 0)
            {
                Func<Player, IComparable> key = SortKey(_sortColumn);
                list = _sortDescending ? list.OrderByDescending(key).ThenBy(x => x.Id) : list.OrderBy(key).ThenBy(x => x.Id);
            }

            return list.ToList();
        }

        private static string PositionGroup(Position p)
        {
            switch (p)
            {
                case Position.Goalkeeper: return "gk";
                case Position.CenterBack: case Position.LeftBack: case Position.RightBack: return "def";
                case Position.Striker: case Position.LeftWinger: case Position.RightWinger: return "att";
                default: return "mid";
            }
        }

        /// <summary>Códigos de nacionalidad que hay en el plantel (para el filtro).</summary>
        private List<string> SquadNations() =>
            _session.Squad(_session.Data.UserClubId).Select(x => x.Nationality).Distinct().OrderBy(x => x).ToList();

        private Func<Player, IComparable> SortKey(int column)
        {
            CareerData d = _session.Data;
            switch (column)
            {
                case 0: return x => x.LastName;
                case 1: return x => (int)x.Position;
                case 2: return x => x.Nationality;
                case 3: return x => x.AgeOn(d.Today);
                case 4: return x => _session.VisibleRating(x);
                case 5: return x => d.Conditions[x.Id].Form;
                case 6: return x => d.Conditions[x.Id].Morale;
                case 7: return x => d.Conditions[x.Id].Fitness;
                case 8: return x => x.Contract == null ? 0 : x.Contract.ExpiresOn.Year;
                default: return x => d.Conditions[x.Id].InjuryDays + d.Conditions[x.Id].SuspendedMatches;
            }
        }

        private void RefreshSquad()
        {
            CareerData d = _session.Data;
            List<Player> squad = _squadView = SquadView();
            _squadOffset = Math.Min(_squadOffset, Math.Max(0, (squad.Count - 1) / SquadRows * SquadRows));
            _squad.Clear();
            string[] headers =
            {
                Locale.Get("career.col.name"), Locale.Get("career.col.pos"), Locale.Get("career.col.nation"), Locale.Get("career.col.age"), Locale.Get("career.col.rating"), Locale.Get("career.col.form"),
                Locale.Get("career.col.morale"), Locale.Get("career.col.fitness"), Locale.Get("career.col.contract"), Locale.Get("career.col.status")
            };
            for (int h = 0; h < headers.Length; h++)
            {
                headers[h] += Arrow(_sortColumn == h, _sortDescending);
            }

            _squad.SetRow(0, headers);
            for (int i = 0; i < SquadRows && _squadOffset + i < squad.Count; i++)
            {
                Player pl = squad[_squadOffset + i];
                PlayerCondition c = d.Conditions[pl.Id];
                string status = c.InjuryDays > 0 ? Format("career.status.injured", c.InjuryDays)
                    : c.SuspendedMatches > 0 ? Format("career.status.banned", c.SuspendedMatches)
                    : _session.AgreedDealOf(pl.Id) != null ? Format("career.status.leaves", CareerText.ShortDate(_session.NextTransferDate))
                    : _session.IsOneYellowAway(pl.Id) ? Locale.Get("career.status.booked") : Locale.Get("career.status.ok");
                _squad.SetRow(i + 1, Num(pl.ShirtNumber) + "  " + FullName(pl), PositionCode(pl.Position), pl.Nationality, Num(pl.AgeOn(d.Today)), Num(_session.VisibleRating(pl)),
                    c.Form.ToString("0.0", NumberText.Format), Num((int)c.Morale), Num((int)(c.Fitness * 100f)) + "%",
                    pl.Contract != null ? pl.Contract.ExpiresOn.Year.ToString(CultureInfo.InvariantCulture) : "-", status);
                int yearsLeft = _session.ContractYearsLeft(pl);
                _squad.SetColor(i + 1, 9, !c.Available ? StatusColors.Bad : _session.IsOneYellowAway(pl.Id) ? StatusColors.Fair : UiTheme.Text);
                _squad.SetColor(i + 1, 8, yearsLeft <= 1 ? StatusColors.Bad : yearsLeft == 2 ? StatusColors.Fair : UiTheme.Text); // los que vencen este año, en rojo
                if (_session.IsForeign(pl))
                {
                    _squad.SetColor(i + 1, 2, UiTheme.AccentStrong); // extranjeros resaltados (ocupan cupo)
                }
            }

            List<string> nations = SquadNations();
            if (_nationFilter >= 3 + nations.Count)
            {
                _nationFilter = 0;
            }

            _filterPosition.Label.text = Locale.Get("career.col.pos") + ": " + Locale.Get("filter.pos." + PositionGroups[_positionFilter]);
            _filterNation.Label.text = Locale.Get("career.col.nation") + ": " + (_nationFilter == 0 ? Locale.Get("filter.nat.all")
                : _nationFilter == 1 ? Locale.Get("filter.nat.domestic") : _nationFilter == 2
                    ? Format("filter.nat.foreign", _session.ForeignCount(d.UserClubId), _session.MaxForeigners) : nations[_nationFilter - 3]);

            if (_squadSelected == 0 || !squad.Exists(x => x.Id == _squadSelected))
            {
                _squadSelected = squad.Count > 0 ? squad[0].Id : 0;
            }

            for (int i = 0; i < SquadRows; i++)
            {
                _squad.Highlight(i + 1, _squadOffset + i < squad.Count && squad[_squadOffset + i].Id == _squadSelected);
            }

            Player marked = squad.Find(x => x.Id == _squadSelected);
            _numberButton.SetVisible(marked != null);
            _numberButton.Label.text = marked == null ? string.Empty : Format("career.shirt", marked.ShirtNumber);
            _releaseButton.SetVisible(marked != null && !d.TournamentOnly);
            _releaseButton.Label.text = marked == null ? string.Empty : Format("release.open_name", marked.LastName.ToUpperInvariant());
            int pages = Math.Max(1, (squad.Count + SquadRows - 1) / SquadRows);
            _squadPage.text = pages > 1 ? Format("career.page", _squadOffset / SquadRows + 1, pages) : string.Empty;
            UserTactics t = d.Tactics;
            _tactic[0].text = t.Formation;
            _tactic[1].text = string.IsNullOrEmpty(t.DefensiveFormation) ? Locale.Get("career.same") : t.DefensiveFormation;
            _tactic[2].text = Locale.Get("style." + t.Style);
            _tactic[3].text = Locale.Get("career.duty." + (int)t.FullbackDuty);
            _tactic[4].text = Locale.Get("career.duty." + (int)t.MidfieldDuty);
            _tactic[5].text = Locale.Get("career.duty." + (int)t.StrikerDuty);
        }

        private void TapSquad(Vector2 p)
        {
            List<Player> squad = _squadView;
            int count = squad.Count;
            if (_squad.RowAt(p) == 0)
            {
                // Encabezado: tocar una columna ordena por ella (otra vez, invierte el orden; una tercera, vuelve al orden de siempre).
                int column = _squad.ColumnAt(p);
                if (column >= 0)
                {
                    if (_sortColumn == column && _sortDescending) { _sortColumn = -1; _sortDescending = false; }
                    else if (_sortColumn == column) { _sortDescending = true; }
                    else { _sortColumn = column; _sortDescending = false; }

                    _squadOffset = 0;
                    RefreshSquad();
                }

                return;
            }

            if (_filterPosition.Contains(p))
            {
                _positionFilter = (_positionFilter + 1) % PositionGroups.Length;
                _squadOffset = 0;
                RefreshSquad();
                return;
            }

            if (_filterNation.Contains(p))
            {
                _nationFilter = (_nationFilter + 1) % (3 + SquadNations().Count);
                _squadOffset = 0;
                RefreshSquad();
                return;
            }

            int row = _squad.RowAt(p) - 1;
            if (row >= 0 && _squadOffset + row < count)
            {
                _squadSelected = squad[_squadOffset + row].Id; // tocar un jugador lo marca; FICHA abre sus datos y DORSAL le cambia el número
                RefreshSquad();
                return;
            }

            if (_cardButton.Contains(p) && _squadSelected != 0)
            {
                _card.Show(_session.Card(_squadSelected));
                return;
            }

            if (_releaseButton.Root.activeSelf && _releaseButton.Contains(p) && _squadSelected != 0)
            {
                AskRelease(_squadSelected);
                return;
            }

            if (_numberButton.Root.activeSelf && _numberButton.Contains(p) && _squadSelected != 0)
            {
                _numberDialog.Show(_session, _squadSelected);
                return;
            }

            if (_squadPrev.Contains(p)) { _squadOffset = Math.Max(0, _squadOffset - SquadRows); }
            else if (_squadNext.Contains(p) && _squadOffset + SquadRows < count) { _squadOffset += SquadRows; }

            if (_openLineup.Contains(p))
            {
                Open(CareerSection.Lineup);
                return;
            }

            if (_openReserve.Contains(p))
            {
                Open(CareerSection.Reserve);
                return;
            }

            if (_openContracts.Contains(p))
            {
                Open(CareerSection.Contracts);
                return;
            }

            RefreshSquad();
        }

        // ------------------------------------------------------------------ mercado

        private void BuildMarket(Transform p)
        {
            _filters = new CareerMarketFilters(p, (title, options, picked, chosen) => _picker.Show(title, options, picked, chosen))
            {
                ResultsRequested = ShowResults, ShortlistRequested = () => OpenFrom(CareerSection.Shortlist, CareerSection.Market), TransfersRequested = () => Open(CareerSection.Transfers)
            };
            _resultsPanel = p = CareerPage.CreateGroup(p, "Jugadores"); // segunda página: la lista de los que cumplen y qué hacer con el elegido
            _openFilters = UiKit.Button(p, "Filtros", new Vector2(190f, 948f), new Vector2(270f, 74f), Locale.Get("market.back"), 28, UiTheme.AccentDark);
            _resultsTitle = UiKit.Label(p, "Busqueda", new Vector2(850f, 948f), new Vector2(1010f, 74f), string.Empty, 28, UiTheme.Gold, TextAnchor.MiddleLeft);
            _openShortlist = UiKit.Button(p, "ListaDeOjeo", new Vector2(1537f, 948f), new Vector2(234f, 74f), Locale.Get("shortlist.title"), 25, UiTheme.Button);
            _openTransfers = UiKit.Button(p, "Traspasos", new Vector2(1783f, 948f), new Vector2(234f, 74f), Locale.Get("transfers.open"), 25, UiTheme.Button);

            UiTheme.Frame(p, "Resultados", new Vector2(700f, 471f), new Vector2(1280f, 866f));
            _results = new TextGrid(p, "Lista", new Vector2(80f, 868f), 62f, new[] { 260f, 575f, 747f, 825f, 912f, 1045f, 1215f },
                new[] { 360f, 270f, 74f, 82f, 92f, 170f, 170f }, MarketRows + 1, 24);
            _resultsPrev = UiKit.Button(p, "Anterior", new Vector2(500f, 90f), new Vector2(150f, 72f), "<", 32, UiTheme.Button);
            _resultsPage = UiKit.Label(p, "Pagina", new Vector2(700f, 90f), new Vector2(230f, 60f), string.Empty, 27, UiTheme.TextDim);
            _resultsNext = UiKit.Button(p, "Siguiente", new Vector2(900f, 90f), new Vector2(150f, 72f), ">", 32, UiTheme.Button);

            UiTheme.Frame(p, "Acciones", new Vector2(1660f, 650f), new Vector2(480f, 508f));
            _targetName = UiKit.Label(p, "Elegido", new Vector2(1660f, 876f), new Vector2(450f, 46f), string.Empty, 32, UiTheme.Gold);
            _targetInfo = UiKit.Label(p, "ElegidoDatos", new Vector2(1660f, 838f), new Vector2(456f, 36f), string.Empty, 27, UiTheme.Text);
            _targetScouting = UiKit.Label(p, "ElegidoOjeo", new Vector2(1660f, 801f), new Vector2(456f, 36f), string.Empty, 26, UiTheme.TextDim);
            _scout = UiKit.Button(p, "Ojear", new Vector2(1555f, 742f), new Vector2(205f, 66f), Locale.Get("career.scout"), 26, UiTheme.Button);
            _watch = UiKit.Button(p, "Seguir", new Vector2(1765f, 742f), new Vector2(205f, 66f), Locale.Get("shortlist.add"), 25, UiTheme.Button);
            _feeText = UiKit.Label(p, "Oferta", new Vector2(1660f, 673f), new Vector2(440f, 56f), string.Empty, 28, UiTheme.Text);
            _feeMinus = UiKit.Button(p, "Oferta-", new Vector2(1520f, 605f), new Vector2(120f, 64f), "-10%", 24, UiTheme.Button);
            _feePlus = UiKit.Button(p, "Oferta+", new Vector2(1800f, 605f), new Vector2(120f, 64f), "+10%", 24, UiTheme.Button);
            _offer = UiKit.Button(p, "Ofertar", new Vector2(1660f, 605f), new Vector2(140f, 64f), Locale.Get("career.offer"), 25, UiTheme.AccentDark);
            _clause = UiKit.Button(p, "Clausula", new Vector2(1660f, 495f), new Vector2(420f, 70f), Locale.Get("career.pay_clause"), 26, UiTheme.Button);
            // Jugador libre: se firma sin transferencia, eligiendo los años del contrato (en el lugar de la oferta y la cláusula).
            _signFree = UiKit.Button(p, "FicharLibre", new Vector2(1660f, 470f), new Vector2(420f, 64f), Locale.Get("career.sign_free"), 26, UiTheme.AccentDark);
            _negWage = UiKit.Label(p, "SueldoOfrecido", new Vector2(1660f, 605f), new Vector2(160f, 64f), string.Empty, 23, UiTheme.Text);
            _signRole = UiKit.Button(p, "RolLibre", new Vector2(1765f, 540f), new Vector2(200f, 56f), string.Empty, 23, UiTheme.Button);
            _loanRequest = UiKit.Button(p, "PedirCesion", new Vector2(1555f, 437f), new Vector2(200f, 40f), Locale.Get("transfers.request_loan"), 22, UiTheme.Button);
            _loanBuyRequest = UiKit.Button(p, "PedirCesionCompra", new Vector2(1765f, 437f), new Vector2(200f, 40f), Locale.Get("transfers.request_loan_buy"), 22, UiTheme.Button);
            _signYears = UiKit.Button(p, "AniosLibre", new Vector2(1555f, 540f), new Vector2(200f, 56f), string.Empty, 23, UiTheme.Button);

            UiTheme.Frame(p, "Recibidas", new Vector2(1660f, 212f), new Vector2(480f, 348f));
            UiKit.Label(p, "RecibidasTitulo", new Vector2(1660f, 358f), new Vector2(440f, 40f), Locale.Get("career.offers_in"), 24, UiTheme.Accent);
            for (int i = 0; i < OfferRows; i++)
            {
                float y = 315f - i * 95f;
                _offerLines[i] = UiKit.Label(p, "Recibida" + i, new Vector2(1660f, y), new Vector2(460f, 40f), string.Empty, 26, UiTheme.Text);
                _review[i] = UiKit.Button(p, "Revisar" + i, new Vector2(1508f, y - 40f), new Vector2(146f, 44f), Locale.Get("career.review"), 22, UiTheme.Selected);
                _accept[i] = UiKit.Button(p, "Aceptar" + i, new Vector2(1660f, y - 40f), new Vector2(146f, 44f), Locale.Get("career.accept"), 22, UiTheme.AccentDark);
                _reject[i] = UiKit.Button(p, "Rechazar" + i, new Vector2(1812f, y - 40f), new Vector2(146f, 44f), Locale.Get("career.reject"), 22, UiTheme.Button);
            }
        }

        private void RefreshMarket()
        {
            CareerData d = _session.Data;
            if (_filters.Visible)
            {
                _filters.Refresh();
                return;
            }

            _resultsTitle.text = _marketTitle;
            _results.Clear();
            _results.SetRow(0, Locale.Get("career.col.name"), Locale.Get("career.col.club"), Locale.Get("career.col.pos"), Locale.Get("career.col.age"), Locale.Get("career.col.rating"),
                Locale.Get("career.col.value"), Locale.Get("career.col.clause"));
            for (int i = 0; i < MarketRows && _marketOffset + i < _found.Count; i++)
            {
                Player pl = _found[_marketOffset + i] = _session.PlayerOf(_found[_marketOffset + i].Id) ?? _found[_marketOffset + i];
                _results.SetRow(i + 1, FullName(pl) + (_session.IsForeign(pl) ? "  " + pl.Nationality : string.Empty), ClubOf(pl), PositionCode(pl.Position), Num(pl.AgeOn(d.Today)),
                    Num(_session.VisibleRating(pl)), Money(_session.Market.Value(pl, d.Today)), Money(pl.Contract?.ReleaseClause ?? 0));
                _results.Highlight(i + 1, _marketOffset + i == _selected);
                if (_session.IsOnShortlist(pl.Id))
                {
                    _results.SetColor(i + 1, 0, UiTheme.Gold); // los que ya se siguen, de un vistazo
                }
            }

            int pages = Math.Max(1, (_found.Count + MarketRows - 1) / MarketRows);
            _resultsPage.text = pages > 1 ? Format("career.page", _marketOffset / MarketRows + 1, pages) : string.Empty;
            _resultsPrev.SetVisible(pages > 1);
            _resultsNext.SetVisible(pages > 1);
            bool selected = _selected >= 0 && _selected < _found.Count;
            bool mine = selected && _found[_selected].ClubId == d.UserClubId; // recién fichado: ya no hay nada que ofertar
            _scout.SetVisible(selected && !mine);
            bool watching = selected && _session.ScoutingOf(_found[_selected].Id).DaysLeft >= 0;
            _scout.Label.text = Locale.Get(watching ? "shortlist.scouting" : "career.scout");
            _scout.Label.color = watching ? UiTheme.TextDim : UiTheme.Text;
            _targetName.text = selected ? FullName(_found[_selected]) : string.Empty;
            _targetInfo.text = selected ? Format("market.target", ClubOf(_found[_selected]), PositionCode(_found[_selected].Position), _found[_selected].AgeOn(d.Today), _session.VisibleRating(_found[_selected])) : string.Empty;
            bool wontCome = selected && !mine && _session.WouldRefuseToCome(_found[_selected]);
            _targetScouting.text = wontCome ? Locale.Get("career.offer.wont_come") : selected && !mine ? CareerText.Scouting(_session, _found[_selected].Id) : string.Empty;
            _targetScouting.color = wontCome ? UiTheme.Danger : UiTheme.TextDim;
            bool free = selected && !_found[_selected].ClubId.HasValue;
            _watch.SetVisible(selected && !mine);
            if (selected)
            {
                _watch.Label.text = Locale.Get(_session.IsOnShortlist(_found[_selected].Id) ? "shortlist.unfollow" : "shortlist.add");
            }

            AgreedDeal agreed = selected ? _session.AgreedDealOf(_found[_selected].Id) : null; // ya tiene un pase cerrado: no hay nada más que negociar
            bool open = selected && !mine && agreed == null;
            _feeMinus.SetVisible(open);
            _feePlus.SetVisible(open);
            _feeMinus.Label.text = free ? "-5%" : "-10%";
            _feePlus.Label.text = free ? "+5%" : "+10%";
            _offer.SetVisible(open && !free);
            _negWage.gameObject.SetActive(free);
            _signRole.SetVisible(free);
            _clause.SetVisible(open && !free);
            _signFree.SetVisible(free);
            _signYears.SetVisible(free);
            _loanRequest.SetVisible(open && !free);
            _loanBuyRequest.SetVisible(open && !free);
            if (free)
            {
                Player target = _found[_selected];
                RenewalDemand want = _session.FreeAgentDemand(target);
                if (_negPlayer != target.Id)
                {
                    _negPlayer = target.Id; // otro jugador: se parte de lo que pide
                    _negWageValue = want.Wage;
                    _signYearsValue = want.Years;
                    _negRole = want.Role;
                }

                _feeText.text = Format("career.free_asks", Money(want.Wage), want.Years, Locale.Get("promise." + want.Role));
                _negWage.text = Money(_negWageValue);
                _signYears.Label.text = Format("career.free_years", _signYearsValue);
                _signRole.Label.text = Locale.Get("promise." + _negRole);
            }
            else
            {
                _feeText.text = agreed != null ? Format("career.agreed", CareerText.Date(_session.NextTransferDate)) : mine ? Locale.Get("market.mine") : selected ? Format("career.fee", Money(_fee)) : Locale.Get("career.select_player");
            }
            IReadOnlyList<PendingOffer> offers = _session.Offers;
            for (int i = 0; i < OfferRows; i++)
            {
                bool show = i < offers.Count;
                _offerLines[i].text = show
                    ? Format(offers[i].Kind == DealKind.Sale ? "career.offer_line" : "career.offer_line_loan", d.Club(offers[i].Offer.BuyerClubId).ShortName, ShortName(d.Players[offers[i].Offer.PlayerId]), Money(offers[i].Offer.Fee))
                    : i == 0 ? Locale.Get("market.no_offers") : string.Empty;
                _review[i].SetVisible(show);
                _accept[i].SetVisible(show);
                _reject[i].SetVisible(show);
            }
        }

        private void TapMarket(Vector2 p)
        {
            if (_filters.Visible)
            {
                _filters.Tap(p);
                return;
            }

            if (_openFilters.Contains(p)) { ShowFilters(); return; }
            if (_openShortlist.Contains(p) || _openTransfers.Contains(p))
            {
                _returnToResults = true;
                OpenFrom(_openShortlist.Contains(p) ? CareerSection.Shortlist : CareerSection.Transfers, CareerSection.Market);
                return;
            }

            if (_resultsPrev.Contains(p)) { _marketOffset = Math.Max(0, _marketOffset - MarketRows); }
            else if (_resultsNext.Contains(p)) { _marketOffset = _marketOffset + MarketRows < _found.Count ? _marketOffset + MarketRows : _marketOffset; }
            else
            {
                int row = _results.RowAt(p) - 1;
                if (row >= 0 && row < MarketRows && _marketOffset + row < _found.Count)
                {
                    SelectTarget(_marketOffset + row);
                }

                TapMarketActions(p);
            }

            if (_section == CareerSection.Market)
            {
                SyncTarget();
                RefreshMarket();
            }
        }

        /// <inheritdoc />
        public void OpenMarketPlayer(int playerId, CareerSection back)
        {
            Player pl = _session?.PlayerOf(playerId);
            if (pl == null)
            {
                return;
            }

            OpenFrom(CareerSection.Market, back);
            _found.Clear();
            _found.Add(pl);
            _marketTitle = FullName(pl);
            ShowResultsPage();
            SelectTarget(0);
            RefreshMarket();
        }

        /// <inheritdoc />
        public void OpenMarketClub(int clubId, CareerSection back)
        {
            if (OnlyTheMarket)
            {
                return; // sin club no hay a quién ficharle
            }

            OpenFrom(CareerSection.Market, back);
            _filters.OnlyClub(clubId);
            _marketOffset = 0;
            ShowResults();
        }

        // Primera página del mercado: a quién se busca.
        private void ShowFilters()
        {
            _resultsPanel.gameObject.SetActive(false);
            _filters.Show(_session);
        }

        // Segunda página: los que cumplen los filtros.
        private void ShowResults()
        {
            RunSearch();
            ShowResultsPage();
            RefreshMarket();
        }

        private void ShowResultsPage()
        {
            _marketOffset = Math.Min(_marketOffset, Math.Max(0, _found.Count - 1) / MarketRows * MarketRows);
            _filters.Hide();
            _resultsPanel.gameObject.SetActive(true);
        }

        private void SelectTarget(int index)
        {
            _selected = index;
            _fee = _session.Market.Value(_found[index], _session.Data.Today);
        }

        // Al ojear, seguir u ofertar por un jugador de afuera, la carrera lo suma a sus fichas: desde ahí se muestra esa.
        private void SyncTarget()
        {
            if (_selected >= 0 && _selected < _found.Count)
            {
                _found[_selected] = _session.PlayerOf(_found[_selected].Id) ?? _found[_selected];
            }
        }

        private string ClubOf(Player p) => p.ClubId.HasValue ? CareerText.Fit(_session.Data.Club(p.ClubId.Value).Name, 22) : Locale.Get("career.free_agent");

        /// <summary>Busca con los filtros elegidos.</summary>
        private void RunSearch()
        {
            _found.Clear();
            _found.AddRange(_session.Search(_filters.Query));
            _marketTitle = Format("market.results", CareerText.Count(_found.Count), _filters.Summary());
            _marketOffset = 0;
            _selected = -1;
        }

        // Manda al ojeador y dice cuándo llega el informe y si quedó en la lista de ojeo (llena, se lo mira igual).
        private void SendScout(Player pl)
        {
            bool sent = _session.SendScout(pl.Id);
            SetStatus(!sent ? Locale.Get(_session.ScoutingOf(pl.Id).DaysLeft >= 0 ? "career.scout_busy" : "career.scout_refused")
                : Format(_session.IsOnShortlist(pl.Id) ? "career.scout_sent" : "career.scout_sent_full", _session.ScoutingOf(pl.Id).DaysLeft));
        }

        private static PlayingTimePromise NextRole(PlayingTimePromise r)
        {
            switch (r)
            {
                case PlayingTimePromise.Star: return PlayingTimePromise.Regular;
                case PlayingTimePromise.Regular: return PlayingTimePromise.Rotation;
                case PlayingTimePromise.Rotation: return PlayingTimePromise.Backup;
                default: return PlayingTimePromise.Star;
            }
        }

        private void TapMarketActions(Vector2 p)
        {
            IReadOnlyList<PendingOffer> offers = _session.Offers;
            for (int i = 0; i < OfferRows && i < offers.Count; i++)
            {
                if (_review[i].Contains(p))
                {
                    _transfers.ShowOffers(offers[i]); // con todos los datos, y para pedir más
                    OpenFrom(CareerSection.Transfers, CareerSection.Market);
                    return;
                }

                if (_accept[i].Contains(p) || _reject[i].Contains(p))
                {
                    PendingOffer answered = offers[i];
                    if (_accept[i].Contains(p))
                    {
                        SetStatus(CareerText.Outcome(_session, _session.Accept(answered)));
                    }
                    else
                    {
                        _session.Reject(answered);
                    }

                    return;
                }
            }

            if (_selected < 0 || _selected >= _found.Count)
            {
                return;
            }

            Player pl = _found[_selected];
            if (_watch.Root.activeSelf && _watch.Contains(p))
            {
                bool wasListed = _session.IsOnShortlist(pl.Id);
                bool added = !wasListed && _session.AddToShortlist(pl.Id);
                if (wasListed)
                {
                    _session.RemoveFromShortlist(pl.Id);
                }

                SetStatus(Locale.Get(added ? "shortlist.added" : wasListed ? "shortlist.removed" : "shortlist.full"));
                return;
            }

            if (!pl.ClubId.HasValue)
            {
                if (_feeMinus.Contains(p)) { _negWageValue = Math.Max(1L, (long)(_negWageValue * 0.95)); }
                else if (_feePlus.Contains(p)) { _negWageValue = (long)(_negWageValue * 1.05) + 1L; }
                else if (_signYears.Contains(p)) { _signYearsValue = _signYearsValue % MaxContractYears + 1; }
                else if (_signRole.Contains(p)) { _negRole = NextRole(_negRole); }
                else if (_signFree.Contains(p))
                {
                    CareerSession.FreeAgentReply reply = _session.NegotiateFreeAgent(pl.Id, _negWageValue, _signYearsValue, _negRole);
                    ContractOutcome r = reply.Outcome;
                    if (r == ContractOutcome.Unhappy)
                    {
                        // Contraoferta: dice qué le molestó y qué pide; las condiciones quedan cargadas para aceptarlas con OFERTAR.
                        SetStatus(Format("career.free_counter", Locale.Get("career.free_reason." + reply.Reason), Money(reply.CounterWage), reply.CounterYears,
                            Locale.Get("promise." + reply.CounterRole)));
                        _negWageValue = reply.CounterWage;
                        _signYearsValue = reply.CounterYears;
                        _negRole = reply.CounterRole;
                        return;
                    }

                    if (r == ContractOutcome.ForeignQuota)
                    {
                        ShowQuotaAlert();
                        return;
                    }

                    SetStatus(Locale.Get(r == ContractOutcome.Accepted ? "career.sign_ok" : r == ContractOutcome.NoBudget ? "career.sign_no_budget"
                        : r == ContractOutcome.Resentful ? "contracts.result.Resentful" : "career.sign_failed"));
                    if (r == ContractOutcome.Accepted)
                    {
                        RunSearch();
                    }
                }
                else if (_scout.Contains(p))
                {
                    SendScout(pl);
                }

                return;
            }

            if (_loanRequest.Contains(p) || _loanBuyRequest.Contains(p))
            {
                DealOutcome loan = _session.RequestLoan(pl.Id, _session.LoanRequestWageShare, _loanBuyRequest.Contains(p));
                SetStatus(CareerText.Outcome(_session, loan));
                if (loan == DealOutcome.ForeignQuota)
                {
                    ShowQuotaAlert();
                }
            }
            else if (_scout.Contains(p))
            {
                SendScout(pl);
            }
            else if (_feeMinus.Contains(p)) { _fee = Math.Max(Million, (long)(_fee * (1.0 - FeeStep))); }
            else if (_feePlus.Contains(p)) { _fee = (long)(_fee * (1.0 + FeeStep)); }
            else if (_offer.Contains(p))
            {
                OfferBlock block = _session.CheckOffer(pl.Id, _fee);
                if (block != OfferBlock.None)
                {
                    long budget = _session.SpendableOnTransfers(_session.Data.UserClubId);
                    if (block == OfferBlock.ForeignQuota)
                    {
                        ShowQuotaAlert();
                        return;
                    }

                    SetStatus(block == OfferBlock.OverBudget ? Format("career.offer.over_budget", Money(_fee), Money(budget))
                        : block == OfferBlock.NotInterested ? WontComeText(pl)
                        : Locale.Get(block == OfferBlock.AlreadyAgreed ? "career.offer.already_agreed" : "career.offer.not_for_sale"));
                    return;
                }

                OfferResponse r = _session.MakeOffer(pl.Id, _fee, out long counter);
                SetStatus(r == OfferResponse.Accepted ? DealText(pl.Id, "career.offer.accepted")
                    : r == OfferResponse.CounterOffer ? Format("career.offer.counter", Money(counter)) : Locale.Get("career.offer.rejected"));
                if (r == OfferResponse.CounterOffer)
                {
                    _fee = counter;
                }
            }
            else if (_clause.Contains(p))
            {
                OfferBlock block = _session.CheckOffer(pl.Id, pl.Contract?.ReleaseClause ?? 0);
                if (block == OfferBlock.ForeignQuota)
                {
                    ShowQuotaAlert();
                    return;
                }

                if (block == OfferBlock.NotInterested)
                {
                    SetStatus(WontComeText(pl));
                    return;
                }

                SetStatus(_session.PayReleaseClause(pl.Id) ? DealText(pl.Id, "career.clause_paid") : Locale.Get("career.clause_failed"));
            }
        }


        private string WontComeText(Player p) => Format("career.offer.not_interested", FullName(p), _session.HighestRatingThatComes(p));

        // Un fichaje recién cerrado: llegó hoy, o está acordado y llega cuando abra el libro.
        private string DealText(int playerId, string doneKey) =>
            _session.AgreedDealOf(playerId) == null ? Locale.Get(doneKey) : Format("career.offer.agreed", CareerText.Date(_session.NextTransferDate));

        // ------------------------------------------------------------------ auxiliares

        /// <summary>Encoge y corre el área de diseño para que no la tape el recorte de la cámara o los bordes curvos.</summary>
        private void FitSafeArea()
        {
            Vector2 offset = UiKit.AreaOffset;
            float left = Mathf.Max(0f, UiKit.SafeLeft - offset.x), right = Mathf.Max(0f, UiKit.SafeRight - offset.x);
            float bottom = Mathf.Max(0f, UiKit.SafeBottom - offset.y), top = Mathf.Max(0f, UiKit.SafeTop - offset.y);
            _scale = Mathf.Min((UiKit.Reference.x - left - right) / UiKit.Reference.x, (UiKit.Reference.y - top - bottom) / UiKit.Reference.y);
            _shift = new Vector2((left - right) * 0.5f, (bottom - top) * 0.5f);
            Root.localScale = new Vector3(_scale, _scale, 1f);
            ((RectTransform)Root).anchoredPosition = _shift;
        }

        /// <summary>Del toque (área de diseño sin escalar) a las coordenadas de los elementos.</summary>
        private Vector2 Local(Vector2 tap) => (tap - Centre - _shift) / _scale + Centre;

        /// <inheritdoc />
        public string NewsText(NewsItem item)
        {
            string[] args = item.Args ?? Array.Empty<string>();
            var shown = new string[args.Length];
            if (item.Key == "news.record" && args.Length >= 3)
            {
                // Récord: {0} el nombre del récord (clave de texto), {1} el jugador que lo tiene y {2} la marca (un número, no un jugador).
                shown[0] = Locale.Get(args[0]);
                bool isClub = args[0] == "record.biggest_win"; // la mayor goleada la tiene un club; los goles, un jugador
                shown[1] = !int.TryParse(args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int holder) ? args[1]
                    : isClub ? (_session.Data.Club(holder)?.Name ?? args[1])
                    : _session.Data.Players.TryGetValue(holder, out Player hp) ? ShortName(hp) : args[1];
                shown[2] = args[2];
                return Inbox.Format(new NewsItem { Key = item.Key, Args = shown }, _newsTemplates);
            }

            for (int i = 0; i < args.Length; i++)
            {
                // Los avisos del motor traen el identificador del jugador: se muestra su nombre; las claves de la interfaz, su texto.
                if (args[i].StartsWith("stadium.", StringComparison.Ordinal) || args[i].StartsWith("attr.", StringComparison.Ordinal) || args[i].StartsWith("personality.", StringComparison.Ordinal) || args[i].StartsWith("agent.", StringComparison.Ordinal) || args[i].StartsWith("objective.", StringComparison.Ordinal) || args[i].StartsWith("province.", StringComparison.Ordinal) || args[i].StartsWith("project.", StringComparison.Ordinal) || args[i].StartsWith("pre.cup.", StringComparison.Ordinal))
                {
                    shown[i] = Locale.Get(args[i]);
                    continue;
                }

                shown[i] = NewsValue(NewsArgs.KindOf(item.Key, i), args[i]);
            }

            var copy = new NewsItem { Key = item.Key, Args = shown };
            return Inbox.Format(copy, _newsTemplates);
        }

        // Texto de un dato de una noticia según su tipo: nombre del jugador, monto en la moneda de la carrera, instalación o tal cual.
        private string NewsValue(NewsArgKind kind, string raw)
        {
            switch (kind)
            {
                case NewsArgKind.Player:
                    return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) && _session.Data.Players.TryGetValue(id, out Player p) ? ShortName(p) : raw;
                case NewsArgKind.Money:
                    return long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long amount) ? Money(amount) : raw;
                case NewsArgKind.Facility:
                    return Enum.TryParse(raw, out FacilityKind facility) ? Locale.Get("career.facility." + (int)facility) : raw;
                default:
                    return raw;
            }
        }

        private static Dictionary<string, string> LoadNews()
        {
            string language = Application.systemLanguage == SystemLanguage.English ? "en" : "es";
            TextAsset text = Resources.Load<TextAsset>("news_" + language) ?? Resources.Load<TextAsset>("news_es");
            try
            {
                return text != null ? Football.Core.Common.StringTable.Parse(text.text) : new Dictionary<string, string>();
            }
            catch (FormatException e)
            {
                Debug.LogWarning("Football: no se pudieron leer las noticias (" + e.Message + ")");
                return new Dictionary<string, string>();
            }
        }

        private static string FullName(Player p) => (p.FirstName + " " + p.LastName).Trim();

        private static string ShortName(Player p) => string.IsNullOrEmpty(p.FirstName) ? p.LastName : p.FirstName[0] + ". " + p.LastName;

        private static string PositionCode(Position p) => PlayerLabels.Code(p);

        private static string Money(long amount) => CareerText.Money(amount);

        private static string Num(int value) => CareerText.Num(value);

        private static string Format(string key, params object[] args) => CareerText.Format(key, args);

        private static T Next<T>(T[] values, T current)
        {
            int i = Array.IndexOf(values, current);
            return values[(i + 1) % values.Length];
        }
    }
}
