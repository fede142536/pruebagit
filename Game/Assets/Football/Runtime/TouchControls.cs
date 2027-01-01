using UnityEngine;
using UnityEngine.UI;
using Football.Core.Common;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>
    /// Controles táctiles del partido: joystick flotante a un lado y, en la esquina del otro, cuatro botones redondos alrededor del pulgar
    /// (se pueden invertir para zurdos y agrandar). Los lugares son siempre los mismos; cambia lo que hay en cada uno (D-224).
    /// Cada botón hace lo suyo al tocarlo o mantenerlo, y otra cosa al deslizar el dedo hacia arriba o hacia abajo (lo marcan los triángulos del aro):
    /// <list type="bullet">
    /// <item>Atacando: PASE (↑ centro, o pase por alto en campo propio; ↓ pared), FILTRADO (↑ por alto; ↓ pedir desmarque),
    /// TIRO (↑ globo; ↓ colocado; ← y → con comba, de interior o de exterior; en campo propio, DESPEJE) y ESPRINT (toque corto o ↑ regate; ↓ cubrir con el cuerpo).</item>
    /// <item>Defendiendo: PRESIÓN (↑ suma la segunda marca), CAMBIAR (↑ manejar al arquero; mantenido con el rival cerca de tu arco, el arquero sale a tapar), BARRER (↑ choque de hombro) y ESPRINT (↓ contener).</item>
    /// <item>Tu arquero con la pelota en las manos: PASE (↑ por alto), AL PIE (la baja), DESPEJE y ESPRINT.</item>
    /// <item>Córner en contra o pelota suelta en tu área: PASE (↑ por alto), DESPEJAR, CAMBIAR (↑ arquero) y ESPRINT (↓ contener) (D-270).</item>
    /// <item>Penales: la mira se mueve con el joystick o tocando el arco; TIRO patea y ATAJAR se tira (D-271).</item>
    /// <item>Tiro libre cerca del área: lo mismo que un penal, más la comba (TIRO ← →) y PASE (↑ centro) (D-310).</item>
    /// <item>Mientras el que patea toma carrera, un toque en cualquier lado frena la aguja de la precisión (D-309).</item>
    /// <item>Saques con la pelota quieta: DESPEJE y el centro del córner también se deslizan ← → para la comba (D-311).</item>
    /// <item>Siempre: pausa y DT, arriba a la derecha.</item>
    /// </list>
    /// También acepta el teclado para probar en el ordenador. Produce un <see cref="MatchInput"/> por fotograma.
    /// </summary>
    public sealed class TouchControls
    {
        private static float JoystickRadius => ViewTuning.Current.Controls.JoystickRadius;
        private static float ShootChargeSeconds => ViewTuning.Current.Controls.ShootChargeSeconds;
        private float PassChargeSeconds => AimingCross ? ViewTuning.Current.Controls.CrossAimSeconds : ViewTuning.Current.Controls.PassChargeSeconds;
        private static float PassTapSeconds => ViewTuning.Current.Controls.PassTapSeconds; // un toque más corto es un pase automático
        private const float ChargeBarHeight = 14f;
        private static float ShootMinPower => ViewTuning.Current.Controls.ShootMinPower;
        private float _deadZone = ViewTuning.Current.Controls.DeadZones[System.Math.Min(1, ViewTuning.Current.Controls.DeadZones.Length - 1)];

        /// <summary>Elige la zona muerta del joystick (fracción del radio donde no se mueve).</summary>
        /// <param name="fraction">Fracción del radio, entre 0 y 0,5.</param>
        public void SetDeadZone(float fraction)
        {
            _deadZone = Mathf.Clamp(fraction, 0f, 0.5f);
        }
        private static float BigScale => ViewTuning.Current.Controls.BigScale;
        private const int NoPointer = -1;

        // Lugares alrededor de la esquina: el grande de la esquina, a su costado, en diagonal y arriba.
        private const int Corner = 0, Side = 1, Diagonal = 2, Above = 3, NoPlace = -1;
        private const float SwipeDistance = 70f;      // cuánto hay que deslizar el dedo desde un botón para su segunda función
        private const float FlickRearm = 0.5f;        // el gesto de ESPRINT vuelve a estar listo cuando el dedo regresa a esta fracción
        private const float RushHold = 0.12f;         // CAMBIAR apretado este tiempo ya no es cambiar de jugador: sale el arquero
        private const float SlideHold = 0.12f;        // BARRER apretado este tiempo sin deslizar: se barre ya
        private const float HintAside = 36f;
        private const float HintDelay = 0.12f;        // las ayudas aparecen si el dedo se queda: un toque rápido no las muestra
        private const float HintWidth = 250f, HintHeight = 46f, HintGap = 12f, HintIcon = 30f;
        private const float MarkSize = 24f;           // triángulo del aro: es un cuadrado girado, tapado a medias por el interior
        private const int OrderSlots = 4;             // órdenes del DT; debajo van las dos de táctica (más ofensiva y más defensiva)
        private const int OrderRows = OrderSlots + 2, OrderColumns = 2;
        private const float OrderWidth = 330f, OrderHeight = 58f, OrderStep = 66f, OrderButtonGap = 105f;
        private const float TopButtonSize = 84f;
        private const float RingWidth = 5f, RingExtraAlpha = 0.25f, FillExtraAlpha = 0.05f; // el aro se ve más que el fondo oscuro
        private const float LabelWidth = 0.86f, BarHeight = 0.2f, BarWidth = 0.6f; // fracciones del diámetro
        private const int MainFont = 40, SmallFont = 32, TopFont = 28, HintFont = 26;
        private static readonly Color Dark = new Color(0.03f, 0.05f, 0.1f);
        private static readonly Color PassTint = new Color(0.16f, 0.72f, 0.87f), PassFill = new Color(0.02f, 0.17f, 0.24f);
        private static readonly Color ThroughTint = new Color(0.93f, 0.7f, 0.2f), ThroughFill = new Color(0.2f, 0.15f, 0.03f);
        private static readonly Color ShotTint = new Color(0.93f, 0.24f, 0.2f), ShotFill = new Color(0.23f, 0.05f, 0.05f);
        private static readonly Color SprintTint = new Color(0.22f, 0.84f, 0.38f), SprintFill = new Color(0.02f, 0.19f, 0.12f);
        private static readonly Color PressTint = new Color(1f, 0.5f, 0.12f), PressFill = new Color(0.27f, 0.1f, 0.02f);
        private static readonly Color GoTint = new Color(0.35f, 1f, 0.45f), GoFill = new Color(0.05f, 0.42f, 0.16f);
        private static readonly Color StopTint = new Color(0.62f, 0.3f, 0.28f), StopFill = new Color(0.16f, 0.07f, 0.07f);
        private static readonly Color HintColor = new Color(0.02f, 0.04f, 0.09f, 0.82f), HintOn = new Color(0.1f, 0.45f, 0.24f, 0.95f);

        /// <summary>Lo que dice un botón de defensa con su color: nada en especial, «ahora sí» (verde) o «ahora no» (apagado).</summary>
        private enum Cue { None, Go, Stop }

        private sealed class Control
        {
            public UiButton Ui;
            public int PointerId = NoPointer;
            public bool Down;
            public bool JustDown;
            public bool JustUp;
            public float Held;
            public int Place;             // lugar alrededor de la esquina
            public bool Swaps;            // cambia entre ataque y defensa
            public float Size;
            public Image Interior;
            public string Up, Below;      // qué hace al deslizar hacia arriba y hacia abajo (null = nada)
            public string Left, Right;    // y hacia los costados: la comba (null = el botón solo mira arriba y abajo)
            public Image UpMark, DownMark, LeftMark, RightMark;
            public bool Flicked;          // ya salió el gesto hacia arriba de este toque
            public bool WithBall;         // se apoyó el dedo teniendo la pelota
            public Vector2 Start;
            public ShotGesture Trace;
            public float Slide, Aside;    // cuánto se deslizó: para arriba (o abajo) y, si el botón tiene comba, para el costado
            public Color BaseColor, Fill;
            public Cue Cue;
            public string TextKey;        // texto que muestra ahora, si cambia con la situación
        }

        private readonly Canvas _canvas;
        private readonly Control _pass, _shoot, _clear, _through;
        private readonly Control _slide, _press, _switch, _dive, _drop;
        private readonly Control _sprint, _pause, _coach, _effect;
        private readonly ShotGesture _goalTrace = new ShotGesture();
        private static float GoalSwipeHeight => UiKit.CanvasHeight * 0.12f;
        private ShotEffect _shotEffect;
        private float _sweepPower;
        private int _sweepCurve;
        private float _sweepStrength;
        private const int HintUp = 0, HintBelow = 1, HintLeft = 2, HintRight = 3;
        private static readonly int[] HintOrder = { HintBelow, HintRight, HintLeft, HintUp }; // de abajo hacia arriba
        private static readonly float[] HintTurn = { 90f, -90f, 180f, 0f };
        private readonly Image[] _hints = new Image[4];
        private readonly Text[] _hintTexts = new Text[4];
        private Control _hinted;
        private readonly Control[] _orders = new Control[OrderRows];
        private readonly string[] _orderTexts = new string[OrderSlots];
        private bool _ordersOpen;
        private readonly Control[] _controls;
        private readonly GameObject _joystickBase;
        private readonly RectTransform _joystickBaseRect;
        private readonly RectTransform _joystickKnob;

        private int _joystickPointer = NoPointer;
        private Vector2 _joystickOrigin;
        private Vector2 _joystick;
        private bool _rushing;
        private bool _second;         // 2ª marca pedida: sigue mientras PRESIÓN esté apretado, sin sostener el dedo arriba
        private bool _slid;           // la barrida de este toque ya salió
        private float _opacity = 1f;
        private bool _leftHanded;
        private bool _big;
        private bool _enabled = true;
        private PadContext _context = new PadContext { HasBall = true, HasKeeper = true };
        private float _aimSide, _aimHeight = AimRest;   // mira del penal: a lo ancho (−1 izquierda de la pantalla) y de alto (0 a 1)
        private int _aimPointer = NoPointer;
        private const float AimRest = 0.4f, AimOverWall = 0.6f, AimSpeedSide = 1.9f, AimSpeedHeight = 1.5f;
        private bool _justSwapped;
        private float _swapTime = float.NegativeInfinity, _now;
        private bool _keyboardShootWasHeld;
        private bool _keyboardCrossWasHeld;
        private float _keyboardCrossHeld;
        private bool _keyboardPassWasHeld;
        private float _keyboardPassHeld;
        private Image _passBar, _shootBar;
        private float _width = UiKit.Reference.x;
        private int _layoutScreenWidth;
        private Rect _layoutSafeArea;
        private static float PauseMargin => ViewTuning.Current.Controls.PauseMargin;

        /// <summary>Dirección del joystick (longitud hasta 1) con la zona muerta ya aplicada.</summary>
        public Vector2 Stick { get; private set; }

        /// <summary>Se ha pulsado el botón de pausa en este fotograma.</summary>
        public bool PauseDown => _pause.JustDown;

        /// <summary>Borde izquierdo del botón DT y altura de esa fila (unidades del lienzo): lo que vaya al lado se apoya ahí.</summary>
        public Vector2 TopBar { get; private set; }

        /// <summary>Instante (tiempo real) de la última pulsación de una acción, para medir la latencia.</summary>
        public float LastActionTime { get; private set; }

        /// <summary>Crea los controles dentro del lienzo dado.</summary>
        public TouchControls(Canvas canvas)
        {
            _canvas = canvas;
            Transform t = canvas.transform;
            _pass = Make(t, "Pase", "btn.pass", Side, PassTint, PassFill);
            _through = Make(t, "Filtrado", "btn.through", Diagonal, ThroughTint, ThroughFill);
            _shoot = Make(t, "Tiro", "btn.shoot", Above, ShotTint, ShotFill);
            _clear = Make(t, "Despejar", "btn.clear", Above, PassTint, PassFill);

            _press = Make(t, "Presionar", "btn.press", Side, PressTint, PressFill);
            _switch = Make(t, "Cambiar", "btn.switch", Diagonal, Color.white, Dark);
            _slide = Make(t, "Barrer", "btn.slide", Above, ShotTint, ShotFill);
            _drop = Make(t, "AlPie", "btn.drop", Diagonal, SprintTint, SprintFill);
            _dive = Make(t, "Atajar", "btn.dive", Above, SprintTint, SprintFill);

            _sprint = Make(t, "Esprint", "touch.sprint_skill", Corner, SprintTint, SprintFill);
            _pause = Make(t, "Pausa", null, NoPlace, Color.white, Dark);
            _pause.Ui.Label.text = "II";
            _coach = Make(t, "DT", "touch.coach", NoPlace, Color.white, Dark);
            _sprint.Swaps = _pause.Swaps = _coach.Swaps = false;
            _effect = new Control
            {
                Ui = UiKit.Button(t, "EfectoTiro", Vector2.zero, new Vector2(170f, 62f), string.Empty, 24, UiTheme.Button),
                Size = 62f, Place = NoPlace, BaseColor = UiTheme.Button
            };
            _shoot.Trace = new ShotGesture();
            _pass.Trace = new ShotGesture();
            for (int i = 0; i < OrderRows; i++)
            {
                UiButton row = UiKit.Button(t, "OrdenTactil" + i, Vector2.zero, new Vector2(OrderWidth, OrderHeight), string.Empty, 22, UiTheme.Button);
                _orders[i] = new Control { Ui = row, Size = OrderHeight, BaseColor = UiTheme.Button, Place = NoPlace };
            }

            _controls = new[] { _orders[0], _orders[1], _orders[2], _orders[3], _orders[4], _orders[5], _coach,
                _pass, _shoot, _clear, _through, _slide, _press, _switch, _drop, _dive, _sprint, _pause, _effect };
            _passBar = ChargeBar(_pass);
            _shootBar = ChargeBar(_shoot);
            for (int i = 0; i < _hints.Length; i++)
            {
                _hints[i] = UiKit.Panel(t, "Ayuda" + i, Vector2.zero, new Vector2(HintWidth, HintHeight), HintColor);
                Transform hint = _hints[i].transform;
                Chevron(hint, new Vector2(HintIcon, HintHeight * 0.5f), HintIcon, HintTurn[i], Color.white);
                _hintTexts[i] = UiKit.Label(hint, "Texto", new Vector2(HintWidth * 0.5f + HintIcon * 0.5f, HintHeight * 0.5f), new Vector2(HintWidth - HintIcon * 2f, HintHeight), string.Empty, HintFont, Color.white);
                UiKit.FitToBox(_hintTexts[i]);
                _hints[i].gameObject.SetActive(false);
            }


            // El joystick se mueve cada fotograma: va en su propio lienzo para no reconstruir los botones.
            var joystickLayer = new GameObject("CapaJoystick", typeof(RectTransform));
            joystickLayer.transform.SetParent(t, false);
            var layerRect = (RectTransform)joystickLayer.transform;
            layerRect.anchorMin = Vector2.zero;
            layerRect.anchorMax = Vector2.one;
            layerRect.offsetMin = Vector2.zero;
            layerRect.offsetMax = Vector2.zero;
            joystickLayer.AddComponent<Canvas>();
            Image ring = UiKit.Panel(joystickLayer.transform, "JoystickBase", Vector2.zero, new Vector2(JoystickRadius * 2f, JoystickRadius * 2f),
                new Color(1f, 1f, 1f, 0.18f), true);
            _joystickBase = ring.gameObject;
            _joystickBaseRect = (RectTransform)ring.transform;
            Image knob = UiKit.Panel(ring.transform, "Knob", new Vector2(JoystickRadius, JoystickRadius), new Vector2(110f, 110f),
                new Color(1f, 1f, 1f, 0.5f), true);
            _joystickKnob = (RectTransform)knob.transform;
            HideJoystick();
            Layout(false, false);
        }

        /// <summary>Barra amarilla dentro del botón que muestra la carga de potencia mientras se mantiene pulsado.</summary>
        private static Image ChargeBar(Control c)
        {
            return UiKit.Panel(c.Ui.Root.transform, "Carga", new Vector2(c.Size * 0.5f, c.Size * BarHeight),
                new Vector2(0f, ChargeBarHeight), new Color(1f, 0.85f, 0.2f, 0.95f));
        }

        private void ShowCharge(Image bar, Control c, float charge)
        {
            float width = charge > 0f ? c.Size * BarWidth * charge : 0f;
            if (Mathf.Abs(bar.rectTransform.sizeDelta.x - width) > 0.5f)
            {
                bar.rectTransform.sizeDelta = new Vector2(width, ChargeBarHeight);
            }

            if (width > 0f)
            {
                bar.color = ChargeTint;
            }
        }

        private static float SizeOf(int place)
        {
            ControlsTuning tuning = ViewTuning.Current.Controls;
            return place == NoPlace ? TopButtonSize : place == Corner ? tuning.MainButtonSize : tuning.ButtonSize;
        }

        /// <summary>Distancia de un lugar a los dos bordes de la esquina.</summary>
        private static Vector2 OffsetOf(int place)
        {
            ControlsTuning tuning = ViewTuning.Current.Controls;
            return new Vector2(tuning.ButtonFromSide[place], tuning.ButtonFromBottom[place]);
        }

        /// <summary>Botón circular: aro de color con un triángulo por cada dirección en que se puede deslizar, fondo oscuro del mismo tono y el nombre.</summary>
        private static Control Make(Transform parent, string name, string key, int place, Color tint, Color fill)
        {
            float size = SizeOf(place);
            int font = place == Corner ? MainFont : place == NoPlace ? TopFont : SmallFont;
            UiButton button = UiKit.Button(parent, name, Vector2.zero, new Vector2(size, size), key != null ? Locale.Get(key) : string.Empty, font, tint, true);
            Transform root = button.Root.transform;
            var control = new Control { Ui = button, Place = place, Size = size, BaseColor = tint, Fill = fill, Swaps = true };
            if (place != NoPlace)
            {
                control.UpMark = Mark(root, new Vector2(size * 0.5f, size), tint);
                control.DownMark = Mark(root, new Vector2(size * 0.5f, 0f), tint);
                control.LeftMark = Mark(root, new Vector2(0f, size * 0.5f), tint);
                control.RightMark = Mark(root, new Vector2(size, size * 0.5f), tint);
            }

            control.Interior = UiKit.Panel(root, "Interior", new Vector2(size * 0.5f, size * 0.5f), new Vector2(size - RingWidth * 2f, size - RingWidth * 2f), fill, true);
            button.Label.transform.SetAsLastSibling(); // el texto, por encima del interior
            return control;
        }

        private static Image Mark(Transform root, Vector2 at, Color tint)
        {
            Image mark = UiKit.Panel(root, "Marca", at, new Vector2(MarkSize, MarkSize), tint);
            mark.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            return mark;
        }

        /// <summary>Cambia lo que hace un botón al deslizar hacia arriba y hacia abajo; los triángulos del aro lo muestran.</summary>
        private static void SetSwipes(Control c, string up, string below, string left = null, string right = null)
        {
            c.Up = up;
            c.Below = below;
            c.Left = left;
            c.Right = right;
            c.UpMark.gameObject.SetActive(up != null);
            c.DownMark.gameObject.SetActive(below != null);
            c.LeftMark.gameObject.SetActive(left != null);
            c.RightMark.gameObject.SetActive(right != null);
        }

        /// <summary>Comba que saldría si se soltara el botón ahora: 1 hacia la izquierda del que patea, −1 hacia su derecha.</summary>
        private static int CurveOf(Control c, out float strength)
        {
            strength = 0f;
            if (c.Left == null) return 0;
            if (c.Trace != null && c.Trace.TryCurve(out int arc, out strength)) return arc;
            if (Mathf.Abs(c.Aside) <= SwipeDistance) return 0;
            strength = Mathf.Lerp(0.46f, 1f, Mathf.InverseLerp(SwipeDistance, SwipeDistance * 2.1f, Mathf.Abs(c.Aside)));
            return c.Aside < 0f ? 1 : -1;
        }

        private static int CurveOf(Control c) => CurveOf(c, out _);

        /// <summary>Potencia, dirección y efecto que tomaría un tiro libre si se soltara el dedo.</summary>
        public MatchInput KickPreview()
        {
            float charge = ShootCharge;
            int curve = _shoot.Down ? CurveOf(_shoot, out _) : _keyboardCurve;
            float strength = 0f;
            if (_shoot.Down) CurveOf(_shoot, out strength);
            if (_aimPointer != NoPointer && _context.Penalty == PenaltyRole.FreeKick && _goalTrace.Direction.y > GoalSwipeHeight)
            {
                charge = Mathf.Clamp01(_goalTrace.Direction.magnitude / 460f);
                curve = _goalTrace.TryCurve(out int traced, out strength) ? traced : 0;
            }
            return new MatchInput { HasAim = true, AimSide = _aimSide, AimHeight = _aimHeight, Shoot = charge > 0f,
                ShootPower = charge > 0f ? ShotPower(charge) : 0f, Curve = curve, CurveStrength = strength, Effect = _shotEffect };
        }

        /// <summary>PASE está apretado: en un tiro libre con mira, el joystick apunta el pase y no mueve la mira.</summary>
        public bool Passing => _pass.Down || _keyboardPassHeld > 0f || _keyboardCrossHeld > 0f;

        private static string SwipeText(Control c, int hint) => hint == HintUp ? c.Up : hint == HintBelow ? c.Below : hint == HintLeft ? c.Left : c.Right;

        private static bool SwipeOn(Control c, int hint) => hint == HintUp ? c.Slide > SwipeDistance : hint == HintBelow ? c.Slide < -SwipeDistance
            : CurveOf(c) == (hint == HintLeft ? 1 : -1);

        /// <summary>Ubica un botón redondo y lo agranda entero (aro y nombre).</summary>
        private static void Put(Control c, Vector2 center, float scale)
        {
            c.Ui.Place(center, new Vector2(c.Size, c.Size));
            c.Ui.Size = new Vector2(c.Size, c.Size) * scale; // la zona de toque crece con el botón
            c.Ui.Root.transform.localScale = new Vector3(scale, scale, 1f);
            RectTransform label = c.Ui.Label.rectTransform;
            label.anchoredPosition = new Vector2(c.Size * 0.5f, c.Size * 0.5f);
            label.sizeDelta = new Vector2(c.Size * LabelWidth, c.Size * 0.6f);
        }

        /// <summary>Flecha en ángulo hecha con dos trazos: sin texturas ni letras especiales.</summary>
        private static void Chevron(Transform root, Vector2 c, float s, float degrees, Color ink)
        {
            Vector2 side = Quaternion.Euler(0f, 0f, degrees) * new Vector3(0f, s * 0.2f, 0f);
            Bar(root, c + side, new Vector2(s * 0.7f, s * 0.18f), degrees - 45f, ink);
            Bar(root, c - side, new Vector2(s * 0.7f, s * 0.18f), degrees + 45f, ink);
        }

        private static void Bar(Transform root, Vector2 c, Vector2 size, float degrees, Color ink)
        {
            Image bar = UiKit.Panel(root, "Trazo", c, size, ink);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        private void HideHints()
        {
            _hinted = null;
            for (int i = 0; i < _hints.Length; i++)
            {
                _hints[i].gameObject.SetActive(false);
            }
        }

        /// <summary>Con el dedo apoyado en un botón muestra, arriba de él, qué hace deslizar hacia cada lado, y marca en verde lo que saldría al soltar.</summary>
        private void ShowHints()
        {
            Control now = null;
            for (int i = 0; i < _controls.Length && now == null; i++)
            {
                Control c = _controls[i];
                now = c.Down && c.Held >= HintDelay && (c.Up != null || c.Below != null || c.Left != null) ? c : null;
            }

            if (now != _hinted)
            {
                HideHints();
                _hinted = now;
                float y = now != null ? now.Ui.Center.y + now.Ui.Size.y * 0.5f + MarkSize + HintHeight * 0.5f : 0f;
                // Las de PASE y PRESIÓN van hacia el centro de la cancha: justo arriba taparían el botón de la diagonal.
                float x = now == null ? 0f : now.Ui.Center.x + (now.Place == Side ? (_leftHanded ? 1f : -1f) * (HintWidth * 0.5f + HintAside) : 0f);
                for (int n = 0; now != null && n < HintOrder.Length; n++)
                {
                    int i = HintOrder[n];
                    string text = SwipeText(now, i);
                    if (text == null)
                    {
                        continue;
                    }

                    float edge = HintWidth * 0.5f + HintGap;
                    _hints[i].rectTransform.anchoredPosition = new Vector2(Mathf.Clamp(x, edge, _width - edge), y);
                    _hintTexts[i].text = text;
                    _hints[i].gameObject.SetActive(true);
                    y += HintHeight + HintGap;
                }
            }

            if (now != null)
            {
                for (int i = 0; i < _hints.Length; i++)
                {
                    _hints[i].color = SwipeOn(now, i) ? HintOn : HintColor;
                }
            }
        }

        /// <summary>Coloca los botones según las preferencias.</summary>
        /// <param name="leftHanded">Invierte los lados (joystick a la derecha y botones a la izquierda).</param>
        /// <param name="big">Botones más grandes.</param>
        public void Layout(bool leftHanded, bool big)
        {
            RefreshTexts();
            _leftHanded = leftHanded;
            _big = big;
            _width = UiKit.CanvasWidth;
            _layoutScreenWidth = Screen.width;
            _layoutSafeArea = Screen.safeArea;
            // Zona segura: la muesca o la cámara frontal no deben tapar ningún botón.
            float safeLeft = UiKit.SafeLeft, safeRight = UiKit.SafeRight, safeBottom = UiKit.SafeBottom;
            // Pausa y DT, siempre arriba a la derecha (a la izquierda está el marcador); las órdenes, debajo en dos columnas.
            float pauseX = _width - safeRight - PauseMargin, topY = UiKit.CanvasHeight - UiKit.SafeTop - PauseMargin;
            Put(_pause, new Vector2(pauseX, topY), 1f);
            Put(_coach, new Vector2(pauseX - OrderButtonGap, topY), 1f);
            TopBar = new Vector2(pauseX - OrderButtonGap - TopButtonSize * 0.5f, topY);
            _effect.Ui.Place(new Vector2(leftHanded ? safeLeft + 330f : _width - safeRight - 330f,
                safeBottom + (big ? 610f : 565f)), new Vector2(170f, 62f));
            for (int i = 0; i < OrderRows; i++)
            {
                float fromRight = (OrderColumns - 1 - i % OrderColumns) * (OrderWidth + OrderStep - OrderHeight) + (OrderWidth - TopButtonSize) * 0.5f;
                _orders[i].Ui.Place(new Vector2(pauseX - fromRight, topY - OrderButtonGap - i / OrderColumns * OrderStep), new Vector2(OrderWidth, OrderHeight));
            }

            float scale = big ? BigScale : 1f;
            for (int i = 0; i < _controls.Length; i++)
            {
                Control c = _controls[i];
                if (c.Place == NoPlace)
                {
                    continue; // tienen su propio lugar, arriba
                }

                Vector2 offset = OffsetOf(c.Place) * scale;
                Put(c, new Vector2(leftHanded ? safeLeft + offset.x : _width - safeRight - offset.x, safeBottom + offset.y), scale);
            }

            if (_joystickPointer == NoPointer)
            {
                HideJoystick(); // el joystick fijo se recoloca (zurdos o cambio de pantalla)
            }

            ApplyVisibility();
        }

        /// <summary>Indica la situación para mostrar los botones que corresponden.</summary>
        /// <param name="now">Lo que pasa en la cancha.</param>
        public void SetContext(PadContext now)
        {
            now.Clearing &= !now.HasBall && now.Penalty == PenaltyRole.None;
            now.InHands &= now.HasBall;
            now.CanRush &= !now.HasBall && !now.Clearing;
            if (now.Clearing && !_context.Clearing && (_press.Down || _slide.Down))
            {
                now.Clearing = false; // el dedo está en un botón de defensa: no se lo cambia en la mano
            }

            if (now.Same(_context))
            {
                return;
            }

            _justSwapped |= now.HasBall != _context.HasBall || now.Clearing != _context.Clearing || now.InHands != _context.InHands;
            if (now.Penalty != _context.Penalty && now.Penalty != PenaltyRole.Watch && now.Penalty != PenaltyRole.Strike)
            {
                _aimSide = 0f;
                _aimHeight = now.Penalty == PenaltyRole.FreeKick ? AimOverWall : AimRest;
                _aimPointer = NoPointer;
                _shoot.Held = 0f;
            }

            _context = now;
            ApplyVisibility();
        }

        private bool Aiming => _context.Penalty == PenaltyRole.Take || _context.Penalty == PenaltyRole.Save || _context.Penalty == PenaltyRole.FreeKick;

        /// <summary>PASE hacia arriba es un pase por alto y no un centro: en campo propio o sacándola del área.</summary>
        private bool HighPass => _context.OwnHalf || _context.Clearing;

        /// <summary>Convierte un punto del lienzo en una mira sobre el arco del penal (lo da la vista); falso si no cae en el arco.</summary>
        public delegate bool GoalPicker(Vector2 canvasPoint, bool anywhere, out float side, out float height);

        /// <summary>Quién traduce los toques sobre el arco en los penales.</summary>
        public GoalPicker PickGoal { get; set; }

        /// <summary>En el tiro libre con mira, hacia dónde mira la cámara (X y Z del campo).</summary>
        public Vector2 KickLine { get; set; } = Vector2.right;

        /// <summary>Mira del penal, a lo ancho del arco: −1 el palo de la izquierda de la pantalla, 1 el de la derecha.</summary>
        public float AimSide => _aimSide;

        /// <summary>Altura de la mira del penal: 0 al ras, 1 debajo del travesaño.</summary>
        public float AimHeight => _aimHeight;

        private void ApplyVisibility()
        {
            bool open = _enabled && _context.Penalty == PenaltyRole.None;
            bool attack = open && _context.HasBall;
            bool defense = open && !_context.HasBall;
            bool freeKick = _enabled && _context.Penalty == PenaltyRole.FreeKick, strike = _enabled && _context.Penalty == PenaltyRole.Strike;
            _pass.Ui.SetVisible(attack || freeKick || (defense && _context.Clearing));
            _through.Ui.SetVisible(attack && !_context.InHands);
            _drop.Ui.SetVisible(attack && _context.InHands);
            _shoot.Ui.SetVisible((attack && !_context.OwnHalf) || (_enabled && _context.Penalty == PenaltyRole.Take) || freeKick || strike);
            _dive.Ui.SetVisible(_enabled && _context.Penalty == PenaltyRole.Save);
            _clear.Ui.SetVisible((attack && _context.OwnHalf) || (defense && _context.Clearing));
            _press.Ui.SetVisible(defense && !_context.Clearing);
            _switch.Ui.SetVisible(defense);
            _slide.Ui.SetVisible(defense && !_context.Clearing);
            _sprint.Ui.SetVisible(open);
            _effect.Ui.SetVisible((_shoot.Ui.Root.activeSelf && !strike && !_context.Header && _context.Penalty != PenaltyRole.Take) || (_enabled && _context.CornerKick));
            RefreshEffect();
            string inside = Locale.Get("touch.inside"), outside = Locale.Get("touch.outside");
            string left = _context.LeftFooted ? outside : inside, right = _context.LeftFooted ? inside : outside;
            bool still = _context.DeadBall, curvedCross = still && !HighPass && !freeKick;
            SetSwipes(_pass, Locale.Get(HighPass ? "touch.high" : "btn.cross"), _context.Clearing || _context.InHands || still || freeKick ? null : Locale.Get("touch.onetwo"),
                curvedCross ? left : null, curvedCross ? right : null);
            SetSwipes(_through, Locale.Get("touch.high"), Locale.Get("touch.call"));
            bool spot = _context.Penalty == PenaltyRole.Take || strike, plain = spot || freeKick || still, curved = !spot && !_context.Header;
            SetSwipes(_shoot, plain ? null : Locale.Get("touch.chip"), plain ? null : Locale.Get("touch.placed"), curved ? left : null, curved ? right : null);
            SetSwipes(_dive, null, null);
            SetSwipes(_drop, null, null);
            SetSwipes(_clear, null, null, still ? left : null, still ? right : null);
            SetSwipes(_press, Locale.Get("btn.second"), null);
            SetSwipes(_switch, _context.HasKeeper && !_context.KeeperLocked ? Locale.Get("btn.keeper") : null, _context.CanRush ? Locale.Get("touch.rush") : null);
            SetSwipes(_slide, Locale.Get("touch.charge"), null);
            // Con la pelota en las manos del arquero, ESPRINT solo corre: ni regate ni cubrirla.
            SetSwipes(_sprint, _context.HasBall && !_context.InHands ? Locale.Get("touch.skill") : null, _context.InHands ? null : Locale.Get(_context.HasBall ? "touch.shield" : "touch.contain"));
            _sprint.Ui.Label.text = Locale.Get(_context.InHands ? "btn.sprint" : _context.HasBall ? "touch.sprint_skill" : "touch.sprint_contain");
            _switch.Ui.Label.text = Locale.Get(_context.KeeperLocked ? "btn.outfield" : _context.CanRush ? "touch.switch_rush" : "btn.switch");
            SetCue(_shoot, strike || _context.HeaderReady ? Cue.Go : Cue.None, strike ? "touch.strike" : _context.Header ? "touch.header" : "btn.shoot");
            HideHints();
            _coach.Ui.SetVisible(_enabled);
            for (int i = 0; i < OrderRows; i++)
            {
                _orders[i].Ui.SetVisible(_enabled && _ordersOpen);
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                if (!_controls[i].Ui.Root.activeSelf)
                {
                    Release(_controls[i]);
                }
            }
        }

        private static float FixedJoystickMargin => ViewTuning.Current.Controls.FixedJoystickMargin;
        private const float FixedCatchFactor = 1.8f;
        private bool _fixedJoystick;

        private Vector2 FixedCenter => new Vector2(_leftHanded ? _width - UiKit.SafeRight - FixedJoystickMargin : UiKit.SafeLeft + FixedJoystickMargin,
            UiKit.SafeBottom + FixedJoystickMargin);

        /// <summary>Estilo de los controles: opacidad de los botones y joystick fijo o flotante.</summary>
        /// <param name="opacity">Opacidad de 0 a 1.</param>
        /// <param name="fixedJoystick">Joystick fijo (siempre visible en la esquina) en lugar de flotante.</param>
        public void SetStyle(float opacity, bool fixedJoystick)
        {
            _fixedJoystick = fixedJoystick;
            _opacity = opacity;
            for (int i = 0; i < _controls.Length; i++)
            {
                Paint(_controls[i]);
            }

            HideJoystick();
        }

        private void Paint(Control c)
        {
            Color ring = c.Cue == Cue.Go ? GoTint : c.Cue == Cue.Stop ? StopTint : c.BaseColor;
            ring.a = c.Cue == Cue.Go ? 1f : Mathf.Min(1f, _opacity + RingExtraAlpha);
            c.Ui.Background.color = ring;
            if (c.Interior != null)
            {
                Color inside = c.Cue == Cue.Go ? GoFill : c.Cue == Cue.Stop ? StopFill : c.Fill;
                inside.a = c.Cue == Cue.Go ? 1f : Mathf.Min(1f, _opacity + FillExtraAlpha);
                c.Interior.color = inside;
            }

            if (c.UpMark != null)
            {
                c.UpMark.color = c.DownMark.color = c.LeftMark.color = c.RightMark.color = ring;
            }
        }

        /// <summary>
        /// Los botones de defensa dicen qué conviene en este momento: PRESIÓN pasa a ¡QUITAR! en verde cuando el rival está al alcance, BARRER se ilumina si llega de frente o de
        /// costado y se apaga (FALTA) si va por la espalda, y CAMBIAR se ilumina cuando otro compañero está bastante más cerca.
        /// </summary>
        /// <param name="now">Situación (<see cref="MatchEngine.DefenceOf"/>).</param>
        public void SetDefence(DefenceState now)
        {
            bool second = now.SecondIndex >= 0;
            SetCue(_press, now.CanTackle || second ? Cue.Go : Cue.None, now.CanTackle ? "touch.steal" : second ? "btn.second" : "btn.press");
            SetCue(_slide, now.CanSlide ? Cue.Go : now.Behind ? Cue.Stop : Cue.None, now.Behind ? "touch.slide_foul" : "btn.slide");
            SetCue(_switch, now.BetterSwitch ? Cue.Go : Cue.None, null);
        }

        private void SetCue(Control c, Cue cue, string key)
        {
            if (key != null && c.TextKey != key)
            {
                c.TextKey = key;
                c.Ui.Label.text = Locale.Get(key);
            }

            if (c.Cue != cue)
            {
                c.Cue = cue;
                Paint(c);
            }
        }

        /// <summary>Joystick en reposo: el flotante desaparece; el fijo queda visible en su lugar con la palanca centrada.</summary>
        private void HideJoystick()
        {
            bool showFixed = _fixedJoystick && _enabled;
            if (_joystickBase.activeSelf != showFixed)
            {
                _joystickBase.SetActive(showFixed);
            }

            if (showFixed)
            {
                _joystickBaseRect.anchoredPosition = FixedCenter;
                _joystickKnob.anchoredPosition = new Vector2(JoystickRadius, JoystickRadius);
            }
        }

        /// <summary>Orden del DT tocada en este fotograma: 0 ninguna, 1 a 4 el número de la orden (igual que la cruceta del mando).</summary>
        public int OrderSlot { get; private set; }

        /// <summary>Nombres de las cuatro órdenes elegidas en Ajustes (vacío: la casilla no tiene orden).</summary>
        /// <param name="slot">Casilla, de 0 a 3.</param>
        /// <param name="text">Texto ya traducido.</param>
        public void SetOrder(int slot, string text)
        {
            _orderTexts[slot] = text;
            _orders[slot].Ui.Label.text = text;
        }

        private void RefreshTexts()
        {
            _press.TextKey = _slide.TextKey = _shoot.TextKey = null;
            _orders[OrderSlots].Ui.Label.text = Locale.Get("key.action." + (int)GameAction.TacticUp);
            _orders[OrderSlots + 1].Ui.Label.text = Locale.Get("key.action." + (int)GameAction.TacticDown);
        }

        // Abre o cierra la lista del DT y devuelve el paso de táctica pedido (+1 más ofensiva, −1 más defensiva).
        private int ReadCoach()
        {
            OrderSlot = 0;
            int step = 0;
            for (int i = 0; i < OrderRows; i++)
            {
                if (!_orders[i].JustDown)
                {
                    continue;
                }

                if (i < OrderSlots)
                {
                    OrderSlot = i + 1;
                }
                else
                {
                    step = i == OrderSlots ? 1 : -1;
                }

                _ordersOpen = false;
                ApplyVisibility();
            }

            if (_coach.JustDown)
            {
                _ordersOpen = !_ordersOpen;
                ApplyVisibility();
            }

            return step;
        }

        // Si el botón no ofrece nada para ese lado, el dedo que se corrió al soltar es un toque común: no se pierde la jugada.
        private static bool SlidUp(Control c) => c.JustUp && c.Up != null && c.Slide > SwipeDistance;

        private static bool SlidDown(Control c) => c.JustUp && c.Below != null && c.Slide < -SwipeDistance;

        /// <summary>Muestra u oculta todos los controles (por ejemplo durante la pausa).</summary>
        public void SetActive(bool active)
        {
            _ordersOpen = false;
            _enabled = active;
            ApplyVisibility();
            _pause.Ui.SetVisible(active);
            HideJoystick();
            _joystickPointer = _aimPointer = NoPointer;
            _joystick = Vector2.zero;
        }

        /// <summary>Deja visible solo el botón de pausa (por ejemplo en el partido de medición, que juega solo).</summary>
        public void ShowPauseOnly()
        {
            SetActive(false);
            _pause.Ui.SetVisible(true);
        }

        private static void Release(Control c)
        {
            c.PointerId = NoPointer;
            c.Down = false;
            c.Held = 0f;
            c.Slide = c.Aside = 0f;
        }

        private bool OnJoystickSide(Vector2 canvasPoint)
        {
            float half = _width * 0.5f;
            return _leftHanded ? canvasPoint.x > half : canvasPoint.x < half;
        }

        /// <summary>Procesa los punteros del fotograma y devuelve la entrada para el motor.</summary>
        public MatchInput Read(PointerInput pointers, float realTime)
        {
            _now = realTime;
            FreeTap = _struck = false;
            _sweepPower = _sweepStrength = 0f;
            _sweepCurve = 0;
            if (_justSwapped)
            {
                _justSwapped = false;
                _swapTime = realTime;
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                _controls[i].JustDown = false;
                _controls[i].JustUp = false;
            }

            if (Screen.width != _layoutScreenWidth || Screen.safeArea != _layoutSafeArea)
            {
                Layout(_leftHanded, _big); // cambió la pantalla (giro o ventana)
            }

            ReleaseVanishedPointers(pointers);
            for (int i = 0; i < pointers.Count; i++)
            {
                PointerState p = pointers.Pointers[i];
                Vector2 canvasPoint = UiKit.ToCanvas(p.Position);
                switch (p.Phase)
                {
                    case PointerPhase.Began:
                        OnBegan(p.Id, canvasPoint);
                        break;
                    case PointerPhase.Held:
                        OnHeld(p.Id, canvasPoint);
                        break;
                    default:
                        OnEnded(p.Id, canvasPoint);
                        break;
                }
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                if (_controls[i].Down)
                {
                    _controls[i].Held += Time.unscaledDeltaTime;
                }
            }

            return Compose(pointers.Keyboard, realTime);
        }

        /// <summary>
        /// Suelta los botones y el joystick cuyo dedo ya no existe (Android puede no avisar del final de un toque si una
        /// notificación o salir de la aplicación se lo lleva). Sin esto, el esprint quedaría pulsado para siempre.
        /// </summary>
        private void ReleaseVanishedPointers(PointerInput pointers)
        {
            if (_joystickPointer != NoPointer && !HasPointer(pointers, _joystickPointer))
            {
                _joystickPointer = NoPointer;
                _joystick = Vector2.zero;
                HideJoystick();
            }

            if (_aimPointer != NoPointer && !HasPointer(pointers, _aimPointer))
            {
                _aimPointer = NoPointer;
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                Control c = _controls[i];
                if (c.PointerId != NoPointer && !HasPointer(pointers, c.PointerId))
                {
                    c.PointerId = NoPointer;
                    c.Down = false;
                    c.JustUp = c == _shoot; // un tiro cargado se suelta; el resto simplemente se libera
                }
            }
        }

        private static bool HasPointer(PointerInput pointers, int id)
        {
            for (int i = 0; i < pointers.Count; i++)
            {
                if (pointers.Pointers[i].Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Suelta todo (al pausar o salir de la aplicación).</summary>
        public void ReleaseAll()
        {
            for (int i = 0; i < _controls.Length; i++)
            {
                Release(_controls[i]);
            }

            _joystickPointer = NoPointer;
            _joystick = Vector2.zero;
            HideJoystick();
        }

        /// <summary>El toque cae en el botón; en los redondos, también un poco afuera del borde.</summary>
        private static bool Hits(Control c, Vector2 point)
        {
            if (!c.Ui.Circle || !c.Ui.Root.activeSelf)
            {
                return c.Ui.Contains(point);
            }

            float reach = c.Ui.Size.x * 0.5f + ViewTuning.Current.Controls.TouchMargin;
            return (point - c.Ui.Center).sqrMagnitude <= reach * reach;
        }

        private bool _struck;
        private int _keyboardCurve;

        private void OnBegan(int id, Vector2 canvasPoint)
        {
            if (_enabled && _context.Penalty == PenaltyRole.Strike && !_pause.Ui.Contains(canvasPoint))
            {
                _struck = true; // con la aguja en marcha, toda la pantalla es el botón
                return;
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                Control c = _controls[i];
                if (c.PointerId == NoPointer && Hits(c, canvasPoint))
                {
                    if (c.Swaps && _now - _swapTime < ViewTuning.Current.Controls.SwapGuardSeconds)
                    {
                        return; // el dedo iba para el botón que acaba de cambiar: que un CAMBIAR no salga como FILTRADO
                    }

                    c.PointerId = id;
                    c.Down = true;
                    c.JustDown = true;
                    c.Held = 0f;
                    c.Start = canvasPoint;
                    if ((c == _shoot && _context.Penalty == PenaltyRole.FreeKick) || (_context.CornerKick && (c == _shoot || c == _pass)))
                        c.Trace?.Start(canvasPoint);
                    else if (c.Trace != null)
                        c.Trace.Clear();
                    c.Slide = c.Aside = 0f;
                    c.Flicked = false;
                    c.WithBall = _context.HasBall;
                    return;
                }
            }

            bool drawing = _context.Penalty == PenaltyRole.FreeKick && Mathf.Abs(canvasPoint.x - _width * 0.5f) < _width * 0.20f && canvasPoint.y >= UiKit.CanvasHeight * 0.28f;
            if (Aiming && _enabled && _aimPointer == NoPointer && PickGoal != null)
            {
                bool projected = PickGoal(canvasPoint, drawing, out float side, out float height);
                if (drawing || projected)
                {
                    _aimPointer = id;
                    _goalTrace.Start(canvasPoint);
                    if (projected)
                    {
                        _aimSide = side;
                        _aimHeight = height;
                        _goalTouched = true;
                    }

                    return;
                }
            }

            if (_joystickPointer == NoPointer && _fixedJoystick && _enabled)
            {
                // Joystick fijo: solo responde si el dedo apoya sobre él (o muy cerca); su centro no se mueve.
                if ((canvasPoint - FixedCenter).magnitude <= JoystickRadius * FixedCatchFactor)
                {
                    _joystickPointer = id;
                    _joystickOrigin = FixedCenter;
                    _joystick = Vector2.zero;
                    OnHeld(id, canvasPoint);
                }
                else
                {
                    FreeTap = true;
                }

                return;
            }

            if (_joystickPointer == NoPointer && _enabled && OnJoystickSide(canvasPoint))
            {
                _joystickPointer = id;
                _joystickOrigin = canvasPoint;
                _joystick = Vector2.zero;
                _joystickBase.SetActive(true);
                _joystickBaseRect.anchoredPosition = canvasPoint;
                _joystickKnob.anchoredPosition = new Vector2(JoystickRadius, JoystickRadius);
                return;
            }

            FreeTap = true;
        }

        /// <summary>En este cuadro se tocó una parte libre de la pantalla: ni un botón ni el joystick.</summary>
        public bool FreeTap { get; private set; }

        private bool _goalTouched;

        private void OnHeld(int id, Vector2 canvasPoint)
        {
            if (id == _aimPointer)
            {
                if (_context.Penalty == PenaltyRole.FreeKick) _goalTrace.Add(canvasPoint);
                if (PickGoal != null && PickGoal(canvasPoint, true, out float side, out float height))
                {
                    _aimSide = side;
                    _aimHeight = height;
                }

                return;
            }

            if (id != _joystickPointer)
            {
                for (int i = 0; i < _controls.Length; i++)
                {
                    if (_controls[i].PointerId == id)
                    {
                        _controls[i].Trace?.Add(canvasPoint);
                        Vector2 slide = canvasPoint - _controls[i].Start;
                        bool aside = _controls[i].Left != null && Mathf.Abs(slide.x) > Mathf.Abs(slide.y);
                        _controls[i].Slide = aside ? 0f : slide.y;
                        _controls[i].Aside = aside ? slide.x : 0f;
                    }
                }

                return;
            }

            Vector2 offset = canvasPoint - _joystickOrigin;
            if (_fixedJoystick && offset.magnitude > JoystickRadius)
            {
                offset = offset.normalized * JoystickRadius; // el fijo no sigue al dedo
            }
            else if (offset.magnitude > JoystickRadius)
            {
                // El joystick flotante sigue al dedo cuando se sale del círculo.
                _joystickOrigin = canvasPoint - offset.normalized * JoystickRadius;
                _joystickBaseRect.anchoredPosition = _joystickOrigin;
                offset = canvasPoint - _joystickOrigin;
            }

            _joystick = offset / JoystickRadius;
            _joystickKnob.anchoredPosition = new Vector2(JoystickRadius, JoystickRadius) + offset;
        }

        private void OnEnded(int id, Vector2 point)
        {
            if (id == _aimPointer)
            {
                OnHeld(id, point);
                Vector2 direction = _goalTrace.Direction;
                if (_context.Penalty == PenaltyRole.FreeKick && direction.y > GoalSwipeHeight)
                {
                    if (PickGoal != null && PickGoal(point, true, out float side, out float height))
                    {
                        _aimSide = side;
                        _aimHeight = height;
                    }
                    else
                    {
                        _aimSide = Mathf.Clamp(_aimSide + direction.x / 180f, -1f, 1f);
                    }

                    _sweepPower = ShotPower(Mathf.Clamp01(direction.magnitude / 460f));
                    _goalTrace.TryCurve(out _sweepCurve, out _sweepStrength);
                }

                _aimPointer = NoPointer;
                return;
            }

            if (id == _joystickPointer)
            {
                _joystickPointer = NoPointer;
                _joystick = Vector2.zero;
                HideJoystick();
                return;
            }

            for (int i = 0; i < _controls.Length; i++)
            {
                Control c = _controls[i];
                if (c.PointerId == id)
                {
                    OnHeld(id, point);
                    c.PointerId = NoPointer;
                    c.Down = false;
                    c.JustUp = true;
                }
            }
        }

        private bool _ignoreHeldUntilRelease;

        /// <summary>
        /// Ignora los botones de acción del teclado o mando que ya estén apretados hasta que se suelten. Se llama al volver al juego desde un menú
        /// (JUGAR, REANUDAR): el ✕ que tocó el botón no debe convertirse en un pase o un saque al soltarlo.
        /// </summary>
        public void IgnoreHeldButtons()
        {
            _ignoreHeldUntilRelease = true;
            _keyboardPassWasHeld = _keyboardShootWasHeld = _keyboardCrossWasHeld = false;
            _keyboardPassHeld = 0f;
        }

        private MatchInput Compose(KeyboardState kb, float realTime)
        {
            if (_ignoreHeldUntilRelease)
            {
                if (kb.PassHeld || kb.ShootHeld || kb.CrossHeld)
                {
                    kb.PassHeld = kb.ShootHeld = kb.CrossHeld = false;
                    kb.PassDown = kb.CrossDown = false;
                }
                else
                {
                    _ignoreHeldUntilRelease = false;
                }
            }

            Vector2 stick = _joystick.sqrMagnitude > 1f ? _joystick.normalized : _joystick;
            if (stick.magnitude < _deadZone)
            {
                stick = Vector2.zero;
            }

            if (kb.Move.sqrMagnitude > 0f)
            {
                stick = kb.Move.normalized;
            }

            Stick = stick;
            if (_effect.JustUp && _effect.Ui.Root.activeSelf)
            {
                _shotEffect = (ShotEffect)(((int)_shotEffect + 1) % 4);
                RefreshEffect();
            }
            int tacticStep = ReadCoach();
            ShowHints();
            bool below = _sprint.Down && _sprint.Slide < -SwipeDistance, flick = false;
            if (_sprint.Down && !_sprint.Flicked && _sprint.Slide > SwipeDistance)
            {
                _sprint.Flicked = flick = true; // el regate sale en el momento, sin levantar el dedo del esprint
            }
            else if (_sprint.Flicked && _sprint.Slide < SwipeDistance * FlickRearm)
            {
                _sprint.Flicked = false;
            }

            // CAMBIAR mantenido (o deslizado hacia abajo) hace salir al arquero mientras siga el dedo; al soltarlo no cambia de jugador.
            bool rushing = _switch.Slide < -SwipeDistance || (_switch.Held >= RushHold && _switch.Slide <= SwipeDistance);
            bool rush = _switch.Down && _context.CanRush && rushing, rushed = _switch.JustUp && _rushing;
            _rushing = rush || (_rushing && _switch.Down);
            _second = _press.Down && _press.Slide >= -SwipeDistance && (_second || _press.Slide > SwipeDistance);
            // BARRER sale apenas se ve que el dedo no va a deslizarse (el choque): esperar a que se levante la hacía llegar tarde.
            bool wasSlid = _slid, slide = !_slid && !SlidUp(_slide) && (_slide.JustUp || (_slide.Down && _slide.Held >= SlideHold && _slide.Slide < SwipeDistance * FlickRearm));
            _slid = (_slid || slide) && _slide.Down;
            bool tap = _sprint.JustUp && _sprint.WithBall && _sprint.Held < PassTapSeconds && Mathf.Abs(_sprint.Slide) < SwipeDistance;
            var input = new MatchInput
            {
                Move = new Vec2(stick.x, stick.y),
                Sprint = (_sprint.Down && !below) || kb.Sprint,
                // El pase, el filtrado y el centro salen al soltar: un toque corto es automático y deslizar el dedo cambia la jugada.
                Pass = false,
                Through = (_through.JustUp && !SlidDown(_through)) || (!_context.InHands && kb.ThroughDown),
                Cross = false,
                Clear = (_clear.Left != null ? _clear.JustUp : _clear.JustDown) || kb.ClearDown, // con la pelota quieta sale al soltar: así se puede elegir la comba
                Slide = slide || kb.SlideDown,
                Press = _press.Down || kb.PressHeld,
                SecondPress = _second || kb.SecondPressHeld,
                Drop = _drop.JustDown || (_context.InHands && kb.ThroughDown),
                Rush = rush || kb.RushHeld,
                Switch = (_switch.JustUp && !rushed && !_context.KeeperLocked && (!SlidUp(_switch) || !_context.HasKeeper)) || kb.SwitchDown,
                Keeper = (_switch.JustUp && (_context.KeeperLocked || (SlidUp(_switch) && _context.HasKeeper))) || kb.KeeperDown,
                Lob = kb.LobHeld || (SlidUp(_pass) && HighPass) || SlidUp(_through) || SlidUp(_shoot),
                Finesse = kb.FinesseHeld || SlidDown(_shoot),
                Skill = (_context.HasBall && (flick || tap)) || kb.SkillDown,
                Contain = (below && !_context.HasBall) || kb.ContainHeld,
                Shield = (below && _context.HasBall) || kb.ShieldHeld,
                Charge = (!wasSlid && SlidUp(_slide)) || kb.ChargeDown,
                Call = SlidDown(_through) || kb.CallDown,
                OneTwo = SlidDown(_pass) || kb.OneTwoDown,
                ShootHeld = _shoot.Down || kb.ShootHeld, // con el dedo todavía apretado también cabecea o volea
                PassHeld = _pass.Down || kb.PassHeld,
                TacticStep = tacticStep + (kb.TacticUpPressed ? 1 : 0) - (kb.TacticDownPressed ? 1 : 0)
            };

            // Tiro: se carga mientras se mantiene pulsado y se dispara al soltar.
            bool keyboardHeld = kb.ShootHeld;
            if (keyboardHeld)
            {
                _shoot.Held += Time.unscaledDeltaTime;
            }

            if (_shoot.JustUp || (_keyboardShootWasHeld && !keyboardHeld))
            {
                input.Shoot = true;
                input.ShootPower = Mathf.Lerp(ShootMinPower, 1f, Mathf.Clamp01(_shoot.Held / ShootChargeSeconds));
                _shoot.Held = 0f;
            }

            bool shootPressed = keyboardHeld && !_keyboardShootWasHeld;
            _keyboardShootWasHeld = keyboardHeld;

            if (kb.PassHeld)
            {
                _keyboardPassHeld += Time.unscaledDeltaTime;
            }

            float passHeld = -1f;
            bool crossing = (SlidUp(_pass) && !HighPass) || (_pass.JustUp && CurveOf(_pass) != 0);
            float touchHeld = _pass.Held;
            if (_pass.JustUp)
            {
                passHeld = crossing || SlidDown(_pass) ? -1f : touchHeld; // deslizado es un centro o una pared, no un pase
                _pass.Held = 0f;
            }
            else if (_keyboardPassWasHeld && !kb.PassHeld)
            {
                passHeld = _keyboardPassHeld;
            }

            if (passHeld >= 0f)
            {
                input.Pass = true;
                input.PassPower = passHeld < PassTapSeconds ? 0f : Mathf.Clamp01((passHeld - PassTapSeconds) / PassChargeSeconds);
            }

            if (!kb.PassHeld)
            {
                _keyboardPassHeld = 0f;
            }

            _keyboardPassWasHeld = kb.PassHeld;

            if (kb.CrossHeld)
            {
                _keyboardCrossHeld += Time.unscaledDeltaTime;
            }

            float crossHeld = -1f;
            if (crossing)
            {
                crossHeld = touchHeld;
            }
            else if (_keyboardCrossWasHeld && !kb.CrossHeld)
            {
                crossHeld = _keyboardCrossHeld;
            }

            if (crossHeld >= 0f)
            {
                input.Cross = true;
                input.CrossPower = crossHeld < PassTapSeconds ? 0f : Mathf.Clamp01((crossHeld - PassTapSeconds) / PassChargeSeconds);
            }

            if (!kb.CrossHeld)
            {
                _keyboardCrossHeld = 0f;
            }

            _keyboardCrossWasHeld = kb.CrossHeld;
            bool aimsCross = _pass.Down && ((_pass.Slide > SwipeDistance && !HighPass) || CurveOf(_pass) != 0);
            float crossNow = aimsCross ? _pass.Held : _keyboardCrossHeld;
            CrossCharge = crossNow < PassTapSeconds ? 0f : Mathf.Clamp01((crossNow - PassTapSeconds) / PassChargeSeconds);
            float heldNow = aimsCross ? 0f : _pass.Down ? _pass.Held : _keyboardPassHeld;
            PassCharge = heldNow < PassTapSeconds ? 0f : Mathf.Clamp01((heldNow - PassTapSeconds) / PassChargeSeconds);
            ShowCharge(_passBar, _pass, Mathf.Max(PassCharge, aimsCross ? CrossCharge : 0f));
            ShowCharge(_shootBar, _shoot, ShootCharge);

            int pressed = _keyboardCurve = KeyboardCurve(kb);
            ContactFromControls(ref input, stick, pressed);
            if (pressed != 0 && !input.Pass && input.Curve != 0)
            {
                input.Lob = input.Finesse = false; // esas teclas estaban pidiendo la comba
            }

            if (_context.Penalty == PenaltyRole.Strike)
            {
                input = new MatchInput { Strike = _struck || kb.PassDown || shootPressed };
                _shoot.Held = 0f;
            }
            else if (Aiming)
            {
                AimPenalty(ref input, stick, kb);
            }

            _goalTouched = false;
            if (input.Dive || input.Pass || input.Through || input.Cross || input.Shoot || input.Clear || input.Slide || input.Switch || input.Keeper)
            {
                LastActionTime = realTime;
            }

            return input;
        }

        /// <summary>
        /// Penal: pateando, el joystick corre la mira y la deja donde está al soltarlo; atajando, la mira va adonde apunta. Tocar el arco la pone ahí.
        /// Los lados de la mira salen en el sentido de la pantalla: el partido los pasa al del campo.
        /// </summary>
        private void AimPenalty(ref MatchInput input, Vector2 stick, KeyboardState kb)
        {
            bool saving = _context.Penalty == PenaltyRole.Save, freeKick = _context.Penalty == PenaltyRole.FreeKick;
            if (freeKick && (Passing || input.Pass || input.Cross))
            {
                input.Shoot = false; // el joystick apunta el pase o el centro, visto desde atrás de la pelota: arriba es hacia el arco
                input.Move = new Vec2(KickLine.x * stick.y + KickLine.y * stick.x, KickLine.y * stick.y - KickLine.x * stick.x);
                return;
            }

            if (stick.sqrMagnitude > 0f && _aimPointer == NoPointer)
            {
                float dt = Time.unscaledDeltaTime;
                _aimSide = saving ? stick.x : Mathf.Clamp(_aimSide + stick.x * AimSpeedSide * dt, -1f, 1f);
                _aimHeight = saving ? Mathf.Clamp01(AimRest + stick.y * (stick.y > 0f ? 1f - AimRest : AimRest)) : Mathf.Clamp01(_aimHeight + stick.y * AimSpeedHeight * dt);
            }

            bool dive = saving && (_dive.JustDown || _goalTouched || kb.PassDown || kb.SlideDown || kb.ClearDown || kb.ShootHeld);
            bool shoot = input.Shoot && !saving;
            input = new MatchInput
            {
                HasAim = true, AimSide = _aimSide, AimHeight = _aimHeight, Dive = dive, Shoot = shoot,
                ShootPower = shoot ? input.ShootPower : 0f, Curve = shoot && freeKick ? input.Curve : 0,
                CurveStrength = shoot && freeKick ? input.CurveStrength : 0f, Effect = shoot && freeKick ? input.Effect : ShotEffect.Natural
            };
        }

        private void RefreshEffect()
        {
            _effect.Ui.Label.text = Locale.Get("touch.spin." + (int)_shotEffect);
        }

        private void ContactFromControls(ref MatchInput input, Vector2 stick, int keyboardCurve)
        {
            if (_sweepPower > 0f)
            {
                input.Shoot = true;
                input.ShootPower = _sweepPower;
                input.Curve = _sweepCurve;
                input.CurveStrength = _sweepStrength;
                input.Effect = _shotEffect;
                return;
            }

            Control release = _shoot.JustUp ? _shoot : _pass.JustUp ? _pass : _clear.JustUp ? _clear : null;
            input.Curve = release != null ? CurveOf(release, out input.CurveStrength) : input.Pass ? 0 : keyboardCurve;
            if (_context.Penalty == PenaltyRole.None && !_context.DeadBall && input.Shoot && !input.Lob && !input.Finesse
                && !_context.Header && input.Curve == 0 && release == _shoot && Mathf.Abs(stick.x) >= 0.63f)
            {
                input.Curve = stick.x < 0f ? 1 : -1;
                input.CurveStrength = Mathf.Lerp(0.35f, 0.85f, Mathf.InverseLerp(0.63f, 1f, Mathf.Abs(stick.x)));
            }

            if (_context.CornerKick && release?.Trace != null && release.Trace.Direction.y >= 100f)
            {
                Vector2 line = release.Trace.Direction.normalized;
                input.Move = new Vec2(CornerLine.x * line.y + CornerLine.y * line.x, CornerLine.y * line.y - CornerLine.x * line.x);
                if (release == _pass)
                    input.CrossPower = Mathf.Clamp01(release.Trace.Direction.magnitude / 380f);
            }

            if (input.Shoot || _context.CornerKick && input.Cross)
            {
                input.Effect = _context.Penalty == PenaltyRole.Take ? ShotEffect.Natural : _shotEffect;
                if (input.Effect != ShotEffect.Natural)
                    input.Lob = input.Finesse = false;
            }
        }

        /// <summary>Dirección inicial al área para un centro trazado desde el córner.</summary>
        public Vector2 CornerLine { get; set; } = Vector2.right;

        /// <summary>
        /// Con teclado o mando no hay a dónde deslizar: con la pelota quieta, «colocado» la dobla a la izquierda y «globo» a la derecha (ahí no hacen otra
        /// cosa); en juego, los dos juntos le pegan con el interior del pie.
        /// </summary>
        private int KeyboardCurve(in KeyboardState kb) => _context.DeadBall ? (kb.FinesseHeld == kb.LobHeld ? 0 : kb.FinesseHeld ? 1 : -1)
            : kb.FinesseHeld && kb.LobHeld ? (_context.LeftFooted ? -1 : 1) : 0;

        /// <summary>Color de la barrita del botón que se está cargando: el mismo que la barra del jugador.</summary>
        public Color ChargeTint { get; set; } = Color.yellow;

        /// <summary>Está por sacar un córner o un tiro libre al área: la carga elige el palo y va más despacio, para poder apuntar.</summary>
        public bool AimingCross { get; set; }

        /// <summary>Fuerza del tiro que saldría con esa carga (0..1): un toque ya tiene la mínima.</summary>
        /// <param name="charge">Carga (<see cref="ShootCharge"/>).</param>
        public static float ShotPower(float charge) => Mathf.Lerp(ShootMinPower, 1f, charge);

        /// <summary>Carga con la que sale un tiro de esa fuerza (lo contrario de <see cref="ShotPower"/>).</summary>
        /// <param name="power">Fuerza (0..1).</param>
        public static float ShotCharge(float power) => Mathf.InverseLerp(ShootMinPower, 1f, power);

        /// <summary>Carga del pase de 0 a 1 (para dibujar una barra), 0 si es un toque o no se está pulsando.</summary>
        public float PassCharge { get; private set; }

        /// <summary>Carga del centro de 0 a 1, 0 si es un toque o no se está pulsando.</summary>
        public float CrossCharge { get; private set; }

        /// <summary>Carga del tiro de 0 a 1 (para dibujar una barra), 0 si no se está cargando.</summary>
        public float ShootCharge => _shoot.Down || _keyboardShootWasHeld ? Mathf.Clamp01(_shoot.Held / ShootChargeSeconds) : 0f;
    }

    /// <summary>Qué le toca a la persona en un penal o en un tiro libre con mira.</summary>
    public enum PenaltyRole
    {
        /// <summary>No hay penal suyo en juego.</summary>
        None,
        /// <summary>Lo patea.</summary>
        Take,
        /// <summary>Lo ataja.</summary>
        Save,
        /// <summary>Tiro libre cerca del área: mira sobre el arco, comba, y también pase o centro.</summary>
        FreeKick,
        /// <summary>El que patea toma carrera y la aguja corre: un toque la frena.</summary>
        Strike,
        /// <summary>La pelota ya está en viaje (o arrancó la carrera): no queda nada que elegir.</summary>
        Watch
    }
}
