using Football.Core.Career;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Instrucciones tácticas finas del equipo: ritmo, lado de ataque, contraataque, trampa del offside y pérdida de tiempo. Cada botón recorre sus opciones; los cambios
    /// valen para el próximo partido y se guardan con la carrera.
    /// </summary>
    public sealed class CareerInstructionsScreen : CareerPage
    {
        private static readonly float[] Tempos = { 0f, 0.25f, 0.5f, 0.75f, 1f };
        private static readonly float[] Focuses = { -1f, 0f, 1f };
        private static readonly float[] Wastes = { 0f, 0.5f, 1f };
        private const int Count = 5;

        private readonly UiButton[] _buttons = new UiButton[Count];
        private readonly Text[] _names = new Text[Count], _hints = new Text[Count];
        private readonly UiButton _back;

        /// <summary>Crea la pantalla (oculta).</summary>
        /// <param name="root">Área de diseño del contenedor.</param>
        /// <param name="host">Contenedor.</param>
        public CareerInstructionsScreen(Transform root, ICareerHost host) : base(root, "Instrucciones", host)
        {
            Transform p = Panel;
            UiTheme.Frame(p, "Fondo", new Vector2(960f, 565f), new Vector2(1840f, 810f));
            UiKit.Label(p, "Titulo", new Vector2(480f, 932f), new Vector2(700f, 50f), Locale.Get("instr.title"), 34, UiTheme.Accent, TextAnchor.MiddleLeft);
            for (int i = 0; i < Count; i++)
            {
                float y = 800f - i * 130f;
                _names[i] = UiKit.Label(p, "Nombre" + i, new Vector2(420f, y), new Vector2(560f, 50f), Locale.Get("instr." + i), 30, UiTheme.Text, TextAnchor.MiddleLeft);
                _hints[i] = UiKit.Label(p, "Ayuda" + i, new Vector2(420f, y - 42f), new Vector2(560f, 44f), Locale.Get("instr." + i + ".hint"), 18, UiTheme.TextDim, TextAnchor.MiddleLeft);
                _buttons[i] = UiKit.Button(p, "Opcion" + i, new Vector2(1300f, y - 10f), new Vector2(560f, 72f), string.Empty, 28, UiTheme.Button);
            }

            _back = UiKit.Button(p, "Volver", new Vector2(250f, 120f), new Vector2(240f, 64f), Locale.Get("career.back"), 28, UiTheme.AccentDark);
        }

        private static int Nearest(float[] values, float v)
        {
            int best = 0;
            for (int i = 1; i < values.Length; i++)
            {
                if (Mathf.Abs(values[i] - v) < Mathf.Abs(values[best] - v))
                {
                    best = i;
                }
            }

            return best;
        }

        /// <inheritdoc />
        public override void Refresh()
        {
            if (Session == null)
            {
                return;
            }

            TacticInstructions t = Session.Instructions;
            _buttons[0].Label.text = Locale.Get("instr.tempo." + Nearest(Tempos, t.Tempo));
            _buttons[1].Label.text = Locale.Get("instr.focus." + Nearest(Focuses, t.AttackFocus));
            _buttons[2].Label.text = Locale.Get(t.CounterAttack ? "instr.on" : "instr.off");
            _buttons[3].Label.text = Locale.Get(t.OffsideTrap ? "instr.on" : "instr.off");
            _buttons[4].Label.text = Locale.Get("instr.waste." + Nearest(Wastes, t.TimeWasting));
            for (int i = 0; i < Count; i++)
            {
                _buttons[i].Background.color = (i == 2 && t.CounterAttack) || (i == 3 && t.OffsideTrap) ? UiTheme.Selected : UiTheme.Button;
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

            TacticInstructions t = Session.Instructions;
            float tempo = t.Tempo, focus = t.AttackFocus, waste = t.TimeWasting;
            bool counter = t.CounterAttack, trap = t.OffsideTrap;
            if (_buttons[0].Contains(p)) { tempo = Tempos[(Nearest(Tempos, tempo) + 1) % Tempos.Length]; }
            else if (_buttons[1].Contains(p)) { focus = Focuses[(Nearest(Focuses, focus) + 1) % Focuses.Length]; }
            else if (_buttons[2].Contains(p)) { counter = !counter; }
            else if (_buttons[3].Contains(p)) { trap = !trap; }
            else if (_buttons[4].Contains(p)) { waste = Wastes[(Nearest(Wastes, waste) + 1) % Wastes.Length]; }
            else { return; }

            Session.SetInstructions(tempo, focus, counter, trap, waste);
            Refresh();
        }
    }
}
