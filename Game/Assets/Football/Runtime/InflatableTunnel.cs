using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// La manga inflable por la que salen los equipos: anillos de lona gorda con los colores del local, uno sí y uno no, un arco más grueso en la boca y la luz del estadio pasando
    /// a través de la tela. Es una sola malla con color por vértice y el material de la ropa de los jugadores, así que proyecta su sombra y no agrega materiales.
    /// </summary>
    public static class InflatableTunnel
    {
        /// <summary>Medio ancho libre por dentro (m).</summary>
        public const float HalfWidth = 1.72f;

        /// <summary>Alto libre por dentro (m).</summary>
        public const float Height = 2.72f;

        private const float WallHeight = 1.2f, RibLength = 1.05f, Bulge = 0.13f, InnerBulge = 0.06f, Skin = 0.1f, LipRadius = 0.23f;
        private const int WallPoints = 2, ArchPoints = 12, Rings = 5, LipSides = 8;
        private const float Fabric = 0.75f; // tipo de material del vértice: tela
        private const float InnerFloor = 0.5f, InnerRoof = 1.12f, InnerSeam = 0.74f, InnerMilk = 0.16f, OuterSeam = 0.8f, Fade = 0.42f;

        /// <summary>Arma la malla. La boca queda en z = 0 mirando a +Z y la manga se aleja hacia −Z.</summary>
        /// <param name="length">Largo (m).</param>
        /// <param name="first">Color principal del club.</param>
        /// <param name="second">Color secundario.</param>
        /// <param name="lip">Color del arco de la boca.</param>
        public static Mesh Build(float length, Color first, Color second, Color lip)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var colors = new List<Color>();
            var triangles = new List<int>();
            Vector2[] arch = Arch(out Vector2[] outward);
            int ribs = Mathf.Max(1, Mathf.RoundToInt(length / RibLength));
            float rib = length / ribs;
            for (int side = 0; side < 2; side++)
            {
                bool inside = side == 1;
                for (int r = 0; r < ribs; r++)
                {
                    Color cloth = r % 2 == 0 ? first : second;
                    for (int k = 0; k < Rings; k++)
                    {
                        float t = k / (float)(Rings - 1), puff = Mathf.Sin(t * Mathf.PI), slope = Mathf.Cos(t * Mathf.PI);
                        float z = -(r + t) * rib, off = inside ? -InnerBulge * puff : Skin + Bulge * puff;
                        for (int i = 0; i < arch.Length; i++)
                        {
                            Vector2 at = arch[i] + outward[i] * off;
                            vertices.Add(new Vector3(at.x, Mathf.Max(0.01f, at.y), z));
                            float up = Mathf.Clamp01(at.y / Height), seam = Mathf.Lerp(inside ? InnerSeam : OuterSeam, 1f, puff);
                            if (inside)
                            {
                                // Por dentro manda la luz que atraviesa la lona: más clara arriba, más oscura abajo, en las costuras y hacia el fondo.
                                float deep = Mathf.Lerp(1f, Fade, Mathf.Clamp01(-z / length));
                                Color c = Color.Lerp(cloth, Color.white, InnerMilk * up) * (Mathf.Lerp(InnerFloor, InnerRoof, up) * seam * deep);
                                colors.Add(new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Fabric));
                                normals.Add(new Vector3(-outward[i].x * 0.35f, 1f, slope * 0.25f).normalized);
                            }
                            else
                            {
                                colors.Add(new Color(cloth.r * seam, cloth.g * seam, cloth.b * seam, Fabric));
                                normals.Add(new Vector3(outward[i].x, outward[i].y, -slope * 0.5f).normalized);
                            }
                        }
                    }

                    Stitch(triangles, vertices.Count - Rings * arch.Length, Rings - 1, arch.Length);
                }
            }

            Lip(vertices, normals, colors, triangles, arch, outward, lip);
            Inside(vertices, normals, colors, triangles, length, first);
            var mesh = new Mesh { name = "Manga" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            mesh.SetUVs(1, vertices); // posición de reposo: de ahí saca la tela sus pliegues
            mesh.SetTriangles(triangles, 0);
            var weights = new BoneWeight[vertices.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i].weight0 = 1f;
            }

            mesh.boneWeights = weights; // el material de los jugadores se dibuja con huesos: acá es uno solo, quieto
            mesh.bindposes = new[] { Matrix4x4.identity };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // no se vuelve a tocar: suelta la copia en memoria (D-229)
            return mesh;
        }

        /// <summary>Media sección: sube derecho por un costado, cruza en arco y baja por el otro.</summary>
        private static Vector2[] Arch(out Vector2[] outward)
        {
            int count = WallPoints * 2 + ArchPoints + 1;
            var points = new Vector2[count];
            outward = new Vector2[count];
            for (int i = 0; i < WallPoints; i++)
            {
                float y = WallHeight * i / WallPoints;
                points[i] = new Vector2(HalfWidth, y);
                points[count - 1 - i] = new Vector2(-HalfWidth, y);
                outward[i] = Vector2.right;
                outward[count - 1 - i] = Vector2.left;
            }

            for (int i = 0; i <= ArchPoints; i++)
            {
                float a = Mathf.PI * i / ArchPoints, rise = Height - WallHeight;
                points[WallPoints + i] = new Vector2(Mathf.Cos(a) * HalfWidth, WallHeight + Mathf.Sin(a) * rise);
                outward[WallPoints + i] = new Vector2(Mathf.Cos(a) * rise, Mathf.Sin(a) * HalfWidth).normalized;
            }

            return points;
        }

        /// <summary>Arco gordo de la boca.</summary>
        private static void Lip(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, Vector2[] arch, Vector2[] outward, Color color)
        {
            int first = vertices.Count;
            for (int s = 0; s <= LipSides; s++)
            {
                float a = s * Mathf.PI * 2f / LipSides, along = Mathf.Sin(a), across = Mathf.Cos(a);
                for (int i = 0; i < arch.Length; i++)
                {
                    Vector2 at = arch[i] + outward[i] * (Skin + across * LipRadius);
                    vertices.Add(new Vector3(at.x, Mathf.Max(0.01f, at.y), along * LipRadius));
                    normals.Add(new Vector3(outward[i].x * across, outward[i].y * across, along).normalized);
                    colors.Add(new Color(color.r, color.g, color.b, Fabric));
                }
            }

            Stitch(triangles, first, LipSides, arch.Length);
        }

        /// <summary>El piso de goma con una franja del club a cada lado y, al fondo, la pared del vestuario con la puerta abierta y su luz encima.</summary>
        private static void Inside(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, float length, Color club)
        {
            float back = -length, end = LipRadius;
            Color rubber = new Color(0.17f, 0.18f, 0.2f), wall = new Color(club.r * WallShade + 0.03f, club.g * WallShade + 0.03f, club.b * WallShade + 0.04f), door = new Color(0.05f, 0.055f, 0.07f), light = new Color(1f, 0.94f, 0.8f);
            Quad(vertices, normals, colors, triangles, new Vector3(-HalfWidth, MatHeight, back), new Vector3(-HalfWidth, MatHeight, end), new Vector3(HalfWidth, MatHeight, end), new Vector3(HalfWidth, MatHeight, back), rubber);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (HalfWidth - StripeInset);
                Quad(vertices, normals, colors, triangles, new Vector3(x - StripeHalf, StripeHeight, back), new Vector3(x - StripeHalf, StripeHeight, end), new Vector3(x + StripeHalf, StripeHeight, end),
                    new Vector3(x + StripeHalf, StripeHeight, back), club);
            }

            Quad(vertices, normals, colors, triangles, new Vector3(-WallHalf, 0f, back), new Vector3(-WallHalf, WallTop, back), new Vector3(WallHalf, WallTop, back), new Vector3(WallHalf, 0f, back), wall);
            Quad(vertices, normals, colors, triangles, new Vector3(-DoorHalf, 0f, back + DoorStep), new Vector3(-DoorHalf, DoorTop, back + DoorStep), new Vector3(DoorHalf, DoorTop, back + DoorStep),
                new Vector3(DoorHalf, 0f, back + DoorStep), door);
            Quad(vertices, normals, colors, triangles, new Vector3(-DoorHalf, DoorTop, back + DoorStep), new Vector3(-DoorHalf, LampTop, back + DoorStep), new Vector3(DoorHalf, LampTop, back + DoorStep),
                new Vector3(DoorHalf, DoorTop, back + DoorStep), light);
        }

        private const float MatHeight = 0.014f, StripeHeight = 0.02f, StripeInset = 0.22f, StripeHalf = 0.06f, WallHalf = 2.2f, WallTop = 3.1f, DoorHalf = 0.62f, DoorTop = 2.1f, LampTop = 2.26f, DoorStep = 0.03f, WallShade = 0.42f;

        private static void Quad(List<Vector3> vertices, List<Vector3> normals, List<Color> colors, List<int> triangles, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            int v = vertices.Count;
            vertices.Add(a);
            vertices.Add(b);
            vertices.Add(c);
            vertices.Add(d);
            for (int k = 0; k < 4; k++)
            {
                normals.Add(Vector3.up);
                colors.Add(new Color(color.r, color.g, color.b, Fabric));
            }

            triangles.Add(v);
            triangles.Add(v + 1);
            triangles.Add(v + 2);
            triangles.Add(v);
            triangles.Add(v + 2);
            triangles.Add(v + 3);
        }

        private static void Stitch(List<int> triangles, int first, int rows, int perRow)
        {
            for (int r = 0; r < rows; r++)
            {
                for (int i = 0; i < perRow - 1; i++)
                {
                    int a = first + r * perRow + i, b = a + perRow;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(a + 1);
                    triangles.Add(a + 1);
                    triangles.Add(b);
                    triangles.Add(b + 1);
                }
            }
        }
    }
}
