using UnityEngine;

namespace Football.Game
{
    /// <summary>Recibe las cajas que forman una figura del público: centro, tamaño, giro y color.</summary>
    public delegate void BoxSink(Vector3 center, Vector3 size, Quaternion rotation, Color color);

    /// <summary>
    /// Geometría del público como cajas: hinchas (torso, cabeza, pelo y brazos en alto), banderas con palo y trapos. No toca nada de Unity salvo los tipos
    /// matemáticos: entrega cada caja a un <see cref="BoxSink"/>, así el estadio las agrupa en mallas y las pruebas y las vistas previas las leen igual.
    /// Todas las variaciones salen de un hash de la semilla (nada de azar suelto).
    /// </summary>
    public static class FanShapes
    {
        /// <summary>Ancho, alto y profundo del torso (m).</summary>
        public static readonly Vector3 BodySize = new Vector3(0.45f, 0.62f, 0.32f);
        /// <summary>Altura (m) del centro del torso sobre el escalón.</summary>
        public const float BodyCenterY = 0.38f;
        /// <summary>Lado y alto de la cabeza (m).</summary>
        public const float HeadWidth = 0.24f, HeadHeight = 0.26f;
        /// <summary>Hueco del cuello entre el torso y la cabeza (m).</summary>
        public const float NeckGap = 0.04f;

        private const int KidOneIn = 12, StandingOneIn = 5, RaisedOneIn = 7, BaldOneIn = 6;
        private const float KidScale = 0.78f, StandingExtra = 0.3f;
        private const float HairHeight = 0.09f, HairMargin = 0.02f, HairSink = 0.35f;
        private const float ArmWidth = 0.1f, SleeveLength = 0.3f, HandLength = 0.24f, ArmTiltDegrees = 14f;
        private const float PoleWidth = 0.06f, FlagHeight = 0.8f, FlagMinWidth = 1.2f, FlagExtraWidth = 0.6f, ClothThickness = 0.04f;
        private const float BannerThickness = 0.06f;
        private static readonly Color PoleColor = new Color(0.78f, 0.74f, 0.62f);

        private static readonly Color[] HairTones =
        {
            new Color(0.07f, 0.06f, 0.05f), new Color(0.2f, 0.12f, 0.07f), new Color(0.35f, 0.22f, 0.12f),
            new Color(0.78f, 0.63f, 0.32f), new Color(0.5f, 0.24f, 0.1f), new Color(0.62f, 0.62f, 0.64f)
        };

        /// <summary>Hash entero de una semilla (mezcla de bits).</summary>
        /// <param name="seed">Semilla.</param>
        /// <returns>Valor de 32 bits bien repartido.</returns>
        public static uint Mix(int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 2654435761u;
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>Un hincha: torso y cabeza (siempre), pelo (casi siempre) y brazos en alto (algunos). Hay chicos, gente parada y calvos según la semilla.</summary>
        /// <param name="sink">Recibe las cajas.</param>
        /// <param name="feet">Posición sobre el escalón.</param>
        /// <param name="seed">Semilla del lugar.</param>
        /// <param name="shirt">Color de la camiseta.</param>
        /// <param name="skin">Color de la piel.</param>
        /// <param name="hair">Dibuja el pelo (costo extra por figura).</param>
        /// <param name="arms">Dibuja brazos en alto (costo extra por figura).</param>
        public static void Fan(BoxSink sink, Vector3 feet, int seed, Color shirt, Color skin, bool hair, bool arms)
        {
            uint h = Mix(seed);
            bool kid = h % KidOneIn == 0;
            bool standing = !kid && (h >> 4) % StandingOneIn == 0;
            bool raised = arms && !kid && (h >> 8) % RaisedOneIn == 0;
            float scale = kid ? KidScale : 1f;
            float bodyHeight = BodySize.y * scale + (standing ? StandingExtra : 0f);
            float bodyBottom = (BodyCenterY - BodySize.y * 0.5f) * scale;
            float bodyTop = bodyBottom + bodyHeight;
            sink(feet + new Vector3(0f, bodyBottom + bodyHeight * 0.5f, 0f), new Vector3(BodySize.x * scale, bodyHeight, BodySize.z * scale), Quaternion.identity, shirt);

            float headHeight = HeadHeight * scale, headWidth = HeadWidth * scale;
            float headY = bodyTop + NeckGap * scale + headHeight * 0.5f;
            sink(feet + new Vector3(0f, headY, 0f), new Vector3(headWidth, headHeight, headWidth), Quaternion.identity, skin);
            if (hair && (h >> 12) % BaldOneIn != 0)
            {
                float capHeight = HairHeight * scale;
                Color tone = HairTones[(h >> 16) % (uint)HairTones.Length];
                sink(feet + new Vector3(0f, headY + headHeight * 0.5f - capHeight * HairSink, 0f),
                    new Vector3(headWidth + HairMargin, capHeight, headWidth + HairMargin), Quaternion.identity, tone);
            }

            if (raised)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Quaternion tilt = Quaternion.Euler(0f, 0f, -side * ArmTiltDegrees);
                    float x = side * (BodySize.x * 0.5f + ArmWidth * 0.5f);
                    sink(feet + new Vector3(x, bodyTop - 0.02f + SleeveLength * 0.5f, 0f), new Vector3(ArmWidth, SleeveLength, ArmWidth), tilt, shirt);
                    sink(feet + new Vector3(x + side * 0.05f, bodyTop + SleeveLength - 0.02f + HandLength * 0.5f, 0f), new Vector3(ArmWidth * 0.9f, HandLength, ArmWidth * 0.9f), tilt, skin);
                }
            }
        }

        /// <summary>Bandera con palo: dos franjas de colores que se extienden a lo largo de la fila.</summary>
        /// <param name="sink">Recibe las cajas.</param>
        /// <param name="foot">Pie del palo.</param>
        /// <param name="poleHeight">Alto del palo (m).</param>
        /// <param name="top">Color de la franja de arriba.</param>
        /// <param name="bottom">Color de la franja de abajo.</param>
        /// <param name="seed">Semilla (ancho y sentido).</param>
        /// <param name="alongX">La fila corre a lo largo de x (si no, de z).</param>
        public static void Flag(BoxSink sink, Vector3 foot, float poleHeight, Color top, Color bottom, int seed, bool alongX)
        {
            uint h = Mix(seed);
            float width = FlagMinWidth + FlagExtraWidth * ((h & 3u) / 3f);
            float direction = (h & 4u) == 0u ? 1f : -1f;
            sink(foot + new Vector3(0f, poleHeight * 0.5f, 0f), new Vector3(PoleWidth, poleHeight, PoleWidth), Quaternion.identity, PoleColor);
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 size = alongX ? new Vector3(width, FlagHeight * 0.5f, ClothThickness) : new Vector3(ClothThickness, FlagHeight * 0.5f, width);
            Vector3 centre = foot + along * (direction * width * 0.5f);
            sink(centre + new Vector3(0f, poleHeight - FlagHeight * 0.25f, 0f), size, Quaternion.identity, top);
            sink(centre + new Vector3(0f, poleHeight - FlagHeight * 0.75f, 0f), size, Quaternion.identity, bottom);
        }

        /// <summary>Trapo: paño grande de franjas horizontales que cuelga de una baranda.</summary>
        /// <param name="sink">Recibe las cajas.</param>
        /// <param name="center">Centro del paño.</param>
        /// <param name="width">Ancho (m).</param>
        /// <param name="height">Alto (m).</param>
        /// <param name="alongX">Se extiende a lo largo de x (si no, de z).</param>
        /// <param name="a">Color de las franjas impares.</param>
        /// <param name="b">Color de las franjas pares.</param>
        /// <param name="stripes">Cantidad de franjas.</param>
        public static void Banner(BoxSink sink, Vector3 center, float width, float height, bool alongX, Color a, Color b, int stripes)
        {
            float stripeHeight = height / stripes;
            for (int i = 0; i < stripes; i++)
            {
                Vector3 size = alongX ? new Vector3(width, stripeHeight, BannerThickness) : new Vector3(BannerThickness, stripeHeight, width);
                sink(center + new Vector3(0f, height * 0.5f - (i + 0.5f) * stripeHeight, 0f), size, Quaternion.identity, i % 2 == 0 ? a : b);
            }
        }
    }
}
