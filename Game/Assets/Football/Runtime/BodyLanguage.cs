using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El porte de los jugadores durante el partido: hacia dónde ponen el cuerpo mientras se mueven (el que defiende retrocede y va de costado sin sacarle los ojos a la
    /// pelota; el que ataca se perfila), quién marca agazapado y qué hace con las manos el que espera o el que quiere que se la den. Es solo imagen: no cambia lo que decide el
    /// motor. Sin asignaciones por fotograma. Los números están en <c>view_tuning.json</c> (<c>Bearing</c>).
    /// </summary>
    public sealed class BodyLanguage
    {
        private const float FullTurn = 360f, StillSpeed = 0.35f, MatchMinutes = 90f, Never = -1f;

        private readonly int _perTeam;
        private readonly float[] _body, _share, _pace, _idle, _until;
        private readonly int[] _turns;
        private readonly bool[] _facing, _known;
        private readonly Posture[] _posture;
        private readonly BearingTuning _tuning = ViewTuning.Current.Bearing;
        private int _attack = -1, _asker = -1;
        private float _clock, _nextAsk;

        /// <summary>Crea el porte de los dos equipos.</summary>
        /// <param name="players">Cantidad de jugadores en la cancha.</param>
        /// <param name="perTeam">Jugadores por equipo.</param>
        public BodyLanguage(int players, int perTeam)
        {
            _perTeam = perTeam;
            _body = new float[players];
            _share = new float[players];
            _pace = new float[players];
            _known = new bool[players];
            _idle = new float[players];
            _until = new float[players];
            _turns = new int[players];
            _facing = new bool[players];
            _posture = new Posture[players];
        }

        /// <summary>Qué hace un jugador con las manos.</summary>
        /// <param name="player">Índice del jugador.</param>
        public Posture PostureOf(int player) => _posture[player];

        /// <summary>Cansancio visible en este momento del partido (0 a 1).</summary>
        /// <param name="s">Estado del partido.</param>
        public static float TiredAt(MatchSnapshot s) => Mathf.Clamp01(s.Minute / MatchMinutes);

        /// <summary>Decide una vez por fotograma los gestos de todos.</summary>
        /// <param name="s">Estado del partido.</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        public void Update(MatchSnapshot s, float deltaTime)
        {
            _clock += deltaTime;
            _attack = s.OwnerIndex >= 0 ? TeamOf(s.OwnerIndex) : _attack;
            for (int i = 0; i < _posture.Length; i++)
            {
                _idle[i] = Waiting(s, i) ? _idle[i] + deltaTime : 0f;
                if (_posture[i] != Posture.AskForBall)
                {
                    Rest(s, i);
                }
            }

            AskForBall(s);
        }

        /// <summary>
        /// Rapidez con la que mueve las piernas: la del motor, salvo que el cuerpo no esté avanzando (empuja contra otro jugador): ahí no corre en el lugar.
        /// </summary>
        /// <param name="player">Índice del jugador.</param>
        /// <param name="previous">Estado anterior (un paso del motor antes).</param>
        /// <param name="current">Estado actual.</param>
        /// <param name="speed">Rapidez que informa el motor (m/s).</param>
        /// <param name="tickRate">Pasos del motor por segundo.</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        /// <returns>Rapidez para mostrar (m/s).</returns>
        public float Pace(int player, MatchSnapshot previous, MatchSnapshot current, float speed, float tickRate, float deltaTime)
        {
            if (!Free(current.PlayerAction[player]) || previous.CutCount != current.CutCount || previous.Tick == current.Tick)
            {
                return speed;
            }

            float x = current.PlayerX[player] - previous.PlayerX[player], y = current.PlayerY[player] - previous.PlayerY[player];
            float advanced = Mathf.Sqrt(x * x + y * y) * tickRate / Mathf.Max(1, current.Tick - previous.Tick);
            _pace[player] = Mathf.Lerp(_pace[player], advanced, 1f - Mathf.Exp(-_tuning.PaceRate * deltaTime));
            return Mathf.Min(speed, Mathf.Max(advanced, _pace[player]) * _tuning.PaceSlack);
        }

        /// <summary>Hacia dónde pone el cuerpo un jugador que se mueve.</summary>
        /// <param name="player">Índice del jugador.</param>
        /// <param name="s">Estado del partido.</param>
        /// <param name="heading">Hacia dónde se mueve (grados del plano del motor).</param>
        /// <param name="speed">Rapidez (m/s).</param>
        /// <param name="toBall">Hacia dónde está la pelota (grados del plano del motor).</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        /// <returns>Hacia dónde mira el cuerpo (grados del plano del motor).</returns>
        public float Face(int player, MatchSnapshot s, float heading, float speed, float toBall, float deltaTime)
        {
            BearingTuning t = _tuning;
            bool controlled = s.ControlledHome == player || s.ControlledAway == player, keeper = player % _perTeam == 0;
            float limit = controlled ? (_facing[player] ? t.ControlledFaceUntil : t.ControlledFaceBelow) : _facing[player] ? t.FaceUntil : t.FaceBelow;
            _facing[player] = s.Shuffling[player] || (s.OwnerIndex != player && speed < limit && Free(s.PlayerAction[player]));
            float wanted = _facing[player] ? toBall : heading;
            if (_facing[player] && !keeper && TeamOf(player) == _attack && speed > StillSpeed)
            {
                // El que ataca no corre de espaldas: se perfila hasta donde da el cuerpo, siempre por el mismo hombro.
                float turned = Mathf.DeltaAngle(heading, _body[player]);
                wanted = heading + Mathf.Clamp(turned + Mathf.DeltaAngle(turned, toBall - heading), -t.OpenBody, t.OpenBody);
            }

            _body[player] = _known[player] ? _body[player] : wanted;
            _known[player] = true;
            float step = Mathf.DeltaAngle(_body[player], wanted) * (1f - Mathf.Exp(-t.FaceRate * deltaTime)), most = t.FaceMaxTurn * deltaTime;
            _body[player] = Mathf.Repeat(_body[player] + Mathf.Clamp(step, -most, most), FullTurn);
            _share[player] = Mathf.MoveTowards(_share[player], _facing[player] ? 1f : 0f, deltaTime / t.FaceSeconds);
            return Mathf.LerpAngle(heading, _body[player], Mathf.SmoothStep(0f, 1f, _share[player])); // corriendo a fondo, el cuerpo va exactamente hacia donde corre
        }

        /// <summary>Marca de cerca al que lleva la pelota.</summary>
        /// <param name="player">Índice del jugador.</param>
        /// <param name="s">Estado del partido.</param>
        /// <param name="speed">Rapidez (m/s).</param>
        public bool Guards(int player, MatchSnapshot s, float speed)
        {
            int owner = s.OwnerIndex;
            return owner >= 0 && s.Phase == MatchPhase.Playing && TeamOf(owner) != TeamOf(player) && player % _perTeam != 0 && speed < _tuning.GuardSpeed
                && Distance(s, player, owner) < _tuning.GuardDistance;
        }

        private int TeamOf(int player) => player < _perTeam ? 0 : 1;

        private static bool Free(PlayerAction action) => action == PlayerAction.Idle || action == PlayerAction.Run || action == PlayerAction.Sprint;

        private static float Distance(MatchSnapshot s, int a, int b)
        {
            float x = s.PlayerX[a] - s.PlayerX[b], y = s.PlayerY[a] - s.PlayerY[b];
            return Mathf.Sqrt(x * x + y * y);
        }

        /// <summary>Está parado sin nada que hacer: con el juego detenido, o con la pelota lejos.</summary>
        private bool Waiting(MatchSnapshot s, int i)
        {
            if (s.PlayerSpeed[i] > StillSpeed || s.PlayerAction[i] != PlayerAction.Idle || s.OwnerIndex == i || s.TakerIndex == i || s.SentOff[i])
            {
                return false;
            }

            float x = s.PlayerX[i] - s.BallX, y = s.PlayerY[i] - s.BallY;
            return s.Phase != MatchPhase.Playing || x * x + y * y > _tuning.BallFar * _tuning.BallFar;
        }

        /// <summary>El que espera hace un rato se lleva las manos a la cintura, o a las rodillas si ya está cansado; un compañero acomoda a los demás antes de una pelota parada.</summary>
        private void Rest(MatchSnapshot s, int i)
        {
            if (_idle[i] <= 0f)
            {
                _posture[i] = Posture.None;
                _until[i] = Never;
                return;
            }

            float mood = LivingPose.PhaseOf(i * 7 + _turns[i] * 5 + 3);
            if (_until[i] < 0f)
            {
                _until[i] = _clock + _tuning.IdleSeconds * (0.5f + mood); // cada uno espera lo suyo antes del primer gesto
                return;
            }

            if (_clock < _until[i])
            {
                return;
            }

            bool resting = _posture[i] != Posture.None;
            _turns[i]++;
            _until[i] = _clock + (resting ? _tuning.PauseSeconds : _tuning.HoldSeconds) * (0.5f + mood);
            _posture[i] = resting ? Posture.None : Pick(s, i, LivingPose.PhaseOf(i * 13 + _turns[i] * 3 + 1));
        }

        private Posture Pick(MatchSnapshot s, int i, float mood)
        {
            if (i % _perTeam == 0)
            {
                return s.Phase == MatchPhase.SetPiece ? Posture.Point : Posture.Clap; // el arquero ordena la defensa o alienta
            }

            if (s.Phase == MatchPhase.SetPiece && mood > 1f - _tuning.OrganiseShare)
            {
                return mood > 1f - _tuning.OrganiseShare * 0.5f ? Posture.Point : Posture.Clap;
            }

            return mood < TiredAt(s) * _tuning.TiredKnees ? Posture.HandsOnKnees : Posture.HandsOnHips;
        }

        /// <summary>Cada tanto, el compañero mejor desmarcado levanta el brazo para que se la den (de a uno).</summary>
        private void AskForBall(MatchSnapshot s)
        {
            BearingTuning t = _tuning;
            if (_asker >= 0)
            {
                bool still = s.OwnerIndex >= 0 && s.OwnerIndex != _asker && TeamOf(s.OwnerIndex) == TeamOf(_asker) && Free(s.PlayerAction[_asker]) && s.Phase == MatchPhase.Playing;
                if (still && _clock < _nextAsk)
                {
                    return;
                }

                _posture[_asker] = Posture.None;
                _asker = -1;
                _nextAsk = _clock + t.AskPause;
                return;
            }

            int owner = s.OwnerIndex;
            if (_clock < _nextAsk || owner < 0 || s.Phase != MatchPhase.Playing)
            {
                return;
            }

            float best = t.AskFree;
            int first = TeamOf(owner) * _perTeam;
            for (int i = first + 1; i < first + _perTeam && i < _posture.Length; i++)
            {
                float distance = Distance(s, i, owner);
                if (i == owner || s.SentOff[i] || distance < t.AskNear || distance > t.AskFar || !Free(s.PlayerAction[i]) || s.ControlledHome == i || s.ControlledAway == i)
                {
                    continue;
                }

                float free = float.MaxValue;
                int rival = _perTeam - first; // el otro equipo
                for (int j = rival; j < rival + _perTeam && j < _posture.Length; j++)
                {
                    free = s.SentOff[j] ? free : Mathf.Min(free, Distance(s, i, j));
                }

                if (free > best)
                {
                    best = free;
                    _asker = i;
                }
            }

            if (_asker >= 0)
            {
                _posture[_asker] = Posture.AskForBall;
                _nextAsk = _clock + t.AskSeconds;
            }
            else
            {
                _nextAsk = _clock + t.AskPause * 0.5f; // nadie solo: vuelve a mirar en un rato
            }
        }
    }
}
