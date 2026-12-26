using UnityEngine;

namespace Football.Game
{
    /// <summary>Momentos de un hincha en la foto de la hinchada (<see cref="CrowdAtlas"/>); el orden es el de los cuadros y lo conoce el shader.</summary>
    public enum FanFrame
    {
        /// <summary>Mira el partido, parado.</summary>
        CalmA,
        /// <summary>Mira el partido de otra manera (brazos cruzados, manos en los bolsillos, el teléfono…).</summary>
        CalmB,
        /// <summary>Canta con el brazo hacia la cancha.</summary>
        ChantA,
        /// <summary>Canta con el brazo a mitad de camino.</summary>
        ChantMid,
        /// <summary>Canta con el brazo en alto.</summary>
        ChantB,
        /// <summary>Aplaude: manos separadas.</summary>
        ClapOpen,
        /// <summary>Aplaude: manos juntas.</summary>
        Clap,
        /// <summary>Brazos en alto, abiertos.</summary>
        ArmsWide,
        /// <summary>Puños en alto.</summary>
        Fists,
        /// <summary>Sufre: manos a la cabeza.</summary>
        Suffer,
        /// <summary>Sentado.</summary>
        SeatedA,
        /// <summary>Sentado, inclinado hacia delante.</summary>
        SeatedB
    }

    /// <summary>Poses de la gente que rodea la cancha: hinchas, suplentes y fotógrafos. Medidas en metros sobre el esqueleto de los jugadores.</summary>
    public static class FanPoses
    {
        /// <summary>Cantidad de momentos por hincha.</summary>
        public const int Frames = (int)FanFrame.SeatedB + 1;

        private const float ClapGap = 0.17f; // separación de cada palma al abrir el aplauso (m)

        /// <summary>Parado y suelto: el peso en una pierna y los brazos a los costados.</summary>
        /// <param name="side">Pierna que carga el peso: −1 izquierda, 1 derecha.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Standing(float side)
        {
            return new FigurePose
            {
                Hips = new Vector3(0.035f * side, -0.018f, 0f), HipsTurn = new Vector3(0f, 6f * side, -3f * side), Trunk = new Vector3(3f, -4f * side, 4.5f * side), Head = new Vector3(4f, -6f * side, -1.5f * side),
                HandL = new Vector3(-0.31f + 0.02f * side, 0.955f, 0.09f), HandR = new Vector3(0.31f + 0.02f * side, 0.955f, 0.09f),
                ElbowL = new Vector3(-0.6f, 0f, -1f), ElbowR = new Vector3(0.6f, 0f, -1f),
                FootL = new Vector3(-0.045f, 0f, side < 0f ? 0f : 0.05f), FootR = new Vector3(0.045f, 0f, side > 0f ? 0f : 0.05f),
                KneeL = new Vector3(-0.22f, 0f, 1f), KneeR = new Vector3(0.22f, 0f, 1f)
            };
        }

        /// <summary>Manos en los bolsillos.</summary>
        /// <param name="side">Pierna que carga el peso.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Pockets(float side)
        {
            FigurePose p = Standing(side);
            p.HandL = new Vector3(-0.215f, 0.985f, 0.075f);
            p.HandR = new Vector3(0.215f, 0.985f, 0.075f);
            p.ElbowL = new Vector3(-1f, 0f, -0.75f);
            p.ElbowR = new Vector3(1f, 0f, -0.75f);
            return p;
        }

        /// <summary>Brazos cruzados.</summary>
        /// <param name="side">Pierna que carga el peso.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Crossed(float side)
        {
            FigurePose p = Standing(side);
            p.Trunk = new Vector3(-1f, 0f, 2f * side);
            p.HandL = new Vector3(0.12f, 1.225f, 0.165f); // esta mano queda debajo del otro brazo
            p.HandR = new Vector3(-0.1f, 1.275f, 0.215f);
            p.ElbowL = new Vector3(-1f, -1.2f, 0.1f);
            p.ElbowR = new Vector3(1f, -1.2f, 0.1f);
            return p;
        }

        /// <summary>El teléfono frente a la cara.</summary>
        /// <param name="up">Altura extra (m): filma por encima de los demás.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Filming(float up)
        {
            FigurePose p = Standing(1f);
            p.HandL = new Vector3(-0.055f, 1.5f + up, 0.4f);
            p.HandR = new Vector3(0.055f, 1.5f + up, 0.4f);
            p.ElbowL = new Vector3(-1f, -1.4f, 0f);
            p.ElbowR = new Vector3(1f, -1.4f, 0f);
            p.WristL = p.WristR = new Vector3(-20f, 0f, 0f);
            return p;
        }

        /// <summary>Una mano al mentón, el otro brazo la sostiene.</summary>
        /// <returns>La pose.</returns>
        public static FigurePose Thinking()
        {
            FigurePose p = Crossed(-1f);
            p.HandR = new Vector3(0.045f, 1.475f, 0.2f);
            p.ElbowR = new Vector3(0.55f, -1f, 0.35f);
            p.WristR = new Vector3(-25f, 0f, 0f);
            p.Head = new Vector3(8f, 4f, 0f);
            return p;
        }

        /// <summary>Alienta con un brazo; el otro acompaña.</summary>
        /// <param name="high">0 = el brazo extendido hacia la cancha; 1 = en alto.</param>
        /// <param name="bounce">Cuánto dobla las rodillas (0–1).</param>
        /// <returns>La pose.</returns>
        public static FigurePose Chant(float high, float bounce)
        {
            FigurePose p = Standing(-1f);
            p.Hips = new Vector3(-0.02f, -0.02f - 0.05f * bounce, 0f);
            p.Trunk = new Vector3(Mathf.Lerp(9f, -3f, high), Mathf.Lerp(-12f, 3f, high), Mathf.Lerp(2f, -6f, high));
            p.Head = new Vector3(Mathf.Lerp(-2f, -10f, high), Mathf.Lerp(10f, 0f, high), 0f);
            p.HandR = Vector3.Lerp(new Vector3(0.25f, 1.55f, 0.52f), new Vector3(0.31f, 1.98f, 0.14f), high);
            p.ElbowR = Vector3.Lerp(new Vector3(0.7f, -1f, 0f), new Vector3(1f, -0.2f, -0.3f), high);
            p.WristR = new Vector3(Mathf.Lerp(-35f, 10f, high), 0f, 0f);
            p.HandL = Vector3.Lerp(new Vector3(-0.31f, 1.03f, 0.12f), new Vector3(-0.27f, 1.17f, 0.3f), high);
            p.ElbowL = new Vector3(-0.7f, -0.3f, -1f);
            return p;
        }

        /// <summary>Aplaude delante del pecho.</summary>
        /// <param name="open">Separación de las palmas (m).</param>
        /// <returns>La pose.</returns>
        public static FigurePose Clapping(float open)
        {
            FigurePose p = Standing(1f);
            p.HandL = new Vector3(-0.035f - open, 1.36f, 0.34f);
            p.HandR = new Vector3(0.035f + open, 1.38f, 0.33f);
            p.ElbowL = new Vector3(-1f, -1.1f, 0f);
            p.ElbowR = new Vector3(1f, -1.1f, 0f);
            p.WristL = new Vector3(-40f, 0f, 12f);
            p.WristR = new Vector3(-40f, 0f, -12f);
            p.Head = new Vector3(-2f, 0f, 0f);
            return p;
        }

        /// <summary>Los dos brazos en alto.</summary>
        /// <param name="wide">Separación de cada mano respecto del centro (m).</param>
        /// <param name="lift">Altura de las muñecas (m).</param>
        /// <param name="forward">Cuánto van hacia delante (m).</param>
        /// <returns>La pose.</returns>
        public static FigurePose ArmsUp(float wide, float lift, float forward)
        {
            FigurePose p = Standing(-1f);
            p.Hips = Vector3.zero;
            p.HipsTurn = Vector3.zero;
            p.Trunk = new Vector3(-7f, 0f, 0f);
            p.Head = new Vector3(-14f, 0f, 0f);
            p.HandL = new Vector3(-wide, lift, forward);
            p.HandR = new Vector3(wide, lift, forward);
            p.ElbowL = new Vector3(-1f, 0f, 0.15f);
            p.ElbowR = new Vector3(1f, 0f, 0.15f);
            p.FootL = new Vector3(-0.06f, 0f, 0f);
            p.FootR = new Vector3(0.06f, 0f, 0f);
            p.HeelL = p.HeelR = 18f;
            return p;
        }

        /// <summary>Abrazado al de al lado, con el otro brazo en alto.</summary>
        /// <param name="side">Hacia dónde está el otro: 1 a su derecha, −1 a su izquierda.</param>
        /// <param name="punch">Cuánto sube el puño libre (0–1).</param>
        /// <returns>La pose.</returns>
        public static FigurePose Embraced(float side, float punch)
        {
            FigurePose p = ArmsUp(0.3f, 1.8f, 0.2f);
            p.Trunk = new Vector3(-4f, 0f, -5f * side);
            p.Head = new Vector3(-12f, 12f * side, 0f);
            var over = new Vector3(0.52f * side, 1.55f, -0.06f);
            var free = new Vector3(-0.3f * side, Mathf.Lerp(1.68f, 1.97f, punch), Mathf.Lerp(0.3f, 0.08f, punch));
            p.HandR = side > 0f ? over : free;
            p.HandL = side > 0f ? free : over;
            p.ElbowR = side > 0f ? new Vector3(0.4f, -1f, -0.4f) : new Vector3(1f, -0.3f, 0.2f);
            p.ElbowL = side > 0f ? new Vector3(-1f, -0.3f, 0.2f) : new Vector3(-0.4f, -1f, -0.4f);
            return p;
        }

        /// <summary>Abrazo de frente: un brazo por encima del hombro del otro y el otro por la espalda, con la cabeza al costado de la suya.</summary>
        /// <param name="squeeze">Cuánto aprieta (0–1).</param>
        /// <returns>La pose, para dos personas enfrentadas a <see cref="HugGap"/>.</returns>
        public static FigurePose Hugging(float squeeze)
        {
            FigurePose p = ArmsUp(0.3f, 1.8f, 0.2f);
            p.Hips = new Vector3(-0.11f, 0f, 0.02f);
            p.Trunk = new Vector3(8f + 3f * squeeze, 0f, 11f);
            p.Head = new Vector3(6f, 24f, 4f);
            p.HandR = new Vector3(-0.1f, 1.44f - 0.03f * squeeze, 0.38f);
            p.ElbowR = new Vector3(1f, 0.1f, -0.2f);
            p.HandL = new Vector3(0.06f, 1.2f, 0.41f - 0.03f * squeeze);
            p.ElbowL = new Vector3(-1f, -0.35f, 0f);
            p.WristL = new Vector3(0f, -50f, 0f);
            p.WristR = new Vector3(0f, 50f, 0f);
            return p;
        }

        /// <summary>Separación (m) de dos personas que se abrazan de frente (<see cref="Hugging"/>).</summary>
        public const float HugGap = 0.24f;

        /// <summary>Corre toda la pose hacia delante y hacia arriba, sin mover a la persona de su lugar.</summary>
        /// <param name="pose">Pose que se ajusta.</param>
        /// <param name="ahead">Metros hacia delante.</param>
        /// <param name="up">Metros hacia arriba.</param>
        public static void StepIn(ref FigurePose pose, float ahead, float up)
        {
            var step = new Vector3(0f, up, ahead);
            pose.Hips += step;
            pose.HandL += step;
            pose.HandR += step;
            pose.FootL += step;
            pose.FootR += step;
        }

        /// <summary>En la ronda: inclinado hacia el medio, la cabeza al costado de las otras y los brazos abiertos hacia los de al lado (los cierra <see cref="HugArms"/>).</summary>
        /// <param name="squeeze">Cuánto aprieta (0–1).</param>
        /// <param name="tilt">Para qué lado ladea la cabeza: −1 o 1.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Huddled(float squeeze, float tilt)
        {
            FigurePose p = ArmsUp(0.36f, 1.5f, 0.3f);
            p.Trunk = new Vector3(9f + 4f * squeeze, 0f, 3f * tilt);
            p.Head = new Vector3(4f - 6f * squeeze, 14f * tilt, 7f * tilt);
            p.ElbowL = new Vector3(-1f, 0.1f, -0.2f);
            p.ElbowR = new Vector3(1f, 0.1f, -0.2f);
            return p;
        }

        /// <summary>Se tira encima de un abrazo desde atrás: los dos brazos por encima de los hombros de los otros.</summary>
        /// <param name="squeeze">Cuánto aprieta (0–1).</param>
        /// <returns>La pose.</returns>
        public static FigurePose PilingOn(float squeeze)
        {
            FigurePose p = ArmsUp(0.36f, 1.56f, 0.36f + 0.03f * squeeze);
            p.Trunk = new Vector3(9f, 0f, 0f);
            p.Head = new Vector3(-10f, 0f, 0f);
            p.ElbowL = new Vector3(-1f, -0.6f, -0.2f);
            p.ElbowR = new Vector3(1f, -0.6f, -0.2f);
            return p;
        }

        /// <summary>Altura de un saltito (0–1).</summary>
        /// <param name="beat">Saltos dados.</param>
        /// <returns>0 en el piso, 1 en lo más alto.</returns>
        public static float Hop(float beat) => Mathf.Abs(Mathf.Sin(beat * Mathf.PI));

        /// <summary>Vaivén suave entre 0 y 1.</summary>
        /// <param name="beat">Vueltas dadas.</param>
        /// <returns>El valor.</returns>
        public static float Wave(float beat) => 0.5f - 0.5f * Mathf.Cos(beat * Mathf.PI * 2f);

        /// <summary>En el aire estira los pies; al caer, dobla las rodillas.</summary>
        /// <param name="pose">Pose que se ajusta.</param>
        /// <param name="hop">Altura del salto (m).</param>
        public static void Land(ref FigurePose pose, float hop)
        {
            float land = Mathf.Clamp01(1f - hop * 12f);
            pose.Hips.y -= 0.07f * land;
            pose.HeelL = pose.HeelR = Mathf.Lerp(34f, 0f, land);
            pose.FootL.y = pose.FootR.y = 0.03f * (1f - land);
        }

        /// <summary>Revolea algo por encima de la cabeza con la mano derecha.</summary>
        /// <param name="turns">Vueltas dadas.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Whirling(float turns)
        {
            const float Radius = 0.13f;
            float a = turns * Mathf.PI * 2f;
            FigurePose p = ArmsUp(0.3f, 1.9f, 0.1f);
            p.Trunk = new Vector3(-5f, -6f, -5f);
            p.HandR = new Vector3(0.24f + Radius * Mathf.Cos(a), 1.97f, 0.04f + Radius * Mathf.Sin(a));
            p.ElbowR = new Vector3(1f, -0.3f, 0.3f);
            p.HandL = new Vector3(-0.36f, 1.6f, 0.3f);
            p.ElbowL = new Vector3(-0.8f, -1f, 0f);
            return p;
        }

        /// <summary>Manos a la cabeza.</summary>
        /// <returns>La pose.</returns>
        public static FigurePose Suffering()
        {
            FigurePose p = Standing(1f);
            p.Trunk = new Vector3(9f, 0f, 0f);
            p.Head = new Vector3(13f, 0f, 3f);
            p.HandL = new Vector3(-0.15f, 1.79f, 0.1f);
            p.HandR = new Vector3(0.15f, 1.79f, 0.1f);
            p.ElbowL = new Vector3(-1f, 0.1f, 0.35f);
            p.ElbowR = new Vector3(1f, 0.1f, 0.35f);
            p.WristL = new Vector3(0f, 0f, -45f);
            p.WristR = new Vector3(0f, 0f, 45f);
            return p;
        }

        private const float SeatHips = -0.47f, SeatBack = -0.14f, SeatFeet = 0.2f;

        /// <summary>Sentado.</summary>
        /// <param name="lean">Cuánto se inclina hacia delante (0–1): con 1 apoya los codos en las rodillas.</param>
        /// <param name="open">Separación de las rodillas (m).</param>
        /// <returns>La pose.</returns>
        public static FigurePose Seated(float lean, float open)
        {
            return new FigurePose
            {
                Hips = new Vector3(0f, SeatHips, SeatBack), HipsTurn = new Vector3(Mathf.Lerp(-8f, 10f, lean), 0f, 0f), Trunk = new Vector3(Mathf.Lerp(12f, 34f, lean), 0f, 0f), Head = new Vector3(Mathf.Lerp(-2f, -30f, lean), 0f, 0f),
                HandL = Vector3.Lerp(new Vector3(-0.17f, 0.67f, 0.22f), new Vector3(-0.045f, 0.74f, 0.42f), lean), HandR = Vector3.Lerp(new Vector3(0.17f, 0.67f, 0.22f), new Vector3(0.045f, 0.76f, 0.42f), lean),
                ElbowL = new Vector3(-1f, -0.4f, -0.4f), ElbowR = new Vector3(1f, -0.4f, -0.4f), WristL = new Vector3(-30f, 0f, 0f), WristR = new Vector3(-30f, 0f, 0f),
                FootL = new Vector3(-0.03f - open, 0f, SeatFeet), FootR = new Vector3(0.03f + open, 0f, SeatFeet), KneeL = new Vector3(-0.25f - open, 0.35f, 1f), KneeR = new Vector3(0.25f + open, 0.35f, 1f)
            };
        }

        /// <summary>Sentado, con los brazos cruzados.</summary>
        /// <param name="open">Separación de las rodillas (m).</param>
        /// <returns>La pose.</returns>
        public static FigurePose SeatedCrossed(float open)
        {
            FigurePose p = Seated(0f, open), arms = Crossed(1f);
            var drop = new Vector3(0f, SeatHips + 0.02f, SeatBack + 0.02f);
            p.HandL = arms.HandL + drop;
            p.HandR = arms.HandR + drop;
            p.ElbowL = arms.ElbowL;
            p.ElbowR = arms.ElbowR;
            p.WristL = arms.WristL;
            p.WristR = arms.WristR;
            return p;
        }

        /// <summary>Fotógrafo con una rodilla en el suelo y la cámara en los ojos.</summary>
        /// <returns>La pose.</returns>
        public static FigurePose Photographer()
        {
            return new FigurePose
            {
                Hips = new Vector3(0f, -0.5f, -0.02f), HipsTurn = new Vector3(4f, 0f, 0f), Trunk = new Vector3(13f, 0f, 0f), Head = new Vector3(-6f, 0f, 0f),
                HandL = new Vector3(-0.03f, 1.13f, 0.44f), HandR = new Vector3(0.1f, 1.14f, 0.3f), ElbowL = new Vector3(-0.5f, -1f, 0.1f), ElbowR = new Vector3(1f, -0.8f, 0f),
                WristL = new Vector3(-50f, 0f, 0f), WristR = new Vector3(-20f, 0f, -20f),
                FootL = new Vector3(-0.02f, 0f, 0.3f), FootR = new Vector3(0.04f, 0.04f, -0.36f), KneeL = new Vector3(-0.15f, 0.3f, 1f), KneeR = new Vector3(0.15f, -0.4f, 1f), HeelR = 60f
            };
        }

        /// <summary>Pose de un momento de la hinchada; <paramref name="variety"/> cambia los detalles de una persona a otra.</summary>
        /// <param name="frame">Momento.</param>
        /// <param name="variety">Número de la persona.</param>
        /// <returns>La pose.</returns>
        public static FigurePose Of(FanFrame frame, int variety)
        {
            float side = variety % 2 == 0 ? 1f : -1f, wobble = (variety * 37 % 11 - 5) * 0.01f;
            switch (frame)
            {
                case FanFrame.CalmA: return variety % 4 == 3 ? Pockets(side) : Standing(side);
                case FanFrame.CalmB: return variety % 4 == 0 ? Crossed(side) : variety % 4 == 1 ? Pockets(-side) : variety % 4 == 2 ? Thinking() : Crossed(-side);
                case FanFrame.ChantA: return Chant(0f, 1f);
                case FanFrame.ChantMid: return Chant(0.5f, 0.35f);
                case FanFrame.ChantB: return Chant(1f, 0f);
                case FanFrame.ClapOpen: return Clapping(ClapGap);
                case FanFrame.Clap: return Clapping(0f);
                case FanFrame.ArmsWide: return ArmsUp(0.47f + wobble, 1.93f, 0.05f);
                case FanFrame.Fists: return ArmsUp(0.29f + wobble, 1.84f, 0.24f);
                case FanFrame.Suffer: return Suffering();
                case FanFrame.SeatedA: return Seated(0.1f, 0.02f + Mathf.Abs(wobble));
                default: return Seated(variety % 3 == 0 ? 0.45f : 0.95f, 0.05f);
            }
        }
    }
}
