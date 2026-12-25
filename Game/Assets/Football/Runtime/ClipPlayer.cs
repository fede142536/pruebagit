using UnityEngine;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// Reproduce las animaciones de fútbol (<see cref="AnimClips"/>) sobre los 20 huesos de un jugador. Elige el clip según lo que hace
    /// (reposo, caminar, trotar, correr, esprintar, patear, pasar, tirar, primer toque, cabezazo, barrida, tropiezo, saque de banda, estirada, achique,
    /// balón en las manos) y mezcla con fundido cada cambio, también desde y hacia la animación procedural (que sigue sirviendo para lo que no tiene clip:
    /// entrada de pie y festejo). Sin asignaciones por fotograma.
    /// </summary>
    public sealed class ClipPlayer
    {
        private const float BlendSeconds = 0.14f;
        // El motor suelta el balón en el primer instante del golpeo: el clip arranca cerca del golpe (le faltan estos segundos para el contacto) en vez de por el armado entero.
        private const float ContactLead = 0.03f, ContactSearchShare = 0.75f;
        private const float WalkBelow = 2.0f, JogBelow = 3.5f, RunBelow = 5.4f, Hysteresis = 0.35f;
        private const float WalkMinRate = 0.55f, WalkMaxRate = 1.25f, RunMinRate = 0.8f, RunMaxRate = 1.6f;
        private const float RunningShotSpeed = 3f;       // por encima, el tiro sale en carrera
        private const float HighDive = 1.5f;

        private enum Hold { None, Throw, Rush, Ball, Dance, Save }

        private readonly Transform[] _bones;
        private readonly Transform _pelvis;
        private readonly Vector3 _pelvisBind;
        private readonly bool _keeper;
        private readonly Quaternion[] _from = new Quaternion[SkinnedBodyGeometry.BoneCount];
        private readonly Quaternion[] _last = new Quaternion[SkinnedBodyGeometry.BoneCount];
        private const float ArmBlendSeconds = 0.18f;
        private static readonly int[] ArmBones = { (int)BodyBone.ShoulderL, (int)BodyBone.ElbowL, (int)BodyBone.WristL, (int)BodyBone.ShoulderR, (int)BodyBone.ElbowR, (int)BodyBone.WristR };
        private readonly Quaternion[] _arms = new Quaternion[ArmBones.Length];
        private float _armShare;
        private Vector3 _fromPelvis, _lastPelvis;
        private bool _hasLast;
        private readonly float _idlePhase;
        private float _blend = 1f;
        private AnimClip _clip;
        private float _time;
        private float _rate = 1f;
        private int _priority;
        private Hold _hold;
        private PlayerAction _lastAction;
        private AnimClip _idle, _keeperIdle, _walk, _jog, _run, _sprint, _kick, _shoot, _shootRun, _pass, _control, _header, _slide, _keeperKick;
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
        private int _band = -1; // 0 reposo, 1 caminata, 2 trote, 3 carrera, 4 esprint (con histéresis)

        // La estirada: en qué segundo del clip las manos llegan a una pelota alta y a una rasante, y cuánto avanza el cuerpo hacia adelante.
        private const float HighReachTime = 0.58f, LowReachTime = 0.82f, HighReach = 1.5f, LowReach = 0.3f, DiveForward = 0.3f;
        private const float FallenTime = 1.3f, GetUpRate = 2.2f;           // ya en el piso, se levanta un poco más rápido que en el clip
        private const float KneelReachTime = 0.72f;     // al cuerpo y rasante: baja con el cuerpo detrás de la pelota

        private const float KneelRest = 0.2f;          // segundos abajo, abrazando la pelota, antes de empezar a levantarse
        private float _kneltFor, _step;
        private bool _rose;                             // ya se levantó de esta atajada

        /// <summary>El arquero tiene la jugada cerca: espera en guardia. Con la pelota lejos se incorpora y espera parado.</summary>
        public bool Alert { get; set; } = true;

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
            // La mitad de los jugadores espera con la animación espejada, y cada uno la empieza en otro momento: no se mecen todos juntos.
            _idle = (personality & 1) != 0 ? AnimClips.Find("idle_mirror") ?? AnimClips.Find("idle") : AnimClips.Find("idle");
            _idlePhase = LivingPose.PhaseOf(personality);
            _keeperIdle = AnimClips.Find("keeper_idle") ?? _idle;
            _walk = AnimClips.Find("walk");
            _jog = AnimClips.Find("jog");
            _run = AnimClips.Find("run");
            _sprint = AnimClips.Find("sprint");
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
        /// pero mezclado con la pose anterior si hubo un cambio. Se llama al final de <see cref="PlayerModel.Pose"/>.
        /// </summary>
        public void Update(float deltaTime, PlayerAction action, float speed, bool diveRight, float diveHeight, bool holdingThrow, bool holdingBall)
        {
            if (_idle == null || deltaTime <= 0f)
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
                Choose(action, speed, diveRight, diveHeight, holdingThrow, holdingBall);
            }

            // Corriendo de festejo las piernas son las del clip y los brazos, los de la pose hecha a mano (entran y salen de a poco).
            _armShare = Mathf.MoveTowards(_armShare, CelebrationPoses.IsRun(action) ? 1f : 0f, deltaTime / ArmBlendSeconds);
            if (_clip != null)
            {
                Advance(deltaTime, speed);
                for (int k = 0; k < ArmBones.Length && _armShare > 0f; k++)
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

            if (_blend < 1f)
            {
                _blend = Mathf.Min(1f, _blend + deltaTime / BlendSeconds);
                float u = _blend * _blend * (3f - 2f * _blend);
                for (int i = 0; i < _bones.Length; i++)
                {
                    _bones[i].localRotation = Quaternion.Slerp(_from[i], _bones[i].localRotation, u);
                }

                _pelvis.localPosition = Vector3.Lerp(_fromPelvis, _pelvis.localPosition, u);
            }

            for (int i = 0; i < _bones.Length; i++)
            {
                _last[i] = _bones[i].localRotation;
            }

            _lastPelvis = _pelvis.localPosition;
            _hasLast = true;
        }

        private void Choose(PlayerAction action, float speed, bool diveRight, float diveHeight, bool holdingThrow, bool holdingBall)
        {
            bool edge = action != _lastAction;
            _lastAction = action;
            _rose &= action == PlayerAction.Save;
            _kneltFor = action == PlayerAction.Save && Kneeling && DiveIn <= 0f ? _kneltFor + _step : 0f;

            // Una pose sostenida sigue mientras siga vigente su estado.
            if (_clip != null && _clip.Hold && _time >= _clip.Length && !HoldStillValid(action, holdingThrow, holdingBall))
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

                    StartClip(gesture, gesture.Rate * rate, priority, Hold.None, start);
                    return;
                }
            }

            if (_clip != null && !_clip.Loop && !_clip.Hold)
            {
                return; // un gesto en curso se termina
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

            if (holdingBall && _holdBall != null)
            {
                KeepOrStart(_holdBall, Hold.Ball);
                return;
            }

            if (action == PlayerAction.Rush && _rush != null)
            {
                KeepOrStart(_rush, Hold.Rush);
                return;
            }

            if (action == PlayerAction.Tackle)
            {
                StartClip(null, 1f, 0, Hold.None); // sin clip: queda la procedural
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

            // Desplazamiento: reposo, caminata, trote, carrera o esprint según la velocidad (con histéresis).
            int band = BandFor(speed);
            AnimClip loco = band == 0 ? (_keeper && Alert ? _keeperIdle : _idle) : band == 1 ? _walk : band == 2 ? _jog : band == 3 ? _run : _sprint;
            if (loco == null)
            {
                loco = _idle;
            }

            if (_clip != loco || _hold != Hold.None)
            {
                StartClip(loco, 1f, 0, Hold.None, band == 0 ? _idlePhase * loco.Length : 0f);
            }
        }

        private bool HoldStillValid(PlayerAction action, bool holdingThrow, bool holdingBall)
        {
            switch (_hold)
            {
                case Hold.Throw: return holdingThrow;
                case Hold.Ball: return holdingBall;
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

        private int BandFor(float speed)
        {
            int band = _band;
            float walk = WalkBelow, jog = JogBelow, run = RunBelow;
            if (band < 0)
            {
                band = speed < 0.35f ? 0 : speed < walk ? 1 : speed < jog ? 2 : speed < run ? 3 : 4;
            }
            else
            {
                // Se cambia de banda solo al pasar el límite con un margen, para que no parpadee entre dos clips.
                if (band == 0 && speed > 0.45f) band = 1;
                else if (band >= 1 && speed < 0.25f) band = 0;
                if (band == 1 && speed > walk + Hysteresis) band = 2;
                else if (band == 2 && speed < walk - Hysteresis) band = 1;
                else if (band == 2 && speed > jog + Hysteresis) band = 3;
                else if (band == 3 && speed < jog - Hysteresis) band = 2;
                else if (band == 3 && speed > run + Hysteresis) band = 4;
                else if (band == 4 && speed < run - Hysteresis) band = 3;
            }

            _band = band;
            return band;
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
            if (_hasLast)
            {
                // Se mezcla desde la última pose que se vio.
                System.Array.Copy(_last, _from, _from.Length);
                _fromPelvis = _lastPelvis;
                _blend = 0f;
            }

            _clip = clip;
            _time = startTime;
            _rate = rate;
            _priority = priority;
            _hold = hold;
        }

        private void Advance(float deltaTime, float speed)
        {
            float rate = _rate;
            if (_clip.Loop && _clip.GroundSpeed > 0.5f)
            {
                // La cadencia de la zancada sigue a la velocidad del suelo, para que los pies no patinen.
                bool walking = _clip == _walk;
                rate = Mathf.Clamp(speed / _clip.GroundSpeed, walking ? WalkMinRate : RunMinRate, walking ? WalkMaxRate : RunMaxRate);
            }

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
            float f = _time * AnimClips.Fps;
            int frames = _clip.Frames;
            int i0 = Mathf.Min((int)f, frames - 1);
            float t = Mathf.Clamp01(f - i0);
            int i1 = i0 + 1;
            if (i1 >= frames)
            {
                i1 = _clip.Loop ? 0 : frames - 1;
            }

            Quaternion[] rotations = _clip.Rotations;
            int a = i0 * AnimClips.BoneCount, b = i1 * AnimClips.BoneCount;
            _bones[0].localRotation = Quaternion.identity;
            _bones[0].localPosition = Vector3.zero;
            for (int k = 0; k < AnimClips.BoneCount; k++)
            {
                _bones[k + 1].localRotation = Quaternion.Slerp(rotations[a + k], rotations[b + k], t);
            }

            Vector3 p = Vector3.Lerp(_clip.Pelvis[i0], _clip.Pelvis[i1], t);
            if (_clip == _diveRight || _clip == _diveLeft)
            {
                p.x = 0f; // el cuerpo ya lo lleva el motor: sumarle el salto del clip lo tiraba 2 m más allá de la pelota
                p.z *= DiveForward;
            }

            _pelvis.localPosition = _pelvisBind + p; // el vaivén y la altura de la cadera, en metros respecto del reposo
        }
    }
}
