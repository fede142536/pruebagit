using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Junta varias piezas (malla + posición, giro, escala y color) en una sola malla con color por vértice.
    /// Menos objetos que dibujar = menos llamadas de dibujo, sin <c>MaterialPropertyBlock</c> (D-15).
    /// Se usa solo al construir la escena, nunca durante el partido.
    /// </summary>
    public sealed class MeshMerge
    {
        private static readonly List<Vector3> ReadVertices = new List<Vector3>();
        private static readonly List<Vector3> ReadNormals = new List<Vector3>();
        private static readonly List<int> ReadTriangles = new List<int>();

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Vector3> _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>Verdadero si todavía no tiene piezas.</summary>
        public bool IsEmpty => _vertices.Count == 0;

        /// <summary>Añade una pieza.</summary>
        /// <param name="mesh">Malla de la pieza (debe ser legible: las de <see cref="MeshKit"/> lo son).</param>
        /// <param name="position">Posición local.</param>
        /// <param name="rotation">Giro local.</param>
        /// <param name="scale">Escala local.</param>
        /// <param name="color">Color de todos sus vértices.</param>
        /// <param name="arm">Es un brazo del público: el alfa de cada vértice cuenta cuánto cuelga del hombro (<see cref="FanShapes.ArmAlpha"/>), para que el sombreador lo levante.</param>
        public void Add(Mesh mesh, Vector3 position, Quaternion rotation, Vector3 scale, Color color, bool arm = false)
        {
            float drop = arm ? (1f - color.a) / FanShapes.ArmAlphaRange * FanShapes.ArmReach : 0f;
            mesh.GetVertices(ReadVertices);
            mesh.GetNormals(ReadNormals);
            mesh.GetTriangles(ReadTriangles, 0);
            int offset = _vertices.Count;
            bool hasNormals = ReadNormals.Count == ReadVertices.Count;
            for (int i = 0; i < ReadVertices.Count; i++)
            {
                Vector3 piece = rotation * Vector3.Scale(ReadVertices[i], scale);
                _vertices.Add(piece + position);
                if (arm)
                {
                    color.a = FanShapes.ArmAlpha(drop - piece.y);
                }

                // Con escala no uniforme la normal se transforma con la escala inversa.
                Vector3 n = hasNormals ? ReadNormals[i] : Vector3.up;
                n = new Vector3(n.x / scale.x, n.y / scale.y, n.z / scale.z);
                _normals.Add((rotation * n).normalized);
                _colors.Add(color);
            }

            for (int i = 0; i < ReadTriangles.Count; i++)
            {
                _triangles.Add(ReadTriangles[i] + offset);
            }
        }

        /// <summary>
        /// Añade una cinta de caras seguidas entre dos hileras de puntos. Las caras vecinas comparten los vértices y las normales, así una curva se ve lisa y no facetada.
        /// </summary>
        /// <param name="a">Una hilera.</param>
        /// <param name="b">La otra, con la misma cantidad.</param>
        /// <param name="normals">Hacia dónde mira cada par de puntos.</param>
        /// <param name="count">Pares de puntos.</param>
        /// <param name="color">Color.</param>
        public void Ribbon(Vector3[] a, Vector3[] b, Vector3[] normals, int count, Color color)
        {
            int offset = _vertices.Count;
            for (int i = 0; i < count; i++)
            {
                _vertices.Add(a[i]);
                _vertices.Add(b[i]);
                _normals.Add(normals[i]);
                _normals.Add(normals[i]);
                _colors.Add(color);
                _colors.Add(color);
            }

            // El orden de los vértices decide de qué lado se ve: se elige el que mira igual que la normal.
            bool forward = Vector3.Dot(Vector3.Cross(b[0] - a[0], a[1] - a[0]), normals[0]) > 0f;
            for (int i = 0; i < count - 1; i++)
            {
                int p = offset + i * 2;
                AddTriangle(p, p + 1, p + 2, forward);
                AddTriangle(p + 1, p + 3, p + 2, forward);
            }
        }

        private void AddTriangle(int a, int b, int c, bool forward)
        {
            _triangles.Add(a);
            _triangles.Add(forward ? b : c);
            _triangles.Add(forward ? c : b);
        }

        /// <summary>Crea la malla combinada.</summary>
        /// <returns>Una malla nueva (quien la pide debe destruirla al terminar).</returns>
        public Mesh Build()
        {
            var mesh = new Mesh();
            if (_vertices.Count > ushort.MaxValue)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // ya está completa: pasa a la placa gráfica y suelta la copia en memoria (D-229)
            return mesh;
        }
    }
}
