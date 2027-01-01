using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Ángulos de una pose de festejo (grados; brazos: negativo = hacia delante y arriba; apertura: hacia afuera de cada lado).</summary>
    public struct CelebrationPose
    {
        /// <summary>Brazos: giro hacia delante y arriba.</summary>
        public float ArmL, ArmR;
        /// <summary>Apertura de cada brazo hacia su lado (positivo = hacia afuera).</summary>
        public float OutL, OutR;
        /// <summary>Flexión de los codos.</summary>
        public float ElbowL, ElbowR;
        /// <summary>Piernas y rodillas (solo si <see cref="Legs"/>).</summary>
        public float LegL, LegR, KneeL, KneeR;
        /// <summary>Inclinación hacia delante, balanceo y altura del cuerpo (m).</summary>
        public float Lean, Roll, Lift;
        /// <summary>Mirada hacia arriba (positivo) o hacia abajo.</summary>
        public float Look;
        /// <summary>La pose mueve también las piernas (si no, sigue la carrera).</summary>
        public bool Legs;
        /// <summary>Los pies están en el piso (si no, el cuerpo salta o está de rodillas).</summary>
        public bool Grounded;
    }

    /// <summary>
    /// Poses de los festejos de gol y de los que lo recibieron: corridas con los brazos abiertos o el puño en alto, deslizamiento de rodillas, manos en las
    /// orejas, beso al escudo, abrazo y saltos. Son solo números (sin objetos de Unity), así se prueban y se ven igual en cualquier versión.
    /// </summary>
    public static class CelebrationPoses
    {
        /// <summary>Formas de correr festejando.</summary>
        public const int RunVariants = 4;
        /// <summary>Formas de quedar abatido de un jugador de campo.</summary>
        public const int DejectedVariants = 3;

        private const float JumpBeat = 7.2f, JumpHeight = 0.26f, CrouchLeg = 24f, HugJump = 0.17f, LegLength = 0.86f;
        private const float KissSeconds = 0.9f, KneelDrop = 0.43f, SitDrop = 0.6f, SlideArmsSeconds = 0.35f;

        /// <summary>Verdadero si la acción tiene una pose de festejo (o de abatimiento) en esta clase.</summary>
        /// <param name="action">Acción.</param>
        /// <returns>Si la maneja.</returns>
        public static bool Handles(PlayerAction action) => IsRun(action) || IsStill(action) || action == PlayerAction.Dejected;

        /// <summary>Festejos en carrera: las piernas siguen corriendo y solo cambian los brazos.</summary>
        /// <param name="action">Acción.</param>
        /// <returns>Si lo es.</returns>
        public static bool IsRun(PlayerAction action) => action == PlayerAction.CelebrateRun || action == PlayerAction.CarryBall;

        /// <summary>Festejos en el lugar, de cuerpo entero.</summary>
        /// <param name="action">Acción.</param>
        /// <returns>Si lo es.</returns>
        public static bool IsStill(PlayerAction action) => action == PlayerAction.KneeSlide || action == PlayerAction.HandToEar || action == PlayerAction.BadgeKiss
                                                            || action == PlayerAction.Hug || action == PlayerAction.ArmsUp || PartyPoses.Handles(action);

        /// <summary>Pose de un festejo en un instante.</summary>
        /// <param name="action">Acción (ver <see cref="Handles"/>).</param>
        /// <param name="elapsed">Segundos desde que empezó la acción.</param>
        /// <param name="beat">Reloj común a todos (s): los abrazados saltan juntos.</param>
        /// <param name="personality">Número del jugador: decide su forma de correr, su compás o cómo queda abatido.</param>
        /// <param name="keeper">Es arquero (abatido, queda de rodillas).</param>
        /// <returns>La pose.</returns>
        public static CelebrationPose Get(PlayerAction action, float elapsed, float beat, int personality, bool keeper)
        {
            int own = Mathf.Abs(personality);
            var p = new CelebrationPose { Grounded = true };
            switch (action)
            {
                case PlayerAction.CelebrateRun: Run(ref p, elapsed, own % RunVariants); break;
                case PlayerAction.CarryBall:
                    p.ArmL = p.ArmR = -42f;
                    p.OutL = p.OutR = -6f; // el balón contra el pecho
                    p.ElbowL = p.ElbowR = 88f;
                    p.Lean = 8f;
                    break;
                case PlayerAction.KneeSlide:
                {
                    // Abre cada brazo a su ritmo y flexiona los codos mientras pierde velocidad.
                    float open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / SlideArmsSeconds));
                    p.Legs = true;
                    p.Grounded = false;
                    p.LegL = -12f;
                    p.LegR = -4f;
                    p.KneeL = p.KneeR = 96f;
                    p.Lift = -KneelDrop;
                    // Al frenar sobre las rodillas, el torso vuelve hacia delante.
                    float settle = Mathf.SmoothStep(0f, 1f, (elapsed - 0.45f) / 0.65f);
                    p.Lean = Mathf.Lerp(4f, -19f, open) + 14f * settle;
                    p.Roll = 5f * Mathf.Sin(elapsed * 4f) * (1f - settle);
                    p.ArmL = Mathf.Lerp(-25f, -43f + 22f * settle, open);
                    p.ArmR = Mathf.Lerp(-18f, -58f + 23f * settle, open);
                    p.OutL = Mathf.Lerp(24f, 67f - 22f * settle, open);
                    p.OutR = Mathf.Lerp(16f, 56f - 16f * settle, open);
                    p.ElbowL = 31f + 15f * settle;
                    p.ElbowR = 44f + 14f * settle;
                    p.Look = 18f * open - 9f * settle;
                    break;
                }

                case PlayerAction.HandToEar:
                    // Plantado, las manos detrás de las orejas y un leve vaivén: «no se escucha».
                    Stand(ref p, 9f);
                    float listen = Mathf.SmoothStep(0f, 1f, elapsed / 0.42f);
                    float tilt = Mathf.SmoothStep(0f, 1f, (elapsed - 0.16f) / 0.40f);
                    p.ArmL = -18f - 82f * listen;
                    p.ArmR = -25f + 9f * tilt;
                    p.OutL = 18f + 30f * listen;
                    p.OutR = 18f + 6f * tilt;
                    p.ElbowL = 42f + 79f * listen;
                    p.ElbowR = 45f;
                    p.Lean = 3f + 5f * tilt;
                    p.Roll = (-5f + Mathf.Sin(elapsed * 3.2f) * 2f) * tilt;
                    break;
                case PlayerAction.BadgeKiss:
                {
                    // Primero suelta la camiseta, después eleva los brazos. La
                    // mirada se adelanta a las manos y los codos se abren al final.
                    Stand(ref p, 5f);
                    float release = Mathf.SmoothStep(0f, 1f, (elapsed - KissSeconds + 0.19f) / 0.24f);
                    float raise = Mathf.SmoothStep(0f, 1f, (elapsed - KissSeconds) / 0.38f);
                    float follow = Mathf.SmoothStep(0f, 1f, (elapsed - KissSeconds - 0.06f) / 0.38f);
                    p.ArmR = Mathf.Lerp(-52f, -168f, follow);
                    p.ArmL = Mathf.Lerp(-10f, -168f, raise);
                    p.OutR = Mathf.Lerp(-16f, 14f, release);
                    p.OutL = Mathf.Lerp(28f, 14f, raise) + 15f * Mathf.Sin(raise * Mathf.PI);
                    p.ElbowR = Mathf.Lerp(105f, 54f, release) - 22f * follow;
                    p.ElbowL = Mathf.Lerp(28f, 40f, raise);
                    p.Lean = Mathf.Lerp(8f, -8f, raise);
                    p.Look = Mathf.Lerp(-24f, 30f, Mathf.SmoothStep(0f, 1f, (elapsed - KissSeconds + 0.17f) / 0.42f));
                    break;
                }
                case PlayerAction.Leap:
                case PlayerAction.Cradle:
                case PlayerAction.BellySlide:
                    Stand(ref p, 5f); // el gesto lo pone PartyPoses por encima; esto es de donde sale
                    break;
                case PlayerAction.Hug:
                    Jump(ref p, beat * JumpBeat, HugJump);
                    p.ArmL = -84f;
                    p.ArmR = (own & 1) == 0 ? -84f : -158f; // algunos abrazan con un brazo y agitan el otro
                    p.OutL = 34f;
                    p.OutR = (own & 1) == 0 ? 34f : 16f;
                    p.ElbowL = 42f;
                    p.ElbowR = (own & 1) == 0 ? 42f : 12f + 20f * Mathf.Max(0f, Mathf.Sin(beat * JumpBeat * 2f));
                    p.Lean = 10f;
                    p.Look = 4f;
                    break;
                case PlayerAction.ArmsUp:
                {
                    float phase = beat * JumpBeat + own * 0.9f; // cada uno a su compás
                    Jump(ref p, phase, JumpHeight);
                    float pump = Mathf.Sin(phase * 2f) * 9f;
                    p.ArmL = -124f - pump;
                    p.ArmR = -145f + pump;
                    p.OutL = 29f;
                    p.OutR = 22f;
                    p.ElbowL = 47f + pump;
                    p.ElbowR = 39f - pump;
                    p.Lean = -3f;
                    p.Look = 12f;
                    break;
                }

                case PlayerAction.Dejected: Dejected(ref p, own % DejectedVariants, keeper); break;
            }

            return p;
        }

        private static void Run(ref CelebrationPose p, float elapsed, int variant)
        {
            switch (variant)
            {
                case 0:
                    float bank = Mathf.Sin(elapsed * 3.4f);
                    p.ArmL = -26f + 13f * bank;
                    p.ArmR = -38f - 14f * bank;
                    p.OutL = 56f + 9f * bank;
                    p.OutR = 58f - 8f * bank;
                    p.ElbowL = 32f - 8f * bank;
                    p.ElbowR = 39f + 10f * bank;
                    p.Roll = bank * 7f;
                    break;
                case 1: // el puño derecho en alto
                    p.ArmR = -160f + 12f * Mathf.Sin(elapsed * 9f);
                    p.OutR = 14f;
                    p.ElbowR = 41f;
                    p.ArmL = -18f + 26f * Mathf.Sin(elapsed * 9f);
                    p.OutL = 16f;
                    p.ElbowL = 70f;
                    break;
                case 2: // los dos brazos arriba, bien abiertos
                    float drive = Mathf.Sin(elapsed * 8f);
                    p.ArmL = -152f + 12f * drive;
                    p.ArmR = -152f - 12f * drive;
                    p.OutL = p.OutR = 34f;
                    p.ElbowL = 45f + 11f * drive;
                    p.ElbowR = 37f - 10f * drive;
                    p.Roll = 4f * drive;
                    break;
                default: // los brazos abiertos a los costados, con las palmas al público
                    p.ArmL = p.ArmR = -34f;
                    p.OutL = p.OutR = 60f + 6f * Mathf.Sin(elapsed * 6f);
                    p.ElbowL = p.ElbowR = 30f;
                    break;
            }

            // El festejo nace de la zancada: el segundo hombro acompaña un instante después.
            float left = Mathf.SmoothStep(0f, 1f, (elapsed - 0.06f) / 0.42f);
            float right = Mathf.SmoothStep(0f, 1f, elapsed / 0.38f);
            p.ArmL = Mathf.Lerp(-20f, p.ArmL, left);
            p.OutL = Mathf.Lerp(14f, p.OutL, left);
            p.ElbowL = Mathf.Lerp(68f, p.ElbowL, left);
            p.ArmR = Mathf.Lerp(-30f, p.ArmR, right);
            p.OutR = Mathf.Lerp(12f, p.OutR, right);
            p.ElbowR = Mathf.Lerp(64f, p.ElbowR, right);
            p.Lean = 8f * (1f - right);
            p.Look = 6f * right;
        }

        private static void Stand(ref CelebrationPose p, float legs)
        {
            p.Legs = true;
            p.LegL = -legs * 0.5f;
            p.LegR = legs * 0.5f;
            p.KneeL = p.KneeR = legs;
        }

        /// <summary>Salto en el lugar con trayectoria parabólica y flexión de rodillas en el apoyo.</summary>
        private static void Jump(ref CelebrationPose p, float phase, float height)
        {
            // El tiempo de vuelo depende de la altura. En el piso, amortigua
            // primero y toma impulso de nuevo justo antes del próximo salto.
            float period = 2f * Mathf.PI / JumpBeat;
            float air = 2f * Mathf.Sqrt(2f * height / 9.81f);
            float time = Mathf.Repeat(phase / JumpBeat, period);
            float u = Mathf.Clamp01(time / air);
            float rise = 4f * u * (1f - u);
            float ground = Mathf.Clamp01((time - air) / (period - air));
            float crouch = CrouchLeg * (0.75f * Mathf.Sin(ground * Mathf.PI) + 0.25f * Mathf.Abs(Mathf.Sin(ground * 2f * Mathf.PI)));
            p.Legs = true;
            p.Grounded = false;
            p.LegL = p.LegR = -crouch;
            p.KneeL = p.KneeR = 2f * crouch + 14f * rise;
            p.Lift = rise * height - LegLength * (1f - Mathf.Cos(crouch * Mathf.Deg2Rad));
        }

        private static void Dejected(ref CelebrationPose p, int variant, bool keeper)
        {
            if (keeper)
            {
                // El arquero vencido: sentado sobre los talones, las manos en los muslos y la cabeza gacha.
                p.Legs = true;
                p.Grounded = false;
                p.LegL = -62f;
                p.LegR = -56f;
                p.KneeL = 150f;
                p.KneeR = 146f;
                p.Lift = -SitDrop;
                p.Lean = 14f;
                p.ArmL = p.ArmR = -34f;
                p.OutL = p.OutR = 8f;
                p.ElbowL = p.ElbowR = 24f;
                p.Look = -34f;
                return;
            }

            switch (variant)
            {
                case 0: // las manos en la cabeza
                    p.Lean = 6f;
                    p.ArmL = p.ArmR = -122f;
                    p.OutL = p.OutR = 52f;
                    p.ElbowL = p.ElbowR = 128f;
                    p.Look = -8f;
                    break;
                case 1: // las manos en la cintura, mirando al piso
                    p.Lean = 6f;
                    p.ArmL = p.ArmR = 26f;
                    p.OutL = p.OutR = 40f;
                    p.ElbowL = p.ElbowR = 86f;
                    p.Look = -28f;
                    break;
                default: // doblado, con las manos en las rodillas
                    p.Legs = true;
                    p.LegL = p.LegR = -26f;
                    p.KneeL = p.KneeR = 36f;
                    p.Lean = 44f;
                    p.ArmL = p.ArmR = -46f;
                    p.OutL = p.OutR = 8f;
                    p.ElbowL = p.ElbowR = 12f;
                    p.Look = -20f;
                    break;
            }
        }
    }
}
