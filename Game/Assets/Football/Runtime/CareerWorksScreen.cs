using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Todas las obras del club en un solo lugar: las del estadio, las de las instalaciones y el proyecto en marcha. Cada renglón dice qué se hace, qué va a dar, cuánto
    /// avanzó, cuándo termina y cuánto se pagó; al tocarlo se abre la pantalla de esa obra. A la derecha, las que terminaron hace poco; abajo, dónde empezar otra.
    /// </summary>
    public sealed class CareerWorksScreen : CareerPage
    {
        private const int Rows = 8, Finished = 6; // cuatro del estadio, tres instalaciones y un proyecto: nunca hay más a la vez
        private const float RowTop = 762f, RowStep = 80f, RowHeight = 74f, ListX = 645f, ListWidth = 1210f;
        private const float DoneX = 1575f, DoneWidth = 610f, DoneTop = 700f, DoneStep = 92f;

        private static readonly TileIconKind[] StadiumIcons = { TileIconKind.Stadium, TileIconKind.Table, TileIconKind.Pitch, TileIconKind.Coin, TileIconKind.Shirt, TileIconKind.Frame };
        private static readonly TileIconKind[] FacilityIcons = { TileIconKind.Stadium, TileIconKind.Gauge, TileIconKind.Person, TileIconKind.Document };
        private static readonly TileIconKind[] ProjectIcons = { TileIconKind.Person, TileIconKind.Gauge, TileIconKind.Stadium, TileIconKind.Trophy };

        private readonly GameObject[] _row = new GameObject[Rows], _doneRow = new GameObject[Finished];
        private readonly UiButton[] _open = new UiButton[Rows];
        private readonly IconView[] _icon = new IconView[Rows];
        private readonly Text[] _name = new Text[Rows], _gives = new Text[Rows], _share = new Text[Rows], _left = new Text[Rows], _end = new Text[Rows], _cost = new Text[Rows];
        private readonly UiBar[] _bar = new UiBar[Rows];
        private readonly Text[] _doneText = new Text[Finished], _doneDay = new Text[Finished];
        private readonly Text _count, _money, _next, _empty, _doneEmpty;
        private readonly UiButton _back, _stadium, _facilities, _projects;
        private List<ClubWork> _works = new List<ClubWork>();

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerWorksScreen(Transform root, ICareerHost host) : base(root, "ObrasEnMarcha", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Resumen", new Vector2(960f, 885f), new Vector2(1840f, 130f));
            UiTheme.Heading(p, "Titulo", new Vector2(360f, 885f), new Vector2(580f, 60f), Locale.Get("works.title"), 44, UiTheme.Text);
            _count = Figure(p, 0, 790f, 250f);
            _money = Figure(p, 1, 1170f, 470f);
            _next = Figure(p, 2, 1650f, 440f);

            UiTheme.Frame(p, "Lista", new Vector2(ListX, 482f), new Vector2(ListWidth, 660f));
            for (int i = 0; i < Rows; i++)
            {
                BuildRow(p, i, RowTop - i * RowStep);
            }

            _empty = UiKit.Label(p, "SinObras", new Vector2(ListX, 520f), new Vector2(ListWidth - 200f, 160f), Locale.Get("works.empty"), 32, UiTheme.TextDim);
            UiTheme.Frame(p, "Terminadas", new Vector2(DoneX, 482f), new Vector2(DoneWidth, 660f));
            UiTheme.Heading(p, "TerminadasTitulo", new Vector2(DoneX, 772f), new Vector2(DoneWidth - 50f, 44f), Locale.Get("works.finished"), 32, UiTheme.PriorityLow);
            for (int i = 0; i < Finished; i++)
            {
                Transform g = CreateGroup(p, "Terminada" + i);
                _doneRow[i] = g.gameObject;
                float y = DoneTop - i * DoneStep;
                UiKit.Panel(g, "Punto", new Vector2(DoneX - DoneWidth * 0.5f + 34f, y), new Vector2(16f, 16f), UiTheme.PriorityLow, true);
                _doneText[i] = UiKit.Label(g, "Texto", new Vector2(DoneX - 30f, y), new Vector2(DoneWidth - 160f, 84f), string.Empty, 24, UiTheme.Body, TextAnchor.MiddleLeft);
                _doneText[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _doneDay[i] = UiKit.Label(g, "Dia", new Vector2(DoneX + DoneWidth * 0.5f - 60f, y), new Vector2(90f, 40f), string.Empty, 24, UiTheme.TextDim, TextAnchor.MiddleRight);
            }

            _doneEmpty = UiKit.Label(p, "SinTerminadas", new Vector2(DoneX, 520f), new Vector2(DoneWidth - 80f, 120f), Locale.Get("works.finished.none"), 26, UiTheme.TextMuted);
            _back = UiKit.Button(p, "Volver", new Vector2(160f, 95f), new Vector2(240f, 68f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _stadium = UiKit.Button(p, "IrEstadio", new Vector2(880f, 95f), new Vector2(440f, 68f), Locale.Get("works.go.stadium"), 28, UiTheme.Button);
            _facilities = UiKit.Button(p, "IrInstalaciones", new Vector2(1335f, 95f), new Vector2(440f, 68f), Locale.Get("works.go.facilities"), 28, UiTheme.Button);
            _projects = UiKit.Button(p, "IrProyectos", new Vector2(1720f, 95f), new Vector2(310f, 68f), Locale.Get("works.go.projects"), 28, UiTheme.Button);
        }

        private static Text Figure(Transform p, int i, float x, float width)
        {
            UiKit.Label(p, "CifraTitulo" + i, new Vector2(x, 918f), new Vector2(width, 32f), Locale.Get("works.figure." + i), 23, UiTheme.TextDim, TextAnchor.MiddleLeft);
            return UiKit.Label(p, "Cifra" + i, new Vector2(x, 870f), new Vector2(width, 56f), string.Empty, 29, i == 1 ? UiTheme.Gold : UiTheme.Text, TextAnchor.MiddleLeft);
        }

        private void BuildRow(Transform p, int i, float y)
        {
            Transform g = CreateGroup(p, "Obra" + i);
            _row[i] = g.gameObject;
            _open[i] = UiKit.Button(g, "Abrir", new Vector2(ListX, y), new Vector2(ListWidth - 24f, RowHeight), string.Empty, 10, UiTheme.Button);
            _icon[i] = new IconView(g, "Icono", new Vector2(95f, y), 50f);
            _name[i] = UiKit.Label(g, "Nombre", new Vector2(370f, y + 16f), new Vector2(480f, 38f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleLeft);
            _gives[i] = UiKit.Label(g, "Beneficio", new Vector2(370f, y - 17f), new Vector2(480f, 32f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _share[i] = UiKit.Label(g, "Avance", new Vector2(735f, y + 16f), new Vector2(210f, 36f), string.Empty, 26, UiTheme.Gold, TextAnchor.MiddleLeft);
            _bar[i] = new UiBar(g, "Barra", new Vector2(735f, y - 16f), new Vector2(210f, 18f));
            _left[i] = UiKit.Label(g, "Faltan", new Vector2(975f, y + 16f), new Vector2(230f, 36f), string.Empty, 25, UiTheme.Text, TextAnchor.MiddleLeft);
            _end[i] = UiKit.Label(g, "Termina", new Vector2(975f, y - 17f), new Vector2(230f, 32f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _cost[i] = UiKit.Label(g, "Costo", new Vector2(1158f, y), new Vector2(146f, 66f), string.Empty, 23, UiTheme.Gold, TextAnchor.MiddleRight);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            _works = Session.WorksInProgress();
            long paid = 0, total = 0;
            for (int i = 0; i < Rows; i++)
            {
                bool used = i < _works.Count;
                _row[i].SetActive(used);
                if (used)
                {
                    RefreshRow(i, _works[i]);
                    paid += _works[i].Paid;
                    total += _works[i].Total;
                }
            }

            _empty.gameObject.SetActive(_works.Count == 0);
            _count.text = CareerText.Num(_works.Count);
            _money.text = _works.Count == 0 ? "-" : total > paid ? CareerText.Format("works.money", CareerText.Money(paid), CareerText.Money(total - paid)) : CareerText.Money(paid);
            _next.text = _works.Count > 0 && _works[0].End.HasValue ? CareerText.Date(_works[0].End.Value) + "\n" + NameOf(_works[0]) : "-";
            RefreshFinished();
        }

        private void RefreshRow(int i, ClubWork w)
        {
            Color tint = w.Waiting ? UiTheme.Warning : UiTheme.MosaicColor((int)w.Area);
            _icon[i].Set(IconOf(w), tint, UiTheme.Button);
            _name[i].text = NameOf(w) + "  ·  " + (w.Area == ClubWorkArea.Project ? CareerText.Format("works.stage", w.Level, w.Stages) : w.Area == ClubWorkArea.Stadium && w.Kind == (int)RemodelCategory.Look ? Locale.Get("stadium.paint.work") : CareerText.Format("career.level", w.Level));
            _gives[i].text = BenefitOf(w);
            _share[i].text = CareerText.Percent(w.Progress);
            _bar[i].Set(w.Progress, tint);
            _left[i].text = w.Waiting ? Locale.Get("projects.on_hold") : w.WeeksLeft == 1 ? Locale.Get("works.last_week") : CareerText.Format("stadium.weeks_left", w.WeeksLeft);
            _left[i].color = w.Waiting ? UiTheme.Warning : UiTheme.Text;
            _end[i].text = w.End.HasValue ? CareerText.Format("works.ends", CareerText.Date(w.End.Value)) : Locale.Get("works.no_money");
            _cost[i].text = w.Total > w.Paid ? CareerText.Format("works.paid_of", CareerText.Money(w.Paid), CareerText.Money(w.Total)) : CareerText.Money(w.Paid);
        }

        private void RefreshFinished()
        {
            List<NewsItem> done = Session.FinishedWorks(Finished);
            for (int i = 0; i < Finished; i++)
            {
                _doneRow[i].SetActive(i < done.Count);
                if (i < done.Count)
                {
                    _doneText[i].text = Host.NewsText(done[i]);
                    _doneDay[i].text = CareerText.ShortDate(done[i].Date);
                }
            }

            _doneEmpty.gameObject.SetActive(done.Count == 0);
        }

        private static TileIconKind IconOf(ClubWork w) =>
            (w.Area == ClubWorkArea.Stadium ? StadiumIcons : w.Area == ClubWorkArea.Facility ? FacilityIcons : ProjectIcons)[w.Kind];

        private static string NameOf(ClubWork w) =>
            Locale.Get((w.Area == ClubWorkArea.Stadium ? "stadium.category." : w.Area == ClubWorkArea.Facility ? "career.facility." : "project.name.") + w.Kind);

        private string BenefitOf(ClubWork w)
        {
            switch (w.Area)
            {
                case ClubWorkArea.Stadium when w.Kind == (int)RemodelCategory.Look && w.Seats != 0: return CareerText.Format("stadium.paint.seats_change", CareerText.Signed(w.Seats));
                case ClubWorkArea.Stadium when w.Seats > 0: return CareerText.Format("stadium.benefit.seats", CareerText.Count(w.Seats));
                case ClubWorkArea.Stadium when w.Kind == (int)RemodelCategory.Shop: return CareerText.Format("stadium.shop.sales", CareerText.Money(Session.ShopSales(w.Level))); // en un renglón
                case ClubWorkArea.Stadium: return CareerStadiumScreen.Benefit(Session, (RemodelCategory)w.Kind, w.Level);
                case ClubWorkArea.Facility: return Locale.Get("works.facility." + w.Kind);
                default: return Locale.Get("works.project." + w.Kind);
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(Host.TakeBack(CareerSection.Menu));
                return;
            }

            if (_stadium.Contains(p))
            {
                Host.OpenFrom(CareerSection.Stadium, CareerSection.Works);
                return;
            }

            if (_facilities.Contains(p))
            {
                Host.OpenFacilities(CareerSection.Works);
                return;
            }

            if (_projects.Contains(p))
            {
                Host.OpenFrom(CareerSection.Projects, CareerSection.Works);
                return;
            }

            for (int i = 0; i < _works.Count && i < Rows; i++)
            {
                if (_open[i].Contains(p))
                {
                    OpenWork(_works[i]);
                    return;
                }
            }
        }

        private void OpenWork(ClubWork w)
        {
            if (w.Area == ClubWorkArea.Facility)
            {
                Host.OpenFacilities(CareerSection.Works);
            }
            else if (w.Area == ClubWorkArea.Stadium)
            {
                Host.OpenStadium((RemodelCategory)w.Kind, CareerSection.Works);
            }
            else
            {
                Host.OpenFrom(CareerSection.Projects, CareerSection.Works);
            }
        }
    }
}
