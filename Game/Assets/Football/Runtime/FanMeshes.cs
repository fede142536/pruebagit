using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Mallas unitarias de las piezas del público (<see cref="FanPart"/>), creadas una sola vez a partir de <see cref="FanShapes.BuildPart"/> y compartidas por
    /// todos los estadios. Son legibles (las lee <see cref="MeshMerge"/>) y llevan normales suaves, para que la cabeza y el torso se vean redondeados.
    /// </summary>
    public static class FanMeshes
    {
        private static readonly Dictionary<FanPart, Mesh> Cache = new Dictionary<FanPart, Mesh>();
        private static readonly List<Vector3> Vertices = new List<Vector3>();
        private static readonly List<int> Triangles = new List<int>();

        /// <summary>Malla unitaria de una pieza.</summary>
        /// <param name="part">Pieza.</param>
        /// <returns>La malla (compartida: no se modifica ni se destruye).</returns>
        public static Mesh Get(FanPart part)
        {
            if (part == FanPart.Box)
            {
                return MeshKit.Box;
            }

            if (Cache.TryGetValue(part, out Mesh cached) && cached != null)
            {
                return cached;
            }

            FanShapes.BuildPart(part, Vertices, Triangles);
            var mesh = new Mesh { name = "Hincha" + part };
            mesh.SetVertices(Vertices);
            mesh.SetTriangles(Triangles, 0);
            mesh.RecalculateNormals();
            Cache[part] = mesh;
            return mesh;
        }
    }
}
