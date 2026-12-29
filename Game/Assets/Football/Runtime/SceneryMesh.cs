using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Junta en una sola malla todo lo que se ve detrás del estadio. Son dibujos planos de cara a la cancha, con el color en los vértices y ordenados de lejos a
    /// cerca: se pintan antes que todo y no gastan más que una orden de dibujo.
    /// </summary>
    public sealed class SceneryMesh
    {
        private const int MinFan = 6;

        private readonly List<Vector3> _vertices = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<Vector2> _uvs = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private readonly List<int> _order = new List<int>();
        private readonly List<float> _far = new List<float>();
        private readonly List<int> _starts = new List<int>();

        /// <summary>Triángulos anotados.</summary>
        public int Triangles => _triangles.Count / 3;

        /// <summary>Empieza un dibujo: sus piezas quedan juntas y en el orden en que se agregan.</summary>
        /// <param name="distance">Qué tan lejos está del centro de la cancha (m).</param>
        public void Begin(float distance)
        {
            _starts.Add(_triangles.Count);
            _far.Add(distance);
            _order.Add(_order.Count);
        }

        /// <summary>Agrega un cuadrilátero con un color abajo y otro arriba.</summary>
        /// <param name="a">Esquina de abajo.</param>
        /// <param name="b">La otra de abajo.</param>
        /// <param name="c">Esquina de arriba, sobre <paramref name="b"/>.</param>
        /// <param name="d">Esquina de arriba, sobre <paramref name="a"/>.</param>
        /// <param name="low">Color de abajo.</param>
        /// <param name="high">Color de arriba.</param>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color low, Color high)
        {
            int n = _vertices.Count;
            Point(a, low);
            Point(b, low);
            Point(c, high);
            Point(d, high);
            _triangles.Add(n);
            _triangles.Add(n + 1);
            _triangles.Add(n + 2);
            _triangles.Add(n);
            _triangles.Add(n + 2);
            _triangles.Add(n + 3);
        }

        /// <summary>Agrega un triángulo de un solo color.</summary>
        public void Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            int n = _vertices.Count;
            Point(a, color);
            Point(b, color);
            Point(c, color);
            _triangles.Add(n);
            _triangles.Add(n + 1);
            _triangles.Add(n + 2);
        }

        /// <summary>Agrega un óvalo (copa de árbol, nube, luna) con un color en el centro y otro en el borde.</summary>
        /// <param name="center">Centro.</param>
        /// <param name="right">Medio ancho.</param>
        /// <param name="up">Medio alto.</param>
        /// <param name="inside">Color del centro.</param>
        /// <param name="edge">Color del borde.</param>
        /// <param name="sides">Lados.</param>
        public void Oval(Vector3 center, Vector3 right, Vector3 up, Color inside, Color edge, int sides)
        {
            sides = Mathf.Max(MinFan, sides);
            int n = _vertices.Count;
            Point(center, inside);
            for (int i = 0; i < sides; i++)
            {
                float a = Mathf.PI * 2f * i / sides;
                Point(center + right * Mathf.Cos(a) + up * Mathf.Sin(a), edge);
                _triangles.Add(n);
                _triangles.Add(n + 1 + i);
                _triangles.Add(n + 1 + (i + 1) % sides);
            }
        }

        private void Point(Vector3 p, Color c)
        {
            _vertices.Add(p);
            _colors.Add(c);
            _uvs.Add(new Vector2(0.5f, 0.5f));
        }

        /// <summary>Arma la malla, de lo más lejano a lo más cercano.</summary>
        /// <returns>Una malla nueva (quien la pide debe destruirla al terminar).</returns>
        public Mesh Build()
        {
            _order.Sort((x, y) => _far[x] != _far[y] ? _far[y].CompareTo(_far[x]) : x.CompareTo(y));
            var sorted = new List<int>(_triangles.Count);
            foreach (int item in _order)
            {
                int end = item + 1 < _starts.Count ? _starts[item + 1] : _triangles.Count;
                for (int i = _starts[item]; i < end; i++)
                {
                    sorted.Add(_triangles[i]);
                }
            }

            var mesh = new Mesh();
            if (_vertices.Count > ushort.MaxValue)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetColors(_colors);
            mesh.SetUVs(0, _uvs);
            mesh.SetTriangles(sorted, 0);
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }
    }
}
