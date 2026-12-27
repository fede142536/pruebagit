using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Gestos del final del partido: las manos enlazadas frente a la gente, el saludo, el que se sienta en el césped, el que lo consuela y el reclamo al árbitro. Medidas en metros sobre
    /// el esqueleto de los jugadores, como <see cref="FanPoses"/>. No reservan memoria.
    /// </summary>
    public static class EndingPoses
    {
        private const float RingHopRate = 1.75f, RingHop = 0.18f, BreathRate = 0.55f, ArgueRate = 1.5f, PullRate = 0.7f, EnoughRate = 0.75f, ClapRate = 1.55f, ClapWide = 0.27f, ShakeRate = 1.9f, WaveRate = 1.15f;

        /// <summary>De la mano de los compañeros: los brazos suben todos juntos y después la fila entera se inclina.</summary>
        /// <param name="gap">Distancia al de al lado (m).</param>
        /// <param name="raise">Cuánto levantaron los brazos (0 a 1).</param>
        /// <param name="bow">Cuánto se inclinaron (0 a 1).</param>
        public static FigurePose Linked(float gap, float raise, float bow)
        {
            FigurePose p = FanPoses.Standing(0f);
            float high = Mathf.Lerp(0.93f, 1.93f, raise), ahead = Mathf.Lerp(0.08f, 0.1f, raise);
            p.Hips = new Vector3(0f, -0.02f - 0.03f * bow, -0.1f * bow);
            p.Trunk = new Vector3(3f - 7f * raise + 46f * bow, 0f, 0f);
            p.Head = new Vector3(2f - 8f * raise + 16f * bow, 0f, 0f);
            p.HandR = Vector3.Lerp(new Vector3(gap * 0.5f, high, ahead), new Vector3(gap * 0.5f, 0.62f, 0.34f), bow);
            p.HandL = new Vector3(-p.HandR.x, p.HandR.y, p.HandR.z);
            p.ElbowR = new Vector3(1f, Mathf.Lerp(-0.6f, -0.2f, raise), -0.3f);
            p.ElbowL = new Vector3(-p.ElbowR.x, p.ElbowR.y, p.ElbowR.z);
            return p;
        }

        /// <summary>Abrazados en ronda o en fila, saltando todos a la vez.</summary>
        /// <param name="gap">Distancia al de al lado (m).</param>
        /// <param name="left">Tiene a alguien a su izquierda.</param>
        /// <param name="right">Tiene a alguien a su derecha.</param>
        /// <param name="time">Reloj común (s).</param>
        /// <param name="late">Atraso de esta persona (s).</param>
        public static FigurePose Together(float gap, bool left, bool right, float time, float late)
        {
            float beat = (time - late) * RingHopRate, hop = RingHop * FanPoses.Hop(beat);
            FigurePose p = ChampionPoses.Shoulders(gap, left, right, 0.55f + 0.45f * FanPoses.Wave(beat));
            p.Trunk = new Vector3(2f + 5f * FanPoses.Wave(beat), 0f, 3f * Mathf.Sin(beat * Mathf.PI));
            p.Head = new Vector3(-6f, 0f, 0f);
            Jump(ref p, hop);
            return p;
        }

        /// <summary>Sentado en el césped, con las rodillas arriba, los brazos sobre ellas y la cabeza gacha.</summary>
        /// <param name="time">Reloj (s): respira hondo.</param>
        public static FigurePose OnTheGrass(float time)
        {
            float breath = FanPoses.Wave(time * BreathRate);
            return new FigurePose
            {
                Hips = new Vector3(0f, -0.79f, -0.16f), HipsTurn = new Vector3(-12f, 0f, 0f), Trunk = new Vector3(36f - 3f * breath, 0f, 0f), Head = new Vector3(38f - 4f * breath, 0f, 0f),
                HandL = new Vector3(0.07f, 0.5f, 0.42f), HandR = new Vector3(-0.07f, 0.47f, 0.44f), ElbowL = new Vector3(-1f, 0.25f, 0.2f), ElbowR = new Vector3(1f, 0.25f, 0.2f),
                WristL = new Vector3(-20f, 0f, 0f), WristR = new Vector3(-20f, 0f, 0f), FootL = new Vector3(-0.06f, 0f, 0.42f), FootR = new Vector3(0.06f, 0f, 0.48f),
                KneeL = new Vector3(-0.2f, 1f, 0.6f), KneeR = new Vector3(0.2f, 1f, 0.6f)
            };
        }

        /// <summary>De pie junto al que está sentado: agachado sobre él, con una mano en su hombro.</summary>
        /// <param name="time">Reloj (s): le da unas palmadas.</param>
        public static FigurePose Consoling(float time)
        {
            float pat = 0.03f * FanPoses.Wave(time * PullRate * 2f);
            FigurePose p = FanPoses.Standing(1f);
            p.Hips = new Vector3(0f, -0.15f, -0.12f);
            p.Trunk = new Vector3(44f, 8f, 0f);
            p.Head = new Vector3(-4f, 0f, 0f);
            p.HandR = new Vector3(0.08f, 0.66f + pat, 0.52f);
            p.ElbowR = new Vector3(1f, -0.2f, -0.2f);
            p.HandL = new Vector3(-0.2f, 0.62f, 0.2f);
            p.ElbowL = new Vector3(-1f, 0.2f, -0.3f);
            p.FootL = new Vector3(-0.05f, 0f, 0.16f);
            p.FootR = new Vector3(0.05f, 0f, -0.08f);
            return p;
        }

        /// <summary>Doblado, con las manos en las rodillas.</summary>
        /// <param name="time">Reloj (s): recupera el aire.</param>
        public static FigurePose OnKnees(float time)
        {
            float breath = FanPoses.Wave(time * BreathRate * 1.4f);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.1f, -0.17f);
            p.Trunk = new Vector3(56f - 5f * breath, 0f, 0f);
            p.Head = new Vector3(14f - 6f * breath, 0f, 0f);
            p.HandL = new Vector3(-0.17f, 0.6f, 0.13f);
            p.HandR = new Vector3(0.17f, 0.6f, 0.13f);
            p.ElbowL = new Vector3(-1f, 0.2f, 0f);
            p.ElbowR = new Vector3(1f, 0.2f, 0f);
            p.FootL = new Vector3(-0.09f, 0f, 0f);
            p.FootR = new Vector3(0.09f, 0f, 0f);
            return p;
        }

        /// <summary>Con las manos en la cintura, mirando el piso.</summary>
        /// <param name="side">Pierna que carga el peso: −1 izquierda, 1 derecha.</param>
        /// <param name="down">Cuánto baja la cabeza (0 a 1).</param>
        public static FigurePose HandsOnHips(float side, float down)
        {
            FigurePose p = FanPoses.Standing(side);
            p.HandL = new Vector3(-0.17f, 1.02f, 0.03f);
            p.HandR = new Vector3(0.17f, 1.02f, 0.03f);
            p.ElbowL = new Vector3(-1f, 0f, -0.45f);
            p.ElbowR = new Vector3(1f, 0f, -0.45f);
            p.Trunk.x = 3f + 6f * down;
            p.Head.x = 6f + 26f * down;
            return p;
        }

        /// <summary>Se tapa la cara con las dos manos.</summary>
        public static FigurePose FaceInHands()
        {
            FigurePose p = FanPoses.Standing(-1f);
            p.Trunk = new Vector3(12f, 0f, 0f);
            p.Head = new Vector3(22f, 0f, 0f);
            p.HandL = new Vector3(-0.055f, 1.53f, 0.21f);
            p.HandR = new Vector3(0.055f, 1.53f, 0.21f);
            p.ElbowL = new Vector3(-0.7f, -1f, 0.2f);
            p.ElbowR = new Vector3(0.7f, -1f, 0.2f);
            return p;
        }

        /// <summary>Le protesta al árbitro: el cuerpo encima y las dos manos abiertas, subiendo y bajando.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Arguing(float time)
        {
            float beat = FanPoses.Wave(time * ArgueRate), other = FanPoses.Wave(time * ArgueRate + 0.3f);
            FigurePose p = FanPoses.Standing(1f);
            p.Trunk = new Vector3(13f + 4f * beat, 5f * Mathf.Sin(time * 2.1f), 0f);
            p.Head = new Vector3(-6f + 5f * other, 4f * Mathf.Sin(time * 3.3f), 0f);
            p.HandL = new Vector3(-0.3f, 1.08f + 0.17f * beat, 0.36f);
            p.HandR = new Vector3(0.3f, 1.08f + 0.2f * other, 0.38f);
            p.ElbowL = new Vector3(-1f, -0.6f, -0.4f);
            p.ElbowR = new Vector3(1f, -0.6f, -0.4f);
            p.WristL = new Vector3(-70f, 0f, 30f);
            p.WristR = new Vector3(-70f, 0f, -30f);
            p.FootR = new Vector3(0.045f, 0f, 0.14f);
            return p;
        }

        /// <summary>Señala el lugar de la jugada con el brazo estirado y la otra mano en la cintura.</summary>
        /// <param name="time">Reloj (s): insiste.</param>
        public static FigurePose Pointing(float time)
        {
            float push = FanPoses.Wave(time * ArgueRate * 0.8f);
            FigurePose p = HandsOnHips(-1f, 0f);
            p.Trunk = new Vector3(6f, 10f, 0f);
            p.Head = new Vector3(0f, -14f, 0f);
            p.HandR = new Vector3(0.52f + 0.05f * push, 1.36f + 0.05f * push, 0.3f);
            p.ElbowR = new Vector3(0.4f, -1f, -0.2f);
            return p;
        }

        /// <summary>No lo puede creer: abre los brazos bien altos y los deja caer.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose Outraged(float time)
        {
            float up = Mathf.SmoothStep(0f, 1f, 1.6f * FanPoses.Wave(time * PullRate) - 0.2f);
            FigurePose p = FanPoses.Standing(-1f);
            p.Trunk = new Vector3(Mathf.Lerp(9f, -5f, up), 0f, 0f);
            p.Head = new Vector3(Mathf.Lerp(10f, -14f, up), 0f, 0f);
            p.HandL = Vector3.Lerp(new Vector3(-0.27f, 0.86f, 0.08f), new Vector3(-0.56f, 1.62f, 0.2f), up);
            p.HandR = Vector3.Lerp(new Vector3(0.27f, 0.86f, 0.08f), new Vector3(0.56f, 1.62f, 0.2f), up);
            p.ElbowL = new Vector3(-0.7f, -0.8f, -0.4f);
            p.ElbowR = new Vector3(0.7f, -0.8f, -0.4f);
            p.WristL = new Vector3(-40f, 0f, 0f);
            p.WristR = new Vector3(-40f, 0f, 0f);
            return p;
        }

        /// <summary>Agarra desde atrás al compañero que protesta y lo tira para llevárselo.</summary>
        /// <param name="time">Reloj (s).</param>
        public static FigurePose HoldingBack(float time)
        {
            float pull = FanPoses.Wave(time * PullRate);
            FigurePose p = FanPoses.Standing(1f);
            p.Hips = new Vector3(0f, -0.07f, -0.05f * pull);
            p.Trunk = new Vector3(4f - 7f * pull, 0f, 0f);
            p.Head = new Vector3(2f, 18f, 0f);
            p.HandL = new Vector3(-0.17f, 1.22f, 0.5f - 0.04f * pull);
            p.HandR = new Vector3(0.17f, 1.16f, 0.5f - 0.04f * pull);
            p.ElbowL = new Vector3(-1f, -0.5f, 0f);
            p.ElbowR = new Vector3(1f, -0.5f, 0f);
            p.FootL = new Vector3(-0.05f, 0f, 0.16f);
            p.FootR = new Vector3(0.06f, 0f, -0.14f);
            return p;
        }

        /// <summary>El árbitro: una palma en alto para frenarlos y el otro brazo señalando el vestuario.</summary>
        /// <param name="time">Reloj (s): insiste.</param>
        public static FigurePose Enough(float time)
        {
            float push = FanPoses.Wave(time * EnoughRate), point = FanPoses.Wave(time * EnoughRate + 0.4f);
            FigurePose p = FanPoses.Standing(1f);
            p.Trunk = new Vector3(-5f, -8f, 0f);
            p.Head = new Vector3(2f, 9f * Mathf.Sin(time * 2.7f), 0f); // dice que no con la cabeza
            p.HandR = new Vector3(0.1f, 1.36f + 0.05f * push, 0.38f + 0.06f * push);
            p.ElbowR = new Vector3(1f, -1f, -0.2f);
            p.WristR = new Vector3(-80f, 0f, 0f);
            p.HandL = new Vector3(-0.4f, 1.24f + 0.1f * point, -0.34f);
            p.ElbowL = new Vector3(-0.5f, -1f, 0.1f);
            return p;
        }

        /// <summary>Apretón de manos con el rival; con la otra mano le palmea el brazo.</summary>
        /// <param name="time">Reloj (s).</param>
        /// <param name="apart">Distancia entre los dos (m).</param>
        public static FigurePose Handshake(float time, float apart)
        {
            float shake = 0.03f * Mathf.Sin(time * ShakeRate * Mathf.PI * 2f);
            FigurePose p = FanPoses.Standing(-1f);
            p.Trunk = new Vector3(7f, -8f, 0f);
            p.Head = new Vector3(2f, 6f, 0f);
            p.HandR = new Vector3(0.02f, 1.06f + shake, apart * 0.5f);
            p.ElbowR = new Vector3(0.8f, -1f, -0.3f);
            p.HandL = new Vector3(-0.21f, 1.3f, apart * 0.72f);
            p.ElbowL = new Vector3(-1f, -0.7f, 0f);
            return p;
        }

        /// <summary>Le agradece a la gente: saluda con el brazo en alto y la mano en el pecho, aplaude bien por encima de la cabeza o aplaude delante del pecho.</summary>
        /// <param name="kind">Gesto: uno de los tres, por turno.</param>
        /// <param name="time">Reloj (s).</param>
        /// <param name="glum">Cuánto pesa el resultado (0 a 1): baja la cabeza y nadie levanta los brazos del todo si perdieron.</param>
        public static FigurePose Thanking(int kind, float time, float glum)
        {
            float clap = FanPoses.Wave(time * ClapRate);
            FigurePose p;
            if (kind % 3 == 0)
            {
                p = FanPoses.ArmsUp(0.3f + 0.12f * Mathf.Sin(time * WaveRate * Mathf.PI * 2f), 2.0f - 0.16f * glum, 0.14f);
                p.HandL = new Vector3(0.05f, 1.3f, 0.19f);
                p.ElbowL = new Vector3(-1f, -0.7f, 0f);
            }
            else if (kind % 3 == 1 && glum < 1f)
            {
                p = FanPoses.ArmsUp(0.05f + ClapWide * clap, 2.07f, 0.2f);
            }
            else
            {
                p = FanPoses.Clapping(ClapWide * 0.8f * clap);
            }

            p.Trunk.x += 7f * glum;
            p.Head.x += 10f * glum;
            return p;
        }

        /// <summary>El árbitro marca el final: pita con la mano en la boca y después señala hacia los vestuarios.</summary>
        /// <param name="time">Segundos que lleva.</param>
        public static FigurePose FinalWhistle(float time)
        {
            FigurePose p = FanPoses.Standing(-1f), q = FanPoses.Standing(-1f);
            p.Trunk = new Vector3(-4f, 0f, 0f);
            p.Head = new Vector3(-6f, 0f, 0f);
            p.HandR = new Vector3(0.035f, 1.555f, 0.17f);
            p.ElbowR = new Vector3(1f, -0.25f, 0.1f);
            p.HandL = new Vector3(-0.5f, 1.72f, 0.08f);
            p.ElbowL = new Vector3(-1f, -0.2f, -0.2f);
            q.HandR = new Vector3(0.74f, 1.5f, 0.14f);
            q.ElbowR = new Vector3(0.2f, -1f, 0f);
            q.Head = new Vector3(0f, 14f, 0f);
            return FigurePose.Lerp(p, q, Mathf.SmoothStep(0f, 1f, (time - 1.15f) / 0.35f));
        }

        /// <summary>Boca arriba en el aire o en los brazos de los demás, con los brazos y las piernas abiertos.</summary>
        /// <param name="height">A qué altura está la espalda (m).</param>
        /// <param name="time">Reloj (s): se sacude.</param>
        public static FigurePose Tossed(float height, float time)
        {
            float kick = 0.09f * Mathf.Sin(time * 5.2f);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.86f, 0f);
            p.HipsTurn = new Vector3(-80f, 0f, 0f);
            p.Trunk = new Vector3(6f, 0f, 0f);
            p.Head = new Vector3(16f, 0f, 0f);
            p.HandL = new Vector3(-0.68f, 0.42f - kick, -0.42f);
            p.HandR = new Vector3(0.68f, 0.42f + kick, -0.42f);
            p.ElbowL = new Vector3(-0.3f, -1f, 0f);
            p.ElbowR = new Vector3(0.3f, -1f, 0f);
            p.FootL = new Vector3(-0.2f, 0.3f + kick, 0.74f);
            p.FootR = new Vector3(0.2f, 0.3f - kick, 0.74f);
            p.KneeL = new Vector3(-0.2f, 1f, 0.2f);
            p.KneeR = new Vector3(0.2f, 1f, 0.2f);
            FanPoses.StepIn(ref p, 0f, height);
            return p;
        }

        /// <summary>Los que lo lanzan: lo reciben con los brazos a la altura del pecho y lo empujan bien arriba.</summary>
        /// <param name="push">Cuánto estiraron los brazos (0 a 1).</param>
        public static FigurePose Tossing(float push)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.1f * (1f - push), -0.03f);
            p.Trunk = new Vector3(Mathf.Lerp(10f, -2f, push), 0f, 0f);
            p.Head = new Vector3(Mathf.Lerp(-12f, -30f, push), 0f, 0f);
            p.HandL = Vector3.Lerp(new Vector3(-0.2f, 1.2f, 0.42f), new Vector3(-0.2f, 1.92f, 0.3f), push);
            p.HandR = Vector3.Lerp(new Vector3(0.2f, 1.2f, 0.42f), new Vector3(0.2f, 1.92f, 0.3f), push);
            p.ElbowL = new Vector3(-0.7f, -1f, 0f);
            p.ElbowR = new Vector3(0.7f, -1f, 0f);
            p.WristL = new Vector3(-60f, 0f, 0f);
            p.WristR = new Vector3(-60f, 0f, 0f);
            return p;
        }

        /// <summary>Tirado boca arriba en el césped, con las manos en la cara y una rodilla levantada.</summary>
        /// <param name="time">Reloj (s): respira hondo.</param>
        public static FigurePose FlatOut(float time)
        {
            float breath = 0.012f * FanPoses.Wave(time * BreathRate);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips = new Vector3(0f, -0.84f, 0f);
            p.HipsTurn = new Vector3(-88f, 0f, 0f);
            p.Trunk = new Vector3(2f, 0f, 0f);
            p.Head = new Vector3(8f, 0f, 0f);
            p.HandL = new Vector3(-0.07f, 0.3f + breath, -0.62f);
            p.HandR = new Vector3(0.07f, 0.31f + breath, -0.6f);
            p.ElbowL = new Vector3(-1f, 0.5f, 0.3f);
            p.ElbowR = new Vector3(1f, 0.5f, 0.3f);
            p.FootL = new Vector3(-0.16f, 0.07f, 0.84f);
            p.FootR = new Vector3(0.12f, 0.02f, 0.42f);
            p.KneeL = new Vector3(-0.3f, 1f, 0f);
            p.KneeR = new Vector3(0.2f, 1f, 0.4f);
            p.HeelL = -60f;
            return p;
        }

        /// <summary>El que se va al vestuario sin mirar a nadie.</summary>
        /// <param name="kind">Gesto: manos en la cintura, en la cabeza o tapándose la cara.</param>
        public static FigurePose LeavingSour(int kind) => kind % 4 == 0 ? FanPoses.Suffering() : kind % 4 == 2 ? FaceInHands() : HandsOnHips(kind % 2 == 0 ? 1f : -1f, 1f);

        private static void Jump(ref FigurePose pose, float hop)
        {
            FanPoses.Land(ref pose, hop);
            FanPoses.StepIn(ref pose, 0f, hop);
        }
    }
}
