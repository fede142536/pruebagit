using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace Football.Game
{
    /// <summary>Botones del mando que se pueden asignar (nombres de PlayStation; en Xbox son A, B, X, Y, LB, RB, LT, RT).</summary>
    public enum PadButton
    {
        /// <summary>Equis (abajo; A en Xbox).</summary>
        Cross,
        /// <summary>Círculo (derecha; B).</summary>
        Circle,
        /// <summary>Cuadrado (izquierda; X).</summary>
        Square,
        /// <summary>Triángulo (arriba; Y).</summary>
        Triangle,
        /// <summary>L1.</summary>
        L1,
        /// <summary>R1.</summary>
        R1,
        /// <summary>L2.</summary>
        L2,
        /// <summary>R2.</summary>
        R2,
        /// <summary>Apretar el stick izquierdo.</summary>
        L3,
        /// <summary>Apretar el stick derecho.</summary>
        R3,
        /// <summary>Share / Select.</summary>
        Share,
        /// <summary>Cruceta arriba (si se le asigna una acción, deja de mover al jugador).</summary>
        DpadUp,
        /// <summary>Cruceta abajo.</summary>
        DpadDown,
        /// <summary>Cruceta izquierda.</summary>
        DpadLeft,
        /// <summary>Cruceta derecha.</summary>
        DpadRight,
        /// <summary>Sin botón: la acción no se puede hacer con el mando hasta que se le asigne uno.</summary>
        None
    }

    /// <summary>
    /// Botones del mando asignados a cada acción, en dos perfiles: <b>ataque</b> (tu equipo tiene la pelota) y <b>defensa</b> (la tiene el rival). Un mismo botón puede
    /// hacer una cosa en ataque y otra en defensa (cuadrado: tirar al arco / barrer). Dentro de un perfil no se repite botón: si se asigna uno ya usado, las dos
    /// acciones lo intercambian. Se guardan en el dispositivo.
    /// </summary>
    public static class PadBindings
    {
        private const string Prefix = "football.pad.";

        /// <summary>Acciones del perfil de ataque, en el orden en que se muestran.</summary>
        public static readonly GameAction[] AttackActions =
        {
            GameAction.Pass, GameAction.Shoot, GameAction.Through, GameAction.Cross, GameAction.Sprint, GameAction.Switch, GameAction.Keeper,
            GameAction.Lob, GameAction.Finesse, GameAction.Skill, GameAction.Shield, GameAction.Call, GameAction.TacticDown, GameAction.TacticUp,
            GameAction.Shout1, GameAction.Shout2, GameAction.Shout3, GameAction.Shout4, GameAction.OneTwo
        };

        /// <summary>Acciones del perfil de defensa, en el orden en que se muestran.</summary>
        public static readonly GameAction[] DefenseActions =
        {
            GameAction.Press, GameAction.SecondPress, GameAction.Slide, GameAction.Clear, GameAction.Sprint, GameAction.Switch, GameAction.Keeper,
            GameAction.Contain, GameAction.Charge, GameAction.TacticDown, GameAction.TacticUp,
            GameAction.Shout1, GameAction.Shout2, GameAction.Shout3, GameAction.Shout4, GameAction.Rush
        };

        // Valores por defecto, en el orden de las listas de acciones.
        private static readonly PadButton[] AttackDefaults =
        {
            PadButton.Cross, PadButton.Circle, PadButton.Square, PadButton.Triangle, PadButton.R1, PadButton.L1, PadButton.Share,
            PadButton.L2, PadButton.R2, PadButton.R3, PadButton.L3, PadButton.None, PadButton.None, PadButton.None,
            PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight, PadButton.None
        };
        private static readonly PadButton[] DefenseDefaults =
        {
            PadButton.R2, PadButton.R3, PadButton.Circle, PadButton.L2, PadButton.R1, PadButton.L1, PadButton.Share,
            PadButton.Cross, PadButton.Triangle, PadButton.None, PadButton.None,
            PadButton.DpadUp, PadButton.DpadDown, PadButton.DpadLeft, PadButton.DpadRight, PadButton.Square
        };
        private static readonly int[][] Current = { new int[AttackDefaults.Length], new int[DefenseDefaults.Length] };
        private static bool _loaded;

        /// <summary>Se incrementa cada vez que cambia un botón.</summary>
        public static int Version { get; private set; }

        /// <summary>Acciones de un perfil.</summary>
        /// <param name="attack">Verdadero: ataque; falso: defensa.</param>
        public static GameAction[] Actions(bool attack) => attack ? AttackActions : DefenseActions;

        /// <summary>Botón asignado a una acción del perfil.</summary>
        /// <param name="attack">Perfil.</param>
        /// <param name="index">Posición de la acción en la lista del perfil.</param>
        public static PadButton Get(bool attack, int index)
        {
            EnsureLoaded();
            return (PadButton)Current[attack ? 0 : 1][index];
        }

        /// <summary>Índice de una acción en el perfil, o −1 si no pertenece a él.</summary>
        /// <param name="attack">Perfil.</param>
        /// <param name="action">Acción.</param>
        public static int IndexOf(bool attack, GameAction action) => Array.IndexOf(Actions(attack), action);

        /// <summary>Botón de una acción en el perfil, o null si esa acción no existe en él.</summary>
        /// <param name="attack">Perfil.</param>
        /// <param name="action">Acción.</param>
        public static PadButton? Find(bool attack, GameAction action)
        {
            int i = IndexOf(attack, action);
            return i < 0 ? (PadButton?)null : Get(attack, i);
        }

        /// <summary>Asigna un botón a una acción; si otra del mismo perfil lo usaba, intercambian.</summary>
        /// <param name="attack">Perfil.</param>
        /// <param name="index">Posición de la acción.</param>
        /// <param name="button">Botón nuevo.</param>
        public static void Set(bool attack, int index, PadButton button)
        {
            EnsureLoaded();
            int[] map = Current[attack ? 0 : 1];
            for (int i = 0; i < map.Length; i++)
            {
                if (i != index && map[i] == (int)button && button != PadButton.None)
                {
                    map[i] = map[index];
                    Save(attack, i);
                }
            }

            map[index] = (int)button;
            Save(attack, index);
            PlayerPrefs.Save();
            Version++;
        }

        /// <summary>Vuelve a los botones por defecto de un perfil.</summary>
        /// <param name="attack">Perfil.</param>
        public static void Reset(bool attack)
        {
            EnsureLoaded();
            PadButton[] defaults = attack ? AttackDefaults : DefenseDefaults;
            for (int i = 0; i < defaults.Length; i++)
            {
                Current[attack ? 0 : 1][i] = (int)defaults[i];
                Save(attack, i);
            }

            PlayerPrefs.Save();
            Version++;
        }

        /// <summary>Alguna acción del perfil usa un botón de la cruceta (entonces la cruceta no mueve al jugador).</summary>
        /// <param name="attack">Perfil.</param>
        public static bool UsesDpad(bool attack)
        {
            EnsureLoaded();
            int[] map = Current[attack ? 0 : 1];
            for (int i = 0; i < map.Length; i++)
            {
                if (map[i] >= (int)PadButton.DpadUp && map[i] <= (int)PadButton.DpadRight)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Texto del botón (de los archivos de idioma).</summary>
        /// <param name="button">Botón.</param>
        public static string Name(PadButton button) => Locale.Get("pad.btn." + button.ToString().ToLowerInvariant());

#if ENABLE_INPUT_SYSTEM
        private static UnityEngine.InputSystem.Controls.ButtonControl Control(Gamepad pad, PadButton b)
        {
            switch (b)
            {
                case PadButton.Cross: return pad.buttonSouth;
                case PadButton.Circle: return pad.buttonEast;
                case PadButton.Square: return pad.buttonWest;
                case PadButton.Triangle: return pad.buttonNorth;
                case PadButton.L1: return pad.leftShoulder;
                case PadButton.R1: return pad.rightShoulder;
                case PadButton.L2: return pad.leftTrigger;
                case PadButton.R2: return pad.rightTrigger;
                case PadButton.L3: return pad.leftStickButton;
                case PadButton.R3: return pad.rightStickButton;
                case PadButton.DpadUp: return pad.dpad.up;
                case PadButton.DpadDown: return pad.dpad.down;
                case PadButton.DpadLeft: return pad.dpad.left;
                case PadButton.DpadRight: return pad.dpad.right;
                case PadButton.None: return null;
                default: return pad.selectButton;
            }
        }

        /// <summary>El botón se apretó en este fotograma.</summary>
        /// <param name="pad">Mando.</param>
        /// <param name="b">Botón.</param>
        public static bool Down(Gamepad pad, PadButton b) => Control(pad, b)?.wasPressedThisFrame ?? false;

        /// <summary>El botón está apretado.</summary>
        /// <param name="pad">Mando.</param>
        /// <param name="b">Botón.</param>
        public static bool Held(Gamepad pad, PadButton b) => Control(pad, b)?.isPressed ?? false;

        /// <summary>Si en este fotograma se apretó algún botón asignable, cuál.</summary>
        /// <param name="button">Botón apretado.</param>
        public static bool TryGetPressed(out PadButton button)
        {
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                foreach (PadButton b in Enum.GetValues(typeof(PadButton)))
                {
                    if (b != PadButton.None && Down(pad, b))
                    {
                        button = b;
                        return true;
                    }
                }
            }

            button = PadButton.Cross;
            return false;
        }
#else
        /// <summary>Sin el sistema de entrada nuevo no hay mando.</summary>
        /// <param name="button">Botón apretado.</param>
        public static bool TryGetPressed(out PadButton button)
        {
            button = PadButton.Cross;
            return false;
        }
#endif

        private static void EnsureLoaded()
        {
            if (_loaded)
            {
                return;
            }

            _loaded = true;
            for (int p = 0; p < 2; p++)
            {
                PadButton[] defaults = p == 0 ? AttackDefaults : DefenseDefaults;
                for (int i = 0; i < defaults.Length; i++)
                {
                    int stored = PlayerPrefs.GetInt(Prefix + p + "." + i, (int)defaults[i]);
                    Current[p][i] = Enum.IsDefined(typeof(PadButton), stored) ? stored : (int)defaults[i];
                }
            }
        }

        private static void Save(bool attack, int index)
        {
            int p = attack ? 0 : 1;
            PlayerPrefs.SetInt(Prefix + p + "." + index, Current[p][index]);
        }
    }
}
