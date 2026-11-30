using System;
using System.IO;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Región de un vértice del cuerpo importado: decide con qué color del club o del jugador se pinta.</summary>
    public enum BodyRegion : byte
    {
        /// <summary>Piel.</summary>
        Skin = 0,
        /// <summary>Camiseta (torso y mangas).</summary>
        Shirt = 1,
        /// <summary>Pantalón corto.</summary>
        Shorts = 2,
        /// <summary>Media.</summary>
        Sock = 3,
        /// <summary>Franja de la media.</summary>
        Stripe = 4,
        /// <summary>Botín.</summary>
        Boot = 5
    }

    /// <summary>
    /// Cuerpo humano del cuello para abajo, convertido por <c>Tools/ImportHumanoid</c> a partir del modelo CC0 de Quaternius
    /// («Universal Base Characters»): pose A, pesos sobre los 20 huesos del juego y una región por vértice. Dos niveles de detalle.
    /// Es opcional: si el archivo no está (o la calidad es baja) el juego arma el cuerpo con sus anillos procedurales.
    /// Esta clase no depende de Unity más que por <c>Vector3</c>, así que también la lee la herramienta SkinCheck.
    /// </summary>
    public sealed class HumanoidBody
    {
        /// <summary>Un nivel de detalle.</summary>
        public sealed class Lod
        {
            /// <summary>Posiciones en pose A (m, pies en el origen, mirando a +Z).</summary>
            public Vector3[] Positions;
            /// <summary>Hueso principal de cada vértice.</summary>
            public byte[] Bone0;
            /// <summary>Segundo hueso.</summary>
            public byte[] Bone1;
            /// <summary>Peso del hueso principal, de 0 a 255.</summary>
            public byte[] Weight0;
            /// <summary>Región (<see cref="BodyRegion"/>).</summary>
            public byte[] Region;
            /// <summary>Triángulos (índices de a tres).</summary>
            public ushort[] Triangles;
            /// <summary>Normal suave de cada vértice (se calcula al leer el cuerpo; sirve para separar la camiseta de la piel).</summary>
            public Vector3[] Normals;
        }

        private const string Magic = "HUM1";
        private const int BoneCount = 20;
        /// <summary>Donde apoya la cabeza armada por el juego: la base de la mandíbula, sobre el corte del cuello (m).</summary>
        public static readonly Vector3 HeadOrigin = new Vector3(0f, 1.572f, -0.005f);
        /// <summary>Cuánto más grande que la cabeza procedural es la cabeza que va sobre este cuerpo.</summary>
        public const float HeadSizeFactor = 1.12f;
        /// <summary>Desplazamiento vertical de los decales (dorsal y escudo) respecto del cuerpo procedural.</summary>
        public const float DecalShiftY = 0.06f;

        /// <summary>Posición de reposo de los 20 huesos del juego.</summary>
        public Vector3[] Bones;
        /// <summary>Niveles de detalle (0 completo, 1 simplificado).</summary>
        public Lod[] Lods;

        /// <summary>Cuerpo instalado (null si no hay archivo o está desactivado).</summary>
        public static HumanoidBody Current { get; private set; }

        /// <summary>Instala el cuerpo importado a partir del contenido del archivo; con null vuelve al cuerpo procedural.</summary>
        /// <param name="bytes">Contenido de <c>body.bytes</c>.</param>
        /// <returns>Verdadero si quedó instalado.</returns>
        public static bool Install(byte[] bytes)
        {
            Current = bytes == null ? null : Parse(bytes);
            SkinnedBodyGeometry.UseHumanoid(Current);
            return Current != null;
        }

        // El cuerpo base es de complexión muy atlética («superhéroe»: hombros anchos y altos, brazos y muslos abultados). Se lleva a una complexión normal de futbolista:
        // tronco más angosto arriba, hombros con caída, y brazos y piernas más finos alrededor de su eje. Los pies y las manos no cambian; los huesos se mueven igual
        // que los vértices para que la pose no se rompa.
        private const float SlimWidth = 0.8f, SlimDepth = 0.9f, SlimFromY = 0.95f, SlimToY = 1.32f;
        private const float ArmThin = 0.82f, LegThin = 0.88f, ThinRamp = 0.22f;           // factor radial de brazos y piernas y largo de la transición desde la articulación
        private const float SlopeFromY = 1.3f, SlopeRampY = 0.08f, SlopeInnerX = 0.08f, SlopePerMetre = 0.3f, SlopeMax = 0.05f; // caída de los hombros
        private const int ArmL = 6, ArmR = 9, LegL = 12, LegR = 16, KeepFromRoot = 2;      // huesos: hombro, cadera y cuántos son parte del tramo (sin mano ni pie)

        private static Vector3 Slimmed(Vector3 p)
        {
            float t = Mathf.Clamp01((p.y - SlimFromY) / (SlimToY - SlimFromY));
            t = t * t * (3f - 2f * t);
            p = new Vector3(p.x * Mathf.Lerp(1f, SlimWidth, t), p.y, p.z * Mathf.Lerp(1f, SlimDepth, t));
            float w = Mathf.Clamp01((p.y - SlopeFromY) / SlopeRampY);
            float drop = w * Mathf.Min(SlopeMax, SlopePerMetre * Mathf.Max(0f, Mathf.Abs(p.x) - SlopeInnerX));
            return new Vector3(p.x, p.y - drop, p.z);
        }

        /// <summary>Afina un brazo o una pierna alrededor del eje que une sus articulaciones, de forma gradual desde la raíz (para que no se despegue del tronco).</summary>
        private static Vector3 Thinned(Vector3 p, int bone, Vector3[] bones)
        {
            int root;
            float k;
            if (bone >= ArmL && bone < ArmL + KeepFromRoot)
            {
                root = ArmL; k = ArmThin;
            }
            else if (bone >= ArmR && bone < ArmR + KeepFromRoot)
            {
                root = ArmR; k = ArmThin;
            }
            else if (bone >= LegL && bone < LegL + KeepFromRoot)
            {
                root = LegL; k = LegThin;
            }
            else if (bone >= LegR && bone < LegR + KeepFromRoot)
            {
                root = LegR; k = LegThin;
            }
            else
            {
                return p;
            }

            Vector3 a = bones[root], b = bones[root + 1], c = bones[root + 2];
            Vector3 onFirst = Closest(p, a, b), onSecond = Closest(p, b, c);
            bool first = (p - onFirst).sqrMagnitude <= (p - onSecond).sqrMagnitude;
            Vector3 axis = first ? onFirst : onSecond;
            float along = first ? (axis - a).magnitude : (b - a).magnitude + (axis - b).magnitude;
            float f = Mathf.Clamp01(along / ThinRamp);
            f = f * f * (3f - 2f * f);
            return axis + (p - axis) * Mathf.Lerp(1f, k, f);
        }

        private static Vector3 Closest(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return a + ab * t;
        }

        private void Slim()
        {
            Vector3[] original = (Vector3[])Bones.Clone();
            foreach (Lod lod in Lods)
            {
                for (int v = 0; v < lod.Positions.Length; v++)
                {
                    lod.Positions[v] = Slimmed(Thinned(lod.Positions[v], lod.Bone0[v], original));
                }
            }

            for (int b = 0; b < Bones.Length; b++)
            {
                Bones[b] = Slimmed(Bones[b]);
            }
        }

        // En el cuerpo base la piel sube por encima de los hombros (trapecios) hasta el cuello, así que la camiseta parecía arrancar del hombro. Esa piel pasa a ser
        // camiseta: la tela llega hasta el cuello y la abertura queda alrededor del cuello (que sigue siendo piel).
        private const float NeckAxisZ = -0.02f, NeckSkinRadius = 0.05f, ShirtToNeckFromY = 1.47f;

        private static void ShirtToNeck(Lod lod)
        {
            for (int i = 0; i < lod.Positions.Length; i++)
            {
                if (lod.Region[i] != (byte)BodyRegion.Skin || lod.Positions[i].y < ShirtToNeckFromY)
                {
                    continue;
                }

                float dx = lod.Positions[i].x, dz = lod.Positions[i].z - NeckAxisZ;
                if (Mathf.Sqrt(dx * dx + dz * dz) > NeckSkinRadius)
                {
                    lod.Region[i] = (byte)BodyRegion.Shirt;
                }
            }
        }

        private static Vector3[] SmoothNormals(Lod lod)
        {
            var normals = new Vector3[lod.Positions.Length];
            for (int i = 0; i < lod.Triangles.Length; i += 3)
            {
                int a = lod.Triangles[i], b = lod.Triangles[i + 1], c = lod.Triangles[i + 2];
                Vector3 face = Vector3.Cross(lod.Positions[b] - lod.Positions[a], lod.Positions[c] - lod.Positions[a]);
                normals[a] += face;
                normals[b] += face;
                normals[c] += face;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                float length = normals[i].magnitude;
                normals[i] = length > 1e-9f ? normals[i] / length : new Vector3(0f, 0f, 1f);
            }

            return normals;
        }

        /// <summary>Lee el archivo de <c>Tools/ImportHumanoid</c>; devuelve null si el formato no es el esperado.</summary>
        public static HumanoidBody Parse(byte[] bytes)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (new string(r.ReadChars(4)) != Magic)
                    {
                        return null;
                    }

                    int lodCount = r.ReadByte();
                    var body = new HumanoidBody { Bones = new Vector3[BoneCount], Lods = new Lod[lodCount] };
                    for (int b = 0; b < BoneCount; b++)
                    {
                        body.Bones[b] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    }

                    for (int l = 0; l < lodCount; l++)
                    {
                        int vertices = (int)r.ReadUInt32(), triangles = (int)r.ReadUInt32();
                        var lod = new Lod { Positions = new Vector3[vertices] };
                        for (int v = 0; v < vertices; v++)
                        {
                            lod.Positions[v] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        }

                        lod.Bone0 = r.ReadBytes(vertices);
                        lod.Bone1 = r.ReadBytes(vertices);
                        lod.Weight0 = r.ReadBytes(vertices);
                        lod.Region = r.ReadBytes(vertices);
                        lod.Triangles = new ushort[triangles * 3];
                        for (int t = 0; t < lod.Triangles.Length; t++)
                        {
                            lod.Triangles[t] = r.ReadUInt16();
                        }

                        body.Lods[l] = lod;
                    }

                    body.Slim();
                    foreach (Lod lod in body.Lods)
                    {
                        ShirtToNeck(lod);
                        lod.Normals = SmoothNormals(lod);
                    }

                    return body;
                }
            }
            catch (Exception)
            {
                return null; // archivo corto o dañado: el juego usa el cuerpo procedural
            }
        }
    }
}
