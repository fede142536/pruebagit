using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Arma en una sola malla objetos hechos de cajas, piezas torneadas y tubos, con color por vértice, para dibujarlos con el material de los jugadores: reciben la luz del estadio,
    /// proyectan sombra y no agregan materiales. Se usa una vez, al preparar una escena.
    /// </summary>
    public sealed class SolidBuilder
    {
        /// <summary>Tipo de material del vértice: tela mate.</summary>
        public const float Cloth = 0.75f;

        /// <summary>Tipo de material del vértice: brilla con la luz, como un metal pulido.</summary>
        public const float Shiny = 0.5f;

        private readonly List<Vector3> _vertices = new List<Vector3>(), _normals = new List<Vector3>();
        private readonly List<Color> _colors = new List<Color>();
        private readonly List<int> _triangles = new List<int>();

        /// <summary>Agrega un vértice.</summary>
        /// <param name="at">Lugar (m).</param>
        /// <param name="normal">Hacia dónde mira la superficie.</param>
        /// <param name="color">Color.</param>
        /// <param name="kind">Tipo de material (<see cref="Cloth"/> o <see cref="Shiny"/>).</param>
        public void Point(Vector3 at, Vector3 normal, Color color, float kind)
        {
            _vertices.Add(at);
            _normals.Add(normal);
            _colors.Add(new Color(Mathf.Clamp01(color.r), Mathf.Clamp01(color.g), Mathf.Clamp01(color.b), kind));
        }

        /// <summary>Agrega un cuadrado que se ve de los dos lados.</summary>
        /// <param name="a">Primera esquina.</param>
        /// <param name="b">Segunda.</param>
        /// <param name="c">Tercera.</param>
        /// <param name="d">Cuarta.</param>
        /// <param name="normal">Hacia dónde mira.</param>
        /// <param name="color">Color.</param>
        /// <param name="kind">Tipo de material.</param>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color color, float kind)
        {
            int v = _vertices.Count;
            Point(a, normal, color, kind);
            Point(b, normal, color, kind);
            Point(c, normal, color, kind);
            Point(d, normal, color, kind);
            Join(v, v + 1, v + 2, v + 3);
        }

        /// <summary>Agrega una caja.</summary>
        /// <param name="centre">Centro (m).</param>
        /// <param name="size">Medidas (m).</param>
        /// <param name="sides">Color de los costados.</param>
        /// <param name="top">Color de arriba.</param>
        /// <param name="kind">Tipo de material.</param>
        public void Box(Vector3 centre, Vector3 size, Color sides, Color top, float kind)
        {
            Vector3 h = size * 0.5f;
            for (int face = 0; face < 5; face++) // la de abajo no se ve nunca
            {
                Vector3 n = face == 0 ? Vector3.up : face == 1 ? Vector3.back : face == 2 ? Vector3.forward : face == 3 ? Vector3.left : Vector3.right;
                Vector3 u = face == 0 ? Vector3.right : Vector3.Cross(Vector3.up, n), v = Vector3.Cross(u, n);
                Vector3 m = centre + Vector3.Scale(n, h), a = Vector3.Scale(u, h), b = Vector3.Scale(v, h);
                Quad(m - a - b, m - a + b, m + a + b, m + a - b, n, face == 0 ? top : sides, kind);
            }
        }

        /// <summary>Agrega una pieza torneada alrededor del eje vertical.</summary>
        /// <param name="profile">Contorno de abajo hacia arriba: radio en X y altura en Y (m).</param>
        /// <param name="colors">Color de cada punto del contorno.</param>
        /// <param name="sides">Lados.</param>
        /// <param name="flutes">Gajos marcados a lo largo (0 = lisa).</param>
        /// <param name="kind">Tipo de material.</param>
        public void Lathe(Vector2[] profile, Color[] colors, int sides, int flutes, float kind)
        {
            int first = _vertices.Count;
            for (int k = 0; k < profile.Length; k++)
            {
                Vector2 along = profile[Mathf.Min(k + 1, profile.Length - 1)] - profile[Mathf.Max(k - 1, 0)];
                Vector2 slope = new Vector2(along.y, -along.x).normalized;
                for (int i = 0; i <= sides; i++)
                {
                    float a = i * Mathf.PI * 2f / sides, x = Mathf.Cos(a), z = Mathf.Sin(a);
                    var normal = new Vector3(x * slope.x, slope.y, z * slope.x);
                    Point(new Vector3(x * profile[k].x, profile[k].y, z * profile[k].x), normal, kind == Shiny ? Polish(colors[k], normal, a, flutes) : colors[k], kind);
                }
            }

            for (int k = 0; k < profile.Length - 1; k++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int a = first + k * (sides + 1) + i, b = a + sides + 1;
                    Join(a, b, b + 1, a + 1);
                }
            }
        }

        /// <summary>El reflejo del cielo y del césped que da aspecto de metal: pintado en el color, porque el material no refleja nada.</summary>
        private static Color Polish(Color color, Vector3 normal, float angle, int flutes)
        {
            float sky = Mathf.SmoothStep(0.62f, 1.25f, normal.y * 0.5f + 0.5f), band = 0.5f + 0.5f * Mathf.Sin(angle * 2f + 0.7f), flute = flutes > 0 ? 0.86f + 0.14f * Mathf.Cos(angle * flutes) : 1f;
            float light = sky * Mathf.Lerp(0.8f, 1.35f, band * band) * flute;
            // Como en el oro de verdad, las sombras se ponen rojizas (no verdosas) y las luces se blanquean.
            return light < 1f ? new Color(color.r * Mathf.Pow(light, 0.7f), color.g * light, color.b * light * light) : Color.Lerp(color, Color.white, (light - 1f) * 0.8f);
        }

        /// <summary>Agrega un tubo gordo a lo largo de un camino en el plano XY, inflado por gajos que alternan dos colores.</summary>
        /// <param name="path">Camino (m).</param>
        /// <param name="radius">Radio (m).</param>
        /// <param name="bulge">Cuánto se infla cada gajo en el medio (m).</param>
        /// <param name="ribs">Gajos.</param>
        /// <param name="sides">Lados.</param>
        /// <param name="first">Un color.</param>
        /// <param name="second">El otro.</param>
        /// <param name="kind">Tipo de material.</param>
        public void Tube(Vector3[] path, float radius, float bulge, int ribs, int sides, Color first, Color second, float kind)
        {
            const int Rings = 5;
            float total = 0f;
            for (int i = 1; i < path.Length; i++)
            {
                total += (path[i] - path[i - 1]).magnitude;
            }

            for (int r = 0; r < ribs; r++)
            {
                int start = _vertices.Count;
                Color color = r % 2 == 0 ? first : second;
                for (int k = 0; k < Rings; k++)
                {
                    float t = k / (float)(Rings - 1), puff = Mathf.Sin(t * Mathf.PI);
                    Vector3 at = Along(path, (r + t) / ribs * total, out Vector3 way), out1 = new Vector3(way.y, -way.x, 0f);
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s * Mathf.PI * 2f / sides;
                        Vector3 normal = out1 * Mathf.Cos(a) + Vector3.forward * Mathf.Sin(a);
                        Color shown = kind == Shiny ? Polish(color, normal, a, 0) : color * Mathf.Lerp(0.8f, 1f, puff);
                        Point(at + normal * (radius + bulge * puff), (normal - way * (Mathf.Cos(t * Mathf.PI) * bulge * 2f)).normalized, shown, kind);
                    }
                }

                for (int k = 0; k < Rings - 1; k++)
                {
                    for (int s = 0; s < sides; s++)
                    {
                        int a = start + k * (sides + 1) + s, b = a + sides + 1;
                        Join(a, b, b + 1, a + 1);
                    }
                }
            }
        }

        private static Vector3 Along(Vector3[] path, float distance, out Vector3 way)
        {
            for (int i = 1; ; i++)
            {
                Vector3 step = path[i] - path[i - 1];
                float length = step.magnitude;
                if (distance <= length || i == path.Length - 1)
                {
                    way = step / length;
                    return path[i - 1] + way * Mathf.Min(distance, length);
                }

                distance -= length;
            }
        }

        private void Join(int a, int b, int c, int d)
        {
            _triangles.Add(a);
            _triangles.Add(b);
            _triangles.Add(c);
            _triangles.Add(a);
            _triangles.Add(c);
            _triangles.Add(d);
        }

        /// <summary>Pone lo armado en la escena, como hijo de otro objeto.</summary>
        /// <param name="parent">Padre.</param>
        /// <param name="name">Nombre.</param>
        /// <param name="ownedMeshes">Recibe la malla, para liberarla con el estadio.</param>
        /// <returns>El objeto.</returns>
        public Transform Place(Transform parent, string name, List<Mesh> ownedMeshes)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_vertices);
            mesh.SetNormals(_normals);
            mesh.SetColors(_colors);
            mesh.SetUVs(1, _vertices); // posición de reposo: de ahí saca la tela sus pliegues
            mesh.SetTriangles(_triangles, 0);
            var weights = new BoneWeight[_vertices.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i].weight0 = 1f;
            }

            mesh.boneWeights = weights; // el material de los jugadores se dibuja con huesos: acá es uno solo, el propio objeto
            mesh.bindposes = new[] { Matrix4x4.identity };
            mesh.RecalculateBounds();
            Bounds bounds = mesh.bounds;
            mesh.UploadMeshData(true);
            ownedMeshes.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SkinnedMeshRenderer>();
            renderer.sharedMesh = mesh;
            renderer.sharedMaterials = new[] { Materials.GetPlayer(Color.white) };
            renderer.bones = new[] { go.transform };
            renderer.rootBone = go.transform;
            renderer.localBounds = bounds;
            renderer.updateWhenOffscreen = false;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }
    }
}
