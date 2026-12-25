using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El andar de un jugador a cualquier velocidad y hacia cualquier lado. En vez de saltar de una animación a otra mezcla las vecinas (reposo, caminata, trote, carrera y pique;
    /// hacia atrás, trote y carrera de espaldas) con el mismo pie apoyado en todas: la zancada crece y se acorta sin cortes, y la cadencia sale de lo que avanza el cuerpo, así los
    /// pies no patinan. Si no va hacia donde mira, la cadera apunta las piernas al camino y el tronco se destuerce para seguir de frente a la jugada. Cada jugador tiene su zancada.
    /// Sin asignaciones por fotograma. Los números están en <c>view_tuning.json</c> (<c>Stride</c>).
    /// </summary>
    public sealed class StrideBlend
    {
        private enum Gait { Idle, Guard, Limp, Walk, Jog, Run, Sprint, JogBack, RunBack, Count }

        private static readonly string[] ClipNames = { "idle", "keeper_idle", "injured_walk", "walk", "jog", "run", "sprint", "jog_back", "run_back" };
        private const int Floats = AnimClips.BoneCount * 4;
        private const float StanceCentre = 0.5f, Tiny = 1e-4f, HalfTurn = 180f, SpineShare = 0.45f;

        private readonly AnimClip[] _clips = new AnimClip[(int)Gait.Count];
        private readonly float[] _weights = new float[(int)Gait.Count];
        private readonly float[] _mix = new float[Floats];
        private readonly StrideTuning _tuning = ViewTuning.Current.Stride;
        private readonly float _style, _idlePhase;
        private readonly bool _keeper;
        private float _cycle, _idleTime, _pace, _hips, _back, _guard, _limp;
        private bool _started, _backward;

        /// <summary>Hay animaciones suficientes para andar.</summary>
        public bool Available => _clips[(int)Gait.Idle] != null && _clips[(int)Gait.Walk] != null && _clips[(int)Gait.Jog] != null && _clips[(int)Gait.Run] != null && _clips[(int)Gait.Sprint] != null;

        /// <summary>Animación con la que espera parado.</summary>
        public AnimClip Idle => _clips[(int)Gait.Idle];

        /// <summary>Crea el andar de un jugador.</summary>
        /// <param name="keeper">Es arquero: con la jugada cerca espera en guardia.</param>
        /// <param name="personality">Número que identifica al jugador: decide el largo de su zancada y en qué momento del reposo empieza.</param>
        public StrideBlend(bool keeper, int personality)
        {
            _keeper = keeper;
            _idlePhase = LivingPose.PhaseOf(personality);
            _style = LivingPose.PhaseOf(personality * 3 + 1) * 2f - 1f;
            _cycle = _idlePhase;
            for (int i = 0; i < _clips.Length; i++)
            {
                _clips[i] = AnimClips.Find(ClipNames[i]);
            }

            // La mitad de los jugadores espera con la animación espejada: no se mecen todos para el mismo lado.
            _clips[(int)Gait.Idle] = (personality & 1) != 0 ? AnimClips.Find("idle_mirror") ?? _clips[(int)Gait.Idle] : _clips[(int)Gait.Idle];
        }

        /// <summary>Avanza la zancada un fotograma.</summary>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        /// <param name="speed">Rapidez (m/s).</param>
        /// <param name="moveYaw">Hacia dónde se mueve respecto de hacia dónde mira el cuerpo (grados, positivo a la derecha; 180 = de espaldas).</param>
        /// <param name="spin">Giro del cuerpo (grados por segundo): el que gira parado mueve los pies.</param>
        /// <param name="alert">El arquero tiene la jugada cerca.</param>
        /// <param name="injured">Está golpeado: camina rengueando.</param>
        public void Advance(float deltaTime, float speed, float moveYaw, float spin, bool alert, bool injured)
        {
            StrideTuning t = _tuning;
            speed = Mathf.Max(speed, Mathf.Min(t.MaxTurnStep, Mathf.Abs(spin) * Mathf.Deg2Rad * t.TurnStep));
            float ease = _started ? 1f - Mathf.Exp(-t.PaceRate * deltaTime) : 1f, turn = _started ? 1f - Mathf.Exp(-t.DirectionRate * deltaTime) : 1f;
            _pace += (speed - _pace) * ease;
            float yaw = speed > t.StillSpeed ? Mathf.DeltaAngle(0f, moveYaw) : 0f;
            _backward = _clips[(int)Gait.JogBack] != null && _clips[(int)Gait.RunBack] != null && Mathf.Abs(yaw) > (_backward ? t.BackwardUntil : t.BackwardFrom);
            _hips += ((_backward ? Mathf.DeltaAngle(HalfTurn, yaw) : yaw) - _hips) * turn;
            _back = Mathf.MoveTowards(_back, _backward ? 1f : 0f, _started ? deltaTime / t.BackwardSeconds : 1f);
            _guard = Mathf.MoveTowards(_started ? _guard : alert ? 1f : 0f, _keeper && alert && _clips[(int)Gait.Guard] != null ? 1f : 0f, deltaTime / t.GuardSeconds);
            _limp = Mathf.MoveTowards(_limp, injured && _clips[(int)Gait.Limp] != null ? 1f : 0f, deltaTime / t.LimpSeconds);
            _started = true;
            Weigh();

            float stride = 0f; // metros que se avanzan en un ciclo (dos pasos) con esta mezcla
            for (int i = (int)Gait.Limp; i < _clips.Length; i++)
            {
                stride += _weights[i] == 0f ? 0f : _weights[i] * _clips[i].GroundSpeed * _clips[i].Length;
            }

            float cadence = stride > Tiny && _pace > Tiny ? Mathf.Clamp(_pace / stride, t.MinCadence, t.MaxCadence) : t.MinCadence;
            _cycle = Mathf.Repeat(_cycle + cadence * deltaTime, 1f);
            _idleTime += deltaTime;
        }

        /// <summary>Reparte la mezcla entre las dos animaciones vecinas a la velocidad que lleva, hacia delante o de espaldas.</summary>
        private void Weigh()
        {
            System.Array.Clear(_weights, 0, _weights.Length);
            // El de zancada larga usa la animación de alguien un poco más rápido: mismo avance con menos pasos, y al revés.
            float pace = _pace * (1f + _tuning.StyleStride * _style);
            Along(1f - _back, pace, (int)Gait.Walk, (int)Gait.Sprint, _tuning.SprintPower);
            Along(_back, pace, (int)Gait.JogBack, (int)Gait.RunBack, 0f);
            float idle = _weights[(int)Gait.Idle];
            _weights[(int)Gait.Guard] = idle * _guard;
            _weights[(int)Gait.Idle] = idle * (1f - _guard);
            float walk = _weights[(int)Gait.Walk];
            _weights[(int)Gait.Limp] = walk * _limp;
            _weights[(int)Gait.Walk] = walk * (1f - _limp);
        }

        private void Along(float share, float pace, int first, int last, float power)
        {
            if (share <= Tiny)
            {
                return;
            }

            float slow = 0f;
            int below = (int)Gait.Idle;
            for (int i = first; i <= last; i++)
            {
                float fast = _clips[i].GroundSpeed;
                if (pace <= fast)
                {
                    float u = (pace - slow) / Mathf.Max(Tiny, fast - slow);
                    _weights[below] += share * (1f - u);
                    _weights[i] += share * u;
                    return;
                }

                slow = fast;
                below = i;
            }

            // Más rápido que la animación más rápida: se exagera lo que la distingue de la anterior (zancada más larga, rodillas más altas).
            float extra = last > first ? Mathf.Min(_tuning.MaxSprintPower, (pace - slow) * power) : 0f;
            _weights[last] += share * (1f + extra);
            _weights[last - 1] -= share * extra;
        }

        /// <summary>Deja la mezcla puesta en los huesos.</summary>
        /// <param name="bones">Los 20 huesos (la raíz queda sin tocar).</param>
        /// <returns>Corrimiento de la pelvis respecto de su reposo (m).</returns>
        public Vector3 Apply(Transform[] bones)
        {
            System.Array.Clear(_mix, 0, _mix.Length);
            Vector3 pelvis = Vector3.zero;
            float total = 0f;
            for (int i = 0; i < _clips.Length; i++)
            {
                float weight = _weights[i];
                if (weight == 0f)
                {
                    continue;
                }

                AnimClip clip = _clips[i];
                float at = i <= (int)Gait.Guard ? _idleTime / clip.Length + _idlePhase : _cycle + StanceOf(clip) - StanceCentre;
                float frame = Mathf.Repeat(at, 1f) * clip.Frames;
                int now = Mathf.Min((int)frame, clip.Frames - 1), next = now + 1 < clip.Frames ? now + 1 : 0;
                float t = frame - now;
                bool turned = i == (int)Gait.RunBack; // grabada mirando para el otro lado
                Add(clip.Rotations, now, weight * (1f - t), turned);
                Add(clip.Rotations, next, weight * t, turned);
                Vector3 shift = Vector3.Lerp(clip.Pelvis[now], clip.Pelvis[next], t);
                pelvis += (turned ? new Vector3(-shift.x, shift.y, -shift.z) : shift) * weight;
                total += weight;
            }

            for (int b = 0, k = 0; b < AnimClips.BoneCount; b++, k += 4)
            {
                float x = _mix[k], y = _mix[k + 1], z = _mix[k + 2], w = _mix[k + 3], size = 1f / Mathf.Sqrt(Mathf.Max(Tiny * Tiny, x * x + y * y + z * z + w * w));
                bones[b + 1].localRotation = new Quaternion(x * size, y * size, z * size, w * size);
            }

            pelvis /= Mathf.Max(Tiny, total);
            if (Mathf.Abs(_hips) < Tiny)
            {
                return pelvis;
            }

            // Las piernas hacia el camino y el pecho de vuelta hacia la jugada, hasta donde da la cintura.
            float back = Mathf.Clamp(_hips * _tuning.TorsoShare, -_tuning.MaxTwist, _tuning.MaxTwist);
            Quaternion hips = Quaternion.Euler(0f, _hips, 0f);
            Twist(bones[(int)BodyBone.Pelvis], hips);
            Twist(bones[(int)BodyBone.Spine], Quaternion.Euler(0f, -back * SpineShare, 0f));
            Twist(bones[(int)BodyBone.Chest], Quaternion.Euler(0f, -back * (1f - SpineShare), 0f));
            return hips * pelvis;
        }

        private static void Twist(Transform bone, Quaternion turn) => bone.localRotation = turn * bone.localRotation;

        private void Add(Quaternion[] rotations, int frame, float weight, bool turned)
        {
            float[] mix = _mix;
            for (int b = frame * AnimClips.BoneCount, k = 0; k < Floats; b++, k += 4)
            {
                Quaternion q = rotations[b];
                if (turned && k == 0)
                {
                    q = new Quaternion(q.z, q.w, -q.x, -q.y); // media vuelta de la pelvis: (0, 1, 0, 0) · q
                }

                float s = mix[k] * q.x + mix[k + 1] * q.y + mix[k + 2] * q.z + mix[k + 3] * q.w < 0f ? -weight : weight; // q y −q son el mismo giro
                mix[k] += q.x * s;
                mix[k + 1] += q.y * s;
                mix[k + 2] += q.z * s;
                mix[k + 3] += q.w * s;
            }
        }

        /// <summary>Momento del ciclo (0 a 1) en el que el pie izquierdo está a mitad de su apoyo: con eso todas las animaciones pisan a la vez con el mismo pie.</summary>
        private static float StanceOf(AnimClip clip)
        {
            if (clip.StanceTime >= 0f)
            {
                return clip.StanceTime;
            }

            float x = 0f, y = 0f;
            for (int f = 0; f < clip.Frames; f++)
            {
                float lower = Mathf.Max(0f, AnkleHeight(clip, f, BodyBone.HipR) - AnkleHeight(clip, f, BodyBone.HipL)); // cuánto más abajo que el derecho está el izquierdo
                float angle = f * Mathf.PI * 2f / clip.Frames;
                x += Mathf.Cos(angle) * lower;
                y += Mathf.Sin(angle) * lower;
            }

            clip.StanceTime = Mathf.Repeat(Mathf.Atan2(y, x) / (Mathf.PI * 2f), 1f);
            return clip.StanceTime;
        }

        private static float AnkleHeight(AnimClip clip, int frame, BodyBone hip)
        {
            Vector3[] rest = SkinnedBodyGeometry.BindPositions;
            int h = (int)hip, first = frame * AnimClips.BoneCount - 1; // las rotaciones no traen la raíz
            Quaternion pelvis = clip.Rotations[first + (int)BodyBone.Pelvis], thigh = pelvis * clip.Rotations[first + h], shin = thigh * clip.Rotations[first + h + 1];
            return (pelvis * (rest[h] - rest[(int)BodyBone.Pelvis]) + thigh * (rest[h + 1] - rest[h]) + shin * (rest[h + 2] - rest[h + 1])).y;
        }
    }
}
