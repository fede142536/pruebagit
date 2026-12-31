using UnityEngine;

namespace Football.Game
{
    /// <summary>Lo que hace el jugador en este fotograma, para <see cref="LivingPose"/>.</summary>
    public struct LivingState
    {
        /// <summary>Tiempo del fotograma (s).</summary>
        public float DeltaTime;
        /// <summary>Velocidad sobre el césped (m/s, en el espacio donde está parada la figura).</summary>
        public Vector3 Velocity;
        /// <summary>Giro de la mirada hacia el balón, respecto del cuerpo (grados, positivo a la derecha).</summary>
        public float LookYaw;
        /// <summary>Mirada hacia arriba (positivo) o abajo (negativo), en grados.</summary>
        public float LookPitch;
        /// <summary>Está parado, camina o corre: sin un gesto en curso que ya mueva la cabeza y el tronco.</summary>
        public bool Free;
        /// <summary>Parado, formado para la presentación.</summary>
        public bool Attention;
        /// <summary>Tiene la pelota en los pies.</summary>
        public bool OnBall;
        /// <summary>Marca de cerca al que tiene la pelota: agazapado, con los brazos abiertos.</summary>
        public bool Guard;
        /// <summary>Cansancio (0 a 1): respira más hondo y más rápido.</summary>
        public float Tired;
        /// <summary>Qué hace con las manos si está esperando.</summary>
        public Posture Posture;
    }

    /// <summary>
    /// Lo que la animación grabada no sabe: el peso del cuerpo (se echa hacia donde acelera, se sienta para frenar, abre los brazos para el equilibrio y se pasa apenas antes de
    /// acomodarse), dónde está la pelota, que el que marca se agazapa, que el que espera respira y se lleva las manos a la cintura, y que no hay dos jugadores que corran igual.
    /// Se suma sobre la pose ya puesta, sin asignaciones por fotograma. Los números están en <c>view_tuning.json</c> (Living).
    /// </summary>
    public sealed class LivingPose
    {
        private const float TwoPi = Mathf.PI * 2f, StillSpeed = 0.35f, Gravity = 9.81f, MaxStep = 0.05f, Tiny = 0.05f;

        /// <summary>Un ángulo con peso: sigue a su objetivo con un resorte, se pasa un poco y se acomoda.</summary>
        private struct Sway
        {
            public float Value;
            private float _speed;

            public void Follow(float target, float stiffness, float damping, float dt)
            {
                _speed += ((target - Value) * stiffness - 2f * damping * _speed) * stiffness * dt;
                Value += _speed * dt;
            }
        }

        private readonly Transform _root, _body, _pelvis, _spine, _chest, _neck, _head;
        private readonly Transform[] _shoulder = new Transform[2], _elbow = new Transform[2], _hip = new Transform[2], _knee = new Transform[2], _ankle = new Transform[2];
        private readonly Vector3[] _hipAt = new Vector3[2], _kneeAt = new Vector3[2], _ankleAt = new Vector3[2], _toeAt = new Vector3[2];
        private readonly float _ankleRest, _toeRest;
        private readonly LivingTuning _tuning;
        private readonly PostureLayer _posture;
        private readonly float _phase;      // de 0 a 1: cada jugador respira, se mece y levanta la cabeza a su tiempo
        private readonly float _armStyle, _elbowStyle, _trunkStyle; // de −1 a 1: el porte de cada uno
        private Vector3 _drift;
        private Sway _pitch, _roll, _crouch, _arms;
        private float _clock, _breath, _gaze, _yaw, _lookPitch, _still, _free, _guard;
        private bool _started;

        /// <summary>Crea la capa para un jugador.</summary>
        /// <param name="root">Raíz del jugador (mira hacia donde mira el cuerpo).</param>
        /// <param name="bones">Los 20 huesos (<see cref="BodyBone"/>), todavía en reposo.</param>
        /// <param name="personality">Número que identifica al jugador: decide su desfase y su porte.</param>
        public LivingPose(Transform root, Transform[] bones, int personality)
        {
            _root = root;
            _body = bones[(int)BodyBone.Root];
            _pelvis = bones[(int)BodyBone.Pelvis];
            _spine = bones[(int)BodyBone.Spine];
            _chest = bones[(int)BodyBone.Chest];
            _neck = bones[(int)BodyBone.Neck];
            _head = bones[(int)BodyBone.Head];
            for (int side = 0; side < 2; side++)
            {
                int arm = (int)(side == 0 ? BodyBone.ShoulderL : BodyBone.ShoulderR), leg = (int)(side == 0 ? BodyBone.HipL : BodyBone.HipR);
                _shoulder[side] = bones[arm];
                _elbow[side] = bones[arm + 1];
                _hip[side] = bones[leg];
                _knee[side] = bones[leg + 1];
                _ankle[side] = bones[leg + 2];
                _hipAt[side] = bones[leg].localPosition;
                _kneeAt[side] = bones[leg + 1].localPosition;
                _ankleAt[side] = bones[leg + 2].localPosition;
                _toeAt[side] = bones[leg + 3].localPosition;
            }

            _ankleRest = SkinnedBodyGeometry.BindPositions[(int)BodyBone.AnkleL].y;
            _toeRest = SkinnedBodyGeometry.BindPositions[(int)BodyBone.ToeL].y;
            _tuning = ViewTuning.Current.Living;
            _posture = new PostureLayer(root, bones, personality);
            _phase = PhaseOf(personality);
            _breath = _phase;
            _armStyle = PhaseOf(personality * 5 + 2) * 2f - 1f;
            _elbowStyle = PhaseOf(personality * 7 + 3) * 2f - 1f;
            _trunkStyle = PhaseOf(personality * 11 + 4) * 2f - 1f;
        }

        /// <summary>Desfase de un jugador entre 0 y 1, repartido parejo (razón áurea).</summary>
        /// <param name="personality">Número que identifica al jugador.</param>
        public static float PhaseOf(int personality)
        {
            const float Golden = 0.618034f;
            return Mathf.Repeat(personality * Golden, 1f);
        }

        /// <summary>Suma la vida sobre la pose de este fotograma. Se llama después de poner la animación.</summary>
        /// <param name="state">Qué hace el jugador.</param>
        public void Apply(in LivingState state)
        {
            float dt = state.DeltaTime;
            if (dt <= 0f)
            {
                return;
            }

            _clock += dt;
            _free = Mathf.MoveTowards(_free, state.Free ? 1f : 0f, dt / _tuning.FreeBlend);
            _guard = Mathf.MoveTowards(_guard, state.Free && state.Guard ? 1f : 0f, dt / _tuning.GuardBlend);
            Balance(state, Mathf.Min(dt, MaxStep));
            Breathe(state, dt);
            _posture.Apply(state.Free ? state.Posture : Posture.None, dt);
            Gaze(state, dt); // al final: agachado o torcido, los ojos siguen en la pelota
        }

        /// <summary>
        /// El cuerpo se echa hacia donde lo empujan las piernas: hacia adelante al arrancar, hacia atrás y sentado al frenar, hacia adentro en la curva; los brazos se abren y
        /// quedan atrás del movimiento. El pie apoyado sigue a la altura que tenía en la animación, así no se hunde ni flota; entre un apoyo y el otro la corrección pasa de a poco.
        /// </summary>
        private void Balance(in LivingState state, float dt)
        {
            LivingTuning t = _tuning;
            _drift = _started ? _drift + (state.Velocity - _drift) * (1f - Mathf.Exp(-t.ForceRate * dt)) : state.Velocity;
            _started = true;
            Vector3 push = state.Free ? Quaternion.Inverse(_root.localRotation) * ((state.Velocity - _drift) * t.ForceRate) : Vector3.zero; // aceleración que se siente (m/s²)
            _pitch.Follow(Mathf.Clamp(Mathf.Atan(push.z * t.PushLeanShare / Gravity) * Mathf.Rad2Deg, -t.MaxBrakeLean, t.MaxPushLean), t.LeanStiffness, t.LeanDamping, dt);
            _roll.Follow(-Mathf.Clamp(Mathf.Atan(push.x * t.TurnLeanShare / Gravity) * Mathf.Rad2Deg, -t.MaxTurnLean, t.MaxTurnLean), t.LeanStiffness, t.LeanDamping, dt);
            float brake = Mathf.Clamp01(-push.z / t.FullEffort), effort = Mathf.Clamp01(push.magnitude / t.FullEffort), cut = Mathf.Clamp01(Mathf.Abs(push.x) / t.FullEffort);
            _crouch.Follow(Mathf.Max(brake * t.BrakeCrouch, cut * t.TurnCrouch), t.LeanStiffness, t.LeanDamping, dt);
            _arms.Follow(effort, t.ArmStiffness, t.LeanDamping, dt);

            float pitch = _pitch.Value, roll = _roll.Value, crouch = Mathf.Max(0f, _crouch.Value) + _guard * t.GuardCrouch, trunk = _trunkStyle * t.StyleTrunk * _free + _guard * t.GuardTrunk;
            float out0 = Mathf.Max(0f, _arms.Value) * t.ArmSpread + _guard * t.GuardArms + (_armStyle * t.StyleArms) * _free, reach = -pitch * t.ArmLag;
            float bend = _guard * t.GuardElbows + _elbowStyle * t.StyleElbows * _free;
            // Usar la zancada que se está viendo evita desfasar los hombros al
            // pasar del trote al pique. La pierna adelantada lleva su hombro atrás.
            float pace = Mathf.Clamp01(state.Velocity.sqrMagnitude / 30f) * _free;
            if (pace > Tiny)
            {
                float stride = (_hip[1].localRotation * _kneeAt[1]).z - (_hip[0].localRotation * _kneeAt[0]).z;
                float counter = Mathf.Clamp(stride * 11f, -7f, 7f) * pace * (1f - _guard);
                _chest.localRotation *= Quaternion.Euler(0f, counter, -counter * 0.24f);
            }

            // En el cambio de dirección el brazo exterior compensa el giro.
            float outside = Mathf.Clamp(roll, -12f, 12f) * _free;
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                _shoulder[side].localRotation = Quaternion.Euler(-reach, 0f, sign * (out0 + Mathf.Max(0f, sign * outside))) * _shoulder[side].localRotation;
                _elbow[side].localRotation = Quaternion.Euler(-bend, 0f, 0f) * _elbow[side].localRotation;
            }

            // Las piernas acompañan solo una parte de la inclinación; el resto lo pone el tronco. Con las piernas inclinadas del todo, el pie de adelante quedaba más bajo que el de
            // atrás y el cuerpo entero subía y bajaba varios centímetros en cada paso para que no se hundiera.
            float curl = trunk - Mathf.Min(0f, pitch) * t.BrakeCurl + pitch * (1f - t.LeanLegs); // frena con el pecho hacia adelante: la cola atrás y los pies adelante
            pitch *= t.LeanLegs;
            if (Mathf.Abs(curl) > Tiny || Mathf.Abs(roll) > Tiny)
            {
                Quaternion half = Quaternion.Euler(curl * 0.5f, 0f, -roll * t.TurnStraighten * 0.5f), pelvis = _pelvis.localRotation;
                Bend(_spine, pelvis, half);
                Bend(_chest, pelvis * _spine.localRotation, half);
            }

            if (Mathf.Abs(pitch) < Tiny && Mathf.Abs(roll) < Tiny && crouch < Tiny)
            {
                return;
            }

            FeetHeight(Quaternion.identity, out float left, out float right);
            float most = Mathf.Min(left, right), holdL = Mathf.Exp((most - left) / t.FootHold), holdR = Mathf.Exp((most - right) / t.FootHold); // cuánto manda cada pie: el que está más abajo
            for (int side = 0; side < 2 && crouch >= Tiny; side++)
            {
                _hip[side].localRotation = Quaternion.Euler(-crouch, 0f, 0f) * _hip[side].localRotation;
                _knee[side].localRotation = Quaternion.Euler(crouch * 2f, 0f, 0f) * _knee[side].localRotation;
                _ankle[side].localRotation = Quaternion.Euler(-crouch, 0f, 0f) * _ankle[side].localRotation;
            }

            Quaternion lean = Quaternion.Euler(pitch, 0f, roll);
            FeetHeight(lean, out float leftNow, out float rightNow);
            _body.localPosition += Vector3.up * (((left - leftNow) * holdL + (right - rightNow) * holdR) / (holdL + holdR));
            _body.localRotation = lean * _body.localRotation;
        }

        /// <summary>Dobla un hueso hacia donde mira el cuerpo, aunque la cadera apunte para otro lado (el que corre de costado se inclina igual hacia adelante).</summary>
        private static void Bend(Transform bone, Quaternion parent, Quaternion turn) => bone.localRotation = Quaternion.Inverse(parent) * turn * parent * bone.localRotation;

        /// <summary>Altura de cada pie sobre su apoyo (m), con el cuerpo inclinado.</summary>
        private void FeetHeight(Quaternion lean, out float left, out float right)
        {
            Quaternion pelvis = lean * _body.localRotation * _pelvis.localRotation;
            float at = (lean * _body.localRotation * _pelvis.localPosition).y;
            left = at + FootHeight(pelvis, 0);
            right = at + FootHeight(pelvis, 1);
        }

        private float FootHeight(Quaternion pelvis, int side)
        {
            Quaternion hip = _hip[side].localRotation, knee = _knee[side].localRotation;
            Vector3 toe = _ankleAt[side] + _ankle[side].localRotation * _toeAt[side];
            float ankle = (pelvis * (_hipAt[side] + hip * (_kneeAt[side] + knee * _ankleAt[side]))).y, tip = (pelvis * (_hipAt[side] + hip * (_kneeAt[side] + knee * toe))).y;
            return Mathf.Min(ankle - _ankleRest, tip - _toeRest);
        }

        /// <summary>El que está parado respira (más hondo si está cansado); formado, además se mece apenas.</summary>
        private void Breathe(in LivingState state, float dt)
        {
            bool still = (state.Free || state.Attention) && state.Velocity.sqrMagnitude < StillSpeed * StillSpeed;
            _still = Mathf.MoveTowards(_still, still ? 1f : 0f, dt / _tuning.StillBlend);
            _breath += dt * _tuning.BreathsPerSecond * (1f + state.Tired * _tuning.TiredBreathRate);
            if (_still <= 0f)
            {
                return;
            }

            float breath = Mathf.Sin(_breath * TwoPi) * _still * (1f + state.Tired * _tuning.TiredBreathDepth);
            _chest.localRotation *= Quaternion.Euler(-breath * _tuning.BreathChest, 0f, 0f);
            _shoulder[0].localRotation = Quaternion.Euler(0f, 0f, -breath * _tuning.BreathArms) * _shoulder[0].localRotation;
            _shoulder[1].localRotation = Quaternion.Euler(0f, 0f, breath * _tuning.BreathArms) * _shoulder[1].localRotation;
            if (state.Attention)
            {
                float sway = Mathf.Sin((_clock * _tuning.SwaysPerSecond + _phase) * TwoPi) * _still;
                _body.localRotation = Quaternion.Euler(0f, 0f, sway * _tuning.SwayDegrees) * _body.localRotation;
            }
        }

        /// <summary>Cuello y cabeza giran hacia la pelota sobre lo que diga la animación; el que la lleva alterna entre la pelota y lo que tiene adelante.</summary>
        private void Gaze(in LivingState state, float dt)
        {
            _gaze = Mathf.MoveTowards(_gaze, state.Free || state.Attention ? 1f : 0f, dt / _tuning.GazeBlend);
            float yaw = state.LookYaw, pitch = Mathf.Clamp(state.LookPitch, -_tuning.GazeMaxDown, _tuning.GazeMaxUp);
            if (Mathf.Abs(yaw) > _tuning.GazeBehind && _yaw != 0f)
            {
                yaw = Mathf.Sign(_yaw) * _tuning.GazeMaxYaw; // la pelota quedó atrás: sigue mirando por el mismo hombro
            }

            yaw = Mathf.Clamp(yaw, -_tuning.GazeMaxYaw, _tuning.GazeMaxYaw);
            if (state.OnBall)
            {
                float up = Mathf.SmoothStep(0f, 1f, 0.5f + Mathf.Sin((_clock * _tuning.HeadUpsPerSecond + _phase) * TwoPi));
                // Al levantar la vista busca opciones de pase a ambos lados.
                float scan = Mathf.Sin((_clock * 0.39f + _phase) * TwoPi);
                yaw = Mathf.Lerp(yaw, scan * 23f, up);
                pitch = Mathf.Lerp(pitch, 4f, up);
            }

            yaw += Mathf.Sin((_clock * _tuning.GlancesPerSecond + _phase) * TwoPi) * _tuning.GlanceDegrees;
            float ease = 1f - Mathf.Exp(-_tuning.GazeRate * dt);
            _yaw += (yaw - _yaw) * ease;
            _lookPitch += (pitch - _lookPitch) * ease;
            if (_gaze <= 0f)
            {
                return;
            }

            Quaternion target = _root.rotation * Quaternion.Euler(-_lookPitch, _yaw, 0f);
            _neck.rotation = Quaternion.Slerp(_neck.rotation, target, _gaze * _tuning.GazeNeckShare);
            _head.rotation = Quaternion.Slerp(_head.rotation, target, _gaze * _tuning.GazeHeadShare);
        }
    }
}
