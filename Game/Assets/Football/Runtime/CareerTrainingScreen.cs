using System.Collections.Generic;
using Football.Core.Career;
using Football.Core.Domain;
using Football.Core.Management;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Entrenamiento del plantel: enfoque (qué atributos se trabajan), intensidad (progreso contra descanso y lesiones) y hasta tres entrenamientos individuales
    /// (un jugador y el atributo en que trabaja). Los cambios rigen desde la próxima semana; el progreso aparece en el buzón.
    /// </summary>
    public sealed class CareerTrainingScreen : CareerPage
    {
        private const int Slots = 3;
        private static readonly TrainingFocus[] Focuses =
        {
            TrainingFocus.Balanced, TrainingFocus.Physical, TrainingFocus.Technical, TrainingFocus.Attacking, TrainingFocus.Defending, TrainingFocus.Recovery
        };

        private readonly UiButton[] _focus = new UiButton[6], _intensity = new UiButton[3];
        private readonly UiButton[] _player = new UiButton[Slots], _attribute = new UiButton[Slots], _clear = new UiButton[Slots];
        private readonly UiButton _back;
        private readonly Text _effects, _hint;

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
            UiKit.Label(p, "TituloIndividual", new Vector2(1380f, 860f), new Vector2(760f, 36f), Locale.Get("training.individual"), 24, UiTheme.Gold, TextAnchor.MiddleLeft);
            for (int i = 0; i < Slots; i++)
            {
                float y = 780f - i * 100f;
                _player[i] = UiKit.Button(p, "Jugador" + i, new Vector2(1170f, y), new Vector2(430f, 72f), string.Empty, 22, UiTheme.Button);
                _attribute[i] = UiKit.Button(p, "Atributo" + i, new Vector2(1560f, y), new Vector2(300f, 72f), string.Empty, 22, UiTheme.Button);
                _clear[i] = UiKit.Button(p, "Quitar" + i, new Vector2(1760f, y), new Vector2(80f, 72f), "X", 26, UiTheme.Button);
            }

            _hint = UiKit.Label(p, "Ayuda", new Vector2(1380f, 450f), new Vector2(760f, 200f), Locale.Get("training.hint"), 20, UiTheme.TextDim, TextAnchor.UpperLeft);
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

            var ids = new List<int>(plan.Individual.Keys);
            ids.Sort();
            for (int i = 0; i < Slots; i++)
            {
                bool used = i < ids.Count && Data.Players.ContainsKey(ids[i]);
                _clear[i].SetVisible(used);
                _attribute[i].SetVisible(used);
                if (!used)
                {
                    _player[i].Label.text = Locale.Get("training.pick");
                    continue;
                }

                Player pl = Data.Players[ids[i]];
                _player[i].Label.text = CareerText.Fit((pl.FirstName.Length > 0 ? pl.FirstName.Substring(0, 1) + ". " : string.Empty) + pl.LastName, 18) + "  ·  " + pl.AgeOn(Data.Today) + "  ·  " + Mathf.RoundToInt(PlayerRatings.Overall(pl.Attributes, pl.Position));
                IndividualTraining t = plan.Individual[ids[i]];
                _attribute[i].Label.text = Locale.Get("attr." + t.Attribute) + " " + Mathf.RoundToInt(t.Progress * 100f) + "%";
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

            var ids = new List<int>(plan.Individual.Keys);
            ids.Sort();
            for (int i = 0; i < Slots; i++)
            {
                if (_player[i].Contains(p))
                {
                    NextPlayer(i < ids.Count ? ids[i] : -1);
                    Refresh();
                    return;
                }

                if (i < ids.Count && _attribute[i].Contains(p))
                {
                    NextAttribute(ids[i]);
                    Refresh();
                    return;
                }

                if (i < ids.Count && _clear[i].Contains(p))
                {
                    Session.ClearIndividualTraining(ids[i]);
                    Refresh();
                    return;
                }
            }
        }

        // Pasa el hueco al siguiente candidato (jóvenes primero) que no tenga ya un entrenamiento; con el hueco vacío, toma el primero.
        private void NextPlayer(int current)
        {
            List<Player> candidates = Session.TrainingCandidates();
            int start = candidates.FindIndex(c => c.Id == current);
            for (int step = 1; step <= candidates.Count; step++)
            {
                Player next = candidates[(start + step + candidates.Count) % candidates.Count];
                if (!Session.Training.Individual.ContainsKey(next.Id))
                {
                    AttributeId attribute = Session.TrainingAttributes(next)[0];
                    if (current >= 0 && Session.Training.Individual.TryGetValue(current, out IndividualTraining old))
                    {
                        attribute = old.Attribute;
                        Session.ClearIndividualTraining(current);
                    }

                    Session.SetIndividualTraining(next.Id, attribute);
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
