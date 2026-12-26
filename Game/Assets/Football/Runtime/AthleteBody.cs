using System;
using System.IO;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Con qué color se pinta cada parte del cuerpo de <see cref="AthleteBody"/>.</summary>
    public enum AthleteRegion : byte
    {
        /// <summary>Piel.</summary>
        Skin,
        /// <summary>Cuerpo de la camiseta (lleva el diseño del club).</summary>
        Shirt,
        /// <summary>Manga.</summary>
        Sleeve,
        /// <summary>Cuello de la camiseta.</summary>
        Collar,
        /// <summary>Pantalón.</summary>
        Shorts,
        /// <summary>Media.</summary>
        Sock,
        /// <summary>Franja de la media.</summary>
        Stripe,
        /// <summary>Capellada del botín.</summary>
        Boot,
        /// <summary>Suela y tapones.</summary>
        Sole,
        /// <summary>Talón del botín.</summary>
        Heel,
        /// <summary>Guante del arquero.</summary>
        Glove,
        /// <summary>Correa del guante.</summary>
        Strap,
        /// <summary>Corbata.</summary>
        Tie,
        /// <summary>Botones y tirador del cierre.</summary>
        Button,
        /// <summary>Franjas y cierre del conjunto deportivo.</summary>
        Trim,
        /// <summary>Solapas, cuello y tapas de los bolsillos del saco.</summary>
        Lapel
    }

    /// <summary>Piezas con las que se viste a un jugador (en el orden del archivo). De las de brazos y piernas viene la izquierda: la derecha es su espejo.</summary>
    public enum AthletePart
    {
        /// <summary>Camiseta de manga corta.</summary>
        Shirt,
        /// <summary>Pantalón corto.</summary>
        Shorts,
        /// <summary>Media.</summary>
        Sock,
        /// <summary>Piel entre el pantalón y la media.</summary>
        Knee,
        /// <summary>Piel entre la manga y la mano.</summary>
        Forearm,
        /// <summary>Mano.</summary>
        Hand,
        /// <summary>Guante del arquero.</summary>
        Glove,
        /// <summary>Botín.</summary>
        Boot,
        /// <summary>Cuello de la camiseta.</summary>
        Collar,
        /// <summary>Buzo de manga larga (cuerpo técnico).</summary>
        LongShirt,
        /// <summary>Pantalón largo (cuerpo técnico).</summary>
        Trousers,
        /// <summary>Saco con solapas, camisa y corbata.</summary>
        Jacket,
        /// <summary>Campera deportiva con cierre, cuello alto y franjas.</summary>
        TrackTop,
        /// <summary>Pantalón deportivo con franja al costado.</summary>
        TrackTrousers
    }

    /// <summary>
    /// Cuerpo de futbolista del juego: un cuerpo humano real (malla base de MakeHuman, dominio público) con la ropa simulada como tela que cae, reducido a tres
    /// niveles de detalle sobre los 20 huesos del juego, y dieciocho caras inventadas que comparten la misma malla. Lo genera <c>Tools/AthleteBuilder</c>; los
    /// pliegues, las costuras, las arrugas y las cejas viven en una textura aparte (<see cref="AthleteSkin"/>). Es opcional: sin el archivo, o en calidad BAJA,
    /// el juego arma el cuerpo con sus anillos procedurales. No depende de Unity más que por <c>Vector3</c>, así que también la lee la herramienta SkinCheck.
    /// </summary>
    public sealed class AthleteBody
    {
        /// <summary>Una pieza en un nivel de detalle.</summary>
        public sealed class Piece
        {
            /// <summary>Posiciones en reposo (m, pies en el origen, mirando a +Z).</summary>
            public Vector3[] Positions;
            /// <summary>Normales de la tela o la piel original (más suaves que las de esta malla liviana).</summary>
            public Vector3[] Normals;
            /// <summary>Lugar en la textura de detalle.</summary>
            public Vector2[] Uv;
            /// <summary>Hueso principal, segundo hueso y peso del principal (0–255).</summary>
            public byte[] Bone0, Bone1, Weight0;
            /// <summary>Región (<see cref="AthleteRegion"/>).</summary>
            public byte[] Region;
            /// <summary>Triángulos (índices de a tres).</summary>
            public ushort[] Triangles;
        }

        /// <summary>La cabeza y el cuello en un nivel de detalle: una sola malla con las posiciones de cada cara, y la grilla del cuero cabelludo donde nace el pelo.</summary>
        public sealed class HeadLod
        {
            /// <summary>Hueso principal, segundo hueso y peso del principal (0–255) de cada punto.</summary>
            public byte[] Bone0, Bone1, Weight0;
            /// <summary>Distancia al nacimiento del pelo (mm): positiva sobre el cuero cabelludo, negativa en la cara.</summary>
            public sbyte[] HairLine;
            /// <summary>Zona de la barba (255) o del cuero cabelludo (0) de cada punto.</summary>
            public byte[] Beard;
            /// <summary>Punto de la malla que usa cada vértice (hay vértices repetidos en las costuras de la textura).</summary>
            public ushort[] Source;
            /// <summary>Lugar en la textura de cada vértice.</summary>
            public Vector2[] Uv;
            /// <summary>Triángulos (índices de vértices, de a tres).</summary>
            public ushort[] Triangles;
            /// <summary>Grilla del cuero cabelludo: columnas alrededor de la cabeza (la primera al frente) y filas del remolino al nacimiento.</summary>
            public int Columns, Rows;
            /// <summary>Por punto de la grilla: x = vuelta alrededor de la cabeza (0–1, 0,5 al frente), y = del remolino (0) al nacimiento (1).</summary>
            public Vector2[] GridUv;
            /// <summary>Por punto de la grilla: distancia al borde del pelo (mm); en las patillas es chica aunque estén lejos del remolino.</summary>
            public byte[] GridDepth;
            /// <summary>Posición de cada punto, por cara.</summary>
            public Vector3[][] Positions;
            /// <summary>Posición de cada punto de la grilla, por cara.</summary>
            public Vector3[][] Grid;
            private Vector3[][] _normals;
            private const float Enlarge = 1000f; // los triángulos de la cara miden milímetros: sin agrandarlos, su normal se toma por nula

            /// <summary>Normales suaves de una cara (se calculan una vez).</summary>
            /// <param name="face">Cara.</param>
            public Vector3[] NormalsOf(int face)
            {
                _normals ??= new Vector3[Positions.Length][];
                return _normals[face] ??= Smooth(Positions[face]);
            }

            private Vector3[] Smooth(Vector3[] points)
            {
                var normals = new Vector3[points.Length];
                for (int t = 0; t < Triangles.Length; t += 3)
                {
                    int a = Source[Triangles[t]], b = Source[Triangles[t + 1]], c = Source[Triangles[t + 2]];
                    Vector3 face = Vector3.Cross((points[b] - points[a]) * Enlarge, (points[c] - points[a]) * Enlarge).normalized;
                    normals[a] += face * Corner(points[a], points[b], points[c]);
                    normals[b] += face * Corner(points[b], points[c], points[a]);
                    normals[c] += face * Corner(points[c], points[a], points[b]);
                }

                for (int i = 0; i < normals.Length; i++)
                {
                    normals[i] = normals[i].sqrMagnitude > 1e-12f ? normals[i].normalized : Vector3.up;
                }

                return normals;
            }

            private static float Corner(Vector3 at, Vector3 b, Vector3 c) => Mathf.Acos(Mathf.Clamp(Vector3.Dot((b - at).normalized, (c - at).normalized), -1f, 1f));
        }

        private const string Magic = "ATH1";
        private const int BoneCount = 20, LodCount = 3;
        private const float PositionStep = 1f / 16384f, UvStep = 1f / 65535f, NormalStep = 1f / 127f;

        /// <summary>Cantidad de caras: doce para pieles claras y trigueñas y seis para pieles oscuras.</summary>
        public const int Faces = 18;
        /// <summary>Caras distintas entre las que elige un jugador de piel clara o trigueña; las de piel oscura son las que quedan.</summary>
        public const int FacesPerTone = 12;

        /// <summary>Posición de reposo de los 20 huesos del juego.</summary>
        public Vector3[] Bones;
        /// <summary>Piezas por nivel de detalle (0 completo, 1 simplificado) y <see cref="AthletePart"/>.</summary>
        public Piece[][] Pieces;
        /// <summary>Cabeza por nivel de detalle.</summary>
        public HeadLod[] Heads;
        /// <summary>Centro del ojo izquierdo de cada cara (el derecho es su espejo).</summary>
        public Vector3[] Eyes;
        /// <summary>Radio del ojo (m).</summary>
        public float EyeRadius;
        /// <summary>Dibujo del ojo en la textura de detalle: centro (x, y) y media medida (z, w).</summary>
        public Vector4 EyePatch;

        /// <summary>Cuerpo instalado (null si no hay archivo o está desactivado).</summary>
        public static AthleteBody Current { get; private set; }

        /// <summary>Instala el cuerpo; con null vuelve al procedural.</summary>
        /// <param name="body">Cuerpo leído con <see cref="Parse"/> o null.</param>
        public static void Install(AthleteBody body)
        {
            Current = body;
            SkinnedBodyGeometry.UseAthlete(body);
        }

        /// <summary>Cara que le toca a un jugador: las formas acompañan al tono de piel.</summary>
        /// <param name="variant">Rostro pedido (<see cref="BodySpec.FaceVariant"/>).</param>
        /// <param name="darkSkin">Piel oscura.</param>
        public static int FaceOf(int variant, bool darkSkin)
        {
            int count = darkSkin ? Faces - FacesPerTone : FacesPerTone;
            return (darkSkin ? FacesPerTone : 0) + (variant % count + count) % count;
        }

        /// <summary>Lee el archivo de <c>Tools/AthleteBuilder</c>.</summary>
        /// <param name="bytes">Contenido de <c>athlete.bytes</c>.</param>
        /// <returns>El cuerpo, o null si el formato no es el esperado.</returns>
        public static AthleteBody Parse(byte[] bytes)
        {
            if (bytes == null)
            {
                return null;
            }

            try
            {
                using (var r = new BinaryReader(new MemoryStream(bytes)))
                {
                    if (new string(r.ReadChars(4)) != Magic)
                    {
                        return null;
                    }

                    var body = new AthleteBody { Bones = Floats(r, BoneCount), Pieces = new Piece[LodCount][], Heads = new HeadLod[LodCount] };
                    int parts = r.ReadByte();
                    for (int lod = 0; lod < LodCount; lod++)
                    {
                        body.Pieces[lod] = new Piece[parts];
                        for (int p = 0; p < parts; p++)
                        {
                            body.Pieces[lod][p] = ReadPiece(r);
                        }
                    }

                    int faces = r.ReadByte();
                    if (faces != Faces || parts <= (int)AthletePart.TrackTrousers)
                    {
                        return null;
                    }

                    body.Eyes = Floats(r, faces);
                    body.EyeRadius = r.ReadSingle();
                    body.EyePatch = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                    for (int lod = 0; lod < LodCount; lod++)
                    {
                        body.Heads[lod] = ReadHead(r, faces);
                    }

                    return body;
                }
            }
            catch (Exception)
            {
                return null; // archivo corto o dañado: el juego usa el cuerpo procedural
            }
        }

        private static Piece ReadPiece(BinaryReader r)
        {
            int vertices = r.ReadUInt16(), triangles = r.ReadUInt16();
            var piece = new Piece { Positions = Points(r, vertices), Normals = new Vector3[vertices] };
            for (int i = 0; i < vertices; i++)
            {
                piece.Normals[i] = new Vector3(r.ReadSByte() * NormalStep, r.ReadSByte() * NormalStep, r.ReadSByte() * NormalStep).normalized;
            }

            piece.Uv = Uvs(r, vertices);
            piece.Bone0 = r.ReadBytes(vertices);
            piece.Bone1 = r.ReadBytes(vertices);
            piece.Weight0 = r.ReadBytes(vertices);
            piece.Region = r.ReadBytes(vertices);
            piece.Triangles = Indices(r, triangles * 3);
            return piece;
        }

        private static HeadLod ReadHead(BinaryReader r, int faces)
        {
            int points = r.ReadUInt16(), vertices = r.ReadUInt16(), triangles = r.ReadUInt16();
            var head = new HeadLod { Columns = r.ReadByte(), Rows = r.ReadByte(), Positions = new Vector3[faces][], Grid = new Vector3[faces][] };
            head.Bone0 = r.ReadBytes(points);
            head.Bone1 = r.ReadBytes(points);
            head.Weight0 = r.ReadBytes(points);
            head.HairLine = new sbyte[points];
            for (int i = 0; i < points; i++)
            {
                head.HairLine[i] = r.ReadSByte();
            }

            head.Beard = r.ReadBytes(points);
            head.Source = Indices(r, vertices);
            head.Uv = Uvs(r, vertices);
            head.Triangles = Indices(r, triangles * 3);
            int grid = head.Columns * head.Rows;
            head.GridUv = Uvs(r, grid);
            head.GridDepth = r.ReadBytes(grid);
            for (int f = 0; f < faces; f++)
            {
                head.Positions[f] = Points(r, points);
                head.Grid[f] = Points(r, grid);
            }

            return head;
        }

        private static Vector3[] Floats(BinaryReader r, int count)
        {
            var v = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            }

            return v;
        }

        private static Vector3[] Points(BinaryReader r, int count)
        {
            var v = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                v[i] = new Vector3(r.ReadInt16() * PositionStep, r.ReadInt16() * PositionStep, r.ReadInt16() * PositionStep);
            }

            return v;
        }

        private static Vector2[] Uvs(BinaryReader r, int count)
        {
            var v = new Vector2[count];
            for (int i = 0; i < count; i++)
            {
                v[i] = new Vector2(r.ReadUInt16() * UvStep, r.ReadUInt16() * UvStep);
            }

            return v;
        }

        private static ushort[] Indices(BinaryReader r, int count)
        {
            var v = new ushort[count];
            for (int i = 0; i < count; i++)
            {
                v[i] = r.ReadUInt16();
            }

            return v;
        }
    }
}
