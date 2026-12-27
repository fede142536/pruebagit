using System;
using Football.Core.Career;
using Football.Core.Common;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Proyectos del club: cuatro obras grandes de varias etapas (inferiores, alto rendimiento, bandeja del estadio y museo). Cada tarjeta muestra qué da, cuánto cuesta en
    /// total, lo que ya se ganó y el avance etapa por etapa; la obra en marcha lleva borde y cartel dorados. Arriba, la presión de la directiva y los hinchas por el dinero
    /// sin invertir, con marcas donde se queja cada uno.
    /// </summary>
    public sealed class CareerProjectsScreen : CareerPage
    {
        private const int Projects = 4, MaxStages = 4, Marks = 3;
        private const float CardWidth = 445f, BarWidth = 390f, StageGap = 8f, PressureX = 1420f, PressureWidth = 860f;
        private static readonly TileIconKind[] Icons = { TileIconKind.Person, TileIconKind.Gauge, TileIconKind.Stadium, TileIconKind.Trophy };
        private readonly Text[] _benefit = new Text[Projects], _cost = new Text[Projects], _earned = new Text[Projects], _state = new Text[Projects], _tagText = new Text[Projects];
        private readonly Image[] _edge = new Image[Projects], _tag = new Image[Projects];
        private readonly UiBar[,] _stage = new UiBar[Projects, MaxStages];
        private readonly UiButton[] _start = new UiButton[Projects];
        private readonly Image[] _mark = new Image[Marks];
        private readonly Text[] _markText = new Text[Marks];
        private readonly Text _pressure, _invested;
        private readonly UiBar _pressureBar;
        private readonly UiButton _back, _allWorks;
        private CareerConfig _config = new CareerConfig();

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerProjectsScreen(Transform root, ICareerHost host) : base(root, "Proyectos", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Presion", new Vector2(960f, 885f), new Vector2(1840f, 170f));
            UiTheme.Heading(p, "Titulo", new Vector2(490f, 928f), new Vector2(840f, 54f), Locale.Get("projects.title"), 42, UiTheme.Text);
            _invested = UiKit.Label(p, "Invertido", new Vector2(490f, 856f), new Vector2(840f, 76f), string.Empty, 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
            UiKit.Label(p, "PresionTitulo", new Vector2(1140f, 936f), new Vector2(300f, 40f), Locale.Get("projects.pressure.title"), 30, UiTheme.Gold, TextAnchor.MiddleLeft);
            _pressure = UiKit.Label(p, "PresionTexto", new Vector2(1575f, 936f), new Vector2(550f, 40f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleRight);
            _pressureBar = new UiBar(p, "PresionBarra", new Vector2(PressureX, 890f), new Vector2(PressureWidth, 26f));
            for (int i = 0; i < Marks; i++)
            {
                _mark[i] = UiKit.Panel(p, "MarcaPresion" + i, Vector2.zero, new Vector2(4f, 38f), UiTheme.Text);
                _markText[i] = UiKit.Label(p, "MarcaTexto" + i, Vector2.zero, new Vector2(200f, 30f), Locale.Get("projects.mark." + i), 23, UiTheme.TextDim, TextAnchor.MiddleRight);
            }

            for (int i = 0; i < Projects; i++)
            {
                BuildCard(p, i, 265f + i * 463f);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _allWorks = UiKit.Button(p, "VerObras", new Vector2(1680f, 120f), new Vector2(360f, 64f), Locale.Get("works.open"), 28, UiTheme.AccentDark);
            PlaceMarks();
        }

        private void BuildCard(Transform p, int i, float x)
        {
            Image fill = UiTheme.Frame(p, "Proyecto" + i, new Vector2(x, 480f), new Vector2(CardWidth, 600f));
            _edge[i] = UiTheme.FrameEdge(fill);
            Color tint = UiTheme.MosaicColor(i);
            new IconView(p, "Icono" + i, new Vector2(x - 165f, 712f), 74f).Set(Icons[i], tint, UiTheme.Panel);
            UiKit.Label(p, "Nombre" + i, new Vector2(x + 42f, 712f), new Vector2(310f, 88f), Locale.Get("project.name." + i).ToUpperInvariant(), 34, UiTheme.Text, TextAnchor.MiddleLeft);
            _benefit[i] = UiKit.Label(p, "Beneficio" + i, new Vector2(x, 610f), new Vector2(BarWidth, 96f), string.Empty, 25, UiTheme.Body, TextAnchor.MiddleLeft);
            _cost[i] = UiKit.Label(p, "Costo" + i, new Vector2(x, 512f), new Vector2(BarWidth, 72f), string.Empty, 25, UiTheme.Gold, TextAnchor.MiddleLeft);
            _earned[i] = UiKit.Label(p, "Ganado" + i, new Vector2(x, 446f), new Vector2(BarWidth, 40f), string.Empty, 25, UiTheme.PriorityLow, TextAnchor.MiddleLeft);
            int stages = _config.Projects.Stages[i];
            float width = (BarWidth - StageGap * (stages - 1)) / stages;
            for (int k = 0; k < stages; k++)
            {
                _stage[i, k] = new UiBar(p, "Etapa" + i + "_" + k, new Vector2(x - BarWidth * 0.5f + width * 0.5f + k * (width + StageGap), 402f), new Vector2(width, 24f));
            }

            _state[i] = UiKit.Label(p, "Estado" + i, new Vector2(x, 342f), new Vector2(BarWidth, 68f), string.Empty, 26, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _start[i] = UiKit.Button(p, "Empezar" + i, new Vector2(x, 245f), new Vector2(BarWidth, 84f), Locale.Get("projects.start"), 34, UiTheme.AccentDark);
            _tag[i] = UiArt.Ribbon(p, "Cartel" + i, new Vector2(x, 245f), new Vector2(BarWidth, 64f), UiTheme.Gold);
            _tagText[i] = UiKit.Label(p, "CartelTexto" + i, new Vector2(x, 245f), new Vector2(BarWidth - 60f, 60f), string.Empty, 38, UiTheme.OnAccent);
        }

        private void PlaceMarks()
        {
            InvestmentConfig c = _config.Investment;
            for (int i = 0; i < Marks; i++)
            {
                float level = i == 0 ? c.BoardLevel : i == 1 ? c.FansLevel : c.UltimatumLevel;
                float x = PressureX - PressureWidth * 0.5f + PressureWidth * level / 100f;
                _mark[i].rectTransform.anchoredPosition = new Vector2(x, 890f);
                _markText[i].rectTransform.anchoredPosition = new Vector2(x - 98f, 848f);
            }
        }

        /// <summary>Parámetros de la carrera (niveles de presión y beneficios).</summary>
        /// <param name="config">Parámetros.</param>
        public void Configure(CareerConfig config)
        {
            _config = config ?? new CareerConfig();
            PlaceMarks();
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            InvestmentConfig invest = _config.Investment;
            ProjectConfig c = _config.Projects;
            float pressure = Session.InvestmentPressure;
            string mood = pressure >= invest.UltimatumLevel ? "3" : pressure >= invest.FansLevel ? "2" : pressure >= invest.BoardLevel ? "1" : "0";
            _pressure.text = Locale.Get("projects.pressure." + mood);
            _pressureBar.Set(pressure / 100f, StatusColors.For(1f - pressure / 100f));
            _invested.text = CareerText.Format("projects.invested", CareerText.Money(Session.InvestedLastYear()), CareerText.Money(Session.ExpectedInvestment()));
            ClubProject active = Session.ActiveProject;
            for (int i = 0; i < Projects; i++)
            {
                RefreshCard(i, active, c);
            }
        }

        private void RefreshCard(int i, ClubProject active, ProjectConfig c)
        {
            var kind = (ClubProjectKind)i;
            (int stages, int weeks) = Session.ProjectPlan(kind);
            ClubProject own = Session.ProjectOf(kind);
            int done = own?.StagesDone ?? 0;
            bool finished = done >= stages, mine = !finished && own != null, building = mine && own.WeeksLeft > 0;
            long cost = Session.ProjectStageCost(kind);
            _benefit[i].text = Amounts("project.benefit." + i, kind, c, 1);
            _cost[i].text = CareerText.Format("projects.cost", stages, CareerText.Money(cost), weeks, CareerText.Money(cost * stages));
            _earned[i].text = done > 0 ? Amounts("project.earned." + i, kind, c, done) : Locale.Get("project.earned.none");
            _earned[i].color = done > 0 ? UiTheme.PriorityLow : UiTheme.TextMuted;
            for (int k = 0; k < MaxStages && _stage[i, k] != null; k++)
            {
                float share = k < done ? 1f : k == done && building ? 1f - (float)own.WeeksLeft / weeks : 0f;
                _stage[i, k].Set(share, k < done ? UiTheme.PriorityLow : UiTheme.Gold);
            }

            DateTime? end = Session.ProjectEnd(kind);
            _state[i].text = finished ? Locale.Get("projects.done")
                : building ? CareerText.Format("projects.building", done + 1, stages, own.WeeksLeft) + (end.HasValue ? "\n" + CareerText.Format("projects.end", end.Value.ToString("MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)) : string.Empty)
                : mine ? Locale.Get("projects.waiting") : Locale.Get(active != null ? "projects.busy" : "projects.ready");
            _start[i].SetVisible(!finished && active == null);
            _tag[i].gameObject.SetActive(mine || finished);
            _tagText[i].text = finished ? Locale.Get("projects.completed") : building ? Locale.Get("projects.in_progress") : mine ? Locale.Get("projects.on_hold") : string.Empty;
            _tag[i].color = finished ? UiTheme.PriorityLow : building ? UiTheme.Gold : UiTheme.Warning;
            _edge[i].color = mine ? UiTheme.Gold : UiTheme.Line;
        }

        // Lo que dan una o varias etapas de un proyecto, con el texto que corresponda.
        private static string Amounts(string key, ClubProjectKind kind, ProjectConfig c, int stages)
        {
            switch (kind)
            {
                case ClubProjectKind.YouthComplex: return CareerText.Format(key, (c.YouthPotentialPerStage * stages).ToString("0.#", NumberText.Format));
                case ClubProjectKind.PerformanceCentre: return CareerText.Format(key, CareerText.Percent(c.GrowthPerStage * stages), CareerText.Percent(c.InjuryCutPerStage * stages));
                case ClubProjectKind.StadiumTier: return CareerText.Format(key, CareerText.Count(c.SeatsPerStage * stages));
                default: return CareerText.Format(key, CareerText.Money(c.MuseumMonthlyIncome * stages), c.ReputationPerStage * stages);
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

            if (_allWorks.Contains(p))
            {
                Host.OpenFrom(CareerSection.Works, CareerSection.Projects);
                return;
            }

            for (int i = 0; i < Projects; i++)
            {
                if (_start[i].Contains(p))
                {
                    Host.SetStatus(Locale.Get("projects.result." + (int)Session.StartProject((ClubProjectKind)i)));
                    Refresh();
                    return;
                }
            }
        }
    }
}
