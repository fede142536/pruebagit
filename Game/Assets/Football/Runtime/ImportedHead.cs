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

        /// <summary>Cabezas instaladas (vacío si no hay ninguna).</summary>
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

            Installed = list.ToArray();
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
