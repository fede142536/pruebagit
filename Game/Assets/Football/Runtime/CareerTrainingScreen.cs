using Football.Core.Common;
using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Entrenamiento del plantel. A la izquierda, el plan: enfoque (qué atributos se trabajan), intensidad (progreso contra descanso y lesiones) y la puesta a punto,
    /// que es lo que ese trabajo rinde en los partidos. A la derecha, los resultados (quién mejoró, en qué y cuánto lleva en la temporada) o los entrenamientos
    /// individuales (se toca al jugador para sumarlo o quitarlo, y su atributo para cambiarlo). Los cambios rigen desde la próxima semana.
    /// </summary>
    public sealed class CareerTrainingScreen : CareerPage
    {
        private const int Rows = 7;
        private static readonly TrainingFocus[] Focuses =
        {
            TrainingFocus.Balanced, TrainingFocus.Physical, TrainingFocus.Technical, TrainingFocus.Attacking, TrainingFocus.Defending, TrainingFocus.Recovery
        };

        private readonly UiButton[] _focus = new UiButton[6], _intensity = new UiButton[3];
        private readonly UiButton[] _player = new UiButton[Rows], _attribute = new UiButton[Rows];
        private readonly UiButton _back, _preSeason, _prev, _next, _suggest, _clearAll, _resultsTab, _individualTab;
        private readonly Text _effects, _works, _hint, _page, _fromOpener;
        private readonly Text[] _drillValue = new Text[TrainingPlan.Groups.Length], _result = new Text[Rows];
        private readonly UiBar[] _drill = new UiBar[TrainingPlan.Groups.Length];
        private readonly List<Player> _candidates = new List<Player>();
        private List<CareerSession.TrainingResult> _report = new List<CareerSession.TrainingResult>();
        private int _pageIndex;
        private bool _individual;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerTrainingScreen(Transform root, ICareerHost host) : base(root, "Entrenamiento", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiTheme.Heading(p, "Titulo", new Vector2(420f, 926f), new Vector2(600f, 50f), Locale.Get("training.title"), 34, UiTheme.Accent);
            UiKit.Label(p, "Enfoque", new Vector2(420f, 860f), new Vector2(600f, 36f), Locale.Get("training.focus"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < _focus.Length; i++)
            {
                _focus[i] = UiKit.Button(p, "Foco" + i, new Vector2(290f + (i % 2) * 360f, 790f - (i / 2) * 80f), new Vector2(340f, 66f), Locale.Get("training.focus." + i), 24, UiTheme.Button);
            }

            _works = UiKit.Label(p, "Trabaja", new Vector2(500f, 565f), new Vector2(760f, 56f), string.Empty, 21, UiTheme.TextDim, TextAnchor.UpperLeft);
            UiKit.Label(p, "Intensidad", new Vector2(420f, 512f), new Vector2(600f, 34f), Locale.Get("training.intensity"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < _intensity.Length; i++)
            {
                _intensity[i] = UiKit.Button(p, "Intensidad" + i, new Vector2(233f + i * 240f, 456f), new Vector2(226f, 62f), Locale.Get("training.intensity." + i), 24, UiTheme.Button);
            }

            _effects = UiKit.Label(p, "Efectos", new Vector2(500f, 384f), new Vector2(760f, 64f), string.Empty, 23, UiTheme.Text, TextAnchor.UpperLeft);
            UiKit.Label(p, "PuestaAPunto", new Vector2(500f, 330f), new Vector2(760f, 34f), Locale.Get("training.drill"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int g = 0; g < _drill.Length; g++)
            {
                float y = 292f - g * 36f;
                UiKit.Label(p, "Grupo" + g, new Vector2(220f, y), new Vector2(200f, 32f), Locale.Get("training.focus." + (int)TrainingPlan.Groups[g]), 23, UiTheme.Text, TextAnchor.MiddleLeft);
                _drill[g] = new UiBar(p, "Barra" + g, new Vector2(490f, y), new Vector2(320f, 18f));
                _drillValue[g] = UiKit.Label(p, "Rinde" + g, new Vector2(775f, y), new Vector2(210f, 32f), string.Empty, 23, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            _resultsTab = UiKit.Button(p, "Resultados", new Vector2(1130f, 912f), new Vector2(480f, 62f), Locale.Get("training.results"), 25, UiTheme.Button);
            _individualTab = UiKit.Button(p, "Individual", new Vector2(1615f, 912f), new Vector2(470f, 62f), string.Empty, 25, UiTheme.Button);
            for (int i = 0; i < Rows; i++)
            {
                float y = 835f - i * 72f;
                _player[i] = UiKit.Button(p, "Jugador" + i, new Vector2(1140f, y), new Vector2(500f, 62f), string.Empty, 25, UiTheme.Button);
                UiKit.NameFont(_player[i], 28);
                _attribute[i] = UiKit.Button(p, "Atributo" + i, new Vector2(1625f, y), new Vector2(450f, 62f), string.Empty, 25, UiTheme.Button);
                _result[i] = UiKit.Label(p, "Mejora" + i, new Vector2(1630f, y), new Vector2(460f, 66f), string.Empty, 24, UiTheme.Text, TextAnchor.MiddleLeft);
            }

            _prev = UiKit.Button(p, "Anterior", new Vector2(945f, 326f), new Vector2(110f, 56f), "<", 28, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1050f, 326f), new Vector2(90f, 40f), string.Empty, 25, UiTheme.TextDim, TextAnchor.MiddleCenter);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1155f, 326f), new Vector2(110f, 56f), ">", 28, UiTheme.Button);
            _suggest = UiKit.Button(p, "Sugerir", new Vector2(1440f, 326f), new Vector2(260f, 56f), Locale.Get("training.suggest"), 25, UiTheme.AccentDark);
            _clearAll = UiKit.Button(p, "QuitarTodos", new Vector2(1720f, 326f), new Vector2(260f, 56f), Locale.Get("training.clear_all"), 25, UiTheme.Button);
            _hint = UiKit.Label(p, "Ayuda", new Vector2(1370f, 230f), new Vector2(960f, 120f), string.Empty, 23, UiTheme.TextDim, TextAnchor.UpperLeft);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
            _preSeason = UiKit.Button(p, "Pretemporada", new Vector2(640f, 120f), new Vector2(480f, 64f), Locale.Get("training.preseason"), 25, UiTheme.Accent);
            _fromOpener = UiKit.Label(p, "DesdeElDebut", new Vector2(1370f, 120f), new Vector2(930f, 64f), Locale.Get("training.from_opener"), 25, UiTheme.Gold, TextAnchor.MiddleLeft);
        }

        /// <inheritdoc />
        public override void SetVisible(bool visible)
        {
            if (visible && !Visible)
            {
                _individual = false; // al entrar, primero lo que dejó la semana
                _pageIndex = 0;
            }

            base.SetVisible(visible);
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            TrainingPlan plan = Session.Training;
            for (int i = 0; i < _focus.Length; i++)
            {
                _focus[i].Background.color = Focuses[i] == plan.Focus ? UiTheme.Selected : UiTheme.Button;
                _focus[i].Label.color = Focuses[i] == plan.Focus ? UiTheme.AccentStrong : UiTheme.TextDim;
            }

            for (int i = 0; i < _intensity.Length; i++)
            {
                bool on = i == (int)plan.Intensity;
                _intensity[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                _intensity[i].Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
            }

            (float growth, float recovery, float injury) = Session.TrainingEffects();
            _effects.text = CareerText.Format("training.effects", growth.ToString("0.00", NumberText.Format),
                recovery.ToString("0.00", NumberText.Format), (injury * 100f).ToString("0.0", NumberText.Format));
            AttributeId[] pool = TrainingPlan.PoolOf(plan.Focus);
            _works.text = pool == null ? Locale.Get("training.works." + (int)plan.Focus) : CareerText.Format("training.works", Names(pool));
            _fromOpener.gameObject.SetActive(Session.PreSeasonActive);
            _preSeason.SetVisible(Session.PreSeasonActive); // hasta el debut manda el trabajo de cada semana de la pretemporada
            RefreshDrill(plan);
            _report = Session.TrainingReport();
            Select(_resultsTab, !_individual);
            Select(_individualTab, _individual);
            _individualTab.Label.text = CareerText.Format("training.individual", plan.Individual.Count.ToString(), Session.IndividualSlots.ToString());
            _suggest.SetVisible(_individual);
            _clearAll.SetVisible(_individual);
            _candidates.Clear();
            _candidates.AddRange(Session.TrainingCandidates());
            int count = _individual ? _candidates.Count : _report.Count, pages = Mathf.Max(1, (count + Rows - 1) / Rows);
            _pageIndex = Mathf.Clamp(_pageIndex, 0, pages - 1);
            _page.text = pages < 2 ? string.Empty : CareerText.Format("training.page", (_pageIndex + 1).ToString(), pages.ToString());
            _prev.SetVisible(pages > 1);
            _next.SetVisible(pages > 1);
            _hint.text = _individual ? Locale.Get("training.hint") : ReportSummary(plan);
            for (int i = 0; i < Rows; i++)
            {
                int at = _pageIndex * Rows + i;
                _player[i].SetVisible(at < count);
                _attribute[i].SetVisible(false);
                _result[i].text = string.Empty;
                if (at >= count)
                {
                    continue;
                }

                if (_individual)
                {
                    RefreshCandidate(i, _candidates[at], plan);
                }
                else
                {
                    RefreshResult(i, _report[at]);
                }
            }
        }

        private static void Select(UiButton button, bool on)
        {
            button.Background.color = on ? UiTheme.Selected : UiTheme.Button;
            button.Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
        }

        private static string Names(IEnumerable<AttributeId> attributes)
        {
            var names = new List<string>();
            foreach (AttributeId id in attributes)
            {
                names.Add(Locale.Get("attr." + id));
            }

            return string.Join(", ", names);
        }

        private void RefreshDrill(TrainingPlan plan)
        {
            TrainingConfig cfg = Session.TrainingSettings;
            for (int g = 0; g < _drill.Length; g++)
            {
                int points = plan.DrillPoints(g, cfg);
                _drill[g].Set(plan.DrillLevel(g, cfg), points > 0 ? UiTheme.Accent : points < 0 ? UiTheme.Danger : UiTheme.Amber);
                _drillValue[g].text = points == 0 ? Locale.Get("training.drill_even") : CareerText.Format("training.drill_points", Signed(points));
                _drillValue[g].color = points > 0 ? UiTheme.Accent : points < 0 ? UiTheme.Danger : UiTheme.TextDim;
            }
        }

        private static string Signed(int value) => value > 0 ? "+" + value : value.ToString();

        private string PlayerLine(Player pl) =>
            CareerText.Fit((pl.FirstName.Length > 0 ? pl.FirstName.Substring(0, 1) + ". " : string.Empty) + pl.LastName, 16) + "  ·  " + pl.AgeOn(Data.Today) + "  ·  " + Session.VisibleRating(pl);

        private string ReportSummary(TrainingPlan plan)
        {
            if (_report.Count == 0)
            {
                return Locale.Get("training.no_report");
            }

            int season = 0;
            foreach (CareerSession.TrainingResult r in _report)
            {
                season += r.Season;
            }

            return CareerText.Format("training.report", plan.LastGains.Count.ToString(), plan.LastInjuries.ToString(), season.ToString());
        }

        private void RefreshResult(int i, CareerSession.TrainingResult r)
        {
            Select(_player[i], r.Week.Count > 0);
            _player[i].Label.text = "  " + PlayerLine(r.Player) + (r.RatingChange == 0 ? string.Empty : " (" + Signed(r.RatingChange) + ")");
            string season = CareerText.Format("training.season_points", Signed(r.Season));
            _result[i].text = r.Week.Count > 0 ? CareerText.Format("training.week_points", Names(r.Week)) + "\n" + season : season;
            _result[i].color = r.Week.Count > 0 ? UiTheme.Accent : UiTheme.TextDim;
        }

        private void RefreshCandidate(int i, Player pl, TrainingPlan plan)
        {
            bool on = plan.Individual.TryGetValue(pl.Id, out IndividualTraining t);
            Select(_player[i], on);
            _player[i].Label.text = (on ? "  [x]  " : "  [  ]  ") + PlayerLine(pl);
            _attribute[i].SetVisible(on);
            if (on)
            {
                _attribute[i].Label.text = Locale.Get("attr." + t.Attribute) + " " + pl.Attributes[t.Attribute] + "  ·  "
                    + (Session.AtTrainingCeiling(pl, t.Attribute) ? Locale.Get("training.ceiling") : Mathf.RoundToInt(t.Progress * 100f) + "%");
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

            if (_preSeason.Root.activeSelf && _preSeason.Contains(p))
            {
                Host.OpenFrom(CareerSection.PreSeason, CareerSection.Training);
                return;
            }

            TrainingPlan plan = Session.Training;
            for (int i = 0; i < _focus.Length; i++)
            {
                if (_focus[i].Contains(p))
                {
                    Session.SetTraining(Focuses[i], plan.Intensity);
                    Refresh();
                    return;
                }
            }

            for (int i = 0; i < _intensity.Length; i++)
            {
                if (_intensity[i].Contains(p))
                {
                    Session.SetTraining(plan.Focus, (TrainingIntensity)i);
                    Refresh();
                    return;
                }
            }

            if (_resultsTab.Contains(p) || _individualTab.Contains(p))
            {
                _individual = _individualTab.Contains(p);
                _pageIndex = 0;
                Refresh();
                return;
            }

            if (_prev.Contains(p) || _next.Contains(p))
            {
                _pageIndex += _next.Contains(p) ? 1 : -1;
                Refresh();
                return;
            }

            if (!_individual)
            {
                TapResult(p);
                return;
            }

            if (_suggest.Contains(p))
            {
                Session.SuggestIndividualTraining();
                Refresh();
                return;
            }

            if (_clearAll.Contains(p))
            {
                Session.ClearAllIndividualTraining();
                Refresh();
                return;
            }

            for (int i = 0; i < Rows; i++)
            {
                int at = _pageIndex * Rows + i;
                if (at >= _candidates.Count)
                {
                    break;
                }

                Player pl = _candidates[at];
                bool on = plan.Individual.ContainsKey(pl.Id);
                if (_player[i].Contains(p))
                {
                    if (on)
                    {
                        Session.ClearIndividualTraining(pl.Id);
                    }
                    else
                    {
                        Session.SetIndividualTrainingMany(new[] { pl.Id });
                    }

                    Refresh();
                    return;
                }

                if (on && _attribute[i].Contains(p))
                {
                    NextAttribute(pl.Id);
                    Refresh();
                    return;
                }
            }
        }

        // Tocar a uno de los que mejoraron abre su lugar en los entrenamientos individuales.
        private void TapResult(Vector2 p)
        {
            for (int i = 0; i < Rows; i++)
            {
                int at = _pageIndex * Rows + i;
                int place = at < _report.Count && _player[i].Contains(p) ? _candidates.IndexOf(_report[at].Player) : -1;
                if (place >= 0)
                {
                    _individual = true;
                    _pageIndex = place / Rows;
                    Refresh();
                    return;
                }
            }
        }

        private void NextAttribute(int playerId)
        {
            Player pl = Data.Players[playerId];
            List<AttributeId> list = Session.TrainingAttributes(pl);
            int at = list.IndexOf(Session.Training.Individual[playerId].Attribute);
            Session.SetIndividualTraining(playerId, list[(at + 1) % list.Count]);
        }
    }
}
