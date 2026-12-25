using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Empalma dos animaciones sin que se note el corte. En vez de fundir desde una foto congelada de la pose anterior, guarda lo que le faltaba a cada hueso para llegar a la
    /// nueva y con qué velocidad venía, y lo apaga solo: el brazo que subía termina de subir y vuelve, como un cuerpo con peso. Sin asignaciones por fotograma.
    /// </summary>
    public sealed class PoseInertia
    {
        private const int Bones = SkinnedBodyGeometry.BoneCount;
        private const float FadedOut = 8f, MaxSpin = 14f, MaxSlide = 3f, SmallAngle = 1e-4f; // giro y corrimiento más rápidos que se arrastran de un gesto al otro (rad/s y m/s)

        private readonly Vector3[] _gap = new Vector3[Bones], _speed = new Vector3[Bones];
        private Quaternion[] _last = new Quaternion[Bones], _before = new Quaternion[Bones];
        private Vector3 _lastBody, _beforeBody, _lastPelvis, _beforePelvis, _bodyGap, _bodySpeed, _pelvisGap, _pelvisSpeed;
        private float _rate, _time, _lastStep = 1f;
        private int _seen;
        private bool _splice, _fading;

        /// <summary>La pose que viene es de otra animación: se empalma con la que se estaba viendo.</summary>
        /// <param name="rate">Rapidez con que se apaga la diferencia (1/s).</param>
        public void Splice(float rate)
        {
            _splice = true;
            _rate = rate;
        }

        /// <summary>Corrige la pose recién puesta en los huesos y la recuerda para el próximo empalme. Se llama una vez por fotograma.</summary>
        /// <param name="bones">Los 20 huesos.</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        public void Apply(Transform[] bones, float deltaTime)
        {
            Transform body = bones[0], pelvis = bones[(int)BodyBone.Pelvis];
            if (_splice)
            {
                _splice = false;
                if (_seen > 0)
                {
                    Begin(bones, body.localPosition, pelvis.localPosition);
                }
            }

            if (_fading)
            {
                _time += deltaTime;
                float fade = Mathf.Exp(-_rate * _time);
                for (int i = 0; i < Bones; i++)
                {
                    bones[i].localRotation = Turn((_gap[i] + (_speed[i] + _gap[i] * _rate) * _time) * fade) * bones[i].localRotation;
                }

                body.localPosition += (_bodyGap + (_bodySpeed + _bodyGap * _rate) * _time) * fade;
                pelvis.localPosition += (_pelvisGap + (_pelvisSpeed + _pelvisGap * _rate) * _time) * fade;
                _fading = _rate * _time < FadedOut;
            }

            Quaternion[] old = _before;
            _before = _last;
            _last = old;
            for (int i = 0; i < Bones; i++)
            {
                _last[i] = bones[i].localRotation;
            }

            _beforeBody = _lastBody;
            _lastBody = body.localPosition;
            _beforePelvis = _lastPelvis;
            _lastPelvis = pelvis.localPosition;
            _lastStep = Mathf.Max(deltaTime, SmallAngle);
            _seen = Mathf.Min(_seen + 1, 2);
        }

        private void Begin(Transform[] bones, Vector3 body, Vector3 pelvis)
        {
            bool moving = _seen > 1; // con una sola pose vista todavía no hay velocidad
            for (int i = 0; i < Bones; i++)
            {
                Quaternion undo = Quaternion.Inverse(bones[i].localRotation);
                _gap[i] = Angles(_last[i] * undo);
                _speed[i] = moving ? Limit((_gap[i] - Angles(_before[i] * undo)) / _lastStep, MaxSpin) : Vector3.zero;
            }

            _bodyGap = _lastBody - body;
            _bodySpeed = moving ? Limit((_lastBody - _beforeBody) / _lastStep, MaxSlide) : Vector3.zero;
            _pelvisGap = _lastPelvis - pelvis;
            _pelvisSpeed = moving ? Limit((_lastPelvis - _beforePelvis) / _lastStep, MaxSlide) : Vector3.zero;
            _time = 0f;
            _fading = true;
        }

        private static Vector3 Limit(Vector3 v, float most)
        {
            float size = v.magnitude;
            return size > most ? v * (most / size) : v;
        }

        /// <summary>Giro como eje por ángulo (rad), por el camino corto.</summary>
        private static Vector3 Angles(Quaternion q)
        {
            float sign = q.w < 0f ? -1f : 1f;
            var axis = new Vector3(q.x * sign, q.y * sign, q.z * sign);
            float sin = axis.magnitude;
            return sin < SmallAngle ? axis * 2f : axis * (2f * Mathf.Atan2(sin, q.w * sign) / sin);
        }

        private static Quaternion Turn(Vector3 angles)
        {
            float angle = angles.magnitude;
            if (angle < SmallAngle)
            {
                return Quaternion.identity;
            }

            float s = Mathf.Sin(angle * 0.5f) / angle;
            return new Quaternion(angles.x * s, angles.y * s, angles.z * s, Mathf.Cos(angle * 0.5f));
        }
    }
}
