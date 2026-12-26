using UnityEngine;

namespace Football.Game
{
    /// <summary>Un cambio para mostrar: quién sale y quién entra.</summary>
    public struct ChangePair
    {
        /// <summary>Lugar del jugador en el partido (el que entra ocupa el del que sale).</summary>
        public int Index;
        /// <summary>Dorsal del que sale y del que entra.</summary>
        public int OutNumber, InNumber;
        /// <summary>Nombre del que sale y del que entra.</summary>
        public string Out, In;
    }

    /// <summary>Tomas de un cambio.</summary>
    public enum ChangeShot
    {
        /// <summary>El cuarto árbitro levanta el cartel con los números; el que entra espera al lado.</summary>
        Board,
        /// <summary>El que sale llega a la línea, se chocan las manos y el que entra corre a la cancha.</summary>
        Crossing
    }

    /// <summary>
    /// Guion de los cambios: cuánto dura cada toma, dónde está cada uno y dónde va la cámara. Si son varios a la vez, el cartel pasa todos los números y se cruzan juntos, uno al lado del otro.
    /// Solo cuentas, en el plano del motor: no toca la escena ni reserva memoria.
    /// </summary>
    public readonly struct ChangeScript
    {
        private const float RightAngle = 90f;
        private readonly ChangeTuning _t;
        private readonly int _pairs;
        private readonly float _line, _side, _scale;
        private readonly bool _official, _board, _break;

        /// <summary>Arma el guion.</summary>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="pairs">Cuántos cambios se hacen juntos.</param>
        /// <param name="line">Y de la banda de los bancos (negativa).</param>
        /// <param name="side">De qué lado del medio está su banco: −1 o 1.</param>
        /// <param name="scale">Tamaño de las personas (1 = real).</param>
        /// <param name="official">Hay cuarto árbitro (en la cancha cerrada, no).</param>
        /// <param name="brief">Sin la toma del cartel.</param>
        /// <param name="atBreak">Se hicieron en el descanso: los que salieron ya no están.</param>
        public ChangeScript(ChangeTuning tuning, int pairs, float line, float side, float scale, bool official, bool brief, bool atBreak)
        {
            _t = tuning;
            _pairs = Mathf.Max(1, pairs);
            _line = line;
            _side = side;
            _scale = scale;
            _official = official;
            _board = official && !brief;
            _break = atBreak;
        }

        /// <summary>Lo que dura la toma del cartel (s).</summary>
        public float BoardSeconds => _board ? _t.BoardSeconds + _t.BoardEach * (_pairs - 1) : 0f;

        /// <summary>Lo que dura todo (s).</summary>
        public float Seconds => BoardSeconds + Meet(_pairs - 1) + _t.ShakeSeconds + _t.LeaveSeconds;

        /// <summary>Toma de un momento.</summary>
        /// <param name="time">Segundos desde que empezó.</param>
        /// <param name="into">Recibe los que lleva esa toma.</param>
        public ChangeShot At(float time, out float into)
        {
            bool crossing = time >= BoardSeconds;
            into = crossing ? time - BoardSeconds : time;
            return crossing ? ChangeShot.Crossing : ChangeShot.Board;
        }

        /// <summary>Cambio que muestra el cartel en este momento.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        public int OnBoard(ChangeShot shot, float into)
        {
            if (shot == ChangeShot.Board)
            {
                return Mathf.Clamp(into < _t.BoardSeconds ? 0 : 1 + (int)((into - _t.BoardSeconds) / _t.BoardEach), 0, _pairs - 1);
            }

            int pair = 0;
            while (pair < _pairs - 1 && into > Meet(pair) + _t.ShakeSeconds)
            {
                pair++;
            }

            return pair;
        }

        /// <summary>Segundos de la toma del cruce en que se encuentra una pareja.</summary>
        private float Meet(int pair) => (_break ? 0f : _t.WalkDistance / _t.WalkSpeed) + _t.PairDelay * pair;

        /// <summary>Dónde se para el cuarto árbitro.</summary>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        public Vector2 Official(out float heading)
        {
            heading = RightAngle;
            return new Vector2(_side * _t.Along, _line - _t.OfficialBack);
        }

        /// <summary>Dónde espera el que entra, del otro lado de la línea.</summary>
        private Vector2 Wait(int pair) => new Vector2(_side * (_t.Along + _t.LaneFrom + _t.LaneGap * pair), _line - _t.WaitBack);

        /// <summary>El que entra: espera, choca las manos y corre a la cancha.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="pair">Cambio.</param>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        /// <param name="speed">Recibe a qué velocidad va (m/s).</param>
        /// <param name="shake">Recibe si está chocando las manos.</param>
        public Vector2 In(ChangeShot shot, float into, int pair, out float heading, out float speed, out bool shake)
        {
            float since = shot == ChangeShot.Crossing ? into - Meet(pair) : -1f, run = since - (_break ? 0f : _t.ShakeSeconds);
            shake = !_break && since >= 0f && run < 0f;
            heading = RightAngle;
            speed = 0f;
            if (run <= 0f)
            {
                return Wait(pair);
            }

            heading = RightAngle + _side * _t.RunTurn; // hacia el medio de la cancha
            speed = Mathf.Min(_t.RunSpeed, _t.RunPush * run);
            float grown = _t.RunSpeed / _t.RunPush, gone = run < grown ? 0.5f * _t.RunPush * run * run : 0.5f * _t.RunSpeed * grown + _t.RunSpeed * (run - grown);
            return Wait(pair) + Toward(heading) * gone;
        }

        /// <summary>El que sale: llega aplaudiendo, choca las manos y se va hacia el banco.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="pair">Cambio.</param>
        /// <param name="at">Recibe el lugar.</param>
        /// <param name="heading">Recibe hacia dónde mira (grados del motor).</param>
        /// <param name="speed">Recibe a qué velocidad va (m/s).</param>
        /// <param name="shake">Recibe si está chocando las manos.</param>
        /// <returns>Falso si no se lo ve.</returns>
        public bool Out(ChangeShot shot, float into, int pair, out Vector2 at, out float heading, out float speed, out bool shake)
        {
            heading = -RightAngle;
            speed = 0f;
            shake = false;
            Vector2 meet = Wait(pair) + new Vector2(0f, _t.Apart * _scale);
            at = meet;
            if (_break || shot != ChangeShot.Crossing)
            {
                return false;
            }

            float since = into - Meet(pair);
            if (since < 0f)
            {
                heading = -RightAngle + _side * _t.WalkTurn;
                speed = _t.WalkSpeed;
                at = meet + Toward(heading) * (since * speed);
                return true;
            }

            float leaving = since - _t.ShakeSeconds;
            shake = leaving < 0f;
            if (leaving > 0f)
            {
                heading = -RightAngle + _side * _t.LeaveTurn; // hacia su banco, por el costado del que entró
                speed = _t.LeaveSpeed;
                at = meet + Toward(heading) * (leaving * speed);
            }

            return true;
        }

        private static Vector2 Toward(float heading) => new Vector2(Mathf.Cos(heading * Mathf.Deg2Rad), Mathf.Sin(heading * Mathf.Deg2Rad));

        /// <summary>Cámara de la toma: de cerca al cartel, y a la altura de los ojos, desde adentro de la cancha, en el cruce.</summary>
        /// <param name="shot">Toma.</param>
        /// <param name="into">Segundos que lleva.</param>
        /// <param name="position">Recibe dónde está la cámara.</param>
        /// <param name="lookAt">Recibe hacia dónde mira.</param>
        public void Camera(ChangeShot shot, float into, out Vector3 position, out Vector3 lookAt)
        {
            float near = _official ? 1f : _t.IndoorCamera, centre = _side * (_t.Along + _t.LaneFrom + _t.LaneGap * (_pairs - 1) * 0.5f), wide = 1f + _t.WidePerPair * (_pairs - 1);
            if (shot == ChangeShot.Board)
            {
                float u = Mathf.SmoothStep(0f, 1f, into / BoardSeconds), x = Mathf.Lerp(_side * _t.Along, centre, _t.BoardShare);
                position = new Vector3(x - _side * _t.BoardAside, _t.BoardHeight * _scale, _line + Mathf.Lerp(_t.BoardDistance, _t.BoardDistanceTo, u) * wide);
                lookAt = new Vector3(x, _t.BoardLook * _scale, _line);
                return;
            }

            float drift = Mathf.SmoothStep(0f, 1f, into / Mathf.Max(0.1f, Seconds - BoardSeconds));
            position = new Vector3(centre - _side * Mathf.Lerp(_t.CrossAside, _t.CrossAsideTo, drift) * near, _t.CrossHeight * _scale, _line + _t.CrossDistance * wide * near);
            lookAt = new Vector3(centre + _side * _t.CrossLookAside, _t.CrossLook * _scale, _line);
        }
    }
}
