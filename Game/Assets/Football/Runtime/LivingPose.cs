using UnityEngine;

namespace Football.Game
{
    /// <summary>Lo que hace el jugador en este fotograma, para <see cref="LivingPose"/>.</summary>
    public struct LivingState
    {
        /// <summary>Tiempo del fotograma (s).</summary>
        public float DeltaTime;
        /// <summary>Rapidez (m/s).</summary>
        public float Speed;
        /// <summary>Inclinación hacia adentro de la curva que pide la física (grados).</summary>
        public float TurnRoll;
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
    }

    /// <summary>
    /// Lo que la animación grabada no sabe: dónde está la pelota, que en las curvas el cuerpo se echa hacia adentro y al arrancar hacia adelante, y que el que está
    /// parado respira. Se suma sobre la pose ya puesta, sin asignaciones por fotograma. Los números están en <c>view_tuning.json</c> (Living).
    /// </summary>
    public sealed class LivingPose
    {
        private const float TwoPi = Mathf.PI * 2f, StillSpeed = 0.35f;

        private readonly Transform _root, _body, _chest, _neck, _head, _armL, _armR;
        private readonly LivingTuning _tuning;
        private readonly float _phase;      // de 0 a 1: cada jugador respira, se mece y levanta la cabeza a su tiempo
        private float _clock, _push, _bank, _lastSpeed, _gaze, _yaw, _pitch, _still;
        private bool _started;

        /// <summary>Crea la capa para un jugador.</summary>
        /// <param name="root">Raíz del jugador (mira hacia donde mira el cuerpo).</param>
        /// <param name="bones">Los 20 huesos (<see cref="BodyBone"/>).</param>
        /// <param name="personality">Número que identifica al jugador: decide su desfase.</param>
        public LivingPose(Transform root, Transform[] bones, int personality)
        {
            _root = root;
            _body = bones[(int)BodyBone.Root];
            _chest = bones[(int)BodyBone.Chest];
            _neck = bones[(int)BodyBone.Neck];
            _head = bones[(int)BodyBone.Head];
            _armL = bones[(int)BodyBone.ShoulderL];
            _armR = bones[(int)BodyBone.ShoulderR];
            _tuning = ViewTuning.Current.Living;
            _phase = PhaseOf(personality);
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
            Balance(state, dt);
            Breathe(state, dt);
            Gaze(state, dt);
        }

        /// <summary>El cuerpo se inclina desde los pies: hacia adentro en la curva, hacia adelante al acelerar y hacia atrás al frenar.</summary>
        private void Balance(in LivingState state, float dt)
        {
            float acceleration = _started ? (state.Speed - _lastSpeed) / dt : 0f;
            _started = true;
            _lastSpeed = state.Speed;
            bool moving = state.Free && state.Speed > StillSpeed;
            float push = moving ? Mathf.Clamp(acceleration * _tuning.LeanPerAcceleration, -_tuning.MaxBrakeLean, _tuning.MaxPushLean) : 0f;
            float ease = 1f - Mathf.Exp(-_tuning.LeanRate * dt);
            _push += (push - _push) * ease;
            _bank += ((moving ? state.TurnRoll * _tuning.TurnLeanShare : 0f) - _bank) * ease;
            _body.localRotation = Quaternion.Euler(_push, 0f, _bank) * _body.localRotation;
        }

        /// <summary>El que está parado respira; formado, además se mece apenas.</summary>
        private void Breathe(in LivingState state, float dt)
        {
            bool still = (state.Free || state.Attention) && state.Speed < StillSpeed;
            _still = Mathf.MoveTowards(_still, still ? 1f : 0f, dt / _tuning.StillBlend);
            if (_still <= 0f)
            {
                return;
            }

            float breath = Mathf.Sin((_clock * _tuning.BreathsPerSecond + _phase) * TwoPi) * _still;
            _chest.localRotation *= Quaternion.Euler(-breath * _tuning.BreathChest, 0f, 0f);
            _armL.localRotation = Quaternion.Euler(0f, 0f, -breath * _tuning.BreathArms) * _armL.localRotation;
            _armR.localRotation = Quaternion.Euler(0f, 0f, breath * _tuning.BreathArms) * _armR.localRotation;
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
                yaw = Mathf.Lerp(yaw, 0f, up);
                pitch = Mathf.Lerp(pitch, 0f, up);
            }

            yaw += Mathf.Sin((_clock * _tuning.GlancesPerSecond + _phase) * TwoPi) * _tuning.GlanceDegrees;
            float ease = 1f - Mathf.Exp(-_tuning.GazeRate * dt);
            _yaw += (yaw - _yaw) * ease;
            _pitch += (pitch - _pitch) * ease;
            if (_gaze <= 0f)
            {
                return;
            }

            Quaternion target = _root.rotation * Quaternion.Euler(-_pitch, _yaw, 0f);
            _neck.rotation = Quaternion.Slerp(_neck.rotation, target, _gaze * _tuning.GazeNeckShare);
            _head.rotation = Quaternion.Slerp(_head.rotation, target, _gaze * _tuning.GazeHeadShare);
        }
    }
}
