using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Malla con las telas de una tribuna (telón, banderones, cintas, trapos y banderas). La geometría queda quieta; el shader de telas las hace ondear, mueve los mástiles
    /// y despliega o recoge el telón. Cada vértice lleva lo que ese shader necesita: hacia dónde ondea (normal), cuánto, en qué parte de la onda está, el brazo de
    /// palanca del mástil y el lugar a lo largo del telón.
    /// </summary>
    public sealed class ClothSheet
    {
        /// <summary>Amplitud (m), ondas a lo largo, brazo de palanca (m), largo (m) y distancia al mástil (m) que caben en cada canal, y marcas de lo que se despliega o se guarda; los conoce el shader.</summary>
        public const float AmplitudeRange = 0.5f, WaveRange = 4f, LeverRange = 5f, LengthRange = 20f, ReachRange = 4f, RevealRange = 0.98f, UnderTifo = 0.996f;

        private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color> _data = new List<Color>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _triangles = new List<int>();
        private int _count;

        /// <summary>Triángulos agregados.</summary>
        public int Triangles => _triangles.Count / 3;

        /// <summary>
        /// Tela rectangular colgada de su borde de arriba o sostenida por la gente: ondea más donde está más suelta.
        /// </summary>
        /// <param name="corner">Esquina de arriba a la izquierda, como se ve desde la cancha.</param>
        /// <param name="right">Hacia la derecha (unitario).</param>
        /// <param name="down">Hacia abajo a lo largo de la tela (unitario).</param>
        /// <param name="width">Ancho (m).</param>
        /// <param name="height">Alto (m).</param>
        /// <param name="uv">Su lugar en la imagen (<see cref="StandBanners.Uv"/>).</param>
        /// <param name="top">Amplitud de las ondas en el borde de arriba (m).</param>
        /// <param name="bottom">Amplitud en el borde de abajo (m).</param>
        /// <param name="waves">Ondas a lo ancho.</param>
        /// <param name="wavesDown">Ondas a lo largo.</param>
        /// <param name="columns">Divisiones a lo ancho.</param>
        /// <param name="rows">Divisiones a lo alto.</param>
        /// <param name="unfolds">Se despliega y se recoge (el telón); si no, está siempre.</param>
        public void Hang(Vector3 corner, Vector3 right, Vector3 down, float width, float height, Vector4 uv, float top, float bottom, float waves, float wavesDown, int columns, int rows, bool unfolds)
        {
            Vector3 normal = Vector3.Cross(right, down).normalized;
            if (normal.y < -0.01f)
            {
                normal = -normal;
            }

            int first = _vertices.Count, id = _count++;
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns;
                    _vertices.Add(corner + right * (u * width) + down * (v * height));
                    _normals.Add(normal);
                    _data.Add(new Color(Mathf.Lerp(top, bottom, v) / AmplitudeRange, (u * waves + v * wavesDown) / WaveRange, unfolds ? height / LengthRange : 0f, unfolds ? v * RevealRange : 1f));
                    _uv.Add(new Vector2(Mathf.Lerp(uv.x, uv.z, u) + 2f * id, Mathf.Lerp(uv.w, uv.y, v)));
                }
            }

            Stitch(first, rows, columns);
        }

        /// <summary>
        /// Trapo atado por el borde de arriba: entre atadura y atadura la tela se vence, los costados se cierran un poco y el borde de abajo queda desparejo. Cada atadura lleva su soga.
        /// </summary>
        /// <param name="corner">Esquina de arriba a la izquierda, como se ve desde la cancha.</param>
        /// <param name="right">Hacia la derecha (unitario).</param>
        /// <param name="down">Hacia abajo (unitario).</param>
        /// <param name="width">Ancho (m).</param>
        /// <param name="height">Alto (m).</param>
        /// <param name="uv">Su lugar en la imagen.</param>
        /// <param name="rope">Lugar del blanco liso en la imagen, para las sogas.</param>
        /// <param name="ties">Tramos entre ataduras.</param>
        /// <param name="sag">Cuánto se vence la tela en cada tramo (m).</param>
        /// <param name="slack">Largo de las sogas (m).</param>
        /// <param name="shake">Amplitud de las ondas en el borde de abajo (m).</param>
        /// <param name="seed">Cambia cuánto se vence cada tramo.</param>
        public void Tied(Vector3 corner, Vector3 right, Vector3 down, float width, float height, Vector4 uv, Vector4 rope, int ties, float sag, float slack, float shake, int seed)
        {
            const int PerTie = 4, Rows = 2;
            const float RopeWidth = 0.014f, Tuck = 0.05f, Uneven = 0.5f;
            Vector3 normal = Vector3.Cross(right, down).normalized;
            int first = _vertices.Count, columns = ties * PerTie, id = _count++;
            for (int r = 0; r <= Rows; r++)
            {
                float v = r / (float)Rows;
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns, at = u * ties;
                    int span = Mathf.Min(ties - 1, (int)at);
                    float t = at - span, own = 0.5f + FanShapes.Mix(seed + span * 7) / 4294967296f, drop = sag * own * 4f * t * (1f - t) * Mathf.Lerp(1f, 0.55f, v);
                    drop += v * sag * Uneven * (FanShapes.Mix(seed + c * 13 + 5) / 4294967296f - 0.5f);
                    float side = Mathf.Lerp(u, 0.5f, Tuck * v / Mathf.Max(1f, width / height) + 0.01f * v);
                    _vertices.Add(corner + right * (side * width) + down * (slack + v * height + drop) + normal * (0.05f * v * Mathf.Sin(at * Mathf.PI * 2f)));
                    _normals.Add(normal);
                    _data.Add(new Color(shake * v / AmplitudeRange, u * ties / WaveRange * 0.9f, 0f, 1f));
                    _uv.Add(new Vector2(Mathf.Lerp(uv.x, uv.z, u) + 2f * id, Mathf.Lerp(uv.w, uv.y, v)));
                }
            }

            Stitch(first, Rows, columns);
            for (int k = 0; k <= ties; k++)
            {
                first = _vertices.Count;
                float lean = (FanShapes.Mix(seed + k * 29 + 3) / 4294967296f - 0.5f) * slack;
                for (int e = 0; e < 2; e++)
                {
                    for (int s = -1; s <= 1; s += 2)
                    {
                        _vertices.Add(corner + right * (k * width / ties + (e == 0 ? lean : 0f) + s * RopeWidth) + down * (e == 0 ? 0f : slack + RopeWidth * 2f));
                        _normals.Add(normal);
                        _data.Add(new Color(0f, 0f, 0f, 1f));
                        _uv.Add(new Vector2((rope.x + rope.z) * 0.5f + 2f * id, (rope.y + rope.w) * 0.5f));
                    }
                }

                Stitch(first, 1, 1);
            }
        }

        /// <summary>Bandera en un mástil que sostiene un hincha: el mástil va y viene y la tela flamea hacia la punta.</summary>
        /// <param name="hand">Dónde lo agarra.</param>
        /// <param name="along">A lo largo de la fila, hacia x o z positivos (unitario).</param>
        /// <param name="outward">Hacia la cancha (unitario).</param>
        /// <param name="plus">La tela sale hacia el lado positivo de <paramref name="along"/>.</param>
        /// <param name="pole">Largo del mástil por encima de la mano (m).</param>
        /// <param name="width">Largo de la tela (m).</param>
        /// <param name="height">Alto de la tela (m).</param>
        /// <param name="uv">Su lugar en la imagen.</param>
        /// <param name="stick">Lugar del blanco liso en la imagen, para el mástil.</param>
        /// <param name="columns">Divisiones a lo largo.</param>
        /// <param name="rows">Divisiones a lo alto.</param>
        /// <param name="underTifo">Está donde baja el telón: se guarda mientras el telón la tapa.</param>
        public void Flag(Vector3 hand, Vector3 along, Vector3 outward, bool plus, float pole, float width, float height, Vector4 uv, Vector4 stick, int columns, int rows, bool underTifo)
        {
            // El shader sabe para qué lado sale la tela por el número de la bandera: impar, hacia el lado positivo.
            int id = _count + ((_count & 1) == (plus ? 1 : 0) ? 0 : 1);
            _count = id + 1;
            const float Amplitude = 0.2f, Droop = 0.12f, Thickness = 0.022f, Below = 0.5f;
            float sign = plus ? 1f : -1f, shown = underTifo ? UnderTifo : 1f;
            int first = _vertices.Count;
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                for (int c = 0; c <= columns; c++)
                {
                    float u = c / (float)columns, x = u * width, y = pole - v * height - Droop * u * u * (1f - 0.35f * v);
                    _vertices.Add(hand + along * (x * sign) + Vector3.up * y);
                    _normals.Add(outward);
                    _data.Add(new Color(Amplitude * Mathf.Sqrt(u) / AmplitudeRange, x / ReachRange, y / LeverRange, shown));
                    _uv.Add(new Vector2((sign * Mathf.Sign(Vector3.Dot(Vector3.Cross(Vector3.up, outward), along)) < 0f ? Mathf.Lerp(uv.x, uv.z, u) : Mathf.Lerp(uv.z, uv.x, u)) + 2f * id, Mathf.Lerp(uv.w, uv.y, v)));
                }
            }

            Stitch(first, rows, columns);

            // Mástil: dos tiras cruzadas; por debajo de la mano no se mueve.
            for (int k = 0; k < 2; k++)
            {
                first = _vertices.Count;
                Vector3 side = k == 0 ? along : outward;
                for (int e = 0; e < 3; e++)
                {
                    float y = e == 0 ? -Below : e == 1 ? 0.02f : pole;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        _vertices.Add(hand + Vector3.up * y + side * (s * Thickness));
                        _normals.Add(outward);
                        _data.Add(new Color(0f, 0f, Mathf.Max(0f, y) / LeverRange, shown));
                        _uv.Add(new Vector2((stick.x + stick.z) * 0.5f + 2f * id, (stick.y + stick.w) * 0.5f));
                    }
                }

                Stitch(first, 2, 1);
            }
        }

        private void Stitch(int first, int rows, int columns)
        {
            int stride = columns + 1;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < columns; c++)
                {
                    int a = first + r * stride + c;
                    _triangles.Add(a);
                    _triangles.Add(a + 1);
                    _triangles.Add(a + stride + 1);
                    _triangles.Add(a);
                    _triangles.Add(a + stride + 1);
                    _triangles.Add(a + stride);
                }
            }
        }

        /// <summary>Arma la malla.</summary>
        /// <returns>La malla, con margen en sus límites para el movimiento; null si no hay telas.</returns>
        public Mesh Build()
        {
            if (_vertices.Count == 0)
            {
                return null;
            }

            var mesh = new Mesh { name = "Telas" };
            if (_vertices.Count > ushort.MaxValue)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }

            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_data);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_triangles, 0);
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            bounds.Expand(LeverRange);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true); // ya está completa: pasa a la placa gráfica y suelta la copia en memoria (D-229)
            return mesh;
        }
    }
}
