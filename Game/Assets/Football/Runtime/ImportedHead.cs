using System;
using System.IO;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Cabeza importada de MakeHuman (archivo de <c>Tools/import_heads.py</c>): malla de piel y de ojos ya simplificada, más puntos de referencia.
    /// Es geometría pura (sin Unity más allá de <see cref="Vector3"/>): <see cref="SkinnedBodyGeometry"/> la ata rígidamente al hueso de la cabeza.
    /// </summary>
    public sealed class ImportedHead
    {
        private const string Magic = "HEAD";
        private const int Version = 2, LandmarkCount = 5;
        private const float MillimetresToMetres = 0.001f;

        /// <summary>Vértices (m), relativos al centro del corte del cuello: primero los de la piel y después los de los ojos.</summary>
        public Vector3[] Positions;
        /// <summary>Triángulos de la piel (índices de a tres).</summary>
        public ushort[] SkinTriangles;
        /// <summary>Triángulos de los ojos (índices de a tres).</summary>
        public ushort[] EyeTriangles;
        /// <summary>Ojo izquierdo, ojo derecho, punta de la nariz, mentón y boca (m), en el mismo espacio que <see cref="Positions"/>.</summary>
        public Vector3[] Landmarks;

        /// <summary>Ojo izquierdo (del modelo, es decir, x negativa).</summary>
        public const int EyeLeft = 0;
        /// <summary>Ojo derecho.</summary>
        public const int EyeRight = 1;

        /// <summary>Cuántas cabezas puede haber instaladas (las celdas de <see cref="FaceAtlas"/> son cuatro y la última es de los ojos).</summary>
        public const int MaxHeads = 3;

        /// <summary>Cuántas formas de cara hay por cada cabeza base (la base más sus variantes de mandíbula, pómulos, mentón y nariz).</summary>
        public const int ShapesPerBase = 4;

        /// <summary>Cuántos jugadores distintos se pueden armar con las cabezas: bases × formas (con tres bases, 12). Es el rango de <c>BodySpec.FaceVariant</c>.</summary>
        public const int Looks = MaxHeads * ShapesPerBase;

        /// <summary>Cuántas cabezas base se leyeron (las celdas de cara de <see cref="FaceAtlas"/> son una por base: las variantes de forma comparten la de su base).</summary>
        public static int BaseCount { get; private set; }

        /// <summary>Cabezas instaladas: primero las bases y después sus variantes de forma (la posición i es de la base i % <see cref="BaseCount"/>); vacío si no hay ninguna.</summary>
        public static ImportedHead[] Installed { get; private set; } = new ImportedHead[0];

        /// <summary>Instala las cabezas leídas de los archivos; los que no se puedan leer se omiten.</summary>
        /// <param name="files">Contenido de cada <c>head_*.bytes</c>, o null para quitarlas todas.</param>
        public static void Install(byte[][] files)
        {
            if (files == null)
            {
                Installed = new ImportedHead[0];
                return;
            }

            var list = new System.Collections.Generic.List<ImportedHead>();
            foreach (byte[] bytes in files)
            {
                ImportedHead head = bytes == null ? null : Parse(bytes);
                if (head != null)
                {
                    list.Add(head);
                }
            }

            if (list.Count > MaxHeads)
            {
                list.RemoveRange(MaxHeads, list.Count - MaxHeads); // la textura de cara tiene una celda por cabeza y una más para los ojos
            }

            BaseCount = list.Count;
            for (int shape = 1; shape < ShapesPerBase && BaseCount > 0; shape++)
            {
                for (int b = 0; b < BaseCount; b++)
                {
                    list.Add(Reshape(list[b], shape));
                }
            }

            Installed = list.ToArray();
        }

        /// <summary>Celda de <see cref="FaceAtlas"/> (textura de cara) que le toca a una variante: la de su cabeza base.</summary>
        /// <param name="variant">Variante de cara del jugador.</param>
        public static int CellOf(int variant) => BaseCount == 0 ? 0 : IndexFor(variant) % BaseCount;

        // Variantes de forma: (mandíbula, pómulos, mentón adelante, mentón abajo, nariz adelante, nariz ancha). Los ojos y la boca no se mueven, así la textura de la base les sigue sirviendo.
        private static readonly float[][] Shapes =
        {
            new float[6],
            new[] { 0.09f, 0.035f, -0.002f, 0f, 0.003f, 0.12f },
            new[] { -0.08f, -0.03f, 0.006f, 0.004f, 0.005f, -0.06f },
            new[] { 0.04f, 0.05f, 0.003f, -0.003f, -0.003f, 0.2f }
        };

        /// <summary>Copia de una cabeza con otra forma de cara: mandíbula y pómulos más anchos o angostos, mentón y nariz distintos. Deja quietos el cuello, los ojos y la boca.</summary>
        /// <param name="source">Cabeza base.</param>
        /// <param name="shape">Índice de forma (1 a <see cref="ShapesPerBase"/> − 1).</param>
        public static ImportedHead Reshape(ImportedHead source, int shape)
        {
            float[] k = Shapes[Mathf.Clamp(shape, 0, Shapes.Length - 1)];
            Vector3 eyeL = source.Landmarks[EyeLeft], eyeR = source.Landmarks[EyeRight], nose = source.Landmarks[2], chin = source.Landmarks[3], mouth = source.Landmarks[4];
            float eyeY = (eyeL.y + eyeR.y) * 0.5f;
            float cheekY = (eyeY + nose.y) * 0.5f;
            var copy = new ImportedHead
            {
                Positions = new Vector3[source.Positions.Length],
                SkinTriangles = source.SkinTriangles,
                EyeTriangles = source.EyeTriangles,
                Landmarks = (Vector3[])source.Landmarks.Clone()
            };
            for (int i = 0; i < copy.Positions.Length; i++)
            {
                copy.Positions[i] = Warp(source.Positions[i], k, eyeY, cheekY, nose, chin, mouth);
            }

            copy.Landmarks[2] = Warp(nose, k, eyeY, cheekY, nose, chin, mouth);
            copy.Landmarks[3] = Warp(chin, k, eyeY, cheekY, nose, chin, mouth);
            return copy;
        }

        private static float Soft(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static Vector3 Warp(Vector3 v, float[] k, float eyeY, float cheekY, Vector3 nose, Vector3 chin, Vector3 mouth)
        {
            // Mandíbula: pesa desde los ojos hacia abajo y se apaga hacia el corte del cuello.
            float jaw = Soft(eyeY, mouth.y, v.y) * Soft(0f, Mathf.Max(0.04f, chin.y), v.y);
            float cheekDy = (v.y - cheekY) / 0.03f;
            float cheek = Mathf.Exp(-cheekDy * cheekDy);
            float noseDy = (v.y - nose.y) / 0.02f, noseDx = v.x / 0.02f, noseDz = (v.z - nose.z) / 0.03f;
            float noseW = Mathf.Exp(-(noseDy * noseDy + noseDx * noseDx + noseDz * noseDz));
            float chinDy = (v.y - chin.y) / 0.03f;
            float chinW = Mathf.Exp(-chinDy * chinDy) * Soft(mouth.z - 0.04f, mouth.z, v.z);
            float front = Soft(0f, mouth.z, v.z);
            return new Vector3(
                v.x * (1f + k[0] * jaw + k[1] * cheek + k[5] * noseW),
                v.y - k[3] * chinW,
                v.z + k[2] * chinW * front + k[4] * noseW);
        }

        /// <summary>Posición en <see cref="Installed"/> de la cabeza que le toca a una variante de cara.</summary>
        /// <param name="variant">Variante de cara del jugador (<see cref="BodySpec.FaceVariant"/>).</param>
        public static int IndexFor(int variant) => Installed.Length == 0 ? 0 : ((variant % Installed.Length) + Installed.Length) % Installed.Length;

        /// <summary>Cabeza que le toca a una variante de cara (se reparten por turnos); null si no hay ninguna instalada.</summary>
        /// <param name="variant">Variante de cara del jugador.</param>
        public static ImportedHead For(int variant) => Installed.Length == 0 ? null : Installed[((variant % Installed.Length) + Installed.Length) % Installed.Length];

        /// <summary>Lee un archivo de cabeza; devuelve null si el formato no es el esperado.</summary>
        /// <param name="bytes">Contenido del archivo.</param>
        public static ImportedHead Parse(byte[] bytes)
        {
            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (new string(r.ReadChars(4)) != Magic || r.ReadByte() != Version)
                    {
                        return null;
                    }

                    r.ReadByte();
                    int vertices = r.ReadUInt16(), skin = r.ReadUInt16(), eyes = r.ReadUInt16();
                    var head = new ImportedHead { Landmarks = new Vector3[LandmarkCount], Positions = new Vector3[vertices] };
                    for (int i = 0; i < LandmarkCount; i++)
                    {
                        head.Landmarks[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    }

                    for (int i = 0; i < vertices; i++)
                    {
                        head.Positions[i] = new Vector3(r.ReadInt16(), r.ReadInt16(), r.ReadInt16()) * MillimetresToMetres;
                    }

                    head.SkinTriangles = new ushort[skin * 3];
                    for (int i = 0; i < head.SkinTriangles.Length; i++)
                    {
                        head.SkinTriangles[i] = r.ReadUInt16();
                    }

                    head.EyeTriangles = new ushort[eyes * 3];
                    for (int i = 0; i < head.EyeTriangles.Length; i++)
                    {
                        head.EyeTriangles[i] = r.ReadUInt16();
                    }

                    return head.IsValid() ? head : null;
                }
            }
            catch (Exception)
            {
                return null; // archivo cortado o de otro formato: queda la cabeza procedural
            }
        }

        private bool IsValid()
        {
            foreach (ushort i in SkinTriangles)
            {
                if (i >= Positions.Length)
                {
                    return false;
                }
            }

            foreach (ushort i in EyeTriangles)
            {
                if (i >= Positions.Length)
                {
                    return false;
                }
            }

            return Positions.Length > 0 && SkinTriangles.Length > 0;
        }
    }
}
