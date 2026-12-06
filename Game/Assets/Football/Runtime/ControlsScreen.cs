using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Ajustes → Controles (teclado y mando, este con perfiles de ataque y defensa): cada acción muestra su tecla; al tocarla, la siguiente tecla que se pulse queda asignada
    /// (si ya la usaba otra acción, se intercambian). Esc cancela la espera.
    /// </summary>
    public sealed class ControlsScreen : MenuScreenBase
    {
        private const float ColumnLeft = 520f;
        private const float ColumnRight = 1400f;
        private const float RowTop = 880f;   // 15 filas por columna entre el subtítulo y las ayudas (antes las últimas quedaban debajo de ellas)
        private const float RowStep = 45f;
        private const int RowsPerColumn = 15;
        private const float RowHeight = 40f;

        private readonly UiButton[] _rows = new UiButton[KeyBindings.Count];
        private readonly UiButton _reset, _back, _mode;
        private int _kind;   // 0 teclado, 1 mando en ataque, 2 mando en defensa
        private readonly Text _help;
        private const float PadHelpY = 132f;
        private int _waiting = -1;

        /// <summary>Se pidió volver a Ajustes.</summary>
        public bool BackRequested { get; private set; }

        /// <summary>Crea la pantalla.</summary>
        public ControlsScreen(Transform parent, PointerInput pointers) : base(parent, pointers, "ControlesUI")
        {
            Title(Locale.Get("keys.title"), Locale.Get("keys.subtitle"));
            for (int i = 0; i < _rows.Length; i++)
            {
                float x = i < RowsPerColumn ? ColumnLeft : ColumnRight;
                float y = RowTop - (i % RowsPerColumn) * RowStep;
                _rows[i] = UiKit.Button(Root, "Accion" + i, new Vector2(x, y), new Vector2(820f, RowHeight), string.Empty, 26, UiTheme.Button);
            }

            _help = UiKit.Label(Root, "Ayuda", new Vector2(960f, 190f), new Vector2(1700f, 50f), string.Empty, 28, UiTheme.Warning);
            UiKit.Label(Root, "AyudaMando", new Vector2(960f, PadHelpY), new Vector2(1760f, 56f), Locale.Get("keys.pad"), 22, UiTheme.TextDim);
            _reset = UiKit.Button(Root, "Restablecer", new Vector2(1500f, 60f), new Vector2(420f, 84f), Locale.Get("keys.reset"), 32, UiTheme.Button);
            _mode = UiKit.Button(Root, "Modo", new Vector2(860f, 60f), new Vector2(700f, 84f), string.Empty, 32, UiTheme.Button);
            _back = UiKit.Button(Root, "Atras", new Vector2(220f, 60f), new Vector2(300f, 84f), Locale.Get("common.back"), 36, UiTheme.Button);
        }

        /// <inheritdoc />
        public override void Show()
        {
            BackRequested = false;
            _waiting = -1;
            base.Show();
            Refresh();
        }

        private int RowCount => _kind == 0 ? KeyBindings.Count : PadBindings.Actions(_kind == 1).Length;

        private void Refresh()
        {
            bool pad = _kind != 0;
            _mode.Label.text = Locale.Get(_kind == 0 ? "pad.mode.keyboard" : _kind == 1 ? "pad.mode.attack" : "pad.mode.defense");
            int rows = RowCount;
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i].SetVisible(i < rows);
                if (i >= rows)
                {
                    continue;
                }

                int perColumn = pad ? (rows + 1) / 2 : RowsPerColumn;   // el mando reparte sus filas en dos columnas parejas
                float x = i < perColumn ? ColumnLeft : ColumnRight;
                _rows[i].Place(new Vector2(x, RowTop - (i % perColumn) * RowStep), new Vector2(820f, RowHeight));
                string label, value;
                if (pad)
                {
                    GameAction action = PadBindings.Actions(_kind == 1)[i];
                    label = KeyBindings.Label(action);
                    value = i == _waiting ? Locale.Get("pad.press") : PadBindings.Name(PadBindings.Get(_kind == 1, i));
                }
                else
                {
                    label = KeyBindings.Label((GameAction)i);
                    value = i == _waiting ? Locale.Get("keys.press") : KeyBindings.KeyName(KeyBindings.Get((GameAction)i));
                }

                _rows[i].Label.text = label + ":  " + value;
                _rows[i].Background.color = i == _waiting ? UiTheme.Selected : UiTheme.Button;
            }

            _help.text = _waiting < 0 ? (pad ? Locale.Get(_kind == 1 ? "pad.help.attack" : "pad.help.defense") : string.Empty)
                : pad ? Locale.Get("pad.wait") : string.Format(Locale.Get("keys.waitfor"), KeyBindings.Label((GameAction)_waiting));
        }

        /// <summary>Procesa toques y teclas del fotograma.</summary>
        public void Update()
        {
            if (_waiting >= 0 && _kind != 0)
            {
                if (PadBindings.TryGetPressed(out PadButton pressed))
                {
                    PadBindings.Set(_kind == 1, _waiting, pressed);
                    _waiting = -1;
                    Refresh();
                }
                else if (Pointers.Keyboard.PauseDown)
                {
                    _waiting = -1; // Options (o Esc) cancela
                    Refresh();
                }

                return;
            }

            if (_waiting >= 0)
            {
                if (Pointers.TryGetPressedKey(out KeyCode key))
                {
                    if (key != KeyCode.Escape || (GameAction)_waiting == GameAction.Pause)
                    {
                        KeyBindings.Set((GameAction)_waiting, key);
                    }

                    _waiting = -1;
                    Refresh();
                }

                return;
            }

            BackRequested = BackKey;
            int n = Taps(out Vector2[] taps);
            for (int t = 0; t < n; t++)
            {
                Vector2 p = taps[t];
                if (_back.Contains(p))
                {
                    BackRequested = true;
                }
                else if (_mode.Contains(p))
                {
                    _kind = (_kind + 1) % 3;
                    _waiting = -1;
                }
                else if (_reset.Contains(p))
                {
                    if (_kind == 0)
                    {
                        KeyBindings.ResetAll();
                    }
                    else
                    {
                        PadBindings.Reset(_kind == 1);
                    }
                }
                else
                {
                    for (int i = 0; i < RowCount; i++)
                    {
                        if (_rows[i].Contains(p))
                        {
                            _waiting = i;
                        }
                    }
                }

                Refresh();
            }
        }
    }
}
