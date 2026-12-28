using UnityEngine;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>Las tarjetas en la cancha: la toma del árbitro mostrándola y el expulsado que se va caminando.</summary>
    public sealed partial class MatchView
    {
        private static readonly Vector2 Nowhere = new Vector2(float.MaxValue, 0f);
        private const int CardSides = 4; // a cada lado del jugador y con la cámara de un lado o del otro

        private int _cardPlayer = -1;
        private float _cardTime;
        private bool _cardOn, _cardRed, _cardSecond;
        private Vector2 _cardSpot, _cardStand;
        private Vector3 _cardFrom, _cardTo;
        private float[] _offTime;       // segundos desde que lo echaron; sin empezar o ya afuera, negativo
        private Vector2[] _offAt;

        /// <summary>Se está viendo la toma de la tarjeta.</summary>
        public bool CardScene => _cardOn;

        /// <summary>El árbitro le muestra una tarjeta a un jugador: con el juego detenido, una toma corta de los dos; si dejó seguir, la levanta desde donde está.</summary>
        /// <param name="player">Índice del jugador en el motor.</param>
        /// <param name="red">Roja (si no, amarilla).</param>
        public void ShowCard(int player, bool red)
        {
            if (player < 0 || player >= _heads.Length)
            {
                return;
            }

            if (red)
            {
                if (_offTime == null)
                {
                    _offTime = new float[_players.Length];
                    _offAt = new Vector2[_players.Length];
                    for (int i = 0; i < _offTime.Length; i++)
                    {
                        _offTime[i] = -1f;
                    }
                }

                _offTime[player] = 0f;
                _offAt[player] = Nowhere; // se anota en el próximo cuadro
            }

            _cardSecond = red && _cardPlayer == player && !_cardRed && _cardTime <= 0f; // la amarilla de recién era la segunda
            _cardPlayer = player;
            _cardRed = red;
            _cardTime = 0f;
        }

        /// <summary>Termina la toma de la tarjeta (un toque la saltea).</summary>
        public void EndCardScene()
        {
            if (_cardOn)
            {
                SnapCamera();
                ShowMarks(true);
                _officials?.PutCardAway();
            }

            _cardOn = false;
            _cardPlayer = -1;
        }

        private void AdvanceCards(MatchSnapshot s, float deltaTime)
        {
            if (_offTime != null)
            {
                for (int i = 0; i < _offTime.Length; i++)
                {
                    if (_offTime[i] >= 0f && _offAt[i] == Nowhere)
                    {
                        _offAt[i] = new Vector2(s.PlayerX[i], s.PlayerY[i]);
                    }

                    _offTime[i] = _offTime[i] < 0f || Staged || _replayAngle != NoReplay ? -1f : _cardPlayer == i ? _offTime[i] : _offTime[i] + deltaTime;
                }
            }

            if (_cardPlayer < 0)
            {
                return;
            }

            if (s.Phase == MatchPhase.Review)
            {
                return; // la tarjeta que sale del VAR se muestra al terminar la revisión
            }

            CardTuning t = ViewTuning.Current.Cards;
            if (_officials == null || Staged || _changing || _review || _replayAngle != NoReplay || (_cardOn && s.Phase != MatchPhase.SetPiece))
            {
                EndCardScene();
                return;
            }

            _cardTime += deltaTime;
            if (!_cardOn && _cardTime >= t.Wait)
            {
                if (s.Phase != MatchPhase.SetPiece)
                {
                    _officials.ShowCard(CardAt(s), _officials.RefereeAt, _cardRed, _cardSecond, t.Seconds); // hubo ventaja: no se corta la jugada
                    _cardPlayer = -1;
                    return;
                }

                FrameTheCard(s, t);
                _officials.ShowCard(_cardStand, _cardSpot, _cardRed, _cardSecond, t.Seconds);
                _cardOn = true;
                ShowMarks(false);
            }
            else if (_cardOn && _cardTime >= t.Wait + t.Seconds)
            {
                EndCardScene();
            }
        }

        private Vector2 CardAt(MatchSnapshot s) => new Vector2(s.PlayerX[_cardPlayer], s.PlayerY[_cardPlayer]);

        // El árbitro a un costado y la cámara de frente a los dos, donde menos gente se cruce.
        private void FrameTheCard(MatchSnapshot s, CardTuning t)
        {
            Vector2 at = _cardStand = CardAt(s); // en la toma se queda donde estaba, aunque el motor ya lo mande a tomar distancia
            float best = float.MaxValue, inward = at.x > 0f ? -1f : 1f;
            for (int k = 0; k < CardSides; k++)
            {
                float side = k % 2 == 0 ? inward : -inward, depth = k < CardSides / 2 ? -1f : 1f;
                Vector2 spot = at + new Vector2(side * t.Gap, 0f), middle = (at + spot) * 0.5f, eye = middle + new Vector2(side * t.Aside, depth * t.Distance);
                float cost = k * 0.1f + Mathf.Max(0f, Mathf.Abs(eye.y) - _pitch.HalfWidth - t.Outside) * 10f;
                for (int i = 0; i < _players.Length; i++)
                {
                    if (i != _cardPlayer && !s.SentOff[i])
                    {
                        var p = new Vector2(s.PlayerX[i], s.PlayerY[i]);
                        cost += (Crosses(p, eye, at, t.Clear) ? 1f : 0f) + (Crosses(p, eye, spot, t.Clear) ? 1f : 0f);
                    }
                }

                if (cost < best)
                {
                    best = cost;
                    _cardSpot = spot;
                    _cardFrom = ToUnity(eye.x, eye.y, t.Height);
                    _cardTo = ToUnity(middle.x, middle.y, t.Look);
                }
            }
        }

        private static bool Crosses(Vector2 p, Vector2 from, Vector2 to, float clear)
        {
            Vector2 line = to - from;
            float along = Mathf.Clamp01(Vector2.Dot(p - from, line) / line.sqrMagnitude);
            return (from + line * along - p).sqrMagnitude < clear * clear;
        }

        private void CardCamera(out Vector3 position, out Vector3 lookAt)
        {
            float push = Mathf.Clamp01((_cardTime - ViewTuning.Current.Cards.Wait) / ViewTuning.Current.Cards.Seconds) * ViewTuning.Current.Cards.Push;
            position = Vector3.Lerp(_cardFrom, _cardTo, push);
            position.y = _cardFrom.y;
            lookAt = _cardTo;
            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
        }

        /// <summary>El que quedó entre la cámara y la tarjeta no se dibuja en esa toma.</summary>
        private bool HidesTheCard(int player, float x, float y)
        {
            if (!_cardOn || player == _cardPlayer)
            {
                return false;
            }

            var p = new Vector2(x, y);
            var eye = new Vector2(ToEngineX(_cardFrom), ToEngineY(_cardFrom));
            float clear = ViewTuning.Current.Cards.Clear;
            return Crosses(p, eye, _cardSpot, clear) || Crosses(p, eye, 2f * new Vector2(ToEngineX(_cardTo), ToEngineY(_cardTo)) - _cardSpot, clear);
        }

        /// <summary>Dónde está y cómo va el expulsado que todavía no salió de la cancha.</summary>
        /// <returns>Falso si ya se fue.</returns>
        private bool LeavePose(int i, out float x, out float y, out float heading, out float speed)
        {
            x = y = heading = speed = 0f;
            if (_offTime == null || _offTime[i] < 0f)
            {
                return false;
            }

            CardTuning t = ViewTuning.Current.Cards;
            Vector2 from = _offAt[i];
            float side = from.y >= 0f ? 1f : -1f;
            var line = new Vector2(Mathf.MoveTowards(from.x, 0f, t.LeaveAlong), side * (_pitch.HalfWidth + t.LeaveOutside));
            Vector2 way = line - from;
            float length = way.magnitude, done = _offTime[i] * t.LeaveSpeed;
            Vector2 at = done < length ? from + way * (done / length) : line + new Vector2(line.x > 0f ? length - done : done - length, 0f);
            bool turned = done >= length;
            if (turned && (done - length > t.LeaveMore || !_players[i].OnCamera))
            {
                _offTime[i] = -1f; // ya no está en el cuadro: se fue al vestuario
                return false;
            }

            x = at.x;
            y = at.y;
            heading = turned ? (line.x > 0f ? 180f : 0f) : Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
            speed = _offTime[i] > 0f ? t.LeaveSpeed : 0f;
            return true;
        }
    }
}
