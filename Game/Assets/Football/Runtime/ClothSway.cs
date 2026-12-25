using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Movimiento propio de la ropa de una persona. El ruedo de la camiseta, las dos mangas y las dos piernas del pantalón son cinco pesos colgados de un resorte: se quedan
    /// atrás cuando el cuerpo arranca, siguen de largo cuando frena, se levantan al caer y flamean con el aire al correr. Aquí solo se calculan esos cinco vectores (casi gratis
    /// para el procesador); el shader de jugadores reparte el movimiento por la tela, sin dejar que se meta en el cuerpo, y le agrega las ondas.
    /// Los valores están en <c>Resources/view_tuning.json</c> (<c>Cloth</c>).
    /// </summary>
    public sealed class ClothSway
    {
        /// <summary>Personas con ropa en movimiento a la vez: los dos equipos, los árbitros y los que entran desde el banco.</summary>
        public const int Places = 48;

        /// <summary>Partes de la ropa: ruedo, manga izquierda, manga derecha, pierna izquierda y pierna derecha.</summary>
        public const int Parts = 5;

        private const float LongestStep = 0.05f, JumpSpeed = 30f, FullTurn = Mathf.PI * 2f, FlutterRate = 6f;
        private static readonly int ArrayId = Shader.PropertyToID("_FootballSway");
        private static readonly Vector4[] Shared = new Vector4[Places * Parts];
        private static readonly BodyBone[] Anchors = { BodyBone.Pelvis, BodyBone.ElbowL, BodyBone.ElbowR, BodyBone.KneeL, BodyBone.KneeR };
        private static int _nextPlace;
        private static bool _changed;

        private readonly Vector3[] _anchor = new Vector3[Parts], _at = new Vector3[Parts], _speed = new Vector3[Parts];
        private readonly Transform[] _bones = new Transform[Parts];
        private readonly int _first;
        private float _yaw, _twist, _twistSpeed, _phase, _flutter;
        private bool _started;

        /// <summary>Lugar que ocupa (desde 1): va escrito en la malla para que el shader encuentre su movimiento.</summary>
        public int Place { get; }

        /// <summary>Toma un lugar para una persona. Los lugares se usan en ronda: hay de sobra para todos los que se ven a la vez.</summary>
        /// <param name="bones">Sus huesos, en el orden de <see cref="BodyBone"/>.</param>
        public ClothSway(Transform[] bones)
        {
            _first = _nextPlace * Parts;
            _nextPlace = (_nextPlace + 1) % Places;
            Place = _first / Parts + 1;
            for (int i = 0; i < Parts; i++)
            {
                _bones[i] = bones[(int)Anchors[i]];
                Shared[_first + i] = Vector4.zero;
            }
        }

        /// <summary>Avanza la tela un cuadro. Se llama después de posar a la persona; no reserva memoria.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s); con 0 queda quieta.</param>
        public void Update(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            ClothTuning tuning = ViewTuning.Current.Cloth;
            float dt = Mathf.Min(deltaTime, LongestStep);
            for (int i = 0; i < Parts; i++)
            {
                Vector3 now = _bones[i].position, moved = now - _anchor[i];
                bool cut = !_started || moved.sqrMagnitude > JumpSpeed * JumpSpeed * deltaTime * deltaTime;
                Vector3 pace = moved / deltaTime;
                _anchor[i] = now;
                if (cut)
                {
                    _at[i] = now; // aparece en otro lugar (saque, repetición): la tela arranca quieta
                    _speed[i] = Vector3.zero;
                    continue;
                }

                float stiff = i == 0 ? tuning.HemStiffness : i <= 2 ? tuning.SleeveStiffness : tuning.LegStiffness;
                Vector3 hang = _at[i] + moved * (1f - dt / deltaTime) - now; // con un cuadro muy largo se avanza solo una parte: el resto acompaña al cuerpo
                _speed[i] += (hang * (-stiff * stiff) - (_speed[i] - pace) * (2f * tuning.Damping * stiff) - _speed[i] * tuning.Drag) * dt;
                hang += _speed[i] * dt;
                _at[i] = now + hang;
                float most = i == 0 ? tuning.HemReach : i <= 2 ? tuning.SleeveReach : tuning.LegReach;
                hang *= most / (most + hang.magnitude);
                Shared[_first + i] = new Vector4(hang.x, hang.y, hang.z, 0f);
            }

            Vector3 facing = _bones[0].forward;
            float yaw = Mathf.Atan2(facing.x, facing.z), turned = Mathf.Repeat(yaw - _yaw + Mathf.PI, FullTurn) - Mathf.PI;
            _yaw = yaw;
            if (_started)
            {
                float stiff = tuning.HemStiffness;
                _twist -= turned * dt / deltaTime;
                _twistSpeed += (-_twist * stiff * stiff - (_twistSpeed - turned / deltaTime) * (2f * tuning.Damping * stiff)) * dt;
                _twist = Mathf.Clamp(_twist + _twistSpeed * dt, -tuning.TwistReach, tuning.TwistReach);
            }

            float run = Mathf.Clamp01(_speed[0].magnitude / Mathf.Max(0.1f, tuning.FullSpeed));
            _flutter = Mathf.Lerp(_flutter, Mathf.Lerp(tuning.FlutterCalm, tuning.FlutterRun, run), 1f - Mathf.Exp(-FlutterRate * dt));
            _phase = Mathf.Repeat(_phase + dt * FullTurn * Mathf.Lerp(tuning.WavesCalm, tuning.WavesRun, run), FullTurn);
            _started = true;
            Shared[_first].w = _flutter;
            Shared[_first + 1].w = _phase;
            Shared[_first + 2].w = _twist;
            _changed = true;
        }

        /// <summary>Manda a la placa el movimiento de todos. Se llama una vez por cuadro, después de mover a la gente.</summary>
        public static void Push()
        {
            if (_changed)
            {
                _changed = false;
                Shader.SetGlobalVectorArray(ArrayId, Shared);
            }
        }
    }
}
