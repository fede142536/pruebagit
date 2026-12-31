using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Data;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Elección del club (segundo paso del Modo Carrera). A la izquierda, la ficha: bandera, escudo, estrellas, liga y
    /// flechas para recorrer los clubes (con contador y un filtro por jerarquía para moverse entre los 30 de Primera); en el centro, las cinco expectativas de la directiva ordenadas por prioridad
    /// («1 CRÍTICA» … «4 BAJA»); a la derecha, historia y fundación, presupuesto de fichajes, valor del club, camisetas
    /// titular y alternativa, y el estadio con su capacidad. Los datos salen de <see cref="ClubInfo"/> del archivo de equipos.
    /// Es la misma pantalla para el Modo Torneo (D-301): en el centro, en vez de lo que pide la directiva, cómo se juega.
    /// </summary>
    public sealed class CareerClubSelectScreen : CareerPage
    {
        private const int Objectives = 5;
        private const float CrestSize = 250f;
        private const float RowStep = 132f;
        private const int TournamentRules = 4;
        private static readonly string[] FilterTiers = { null, "Big", "Mid", "Development" };

        private readonly UiButton _back, _prev, _next, _go, _load, _filter, _size, _mode, _leaguePick, _withoutClub;
        private readonly CareerMarketFilters.OpenPicker _pick;
        private string _tournamentLeague;
        private bool _vintage;
        private readonly Text _counter, _title, _centreTitle;
        private readonly System.Collections.Generic.List<int> _shown = new System.Collections.Generic.List<int>();
        private int _filterIndex;
        private readonly ClubCrest _crest;
        private readonly StarRating _stars;
        private readonly FlagView _flag;
        private readonly Text _division;
        private int _sizeIndex = -1;
        private readonly Text _name, _league, _tier, _founded, _history, _budget, _value, _stadium, _capacity;
        private readonly Text[] _priority = new Text[Objectives], _objective = new Text[Objectives], _target = new Text[Objectives];
        private readonly Image[] _badge = new Image[Objectives], _badgeEdge = new Image[Objectives];
        private readonly KitView _home, _away;
        private CareerConfig _config = new CareerConfig();

        /// <summary>Club elegido (índice de <see cref="TeamCatalog.AllTeams"/>; los 30 clásicos conservan su índice de <see cref="TeamCatalog.Teams"/>).</summary>
        public int Chosen { get; private set; }

        /// <summary>
        /// Clubes de Primera elegidos (el resto juega el Nacional B); 0 = todos los clubes en una sola división.
        /// </summary>
        public int PrimeraSize
        {
            get
            {
                if (_vintage)
                {
                    return CareerSession.VintageFirstDivision;
                }

                int size = CurrentSize;
                return size >= TeamCatalog.ClassicCount && !AfaFormat ? 0 : size;
            }
        }

        /// <summary>País de la liga del torneo; null en la argentina.</summary>
        public string Country => ForTournament || Unemployed ? TeamCatalog.CountryOf(League) : null;

        /// <summary>Se inicia sin dirigir, entre las ofertas del país seleccionado.</summary>
        public bool Unemployed { get; private set; }

        /// <summary>Prestigio que corresponde a la trayectoria elegida al iniciar sin club.</summary>
        public float StartingReputation { get; private set; }

        // Liga del torneo: una de TeamCatalog.TournamentLeagues (por defecto, la Primera argentina).
        private string League => _tournamentLeague ?? TeamCatalog.TournamentLeagues[0];

        /// <summary>Se está eligiendo el club de un torneo suelto, no el de una carrera.</summary>
        public bool ForTournament { get; private set; }

        /// <summary>La carrera se juega con todos los clubes argentinos: «Fútbol vintage» (Primera de 20 y Nacional de 29) o el formato de AFA (Primera de 30 y Nacional de 19).</summary>
        public bool AllClubs => _vintage || AfaFormat;

        // Primera de 30, como hoy: el Nacional B lo juegan los demás clubes del archivo (si alcanzan), así hay ascensos y descensos de verdad.
        private bool AfaFormat => !ForTournament && !_vintage && CurrentSize >= TeamCatalog.ClassicCount
            && TeamCatalog.VintageCount - TeamCatalog.ClassicCount >= _config.MinSecondDivisionClubs;

        private int PoolCount => AllClubs ? TeamCatalog.VintageCount : TeamCatalog.ClassicCount;

        /// <summary>Cantidades ofrecidas: las del archivo que dejan al menos los clubes mínimos en el Nacional B (o «todos»).</summary>
        private int[] Sizes
        {
            get
            {
                int total = TeamCatalog.ClassicCount;
                var list = new List<int>();
                foreach (int s in _config.PrimeraSizes ?? new[] { total })
                {
                    if (s >= total || (s >= 2 && total - s >= _config.MinSecondDivisionClubs))
                    {
                        list.Add(Mathf.Min(s, total));
                    }
                }

                if (list.Count == 0)
                {
                    list.Add(total);
                }

                return list.ToArray();
            }
        }

        private int CurrentSize
        {
            get
            {
                int[] sizes = Sizes;
                if (_sizeIndex < 0 || _sizeIndex >= sizes.Length)
                {
                    _sizeIndex = Mathf.Max(0, System.Array.IndexOf(sizes, DefaultSize)); // por defecto, el formato de AFA
                }

                return Mathf.Min(sizes[_sizeIndex], TeamCatalog.ClassicCount);
            }
        }

        private const int DefaultSize = 30;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        /// <param name="pick">Abre el cuadro para elegir (la liga del torneo).</param>
        public CareerClubSelectScreen(Transform root, ICareerHost host, CareerMarketFilters.OpenPicker pick) : base(root, "ElegirClub", host)
        {
            _pick = pick;
            Transform p = Panel;
            _back = UiKit.Button(p, "Volver", new Vector2(160f, 1020f), new Vector2(220f, 70f), Locale.Get("career.back"), 28, UiTheme.Button);
            _title = UiTheme.Heading(p, "Titulo", new Vector2(520f, 1020f), new Vector2(420f, 80f), Locale.Get("career.pick_club"), 50, UiTheme.Text);
            _filter = UiKit.Button(p, "Filtro", new Vector2(1610f, 1020f), new Vector2(270f, 70f), string.Empty, 24, UiTheme.Button);
            _counter = UiKit.Label(p, "Contador", new Vector2(1845f, 1020f), new Vector2(110f, 60f), string.Empty, 28, UiTheme.TextDim);
            _size = UiKit.Button(p, "CantidadPrimera", new Vector2(1265f, 1020f), new Vector2(400f, 70f), string.Empty, 23, UiTheme.Button);
            _mode = UiKit.Button(p, "Modalidad", new Vector2(905f, 1020f), new Vector2(290f, 70f), string.Empty, 23, UiTheme.AccentDark);

            _leaguePick = UiKit.Button(p, "LigaDelTorneo", new Vector2(1160f, 1020f), new Vector2(560f, 70f), string.Empty, 27, UiTheme.AccentDark);

            // Ficha del club.
            UiTheme.Frame(p, "Ficha", new Vector2(330f, 545f), new Vector2(580f, 760f));
            _flag = new FlagView(p, new Vector2(110f, 885f), new Vector2(84f, 54f));
            _flag.Set(NationFlag.All[0]);
            _league = UiKit.Label(p, "Liga", new Vector2(370f, 885f), new Vector2(400f, 40f), Locale.Get("career.league"), 25, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _crest = new ClubCrest(p, new Vector2(330f, 665f), CrestSize);
            _prev = UiKit.Button(p, "Anterior", new Vector2(95f, 665f), new Vector2(90f, 120f), "<", 54, UiTheme.Button);
            _next = UiKit.Button(p, "Siguiente", new Vector2(565f, 665f), new Vector2(90f, 120f), ">", 54, UiTheme.Button);
            _name = UiKit.Label(p, "Club", new Vector2(330f, 465f), new Vector2(540f, 64f), string.Empty, 38, UiTheme.Text);
            _stars = new StarRating(p, new Vector2(330f, 400f));
            _tier = UiKit.Label(p, "Jerarquia", new Vector2(330f, 345f), new Vector2(540f, 40f), string.Empty, 24, UiTheme.Gold);
            _division = UiKit.Label(p, "Division", new Vector2(330f, 298f), new Vector2(540f, 40f), string.Empty, 24, UiTheme.Accent);
            _stadium = UiKit.Label(p, "Estadio", new Vector2(330f, 250f), new Vector2(540f, 44f), string.Empty, 26, UiTheme.Text);
            _capacity = UiKit.Label(p, "Capacidad", new Vector2(330f, 205f), new Vector2(540f, 40f), string.Empty, 25, UiTheme.TextDim);

            // Expectativas de la directiva.
            UiTheme.Frame(p, "Expectativas", new Vector2(960f, 545f), new Vector2(640f, 760f));
            _centreTitle = UiKit.Label(p, "ExpTitulo", new Vector2(960f, 885f), new Vector2(600f, 44f), string.Empty, 28, UiTheme.Accent);
            for (int i = 0; i < Objectives; i++)
            {
                float y = 790f - i * RowStep;
                // Etiqueta de prioridad: solo contorno (nunca relleno), como en el manual.
                _badgeEdge[i] = UiKit.Panel(p, "PrioridadBorde" + i, new Vector2(740f, y), new Vector2(180f, 56f), UiTheme.Line);
                _badge[i] = UiKit.Panel(p, "Prioridad" + i, new Vector2(740f, y), new Vector2(176f, 52f), new Color(0.04f, 0.075f, 0.06f, 1f));
                _priority[i] = UiKit.Label(p, "PrioridadTexto" + i, new Vector2(740f, y), new Vector2(176f, 56f), string.Empty, 25, Color.white);
                _objective[i] = UiKit.Label(p, "Objetivo" + i, new Vector2(1045f, y + 16f), new Vector2(400f, 36f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
                _target[i] = UiKit.Label(p, "Meta" + i, new Vector2(1045f, y - 20f), new Vector2(400f, 34f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            }

            // Historia, dinero y camisetas.
            UiTheme.Frame(p, "Historia", new Vector2(1590f, 545f), new Vector2(580f, 760f));
            _founded = UiKit.Label(p, "Fundacion", new Vector2(1590f, 885f), new Vector2(540f, 44f), string.Empty, 28, UiTheme.Accent);
            _history = UiKit.Label(p, "HistoriaTexto", new Vector2(1590f, 770f), new Vector2(520f, 170f), string.Empty, 23, UiTheme.Text, TextAnchor.UpperLeft);
            _history.horizontalOverflow = HorizontalWrapMode.Wrap;
            _budget = UiKit.Label(p, "Presupuesto", new Vector2(1590f, 640f), new Vector2(540f, 40f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            _value = UiKit.Label(p, "Valor", new Vector2(1590f, 595f), new Vector2(540f, 40f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            UiKit.Label(p, "Titular", new Vector2(1460f, 530f), new Vector2(240f, 36f), Locale.Get("career.kit_home"), 25, UiTheme.TextDim);
            UiKit.Label(p, "Alternativa", new Vector2(1720f, 530f), new Vector2(240f, 36f), Locale.Get("career.kit_away"), 25, UiTheme.TextDim);
            _home = new KitView(p, new Vector2(1460f, 355f), new Vector2(240f, 300f));
            _away = new KitView(p, new Vector2(1720f, 355f), new Vector2(240f, 300f));

            _go = UiKit.Button(p, "Dirigir", new Vector2(960f, 90f), new Vector2(560f, 100f), Locale.Get("career.take_club"), 38, UiTheme.AccentDark);
            _withoutClub = UiKit.Button(p, "SinClub", new Vector2(1590f, 90f), new Vector2(480f, 86f), Locale.Get("jobs.start_free"), 28, UiTheme.Button);
            _load = UiKit.Button(p, "Continuar", new Vector2(1590f, 90f), new Vector2(480f, 86f), Locale.Get("career.continue"), 32, UiTheme.Button);
        }

        /// <summary>Prepara la pantalla para la carrera o para el torneo.</summary>
        /// <param name="tournament">Modo Torneo.</param>
        /// <param name="hasSave">Hay un torneo guardado para continuar.</param>
        public void UseFor(bool tournament, bool hasSave)
        {
            ForTournament = tournament;
            _title.text = Locale.Get(tournament ? "career.new_tournament" : "career.pick_club");
            _centreTitle.text = Locale.Get(tournament ? "tournament.how" : "career.board_expectations");
            _back.Label.text = Locale.Get(tournament ? "career.exit" : "career.back");
            _go.Label.text = Locale.Get(tournament ? "career.start" : "career.take_club");
            _load.SetVisible(tournament && hasSave);
            _mode.SetVisible(!tournament);
            _withoutClub.SetVisible(!tournament);
            _size.SetVisible(!tournament);
            _leaguePick.SetVisible(tournament);
            _division.gameObject.SetActive(!tournament);
            _budget.gameObject.SetActive(!tournament);
            _value.gameObject.SetActive(!tournament);
        }

        /// <summary>Parámetros de la directiva para describir las expectativas.</summary>
        public void Configure(CareerConfig config)
        {
            _config = config ?? new CareerConfig();
        }

        /// <summary>Preselecciona un club.</summary>
        public void Select(int index)
        {
            Chosen = Mathf.Clamp(index, 0, TeamCatalog.ClassicCount - 1);
            _vintage = false;
            _tournamentLeague = null; // el club que viene elegido es argentino
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            TeamDefinition team = TeamCatalog.AllTeams[Chosen];
            ClubInfo info = team.Club ?? new ClubInfo();
            _crest.Set(team);
            _name.text = team.Name;
            _stars.Set(TeamCatalog.RatingAll(Chosen));
            ClubTier tier = BoardExpectations.ParseTier(info.Tier);
            RebuildShown();
            _filter.Label.text = Locale.Get("career.filter") + ": " + Locale.Get("career.filter." + _filterIndex);
            _counter.text = Mathf.Max(1, _shown.IndexOf(Chosen) + 1) + " / " + _shown.Count;
            _tier.text = Locale.Get("career.tier." + (int)tier);
            int size = PrimeraSize;
            _leaguePick.Label.text = CareerText.Format("tournament.league", TeamCatalog.LeagueLabel(League));
            _league.text = ForTournament ? TeamCatalog.LeagueLabel(League) : Locale.Get("career.league");
            _flag.Set(NationFlag.OfLeague(Country));
            _mode.Label.text = Locale.Get(_vintage ? "career.mode.vintage" : "career.mode.classic");
            _size.Label.text = _vintage ? Locale.Get("career.vintage_split")
                : size == 0 ? Locale.Get("career.primera_all") : CareerText.Format("career.primera_size", size, PoolCount - size);
            int division = ForTournament ? 1 : CareerSession.PreviewDivisions(AllClubs ? TeamCatalog.VintageDatabase : TeamCatalog.Database, size)[Chosen]; // el torneo no tiene divisiones
            _division.text = size == 0 ? Locale.Get("career.division_single") : Locale.Get(division == 1 ? "career.division_primera" : "career.division_b");
            _division.color = division == 1 || size == 0 ? UiTheme.Accent : UiTheme.Warning;
            _stadium.text = string.IsNullOrEmpty(info.City) ? info.Stadium : info.Stadium + " · " + info.City;
            _capacity.text = CareerText.Format("career.capacity", CareerText.Count(info.Capacity));
            _founded.text = info.Founded > 0 ? CareerText.Format("career.founded", info.Founded) : team.Name;
            _history.text = info.History;
            _budget.text = Locale.Get("career.transfer_budget") + ": " + CareerText.Money(info.TransferBudget * _config.PesosPerDollar);
            _value.text = Locale.Get("career.club_value") + ": " + CareerText.Money(info.ClubValue * _config.PesosPerDollar);
            _home.Set(team, false); // la foto real de la camiseta si está en Assets/MisCamisetas; si no, la plana con los colores del club
            _away.Set(team, true);

            if (ForTournament)
            {
                ShowRules();
                return;
            }

            int clubsInDivision = size == 0 ? TeamCatalog.ClassicCount : division == 1 ? size : PoolCount - size;
            List<BoardObjective> objectives = BoardExpectations.Generate(tier, clubsInDivision, _config.Board, size == 0 ? 1 : division);
            for (int i = 0; i < Objectives; i++)
            {
                ShowRow(i, true);
                BoardObjective o = objectives[i];
                _badgeEdge[i].color = BoardText.PriorityColor(o.Priority);
                _priority[i].color = BoardText.PriorityColor(o.Priority);
                _priority[i].text = BoardText.Priority(o);
                _objective[i].text = BoardText.Category(o.Category);
                _target[i].text = BoardText.Target(o, _config);
            }
        }

        // Cómo se juega el torneo, en las mismas filas que las expectativas de la carrera.
        private void ShowRules()
        {
            for (int i = 0; i < Objectives; i++)
            {
                ShowRow(i, i < TournamentRules);
                if (i < TournamentRules)
                {
                    _badgeEdge[i].color = UiTheme.Accent;
                    _priority[i].color = UiTheme.AccentText;
                    _priority[i].text = CareerText.Num(i + 1);
                    _objective[i].text = Locale.Get("tournament.rule." + i);
                    _target[i].text = i == 0 && Country != null ? CareerText.Format("tournament.rule.0.abroad", CountClubs())
                        : Locale.Get("tournament.rule." + i + ".detail");
                }
            }
        }

        private int CountClubs() => System.Array.FindAll(TeamCatalog.AllTeams, t => TeamCatalog.PlaysTournament(t, League)).Length;

        private void ShowRow(int i, bool on)
        {
            _badgeEdge[i].gameObject.SetActive(on);
            _badge[i].gameObject.SetActive(on);
            _priority[i].gameObject.SetActive(on);
            _objective[i].gameObject.SetActive(on);
            _target[i].gameObject.SetActive(on);
        }

        private int CurrentIndex()
        {
            int unused = CurrentSize; // asegura el valor inicial
            return _sizeIndex;
        }

        private void RebuildShown()
        {
            _shown.Clear();
            int pool = ForTournament ? TeamCatalog.AllTeams.Length : PoolCount; // los clásicos son los primeros de la lista completa
            for (int i = 0; i < pool; i++)
            {
                if (ForTournament && !TeamCatalog.PlaysTournament(TeamCatalog.AllTeams[i], League))
                {
                    continue;
                }

                if (FilterTiers[_filterIndex] == null || TeamCatalog.AllTeams[i].Club?.Tier == FilterTiers[_filterIndex])
                {
                    _shown.Add(i);
                }
            }
        }

        private void PickLeague()
        {
            string[] leagues = TeamCatalog.TournamentLeagues;
            _pick(Locale.Get("team.league.pick"), System.Array.ConvertAll(leagues, TeamCatalog.LeagueLabel), System.Array.IndexOf(leagues, League), i =>
            {
                _tournamentLeague = leagues[i];
                _filterIndex = 0;
                RebuildShown();
                Chosen = _shown.Contains(Chosen) || _shown.Count == 0 ? Chosen : _shown[0];
                Refresh();
            });
        }

        private void Step(int direction)
        {
            RebuildShown();
            if (_shown.Count == 0)
            {
                return;
            }

            int at = _shown.IndexOf(Chosen);
            Chosen = _shown[at < 0 ? 0 : (at + direction + _shown.Count) % _shown.Count];
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p)) { Host.Request(ForTournament ? CareerAction.Exit : CareerAction.BackToManager); return; }
            if (_load.Contains(p)) { Host.Request(CareerAction.LoadGame); return; }
            if (_withoutClub.Contains(p))
            {
                string[] countries = TeamCatalog.TournamentLeagues;
                _pick(Locale.Get("jobs.country"), System.Array.ConvertAll(countries, TeamCatalog.LeagueLabel), 0, country =>
                {
                    _tournamentLeague = countries[country];
                    _pick(Locale.Get("jobs.experience"), new[] { Locale.Get("jobs.experience_0"), Locale.Get("jobs.experience_1"), Locale.Get("jobs.experience_2") }, 0, experience =>
                    {
                        StartingReputation = new[] { 35f, 50f, 70f }[experience];
                        Unemployed = true;
                        Host.Request(CareerAction.NewGame);
                    });
                });
                return;
            }

            if (_go.Contains(p)) { Unemployed = false; Host.Request(CareerAction.NewGame); return; }
            if (_prev.Contains(p)) { Step(-1); }
            else if (_next.Contains(p)) { Step(1); }
            else if (ForTournament && _leaguePick.Contains(p))
            {
                PickLeague();
                return;
            }
            else if (!ForTournament && _mode.Contains(p))
            {
                _vintage = !_vintage;
                _sizeIndex = -1;
                RebuildShown();
                if (!_shown.Contains(Chosen) && _shown.Count > 0)
                {
                    Chosen = _shown[0];
                }
            }
            else if (!ForTournament && !_vintage && _size.Contains(p))
            {
                int[] sizes = Sizes;
                _sizeIndex = (CurrentIndex() + 1) % sizes.Length;
                RebuildShown();
                if (!_shown.Contains(Chosen) && _shown.Count > 0)
                {
                    Chosen = _shown[0]; // el elegido solo está en el formato con todos los clubes
                }
            }
            else if (_filter.Contains(p))
            {
                _filterIndex = (_filterIndex + 1) % FilterTiers.Length;
                RebuildShown();
                if (_shown.Count > 0 && !_shown.Contains(Chosen))
                {
                    Chosen = _shown[0];
                }
            }
            else { return; }

            Refresh();
        }
    }
}
