using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Entrenamiento del plantel: enfoque (qué atributos se trabajan), intensidad (progreso contra descanso y lesiones) y varios entrenamientos individuales
    /// (se eligen desde una lista paginada: se toca al jugador para sumarlo o quitarlo, y su atributo para cambiarlo). Los cambios rigen desde la próxima semana; el progreso aparece en el buzón.
    /// </summary>
    public sealed class CareerTrainingScreen : CareerPage
    {
        private const int Rows = 8;
        private static readonly TrainingFocus[] Focuses =
        {
            TrainingFocus.Balanced, TrainingFocus.Physical, TrainingFocus.Technical, TrainingFocus.Attacking, TrainingFocus.Defending, TrainingFocus.Recovery
        };

        private readonly UiButton[] _focus = new UiButton[6], _intensity = new UiButton[3];
        private readonly UiButton[] _player = new UiButton[Rows], _attribute = new UiButton[Rows];
        private readonly UiButton _back, _prev, _next, _suggest, _clearAll;
        private readonly Text _effects, _hint, _page, _individualTitle;
        private readonly List<Player> _candidates = new List<Player>();
        private int _pageIndex;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerTrainingScreen(Transform root, ICareerHost host) : base(root, "Entrenamiento", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 932f), new Vector2(600f, 50f), Locale.Get("training.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            UiKit.Label(p, "Enfoque", new Vector2(480f, 860f), new Vector2(600f, 36f), Locale.Get("training.focus"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < _focus.Length; i++)
            {
                _focus[i] = UiKit.Button(p, "Foco" + i, new Vector2(290f + (i % 2) * 360f, 790f - (i / 2) * 80f), new Vector2(340f, 66f), Locale.Get("training.focus." + i), 24, UiTheme.Button);
            }

            UiKit.Label(p, "Intensidad", new Vector2(480f, 530f), new Vector2(600f, 36f), Locale.Get("training.intensity"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < _intensity.Length; i++)
            {
                _intensity[i] = UiKit.Button(p, "Intensidad" + i, new Vector2(220f + i * 250f, 465f), new Vector2(236f, 66f), Locale.Get("training.intensity." + i), 24, UiTheme.Button);
            }

            _effects = UiKit.Label(p, "Efectos", new Vector2(480f, 330f), new Vector2(760f, 150f), string.Empty, 22, UiTheme.Text, TextAnchor.UpperLeft);
            _individualTitle = UiKit.Label(p, "TituloIndividual", new Vector2(1380f, 900f), new Vector2(760f, 36f), string.Empty, 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < Rows; i++)
            {
                float y = 835f - i * 72f;
                _player[i] = UiKit.Button(p, "Jugador" + i, new Vector2(1140f, y), new Vector2(500f, 62f), string.Empty, 22, UiTheme.Button);
                _attribute[i] = UiKit.Button(p, "Atributo" + i, new Vector2(1590f, y), new Vector2(300f, 62f), string.Empty, 22, UiTheme.Button);
            }

            _prev = UiKit.Button(p, "Anterior", new Vector2(1010f, 240f), new Vector2(110f, 56f), "<", 28, UiTheme.Button);
            _page = UiKit.Label(p, "Pagina", new Vector2(1110f, 240f), new Vector2(90f, 40f), string.Empty, 22, UiTheme.TextDim, TextAnchor.MiddleCenter);
            _next = UiKit.Button(p, "Siguiente", new Vector2(1210f, 240f), new Vector2(110f, 56f), ">", 28, UiTheme.Button);
            _suggest = UiKit.Button(p, "Sugerir", new Vector2(1440f, 240f), new Vector2(260f, 56f), Locale.Get("training.suggest"), 22, UiTheme.AccentDark);
            _clearAll = UiKit.Button(p, "QuitarTodos", new Vector2(1720f, 240f), new Vector2(260f, 56f), Locale.Get("training.clear_all"), 22, UiTheme.Button);
            _hint = UiKit.Label(p, "Ayuda", new Vector2(480f, 190f), new Vector2(760f, 150f), Locale.Get("training.hint"), 18, UiTheme.TextDim, TextAnchor.UpperLeft);
            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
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
            _effects.text = CareerText.Format("training.effects", growth.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                recovery.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), (injury * 100f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));

            _individualTitle.text = CareerText.Format("training.individual", Session.IndividualSlots + " (" + plan.Individual.Count + ")");
            _candidates.Clear();
            _candidates.AddRange(Session.TrainingCandidates());
            int pages = Mathf.Max(1, (_candidates.Count + Rows - 1) / Rows);
            _pageIndex = Mathf.Clamp(_pageIndex, 0, pages - 1);
            _page.text = CareerText.Format("training.page", (_pageIndex + 1).ToString(), pages.ToString());
            for (int i = 0; i < Rows; i++)
            {
                int at = _pageIndex * Rows + i;
                bool exists = at < _candidates.Count;
                _player[i].SetVisible(exists);
                _attribute[i].SetVisible(false);
                if (!exists)
                {
                    continue;
                }

                Player pl = _candidates[at];
                bool on = plan.Individual.TryGetValue(pl.Id, out IndividualTraining t);
                _player[i].Background.color = on ? UiTheme.Selected : UiTheme.Button;
                _player[i].Label.color = on ? UiTheme.AccentStrong : UiTheme.TextDim;
                _player[i].Label.text = (on ? "[x] " : "[  ] ") + CareerText.Fit((pl.FirstName.Length > 0 ? pl.FirstName.Substring(0, 1) + ". " : string.Empty) + pl.LastName, 16) + "  ·  " + pl.AgeOn(Data.Today) + "  ·  " + Mathf.RoundToInt(PlayerRatings.Overall(pl.Attributes, pl.Position));
                _attribute[i].SetVisible(on);
                if (on)
                {
                    _attribute[i].Label.text = Locale.Get("attr." + t.Attribute) + " " + Mathf.RoundToInt(t.Progress * 100f) + "%";
                }
            }
        }

        /// <inheritdoc />
        public override void Tap(Vector2 p)
        {
            if (_back.Contains(p))
            {
                Host.Open(CareerSection.Menu);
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

            if (_prev.Contains(p) || _next.Contains(p))
            {
                _pageIndex += _next.Contains(p) ? 1 : -1;
                Refresh();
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

        private void NextAttribute(int playerId)
        {
            Player pl = Data.Players[playerId];
            List<AttributeId> list = Session.TrainingAttributes(pl);
            int at = list.IndexOf(Session.Training.Individual[playerId].Attribute);
            Session.SetIndividualTraining(playerId, list[(at + 1) % list.Count]);
        }
    }
}
