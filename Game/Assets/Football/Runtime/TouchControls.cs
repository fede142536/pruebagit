using UnityEngine;
using UnityEngine.UI;
using Football.Core.Common;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>
    /// Controles táctiles del partido: joystick flotante a un lado y, en la esquina del otro, tres anillos de botones alrededor del pulgar
    /// (se pueden invertir para zurdos y agrandar). Los lugares son siempre los mismos; cambia lo que hay en cada uno (D-217):
    /// <list type="bullet">
    /// <item>Atacando (azul): PASE en la esquina; ESPRINT, FILTRADO y TIRO (DESPEJE en campo propio); afuera, REGATE, PARED, PEDIR, CENTRO y CUERPO.</item>
    /// <item>Defendiendo (naranja): PRESIÓN en la esquina; ESPRINT, CAMBIAR y BARRER; afuera, CONTENER, CHOQUE, 2ª MARCA y ARQUERO.</item>
    /// <item>Siempre: pausa y DT, arriba a la derecha.</item>
    /// </list>
    /// También acepta el teclado para probar en el ordenador. Produce un <see cref="MatchInput"/> por fotograma.
    /// </summary>
    public sealed class TouchControls
    {
        private static float JoystickRadius => ViewTuning.Current.Controls.JoystickRadius;
        private static float ShootChargeSeconds => ViewTuning.Current.Controls.ShootChargeSeconds;
        private static float PassChargeSeconds => ViewTuning.Current.Controls.PassChargeSeconds;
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

        // Lugares alrededor de la esquina: 0 el principal, 1 a 3 el primer anillo y 4 a 8 el segundo, contando desde el borde de abajo.
        private const int Corner = 0, InnerLow = 1, InnerMiddle = 2, InnerHigh = 3, OuterFirst = 4, NoPlace = -1;
        private const float SwipeDistance = 70f;      // deslizar el dedo desde PASE, TIRO o CENTRO: hacia arriba, alto; hacia abajo, fino
        private const int OrderSlots = 4;             // órdenes del DT; debajo van las dos de táctica (más ofensiva y más defensiva)
        private const int OrderRows = OrderSlots + 2, OrderColumns = 2;
        private const float OrderWidth = 330f, OrderHeight = 58f, OrderStep = 66f, OrderButtonGap = 105f;
        private const float TopButtonSize = 84f;
        private const float RingWidth = 6f, RingExtraAlpha = 0.25f, FillExtraAlpha = 0.15f; // el aro y los botones llenos se ven más que el fondo oscuro
        private const float IconHeight = 0.63f, LabelHeight = 0.31f, LabelWidth = 0.8f, BarHeight = 0.14f, BarWidth = 0.6f; // fracciones del diámetro
        private const int MainFont = 36, InnerFont = 27, OuterFont = 27, TopFont = 28;
        private static readonly Color Dark = new Color(0.03f, 0.05f, 0.1f);
        private static readonly Color AttackTint = UiTheme.AccentStrong, AttackFill = UiTheme.AccentDark, ShotFill = new Color(0.09f, 0.5f, 0.27f);
        private static readonly Color DefenseTint = UiTheme.Warning, DefenseFill = new Color(0.74f, 0.33f, 0.06f), SlideFill = new Color(0.7f, 0.13f, 0.13f);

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
            public bool Filled;
            public bool HasIcon;
            public Vector2 Start;
            public float Slide;
            public Color BaseColor;
        }

        private readonly Canvas _canvas;
        private readonly Control _pass, _shoot, _clear, _through, _cross;
        private readonly Control _slide, _press, _secondPress, _switch, _keeper;
        private readonly Control _sprint, _pause;
        private readonly Control _skill, _oneTwo, _shield, _call, _contain, _charge, _coach;
        private readonly Control[] _orders = new Control[OrderRows];
        private readonly string[] _orderTexts = new string[OrderSlots];
        private bool _ordersOpen;
        private bool _showMoves = true;
        private readonly Control[] _controls;
        private readonly GameObject _joystickBase;
        private readonly RectTransform _joystickBaseRect;
        private readonly RectTransform _joystickKnob;

        private int _joystickPointer = NoPointer;
        private Vector2 _joystickOrigin;
        private Vector2 _joystick;
        private bool _leftHanded;
        private bool _big;
        private bool _enabled = true;
        private bool _hasBall = true;
        private bool _ownHalf;
        private bool _keeperLocked;
        private bool _justSwapped, _hasKeeper = true;
        private float _swapTime = float.NegativeInfinity, _now;
        private bool _keyboardShootWasHeld;
        private bool _keyboardCrossWasHeld;
        private float _keyboardCrossHeld;
        private bool _keyboardPassWasHeld;
        private float _keyboardPassHeld;
        private RectTransform _passBar, _shootBar;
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
            _pass = Make(t, "Pase", "btn.pass", Corner, AttackTint, AttackFill, Icon.Pass);
            _through = Make(t, "Filtrado", "btn.through", InnerMiddle, AttackTint, null, Icon.Through);
            _shoot = Make(t, "Tiro", "btn.shoot", InnerHigh, Color.white, ShotFill, Icon.Shot);
            _clear = Make(t, "Despejar", "btn.clear", InnerHigh, AttackTint, null, Icon.Clear);
            _skill = Make(t, "Regate", "touch.skill", OuterFirst, AttackTint);
            _oneTwo = Make(t, "Pared", "touch.onetwo", OuterFirst + 1, AttackTint);
            _call = Make(t, "Pedir", "touch.call", OuterFirst + 2, AttackTint);
            _cross = Make(t, "Centro", "btn.cross", OuterFirst + 3, AttackTint);
            _shield = Make(t, "Cuerpo", "touch.shield", OuterFirst + 4, AttackTint);

            _press = Make(t, "Presionar", "btn.press", Corner, DefenseTint, DefenseFill, Icon.Press);
            _switch = Make(t, "Cambiar", "btn.switch", InnerMiddle, DefenseTint, null, Icon.Switch);
            _slide = Make(t, "Barrer", "btn.slide", InnerHigh, Color.white, SlideFill, Icon.Slide);
            _contain = Make(t, "Contener", "touch.contain", OuterFirst, DefenseTint);
            _charge = Make(t, "Choque", "touch.charge", OuterFirst + 1, DefenseTint);
            _secondPress = Make(t, "SegundaMarca", "btn.second", OuterFirst + 2, DefenseTint);
            _keeper = Make(t, "Arquero", "btn.keeper", OuterFirst + 3, DefenseTint);

            _sprint = Make(t, "Esprint", "btn.sprint", InnerLow, Color.white, null, Icon.Sprint);
            _pause = Make(t, "Pausa", null, NoPlace, Color.white);
            _pause.Ui.Label.text = "II";
            _coach = Make(t, "DT", "touch.coach", NoPlace, Color.white);
            _sprint.Swaps = _pause.Swaps = _coach.Swaps = false;
            for (int i = 0; i < OrderRows; i++)
            {
                UiButton row = UiKit.Button(t, "OrdenTactil" + i, Vector2.zero, new Vector2(OrderWidth, OrderHeight), string.Empty, 22, UiTheme.Button);
                _orders[i] = new Control { Ui = row, Size = OrderHeight, BaseColor = UiTheme.Button, Place = NoPlace };
            }

            _controls = new[] { _orders[0], _orders[1], _orders[2], _orders[3], _orders[4], _orders[5], _coach,
                _skill, _oneTwo, _shield, _call, _contain, _charge, _pass, _shoot, _clear, _through, _cross, _slide, _press, _secondPress, _switch, _keeper, _sprint, _pause };
            _passBar = ChargeBar(_pass);
            _shootBar = ChargeBar(_shoot);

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
        private static RectTransform ChargeBar(Control c)
        {
            Image bar = UiKit.Panel(c.Ui.Root.transform, "Carga", new Vector2(c.Size * 0.5f, c.Size * BarHeight),
                new Vector2(0f, ChargeBarHeight), new Color(1f, 0.85f, 0.2f, 0.95f));
            return (RectTransform)bar.transform;
        }

        private static void ShowCharge(RectTransform bar, Control c, float charge)
        {
            float width = charge > 0f ? c.Size * BarWidth * charge : 0f;
            if (Mathf.Abs(bar.sizeDelta.x - width) > 0.5f)
            {
                bar.sizeDelta = new Vector2(width, ChargeBarHeight);
            }
        }

        private enum Icon { None, Pass, Through, Shot, Clear, Sprint, Press, Slide, Switch }

        private static float SizeOf(int place)
        {
            ControlsTuning tuning = ViewTuning.Current.Controls;
            return place == NoPlace ? TopButtonSize : place == Corner ? tuning.MainButtonSize : place < OuterFirst ? tuning.InnerButtonSize : tuning.OuterButtonSize;
        }

        /// <summary>Distancia de un lugar a los dos bordes de la esquina.</summary>
        private static Vector2 OffsetOf(int place)
        {
            ControlsTuning tuning = ViewTuning.Current.Controls;
            if (place == Corner)
            {
                return new Vector2(tuning.MainButtonOffset, tuning.MainButtonOffset);
            }

            bool inner = place < OuterFirst;
            float angle = (inner ? tuning.InnerRingAngles[place - InnerLow] : tuning.OuterRingAngles[place - OuterFirst]) * Mathf.Deg2Rad;
            float radius = inner ? tuning.InnerRingRadius : tuning.OuterRingRadius;
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        /// <summary>
        /// Botón circular: aro de color, fondo oscuro (o lleno, los que más se usan) y el nombre; los de la esquina y el primer anillo llevan
        /// además un ícono vectorial armado con paneles, arriba del nombre.
        /// </summary>
        private static Control Make(Transform parent, string name, string key, int place, Color tint, Color? fill = null, Icon icon = Icon.None)
        {
            float size = SizeOf(place);
            int font = place == Corner ? MainFont : place == NoPlace ? TopFont : place < OuterFirst ? InnerFont : OuterFont;
            UiButton button = UiKit.Button(parent, name, Vector2.zero, new Vector2(size, size), key != null ? Locale.Get(key) : string.Empty, font, tint, true);
            Transform root = button.Root.transform;
            var interior = new Vector2(size - RingWidth * 2f, size - RingWidth * 2f);
            var control = new Control { Ui = button, Place = place, Size = size, BaseColor = tint, Swaps = true, Filled = fill.HasValue, HasIcon = icon != Icon.None };
            control.Interior = UiKit.Panel(root, "Interior", new Vector2(size * 0.5f, size * 0.5f), interior, fill ?? Dark, true);
            if (control.HasIcon)
            {
                BuildIcon(root, icon, new Vector2(size * 0.5f, size * IconHeight), size * 0.34f, fill.HasValue ? Color.white : tint, fill ?? Dark);
            }

            button.Label.transform.SetAsLastSibling(); // el texto, por encima del interior
            return control;
        }

        /// <summary>Ubica un botón redondo: se agranda entero (aro, ícono y nombre) y el nombre queda debajo del ícono.</summary>
        private static void Put(Control c, Vector2 center, float scale)
        {
            c.Ui.Place(center, new Vector2(c.Size, c.Size));
            c.Ui.Size = new Vector2(c.Size, c.Size) * scale; // la zona de toque crece con el botón
            c.Ui.Root.transform.localScale = new Vector3(scale, scale, 1f);
            RectTransform label = c.Ui.Label.rectTransform;
            label.anchoredPosition = new Vector2(c.Size * 0.5f, c.Size * (c.HasIcon ? LabelHeight : 0.5f));
            label.sizeDelta = new Vector2(c.Size * LabelWidth, c.Size * 0.5f);
        }

        /// <summary>Íconos vectoriales simples (flechas, balón, chevrones, aros) hechos con paneles: sin texturas.</summary>
        private static void BuildIcon(Transform root, Icon icon, Vector2 c, float s, Color ink, Color back)
        {
            switch (icon)
            {
                case Icon.Pass:
                    Arrow(root, c, s, 0f, ink);
                    break;
                case Icon.Through:
                    Arrow(root, c + new Vector2(0f, -s * 0.2f), s * 0.8f, 45f, ink);
                    Bar(root, c + new Vector2(-s * 0.35f, s * 0.35f), new Vector2(s * 0.5f, s * 0.08f), 45f, ink); // línea rival que se rompe
                    break;
                case Icon.Shot:
                    UiKit.Panel(root, "Balon", c + new Vector2(s * 0.25f, 0f), new Vector2(s * 0.55f, s * 0.55f), ink, true);
                    for (int i = -1; i <= 1; i++)
                    {
                        Bar(root, c + new Vector2(-s * 0.3f, i * s * 0.18f), new Vector2(s * 0.4f, s * 0.07f), 0f, ink);
                    }

                    break;
                case Icon.Clear:
                    Arrow(root, c, s, 90f, ink);
                    break;
                case Icon.Sprint:
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Chevron(root, c + new Vector2(i * s * 0.18f, 0f), s * 0.5f, ink);
                    }

                    break;
                case Icon.Press:
                    UiKit.Panel(root, "Aro", c, new Vector2(s * 0.9f, s * 0.9f), ink, true);
                    UiKit.Panel(root, "AroHueco", c, new Vector2(s * 0.62f, s * 0.62f), back, true);
                    UiKit.Panel(root, "Centro", c, new Vector2(s * 0.28f, s * 0.28f), ink, true);
                    break;
                case Icon.Slide:
                    Bar(root, c, new Vector2(s * 1.0f, s * 0.16f), -25f, ink);
                    UiKit.Panel(root, "Pie", c + new Vector2(s * 0.45f, -s * 0.22f), new Vector2(s * 0.25f, s * 0.25f), ink, true);
                    break;
                case Icon.Switch:
                    Arrow(root, c + new Vector2(0f, s * 0.18f), s * 0.7f, 0f, ink);
                    Arrow(root, c - new Vector2(0f, s * 0.18f), s * 0.7f, 180f, ink);
                    break;
            }
        }

        private static void Arrow(Transform root, Vector2 c, float s, float degrees, Color ink)
        {
            float rad = degrees * Mathf.Deg2Rad;
            var dir = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
            Bar(root, c - dir * s * 0.12f, new Vector2(s * 0.75f, s * 0.14f), degrees, ink);
            Image head = UiKit.Panel(root, "Punta", c + dir * s * 0.28f, new Vector2(s * 0.36f, s * 0.36f), ink);
            head.transform.localRotation = Quaternion.Euler(0f, 0f, degrees + 45f);
        }

        private static void Chevron(Transform root, Vector2 c, float s, Color ink)
        {
            Bar(root, c + new Vector2(0f, s * 0.2f), new Vector2(s * 0.6f, s * 0.16f), -45f, ink);
            Bar(root, c - new Vector2(0f, s * 0.2f), new Vector2(s * 0.6f, s * 0.16f), 45f, ink);
        }

        private static void Bar(Transform root, Vector2 c, Vector2 size, float degrees, Color ink)
        {
            Image bar = UiKit.Panel(root, "Trazo", c, size, ink);
            bar.transform.localRotation = Quaternion.Euler(0f, 0f, degrees);
        }

        /// <summary>Coloca los botones según las preferencias.</summary>
        /// <param name="leftHanded">Invierte los lados (joystick a la derecha y botones a la izquierda).</param>
        /// <param name="big">Botones más grandes.</param>
        /// <param name="showMoves">Mostrar los botones de jugadas (regate, pared, cuerpo, pedir, contener y choque).</param>
        public void Layout(bool leftHanded, bool big, bool showMoves = true)
        {
            _showMoves = showMoves;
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
        /// <param name="hasBall">Tu equipo tiene el balón.</param>
        /// <param name="ownHalf">El balón está en tu campo: DESPEJE en lugar de TIRO, y sin CENTRO.</param>
        /// <param name="keeperLocked">Estás controlando al arquero.</param>
        /// <param name="hasKeeper">Tu equipo juega con arquero (en el 3 contra 3 no hay): si no, sin botón ARQUERO.</param>
        public void SetContext(bool hasBall, bool ownHalf, bool keeperLocked, bool hasKeeper = true)
        {
            if (hasBall == _hasBall && ownHalf == _ownHalf && keeperLocked == _keeperLocked && hasKeeper == _hasKeeper)
            {
                return;
            }

            _justSwapped |= hasBall != _hasBall;
            _hasKeeper = hasKeeper;
            _hasBall = hasBall;
            _ownHalf = ownHalf;
            _keeperLocked = keeperLocked;
            _keeper.Ui.Label.text = keeperLocked ? Locale.Get("btn.outfield") : Locale.Get("btn.keeper");
            ApplyVisibility();
        }

        private void ApplyVisibility()
        {
            bool attack = _enabled && _hasBall;
            bool defense = _enabled && !_hasBall;
            _pass.Ui.SetVisible(attack);
            _through.Ui.SetVisible(attack);
            _shoot.Ui.SetVisible(attack && !_ownHalf);
            _clear.Ui.SetVisible(attack && _ownHalf);
            _press.Ui.SetVisible(defense);
            _switch.Ui.SetVisible(defense);
            _slide.Ui.SetVisible(defense);
            _sprint.Ui.SetVisible(_enabled);
            // Con las órdenes del DT abiertas se esconde el segundo anillo: agrandado, comparte el lugar.
            bool outer = !_ordersOpen, moves = outer && _showMoves;
            _cross.Ui.SetVisible(attack && outer && !_ownHalf);
            _secondPress.Ui.SetVisible(defense && outer);
            _keeper.Ui.SetVisible(defense && outer && _hasKeeper);
            _skill.Ui.SetVisible(attack && moves);
            _oneTwo.Ui.SetVisible(attack && moves);
            _shield.Ui.SetVisible(attack && moves);
            _call.Ui.SetVisible(attack && moves);
            _contain.Ui.SetVisible(defense && moves);
            _charge.Ui.SetVisible(defense && moves);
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
            for (int i = 0; i < _controls.Length; i++)
            {
                Control c = _controls[i];
                Color ring = c.BaseColor;
                ring.a = Mathf.Min(1f, opacity + RingExtraAlpha);
                c.Ui.Background.color = ring;
                if (c.Interior != null)
                {
                    Color inside = c.Interior.color;
                    inside.a = Mathf.Min(1f, opacity + (c.Filled ? FillExtraAlpha : 0f));
                    c.Interior.color = inside;
                }
            }

            HideJoystick();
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

        private static bool SlidUp(Control c) => c.JustUp && c.Slide > SwipeDistance;

        private static bool SlidDown(Control c) => c.JustUp && c.Slide < -SwipeDistance;

        /// <summary>Muestra u oculta todos los controles (por ejemplo durante la pausa).</summary>
        public void SetActive(bool active)
        {
            _ordersOpen = false;
            _enabled = active;
            ApplyVisibility();
            _pause.Ui.SetVisible(active);
            HideJoystick();
            _joystickPointer = NoPointer;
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
                Layout(_leftHanded, _big, _showMoves); // cambió la pantalla (giro o ventana)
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
                        OnEnded(p.Id);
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

        private void OnBegan(int id, Vector2 canvasPoint)
        {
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
                    c.Slide = 0f;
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
            }
        }

        private void OnHeld(int id, Vector2 canvasPoint)
        {
            if (id != _joystickPointer)
            {
                for (int i = 0; i < _controls.Length; i++)
                {
                    if (_controls[i].PointerId == id)
                    {
                        _controls[i].Slide = canvasPoint.y - _controls[i].Start.y;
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

        private void OnEnded(int id)
        {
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
            int tacticStep = ReadCoach();
            var input = new MatchInput
            {
                Move = new Vec2(stick.x, stick.y),
                Sprint = _sprint.Down || kb.Sprint,
                // El pase sale al soltar: un toque corto es automático; mantener carga la potencia.
                Pass = false,
                Through = _through.JustDown || kb.ThroughDown,
                // El centro también sale al soltar: mantener carga la distancia (decisiva en córners y saques).
                Cross = false,
                Clear = _clear.JustDown || kb.ClearDown,
                Slide = _slide.JustDown || kb.SlideDown,
                Press = _press.Down || kb.PressHeld,
                SecondPress = _secondPress.Down || kb.SecondPressHeld,
                Switch = _switch.JustDown || kb.SwitchDown,
                Keeper = _keeper.JustDown || kb.KeeperDown,
                Lob = kb.LobHeld || SlidUp(_pass) || SlidUp(_shoot) || SlidUp(_cross),
                Finesse = kb.FinesseHeld || SlidDown(_pass) || SlidDown(_shoot) || SlidDown(_cross),
                Skill = _skill.JustDown || kb.SkillDown,
                Contain = _contain.Down || kb.ContainHeld,
                Shield = _shield.Down || kb.ShieldHeld,
                Charge = _charge.JustDown || kb.ChargeDown,
                Call = _call.JustDown || kb.CallDown,
                OneTwo = _oneTwo.JustDown || kb.OneTwoDown,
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
                input.ShootPower = Mathf.Max(ShootMinPower, Mathf.Clamp01(_shoot.Held / ShootChargeSeconds));
                _shoot.Held = 0f;
            }

            _keyboardShootWasHeld = keyboardHeld;

            if (kb.PassHeld)
            {
                _keyboardPassHeld += Time.unscaledDeltaTime;
            }

            float passHeld = -1f;
            if (_pass.JustUp)
            {
                passHeld = _pass.Held;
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
            if (_cross.JustUp)
            {
                crossHeld = _cross.Held;
                _cross.Held = 0f;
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
            float crossNow = _cross.Down ? _cross.Held : _keyboardCrossHeld;
            CrossCharge = crossNow < PassTapSeconds ? 0f : Mathf.Clamp01((crossNow - PassTapSeconds) / PassChargeSeconds);
            float heldNow = _pass.Down ? _pass.Held : _keyboardPassHeld;
            PassCharge = heldNow < PassTapSeconds ? 0f : Mathf.Clamp01((heldNow - PassTapSeconds) / PassChargeSeconds);
            ShowCharge(_passBar, _pass, PassCharge);
            ShowCharge(_shootBar, _shoot, ShootCharge);

            if (input.Pass || input.Through || input.Cross || input.Shoot || input.Clear || input.Slide || input.Switch || input.Keeper)
            {
                LastActionTime = realTime;
            }

            return input;
        }

        /// <summary>Carga del pase de 0 a 1 (para dibujar una barra), 0 si es un toque o no se está pulsando.</summary>
        public float PassCharge { get; private set; }

        /// <summary>Carga del centro de 0 a 1, 0 si es un toque o no se está pulsando.</summary>
        public float CrossCharge { get; private set; }

        /// <summary>Carga del tiro de 0 a 1 (para dibujar una barra), 0 si no se está cargando.</summary>
        public float ShootCharge => _shoot.Down || _keyboardShootWasHeld ? Mathf.Clamp01(_shoot.Held / ShootChargeSeconds) : 0f;
    }
}
