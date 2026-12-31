using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Gestos de los jugadores y del árbitro durante la entrada: los nervios de la manga, el saludo a la tribuna, la mano de los capitanes, la moneda y la arenga.
    /// Medidas en metros sobre el esqueleto de los jugadores, como <see cref="FanPoses"/>. No reservan memoria.
    /// </summary>
    public static class EntrancePoses
    {
        /// <summary>Formas distintas de esperar en la manga.</summary>
        public const int Waits = 6;

        /// <summary>Formas distintas de saludar a la gente.</summary>
        public const int Greetings = 6;

        /// <summary>Saludo que arranca al salir de la manga, en lugar de repetirse en bucle.</summary>
        public const int BadgeSalute = 5;

        private const float HopRate = 1.7f, HopHeight = 0.055f, ShakeRate = 3.2f, SwayRate = 0.21f, NeckRate = 0.33f, BreathRate = 0.35f;
        private const float WaveRate = 1.5f, ClapRate = 1.9f, ShakeHandsRate = 1.7f, HuddleRate = 1.25f, HuddleHop = 0.035f;
        private const float CoinReach = 0.36f, CoinGazeUp = 9f, CoinGazeTurn = 26f, PalmReach = 0.1f; // de la muñeca al centro de la palma

        /// <summary>Espera en la manga: salta en el lugar, sacude los brazos, mueve el cuello, se acomoda, aplaude bajito o mira a los de la otra fila.</summary>
        /// <param name="kind">Cuál (0 a <see cref="Waits"/> − 1).</param>
        /// <param name="time">Reloj de la persona (s).</param>
        /// <param name="other">Hacia dónde está la otra fila: 1 a su derecha, −1 a su izquierda.</param>
        public static FigurePose Waiting(int kind, float time, float other)
        {
            float sway = Mathf.Sin(time * SwayRate * Mathf.PI * 2f), breath = Mathf.Sin(time * BreathRate * Mathf.PI * 2f);
            FigurePose p = FanPoses.Standing(sway);
            p.Trunk.x += breath * 1.2f;
            switch (kind)
            {
                case 0:
                    // En puntas de pie, saltando en el lugar.
                    float hop = HopHeight * FanPoses.Hop(time * HopRate);
                    p = FanPoses.Standing(0f);
                    p.HandL = new Vector3(-0.27f, 1.06f + hop * 0.6f, 0.22f);
                    p.HandR = new Vector3(0.27f, 1.06f + hop * 0.6f, 0.22f);
                    FanPoses.Land(ref p, hop);
                    FanPoses.StepIn(ref p, 0f, hop);
                    break;
                case 1:
                    // Afloja los brazos.
                    float shake = Mathf.Sin(time * ShakeRate * Mathf.PI * 2f) * 0.035f;
                    p.HandL += new Vector3(-0.05f + shake, 0f, 0.02f - shake);
                    p.HandR += new Vector3(0.05f + shake, 0f, 0.02f + shake);
                    p.Head = new Vector3(5f, 0f, 14f * Mathf.Sin(time * NeckRate * Mathf.PI * 2f));
                    break;
                case 2:
                    // Manos en la cintura.
                    p.HandL = new Vector3(-0.2f, 1.02f, 0.07f);
                    p.HandR = new Vector3(0.2f, 1.02f, 0.07f);
                    p.ElbowL = new Vector3(-1f, 0f, -0.45f);
                    p.ElbowR = new Vector3(1f, 0f, -0.45f);
                    p.Head = new Vector3(2f, other * 10f * FanPoses.Wave(time * 0.14f), 0f);
                    break;
                case 3:
                    p = FanPoses.Clapping(0.12f * FanPoses.Wave(time * ClapRate * 0.8f));
                    p.HandL += new Vector3(0f, -0.13f, -0.04f);
                    p.HandR += new Vector3(0f, -0.13f, -0.04f);
                    break;
                case 4:
                    // Mira de reojo a los de la otra fila.
                    p.Head = new Vector3(1f, other * 34f * Mathf.SmoothStep(0f, 1f, 1.6f * Mathf.Sin(time * 0.9f)), 0f);
                    break;
                default:
                    // Se acomoda los puños.
                    p.HandL = new Vector3(-0.03f, 1.15f + 0.02f * sway, 0.27f);
                    p.HandR = new Vector3(0.05f, 1.17f, 0.3f);
                    p.ElbowL = new Vector3(-1f, -0.5f, -0.2f);
                    p.ElbowR = new Vector3(1f, -0.5f, -0.2f);
                    p.Head = new Vector3(16f, 0f, 0f);
                    break;
            }

            return p;
        }

        /// <summary>Saludo a la tribuna de la cintura para arriba, caminando o formado.</summary>
        /// <param name="kind">Cuál (0 a <see cref="Greetings"/> − 1).</param>
        /// <param name="time">Reloj de la persona (s).</param>
        public static FigurePose Greeting(int kind, float time)
        {
            float wave = Mathf.Sin(time * WaveRate * Mathf.PI * 2f);
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(-3f, 0f, 0f);
            p.Head = new Vector3(-9f, 0f, 0f);
            switch (kind)
            {
                case 0:
                    // Un brazo en alto, saludando.
                    p.HandR = new Vector3(0.36f + 0.07f * wave, 1.95f, 0.08f);
                    p.ElbowR = new Vector3(1f, -0.1f, -0.1f);
                    p.WristR = new Vector3(0f, 0f, -20f * Mathf.Sin(time * WaveRate * Mathf.PI * 2f - 0.55f));
                    p.Trunk.y = 9f + 4f * wave;
                    p.Head.y = 15f + 10f * Mathf.Sin(time * 2f);
                    return p;
                case 1:
                    // Aplaude por encima de la cabeza.
                    float open = 0.035f + 0.17f * FanPoses.Wave(time * ClapRate);
                    p = FanPoses.ArmsUp(open, 1.93f, 0.16f);
                    p.HeelL = p.HeelR = 0f;
                    return p;
                case 2:
                    // Los dos brazos abiertos hacia la gente.
                    p = FanPoses.ArmsUp(0.52f + 0.03f * wave, 1.86f, 0.1f);
                    p.HeelL = p.HeelR = 0f;
                    return p;
                case 3:
                    // El puño en el pecho, sobre el escudo.
                    p.HandR = new Vector3(-0.07f, 1.3f, 0.19f + 0.05f * FanPoses.Hop(time * 1.6f));
                    p.ElbowR = new Vector3(1f, -0.7f, 0f);
                    p.Head = new Vector3(-3f, 0f, 0f);
                    return p;
                case BadgeSalute:
                    // Saluda a la popular: toca el escudo, asiente y alza el puño.
                    float reach = Mathf.SmoothStep(0f, 1f, (time - 0.42f) / 0.52f);
                    float arc = 4f * reach * (1f - reach);
                    p.HandR = Vector3.Lerp(new Vector3(-0.075f, 1.32f, 0.21f), new Vector3(0.33f, 1.96f, 0.1f), reach);
                    p.HandR.z += 0.23f * arc;
                    p.HandR.y += 0.04f * reach * wave;
                    p.ElbowR = new Vector3(1f, -0.65f * (1f - reach), -0.22f);
                    p.Trunk.y = 12f * reach;
                    p.Head = new Vector3(12f * (1f - reach) - 9f * reach, 16f * reach, 0f);
                    return p;
                default:
                    p = FanPoses.Clapping(0.16f * FanPoses.Wave(time * ClapRate));
                    return p;
            }
        }

        /// <summary>Se persigna al pisar la cancha: frente, pecho y hombros.</summary>
        /// <param name="u">Avance del gesto (0 a 1).</param>
        public static FigurePose CrossSelf(float u)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Head = new Vector3(9f, 0f, 0f);
            var brow = new Vector3(0.02f, 1.62f, 0.2f);
            var chest = new Vector3(0f, 1.24f, 0.24f);
            var left = new Vector3(-0.15f, 1.4f, 0.19f);
            var right = new Vector3(0.13f, 1.4f, 0.2f);
            float s = Mathf.Clamp01(u) * 4f;
            p.HandR = s < 1f ? Vector3.Lerp(p.HandR, brow, Mathf.SmoothStep(0f, 1f, s)) : s < 2f ? Vector3.Lerp(brow, chest, Mathf.SmoothStep(0f, 1f, s - 1f))
                : s < 3f ? Vector3.Lerp(chest, left, Mathf.SmoothStep(0f, 1f, s - 2f)) : Vector3.Lerp(left, right, Mathf.SmoothStep(0f, 1f, s - 3f));
            p.ElbowR = new Vector3(1f, -0.8f, 0.1f);
            return p;
        }

        /// <summary>La pelota contra el pecho, con las dos manos (el árbitro, al frente de la fila).</summary>
        public static FigurePose HoldingBall()
        {
            FigurePose p = FanPoses.Standing(0f);
            p.HandL = new Vector3(-0.115f, 1.13f, 0.27f);
            p.HandR = new Vector3(0.115f, 1.13f, 0.27f);
            p.ElbowL = new Vector3(-1f, -0.6f, -0.3f);
            p.ElbowR = new Vector3(1f, -0.6f, -0.3f);
            return p;
        }

        /// <summary>La mano entre capitanes; al soltarse, los dos siguen la moneda con la mirada.</summary>
        /// <param name="time">Segundos del apretón.</param>
        /// <param name="reach">A cuántos metros por delante se encuentran las manos.</param>
        /// <param name="held">Cuánto extendió el brazo (0 a 1).</param>
        /// <param name="coin">Cuánto mira la moneda (0 a 1).</param>
        /// <param name="referee">Hacia dónde está el árbitro: 1 a su derecha, −1 a su izquierda.</param>
        public static FigurePose Handshake(float time, float reach, float held, float coin, float referee)
        {
            FigurePose p = FanPoses.Standing(1f);
            float pump = 0.028f * Mathf.Sin(time * ShakeHandsRate * Mathf.PI * 2f);
            p.Trunk = new Vector3(5f * held, 6f * held, 0f);
            p.Head = new Vector3(1f - CoinGazeUp * coin, CoinGazeTurn * referee * coin, 0f);
            p.HandR = Vector3.Lerp(p.HandR, new Vector3(0.05f, 1.04f + pump, reach - PalmReach), held);
            p.ElbowR = new Vector3(0.7f, -1f, -0.2f);
            return p;
        }

        /// <summary>La mano al pasar, en el saludo entre los dos equipos: se la da al que tiene al lado y lo mira.</summary>
        /// <param name="at">Dónde se encuentran las manos: a la derecha y hacia adelante (m).</param>
        /// <param name="held">Cuánto extendió el brazo (0 a 1).</param>
        /// <param name="turn">Cuánto se da vuelta hacia el otro (grados, positivo = a la derecha).</param>
        /// <param name="time">Reloj de la persona (s).</param>
        public static FigurePose PassingHand(Vector2 at, float held, float turn, float time)
        {
            FigurePose p = FanPoses.Standing(0f);
            float pump = 0.02f * Mathf.Sin(time * ShakeHandsRate * Mathf.PI * 2f);
            float far = Mathf.Max(0.1f, at.magnitude), palm = Mathf.Max(0f, far - PalmReach) / far;
            p.Trunk = new Vector3(3f, turn * 0.35f * held, 0f);
            p.Head = new Vector3(1f, turn * (0.35f + 0.25f * held), 0f);
            p.HandR = Vector3.Lerp(p.HandR, new Vector3(at.x * palm, 1.06f + pump, at.y * palm), held);
            p.ElbowR = new Vector3(0.7f, -1f, -0.2f);
            return p;
        }

        /// <summary>Tira la moneda con el pulgar y la sigue con la mirada.</summary>
        /// <param name="u">Avance: 0 = la muestra, 1 = la recibe.</param>
        public static FigurePose Coin(float u)
        {
            FigurePose p = FanPoses.Standing(-1f);
            float flick = Mathf.Sin(Mathf.Clamp01(u * 4f) * Mathf.PI) * 0.1f;
            p.HandR = new Vector3(0.1f, 1.16f + flick, CoinReach);
            p.ElbowR = new Vector3(1f, -0.8f, -0.2f);
            p.Head = new Vector3(Mathf.Lerp(14f, -26f, Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI)), 3f, 0f);
            return p;
        }

        /// <summary>Dónde nace la moneda respecto del árbitro: altura y distancia por delante (m).</summary>
        public static readonly Vector3 CoinHand = new Vector3(0.08f, 1.24f, CoinReach + 0.12f);

        /// <summary>La arenga: inclinado hacia el centro de la ronda, los brazos sobre los hombros de los de al lado, saltando todos a la vez.</summary>
        /// <param name="time">Reloj común de la ronda (s).</param>
        /// <param name="person">Número del jugador: cambia un poco la cabeza.</param>
        /// <param name="shoulder">Distancia al de al lado (m).</param>
        public static FigurePose Huddle(float time, int person, float shoulder)
        {
            float hop = HuddleHop * FanPoses.Hop(time * HuddleRate), nod = Mathf.Sin(time * HuddleRate * Mathf.PI * 2f + person);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.05f, -0.1f);
            p.HipsTurn = new Vector3(13f, 0f, 0f);
            p.Trunk = new Vector3(15f, 0f, 0f);
            p.Head = new Vector3(6f + 5f * nod, 12f * Mathf.Sin(person * 2.4f + time * 0.6f), 0f);
            p.HandL = new Vector3(-shoulder, 1.4f, 0.13f);
            p.HandR = new Vector3(shoulder, 1.4f, 0.13f);
            p.ElbowL = new Vector3(-0.3f, -0.5f, -1f);
            p.ElbowR = new Vector3(0.3f, -0.5f, -1f);
            p.FootL = new Vector3(-0.07f, 0f, -0.05f);
            p.FootR = new Vector3(0.07f, 0f, 0.03f);
            FanPoses.Land(ref p, hop);
            FanPoses.StepIn(ref p, 0f, hop);
            return p;
        }
    }
}
