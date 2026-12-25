using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Pieza de una figura del público: cada una tiene su propia malla de pocos triángulos (ver <see cref="FanShapes.BuildPart"/>).</summary>
    public enum FanPart
    {
        /// <summary>Caja de lado 1 (palos, paños y la calidad baja).</summary>
        Box,
        /// <summary>Torso de seis lados: cintura, pecho ancho y hombros que bajan hacia el cuello.</summary>
        Torso,
        /// <summary>Cabeza ovoide de seis lados con mentón (calidad alta).</summary>
        Head,
        /// <summary>Cabeza ovoide simple (calidad media).</summary>
        HeadSimple,
        /// <summary>Gorro de pelo: cúpula abierta por abajo que cubre la parte de arriba de la cabeza.</summary>
        Cap,
        /// <summary>Brazo: prisma de cinco lados que se afina hacia arriba.</summary>
        Limb,
        /// <summary>Brazo caído que el sombreador puede levantar: el alfa del color dice cuánto cuelga del hombro (<see cref="FanShapes.ArmAlpha"/>).</summary>
        Arm
    }

    /// <summary>Recibe cada pieza de una figura del público: tipo, centro, tamaño, giro y color.</summary>
    public delegate void ShapeSink(FanPart part, Vector3 center, Vector3 size, Quaternion rotation, Color color);

    /// <summary>
    /// Geometría del público: hinchas con forma (torso con hombros, cabeza ovoide, pelo y brazos en alto), banderas con palo y trapos. No usa nada de Unity
    /// salvo los tipos matemáticos: entrega cada pieza a un <see cref="ShapeSink"/> y construye las mallas unitarias como listas, así el estadio las agrupa
    /// y las pruebas y las vistas previas las leen igual. Toda variación sale de un hash de la semilla (nada de azar suelto).
    /// </summary>
    public static class FanShapes
    {
        /// <summary>Ancho, alto y profundo del torso (m).</summary>
        public static readonly Vector3 BodySize = new Vector3(0.52f, 0.54f, 0.3f);
        /// <summary>Altura (m) del centro del torso sobre el escalón.</summary>
        public const float BodyCenterY = 0.34f;
        /// <summary>Ancho, alto y profundo de la cabeza (m).</summary>
        public static readonly Vector3 HeadSize = new Vector3(0.27f, 0.31f, 0.26f);
        /// <summary>Hueco del cuello entre el torso y la cabeza (m).</summary>
        public const float NeckGap = 0.02f;

        private const int KidOneIn = 12, StandingOneIn = 5, RaisedOneIn = 7, BaldOneIn = 6;
        private const float SleeveShare = 0.5f, ForearmShare = 0.4f, HangTiltDegrees = 4f;
        private const float KidScale = 0.78f, StandingExtra = 0.3f;
        private const float CapHeightShare = 0.6f, CapBaseShare = -0.04f, CapWidthShare = 1.04f;
        private const float ArmWidth = 0.12f, SleeveLength = 0.3f, HandLength = 0.24f, ArmTiltDegrees = 14f;
        private const float PoleWidth = 0.06f, FlagHeight = 0.8f, FlagMinWidth = 1.2f, FlagExtraWidth = 0.6f, ClothThickness = 0.04f, ClothOverlap = 0.2f;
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

        /// <summary>
        /// Un hincha. Según <paramref name="detail"/>: 0 son dos cajas (torso y cabeza); 1 torso con hombros, cabeza simple y pelo; 2 cabeza con mentón y, en algunos,
        /// brazos en alto. Hay chicos, gente parada y calvos según la semilla.
        /// </summary>
        /// <param name="sink">Recibe las piezas.</param>
        /// <param name="feet">Posición sobre el escalón.</param>
        /// <param name="seed">Semilla del lugar.</param>
        /// <param name="shirt">Color de la camiseta.</param>
        /// <param name="skin">Color de la piel.</param>
        /// <param name="detail">Nivel de detalle (0–2).</param>
        /// <param name="yaw">Giro (grados) sobre el eje vertical: 0 si la fila corre a lo largo de x, 90 si corre a lo largo de z (los hombros siguen la fila).</param>
        public static void Fan(ShapeSink sink, Vector3 feet, int seed, Color shirt, Color skin, int detail, float yaw)
        {
            uint h = Mix(seed);
            bool kid = h % KidOneIn == 0;
            bool standing = !kid && (h >> 4) % StandingOneIn == 0;
            bool raised = detail >= 2 && !kid && (h >> 8) % RaisedOneIn == 0;
            Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
            float scale = kid ? KidScale : 1f;
            float bodyHeight = BodySize.y * scale + (standing ? StandingExtra : 0f);
            float bodyBottom = (BodyCenterY - BodySize.y * 0.5f) * scale;
            float bodyTop = bodyBottom + bodyHeight;
            bool boxes = detail <= 0;
            sink(boxes ? FanPart.Box : FanPart.Torso, feet + new Vector3(0f, bodyBottom + bodyHeight * 0.5f, 0f),
                new Vector3(BodySize.x * scale, bodyHeight, BodySize.z * scale), turn, shirt);

            Vector3 head = HeadSize * scale;
            float headY = bodyTop + NeckGap * scale + head.y * 0.5f;
            sink(boxes ? FanPart.Box : detail >= 2 ? FanPart.Head : FanPart.HeadSimple, feet + new Vector3(0f, headY, 0f), head, turn, skin);
            if (!boxes && (h >> 12) % BaldOneIn != 0)
            {
                float capHeight = head.y * CapHeightShare;
                Color tone = HairTones[(h >> 16) % (uint)HairTones.Length];
                sink(FanPart.Cap, feet + new Vector3(0f, headY + head.y * CapBaseShare + capHeight * 0.5f, 0f),
                    new Vector3(head.x * CapWidthShare, capHeight, head.z * CapWidthShare), turn, tone);
            }

            if (!raised && detail >= 1)
            {
                // Brazos caídos a los costados: manga y antebrazo, para que se lea un cuerpo y no un bloque con cabeza.
                float sleeve = bodyHeight * SleeveShare, forearm = bodyHeight * ForearmShare;
                Color cloth = shirt, bare = skin;
                cloth.a = ArmAlpha(sleeve * 0.5f);
                bare.a = ArmAlpha(sleeve + forearm * 0.5f);
                for (int side = -1; side <= 1; side += 2)
                {
                    Quaternion hang = turn * Quaternion.Euler(0f, 0f, side * HangTiltDegrees);
                    Vector3 shoulder = turn * new Vector3(side * (BodySize.x * 0.5f * scale + ArmWidth * 0.5f * scale), 0f, 0f);
                    sink(FanPart.Arm, feet + new Vector3(shoulder.x, bodyTop - sleeve * 0.5f - 0.02f, shoulder.z), new Vector3(ArmWidth * scale, sleeve, ArmWidth * scale), hang, cloth);
                    sink(FanPart.Arm, feet + new Vector3(shoulder.x, bodyTop - sleeve - forearm * 0.5f - 0.02f, shoulder.z), new Vector3(ArmWidth * 0.85f * scale, forearm, ArmWidth * 0.85f * scale), hang, bare);
                }
            }

            if (raised)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Quaternion tilt = turn * Quaternion.Euler(0f, 0f, -side * ArmTiltDegrees);
                    Vector3 shoulder = turn * new Vector3(side * (BodySize.x * 0.5f + ArmWidth * 0.5f), 0f, 0f);
                    sink(FanPart.Limb, feet + new Vector3(shoulder.x, bodyTop - 0.02f + SleeveLength * 0.5f, shoulder.z), new Vector3(ArmWidth, SleeveLength, ArmWidth), tilt, shirt);
                    Vector3 hand = turn * new Vector3(side * (BodySize.x * 0.5f + ArmWidth * 0.5f + 0.05f), 0f, 0f);
                    sink(FanPart.Limb, feet + new Vector3(hand.x, bodyTop + SleeveLength - 0.02f + HandLength * 0.5f, hand.z), new Vector3(ArmWidth * 0.9f, HandLength, ArmWidth * 0.9f), tilt, skin);
                }
            }
        }

        /// <summary>Largo máximo (m) que cuelga un brazo del público; el sombreador usa el mismo número.</summary>
        public const float ArmReach = 0.8f;
        /// <summary>Parte del alfa que se usa para contar cuánto cuelga (el resto, siempre lleno, sigue diciendo «piel»).</summary>
        public const float ArmAlphaRange = 0.1f;

        /// <summary>Alfa del color de un vértice de un brazo según cuánto cuelga del hombro (1 = en el hombro o no es un brazo).</summary>
        /// <param name="drop">Metros por debajo del hombro.</param>
        /// <returns>El alfa.</returns>
        public static float ArmAlpha(float drop) => 1f - ArmAlphaRange * Mathf.Clamp01(drop / ArmReach);

        /// <summary>Bandera con palo: el palo y, aparte, las dos franjas del paño (así el estadio puede hacer flamear el paño sin mover el palo).</summary>
        /// <param name="pole">Recibe el palo.</param>
        /// <param name="cloth">Recibe las franjas del paño.</param>
        /// <param name="foot">Pie del palo.</param>
        /// <param name="poleHeight">Alto del palo (m).</param>
        /// <param name="top">Color de la franja de arriba.</param>
        /// <param name="bottom">Color de la franja de abajo.</param>
        /// <param name="seed">Semilla (ancho del paño).</param>
        /// <param name="alongX">La fila corre a lo largo de x (si no, de z).</param>
        /// <param name="direction">Hacia qué lado (+1 o −1) cuelga el paño a lo largo de la fila.</param>
        public static void Flag(ShapeSink pole, ShapeSink cloth, Vector3 foot, float poleHeight, Color top, Color bottom, int seed, bool alongX, float direction)
        {
            uint h = Mix(seed);
            float width = FlagMinWidth + FlagExtraWidth * ((h & 3u) / 3f);
            pole(FanPart.Box, foot + new Vector3(0f, poleHeight * 0.5f, 0f), new Vector3(PoleWidth, poleHeight, PoleWidth), Quaternion.identity, PoleColor);
            Vector3 along = alongX ? Vector3.right : Vector3.forward;
            Vector3 size = alongX ? new Vector3(width, FlagHeight * 0.5f, ClothThickness) : new Vector3(ClothThickness, FlagHeight * 0.5f, width);
            Vector3 centre = foot + along * (direction * (width * 0.5f - ClothOverlap));
            cloth(FanPart.Box, centre + new Vector3(0f, poleHeight - FlagHeight * 0.25f, 0f), size, Quaternion.identity, top);
            cloth(FanPart.Box, centre + new Vector3(0f, poleHeight - FlagHeight * 0.75f, 0f), size, Quaternion.identity, bottom);
        }

        /// <summary>Trapo: paño grande de franjas horizontales que cuelga de una baranda.</summary>
        /// <param name="sink">Recibe las piezas.</param>
        /// <param name="center">Centro del paño.</param>
        /// <param name="width">Ancho (m).</param>
        /// <param name="height">Alto (m).</param>
        /// <param name="alongX">Se extiende a lo largo de x (si no, de z).</param>
        /// <param name="a">Color de las franjas impares.</param>
        /// <param name="b">Color de las franjas pares.</param>
        /// <param name="stripes">Cantidad de franjas.</param>
        public static void Banner(ShapeSink sink, Vector3 center, float width, float height, bool alongX, Color a, Color b, int stripes)
        {
            float stripeHeight = height / stripes;
            for (int i = 0; i < stripes; i++)
            {
                Vector3 size = alongX ? new Vector3(width, stripeHeight, BannerThickness) : new Vector3(BannerThickness, stripeHeight, width);
                sink(FanPart.Box, center + new Vector3(0f, height * 0.5f - (i + 0.5f) * stripeHeight, 0f), size, Quaternion.identity, i % 2 == 0 ? a : b);
            }
        }

        // ------------------------------------------------------------------ mallas unitarias

        private const int Sides = 6;

        /// <summary>
        /// Malla unitaria de una pieza (caja de lado 1, o figura de alto 1 y ancho/profundo 1 centrada en el origen), con las caras hacia afuera. Se escala con el
        /// tamaño de cada pieza. Sirve para armar la malla de Unity y para las vistas previas.
        /// </summary>
        /// <param name="part">Pieza.</param>
        /// <param name="vertices">Recibe los vértices.</param>
        /// <param name="triangles">Recibe los triángulos (índices de a tres).</param>
        public static void BuildPart(FanPart part, List<Vector3> vertices, List<int> triangles)
        {
            vertices.Clear();
            triangles.Clear();
            switch (part)
            {
                case FanPart.Torso:
                    int waist = Ring(vertices, -0.5f, 0.36f, 0.34f), chest = Ring(vertices, 0.2f, 0.5f, 0.5f), neck = Ring(vertices, 0.5f, 0.17f, 0.17f);
                    Band(triangles, waist, chest);
                    Band(triangles, chest, neck);
                    Cap(triangles, neck);
                    break;
                case FanPart.Head:
                    int pole0 = vertices.Count;
                    vertices.Add(new Vector3(0f, 0.5f, 0f));
                    int upper = Ring(vertices, 0.22f, 0.46f, 0.42f), jaw = Ring(vertices, -0.2f, 0.38f, 0.36f);
                    int pole1 = vertices.Count;
                    vertices.Add(new Vector3(0f, -0.5f, 0f));
                    Pole(triangles, pole0, upper, false);
                    Band(triangles, upper, jaw);
                    Pole(triangles, pole1, jaw, true);
                    break;
                case FanPart.HeadSimple:
                    int top = vertices.Count;
                    vertices.Add(new Vector3(0f, 0.5f, 0f));
                    int middle = Ring(vertices, 0.05f, 0.5f, 0.46f);
                    int bottom = vertices.Count;
                    vertices.Add(new Vector3(0f, -0.5f, 0f));
                    Pole(triangles, top, middle, false);
                    Pole(triangles, bottom, middle, true);
                    break;
                case FanPart.Cap:
                    int apex = vertices.Count;
                    vertices.Add(new Vector3(0f, 0.5f, 0f));
                    int rim = Ring(vertices, -0.5f, 0.5f, 0.46f);
                    Pole(triangles, apex, rim, false);
                    break;
                case FanPart.Limb:
                case FanPart.Arm:
                    int footRing = Ring(vertices, -0.5f, 0.5f, 0.5f, 5), topRing = Ring(vertices, 0.5f, 0.4f, 0.4f, 5);
                    Band(triangles, footRing, topRing, 5);
                    Cap(triangles, topRing, 5);
                    break;
                default:
                    for (int i = 0; i < 8; i++)
                    {
                        vertices.Add(new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f));
                    }

                    int[] cube = { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 };
                    triangles.AddRange(cube);
                    break;
            }

            OrientOutward(vertices, triangles);
        }

        private static int Ring(List<Vector3> vertices, float y, float halfX, float halfZ, int sides = Sides)
        {
            int first = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * halfX, y, Mathf.Sin(a) * halfZ));
            }

            return first;
        }

        private static void Band(List<int> triangles, int lower, int upper, int sides = Sides)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                triangles.Add(lower + i); triangles.Add(lower + j); triangles.Add(upper + j);
                triangles.Add(lower + i); triangles.Add(upper + j); triangles.Add(upper + i);
            }
        }

        private static void Cap(List<int> triangles, int ring, int sides = Sides)
        {
            for (int i = 1; i < sides - 1; i++)
            {
                triangles.Add(ring); triangles.Add(ring + i); triangles.Add(ring + i + 1);
            }
        }

        private static void Pole(List<int> triangles, int pole, int ring, bool flip, int sides = Sides)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                triangles.Add(pole); triangles.Add(flip ? ring + j : ring + i); triangles.Add(flip ? ring + i : ring + j);
            }
        }

        /// <summary>Da vuelta los triángulos que miran hacia el centro de la figura (todas las figuras son convexas), así no dependen del orden en que se escribieron.</summary>
        private static void OrientOutward(List<Vector3> vertices, List<int> triangles)
        {
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < vertices.Count; i++)
            {
                centre += vertices[i];
            }

            centre = centre / vertices.Count;
            for (int t = 0; t < triangles.Count; t += 3)
            {
                Vector3 a = vertices[triangles[t]], b = vertices[triangles[t + 1]], c = vertices[triangles[t + 2]];
                Vector3 normal = Vector3.Cross(b - a, c - a);
                Vector3 middle = (a + b + c) / 3f - centre;
                if (Vector3.Dot(normal, middle) < 0f)
                {
                    int swap = triangles[t + 1];
                    triangles[t + 1] = triangles[t + 2];
                    triangles[t + 2] = swap;
                }
            }
        }
    }
}
