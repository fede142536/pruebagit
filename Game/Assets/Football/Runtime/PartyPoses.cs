using Football.Core.MatchCore;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Gestos de los festejos de cuerpo entero: el salto con giro, la cuna y la palomita. Medidas en metros sobre el esqueleto de los jugadores, como <see cref="FanPoses"/>; los tiempos son
    /// los del partido (<see cref="CelebrationConfig"/>), así el salto sale justo cuando el jugador se da vuelta. No reservan memoria.
    /// </summary>
    public static class PartyPoses
    {
        /// <summary>Segundos en el aire del salto con giro: lo que tarda la media vuelta.</summary>
        public const float LeapAir = 0.52f;

        private const float LeapRise = 0.5f, LandGive = 0.2f, LandSeconds = 0.4f, RockRate = 0.82f, RockWide = 0.13f, DropSeconds = 0.3f, RiseSeconds = 0.5f, FistRate = 2.1f;

        /// <summary>Verdadero si la acción es uno de estos festejos.</summary>
        /// <param name="action">Acción.</param>
        public static bool Handles(PlayerAction action) => action == PlayerAction.Leap || action == PlayerAction.Cradle || action == PlayerAction.BellySlide
            || action == PlayerAction.ApplaudStand || action == PlayerAction.FistJump;

        /// <summary>Pose de un festejo en un instante.</summary>
        /// <param name="action">Acción (ver <see cref="Handles"/>).</param>
        /// <param name="into">Segundos desde que empezó el gesto.</param>
        /// <param name="clock">Reloj común (s): la fila entera acuna a la vez.</param>
        /// <param name="times">Tiempos de los festejos.</param>
        public static FigurePose Get(PlayerAction action, float into, float clock, CelebrationConfig times)
        {
            return action switch
            {
                PlayerAction.Leap => Leap(into - times.LeapAt),
                PlayerAction.Cradle => Cradle(clock),
                PlayerAction.ApplaudStand => Applaud(into),
                PlayerAction.FistJump => FistJump(into),
                _ => BellySlide(into, into - times.DiveRiseAt)
            };
        }

        private static FigurePose Applaud(float time)
        {
            float entry = Mathf.SmoothStep(0f, 1f, time / 0.24f);
            float clap = Mathf.Pow(Mathf.Max(0f, Mathf.Cos((time - 0.33f) * 22f)), 3f);
            float wave = Mathf.SmoothStep(0f, 1f, (time - 0.99f) / 0.30f);
            float gap = Mathf.Lerp(0.20f, 0.046f, clap);
            FigurePose pose = FanPoses.Standing(0f);
            pose.Hips = new Vector3(0.033f * wave, -0.045f + 0.02f * wave, 0f);
            pose.Trunk = new Vector3(4f - 7f * wave, 12f * wave, -5f * wave);
            pose.Head = new Vector3(-5f - 7f * wave, 7f * Mathf.Sin(time * 4f), 0f);
            pose.HandL = Vector3.Lerp(new Vector3(-gap, 1.37f, 0.37f), new Vector3(-0.26f, 1.10f, 0.19f), wave);
            pose.HandR = Vector3.Lerp(new Vector3(gap, 1.38f, 0.37f), new Vector3(0.37f + 0.05f * Mathf.Sin(time * 15f), 1.75f, 0.13f), wave);
            pose.ElbowL = new Vector3(-0.75f, -1f, -0.15f);
            pose.ElbowR = new Vector3(0.75f, -1f, -0.15f);
            pose.WristR = new Vector3(-3f, 0f, 16f * wave * Mathf.Sin(time * 15f));
            pose.FootL = new Vector3(-0.04f, 0f, 0.07f);
            pose.FootR = new Vector3(0.05f, 0f, -0.06f);
            return FigurePose.Lerp(FanPoses.Standing(0f), pose, entry);
        }

        private static FigurePose FistJump(float time)
        {
            const float takeoff = 0.28f, flight = 0.49f;
            float ready = Mathf.SmoothStep(0f, 1f, time / takeoff);
            float air = Mathf.Clamp01((time - takeoff) / flight);
            float lift = 4f * air * (1f - air);
            float unwind = Mathf.SmoothStep(0f, 1f, air / 0.48f);
            float land = Mathf.SmoothStep(0f, 1f, (time - takeoff - flight) / 0.13f);
            float settle = Mathf.SmoothStep(0f, 1f, (time - 0.9f) / 0.37f);
            float dip = (time < takeoff ? 0.16f * ready : 0.16f * (1f - unwind) + 0.19f * land * (1f - settle));
            float height = 0.30f * lift - dip;
            FigurePose pose = FanPoses.Standing(0f);
            pose.Hips = new Vector3(0.05f * ready, height, -0.06f * ready * (1f - unwind));
            pose.Trunk = new Vector3(18f * ready * (1f - unwind) - 11f * unwind + 14f * land, 21f * ready * (1f - unwind) - 17f * unwind, -8f * lift);
            pose.Head = new Vector3(4f - 18f * lift, -10f * ready * (1f - unwind), 2f);
            pose.HandR = Vector3.Lerp(new Vector3(0.31f, 0.99f, -0.17f), new Vector3(0.34f, 1.86f + height, 0.30f), unwind);
            pose.HandR = Vector3.Lerp(pose.HandR, new Vector3(0.29f, 1.24f + height, 0.24f), land);
            pose.HandL = new Vector3(-0.35f - 0.1f * lift, 1.16f + height + 0.16f * lift, 0.22f - 0.24f * unwind);
            pose.ElbowL = new Vector3(-0.7f, -0.73f, -0.1f);
            pose.ElbowR = new Vector3(0.72f, -0.66f, -0.56f);
            pose.FootR = new Vector3(0.10f, 0.51f * lift, 0.18f * lift - 0.10f * land);
            pose.FootL = new Vector3(-0.08f, 0.25f * lift, -0.13f * lift + 0.13f * land);
            pose.HeelL = 22f * lift;
            pose.HeelR = 36f * lift + 15f * land * (1f - settle);
            return FigurePose.Lerp(FanPoses.Standing(0f), pose, Mathf.SmoothStep(0f, 1f, time / 0.15f));
        }

        /// <summary>El salto con giro: toma envión con los brazos atrás, sube con los puños arriba y cae plantado, con los brazos hacia abajo y el pecho afuera.</summary>
        /// <param name="since">Segundos desde que despegó (negativo = todavía toma envión).</param>
        public static FigurePose Leap(float since)
        {
            if (since < 0f)
            {
                return FigurePose.Lerp(FanPoses.Standing(0f), Crouched(), Mathf.SmoothStep(0f, 1f, 1f + since / 0.4f));
            }

            float u = since / LeapAir;
            if (u < 1f)
            {
                FigurePose air = u < 0.45f ? FigurePose.Lerp(Crouched(), Airborne(), Mathf.SmoothStep(0f, 1f, u / 0.3f)) : FigurePose.Lerp(Airborne(), Planted(0f), Mathf.SmoothStep(0f, 1f, (u - 0.45f) / 0.55f));
                FanPoses.StepIn(ref air, 0f, LeapRise * 4f * u * (1f - u));
                return air;
            }

            float landed = since - LeapAir;
            // Al contacto se mantiene la última pose del vuelo. Absorbe el
            // peso durante 110 ms antes de levantarse, sin saltar 20 cm de golpe.
            const float absorb = 0.11f;
            float give = landed < absorb ? Mathf.SmoothStep(0f, 1f, landed / absorb)
                : Mathf.SmoothStep(1f, 0f, (landed - absorb) / LandSeconds);
            return Planted(give);
        }

        private static FigurePose Crouched()
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.26f, -0.08f);
            p.Trunk = new Vector3(34f, 0f, 0f);
            p.Head = new Vector3(-12f, 0f, 0f);
            p.HandL = new Vector3(-0.36f, 0.86f, -0.32f);
            p.HandR = new Vector3(0.36f, 0.86f, -0.32f);
            p.ElbowL = new Vector3(-0.6f, 0.2f, -1f);
            p.ElbowR = new Vector3(0.6f, 0.2f, -1f);
            return p;
        }

        private static FigurePose Airborne()
        {
            FigurePose p = FanPoses.ArmsUp(0.29f, 1.72f, 0.27f);
            p.Trunk = new Vector3(-5f, 0f, 0f);
            p.FootL = new Vector3(-0.05f, 0.14f, -0.12f);
            p.FootR = new Vector3(0.05f, 0.06f, 0.02f);
            p.HeelL = p.HeelR = 38f;
            return p;
        }

        /// <summary>Plantado, con las piernas abiertas y los dos brazos tirados hacia abajo.</summary>
        /// <param name="give">Cuánto se hunde al caer (0 a 1).</param>
        private static FigurePose Planted(float give)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.11f - LandGive * give, -0.03f);
            p.Trunk = new Vector3(-7f + 20f * give, 0f, 0f);
            p.Head = new Vector3(-9f, 0f, 0f);
            p.HandL = new Vector3(-0.5f, 0.88f - LandGive * give, -0.14f);
            p.HandR = new Vector3(0.5f, 0.88f - LandGive * give, -0.14f);
            p.ElbowL = new Vector3(-1f, 0.1f, -0.8f);
            p.ElbowR = new Vector3(1f, 0.1f, -0.8f);
            p.FootL = new Vector3(-0.23f, 0f, 0f);
            p.FootR = new Vector3(0.23f, 0f, 0f);
            p.KneeL = new Vector3(-0.5f, 0f, 1f);
            p.KneeR = new Vector3(0.5f, 0f, 1f);
            return p;
        }

        /// <summary>La cuna: los antebrazos cruzados sosteniendo al bebé, que se hamaca de un lado al otro.</summary>
        /// <param name="clock">Reloj común (s).</param>
        public static FigurePose Cradle(float clock)
        {
            float sway = Mathf.Sin(clock * RockRate * Mathf.PI * 2f), lift = 0.03f * Mathf.Abs(sway);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0.05f * sway, -0.05f, 0f);
            p.HipsTurn = new Vector3(0f, 0f, -3f * sway);
            p.Trunk = new Vector3(4f, 13f * sway, -7f * sway);
            p.Head = new Vector3(20f, -5f * sway, 5f * sway);
            p.HandL = new Vector3(-0.11f + RockWide * sway, 1.08f + lift, 0.35f);
            p.HandR = new Vector3(0.14f + RockWide * sway, 1.01f + lift, 0.38f);
            p.ElbowL = new Vector3(-0.8f, -1f, 0.1f);
            p.ElbowR = new Vector3(0.8f, -1f, 0.1f);
            p.WristL = new Vector3(0f, 0f, -28f);
            p.WristR = new Vector3(0f, 0f, 28f);
            p.FootL = new Vector3(-0.09f, 0f, 0f);
            p.FootR = new Vector3(0.09f, 0f, 0f);
            return p;
        }

        /// <summary>La palomita: se lanza, resbala de panza con los brazos abiertos y se incorpora de rodillas con los puños apretados.</summary>
        /// <param name="into">Segundos desde que se tiró.</param>
        /// <param name="rising">Segundos desde que se empieza a incorporar (negativo = todavía no).</param>
        public static FigurePose BellySlide(float into, float rising)
        {
            if (rising > 0f)
            {
                return FigurePose.Lerp(OnBelly(1f), OnBothKnees(into), Mathf.SmoothStep(0f, 1f, rising / RiseSeconds));
            }

            float fall = Mathf.Clamp01(into / DropSeconds);
            return FigurePose.Lerp(Diving(), OnBelly(Mathf.Clamp01((into - DropSeconds) * 2.5f)), fall * fall);
        }

        /// <summary>En el aire, estirado hacia adelante.</summary>
        private static FigurePose Diving()
        {
            FigurePose p = OnBelly(0f);
            p.Hips = new Vector3(0f, -0.3f, 0f);
            p.HipsTurn = new Vector3(58f, 0f, 0f);
            p.HandL = new Vector3(-0.3f, 1.2f, 0.95f);
            p.HandR = new Vector3(0.3f, 1.2f, 0.95f);
            p.FootL = new Vector3(-0.05f, 0.2f, -0.62f);
            p.FootR = new Vector3(0.05f, 0.1f, -0.55f);
            return p;
        }

        /// <summary>Boca abajo sobre el césped, con el pecho y la cabeza en alto.</summary>
        /// <param name="open">Cuánto abrió los brazos (0 = hacia adelante, 1 = en cruz).</param>
        private static FigurePose OnBelly(float open)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.8f, -0.1f);
            p.HipsTurn = new Vector3(84f, 0f, 0f);
            p.Trunk = new Vector3(-24f, 0f, 0f);
            p.Head = new Vector3(-42f, 0f, 0f);
            p.HandL = Vector3.Lerp(new Vector3(-0.3f, 0.12f, 0.95f), new Vector3(-0.52f, 0.22f, 0.57f), open);
            p.HandR = new Vector3(-p.HandL.x, p.HandL.y, p.HandL.z);
            p.ElbowL = new Vector3(-0.3f, 1f, -0.4f);
            p.ElbowR = new Vector3(0.3f, 1f, -0.4f);
            p.FootL = new Vector3(-0.06f, 0.14f, -0.86f);
            p.FootR = new Vector3(0.06f, 0.05f, -0.9f);
            p.KneeL = new Vector3(-0.1f, -1f, 0.1f);
            p.KneeR = new Vector3(0.1f, -1f, 0.1f);
            p.HeelL = p.HeelR = 125f;
            return p;
        }

        /// <summary>De rodillas, echado hacia atrás, con los dos puños apretados sacudiéndose.</summary>
        /// <param name="time">Reloj (s).</param>
        private static FigurePose OnBothKnees(float time)
        {
            float beat = 0.07f * FanPoses.Wave(time * FistRate);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.44f, 0.04f);
            p.HipsTurn = new Vector3(-6f, 0f, 0f);
            p.Trunk = new Vector3(-9f, 0f, 0f);
            p.Head = new Vector3(-14f, 0f, 0f);
            p.HandL = new Vector3(-0.33f, 1.18f + beat, 0.24f);
            p.HandR = new Vector3(0.33f, 1.18f + beat, 0.24f);
            p.ElbowL = new Vector3(-0.8f, -1f, -0.1f);
            p.ElbowR = new Vector3(0.8f, -1f, -0.1f);
            p.FootL = new Vector3(-0.05f, 0.02f, -0.42f);
            p.FootR = new Vector3(0.05f, 0.02f, -0.42f);
            p.KneeL = new Vector3(-0.15f, -0.5f, 1f);
            p.KneeR = new Vector3(0.15f, -0.5f, 1f);
            p.HeelL = p.HeelR = 92f;
            return p;
        }
    }
}
