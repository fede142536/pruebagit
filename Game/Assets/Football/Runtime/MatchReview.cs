using System;
using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Revisión de jugadas: con el partido en pausa se puede volver a ver la jugada (hasta los últimos segundos guardados), avanzar y retroceder
    /// con una línea de tiempo, cambiar la velocidad y elegir cámara (TV, táctica, lateral, detrás del arco o libre). La cámara libre gira alrededor
    /// de la pelota, de un jugador o de un punto del césped. Esta clase solo lleva la interfaz y el cursor de reproducción; el dibujo lo hace
    /// <see cref="MatchView"/> y la historia la guarda <see cref="MatchScreen"/>.
    /// </summary>
    public sealed class MatchReview
    {
        private const float TrackWidth = 1500f, TrackHeight = 16f, TrackY = 175f, TrackGrab = 90f;
        private const float OrbitYawPerPixel = 0.25f, OrbitPitchPerPixel = 0.2f;
        private const float PanMetersPerPixelPerMeter = 0.0016f;
        private const float KeyboardPanSpeed = 14f;
        private const float WheelZoomStep = 0.88f;
        private const float TapMaxPixels = 26f, TapMaxSeconds = 0.4f, PickRadiusPixels = 120f;
        private const float StartBackSeconds = 5f;
        private const float StepSeconds = 1f;
        private const int StepTicks = 3;
        private static readonly float[] Speeds = { 0.25f, 0.5f, 1f };
        private static readonly string[] SpeedLabels = { "x0.25", "x0.5", "x1" };

        private readonly GameObject _root;
        private readonly UiButton _close, _ball, _prev, _next, _rewind, _forward, _stepBack, _stepForward, _reverse, _play, _pause, _speed;
        private readonly UiButton[] _cameras = new UiButton[5];
        private readonly Text _targetLabel, _timeLabel, _help, _title;
        private readonly Image _trackFill, _handle;

        private MatchSnapshot[] _history;
        private int _head, _count, _tickRate;
        private MatchView _view;
        private string[] _labels;
        private int _players;

        private float _position;      // en pasos de simulación desde el más viejo guardado
        private bool _playing;
        private int _direction = 1;
        private int _speedIndex = 1;
        private int _shownTenths = int.MinValue;
        private int _scrubId = -1;

        // Dos punteros en la escena (fuera de botones y línea de tiempo): uno gira, dos acercan y mueven.
        private readonly int[] _sceneId = { -1, -1 };
        private readonly Vector2[] _scenePos = new Vector2[2];
        private readonly Vector2[] _sceneStart = new Vector2[2];
        private readonly float[] _sceneTime = new float[2];
        private readonly float[] _sceneTravel = new float[2];
        private float _lastPinch;

        /// <summary>Se pidió salir de la revisión (volver a la pausa).</summary>
        public bool ExitRequested { get; private set; }

        /// <summary>La revisión está abierta.</summary>
        public bool Active { get; private set; }

        /// <summary>Crea la interfaz (oculta) dentro del área de diseño de 1920×1080.</summary>
        /// <param name="area">Contenedor del área de diseño.</param>
        public MatchReview(Transform area)
        {
            Image root = UiKit.Panel(area, "Revision", UiKit.Reference * 0.5f, UiKit.Reference, Color.clear);
            _root = root.gameObject;
            Transform r = _root.transform;
            Color bar = new Color(0.04f, 0.05f, 0.08f, 0.62f);
            UiKit.Panel(r, "BarraSuperior", new Vector2(960f, 985f), new Vector2(UiKit.FullScreenSize.x, 190f), bar);
            UiKit.Panel(r, "BarraInferior", new Vector2(960f, 118f), new Vector2(UiKit.FullScreenSize.x, 236f), bar);

            _title = UiKit.Label(r, "Titulo", new Vector2(300f, 1035f), new Vector2(560f, 60f), Locale.Get("rv.title"), 36, UiTheme.Text, TextAnchor.MiddleLeft);
            _close = UiKit.Button(r, "Volver", new Vector2(1790f, 1030f), new Vector2(230f, 70f), Locale.Get("rv.close"), 30, UiTheme.Accent);
            _close.Label.color = UiTheme.OnAccent;

            string[] cameraKeys = { "rv.cam.tv", "rv.cam.tactical", "rv.cam.side", "rv.cam.goal", "rv.cam.free" };
            for (int i = 0; i < _cameras.Length; i++)
            {
                _cameras[i] = UiKit.Button(r, "Camara" + i, new Vector2(780f + i * 200f, 1030f), new Vector2(190f, 70f), Locale.Get(cameraKeys[i]), 26, UiTheme.Button);
            }

            _ball = UiKit.Button(r, "Pelota", new Vector2(900f, 940f), new Vector2(190f, 66f), Locale.Get("rv.ball"), 26, UiTheme.Button);
            _prev = UiKit.Button(r, "JugadorAnterior", new Vector2(1040f, 940f), new Vector2(76f, 66f), "<", 34, UiTheme.Button);
            _targetLabel = UiKit.Label(r, "Foco", new Vector2(1320f, 940f), new Vector2(480f, 66f), string.Empty, 26, UiTheme.Text);
            _next = UiKit.Button(r, "JugadorSiguiente", new Vector2(1600f, 940f), new Vector2(76f, 66f), ">", 34, UiTheme.Button);

            _help = UiKit.Label(r, "Ayuda", new Vector2(960f, 262f), new Vector2(1700f, 44f), string.Empty, 24, UiTheme.TextDim);

            UiKit.Panel(r, "Pista", new Vector2(960f, TrackY), new Vector2(TrackWidth, TrackHeight), new Color(1f, 1f, 1f, 0.22f));
            _trackFill = UiKit.Panel(r, "PistaRelleno", new Vector2(960f, TrackY), new Vector2(TrackWidth, TrackHeight), UiTheme.Accent);
            _handle = UiKit.Panel(r, "Cursor", new Vector2(960f, TrackY), new Vector2(46f, 46f), Color.white, true);
            _timeLabel = UiKit.Label(r, "Tiempo", new Vector2(960f, TrackY + 44f), new Vector2(400f, 40f), string.Empty, 28, UiTheme.Text, TextAnchor.MiddleCenter, false);

            const float rowY = 70f;
            _rewind = UiKit.Button(r, "Atras1s", new Vector2(540f, rowY), new Vector2(120f, 80f), "-1 s", 30, UiTheme.Button);
            _stepBack = UiKit.Button(r, "PasoAtras", new Vector2(670f, rowY), new Vector2(100f, 80f), "|<", 32, UiTheme.Button);
            _reverse = UiKit.Button(r, "Reversa", new Vector2(800f, rowY), new Vector2(150f, 80f), Locale.Get("rv.reverse"), 28, UiTheme.Button);
            _pause = UiKit.Button(r, "Pausa", new Vector2(960f, rowY), new Vector2(150f, 80f), Locale.Get("rv.pause"), 28, UiTheme.Button);
            _play = UiKit.Button(r, "Reproducir", new Vector2(1120f, rowY), new Vector2(150f, 80f), Locale.Get("rv.play"), 28, UiTheme.Button);
            _stepForward = UiKit.Button(r, "PasoAdelante", new Vector2(1250f, rowY), new Vector2(100f, 80f), ">|", 32, UiTheme.Button);
            _forward = UiKit.Button(r, "Adelante1s", new Vector2(1380f, rowY), new Vector2(120f, 80f), "+1 s", 30, UiTheme.Button);
            _speed = UiKit.Button(r, "Velocidad", new Vector2(1580f, rowY), new Vector2(170f, 80f), SpeedLabels[_speedIndex], 30, UiTheme.Button);
            _speed.Label.color = UiTheme.AccentStrong;

            _root.SetActive(false);
        }

        /// <summary>Abre la revisión sobre la historia guardada: empieza unos segundos antes del presente y reproduce hacia adelante.</summary>
        /// <param name="history">Búfer circular de instantáneas del partido.</param>
        /// <param name="head">Posición donde se escribirá la próxima instantánea.</param>
        /// <param name="count">Cuántas instantáneas hay guardadas.</param>
        /// <param name="tickRate">Pasos de simulación por segundo.</param>
        /// <param name="view">Vista que dibuja la revisión.</param>
        /// <param name="labels">Texto de cada jugador («9 Apellido · LOC»).</param>
        public void Open(MatchSnapshot[] history, int head, int count, int tickRate, MatchView view, string[] labels)
        {
            _history = history;
            _head = head;
            _count = count;
            _tickRate = Mathf.Max(1, tickRate);
            _view = view;
            _labels = labels;
            _players = labels.Length;
            ExitRequested = false;
            Active = true;
            _scrubId = -1;
            _sceneId[0] = _sceneId[1] = -1;
            _shownTenths = int.MinValue;
            _direction = 1;
            _position = Mathf.Max(0f, _count - 1 - StartBackSeconds * _tickRate);
            _playing = _count >= 2;
            _root.SetActive(true);
            _view.BeginReview();
            RefreshControls();
            RefreshTarget();
        }

        /// <summary>Cierra la revisión y devuelve la cámara del juego.</summary>
        public void Close()
        {
            Active = false;
            _root.SetActive(false);
            _view?.EndReview();
        }

        /// <summary>Instantánea guardada, de la más vieja (0) a la más nueva (<c>Count − 1</c>).</summary>
        private MatchSnapshot At(int index) => _history[((_head - _count + index) % _history.Length + _history.Length) % _history.Length];

        /// <summary>Atiende la entrada del fotograma, avanza la reproducción y dibuja la jugada.</summary>
        /// <param name="pointers">Entrada.</param>
        /// <param name="realDelta">Tiempo real del fotograma (la pausa del juego no lo detiene).</param>
        public void Update(PointerInput pointers, float realDelta)
        {
            if (!Active || _count < 2)
            {
                if (Active)
                {
                    ExitRequested = true; // sin historia no hay nada que revisar
                }

                return;
            }

            HandlePointers(pointers, realDelta);
            HandleKeyboard(pointers, realDelta);
            Advance(realDelta);

            float clamped = Mathf.Clamp(_position, 0f, _count - 1f);
            int i = Mathf.Min((int)clamped, _count - 2);
            _view.SetReviewDelta(realDelta);
            float animation = _playing ? realDelta * Speeds[_speedIndex] : 0f;
            _view.Render(At(i), At(i + 1), clamped - i, _view.ReviewTarget >= 0 ? _view.ReviewTarget : -1, -1, animation);
            RefreshTimeline(clamped);
        }

        private void Advance(float realDelta)
        {
            if (!_playing)
            {
                return;
            }

            _position += _direction * Speeds[_speedIndex] * _tickRate * realDelta;
            if (_position >= _count - 1)
            {
                _position = _count - 1;
                _playing = false;
                RefreshControls();
            }
            else if (_position <= 0f)
            {
                _position = 0f;
                _playing = false;
                RefreshControls();
            }
        }

        private void HandleKeyboard(PointerInput pointers, float realDelta)
        {
            if (_view.ReviewCamera != MatchView.ReviewFree)
            {
                return;
            }

            Vector2 move = pointers.Keyboard.Move;
            if (move.sqrMagnitude > 0.01f)
            {
                float step = KeyboardPanSpeed * realDelta * Mathf.Max(6f, _view.ReviewDistance) / 16f; // más rápido cuanto más lejos esté la cámara
                _view.ReviewPan(move.x * step, move.y * step);
            }

            if (Mathf.Abs(pointers.Scroll) > 0.001f)
            {
                _view.ReviewZoom(Mathf.Pow(WheelZoomStep, pointers.Scroll));
            }
        }

        private void HandlePointers(PointerInput pointers, float realDelta)
        {
            for (int n = 0; n < pointers.Count; n++)
            {
                PointerState p = pointers.Pointers[n];
                Vector2 area = UiKit.ToArea(p.Position);
                if (p.Id == _scrubId)
                {
                    if (p.Phase == PointerPhase.Ended)
                    {
                        _scrubId = -1;
                    }
                    else
                    {
                        Scrub(area.x);
                    }

                    continue;
                }

                int slot = SceneSlot(p.Id);
                if (slot >= 0)
                {
                    TrackScene(slot, p, realDelta);
                    continue;
                }

                if (p.Phase != PointerPhase.Began)
                {
                    continue;
                }

                if (TapButton(area))
                {
                    continue;
                }

                if (Mathf.Abs(area.y - TrackY) <= TrackGrab * 0.5f && Mathf.Abs(area.x - 960f) <= TrackWidth * 0.5f + 40f)
                {
                    _scrubId = p.Id;
                    _playing = false;
                    Scrub(area.x);
                    RefreshControls();
                    continue;
                }

                if (area.y > 330f && area.y < 880f)
                {
                    int free = _sceneId[0] < 0 ? 0 : _sceneId[1] < 0 ? 1 : -1;
                    if (free >= 0)
                    {
                        _sceneId[free] = p.Id;
                        _scenePos[free] = p.Position;
                        _sceneStart[free] = p.Position;
                        _sceneTime[free] = 0f;
                        _sceneTravel[free] = 0f;
                        if (_sceneId[1 - free] >= 0)
                        {
                            _lastPinch = (_scenePos[0] - _scenePos[1]).magnitude;
                        }
                    }
                }
            }
        }

        private int SceneSlot(int id) => _sceneId[0] == id ? 0 : _sceneId[1] == id ? 1 : -1;

        private void TrackScene(int slot, PointerState p, float realDelta)
        {
            Vector2 delta = p.Position - _scenePos[slot];
            _scenePos[slot] = p.Position;
            _sceneTime[slot] += realDelta;
            _sceneTravel[slot] = Mathf.Max(_sceneTravel[slot], (p.Position - _sceneStart[slot]).magnitude);
            bool two = _sceneId[0] >= 0 && _sceneId[1] >= 0;
            bool free = _view.ReviewCamera == MatchView.ReviewFree;
            if (p.Phase == PointerPhase.Ended)
            {
                if (_sceneTravel[slot] <= TapMaxPixels && _sceneTime[slot] <= TapMaxSeconds && !two)
                {
                    PickAt(p.Position);
                }

                _sceneId[slot] = -1;
                return;
            }

            if (!free)
            {
                return;
            }

            if (!two)
            {
                _view.ReviewOrbit(delta.x * OrbitYawPerPixel, -delta.y * OrbitPitchPerPixel);
                return;
            }

            // Dos dedos: el cambio de separación acerca o aleja; el movimiento del punto medio mueve el foco por el césped.
            float distance = (_scenePos[0] - _scenePos[1]).magnitude;
            if (_lastPinch > 8f && distance > 8f)
            {
                _view.ReviewZoom(_lastPinch / distance);
            }

            _lastPinch = distance;
            Vector2 half = delta * 0.5f; // cada dedo aporta la mitad del movimiento del punto medio
            float scale = PanMetersPerPixelPerMeter * Mathf.Max(6f, _view.ReviewDistance);
            _view.ReviewPan(-half.x * scale, -half.y * scale);
        }

        private void PickAt(Vector2 screen)
        {
            int picked = _view.PickPlayer(screen, PickRadiusPixels);
            if (picked >= 0)
            {
                _view.SetReviewTarget(picked);
                RefreshTarget();
            }
        }

        private void Scrub(float x)
        {
            float u = Mathf.Clamp01((x - (960f - TrackWidth * 0.5f)) / TrackWidth);
            _position = u * (_count - 1);
        }

        private bool TapButton(Vector2 point)
        {
            if (_close.Contains(point))
            {
                ExitRequested = true;
                return true;
            }

            for (int i = 0; i < _cameras.Length; i++)
            {
                if (_cameras[i].Contains(point))
                {
                    _view.SetReviewCamera(i);
                    RefreshControls();
                    return true;
                }
            }

            if (_ball.Contains(point))
            {
                _view.SetReviewTarget(MatchView.ReviewBall);
                RefreshTarget();
            }
            else if (_prev.Contains(point))
            {
                CycleTarget(-1);
            }
            else if (_next.Contains(point))
            {
                CycleTarget(1);
            }
            else if (_rewind.Contains(point))
            {
                Jump(-StepSeconds * _tickRate);
            }
            else if (_forward.Contains(point))
            {
                Jump(StepSeconds * _tickRate);
            }
            else if (_stepBack.Contains(point))
            {
                Jump(-StepTicks);
            }
            else if (_stepForward.Contains(point))
            {
                Jump(StepTicks);
            }
            else if (_reverse.Contains(point))
            {
                _direction = -1;
                _playing = _position > 0f;
                RefreshControls();
            }
            else if (_play.Contains(point))
            {
                _direction = 1;
                if (_position >= _count - 1)
                {
                    _position = 0f; // al llegar al final, reproducir vuelve a empezar
                }

                _playing = true;
                RefreshControls();
            }
            else if (_pause.Contains(point))
            {
                _playing = false;
                RefreshControls();
            }
            else if (_speed.Contains(point))
            {
                _speedIndex = (_speedIndex + 1) % Speeds.Length;
                _speed.Label.text = SpeedLabels[_speedIndex];
            }
            else
            {
                return false;
            }

            return true;
        }

        private void Jump(float ticks)
        {
            _playing = false;
            _position = Mathf.Clamp(_position + ticks, 0f, _count - 1f);
            RefreshControls();
        }

        private void CycleTarget(int step)
        {
            int current = _view.ReviewTarget >= 0 ? _view.ReviewTarget : step > 0 ? -1 : _players;
            int next = current + step;
            if (next < 0)
            {
                next = _players - 1;
            }
            else if (next >= _players)
            {
                next = 0;
            }

            _view.SetReviewTarget(next);
            RefreshTarget();
        }

        private void RefreshControls()
        {
            int cam = _view != null ? _view.ReviewCamera : 0;
            for (int i = 0; i < _cameras.Length; i++)
            {
                _cameras[i].Background.color = i == cam ? UiTheme.Accent : UiTheme.Button;
                _cameras[i].Label.color = i == cam ? UiTheme.OnAccent : Color.white;
            }

            _play.Background.color = _playing && _direction > 0 ? UiTheme.Accent : UiTheme.Button;
            _play.Label.color = _playing && _direction > 0 ? UiTheme.OnAccent : Color.white;
            _reverse.Background.color = _playing && _direction < 0 ? UiTheme.Accent : UiTheme.Button;
            _reverse.Label.color = _playing && _direction < 0 ? UiTheme.OnAccent : Color.white;
            _pause.Background.color = !_playing ? UiTheme.Selected : UiTheme.Button;
            _help.text = Locale.Get(cam == MatchView.ReviewFree ? "rv.help_free" : "rv.help");
        }

        private void RefreshTarget()
        {
            int t = _view.ReviewTarget;
            _targetLabel.text = t == MatchView.ReviewBall ? Locale.Get("rv.target_ball")
                : t == MatchView.ReviewPoint ? Locale.Get("rv.target_point")
                : t >= 0 && t < _labels.Length ? _labels[t] : string.Empty;
            _ball.Background.color = t == MatchView.ReviewBall ? UiTheme.Accent : UiTheme.Button;
            _ball.Label.color = t == MatchView.ReviewBall ? UiTheme.OnAccent : Color.white;
        }

        private void RefreshTimeline(float position)
        {
            float u = _count > 1 ? position / (_count - 1) : 1f;
            float left = 960f - TrackWidth * 0.5f;
            ((RectTransform)_handle.transform).anchoredPosition = new Vector2(left + u * TrackWidth, TrackY);
            var fill = (RectTransform)_trackFill.transform;
            fill.sizeDelta = new Vector2(Mathf.Max(1f, u * TrackWidth), TrackHeight);
            fill.anchoredPosition = new Vector2(left + u * TrackWidth * 0.5f, TrackY);
            int tenths = Mathf.RoundToInt((position - (_count - 1)) / _tickRate * 10f);
            if (tenths != _shownTenths)
            {
                _shownTenths = tenths;
                _timeLabel.text = tenths == 0 ? Locale.Get("rv.now") : (tenths / 10f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";
            }
        }
    }
}
