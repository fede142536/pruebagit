using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Gestos de la fiesta de campeón: tomar la copa, sostenerla y levantarla, el envión de todos antes de alzarla, los saltos y la foto. Medidas en metros sobre el esqueleto de los
    /// jugadores, como <see cref="FanPoses"/>. No reservan memoria.
    /// </summary>
    public static class ChampionPoses
    {
        /// <summary>Saltos distintos del equipo.</summary>
        public const int Cheers = 5;

        private const float JumpRate = 1.75f, JumpHop = 0.2f, OohRate = 5.5f, GripWide = 0.205f, GripStem = 0.085f, PunchRate = 0.875f, PalmDrop = 0.05f, PalmAhead = 0.1f;

        /// <summary>Altura de la mano sobre la base de la copa: en las asas cuando la tiene al pecho, en el pie cuando la levanta (m, para una copa de 1 m).</summary>
        /// <param name="raised">Cuánto está levantada (0 a 1).</param>
        public static float Grip(float raised) => Mathf.Lerp(0.6f, 0.2f, raised);

        /// <summary>Va a tomar la copa del atril.</summary>
        /// <param name="reach">Cuánto estiró los brazos (0 a 1).</param>
        /// <param name="height">Altura de las asas (m).</param>
        /// <param name="ahead">A cuánto está la copa por delante (m).</param>
        public static FigurePose Reach(float reach, float height, float ahead)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(6f * reach, 0f, 0f);
            p.Head = new Vector3(6f, 0f, 0f);
            p.HandL = Vector3.Lerp(p.HandL, new Vector3(-GripWide, height - PalmDrop, ahead - PalmAhead), reach);
            p.HandR = Vector3.Lerp(p.HandR, new Vector3(GripWide, height - PalmDrop, ahead - PalmAhead), reach);
            p.ElbowL = new Vector3(-1f, -0.7f, -0.2f);
            p.ElbowR = new Vector3(1f, -0.7f, -0.2f);
            return p;
        }

        /// <summary>La copa con las dos manos: contra el pecho, tomando envión o en lo más alto.</summary>
        /// <param name="raised">Cuánto la levantó (0 a 1).</param>
        /// <param name="windup">Cuánto se agachó para tomar envión (0 a 1).</param>
        /// <param name="time">Reloj (s): arriba la sacude y salta con los demás.</param>
        /// <param name="jump">Salta mientras la tiene en alto.</param>
        public static FigurePose WithCup(float raised, float windup, float time, bool jump)
        {
            float shake = 0.03f * Mathf.Sin(time * JumpRate * Mathf.PI * 2f) * raised, wide = Mathf.Lerp(GripWide, GripStem, raised);
            FigurePose p = FigurePose.Lerp(FanPoses.Standing(0f), FanPoses.ArmsUp(wide, 1.96f, 0.13f), raised);
            var hold = new Vector3(0f, Mathf.Lerp(1.17f - 0.33f * windup, 1.97f + shake, raised), Mathf.Lerp(0.32f + 0.05f * windup, 0.13f, raised));
            p.HandL = hold + new Vector3(-wide, 0f, 0f);
            p.HandR = hold + new Vector3(wide, 0f, 0f);
            p.ElbowL = Vector3.Lerp(new Vector3(-1f, -0.7f, -0.2f), new Vector3(-1f, 0f, 0.1f), raised);
            p.ElbowR = Vector3.Lerp(new Vector3(1f, -0.7f, -0.2f), new Vector3(1f, 0f, 0.1f), raised);
            p.Trunk = new Vector3(Mathf.Lerp(2f + 17f * windup, -6f, raised), 0f, 0f);
            p.Head = new Vector3(Mathf.Lerp(8f - 10f * windup, -15f, raised), 0f, 0f);
            p.Hips.y -= 0.1f * windup * (1f - raised);
            p.HeelL = p.HeelR = Mathf.Lerp(0f, p.HeelL, raised);
            if (jump)
            {
                Hop(ref p, JumpHop * 0.55f * FanPoses.Hop(time * JumpRate));
            }

            return p;
        }

        /// <summary>«Uuuh…»: todos agachados, sacudiendo las manos hacia la copa, cada vez más rápido.</summary>
        /// <param name="person">Número de la persona.</param>
        /// <param name="time">Reloj (s).</param>
        /// <param name="force">Cuánto creció el envión (0 a 1).</param>
        public static FigurePose Ooh(int person, float time, float force)
        {
            float shake = Mathf.Sin(time * OohRate * Mathf.PI * 2f + person * 1.3f) * 0.05f * (0.4f + 0.6f * force);
            FigurePose p = FanPoses.Standing(0f);
            p.Hips.y = -0.05f - 0.09f * force;
            p.Trunk = new Vector3(10f + 13f * force, 0f, 0f);
            p.Head = new Vector3(-8f - 6f * force, 0f, 0f);
            p.HandL = new Vector3(-0.27f, 1.02f + shake, 0.4f);
            p.HandR = new Vector3(0.27f, 1.02f - shake, 0.4f);
            p.ElbowL = new Vector3(-1f, -0.5f, -0.3f);
            p.ElbowR = new Vector3(1f, -0.5f, -0.3f);
            return p;
        }

        /// <summary>Salta con los demás, todos a la vez: brazos en alto, un puño, abiertos, aplaudiendo arriba o agitando el brazo.</summary>
        /// <param name="kind">Cuál (0 a <see cref="Cheers"/> − 1).</param>
        /// <param name="time">Reloj común (s).</param>
        /// <param name="late">Atraso de esta persona (s): saltan juntos, pero no como un reloj.</param>
        public static FigurePose Cheer(int kind, float time, float late)
        {
            float beat = (time - late) * JumpRate, up = FanPoses.Wave((time - late) * PunchRate * 2f), hop = JumpHop * FanPoses.Hop(beat);
            FigurePose p;
            switch (kind)
            {
                case 0:
                    p = FigurePose.Lerp(FanPoses.ArmsUp(0.3f, 1.84f, 0.2f), FanPoses.ArmsUp(0.42f, 1.99f, 0.02f), up);
                    break;
                case 1:
                    p = FanPoses.Chant(up, 0f);
                    break;
                case 2:
                    p = FanPoses.ArmsUp(0.54f, 1.8f + 0.08f * up, 0.12f);
                    break;
                case 3:
                    p = FanPoses.ArmsUp(0.04f + 0.18f * up, 1.95f, 0.15f);
                    break;
                default:
                    p = FigurePose.Lerp(FanPoses.ArmsUp(0.24f, 1.72f, 0.34f), FanPoses.ArmsUp(0.3f, 1.99f, 0.05f), up);
                    break;
            }

            Hop(ref p, hop);
            return p;
        }

        private const float MiddleLate = 0.03f; // unos ladean la cabeza para un lado y otros para el otro

        /// <summary>La montonera: los de adentro abrazados y los de afuera encima, saltando.</summary>
        /// <param name="inside">Está adentro.</param>
        /// <param name="time">Reloj común (s).</param>
        /// <param name="late">Atraso de esta persona (s).</param>
        public static FigurePose Pile(bool inside, float time, float late)
        {
            float squeeze = FanPoses.Wave((time - late) * PunchRate), hop = JumpHop * 0.6f * FanPoses.Hop((time - late) * JumpRate);
            FigurePose p = inside ? FanPoses.Huddled(squeeze, late > MiddleLate ? 1f : -1f) : FanPoses.PilingOn(squeeze);
            Hop(ref p, hop);
            return p;
        }

        /// <summary>Foto: los de adelante, con una rodilla en el piso y el puño apretado sobre la otra.</summary>
        /// <param name="person">Número de la persona: cambia la rodilla y la mano.</param>
        /// <param name="up">Cuánto levanta el brazo libre (0 a 1), al final de la foto.</param>
        public static FigurePose Kneel(int person, float up)
        {
            FigurePose p = FanPoses.Photographer();
            p.Trunk = new Vector3(3f, 0f, 0f);
            p.Head = new Vector3(-3f, 0f, 0f);
            p.WristL = p.WristR = Vector3.zero;
            p.HandL = new Vector3(-0.1f, 0.72f, 0.3f);
            p.ElbowL = new Vector3(-1f, -0.2f, -0.2f);
            p.HandR = Vector3.Lerp(new Vector3(0.24f, 0.6f, 0.12f), new Vector3(0.3f, 1.48f, 0.1f), up);
            p.ElbowR = new Vector3(1f, -0.1f, -0.2f);
            if (person % 2 == 0)
            {
                Mirror(ref p);
            }

            return p;
        }

        /// <summary>Foto: el capitán arrodillado en el medio, con la copa adelante; al final la levanta.</summary>
        /// <param name="up">Cuánto la levantó (0 a 1).</param>
        public static FigurePose KneelWithCup(float up)
        {
            float wide = Mathf.Lerp(GripWide, GripStem, up);
            Vector3 hold = Vector3.Lerp(new Vector3(0f, 0.72f, 0.36f), new Vector3(0f, 1.5f, 0.16f), up);
            FigurePose p = Kneel(1, 0f);
            p.HandL = hold + new Vector3(-wide, 0f, 0f);
            p.HandR = hold + new Vector3(wide, 0f, 0f);
            p.ElbowL = Vector3.Lerp(new Vector3(-1f, -0.4f, -0.3f), new Vector3(-1f, 0f, 0.1f), up);
            p.ElbowR = Vector3.Lerp(new Vector3(1f, -0.4f, -0.3f), new Vector3(1f, 0f, 0.1f), up);
            return p;
        }

        /// <summary>El que perdió: en cuclillas, con la cabeza gacha y los brazos sobre las rodillas.</summary>
        public static FigurePose Beaten()
        {
            FigurePose p = FanPoses.Photographer();
            p.Trunk = new Vector3(28f, 0f, 0f);
            p.Head = new Vector3(26f, 0f, 0f);
            p.WristL = p.WristR = Vector3.zero;
            p.HandL = new Vector3(-0.08f, 0.62f, 0.46f);
            p.HandR = new Vector3(0.1f, 0.6f, 0.42f);
            p.ElbowL = new Vector3(-1f, 0f, 0.2f);
            p.ElbowR = new Vector3(1f, 0f, 0.2f);
            return p;
        }

        /// <summary>Foto: los de atrás, parados y abrazados; el de cada punta levanta el brazo libre.</summary>
        /// <param name="shoulder">Distancia al de al lado (m).</param>
        /// <param name="left">Tiene a alguien a su izquierda.</param>
        /// <param name="right">Tiene a alguien a su derecha.</param>
        /// <param name="up">Cuánto levanta el brazo libre (0 a 1).</param>
        public static FigurePose Shoulders(float shoulder, bool left, bool right, float up)
        {
            FigurePose p = FanPoses.Standing(0f);
            p.Trunk = new Vector3(-2f, 0f, 0f);
            p.Head = new Vector3(0f, 0f, 0f);
            Vector3 free = Vector3.Lerp(new Vector3(0.3f, 1.02f, 0.12f), new Vector3(0.36f, 1.95f, 0.06f), up), over = new Vector3(shoulder * 0.62f, 1.43f, -0.1f), low = new Vector3(0.6f, 0f, -1f), high = new Vector3(1f, -0.35f, -0.5f);
            p.HandR = right ? over : free;
            p.ElbowR = right ? high : low;
            p.HandL = Flip(left ? over : free);
            p.ElbowL = Flip(left ? high : low);
            return p;
        }

        private static void Hop(ref FigurePose pose, float hop)
        {
            FanPoses.Land(ref pose, hop);
            FanPoses.StepIn(ref pose, 0f, hop);
        }

        private static Vector3 Flip(Vector3 v) => new Vector3(-v.x, v.y, v.z);

        /// <summary>La misma pose del otro lado.</summary>
        private static void Mirror(ref FigurePose p)
        {
            FigurePose q = p;
            p.HandL = Flip(q.HandR);
            p.HandR = Flip(q.HandL);
            p.ElbowL = Flip(q.ElbowR);
            p.ElbowR = Flip(q.ElbowL);
            p.FootL = Flip(q.FootR);
            p.FootR = Flip(q.FootL);
            p.KneeL = Flip(q.KneeR);
            p.KneeR = Flip(q.KneeL);
            p.HeelL = q.HeelR;
            p.HeelR = q.HeelL;
            p.Hips.x = -q.Hips.x;
        }
    }
}
