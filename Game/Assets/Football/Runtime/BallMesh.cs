using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>Una pelota de 32 paños con las juntas integradas en una sola malla esférica.</summary>
    internal static class BallMesh
    {
        private static Mesh _mesh;

        public static Mesh Shared => _mesh != null ? _mesh : (_mesh = Build());

        private static Mesh Build()
        {
            const float g = 1.618034f;
            var corners = new[]
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0),
                new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g),
                new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1)
            };
            var faces = new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1
            };

            var points = new List<Vector3>();
            var normals = new List<Vector3>();
            var pale = new List<int>();
            var dark = new List<int>();
            var seams = new List<int>();
            Vector3 Edge(int from, int to) => (corners[from] * 2f + corners[to]).normalized;

            for (int i = 0; i < faces.Length; i += 3)
            {
                int a = faces[i], b = faces[i + 1], c = faces[i + 2];
                Panel(new[] { Edge(a, b), Edge(b, a), Edge(b, c), Edge(c, b), Edge(c, a), Edge(a, c) }, pale);
            }

            for (int i = 0; i < corners.Length; i++)
            {
                var ring = new List<Vector3>(5);
                for (int j = 0; j < corners.Length; j++)
                    if ((corners[j] - corners[i]).sqrMagnitude < 4.01f && j != i) ring.Add(Edge(i, j));

                Vector3 normal = corners[i].normalized;
                Vector3 side = Vector3.Cross(normal, Vector3.up).normalized;
                Vector3 up = Vector3.Cross(normal, side);
                ring.Sort((a, b) => Mathf.Atan2(Vector3.Dot(a, up), Vector3.Dot(a, side))
                    .CompareTo(Mathf.Atan2(Vector3.Dot(b, up), Vector3.Dot(b, side))));
                Panel(ring, dark);
            }

            var mesh = new Mesh { name = "Balón de 32 paños", subMeshCount = 3 };
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetTriangles(pale, 0);
            mesh.SetTriangles(dark, 1);
            mesh.SetTriangles(seams, 2);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;

            int Point(Vector3 at)
            {
                Vector3 normal = at.normalized;
                normals.Add(normal);
                points.Add(normal * 0.5f);
                return points.Count - 1;
            }

            void Panel(IList<Vector3> rim, List<int> material)
            {
                Vector3 centre = Vector3.zero;
                foreach (Vector3 corner in rim) centre += corner;
                centre = centre.normalized;
                int middle = Point(centre);
                // El punto intermedio redondea cada canto y es compartido geométricamente con el paño vecino.
                var outer = new List<Vector3>();
                for (int j = 0; j < rim.Count; j++)
                {
                    outer.Add(rim[j]);
                    outer.Add((rim[j] + rim[(j + 1) % rim.Count]).normalized);
                }
                for (int j = 0; j < outer.Count; j++)
                {
                    Vector3 a = outer[j], b = outer[(j + 1) % outer.Count];
                    int edgeA = Point(a), edgeB = Point(b);
                    int innerA = Point(Vector3.Lerp(a, centre, 0.065f));
                    int innerB = Point(Vector3.Lerp(b, centre, 0.065f));
                    material.Add(middle);
                    material.Add(innerA);
                    material.Add(innerB);
                    seams.Add(innerA);
                    seams.Add(edgeA);
                    seams.Add(edgeB);
                    seams.Add(innerA);
                    seams.Add(edgeB);
                    seams.Add(innerB);
                }
            }
        }
    }
}
