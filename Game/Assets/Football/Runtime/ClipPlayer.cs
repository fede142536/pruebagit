using UnityEngine;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// Reproduce las animaciones de fútbol (<see cref="AnimClips"/>) sobre los 20 huesos de un jugador. El andar (reposo, caminata, trote, carrera, pique, pasos de costado y
    /// de espaldas) es una mezcla continua (<see cref="StrideBlend"/>); los gestos (patear, pasar, tirar, primer toque, cabezazo, barrida, tropiezo, saque de banda, estirada,
    /// achique, balón en las manos) se eligen según lo que hace. Cada cambio se empalma conservando el impulso (<see cref="PoseInertia"/>), también desde y hacia la animación
    /// procedural (que sigue sirviendo para lo que no tiene clip: entrada de pie y festejo). Sin asignaciones por fotograma.
    /// </summary>
    public sealed class ClipPlayer
    {
        // El motor suelta el balón en el primer instante del golpeo: el clip arranca cerca del golpe (le faltan estos segundos para el contacto) en vez de por el armado entero.
        private const float ContactLead = 0.03f, ContactSearchShare = 0.75f;
        private const float RunningShotSpeed = 3f;       // por encima, el tiro sale en carrera
        private const float HighDive = 1.5f;

        private enum Hold { None, Throw, Rush, Ball, Dance, Save }

        private readonly Transform[] _bones;
        private readonly Transform _pelvis;
        private readonly Vector3 _pelvisBind;
        private readonly bool _keeper;
        private static readonly AnimClip Strides = new AnimClip { Name = "andar", Loop = true, Frames = 1 }; // no es un clip: es la mezcla de StrideBlend
        private readonly StrideBlend _stride;
        private readonly PoseInertia _inertia = new PoseInertia();
        private readonly PoseMix _mix = new PoseMix();
        private readonly StrideTuning _tuning = ViewTuning.Current.Stride;
        private const float ArmBlendSeconds = 0.18f;
        private static readonly int[] ArmBones = { (int)BodyBone.ShoulderL, (int)BodyBone.ElbowL, (int)BodyBone.WristL, (int)BodyBone.ShoulderR, (int)BodyBone.ElbowR, (int)BodyBone.WristR };
        private readonly Quaternion[] _arms = new Quaternion[ArmBones.Length];
        private float _armShare;
        private bool _carrying, _carried;
        private AnimClip _clip;
        private float _time, _sinceStart;
        private float _jump; // cuánto despega en el cabezazo (m)
        private float _rate = 1f;
        private int _priority;
        private Hold _hold;
        private PlayerAction _lastAction;
        private AnimClip _keeperIdle, _kick, _shoot, _shootRun, _pass, _control, _header, _slide, _keeperKick;
        private AnimClip _diveRight, _diveLeft, _rush, _holdBall, _stumble, _throw, _throwHold;
        private AnimClip[] _dances;
        private int _favourite, _celebrations;      // cada jugador tiene su festejo preferido (según su número y su cara): lo repite y de vez en cuando cambia (solo visual)
        /// <summary>Verdadero para no reproducir clips y dejar la pose procedural (los jugadores formados y firmes en la presentación).</summary>
        public bool Suppress { get; set; }

        private const int FavouriteMix = 7, FavouriteRepeats = 2;   // el favorito se repite dos festejos y después pasa al siguiente baile
        // Bailes del festejo y desde qué segundo se reproduce cada uno: varios arrancan parados y el festejo dura poco.
        // El puño y el aplauso no están: a la distancia de la cámara parecían un jugador quieto.
        private static readonly string[] DanceNames = { "celebrate_gangnam", "celebrate_robot", "celebrate_wave", "celebrate_victory" };
        private static readonly float[] DanceStarts = { 0.2f, 1.4f, 0.2f, 0.1f };
        private static float[] _danceStarts = new float[0];
        private const float CelebrateStandSpeed = 1.2f; // por debajo, ya llegó y baila; por encima, todavía corre

        // La estirada: en qué segundo del clip las manos llegan a una pelota alta y a una rasante, y cuánto avanza el cuerpo hacia adelante.
        private const float HighReachTime = 0.58f, LowReachTime = 0.82f, HighReach = 1.5f, LowReach = 0.3f, DiveForward = 0.3f;
        private const float FallenTime = 1.3f, GetUpRate = 2.2f;           // ya en el piso, se levanta un poco más rápido que en el clip
        private const float KneelReachTime = 0.72f;     // al cuerpo y rasante: baja con el cuerpo detrás de la pelota

        private const float KneelRest = 0.2f;          // segundos abajo, abrazando la pelota, antes de empezar a levantarse
        private const float SmotherRest = 0.85f;       // segundos que pasa tirado a los pies del rival antes de empezar a levantarse
        private float _kneltFor, _step;
        private bool _rose;                             // ya se levantó de esta atajada

        /// <summary>El arquero tiene la jugada cerca: espera en guardia. Con la pelota lejos se incorpora y espera parado.</summary>
        public bool Alert { get; set; } = true;

        /// <summary>Está golpeado: renguea.</summary>
        public bool Injured { get; set; }

        /// <summary>Está esperando, caminando o corriendo (o en guardia): no hay un gesto en curso que ya lleve la cabeza y el tronco.</summary>
        public bool Moving => _clip != null && _clip.Loop && _hold == Hold.None;

        /// <summary>El arquero espera arrodillado una pelota baja al cuerpo, o ya la agarró y sigue abajo.</summary>
        public bool Kneeling { get; set; }

        /// <summary>Segundos que faltan para que la pelota pase por las manos del arquero que se lanza: el clip arranca para estar estirado justo ahí.</summary>
        public float DiveIn { get; set; }

        /// <summary>Crea el reproductor para un jugador.</summary>
        /// <param name="bones">Los 20 huesos del jugador (<see cref="BodyBone"/>).</param>
        /// <param name="keeper">Es arquero.</param>
        /// <param name="personality">Número que identifica al jugador (su dorsal y su cara): decide cuál es su festejo preferido.</param>
        public ClipPlayer(Transform[] bones, bool keeper, int personality = 0)
        {
            _favourite = System.Math.Abs(personality * FavouriteMix);
            _bones = bones;
            _pelvis = bones[(int)BodyBone.Pelvis];
            _pelvisBind = _pelvis.localPosition;
            _keeper = keeper;
            _stride = new StrideBlend(keeper, personality);
            _keeperIdle = AnimClips.Find("keeper_idle") ?? _stride.Idle;
            _kick = AnimClips.Find("kick");
            _keeperKick = AnimClips.Find("keeper_kick");
            _shoot = AnimClips.Find("shoot");
            _shootRun = AnimClips.Find("shoot_run") ?? _shoot;
            _pass = AnimClips.Find("pass");
            _control = AnimClips.Find("control");
            _header = AnimClips.Find("header");
            _slide = AnimClips.Find("slide");
            _diveRight = AnimClips.Find("dive_right");
            _diveLeft = AnimClips.Find("dive_left");
            _rush = AnimClips.Find("rush");
            _holdBall = AnimClips.Find("hold");
            _stumble = AnimClips.Find("stumble");
            _throw = AnimClips.Find("throw");
            _throwHold = AnimClips.Find("throw_hold");
            var dances = new System.Collections.Generic.List<AnimClip>();
            var starts = new System.Collections.Generic.List<float>();
            for (int i = 0; i < DanceNames.Length; i++)
            {
                AnimClip dance = AnimClips.Find(DanceNames[i]);
                if (dance != null)
                {
                    dances.Add(dance);
                    starts.Add(DanceStarts[i]);
                }
            }

            _dances = dances.ToArray();
            _danceStarts = starts.ToArray();
        }

        /// <summary>Acciones que solo existen como pose procedural (no hay clip): se suelta cualquier clip para que se vean.</summary>
        private static bool ProceduralOnly(PlayerAction action)
        {
            switch (action)
            {
                case PlayerAction.Feint: case PlayerAction.StepOver: case PlayerAction.Roulette: case PlayerAction.Charge: case PlayerAction.Shield:
                case PlayerAction.Dejected: case PlayerAction.Protest: case PlayerAction.Hurt: case PlayerAction.ShowCard:
                    return true;
                default:
                    return CelebrationPoses.IsStill(action);
            }
        }

        /// <summary>
        /// Avanza un fotograma y deja puestos los huesos: con un clip, lo que dice la animación; sin clip, lo que dejó la animación procedural,
        /// empalmado con la pose anterior si hubo un cambio. Se llama al final de <see cref="PlayerModel.Pose"/>.
        /// </summary>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        /// <param name="action">Acción visible.</param>
        /// <param name="speed">Rapidez (m/s).</param>
        /// <param name="moveYaw">Hacia dónde se mueve respecto de hacia dónde mira el cuerpo (grados, positivo a la derecha).</param>
        /// <param name="spin">Giro del cuerpo (grados por segundo).</param>
        /// <param name="diveRight">Se estira hacia su derecha.</param>
        /// <param name="diveHeight">Altura de la pelota en la estirada o en el cabezazo (m).</param>
        /// <param name="holdingThrow">Espera para sacar de banda.</param>
        /// <param name="holdingBall">Arquero con la pelota en las manos.</param>
        public void Update(float deltaTime, PlayerAction action, float speed, float moveYaw, float spin, bool diveRight, float diveHeight, bool holdingThrow, bool holdingBall)
        {
            if (!_stride.Available || deltaTime <= 0f)
            {
                return; // sin animaciones: queda la procedural
            }

            if (Suppress || ProceduralOnly(action))
            {
                // Pose hecha a mano (firmes de la presentación): se suelta el clip y queda la procedural, mezclada desde la última pose.
                if (_clip != null)
                {
                    StartClip(null, 1f, 0, Hold.None);
                }
            }
            else
            {
                _step = deltaTime;
                Choose(action, speed, diveRight, diveHeight, holdingThrow);
            }

            _sinceStart += deltaTime;
            _stride.Advance(deltaTime, speed, moveYaw, spin, Alert, Injured); // sigue corriendo por debajo de los gestos: al terminar, el pie que toca es el que tocaba
            // Corriendo de festejo las piernas son las del clip y los brazos, los de la pose hecha a mano (entran y salen de a poco). El arquero con la pelota
            // en las manos también camina con las piernas de siempre: del clip que la abraza solo salen los brazos.
            _carrying = holdingBall && _holdBall != null && _clip == Strides;
            _armShare = Mathf.MoveTowards(_armShare, CelebrationPoses.IsRun(action) || _carrying ? 1f : 0f, deltaTime / ArmBlendSeconds);
            if (_clip != null)
            {
                Advance(deltaTime);
                if (_carrying)
                {
                    _mix.Clear();
                    _mix.Add(_holdBall, ClipCurve.At(_holdBall, _holdBall.Length * AnimClips.Fps), 1f);
                    _mix.Write(_bones);
                }

                // Al soltarla quedan los últimos brazos con que la abrazaba mientras se mezclan con los de la carrera.
                _carried = _carrying || (_carried && _armShare > 0f && !CelebrationPoses.IsRun(action));
                for (int k = 0; k < ArmBones.Length && _armShare > 0f && (_carrying || !_carried); k++)
                {
                    _arms[k] = _bones[ArmBones[k]].localRotation;
                }

                Apply();
                for (int k = 0; k < ArmBones.Length && _armShare > 0f; k++)
                {
                    Transform bone = _bones[ArmBones[k]];
                    bone.localRotation = Quaternion.Slerp(bone.localRotation, _arms[k], _armShare);
                }
            }

            _inertia.Apply(_bones, deltaTime);
        }

        private void Choose(PlayerAction action, float speed, bool diveRight, float diveHeight, bool holdingThrow)
        {
            bool edge = action != _lastAction;
            _lastAction = action;
            _rose &= action == PlayerAction.Save || (action == PlayerAction.Rush && !edge);
            _kneltFor = action == PlayerAction.Rush || (action == PlayerAction.Save && Kneeling && DiveIn <= 0f) ? _kneltFor + _step : 0f;

            // Una pose sostenida sigue mientras siga vigente su estado.
            if (_clip != null && _clip.Hold && _time >= _clip.Length && !HoldStillValid(action, holdingThrow))
            {
                StartClip(null, 1f, 0, Hold.None);
            }

            if (_clip != null && !_clip.Loop && !_clip.Hold && _time >= _clip.Length)
            {
                StartClip(null, 1f, 0, Hold.None); // terminó el gesto
            }

            // Gestos que arrancan al cambiar la acción (el de mayor prioridad gana).
            if (edge)
            {
                AnimClip gesture = null;
                int priority = 0;
                float rate = 1f;
                switch (action)
                {
                    case PlayerAction.Dive: gesture = diveRight ? _diveRight : _diveLeft; priority = 3; break;
                    case PlayerAction.Slide: gesture = _slide; priority = 2; break;
                    case PlayerAction.Stumble: gesture = _stumble; priority = 2; break;
                    // El arquero saca con su patada de arquero (saque de arco, despeje); los demás, la suya.
                    case PlayerAction.Kick: gesture = _keeper && _keeperKick != null ? _keeperKick : _kick; priority = 1; break;
                    case PlayerAction.Pass: gesture = _pass; priority = 1; break; // un pase corto del arquero es un toque con el pie, no su patada de arquero
                    case PlayerAction.Shoot: gesture = _keeper && _keeperKick != null ? _keeperKick : speed > RunningShotSpeed ? _shootRun : _shoot; priority = 1; break;
                    case PlayerAction.Control: gesture = _control; priority = 1; break;
                    case PlayerAction.Header: gesture = _header; priority = 1; break;
                    case PlayerAction.ThrowIn: gesture = _throw; priority = 1; break;
                }

                if (gesture != null && (priority >= _priority || _clip == null || _clip.Loop || _clip.Hold))
                {
                    bool strike = action == PlayerAction.Kick || action == PlayerAction.Pass || action == PlayerAction.Shoot;
                    float start = strike ? Mathf.Max(0f, ContactOf(gesture) - ContactLead * gesture.Rate * rate) : 0f;
                    if (action == PlayerAction.Dive)
                    {
                        float reachTime = Mathf.Lerp(LowReachTime, HighReachTime, Mathf.InverseLerp(LowReach, HighReach, diveHeight));
                        start = Mathf.Max(0f, reachTime - Mathf.Max(0f, DiveIn) * gesture.Rate * rate);
                    }

                    _jump = Mathf.Clamp(diveHeight - _tuning.HeaderStand, 0f, _tuning.HeaderJumpMax);
                    StartClip(gesture, gesture.Rate * rate, priority, Hold.None, start);
                    return;
                }
            }

            // Un gesto en curso se termina; el que lo hace corriendo vuelve antes a la carrera, para que los pies no patinen mientras acompaña.
            if (_clip != null && !_clip.Loop && !_clip.Hold && (_priority != 1 || speed < _tuning.GestureMoveSpeed || _sinceStart < _tuning.GestureMinSeconds))
            {
                return;
            }

            if (action == PlayerAction.Save)
            {
                // Le viene al cuerpo: la espera en guardia o, si es baja, se arrodilla a taparla. Las manos las lleva a la pelota PlayerModel.ReachFor.
                bool kneel = Kneeling && _rush != null && !_rose;
                AnimClip guard = kneel ? _rush : _keeperIdle;
                if (kneel && _kneltFor > KneelRest && _diveLeft != null)
                {
                    _rose = true;
                    StartClip(_diveLeft, _diveLeft.Rate, 0, Hold.None, FallenTime); // se levanta como después de una estirada: ya está recostado para ese lado
                    return;
                }

                if (_clip != guard)
                {
                    StartClip(guard, guard.Rate, 0, kneel ? Hold.Save : Hold.None, kneel ? Mathf.Max(0f, KneelReachTime - Mathf.Max(0f, DiveIn) * guard.Rate) : 0f);
                }

                return;
            }

            // Estados sostenidos.
            if (holdingThrow && _throwHold != null)
            {
                KeepOrStart(_throwHold, Hold.Throw);
                return;
            }

            if (action == PlayerAction.Rush && _rush != null && !_rose)
            {
                // Se tiró a los pies: una sola vez y en el lugar; después se levanta como de una estirada.
                if (_kneltFor > SmotherRest && _diveLeft != null)
                {
                    _rose = true;
                    StartClip(_diveLeft, _diveLeft.Rate, 0, Hold.None, FallenTime);
                    return;
                }

                KeepOrStart(_rush, Hold.Rush);
                return;
            }

            if (action == PlayerAction.Tackle)
            {
                if (_clip != null)
                {
                    StartClip(null, 1f, 0, Hold.None); // sin clip: queda la procedural
                }

                return;
            }

            if (action == PlayerAction.Celebrate && speed <= CelebrateStandSpeed && _dances.Length > 0)
            {
                if (_hold != Hold.Dance)
                {
                    int pick = (_favourite + _celebrations++ / FavouriteRepeats) % _dances.Length; // llegó: baila (todavía corriendo, sigue la carrera)
                    StartClip(_dances[pick], _dances[pick].Rate, 0, Hold.Dance, _danceStarts[pick]);
                }

                return;
            }

            if (_clip != Strides || _hold != Hold.None)
            {
                StartClip(Strides, 1f, 0, Hold.None);
            }
        }

        private bool HoldStillValid(PlayerAction action, bool holdingThrow)
        {
            switch (_hold)
            {
                case Hold.Throw: return holdingThrow;
                case Hold.Rush: return action == PlayerAction.Rush;
                case Hold.Save: return action == PlayerAction.Save;
                case Hold.Dance: return action == PlayerAction.Celebrate;
                default: return false;
            }
        }

        private void KeepOrStart(AnimClip clip, Hold hold)
        {
            if (_clip != clip)
            {
                StartClip(clip, clip.Rate, 0, hold);
            }
        }

        /// <summary>Segundo del clip en que la pierna pega al balón: donde la cadera y la rodilla de una pierna giran más rápido (en el primer tramo, antes del acompañamiento).</summary>
        private static float ContactOf(AnimClip clip)
        {
            if (clip.ContactTime >= 0f)
            {
                return clip.ContactTime;
            }

            int frames = clip.Frames, limit = Mathf.Max(2, (int)(frames * ContactSearchShare));
            int hipL = (int)BodyBone.HipL - 1, kneeL = (int)BodyBone.KneeL - 1, hipR = (int)BodyBone.HipR - 1, kneeR = (int)BodyBone.KneeR - 1;
            float best = -1f;
            int bestFrame = 0;
            for (int f = 1; f < limit; f++)
            {
                int a = (f - 1) * AnimClips.BoneCount, b = f * AnimClips.BoneCount;
                float left = Quaternion.Angle(clip.Rotations[a + hipL], clip.Rotations[b + hipL]) + Quaternion.Angle(clip.Rotations[a + kneeL], clip.Rotations[b + kneeL]);
                float right = Quaternion.Angle(clip.Rotations[a + hipR], clip.Rotations[b + hipR]) + Quaternion.Angle(clip.Rotations[a + kneeR], clip.Rotations[b + kneeR]);
                float speed = Mathf.Max(left, right);
                if (speed > best)
                {
                    best = speed;
                    bestFrame = f;
                }
            }

            clip.ContactTime = bestFrame / AnimClips.Fps;
            return clip.ContactTime;
        }

        private void StartClip(AnimClip clip, float rate, int priority, Hold hold, float startTime = 0f)
        {
            _inertia.Splice(priority == 1 ? _tuning.StrikeRate : priority > 1 ? _tuning.GestureRate : _tuning.SpliceRate); // un golpe entra rápido; tirarse o volver a correr, más suave
            _clip = clip;
            _time = startTime;
            _sinceStart = 0f;
            _rate = rate;
            _priority = priority;
            _hold = hold;
        }

        private void Advance(float deltaTime)
        {
            float rate = _rate;
            if ((_clip == _diveRight || _clip == _diveLeft) && _time > FallenTime)
            {
                rate = GetUpRate;
            }

            _time += deltaTime * rate;
            float length = _clip.Length;
            if (_clip.Loop)
            {
                _time = Mathf.Repeat(_time, length);
            }
            else if (_time > length)
            {
                _time = length;
            }
        }

        private void Apply()
        {
            _bones[0].localRotation = Quaternion.identity;
            _bones[0].localPosition = Vector3.zero;
            if (_clip == Strides)
            {
                _pelvis.localPosition = _pelvisBind + _stride.Apply(_bones);
                return;
            }

            ClipCurve curve = ClipCurve.At(_clip, _time * AnimClips.Fps);
            _mix.Clear();
            _mix.Add(_clip, curve, 1f);
            _mix.Write(_bones);
            Vector3 p = curve.Pelvis(_clip);
            if (_clip == _diveRight || _clip == _diveLeft)
            {
                p.x = 0f; // el cuerpo ya lo lleva el motor: sumarle el salto del clip lo tiraba 2 m más allá de la pelota
                p.z *= DiveForward;
            }

            if (_clip == _header)
            {
                float air = Mathf.Clamp01((_sinceStart - _tuning.HeaderTakeOff) / _tuning.HeaderAir);
                p.y += _jump * 4f * air * (1f - air); // la animación cabecea parada: el salto, lo que falte hasta la pelota
            }

            _pelvis.localPosition = _pelvisBind + p; // el vaivén y la altura de la cadera, en metros respecto del reposo
        }
    }
}
