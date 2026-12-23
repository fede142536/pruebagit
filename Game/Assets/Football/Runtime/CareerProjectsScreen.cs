using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Proyectos del club: cuatro obras grandes de varias etapas (inferiores, alto rendimiento, bandeja del estadio y museo). Cada tarjeta muestra qué da, cuánto cuesta la
    /// etapa, el avance y un botón para empezar. Arriba, la presión de la directiva y los hinchas por el dinero sin invertir.
    /// </summary>
    public sealed class CareerProjectsScreen : CareerPage
    {
        private const int Projects = 4;
        private readonly Text[] _name = new Text[Projects], _benefit = new Text[Projects], _cost = new Text[Projects], _state = new Text[Projects];
        private readonly UiBar[] _bar = new UiBar[Projects];
        private readonly UiButton[] _start = new UiButton[Projects];
        private readonly Text _pressure, _invested;
        private readonly UiBar _pressureBar;
        private readonly UiButton _back;
        private CareerConfig _config = new CareerConfig();

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerProjectsScreen(Transform root, ICareerHost host) : base(root, "Proyectos", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Presion", new Vector2(960f, 885f), new Vector2(1840f, 170f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 930f), new Vector2(840f, 50f), Locale.Get("projects.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            _invested = UiKit.Label(p, "Invertido", new Vector2(480f, 860f), new Vector2(840f, 70f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleLeft);
            _invested.horizontalOverflow = HorizontalWrapMode.Wrap;
            _pressure = UiKit.Label(p, "PresionTexto", new Vector2(1420f, 925f), new Vector2(860f, 40f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            _pressureBar = new UiBar(p, "PresionBarra", new Vector2(1420f, 870f), new Vector2(860f, 26f));
            for (int i = 0; i < Projects; i++)
            {
                float x = 265f + i * 463f;
                UiTheme.Frame(p, "Proyecto" + i, new Vector2(x, 480f), new Vector2(445f, 600f));
                _name[i] = UiKit.Label(p, "Nombre" + i, new Vector2(x, 725f), new Vector2(410f, 80f), Locale.Get("project.name." + i), 28, UiTheme.Accent);
                _name[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _benefit[i] = UiKit.Label(p, "Beneficio" + i, new Vector2(x, 600f), new Vector2(400f, 150f), string.Empty, 22, UiTheme.Text);
                _benefit[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _cost[i] = UiKit.Label(p, "Costo" + i, new Vector2(x, 480f), new Vector2(410f, 70f), string.Empty, 22, UiTheme.Gold);
                _bar[i] = new UiBar(p, "Avance" + i, new Vector2(x, 410f), new Vector2(380f, 22f));
                _state[i] = UiKit.Label(p, "Estado" + i, new Vector2(x, 350f), new Vector2(410f, 70f), string.Empty, 20, UiTheme.TextDim);
                _state[i].horizontalOverflow = HorizontalWrapMode.Wrap;
                _start[i] = UiKit.Button(p, "Empezar" + i, new Vector2(x, 245f), new Vector2(330f, 80f), Locale.Get("projects.start"), 28, UiTheme.AccentDark);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        /// <summary>Parámetros de la carrera (niveles de presión y beneficios).</summary>
        /// <param name="config">Parámetros.</param>
        public void Configure(CareerConfig config) => _config = config ?? new CareerConfig();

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
                var kind = (ClubProjectKind)i;
                (int stages, int weeks) = Session.ProjectPlan(kind);
                ClubProject own = Session.ProjectOf(kind);
                int done = own?.StagesDone ?? 0;
                bool building = own != null && own == active;
                _benefit[i].text = Benefit(kind, c);
                _cost[i].text = CareerText.Format("projects.cost", stages, CareerText.Money(Session.ProjectStageCost(kind)), weeks);
                float stage = building && own.WeeksLeft > 0 ? 1f - (float)own.WeeksLeft / weeks : 0f;
                _bar[i].Set((done + stage) / stages, UiTheme.Accent);
                _state[i].text = done >= stages ? Locale.Get("projects.done")
                    : !building ? Locale.Get(active != null ? "projects.busy" : "projects.ready")
                    : own.WeeksLeft > 0 ? CareerText.Format("projects.building", done + 1, stages, own.WeeksLeft) : Locale.Get("projects.waiting");
                _start[i].SetVisible(done < stages && active == null);
            }
        }

        private static string Benefit(ClubProjectKind kind, ProjectConfig c)
        {
            string key = "project.benefit." + (int)kind;
            switch (kind)
            {
                case ClubProjectKind.YouthComplex: return CareerText.Format(key, c.YouthPotentialPerStage);
                case ClubProjectKind.PerformanceCentre: return CareerText.Format(key, CareerText.Percent(c.GrowthPerStage), CareerText.Percent(c.InjuryCutPerStage));
                case ClubProjectKind.StadiumTier: return CareerText.Format(key, CareerText.Count(c.SeatsPerStage));
                default: return CareerText.Format(key, CareerText.Money(c.MuseumMonthlyIncome), c.ReputationPerStage);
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
