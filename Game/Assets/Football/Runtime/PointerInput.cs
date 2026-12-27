using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using EnhancedTouch = UnityEngine.InputSystem.EnhancedTouch;
#endif

namespace Football.Game
{
    /// <summary>Fase de un puntero (dedo o ratón) en el fotograma actual.</summary>
    public enum PointerPhase
    {
        /// <summary>Acaba de tocar la pantalla.</summary>
        Began,
        /// <summary>Sigue apoyado.</summary>
        Held,
        /// <summary>Acaba de soltarse.</summary>
        Ended
    }

    /// <summary>Un puntero activo en este fotograma.</summary>
    public struct PointerState
    {
        /// <summary>Identificador estable mientras dure el toque.</summary>
        public int Id;
        /// <summary>Posición en píxeles de pantalla (origen abajo a la izquierda).</summary>
        public Vector2 Position;
        /// <summary>Fase.</summary>
        public PointerPhase Phase;
    }

    /// <summary>
    /// Estado del teclado en el ordenador. Las teclas se eligen en Ajustes → Controles de teclado (ver <see cref="KeyBindings"/>);
    /// por defecto: WASD, Shift esprint, J pase, K tiro, L filtrado, I centro, R despejar, Q barrer, E presionar (mantener),
    /// G arquero, Tab cambiar, Esc pausa.
    /// </summary>
    public struct KeyboardState
    {
        /// <summary>Dirección de movimiento.</summary>
        public Vector2 Move;
        /// <summary>Esprint mantenido.</summary>
        public bool Sprint;
        /// <summary>Pase pulsado en este fotograma.</summary>
        public bool PassDown;
        /// <summary>Pase mantenido (para cargar la potencia).</summary>
        public bool PassHeld;
        /// <summary>Pase filtrado pulsado en este fotograma.</summary>
        public bool ThroughDown;
        /// <summary>Centro pulsado en este fotograma.</summary>
        public bool CrossDown;
        /// <summary>Centro mantenido (para cargar la distancia en los saques).</summary>
        public bool CrossHeld;
        /// <summary>Tiro mantenido.</summary>
        public bool ShootHeld;
        /// <summary>Barrida pulsada en este fotograma.</summary>
        public bool SlideDown;
        /// <summary>Presión mantenida.</summary>
        public bool PressHeld;
        /// <summary>Segunda marca mantenida.</summary>
        public bool SecondPressHeld;
        /// <summary>Despeje pulsado en este fotograma.</summary>
        public bool ClearDown;
        /// <summary>Control del arquero pulsado en este fotograma.</summary>
        public bool KeeperDown;
        /// <summary>Cambio de jugador pulsado en este fotograma.</summary>
        public bool SwitchDown;
        /// <summary>Modificador alto mantenido.</summary>
        public bool LobHeld;
        /// <summary>Modificador fino mantenido.</summary>
        public bool FinesseHeld;
        /// <summary>Regate pulsado en este fotograma.</summary>
        public bool SkillDown;
        /// <summary>Contener mantenido.</summary>
        public bool ContainHeld;
        /// <summary>Que salga el arquero, mantenido.</summary>
        public bool RushHeld;
        /// <summary>Proteger el balón mantenido.</summary>
        public bool ShieldHeld;
        /// <summary>Choque de hombro pulsado en este fotograma.</summary>
        public bool ChargeDown;
        /// <summary>Pedir desmarque pulsado en este fotograma.</summary>
        public bool CallDown;
        /// <summary>Pared pedida en este fotograma.</summary>
        public bool OneTwoDown;
        /// <summary>Orden del DT pedida en este fotograma: 0 ninguna, 1 a 4 el número de la orden.</summary>
        public int ShoutSlot;
        /// <summary>Táctica más defensiva pulsada en este fotograma.</summary>
        public bool TacticDownPressed;
        /// <summary>Táctica más ofensiva pulsada en este fotograma.</summary>
        public bool TacticUpPressed;
        /// <summary>Pausa pulsada en este fotograma.</summary>
        public bool PauseDown;
        /// <summary>F11 pulsada en este fotograma (alterna pantalla completa y ventana en el ordenador).</summary>
        public bool FullscreenDown;
    }

    /// <summary>
    /// Lee toques, ratón y teclado con independencia de qué sistema de entrada tenga activo el proyecto
    /// (el nuevo "Input System" o el antiguo). Reutiliza buffers: no genera basura.
    /// </summary>
    public sealed class PointerInput
    {
        /// <summary>Máximo de punteros simultáneos.</summary>
        public const int MaxPointers = 10;

        private const int MouseId = 1000;

        /// <summary>Punteros de este fotograma.</summary>
        public readonly PointerState[] Pointers = new PointerState[MaxPointers];

        /// <summary>Cuántos punteros hay en <see cref="Pointers"/>.</summary>
        public int Count { get; private set; }

        /// <summary>Estado del teclado.</summary>
        public KeyboardState Keyboard;

        /// <summary>Giro de la rueda del ratón en este fotograma (positivo: hacia adelante); 0 sin rueda o en el móvil.</summary>
        public float Scroll;

        private const float MouseScrollNotch = 120f;

        /// <summary>
        /// El mando maneja un cursor en pantalla (menús y pausa): el stick izquierdo, el derecho y la cruceta lo mueven y ✕ toca. Fuera de los partidos va siempre prendido;
        /// durante el juego lo apaga quien llama (el stick mueve al jugador).
        /// </summary>
        public bool GamepadCursorEnabled;

        /// <summary>
        /// Perfil de botones del mando que rige ahora: verdadero = ataque (tu equipo tiene la pelota), falso = defensa. Lo fija el partido en cada fotograma; ver
        /// <see cref="PadBindings"/>.
        /// </summary>
        public bool PadAttacking = true;

        /// <summary>Hay un mando conectado (para mostrar en pantalla la cruceta de órdenes del DT).</summary>
        public bool PadConnected { get; private set; }

        /// <summary>Se ve el cursor del mando (hay un mando que se usó y todavía no se volvió al ratón o al dedo).</summary>
        public bool CursorVisible { get; private set; }

        /// <summary>Posición del cursor del mando en píxeles de pantalla.</summary>
        public Vector2 CursorPosition { get; private set; }

        /// <summary>Máximo de caracteres escritos que se leen por fotograma.</summary>
        public const int MaxTyped = 16;

        /// <summary>Caracteres escritos en este fotograma (para campos de texto; incluye '\b' de borrar y '\n' de Enter).</summary>
        public readonly char[] Typed = new char[MaxTyped];

        /// <summary>Cuántos caracteres hay en <see cref="Typed"/>.</summary>
        public int TypedCount { get; private set; }

#if ENABLE_INPUT_SYSTEM
        private readonly char[] _pendingTyped = new char[MaxTyped * 2];
        private int _pendingCount;
        private UnityEngine.InputSystem.Keyboard _hookedKeyboard;

        private void OnText(char c)
        {
            if (_pendingCount < _pendingTyped.Length)
            {
                _pendingTyped[_pendingCount++] = c;
            }
        }

        private void ReadTyped()
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != _hookedKeyboard)
            {
                if (_hookedKeyboard != null)
                {
                    _hookedKeyboard.onTextInput -= OnText;
                }

                if (kb != null)
                {
                    kb.onTextInput += OnText;
                }

                _hookedKeyboard = kb;
            }

            TypedCount = Mathf.Min(_pendingCount, MaxTyped);
            System.Array.Copy(_pendingTyped, Typed, TypedCount);
            _pendingCount = 0;
        }
#else
        private void ReadTyped()
        {
            string typed = Input.inputString; // el sistema antiguo entrega el texto del fotograma
            TypedCount = Mathf.Min(typed.Length, MaxTyped);
            for (int i = 0; i < TypedCount; i++)
            {
                Typed[i] = typed[i];
            }
        }
#endif

        private bool _enabled;

        /// <summary>Lee la entrada del fotograma actual.</summary>
        public void Update()
        {
            if (!_enabled)
            {
#if ENABLE_INPUT_SYSTEM
                EnhancedTouch.EnhancedTouchSupport.Enable();
#endif
                _enabled = true;
            }

            Count = 0;
            Keyboard = default;
            Scroll = 0f;
            ReadTouches();
            ReadMouse();
            ReadKeyboard();
            ReadTyped();
#if ENABLE_INPUT_SYSTEM
            ReadGamepad();
            TickRumble();
#endif
        }

        private void Add(int id, Vector2 position, PointerPhase phase)
        {
            if (Count >= MaxPointers)
            {
                return;
            }

            Pointers[Count].Id = id;
            Pointers[Count].Position = position;
            Pointers[Count].Phase = phase;
            Count++;
        }

#if ENABLE_INPUT_SYSTEM
        private void ReadTouches()
        {
            var touches = EnhancedTouch.Touch.activeTouches;
            for (int i = 0; i < touches.Count; i++)
            {
                EnhancedTouch.Touch t = touches[i];
                PointerPhase phase;
                switch (t.phase)
                {
                    case UnityEngine.InputSystem.TouchPhase.Began:
                        phase = PointerPhase.Began;
                        break;
                    case UnityEngine.InputSystem.TouchPhase.Ended:
                    case UnityEngine.InputSystem.TouchPhase.Canceled:
                        phase = PointerPhase.Ended;
                        break;
                    default:
                        phase = PointerPhase.Held;
                        break;
                }

                Add(t.touchId, t.screenPosition, phase);
            }
        }

        private void ReadMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                return;
            }

            Vector2 position = mouse.position.ReadValue();
            Scroll = mouse.scroll.ReadValue().y / MouseScrollNotch; // el nuevo sistema entrega píxeles (unos 120 por muesca)
            if (mouse.leftButton.wasPressedThisFrame)
            {
                Add(MouseId, position, PointerPhase.Began);
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                Add(MouseId, position, PointerPhase.Ended);
            }
            else if (mouse.leftButton.isPressed)
            {
                Add(MouseId, position, PointerPhase.Held);
            }
        }

        private UnityEngine.InputSystem.Key[] _keys;
        private UnityEngine.InputSystem.Key[] _assignableKeys;
        private int _keysVersion = -1;

        private static UnityEngine.InputSystem.Key ToKey(KeyCode code) =>
            System.Enum.TryParse(KeyBindings.InputSystemName(code), out UnityEngine.InputSystem.Key key) ? key : UnityEngine.InputSystem.Key.None;

        private void RefreshKeys()
        {
            if (_keys != null && _keysVersion == KeyBindings.Version)
            {
                return;
            }

            _keysVersion = KeyBindings.Version;
            _keys = new UnityEngine.InputSystem.Key[KeyBindings.Count];
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            for (int i = 0; i < _keys.Length; i++)
            {
                UnityEngine.InputSystem.Key k = ToKey(KeyBindings.Get((GameAction)i));
                try
                {
                    _ = kb[k];
                }
                catch (System.Exception)
                {
                    k = UnityEngine.InputSystem.Key.None;
                }

                _keys[i] = k;
            }
        }

        private bool Held(UnityEngine.InputSystem.Keyboard kb, GameAction a)
        {
            UnityEngine.InputSystem.Key k = _keys[(int)a];
            return k != UnityEngine.InputSystem.Key.None && kb[k].isPressed;
        }

        private bool Pressed(UnityEngine.InputSystem.Keyboard kb, GameAction a)
        {
            UnityEngine.InputSystem.Key k = _keys[(int)a];
            return k != UnityEngine.InputSystem.Key.None && kb[k].wasPressedThisFrame;
        }

        /// <summary>Tecla pulsada en este fotograma (para asignarla a una acción), si hay alguna.</summary>
        public bool TryGetPressedKey(out KeyCode key)
        {
            key = KeyCode.None;
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null)
            {
                return false;
            }

            var assignable = KeyBindings.Assignable;
            if (_assignableKeys == null)
            {
                _assignableKeys = new UnityEngine.InputSystem.Key[assignable.Count];
                for (int i = 0; i < _assignableKeys.Length; i++)
                {
                    UnityEngine.InputSystem.Key k = ToKey(assignable[i]);
                    try
                    {
                        _ = kb[k]; // algunas teclas no existen en todos los teclados
                    }
                    catch (System.Exception)
                    {
                        k = UnityEngine.InputSystem.Key.None;
                    }

                    _assignableKeys[i] = k;
                }
            }

            for (int i = 0; i < _assignableKeys.Length; i++)
            {
                if (_assignableKeys[i] != UnityEngine.InputSystem.Key.None && kb[_assignableKeys[i]].wasPressedThisFrame)
                {
                    key = assignable[i];
                    return true;
                }
            }

            return false;
        }

        private void ReadKeyboard()
        {
            UnityEngine.InputSystem.Keyboard kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb == null)
            {
                return;
            }

            RefreshKeys();
            float x = (Held(kb, GameAction.Right) ? 1f : 0f) - (Held(kb, GameAction.Left) ? 1f : 0f);
            float y = (Held(kb, GameAction.Up) ? 1f : 0f) - (Held(kb, GameAction.Down) ? 1f : 0f);
            Keyboard.Move = new Vector2(x, y);
            Keyboard.Sprint = Held(kb, GameAction.Sprint);
            Keyboard.PassDown = Pressed(kb, GameAction.Pass);
            Keyboard.PassHeld = Held(kb, GameAction.Pass);
            Keyboard.ThroughDown = Pressed(kb, GameAction.Through);
            Keyboard.CrossDown = Pressed(kb, GameAction.Cross);
            Keyboard.CrossHeld = Held(kb, GameAction.Cross);
            Keyboard.ShootHeld = Held(kb, GameAction.Shoot);
            Keyboard.SlideDown = Pressed(kb, GameAction.Slide);
            Keyboard.PressHeld = Held(kb, GameAction.Press);
            Keyboard.SecondPressHeld = Held(kb, GameAction.SecondPress);
            Keyboard.LobHeld = Held(kb, GameAction.Lob);
            Keyboard.FinesseHeld = Held(kb, GameAction.Finesse);
            Keyboard.SkillDown = Pressed(kb, GameAction.Skill);
            Keyboard.ContainHeld = Held(kb, GameAction.Contain);
            Keyboard.RushHeld = Held(kb, GameAction.Rush);
            Keyboard.ShieldHeld = Held(kb, GameAction.Shield);
            Keyboard.ChargeDown = Pressed(kb, GameAction.Charge);
            Keyboard.CallDown = Pressed(kb, GameAction.Call);
            Keyboard.OneTwoDown = Pressed(kb, GameAction.OneTwo);
            Keyboard.TacticDownPressed = Pressed(kb, GameAction.TacticDown);
            Keyboard.TacticUpPressed = Pressed(kb, GameAction.TacticUp);
            Keyboard.ShoutSlot = Pressed(kb, GameAction.Shout1) ? 1 : Pressed(kb, GameAction.Shout2) ? 2 : Pressed(kb, GameAction.Shout3) ? 3 : Pressed(kb, GameAction.Shout4) ? 4 : 0;
            Keyboard.ClearDown = Pressed(kb, GameAction.Clear);
            Keyboard.KeeperDown = Pressed(kb, GameAction.Keeper);
            Keyboard.SwitchDown = Pressed(kb, GameAction.Switch);
            Keyboard.PauseDown = Pressed(kb, GameAction.Pause) || kb.escapeKey.wasPressedThisFrame;
            Keyboard.FullscreenDown = kb.f11Key.wasPressedThisFrame;
        }

        private const float StickDeadZone = 0.2f;
        private const int PadPointerId = 2000;
        private const float CursorSpeedShare = 0.9f, DpadCursorShare = 0.6f; // pantallas por segundo (del alto) a tope de stick y con la cruceta
        private bool _cursorDown;
        private static float _rumbleUntil;

        /// <summary>
        /// Mando físico (PlayStation 4/5, Xbox o genérico, por cable o Bluetooth): en el partido, stick izquierdo (o cruceta) mover; el resto de los botones
        /// según el perfil de ataque o de defensa (<see cref="PadBindings"/>, configurables); Options/Start pausa. En los menús y la pausa maneja un cursor (sticks o cruceta, ✕ toca, ○ vuelve). Se suma al teclado.
        /// </summary>
        private void ReadGamepad()
        {
            UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
            PadConnected = pad != null;
            if (pad == null)
            {
                CursorVisible = false;
                return;
            }

            if (GamepadCursorEnabled)
            {
                ReadPadCursor(pad);
                return;
            }

            CursorVisible = false;
            _cursorDown = false;
            Vector2 stick = pad.leftStick.ReadValue();
            if (stick.sqrMagnitude > StickDeadZone * StickDeadZone)
            {
                Keyboard.Move = stick;
            }
            else
            {
                Vector2 dpad = PadBindings.UsesDpad(PadAttacking) ? Vector2.zero : pad.dpad.ReadValue();
                if (dpad.sqrMagnitude > 0.01f)
                {
                    Keyboard.Move = dpad.normalized; // la cruceta también mueve (sin gradación), salvo que se le haya asignado una acción
                }
            }

            bool attack = PadAttacking;
            GameAction[] actions = PadBindings.Actions(attack);
            for (int i = 0; i < actions.Length; i++)
            {
                PadButton button = PadBindings.Get(attack, i);
                bool down = PadBindings.Down(pad, button), held = PadBindings.Held(pad, button);
                switch (actions[i])
                {
                    case GameAction.Sprint: Keyboard.Sprint |= held; break;
                    case GameAction.Pass: Keyboard.PassDown |= down; Keyboard.PassHeld |= held; break;
                    case GameAction.Shoot: Keyboard.ShootHeld |= held; break;
                    case GameAction.Through: Keyboard.ThroughDown |= down; break;
                    case GameAction.Cross: Keyboard.CrossDown |= down; Keyboard.CrossHeld |= held; break;
                    case GameAction.Clear: Keyboard.ClearDown |= down; break;
                    case GameAction.Slide: Keyboard.SlideDown |= down; break;
                    case GameAction.Press: Keyboard.PressHeld |= held; break;
                    case GameAction.SecondPress: Keyboard.SecondPressHeld |= held; break;
                    case GameAction.Switch: Keyboard.SwitchDown |= down; break;
                    case GameAction.Keeper: Keyboard.KeeperDown |= down; break;
                    case GameAction.Lob: Keyboard.LobHeld |= held; break;
                    case GameAction.Finesse: Keyboard.FinesseHeld |= held; break;
                    case GameAction.Skill: Keyboard.SkillDown |= down; break;
                    case GameAction.Contain: Keyboard.ContainHeld |= held; break;
                    case GameAction.Rush: Keyboard.RushHeld |= held; break;
                    case GameAction.Shield: Keyboard.ShieldHeld |= held; break;
                    case GameAction.Charge: Keyboard.ChargeDown |= down; break;
                    case GameAction.Call: Keyboard.CallDown |= down; break;
                    case GameAction.OneTwo: Keyboard.OneTwoDown |= down; break;
                    case GameAction.TacticDown: Keyboard.TacticDownPressed |= down; break;
                    case GameAction.TacticUp: Keyboard.TacticUpPressed |= down; break;
                    case GameAction.Shout1: if (down) { Keyboard.ShoutSlot = 1; } break;
                    case GameAction.Shout2: if (down) { Keyboard.ShoutSlot = 2; } break;
                    case GameAction.Shout3: if (down) { Keyboard.ShoutSlot = 3; } break;
                    case GameAction.Shout4: if (down) { Keyboard.ShoutSlot = 4; } break;
                }
            }

            Keyboard.PauseDown |= pad.startButton.wasPressedThisFrame;
        }

        // Cursor del mando para los menús: se mueve con los sticks y la cruceta, ✕ toca (apoyar, mantener y soltar como un dedo) y ○ o Options vuelven.
        private void ReadPadCursor(UnityEngine.InputSystem.Gamepad pad)
        {
            Vector2 move = pad.leftStick.ReadValue() + pad.rightStick.ReadValue();
            Vector2 dpad = pad.dpad.ReadValue();
            bool moved = move.sqrMagnitude > StickDeadZone * StickDeadZone || dpad.sqrMagnitude > 0.01f;
            bool pressed = pad.buttonSouth.wasPressedThisFrame;
            UnityEngine.InputSystem.Mouse mouse = UnityEngine.InputSystem.Mouse.current;
            bool mouseUsed = (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 0.5f || mouse.leftButton.isPressed)) || EnhancedTouch.Touch.activeTouches.Count > 0;
            if (mouseUsed)
            {
                CursorVisible = false; // el ratón o el dedo tienen la palabra
            }
            else if (moved || pressed)
            {
                if (!CursorVisible)
                {
                    CursorVisible = true;
                    pressed = false; // el ✕ que hace aparecer el cursor solo lo muestra: no toca a ciegas lo que haya debajo
                    if (CursorPosition == Vector2.zero)
                    {
                        CursorPosition = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                    }
                }
            }

            if (!CursorVisible)
            {
                Keyboard.PauseDown |= pad.startButton.wasPressedThisFrame;
                return;
            }

            float dt = Time.unscaledDeltaTime;
            Vector2 delta = Vector2.zero;
            if (move.sqrMagnitude > StickDeadZone * StickDeadZone)
            {
                delta += Vector2.ClampMagnitude(move, 1f) * (Screen.height * CursorSpeedShare * dt);
            }

            if (dpad.sqrMagnitude > 0.01f)
            {
                delta += dpad.normalized * (Screen.height * DpadCursorShare * dt);
            }

            CursorPosition = new Vector2(Mathf.Clamp(CursorPosition.x + delta.x, 0f, Screen.width), Mathf.Clamp(CursorPosition.y + delta.y, 0f, Screen.height));
            if (pressed)
            {
                Add(PadPointerId, CursorPosition, PointerPhase.Began);
                _cursorDown = true;
            }
            else if (_cursorDown && pad.buttonSouth.isPressed)
            {
                Add(PadPointerId, CursorPosition, PointerPhase.Held);
            }
            else if (_cursorDown)
            {
                Add(PadPointerId, CursorPosition, PointerPhase.Ended);
                _cursorDown = false;
            }

            Keyboard.PauseDown |= pad.startButton.wasPressedThisFrame || pad.buttonEast.wasPressedThisFrame;
        }

        /// <summary>Hace vibrar el mando (si hay uno) un momento; no hace nada sin mando.</summary>
        /// <param name="low">Motor grave (0 a 1).</param>
        /// <param name="high">Motor agudo (0 a 1).</param>
        /// <param name="seconds">Duración.</param>
        public static void Rumble(float low, float high, float seconds)
        {
            UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
            if (pad != null)
            {
                pad.SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
                _rumbleUntil = Time.unscaledTime + seconds;
            }
        }

        private static void TickRumble()
        {
            if (_rumbleUntil > 0f && Time.unscaledTime >= _rumbleUntil)
            {
                _rumbleUntil = 0f;
                UnityEngine.InputSystem.Gamepad pad = UnityEngine.InputSystem.Gamepad.current;
                if (pad != null)
                {
                    pad.SetMotorSpeeds(0f, 0f);
                }
            }
        }
#else
        /// <summary>Sin el sistema de entrada nuevo no hay mando: no hace nada.</summary>
        /// <param name="low">Motor grave.</param>
        /// <param name="high">Motor agudo.</param>
        /// <param name="seconds">Duración.</param>
        public static void Rumble(float low, float high, float seconds)
        {
        }

        private void ReadTouches()
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                PointerPhase phase;
                switch (t.phase)
                {
                    case UnityEngine.TouchPhase.Began:
                        phase = PointerPhase.Began;
                        break;
                    case UnityEngine.TouchPhase.Ended:
                    case UnityEngine.TouchPhase.Canceled:
                        phase = PointerPhase.Ended;
                        break;
                    default:
                        phase = PointerPhase.Held;
                        break;
                }

                Add(t.fingerId, t.position, phase);
            }
        }

        private void ReadMouse()
        {
            // En el móvil Unity simula un ratón por cada toque: se ignora para no duplicar punteros.
            if (Input.touchCount > 0)
            {
                return;
            }

            Vector2 position = Input.mousePosition;
            Scroll = Input.mouseScrollDelta.y;
            if (Input.GetMouseButtonDown(0))
            {
                Add(MouseId, position, PointerPhase.Began);
            }
            else if (Input.GetMouseButtonUp(0))
            {
                Add(MouseId, position, PointerPhase.Ended);
            }
            else if (Input.GetMouseButton(0))
            {
                Add(MouseId, position, PointerPhase.Held);
            }
        }

        private static bool Held(GameAction a) => Input.GetKey(KeyBindings.Get(a));

        private static bool Pressed(GameAction a) => Input.GetKeyDown(KeyBindings.Get(a));

        /// <summary>Tecla pulsada en este fotograma (para asignarla a una acción), si hay alguna.</summary>
        public bool TryGetPressedKey(out KeyCode key)
        {
            var assignable = KeyBindings.Assignable;
            for (int i = 0; i < assignable.Count; i++)
            {
                if (Input.GetKeyDown(assignable[i]))
                {
                    key = assignable[i];
                    return true;
                }
            }

            key = KeyCode.None;
            return false;
        }

        private void ReadKeyboard()
        {
            float x = (Held(GameAction.Right) ? 1f : 0f) - (Held(GameAction.Left) ? 1f : 0f);
            float y = (Held(GameAction.Up) ? 1f : 0f) - (Held(GameAction.Down) ? 1f : 0f);
            Keyboard.Move = new Vector2(x, y);
            Keyboard.Sprint = Held(GameAction.Sprint);
            Keyboard.PassDown = Pressed(GameAction.Pass);
            Keyboard.PassHeld = Held(GameAction.Pass);
            Keyboard.ThroughDown = Pressed(GameAction.Through);
            Keyboard.CrossDown = Pressed(GameAction.Cross);
            Keyboard.CrossHeld = Held(GameAction.Cross);
            Keyboard.ShootHeld = Held(GameAction.Shoot);
            Keyboard.SlideDown = Pressed(GameAction.Slide);
            Keyboard.PressHeld = Held(GameAction.Press);
            Keyboard.SecondPressHeld = Held(GameAction.SecondPress);
            Keyboard.LobHeld = Held(GameAction.Lob);
            Keyboard.FinesseHeld = Held(GameAction.Finesse);
            Keyboard.SkillDown = Pressed(GameAction.Skill);
            Keyboard.ContainHeld = Held(GameAction.Contain);
            Keyboard.RushHeld = Held(GameAction.Rush);
            Keyboard.ShieldHeld = Held(GameAction.Shield);
            Keyboard.ChargeDown = Pressed(GameAction.Charge);
            Keyboard.CallDown = Pressed(GameAction.Call);
            Keyboard.OneTwoDown = Pressed(GameAction.OneTwo);
            Keyboard.TacticDownPressed = Pressed(GameAction.TacticDown);
            Keyboard.TacticUpPressed = Pressed(GameAction.TacticUp);
            Keyboard.ShoutSlot = Pressed(GameAction.Shout1) ? 1 : Pressed(GameAction.Shout2) ? 2 : Pressed(GameAction.Shout3) ? 3 : Pressed(GameAction.Shout4) ? 4 : 0;
            Keyboard.ClearDown = Pressed(GameAction.Clear);
            Keyboard.KeeperDown = Pressed(GameAction.Keeper);
            Keyboard.SwitchDown = Pressed(GameAction.Switch);
            Keyboard.PauseDown = Pressed(GameAction.Pause) || Input.GetKeyDown(KeyCode.Escape);
            Keyboard.FullscreenDown = Input.GetKeyDown(KeyCode.F11);
        }
#endif
    }
}
