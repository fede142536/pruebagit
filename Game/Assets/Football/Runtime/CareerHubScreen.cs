using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Football.Core.Career;
using Football.Core.Competitions;
using Football.Core.Data;
using Football.Core.Domain;
using Football.Core.Management;
using Football.Core.MatchSim;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Central de la carrera: arriba a la izquierda, el cartel con el escudo y la competición; debajo, el pedido de los socios
    /// (si lo hay) con «Aceptar rebaja» y «Mantener precio», y el buzón. En el centro, la tarjeta del próximo partido (fecha,
    /// jornada, clima, los dos escudos con sus estrellas, JUGAR y SIMULAR o AVANZAR) y una tira de calendario de cinco
    /// días. A la derecha, la tabla compacta. Todo se lee de <see cref="CareerSession"/>.
    /// </summary>
    public sealed class CareerHubScreen : CareerPage
    {
        private const int CalendarDays = 4;
        private const int PageRows = 13;
        private const int TableRows = PageRows + 1; // más el encabezado
        private const float TableRowHeight = 52f;
        private const int TableFont = 27; // en el teléfono, menos de esto no se lee
        private const float PagerY = 160f;
        private const float LeftX = 280f, LeftWidth = 500f;
        private const int NewsRows = 3;
        private const int MatterRows = 3;
        private const float MatterStep = 70f, NewsStep = 129f;
        private const int TabCount = 5;
        private const int CupMode = 3;
        private const int ContinentalMode = 4;
        private int _continentalView; // 0 = tabla del grupo, 1 = mis partidos (se alterna tocando otra vez la solapa)
        private const int CupRows = 11;
        private const float CupRowHeight = 52f;
        private const float CrestSize = 120f;
        private const float DayWidth = 132f, DayStep = 138f;

        private readonly ClubCrest _bannerCrest, _homeCrest, _awayCrest;
        private readonly Text _bannerClub, _bannerCompetition, _date, _round, _weather, _homeName, _awayName, _versus, _noMatch;
        private readonly StarRating _homeStars, _awayStars;
        private readonly UiButton _play, _advance, _accept, _keep;
        private readonly GameObject _requestGroup, _matchGroup;
        private readonly Text _mattersTitle, _mattersNone, _newsNone;
        private readonly UiButton _openInbox;
        private readonly MatterRow[] _matterRow = new MatterRow[MatterRows];
        private List<Matter> _matters = new List<Matter>();
        private readonly HashSet<string> _known = new HashSet<string>(); // asuntos que ya estaban: solo uno nuevo frena el avance de días
        private readonly Text _progressMatches, _progressGoals;
        private readonly Image _progressMatchesFill, _progressGoalsFill;
        private const float AutoDaySeconds = 1.5f; // un día cada 1,5 s para ver las novedades de cada jornada
        private bool _auto;
        private float _autoTimer;

        // elección de cómo vivir el partido de hoy (jugar, resultado rápido o vista táctica) y su resultado
        private readonly GameObject _mode;
        private readonly UiButton _modePlay, _modeQuick, _modeWatch, _modeBack, _modeOptions, _modeDone;
        private readonly Text _modeTitle, _modeScore, _matchLine, _lineupText, _kitNote;
        private readonly KitShowroom[] _kitModels = new KitShowroom[2];
        private readonly ClubCrest[] _kitCrests = new ClubCrest[2];
        private readonly UiButton[,] _kitButtons = new UiButton[2, 2];
        private readonly KitView[,] _kits = new KitView[2, 2]; // [lado (0 local, 1 visitante), camiseta (0 titular, 1 alternativa)]
        private readonly Text _leftTitle, _rightTitle;
        private readonly UiButton _lineupButton;
        private bool _reopenPrematch;
        private readonly GameObject _modeChoices;
        private readonly Text _request;
        private readonly NewsRow[] _news = new NewsRow[NewsRows];
        private readonly Text[] _dayName = new Text[CalendarDays], _dayNumber = new Text[CalendarDays], _dayMatch = new Text[CalendarDays];
        private readonly Image[] _dayCell = new Image[CalendarDays];
        private readonly UiButton[] _tableTabs = new UiButton[TabCount];
        private readonly TextGrid _table;
        private int _tableMode;
        private int _tablePage = -1; // -1: la página donde está el club del usuario
        private readonly UiButton _tablePrev, _tableNext;
        private readonly Text _tableRange, _cupTitle, _cupBye;
        private readonly TextGrid _cup;
        private readonly UiButton _openCalendar, _openHistory, _openStandings, _openStats, _openReports, _openMatchday;
        private int _cupRound = -1; // -1: la ronda del usuario
        private int _cupPage;       // página de cruces dentro de la ronda
        private int _autoKind = -1;  // 0 sin partido, 1 liga, 2 copa: al cambiar se elige la tabla que corresponde

        // cartel de campeón o de fin de torneo
        private readonly GameObject _ceremony;
        private readonly Text _ceremonyTitle, _ceremonySub, _ceremonyDetail;
        private readonly UiButton _ceremonyNext, _ceremonyHistory;
        private readonly Image[] _ceremonyStars = new Image[5];
        private readonly Queue<CompetitionRecord> _ceremonies = new Queue<CompetitionRecord>();

        /// <summary>Crea la pantalla (oculta).</summary>
        public CareerHubScreen(Transform root, ICareerHost host) : base(root, "Central", host)
        {
            Transform p = Panel;

            // Cartel del club y la competición.
            UiTheme.Frame(p, "Cartel", new Vector2(LeftX, 932f), new Vector2(LeftWidth, 96f));
            UiKit.Panel(p, "CartelAcento", new Vector2(34f, 932f), new Vector2(8f, 96f), UiTheme.Accent);
            _bannerCrest = new ClubCrest(p, new Vector2(88f, 932f), 78f);
            _bannerClub = UiKit.Label(p, "CartelClub", new Vector2(332f, 951f), new Vector2(380f, 46f), string.Empty, 29, UiTheme.Text, TextAnchor.MiddleLeft);
            _bannerCompetition = UiKit.Label(p, "CartelTorneo", new Vector2(332f, 910f), new Vector2(380f, 34f), string.Empty, 23, UiTheme.Accent, TextAnchor.MiddleLeft);

            // Por resolver: lo que espera una respuesta. No se va hasta que se resuelve.
            UiTheme.Frame(p, "Asuntos", new Vector2(LeftX, 743f), new Vector2(LeftWidth, 270f));
            _mattersTitle = UiKit.Label(p, "AsuntosTitulo", new Vector2(LeftX, 853f), new Vector2(460f, 38f), Locale.Get("matter.title"), 27, UiTheme.Amber, TextAnchor.MiddleLeft);
            _mattersNone = UiKit.Label(p, "SinAsuntos", new Vector2(LeftX, 728f), new Vector2(440f, 130f), Locale.Get("matter.none"), 24, UiTheme.TextDim);
            _mattersNone.horizontalOverflow = HorizontalWrapMode.Wrap;
            for (int i = 0; i < MatterRows; i++)
            {
                _matterRow[i] = new MatterRow(p, "Asunto" + i, new Vector2(LeftX, 796f - i * MatterStep), new Vector2(480f, 64f), 23);
            }

            // Progreso de la temporada (abajo, bajo el calendario de los próximos días).
            Transform pg = CreateGroup(p, "Progreso");
            UiKit.Panel(pg, "ProgresoPartidosFondo", new Vector2(700f, 122f), new Vector2(290f, 14f), UiTheme.Line);
            _progressMatchesFill = UiKit.Panel(pg, "ProgresoPartidos", new Vector2(700f, 122f), new Vector2(0f, 14f), UiTheme.Accent);
            _progressMatches = UiKit.Label(pg, "ProgresoPartidosTexto", new Vector2(700f, 94f), new Vector2(300f, 34f), string.Empty, 22, UiTheme.TextDim);
            UiKit.Panel(pg, "ProgresoObjetivosFondo", new Vector2(980f, 122f), new Vector2(240f, 14f), UiTheme.Line);
            _progressGoalsFill = UiKit.Panel(pg, "ProgresoObjetivos", new Vector2(980f, 122f), new Vector2(0f, 14f), UiTheme.Gold);
            _progressGoals = UiKit.Label(pg, "ProgresoObjetivosTexto", new Vector2(980f, 94f), new Vector2(256f, 34f), string.Empty, 22, UiTheme.TextDim);

            // Noticias: las últimas, con el color de su tema. Todas, en el buzón completo.
            UiTheme.Frame(p, "Noticias", new Vector2(LeftX, 383f), new Vector2(LeftWidth, 444f));
            UiKit.Label(p, "NoticiasTitulo", new Vector2(150f, 574f), new Vector2(200f, 38f), Locale.Get("news.title"), 27, UiTheme.Accent, TextAnchor.MiddleLeft);
            _openInbox = UiKit.Button(p, "AbrirBuzon", new Vector2(400f, 574f), new Vector2(240f, 46f), string.Empty, 22, UiTheme.Button);
            _newsNone = UiKit.Label(p, "SinNoticias", new Vector2(LeftX, 420f), new Vector2(440f, 60f), Locale.Get("news.none"), 24, UiTheme.TextDim);
            for (int i = 0; i < NewsRows; i++)
            {
                _news[i] = new NewsRow(p, "Noticia" + i, new Vector2(LeftX, 486f - i * NewsStep), new Vector2(480f, 124f), 25); // tres con lugar para leerlas enteras; las demás, en el buzón
            }

            _openCalendar = UiKit.Button(p, "AbrirCalendario", new Vector2(112f, 122f), new Vector2(164f, 62f), Locale.Get("career.cal.open"), 22, UiTheme.Button);
            _openHistory = UiKit.Button(p, "AbrirHistorial", new Vector2(280f, 122f), new Vector2(164f, 62f), Locale.Get("career.history.open"), 22, UiTheme.Button);
            _openReports = UiKit.Button(p, "AbrirInformes", new Vector2(448f, 122f), new Vector2(164f, 62f), Locale.Get("career.reports.open"), 22, UiTheme.Button);
            _openStandings = UiKit.Button(p, "AbrirTabla", new Vector2(1323f, 94f), new Vector2(364f, 58f), Locale.Get("career.standings.open"), 24, UiTheme.AccentDark);
            _openStats = UiKit.Button(p, "AbrirEstadisticas", new Vector2(1697f, 94f), new Vector2(364f, 58f), Locale.Get("stats.open"), 24, UiTheme.AccentDark);

            // Tarjeta del próximo partido.
            UiTheme.Frame(p, "Partido", new Vector2(825f, 660f), new Vector2(560f, 640f));
            _date = UiKit.Label(p, "Fecha", new Vector2(825f, 945f), new Vector2(520f, 44f), string.Empty, 28, UiTheme.Text);
            _round = UiKit.Label(p, "Jornada", new Vector2(825f, 900f), new Vector2(530f, 42f), string.Empty, 25, UiTheme.Accent);
            _weather = UiKit.Label(p, "Clima", new Vector2(825f, 860f), new Vector2(530f, 38f), string.Empty, 26, UiTheme.TextDim);
            _weather.font = UiArt.Button; // la angosta: hay estadios de nombre muy largo
            _matchGroup = CreateGroup(p, "Rivales").gameObject;
            Transform m = _matchGroup.transform;
            _homeCrest = new ClubCrest(m, new Vector2(690f, 740f), CrestSize);
            _awayCrest = new ClubCrest(m, new Vector2(960f, 740f), CrestSize);
            _versus = UiKit.Label(m, "Vs", new Vector2(825f, 740f), new Vector2(120f, 60f), "VS", 40, UiTheme.TextDim);
            _homeName = UiKit.Label(m, "Local", new Vector2(690f, 649f), new Vector2(264f, 74f), string.Empty, 25, UiTheme.Text);
            _awayName = UiKit.Label(m, "Visitante", new Vector2(960f, 649f), new Vector2(264f, 74f), string.Empty, 25, UiTheme.Text);
            _homeName.horizontalOverflow = _awayName.horizontalOverflow = HorizontalWrapMode.Wrap; // «Gimnasia y Esgrima La Plata» va en dos renglones, no más chico
            _homeStars = new StarRating(m, new Vector2(690f, 600f));
            _awayStars = new StarRating(m, new Vector2(960f, 600f));
            _noMatch = UiKit.Label(p, "SinPartido", new Vector2(825f, 680f), new Vector2(500f, 60f), string.Empty, 28, UiTheme.TextDim);
            _openMatchday = UiKit.Button(p, "AbrirPrevia", new Vector2(825f, 505f), new Vector2(420f, 64f), Locale.Get("matchday.title"), 28, UiTheme.Button);
            _play = UiKit.Button(p, "Jugar", new Vector2(825f, 395f), new Vector2(420f, 84f), Locale.Get("career.play"), 34, UiTheme.AccentDark);
            _advance = UiKit.Button(p, "Avanzar", new Vector2(825f, 395f), new Vector2(420f, 84f), Locale.Get("career.advance"), 34, UiTheme.AccentDark);

            // Calendario de los próximos días.
            for (int i = 0; i < CalendarDays; i++)
            {
                float x = 825f + (i - (CalendarDays - 1) * 0.5f) * DayStep;
                _dayCell[i] = UiTheme.Frame(p, "Dia" + i, new Vector2(x, 235f), new Vector2(DayWidth, 170f));
                _dayName[i] = UiKit.Label(p, "DiaNombre" + i, new Vector2(x, 295f), new Vector2(DayWidth, 34f), string.Empty, 22, UiTheme.TextDim);
                _dayNumber[i] = UiKit.Label(p, "DiaNumero" + i, new Vector2(x, 250f), new Vector2(DayWidth, 50f), string.Empty, 34, UiTheme.Text);
                _dayMatch[i] = UiKit.Label(p, "DiaPartido" + i, new Vector2(x, 190f), new Vector2(DayWidth - 4f, 60f), string.Empty, 24, UiTheme.Accent);
                _dayMatch[i].font = UiArt.Button; // la angosta: «Independiente» entra sin achicarse
            }

            // Tabla compacta.
            UiTheme.Frame(p, "Tabla", new Vector2(1510f, 560f), new Vector2(760f, 860f));
            string[] keys = { "career.table.tournament", "career.table.annual", "career.table.averages", "career.table.cup", "career.table.continental" };
            for (int i = 0; i < _tableTabs.Length; i++)
            {
                _tableTabs[i] = UiKit.Button(p, "TablaModo" + i, new Vector2(1205f + i * 148f, 950f), new Vector2(142f, 56f), Locale.Get(keys[i]), 22, UiTheme.Button);
            }

            _tablePrev = UiKit.Button(p, "TablaAnterior", new Vector2(1330f, PagerY), new Vector2(90f, 46f), "<", 28, UiTheme.Button);
            _tableNext = UiKit.Button(p, "TablaSiguiente", new Vector2(1690f, PagerY), new Vector2(90f, 46f), ">", 28, UiTheme.Button);
            _tableRange = UiKit.Label(p, "TablaRango", new Vector2(1510f, PagerY), new Vector2(190f, 40f), string.Empty, 22, UiTheme.TextDim);
            _table = new TextGrid(p, "Posiciones", new Vector2(1136f, 890f), TableRowHeight, new[] { 1160f, 1337f, 1531f, 1598f, 1660f, 1722f, 1784f, 1848f },
                new[] { 48f, 300f, 72f, 62f, 62f, 62f, 62f, 66f }, TableRows, TableFont);

            // Cruces de la copa: local, resultado y visitante de cada partido de la ronda.
            _cupTitle = UiKit.Label(p, "CopaTitulo", new Vector2(1510f, 892f), new Vector2(720f, 42f), string.Empty, 27, UiTheme.Gold);
            _cup = new TextGrid(p, "Cruces", new Vector2(1140f, 842f), CupRowHeight, new[] { 1300f, 1510f, 1720f }, new[] { 316f, 100f, 316f }, CupRows + 1, 25);
            _cupBye = UiKit.Label(p, "CopaDirecto", new Vector2(1510f, 218f), new Vector2(720f, 50f), string.Empty, 22, UiTheme.TextDim);
            _cupBye.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Cartel de campeón: tapa la central hasta que se toca CONTINUAR.
            _ceremony = CreateGroup(p, "Cartel").gameObject;
            Transform c = _ceremony.transform;
            UiKit.Panel(c, "Velo", new Vector2(960f, 540f), new Vector2(1920f, 1080f), new Color(0f, 0f, 0f, 0.75f));
            UiArt.Shape(UiKit.Panel(c, "FondoTarjeta", new Vector2(960f, 540f), new Vector2(980f, 620f), UiTheme.Card), UiArt.Chamfer); // opaco: el marco solo es translúcido
            UiTheme.Frame(c, "Tarjeta", new Vector2(960f, 540f), new Vector2(980f, 620f));
            for (int i = 0; i < _ceremonyStars.Length; i++)
            {
                _ceremonyStars[i] = UiKit.Panel(c, "Trofeo" + i, new Vector2(960f + (i - 2) * 100f, 720f), new Vector2(84f, 84f), UiTheme.Gold);
                _ceremonyStars[i].sprite = UiKit.StarSprite;
            }

            _ceremonyTitle = UiKit.Label(c, "CartelTitulo", new Vector2(960f, 610f), new Vector2(900f, 90f), string.Empty, 64, UiTheme.Gold);
            _ceremonySub = UiKit.Label(c, "CartelSub", new Vector2(960f, 530f), new Vector2(900f, 50f), string.Empty, 32, UiTheme.Text);
            _ceremonyDetail = UiKit.Label(c, "CartelDetalle", new Vector2(960f, 470f), new Vector2(900f, 50f), string.Empty, 26, UiTheme.TextDim);
            _ceremonyNext = UiKit.Button(c, "CartelContinuar", new Vector2(760f, 350f), new Vector2(340f, 84f), Locale.Get("ceremony.continue"), 30, UiTheme.AccentDark);
            _ceremonyHistory = UiKit.Button(c, "CartelHistorial", new Vector2(1160f, 350f), new Vector2(340f, 84f), Locale.Get("ceremony.history"), 28, UiTheme.Button);
            _ceremony.SetActive(false);

            // Pedido de los socios: la pregunta que se abre al tocar su renglón en «Para resolver».
            _requestGroup = CreateGroup(p, "PedidoSocios").gameObject;
            Transform r = _requestGroup.transform;
            UiKit.Panel(r, "Velo", new Vector2(960f, 540f), new Vector2(1920f, 1080f), new Color(0f, 0f, 0f, 0.75f));
            UiTheme.FrameEdge(UiTheme.Frame(r, "Pedido", new Vector2(960f, 560f), new Vector2(1060f, 480f))).color = UiTheme.Amber;
            UiKit.Label(r, "PedidoTitulo", new Vector2(960f, 740f), new Vector2(940f, 60f), Locale.Get("supporters.title"), 42, UiTheme.Amber);
            _request = UiKit.Label(r, "PedidoTexto", new Vector2(960f, 600f), new Vector2(940f, 190f), string.Empty, 29, UiTheme.Text);
            _request.horizontalOverflow = HorizontalWrapMode.Wrap;
            _accept = UiKit.Button(r, "Aceptar", new Vector2(700f, 400f), new Vector2(480f, 84f), Locale.Get("supporters.accept"), 27, UiTheme.AccentDark);
            _keep = UiKit.Button(r, "Mantener", new Vector2(1220f, 400f), new Vector2(480f, 84f), Locale.Get("supporters.keep"), 27, UiTheme.Button);
            _requestGroup.SetActive(false);

            // Pantalla previa al partido: camiseta, alineación y modo de juego. Tapa la central hasta que se elige un modo o se vuelve.
            _mode = CreateGroup(p, "ModoPartido").gameObject;
            Transform q = _mode.transform;
            UiKit.Panel(q, "Velo", new Vector2(960f, 540f), new Vector2(1920f, 1080f), new Color(0f, 0f, 0f, 0.8f));
            UiTheme.Frame(q, "Tarjeta", new Vector2(960f, 540f), new Vector2(1760f, 880f));
            _modeTitle = UiKit.Label(q, "ModoTitulo", new Vector2(960f, 925f), new Vector2(1600f, 60f), Locale.Get("career.mode.title"), 40, UiTheme.Gold);
            _modeChoices = CreateGroup(q, "Opciones").gameObject;
            Transform o = _modeChoices.transform;
            _matchLine = UiKit.Label(o, "PartidoLinea", new Vector2(960f, 865f), new Vector2(1600f, 40f), string.Empty, 26, UiTheme.TextDim);

            // Camisetas de los dos equipos (local a la izquierda, visitante a la derecha); cada uno elige titular o alternativa.
            UiArt.StadiumPanel(o, new Vector2(960f, 636f), new Vector2(1670f, 374f), new Color(0.72f, 0.78f, 0.84f));
            for (int side = 0; side < 2; side++)
            {
                float cx = side == 0 ? 310f : 1610f;
                UiKit.Panel(o, "Ficha" + side, new Vector2(cx, 636f), new Vector2(370f, 374f), new Color(0.035f, 0.06f, 0.1f, 0.9f));
                _kitCrests[side] = new ClubCrest(o, new Vector2(cx - 134f, 772f), 76f);
                for (int k = 0; k < 2; k++)
                {
                    float x = cx + (k == 0 ? -88f : 88f);
                    _kits[side, k] = new KitView(o, new Vector2(x, 620f), new Vector2(150f, 172f));
                    _kitButtons[side, k] = UiKit.Button(o, "CamisetaTexto" + side + k, new Vector2(x, 492f), new Vector2(168f, 64f), Locale.Get(k == 0 ? "career.kit_home" : "career.kit_away"), 24, UiTheme.Button);
                }
            }
            _leftTitle = UiKit.Label(o, "LocalTitulo", new Vector2(347f, 772f), new Vector2(255f, 84f), string.Empty, 31, UiTheme.Text);
            _rightTitle = UiKit.Label(o, "VisitanteTitulo", new Vector2(1647f, 772f), new Vector2(255f, 84f), string.Empty, 31, UiTheme.Text);
            UiKit.Panel(o, "Plan", new Vector2(960f, 636f), new Vector2(444f, 374f), new Color(0.035f, 0.06f, 0.10f, 0.92f));
            _kitNote = UiKit.Label(o, "CamisetaNota", new Vector2(960f, 400f), new Vector2(1100f, 50f), string.Empty, 22, UiTheme.Amber);
            _kitNote.horizontalOverflow = HorizontalWrapMode.Wrap;

            // Alineación (centro).
            UiKit.Label(o, "AlineacionTitulo", new Vector2(960f, 800f), new Vector2(500f, 40f), Locale.Get("career.prematch.lineup"), 28, UiTheme.Accent);
            _lineupText = UiKit.Label(o, "AlineacionTexto", new Vector2(960f, 650f), new Vector2(420f, 172f), string.Empty, 24, UiTheme.Text, TextAnchor.UpperCenter);
            _lineupText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _lineupButton = UiKit.Button(o, "ElegirAlineacion", new Vector2(960f, 500f), new Vector2(410f, 72f), Locale.Get("career.prematch.pick_lineup"), 28, UiTheme.Button);

            // Modo de juego (fila de abajo).
            UiKit.Label(o, "ModoTituloColumna", new Vector2(960f, 335f), new Vector2(600f, 40f), Locale.Get("career.prematch.mode"), 26, UiTheme.Accent);
            _modePlay = UiKit.Button(o, "ModoJugar", new Vector2(480f, 260f), new Vector2(420f, 84f), Locale.Get("career.mode.play"), 30, UiTheme.AccentDark);
            UiKit.Label(o, "ModoJugarDesc", new Vector2(480f, 200f), new Vector2(480f, 36f), Locale.Get("career.mode.play_desc"), 18, UiTheme.TextDim);
            _modeQuick = UiKit.Button(o, "ModoRapido", new Vector2(960f, 260f), new Vector2(420f, 84f), Locale.Get("career.mode.quick"), 30, UiTheme.Button);
            UiKit.Label(o, "ModoRapidoDesc", new Vector2(960f, 200f), new Vector2(480f, 36f), Locale.Get("career.mode.quick_desc"), 18, UiTheme.TextDim);
            _modeWatch = UiKit.Button(o, "ModoTactica", new Vector2(1440f, 260f), new Vector2(420f, 84f), Locale.Get("career.mode.watch"), 30, UiTheme.Button);
            UiKit.Label(o, "ModoTacticaDesc", new Vector2(1440f, 200f), new Vector2(480f, 36f), Locale.Get("career.mode.watch_desc"), 18, UiTheme.TextDim);
            _modeBack = UiKit.Button(o, "ModoVolver", new Vector2(1282f, 140f), new Vector2(320f, 64f), Locale.Get("career.mode.back"), 26, UiTheme.Button);
            _modeOptions = UiKit.Button(o, "ModoAjustes", new Vector2(788f, 140f), new Vector2(620f, 64f), string.Empty, 22, UiTheme.Button);
            _modeScore = UiKit.Label(q, "ModoMarcador", new Vector2(960f, 600f), new Vector2(1000f, 120f), string.Empty, 44, UiTheme.Text);
            _modeScore.horizontalOverflow = HorizontalWrapMode.Wrap;
            _modeDone = UiKit.Button(q, "ModoContinuar", new Vector2(960f, 380f), new Vector2(340f, 84f), Locale.Get("career.mode.continue"), 30, UiTheme.AccentDark);
            CloseMode();
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            CareerData d = Data;
            Club user = d.Club(d.UserClubId);
            _bannerCrest.Set(TeamOf(user));
            _bannerClub.text = user.Name.ToUpperInvariant();
            _bannerCompetition.text = Session.CurrentTournament().Name;

            Fixture upcoming = Session.NextUserMatch();
            int kind = upcoming == null ? 0 : CareerSession.IsCup(upcoming) ? 2 : 1;
            if (kind != _autoKind)
            {
                // Cuando el próximo partido es de copa se muestran los cruces de la copa; con partido de liga, la tabla del torneo.
                _autoKind = kind;
                _tablePage = -1;
                if (kind == 2 && !d.TournamentOnly)
                {
                    _tableMode = CupMode;
                    _cupRound = -1;
                }
                else if (_tableMode == CupMode)
                {
                    _tableMode = 0;
                }
            }

            RefreshMatch(d);
            RefreshCalendar(d);
            RefreshMatters(d);
            RefreshProgress(d);
            RefreshCeremony();
            if (_reopenPrematch)
            {
                _reopenPrematch = false;
                if (Session.PendingUserFixture != null)
                {
                    OpenModeChoice(false); // volvió de elegir la alineación: se reabre la pantalla previa con la camiseta que había elegido
                }
            }

            RefreshNews();

            if (_tableMode == ContinentalMode && Session.UserCup() == null)
            {
                _tableMode = 0; // ya no hay copa (se terminó la temporada o el club no la juega)
            }

            for (int i = 0; i < _tableTabs.Length; i++)
            {
                _tableTabs[i].Background.color = i == _tableMode ? UiTheme.Selected : UiTheme.Button;
                _tableTabs[i].SetVisible(i == 0 || (!d.TournamentOnly && (i != ContinentalMode || Session.UserCup() != null)));
            }

            _openCalendar.SetVisible(!d.TournamentOnly);
            _openHistory.SetVisible(!d.TournamentOnly);
            _openStandings.SetVisible(true);
            _openReports.SetVisible(!d.TournamentOnly);
            FillTable(d);
        }

        // ------------------------------------------------------------------ cartel de campeón

        private void RefreshCeremony()
        {
            foreach (CompetitionRecord r in Session.TakeCeremonies())
            {
                _ceremonies.Enqueue(r);
            }

            if (!_ceremony.activeSelf && _ceremonies.Count > 0)
            {
                ShowCeremony(_ceremonies.Dequeue());
            }
        }

        private void ShowCeremony(CompetitionRecord r)
        {
            CareerData d = Data;
            _ceremony.SetActive(true);
            foreach (Image star in _ceremonyStars)
            {
                star.gameObject.SetActive(r.UserChampion || r.DivisionChange > 0);
            }

            if (r.DivisionChange != 0)
            {
                // Ascenso o descenso del club del usuario al cerrar la temporada.
                UiKit.SetFontSize(_ceremonyTitle, 56);
                _ceremonyTitle.text = Locale.Get(r.DivisionChange > 0 ? "ceremony.promoted" : "ceremony.relegated");
                _ceremonySub.text = Locale.Get(r.DivisionChange > 0 ? "ceremony.promoted_sub" : "ceremony.relegated_sub");
                _ceremonyDetail.text = string.Empty;
                return;
            }

            if (r.Kind == TournamentKind.Promotion)
            {
                UiKit.SetFontSize(_ceremonyTitle, 46);
                _ceremonyTitle.text = CareerText.Format("ceremony.end", r.Name.ToUpperInvariant());
                _ceremonySub.text = CareerText.Format("ceremony.promotion_sub", d.Club(r.ChampionClubId).Name);
                _ceremonyDetail.text = Locale.Get(r.UserChampion ? "ceremony.promotion_won" : "ceremony.promotion_lost");
                return;
            }

            if (r.UserChampion)
            {
                UiKit.SetFontSize(_ceremonyTitle, 72);
                _ceremonyTitle.text = Locale.Get("ceremony.champion");
                _ceremonySub.text = CareerText.Format("ceremony.champion_sub", r.Name);
                _ceremonyDetail.text = string.Empty;
                return;
            }

            UiKit.SetFontSize(_ceremonyTitle, 46);
            _ceremonyTitle.text = CareerText.Format("ceremony.end", r.Name.ToUpperInvariant());
            _ceremonySub.text = CareerText.Format("ceremony.end_sub", d.Club(r.ChampionClubId).Name);
            if (r.Kind == TournamentKind.Cup)
            {
                _ceremonyDetail.text = r.UserLastCupRound == 0 ? string.Empty
                    : r.UserLastCupRoundSize == 1 && r.UserLastCupRound > 1 ? Locale.Get("ceremony.cup_runner_up")
                    : CareerText.Format("ceremony.cup_out", CareerText.CupStage(r.UserLastCupRoundSize, r.UserLastCupRound));
            }
            else
            {
                _ceremonyDetail.text = CareerText.Format("ceremony.your_position", r.UserPosition);
            }
        }

        private bool TapCeremony(Vector2 p)
        {
            if (!_ceremony.activeSelf)
            {
                return false;
            }

            if (_ceremonyNext.Contains(p))
            {
                _ceremony.SetActive(_ceremonies.Count > 0);
                if (_ceremonies.Count > 0)
                {
                    ShowCeremony(_ceremonies.Dequeue());
                }
            }
            else if (_ceremonyHistory.Contains(p))
            {
                _ceremony.SetActive(false);
                Host.Open(CareerSection.History);
            }

            return true; // mientras está el cartel, la central no recibe toques
        }

        /// <summary>«Copa Libertadores · Fase de grupos · fecha 3» o «… · Octavos de final · ida».</summary>
        private void RefreshMatch(CareerData d)
        {
            Fixture next = Session.NextUserMatch();
            bool today = Session.PendingUserFixture != null;
            _matchGroup.SetActive(next != null);
            _noMatch.gameObject.SetActive(next == null);
            _openMatchday.SetVisible(next != null);
            if (next == null)
            {
                _noMatch.text = Session.TournamentOver
                    ? CareerText.Format("career.tournament_over", d.Club(Session.ChampionId()).Name)
                    : Locale.Get("career.no_match");
                _date.text = d.Today.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                _round.text = _weather.text = string.Empty;
            }
            else
            {
                Club home = d.Club(next.HomeClubId), away = d.Club(next.AwayClubId);
                _date.text = (today ? Locale.Get("career.today") + "  ·  " : string.Empty) + next.Date.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
                _round.text = CareerSession.IsPreSeason(next) ? CareerText.PreSeasonRound(Session, next) : Session.IsContinental(next) ? CareerText.ContinentalRound(Session, next)
                    : CareerSession.IsCup(next)
                    ? Session.CompetitionName(next) + "  ·  " + CareerText.CupStage(Session.TiesInRound(next), next.Round)
                    : CareerText.Format("career.matchday", next.Round) + "  ·  " + Session.CurrentTournament().Name;
                MatchForecast forecast = Session.ForecastOf(next);
                _weather.text = Locale.Get("weather." + (int)forecast.Weather) + "  ·  " + CareerText.Num(forecast.Temperature) + " °C"
                                + "  ·  " + CareerController.VenueOf(Session, next);
                SetSide(home, _homeCrest, _homeName, _homeStars);
                SetSide(away, _awayCrest, _awayName, _awayStars);
            }

            _play.SetVisible(today);
            _play.Label.text = Locale.Get(Host.HalfPlayed() ? "career.resume" : "career.play");
            bool canAdvance = !today && !Session.TournamentOver;
            if (!canAdvance)
            {
                StopAuto();
            }

            _advance.SetVisible(canAdvance);
            _advance.Label.text = Locale.Get(_auto ? "career.stop" : "career.advance");
            _advance.Background.color = _auto ? UiTheme.Danger : UiTheme.AccentDark;
        }

        private static void SetSide(Club club, ClubCrest crest, Text name, StarRating stars)
        {
            crest.Set(TeamOf(club));
            name.text = club.Name;
            stars.Set(RatingOf(club));
        }

        // «Central Córdoba (Santiago del Estero)» no entra en un día del calendario: la ciudad se ve en la tarjeta del partido.
        // El rival en la celda del día: dos renglones; un nombre más largo pasa a su nombre común en vez de achicar la letra.
        private const int DayRivalLetters = 24;

        private static string DayRival(Club club) => WithoutPlace(club.Name) is string name && name.Length <= DayRivalLetters ? name : ClubLabel(club, DayRivalLetters);

        private static string WithoutPlace(string club) => club.IndexOf(" (", StringComparison.Ordinal) is int at && at > 0 ? club.Substring(0, at) : club;

        private void RefreshCalendar(CareerData d)
        {
            for (int i = 0; i < CalendarDays; i++)
            {
                DateTime day = d.Today.Date.AddDays(i);
                _dayNumber[i].text = CareerText.Num(day.Day);
                Fixture f = d.Fixtures.Find(x => x.Date.Date == day && (x.HomeClubId == d.UserClubId || x.AwayClubId == d.UserClubId)) ?? Session.PreSeasonFixtureOn(day);
                bool cup = f != null && (CareerSession.IsCup(f) || CareerSession.IsPreSeason(f)), holiday = f == null && Session.PreSeasonActive && day < Session.PreSeason.Return;
                _dayMatch[i].text = f == null ? (holiday ? Locale.Get("pre.day_holiday") : string.Empty)
                    : DayRival(d.Club(f.HomeClubId == d.UserClubId ? f.AwayClubId : f.HomeClubId));
                _dayName[i].text = Locale.Get("day." + (int)day.DayOfWeek) // de local o visitante, junto al día: con el rival no entraba
                    + (f == null ? string.Empty : "  ·  " + Locale.Get(f.HomeClubId == d.UserClubId ? "career.home_short" : "career.away_short"));
                _dayMatch[i].color = holiday ? UiTheme.TextDim : cup ? UiTheme.Gold : UiTheme.Accent;
                _dayCell[i].color = i == 0 ? UiTheme.Selected : UiTheme.Panel;
                UiTheme.FrameEdge(_dayCell[i]).color = i == 0 ? UiTheme.AccentStrong : f != null ? UiTheme.AccentText : UiTheme.Line; // hoy resaltado; con partido, borde verde
            }
        }

        // Lo que espera una respuesta: hasta tres renglones y, si hay más, la cuenta en el título (el resto está en el buzón completo).
        private void RefreshMatters(CareerData d)
        {
            _matters = Session.Matters();
            _mattersTitle.text = _matters.Count > MatterRows ? CareerText.Format("matter.title_more", _matters.Count, MatterRows)
                : _matters.Count > 0 ? CareerText.Format("matter.title_count", _matters.Count) : Locale.Get("matter.title");
            _mattersNone.gameObject.SetActive(_matters.Count == 0);
            for (int i = 0; i < MatterRows; i++)
            {
                _matterRow[i].Set(Session, i < _matters.Count ? _matters[i] : null);
            }

            if (_requestGroup.activeSelf && !Session.SupporterRequestPending)
            {
                _requestGroup.SetActive(false);
            }
        }

        private static string KeyOf(Matter m) => (int)m.Kind + "|" + m.PlayerId + "|" + m.ClubId + "|" + (m.Kind == MatterKind.Expiring ? 0 : m.Latest != 0 ? m.Latest : m.Count);

        private void RememberMatters()
        {
            _known.Clear();
            foreach (Matter m in Session.Matters())
            {
                _known.Add(KeyOf(m));
            }
        }

        // Asunto que no estaba antes de pasar el día (null si no apareció ninguno).
        private Matter NewMatter() => Session.Matters().Find(m => !_known.Contains(KeyOf(m)));

        /// <summary>Muestra la pregunta de los socios por el precio de la entrada, si sigue pendiente.</summary>
        public void ShowRequest()
        {
            if (!Session.SupporterRequestPending)
            {
                return;
            }

            TicketPreview preview = Session.PreviewNextHome();
            _request.text = CareerText.Format("supporters.request", CareerText.Price(preview.Price), CareerText.Price(preview.MinIdeal),
                CareerText.Price(preview.MaxIdeal), Mathf.RoundToInt(Data.Supporters.Unrest));
            _requestGroup.SetActive(true);
        }

        // Noticias: primero las nuevas y después las ya vistas, siempre de la más reciente a la más vieja; las menores solo están en el buzón completo.
        private void RefreshNews()
        {
            IReadOnlyList<NewsItem> all = Session.Inbox.Items;
            int unread = Session.Inbox.Unread, shown = 0;
            _openInbox.Label.text = unread > 0 ? CareerText.Format("news.open_new", unread) : Locale.Get("news.open");
            _openInbox.Background.color = unread > 0 ? UiTheme.Selected : UiTheme.Button;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int k = 0; k < all.Count && shown < NewsRows; k++)
                {
                    if (all[k].Read == (pass == 1) && !NewsCategories.IsMinor(all[k].Key))
                    {
                        _news[shown++].Set(all[k], Host.NewsText(all[k]), Data.Today);
                    }
                }
            }

            _newsNone.gameObject.SetActive(shown == 0);
            for (; shown < NewsRows; shown++)
            {
                _news[shown].Set(null, string.Empty, Data.Today);
            }
        }

        private const float BarFullMatches = 290f, BarFullGoals = 240f, MatchesBarX = 700f, GoalsBarX = 980f;

        // Progreso de la temporada: partidos jugados y objetivos de la directiva cumplidos.
        private void RefreshProgress(CareerData d)
        {
            int played = 0, total = 0;
            foreach (Fixture f in d.Fixtures)
            {
                if (f.CompetitionId / 10 == d.Season && (f.HomeClubId == d.UserClubId || f.AwayClubId == d.UserClubId))
                {
                    total++;
                    played += f.IsPlayed ? 1 : 0;
                }
            }

            SetBar(_progressMatchesFill, MatchesBarX, BarFullMatches, total > 0 ? played / (float)total : 0f);
            _progressMatches.text = CareerText.Format("career.progress.matches", played, total);
            if (d.TournamentOnly)
            {
                SetBar(_progressGoalsFill, GoalsBarX, BarFullGoals, 0f);
                _progressGoals.text = string.Empty;
                return;
            }

            var objectives = Session.Objectives();
            BoardSnapshot snapshot = Session.BoardSnapshot();
            int met = 0;
            foreach (BoardObjective o in objectives)
            {
                met += BoardExpectations.Progress(o, snapshot) >= 1f ? 1 : 0;
            }

            SetBar(_progressGoalsFill, GoalsBarX, BarFullGoals, objectives.Count > 0 ? met / (float)objectives.Count : 0f);
            _progressGoals.text = CareerText.Format("career.progress.goals", met, objectives.Count);
        }

        // Barra que crece hacia la derecha desde su borde izquierdo: el relleno se ancla por la izquierda del fondo.
        private static void SetBar(Image fill, float centre, float fullWidth, float share)
        {
            RectTransform rect = fill.rectTransform;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = new Vector2(fullWidth * Mathf.Clamp01(share), rect.sizeDelta.y);
            rect.anchoredPosition = new Vector2(centre - fullWidth * 0.5f, rect.anchoredPosition.y);
        }

        private void FillCup(CareerData d)
        {
            int season = d.Season;
            int rounds = Session.CupRounds(season);
            if (rounds == 0)
            {
                _tablePrev.SetVisible(false);
                _tableNext.SetVisible(false);
                _cupTitle.text = Locale.Get("cup.none");
                _tableRange.text = string.Empty;
                return;
            }

            int round = Mathf.Clamp(_cupRound < 0 ? Session.UserCupRound(season) : _cupRound, 1, rounds);
            List<Fixture> ties = Session.CupFixtures(season, round);
            _cupTitle.text = CareerText.CupStage(ties.Count, round);
            int pages = Mathf.Max(1, (ties.Count + CupRows - 1) / CupRows);
            _cupPage = Mathf.Clamp(_cupPage, 0, pages - 1);
            _tablePrev.SetVisible(round > 1 || _cupPage > 0);
            _tableNext.SetVisible(round < rounds || _cupPage < pages - 1);
            _tableRange.text = round + " / " + rounds + (pages > 1 ? "  (" + (_cupPage + 1) + "/" + pages + ")" : string.Empty);
            bool neutral = ties.Count > 0 && Session.DomesticNeutralVenue(ties[0]);
            _cup.SetRow(0, Locale.Get(neutral ? "cup.team_1" : "calendar.col.home"), string.Empty,
                Locale.Get(neutral ? "cup.team_2" : "calendar.col.away"));
            for (int k = 0; k < CupRows && k + _cupPage * CupRows < ties.Count; k++)
            {
                Fixture f = ties[k + _cupPage * CupRows];
                int row = k + 1;
                _cup.SetRow(row, Fit(d.Club(f.HomeClubId).Name, 24), f.IsPlayed ? CareerText.Score(f) : "vs", Fit(d.Club(f.AwayClubId).Name, 24));
                bool mine = f.HomeClubId == d.UserClubId || f.AwayClubId == d.UserClubId;
                _cup.Highlight(row, mine);
                if (f.IsPlayed)
                {
                    int winner = Session.CupWinner(f);
                    _cup.SetColor(row, 0, f.HomeClubId == winner ? UiTheme.Text : UiTheme.TextMuted);
                    _cup.SetColor(row, 2, f.AwayClubId == winner ? UiTheme.Text : UiTheme.TextMuted);
                }
            }

            List<int> byes = Session.CupByesOf(season, round);
            _cupBye.text = byes.Count == 0 ? string.Empty : CareerText.Format("cup.bye", string.Join(", ", byes.ConvertAll(id => d.Club(id).Name)));
        }

        /// <summary>Copa continental del usuario: la tabla de su grupo o sus partidos (se alterna tocando la solapa).</summary>
        private void FillContinental(CareerData d)
        {
            _tablePrev.SetVisible(false);
            _tableNext.SetVisible(false);
            _tableRange.text = string.Empty;
            ContinentalCup cup = Session.UserCup();
            if (cup == null)
            {
                _cupTitle.text = Locale.Get("cont.none");
                return;
            }

            int mine = cup.TeamOfClub(d.UserClubId);
            int group = cup.Groups.FindIndex(g => g.Contains(mine));
            string cupName = CareerSession.ContinentalName(cup.Kind);
            if (_continentalView == 0)
            {
                _cupTitle.text = cupName + "  ·  " + CareerText.Format("cont.group", ((char)('A' + group)).ToString());
                _table.SetRow(0, "#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("career.col.played"), Locale.Get("career.col.won"),
                    Locale.Get("career.col.drawn"), Locale.Get("career.col.lost"), Locale.Get("career.col.gd"));
                List<Standing> table = cup.GroupTable(group);
                for (int i = 0; i < table.Count; i++)
                {
                    Standing s = table[i];
                    int row = i + 1;
                    _table.SetRow(row, CareerText.Num(i + 1), Fit(cup.Teams[s.ClubId].Name), CareerText.Num(s.Points), CareerText.Num(s.Played), CareerText.Num(s.Won),
                        CareerText.Num(s.Drawn), CareerText.Num(s.Lost), CareerText.Num(s.GoalDifference));
                    _table.Highlight(row, s.ClubId == mine);
                }

                return;
            }

            _cupTitle.text = cupName + "  ·  " + Locale.Get("cont.my_matches");
            _cup.SetRow(0, Locale.Get("calendar.col.home"), string.Empty, Locale.Get("calendar.col.away"));
            List<ContinentalMatch> matches = Session.UserCupMatches(cup);
            for (int k = 0; k < CupRows && k < matches.Count; k++)
            {
                ContinentalMatch m = matches[k];
                int row = k + 1;
                string score = !m.Played ? "vs" : m.HomeGoals + " - " + m.AwayGoals + (m.HomePenalties + m.AwayPenalties > 0 ? " (" + m.HomePenalties + "-" + m.AwayPenalties + ")" : string.Empty);
                _cup.SetRow(row, Fit(cup.Teams[m.Home].Name, 24), score, Fit(cup.Teams[m.Away].Name, 24));
                _cup.Highlight(row, !m.Played && m.Date.Date >= d.Today.Date && matches.FindIndex(x => !x.Played) == k);
            }
        }

        /// <summary>Recorta un nombre largo con «…» para que entre en su columna (el nombre completo siempre que entre).</summary>
        private static string Fit(string name, int max = 24) => name.Length <= max ? name : name.Substring(0, max - 1) + "…";

        private void FillTable(CareerData d)
        {
            _table.Clear();
            _cup.Clear();
            _cupTitle.text = string.Empty;
            _cupBye.text = string.Empty;
            if (_tableMode == CupMode)
            {
                FillCup(d);
                return;
            }

            if (_tableMode == ContinentalMode)
            {
                FillContinental(d);
                return;
            }

            bool averages = _tableMode == 2;
            if (averages)
            {
                _table.SetRow(0, "#", Locale.Get("career.col.club"), string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, Locale.Get("career.col.average"));
            }
            else
            {
                _table.SetRow(0, "#", Locale.Get("career.col.club"), Locale.Get("career.col.points"), Locale.Get("career.col.played"), Locale.Get("career.col.won"),
                    Locale.Get("career.col.drawn"), Locale.Get("career.col.lost"), Locale.Get("career.col.gd"));
            }

            List<AverageRow> rows = averages ? Session.AveragesTable() : null;
            List<Standing> table = averages ? null : _tableMode == 0 ? Session.UserTournamentTable() : Session.AnnualTable();
            int count = averages ? rows.Count : table.Count;
            int userAt = averages ? rows.FindIndex(r => r.ClubId == d.UserClubId) : table.FindIndex(r => r.ClubId == d.UserClubId);
            int pages = Mathf.Max(1, (count + PageRows - 1) / PageRows);
            int page = Mathf.Clamp(_tablePage >= 0 ? _tablePage : Mathf.Max(0, userAt) / PageRows, 0, pages - 1);
            _tablePage = _tablePage < 0 ? -1 : page;
            _tablePrev.SetVisible(pages > 1);
            _tableNext.SetVisible(pages > 1);
            int first = page * PageRows;
            _tableRange.text = pages > 1 ? (first + 1) + "-" + Mathf.Min(count, first + PageRows) + " / " + count : string.Empty;
            for (int k = 0; k < PageRows && first + k < count; k++)
            {
                int i = first + k, row = k + 1;
                if (averages)
                {
                    _table.SetRow(row, CareerText.Num(i + 1), ClubLabel(d.Club(rows[i].ClubId), StandingsBoard.NameLength), string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, rows[i].Average.ToString("0.000", CultureInfo.InvariantCulture));
                    _table.Highlight(row, rows[i].ClubId == d.UserClubId);
                }
                else
                {
                    Standing s = table[i];
                    _table.SetRow(row, CareerText.Num(i + 1), ClubLabel(d.Club(s.ClubId), StandingsBoard.NameLength), CareerText.Num(s.Points) + (s.Deducted > 0 ? "*" : string.Empty), CareerText.Num(s.Played), CareerText.Num(s.Won),
                        CareerText.Num(s.Drawn), CareerText.Num(s.Lost), CareerText.Num(s.GoalDifference));
                    _table.Highlight(row, s.ClubId == d.UserClubId);
                }
            }
        }

        // Los cruces se pasan de a una página y, al terminar la ronda, a la ronda siguiente (o la anterior).
        private void StepCup(bool forward)
        {
            int rounds = Session.CupRounds(Data.Season);
            int current = Mathf.Clamp(_cupRound < 0 ? Session.UserCupRound(Data.Season) : _cupRound, 1, Mathf.Max(1, rounds));
            int pages = Mathf.Max(1, (Session.CupFixtures(Data.Season, current).Count + CupRows - 1) / CupRows);
            int page = _cupPage + (forward ? 1 : -1);
            if (page < 0 || page >= pages)
            {
                current = Mathf.Clamp(current + (forward ? 1 : -1), 1, Mathf.Max(1, rounds));
                page = forward ? 0 : int.MaxValue; // hacia atrás se entra por la última página (el relleno la acota)
            }

            _cupRound = current;
            _cupPage = page;
        }

        private int CurrentPage()
        {
            CareerData d = Data;
            int count = _tableMode == 2 ? Session.AveragesTable().Count : (_tableMode == 0 ? Session.UserTournamentTable() : Session.AnnualTable()).Count;
            int userAt = _tableMode == 2 ? Session.AveragesTable().FindIndex(r => r.ClubId == d.UserClubId)
                : (_tableMode == 0 ? Session.UserTournamentTable() : Session.AnnualTable()).FindIndex(r => r.ClubId == d.UserClubId);
            return _tablePage >= 0 ? _tablePage : Mathf.Max(0, userAt) / PageRows;
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (TapMode(p))
            {
                return;
            }

            if (TapCeremony(p))
            {
                Refresh();
                return;
            }

            if (TapRequest(p))
            {
                return;
            }

            if (_openInbox.Contains(p))
            {
                Host.Open(CareerSection.Inbox);
                return;
            }

            for (int i = 0; i < MatterRows; i++)
            {
                if (_matterRow[i].Contains(p))
                {
                    Host.OpenMatter(_matters[i], CareerSection.Hub);
                    return;
                }
            }

            foreach (NewsRow row in _news)
            {
                if (row.Contains(p))
                {
                    Host.OpenNews(row.Item, CareerSection.Hub);
                    return;
                }
            }

            if (_openCalendar.Root.activeSelf && _openCalendar.Contains(p))
            {
                Host.Open(CareerSection.Calendar);
                return;
            }

            if (_openMatchday.Root.activeSelf && _openMatchday.Contains(p))
            {
                Host.OpenFrom(CareerSection.Matchday, CareerSection.Hub);
                return;
            }

            if (_openReports.Root.activeSelf && _openReports.Contains(p))
            {
                Host.OpenReports(Session.NextOpponentId() != 0 ? 0 : 1);
                return;
            }

            if (_openStandings.Root.activeSelf && _openStandings.Contains(p))
            {
                Host.Open(CareerSection.Standings);
                return;
            }

            if (_openStats.Contains(p))
            {
                Host.OpenFrom(CareerSection.PlayerStats, CareerSection.Hub);
                return;
            }

            if (_openHistory.Root.activeSelf && _openHistory.Contains(p))
            {
                Host.Open(CareerSection.History);
                return;
            }

            for (int i = 0; i < _tableTabs.Length; i++)
            {
                if (_tableTabs[i].Root.activeSelf && _tableTabs[i].Contains(p))
                {
                    if (i == ContinentalMode && _tableMode == ContinentalMode)
                    {
                        _continentalView = 1 - _continentalView; // tocar otra vez la solapa alterna entre la tabla del grupo y los partidos
                    }

                    _tableMode = i;
                    _tablePage = -1;
                    Refresh();
                    return;
                }
            }

            if (_tableMode == CupMode && (_tablePrev.Root.activeSelf && _tablePrev.Contains(p) || _tableNext.Root.activeSelf && _tableNext.Contains(p)))
            {
                StepCup(_tableNext.Contains(p));
                Refresh();
                return;
            }

            if (_tablePrev.Root.activeSelf && _tablePrev.Contains(p))
            {
                _tablePage = Mathf.Max(0, CurrentPage() - 1);
                Refresh();
                return;
            }

            if (_tableNext.Root.activeSelf && _tableNext.Contains(p))
            {
                _tablePage = CurrentPage() + 1;
                Refresh();
                return;
            }

            if (_play.Contains(p) && Host.HalfPlayed())
            {
                Host.Request(CareerAction.Play); // ya se eligieron camisetas, alineación y modo: sigue donde quedó
            }
            else if (_play.Contains(p))
            {
                OpenModeChoice();
            }
            else if (_advance.Contains(p))
            {
                if (_auto)
                {
                    StopAuto(); // PARAR: se queda en el día que está
                    Refresh();
                }
                else
                {
                    _auto = true; // AVANZAR: pasan los días solos, uno cada 1,5 s, hasta que se toque PARAR o pase algo (evento, partido, fin de temporada, despido)
                    _autoTimer = 0f;
                    RefreshMatch(Data);
                }
            }
        }

        /// <summary>Corre el avance automático de días: uno cada <see cref="AutoDaySeconds"/> mientras no haya tarjetas ni popups abiertos.</summary>
        /// <param name="deltaTime">Segundos del fotograma.</param>
        public override void Tick(float deltaTime)
        {
            if (_mode.activeSelf && _modeChoices.activeSelf)
            {
                foreach (KitShowroom model in _kitModels) model?.Update(deltaTime);
            }
            if (!_auto || Session == null || ModalOpen || Host.PopupVisible)
            {
                return;
            }

            _autoTimer -= deltaTime;
            if (_autoTimer > 0f)
            {
                return;
            }

            _autoTimer = AutoDaySeconds;
            RememberMatters();
            DayOutcome outcome = Session.AdvanceDay();
            Matter fresh = NewMatter();
            if (outcome != DayOutcome.Continue || fresh != null)
            {
                StopAuto(); // un evento, el partido, el fin de temporada o algo nuevo por resolver frenan el avance
            }

            AfterDay(outcome);
            if (outcome == DayOutcome.Continue && fresh != null)
            {
                Host.SetStatus(CareerText.Format("matter.stopped", InboxText.Describe(Session, fresh)));
            }
        }

        private void StopAuto() => _auto = false;

        // La pregunta de los socios es modal: se contesta con sus botones o se cierra tocando afuera (y sigue pendiente).
        private bool TapRequest(Vector2 p)
        {
            if (!_requestGroup.activeSelf)
            {
                return false;
            }

            if (_accept.Contains(p) || _keep.Contains(p))
            {
                bool accept = _accept.Contains(p);
                Session.AnswerSupporters(accept);
                Host.SetStatus(Locale.Get(accept ? "supporters.accepted" : "supporters.kept"));
                _requestGroup.SetActive(false);
                Refresh();
            }
            else if (Mathf.Abs(p.x - 960f) > 530f || Mathf.Abs(p.y - 560f) > 240f)
            {
                _requestGroup.SetActive(false);
            }

            return true;
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (!visible)
            {
                HideKitModels();
                StopAuto(); // al salir de la central los días no siguen pasando
            }

            base.SetVisible(visible);
        }

        /// <summary>Hay una tarjeta modal abierta (modo de partido o cartel de campeón).</summary>
        public bool ModalOpen => _mode.activeSelf || _ceremony.activeSelf || _requestGroup.activeSelf;

        /// <summary>Cierra la tarjeta de modo si está abierta (Atrás); devuelve verdadero si cerró algo.</summary>
        public bool CloseModal()
        {
            if (_requestGroup.activeSelf)
            {
                _requestGroup.SetActive(false);
                return true;
            }

            if (!_mode.activeSelf)
            {
                return false;
            }

            bool showingResult = !_modeChoices.activeSelf;
            CloseMode();
            if (showingResult)
            {
                AfterDay(Session.Data.Manager.Sacked ? DayOutcome.ManagerSacked : DayOutcome.Continue);
            }

            return true;
        }

        /// <summary>Olvida lo que quedó abierto de otra partida: tarjeta de modo y ceremonias en cola.</summary>
        public void ResetTransient()
        {
            CloseMode();
            _requestGroup.SetActive(false);
            _ceremony.SetActive(false);
            _ceremonies.Clear();
        }

        private void CloseMode()
        {
            HideKitModels();
            _mode.SetActive(false);
        }

        public void HideKitModels()
        {
            foreach (KitShowroom model in _kitModels) model?.SetVisible(false);
        }

        private void ShowKit(int side, TeamDefinition team, int choice)
        {
            var model = _kitModels[side];
            if (model == null)
            {
                model = new KitShowroom(_modeChoices.transform, new Vector2(side == 0 ? 617f : 1303f, 636f), new Vector2(230f, 365f), 20 + side, -90f);
                _kitModels[side] = model;
                model.SetFixedHeading(true, side == 0 ? -74f : -106f);
            }
            model.SetKit(ChestCrests.Wear(KitColors.From(KitContrast.KitOf(team, choice)), team));
            model.Update(0f);
            model.SetVisible(true);
            _kitCrests[side].Set(team);
        }

        private void OpenModeChoice(bool fresh = true)
        {
            if (fresh)
            {
                DefaultKits(); // las que el reglamento sugiere; se pueden cambiar las dos
            }

            _mode.SetActive(true);
            _modeChoices.SetActive(true);
            _modeTitle.text = Locale.Get("career.mode.title");
            _modeScore.gameObject.SetActive(false);
            _modeDone.SetVisible(false);
            RefreshPrematch();
        }

        /// <summary>Camisetas por defecto: titular para los dos; si se confunden, cambia el visitante y, si con eso no alcanza, el local (D-237).</summary>
        private void DefaultKits()
        {
            Host.KitChoice = 0;
            Host.RivalKitChoice = 0;
            Fixture f = Session.PendingUserFixture;
            if (f == null)
            {
                return;
            }

            CareerData d = Data;
            bool home = f.HomeClubId == d.UserClubId;
            TeamDefinition mine = TeamOf(d.Club(d.UserClubId)), theirs = TeamOf(d.Club(home ? f.AwayClubId : f.HomeClubId));
            KitPairing kits = home ? KitColors.Pair(mine, theirs) : KitColors.Pair(theirs, mine);
            Host.KitChoice = home ? kits.First : kits.Second;
            Host.RivalKitChoice = home ? kits.Second : kits.First;
        }

        /// <summary>Datos de la pantalla previa: rival, camisetas (con la elegida resaltada y el aviso si se confunden con las del rival) y resumen de la alineación.</summary>
        private void RefreshPrematch()
        {
            Fixture f = Session.PendingUserFixture;
            if (f == null)
            {
                return;
            }

            CareerData d = Data;
            Club me = d.Club(d.UserClubId);
            bool home = f.HomeClubId == d.UserClubId;
            Club rival = d.Club(home ? f.AwayClubId : f.HomeClubId);
            bool neutral = Session.DomesticNeutralVenue(f);
            _matchLine.text = d.Club(f.HomeClubId).Name + "  vs  " + d.Club(f.AwayClubId).Name + "  ·  " + (neutral ? CareerController.VenueOf(Session, f) : Locale.Get(home ? "career.prematch.home" : "career.prematch.away")) + "  ·  " + CareerMatchdayScreen.RefereeLine(Session, f);
            UiKit.FitToBox(_matchLine);
            TeamDefinition mine = TeamOf(me), theirs = TeamOf(rival);
            TeamDefinition left = home ? mine : theirs, right = home ? theirs : mine; // el local a la izquierda
            int leftChoice = home ? Host.KitChoice : Host.RivalKitChoice, rightChoice = home ? Host.RivalKitChoice : Host.KitChoice;
            _leftTitle.text = (neutral ? string.Empty : Locale.Get("career.prematch.side_home") + " · ") + d.Club(f.HomeClubId).Name;
            _rightTitle.text = (neutral ? string.Empty : Locale.Get("career.prematch.side_away") + " · ") + d.Club(f.AwayClubId).Name;
            for (int k = 0; k < 2; k++)
            {
                _kits[0, k].Set(left, k == 1);
                _kits[1, k].Set(right, k == 1);
                _kits[0, k].Highlight(leftChoice == k);
                _kits[1, k].Highlight(rightChoice == k);
                _kitButtons[0, k].Background.color = leftChoice == k ? UiTheme.AccentDark : UiTheme.Button;
                _kitButtons[1, k].Background.color = rightChoice == k ? UiTheme.AccentDark : UiTheme.Button;
            }

            ShowKit(0, left, leftChoice);
            ShowKit(1, right, rightChoice);
            _kitNote.text = KitContrast.Difference(KitColors.Shown(KitContrast.KitOf(left, leftChoice)), KitColors.Shown(KitContrast.KitOf(right, rightChoice))) < KitContrast.Clear ? Locale.Get("career.prematch.clash") : string.Empty;

            _modeOptions.Label.text = CareerMatchOptionsScreen.Summary(Host.Settings.MatchOptionsOf(Session));
            UserPlan plan = Session.PlanInUse;
            MatchPreparation.Lineup lineup = Session.UserLineup();
            float average = lineup.Starters.Count == 0 ? 0f : (float)lineup.Starters.Average(x => Session.VisibleRating(x));
            int injured = Session.Squad(d.UserClubId).Count(x => d.Conditions[x.Id].InjuryDays > 0 || d.Conditions[x.Id].SuspendedMatches > 0);
            _lineupText.text = CareerText.Format("career.prematch.lineup_summary", plan.Tactics.Formation, Locale.Get("style." + plan.Tactics.Style), CareerText.Num(Mathf.RoundToInt(average)), injured,
                Locale.Get(plan.OnlyForMatch ? "career.prematch.only_today" : plan.HasCustomLineup ? "career.prematch.custom" : "career.prematch.auto"));
        }

        /// <summary>Si el toque cae sobre una camiseta, la elige para ese equipo (local o visitante); devuelve verdadero si eligió alguna.</summary>
        private bool TapKit(Vector2 p)
        {
            Fixture f = Session.PendingUserFixture;
            if (f == null)
            {
                return false;
            }

            bool home = f.HomeClubId == Data.UserClubId;
            for (int side = 0; side < 2; side++)
            {
                for (int k = 0; k < 2; k++)
                {
                    if (_kits[side, k].Contains(p) || _kitButtons[side, k].Contains(p))
                    {
                        if (side == 0 == home)
                        {
                            Host.KitChoice = k; // el equipo del usuario
                        }
                        else
                        {
                            Host.RivalKitChoice = k;
                        }

                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>Atiende la tarjeta de modo de partido; devuelve verdadero si estaba abierta (se traga el toque).</summary>
        private bool TapMode(Vector2 p)
        {
            if (!_mode.activeSelf)
            {
                return false;
            }

            if (!_modeChoices.activeSelf)
            {
                if (_modeDone.Contains(p))
                {
                    CloseMode();
                    AfterDay(Session.Data.Manager.Sacked ? DayOutcome.ManagerSacked : DayOutcome.Continue);
                }
            }
            else if (TapKit(p))
            {
                RefreshPrematch();
            }
            else if (_lineupButton.Contains(p))
            {
                CloseMode();
                _reopenPrematch = true; // al volver de la alineación se reabre esta pantalla
                Host.OpenMatchLineup(CareerSection.Hub);
            }
            else if (_modeOptions.Contains(p))
            {
                CloseMode();
                _reopenPrematch = true; // igual que la alineación: al volver se reabre esta pantalla, con las camisetas elegidas
                Host.OpenFrom(CareerSection.MatchOptions, CareerSection.Hub);
            }
            else if (_modePlay.Contains(p))
            {
                CloseMode();
                Host.Request(CareerAction.Play);
            }
            else if (_modeWatch.Contains(p))
            {
                CloseMode();
                Host.Request(CareerAction.Watch);
            }
            else if (_modeQuick.Contains(p))
            {
                Fixture f = Session.PendingUserFixture;
                MatchReport r = Session.SimulateUserMatch();
                CareerData d = Data;
                string line = d.Club(f.HomeClubId).Name + "  " + r.HomeGoals + " - " + r.AwayGoals + "  " + d.Club(f.AwayClubId).Name;
                if (Session.WentToExtraTime(f.Id))
                {
                    line += "  " + Locale.Get("shootout.extra_time_tag");
                }

                if (f.HomePenalties.HasValue && f.AwayPenalties.HasValue)
                {
                    line += "\n" + CareerText.Format("shootout.penalties", f.HomePenalties.Value, f.AwayPenalties.Value);
                }

                Host.SetStatus(line);
                Host.Request(CareerAction.AutoSave); // omitir el partido también se guarda: el resultado (con prórroga y penales) no se pierde si se cierra la app
                HideKitModels();
                _modeChoices.SetActive(false);
                _modeTitle.text = Locale.Get("career.mode.result");
                _modeScore.text = line;
                _modeScore.gameObject.SetActive(true);
                _modeDone.SetVisible(true);
            }
            else if (_modeBack.Contains(p))
            {
                CloseMode();
            }

            return true;
        }

        private void AfterDay(DayOutcome outcome)
        {
            if (outcome == DayOutcome.SeasonFinished)
            {
                Host.SetStatus(Locale.Get("career.season_over"));
            }
            else if (outcome == DayOutcome.ManagerSacked)
            {
                Host.SetStatus(Locale.Get("career.sacked"));
                Host.Request(CareerAction.Sacked);
                return;
            }

            if (outcome == DayOutcome.SeasonFinished && !Data.TournamentOnly)
            {
                Host.Open(Session.Sponsors.NeedsChoice ? CareerSection.Sponsor : CareerSection.Hub); // antes se muestra el resumen de la temporada
                Host.Request(CareerAction.AutoSave);
                return;
            }

            Refresh();
            Host.CheckPopups(); // evento inesperado o contrato rescindido
            Host.Request(CareerAction.AutoSave);
        }
    }
}
