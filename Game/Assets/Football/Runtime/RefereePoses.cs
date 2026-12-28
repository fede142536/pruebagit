using UnityEngine;

namespace Football.Game
{
    /// <summary>Gestos del árbitro durante el VAR (D-334). Medidas en metros sobre el esqueleto de los jugadores, como <see cref="FanPoses"/>. No reservan memoria.</summary>
    public static class RefereePoses
    {
        private const float BreathRate = 0.35f, WaveRate = 1.5f, SignRate = 0.9f;

        /// <summary>Escucha el auricular: un dedo en la oreja y la otra mano abierta, pidiendo que esperen.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Listening(float time)
        {
            float breath = FanPoses.Wave(time * BreathRate);
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(2f + breath, 0f, 0f);
            p.Head = new Vector3(8f - 3f * breath, 8f, 7f);
            p.HandR = new Vector3(0.17f, 1.64f, 0.05f);
            p.ElbowR = new Vector3(1f, -0.35f, 0.5f);
            p.HandL = new Vector3(-0.42f, 1.22f + 0.02f * breath, 0.42f);
            p.ElbowL = new Vector3(-0.8f, -0.7f, -0.2f);
            p.WristL = new Vector3(-55f, 0f, 0f);
            return p;
        }

        /// <summary>El rectángulo de la pantalla dibujado en el aire con los dos dedos.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Screen(float time)
        {
            float turn = Mathf.Repeat(time * SignRate, 1f), wide = turn < 0.5f ? Mathf.Lerp(0.05f, 0.36f, turn * 2f) : 0.36f, high = turn < 0.5f ? 1.62f : Mathf.Lerp(1.62f, 1.3f, turn * 2f - 1f);
            FigurePose p = FanPoses.Standing(0f);
            p.Head = new Vector3(0f, 0f, 0f);
            p.HandR = new Vector3(wide, high, 0.42f);
            p.HandL = new Vector3(-wide, high, 0.42f);
            p.ElbowR = new Vector3(1f, -0.8f, 0f);
            p.ElbowL = new Vector3(-1f, -0.8f, 0f);
            return p;
        }

        /// <summary>Vale: el brazo estirado señala el lugar.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Given(float time)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(4f, -10f, 0f);
            p.Head = new Vector3(2f, 6f, 0f);
            p.HandR = new Vector3(0.24f, 1.5f + 0.01f * FanPoses.Wave(time), 0.6f);
            p.ElbowR = new Vector3(1f, -0.5f, 0f);
            return p;
        }

        /// <summary>No vale: los dos brazos se cruzan abajo y se abren.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Wiped(float time)
        {
            float open = FanPoses.Wave(time * WaveRate), x = Mathf.Lerp(-0.12f, 0.58f, open);
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(6f, 0f, 0f);
            p.Head = new Vector3(2f, 0f, 0f);
            p.HandR = new Vector3(x, 1.16f, 0.46f - 0.2f * open);
            p.HandL = new Vector3(-x, 1.1f, 0.42f - 0.2f * open);
            p.ElbowR = new Vector3(1f, -0.3f, -0.4f);
            p.ElbowL = new Vector3(-1f, -0.3f, -0.4f);
            return p;
        }
    }
}
