using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Lluvia de papelitos del recibimiento: caen sin parar dentro de una franja, chicos y muchos, en los colores del club. Una malla por color y nada de memoria por cuadro.
    /// Los que pasarían pegados a la cámara no se dibujan: de tan cerca se verían como sábanas.
    /// </summary>
    public sealed class PaperRain
    {
        private const float Fall = 1.55f, FallSpread = 0.9f, Sway = 0.4f, SwayRate = 2.1f, SpinRate = 5f, FadeSeconds = 0.8f, Unit = 1f / 1023f;
        private readonly Mesh[] _meshes;
        private readonly GameObject[] _objects;
        private readonly List<Vector3> _vertices;
        private readonly int _perColor;
        private readonly float _size, _clear;
        private Vector3 _centre, _half;
        private float _time, _share;
        private bool _on;
        private Vector3 _cannonLeft, _cannonRight;
        private float _burst, _burstSeconds;

        /// <summary>Prepara las mallas (apagadas).</summary>
        /// <param name="parent">Padre en la escena.</param>
        /// <param name="colors">Colores.</param>
        /// <param name="pieces">Papelitos en total.</param>
        /// <param name="size">Lado de cada papelito (m).</param>
        /// <param name="clear">Distancia a la cámara a la que dejan de dibujarse (m).</param>
        /// <param name="ownedMeshes">Recibe las mallas para destruirlas con el estadio.</param>
        public PaperRain(Transform parent, Color[] colors, int pieces, float size, float clear, List<Mesh> ownedMeshes)
        {
            _perColor = Mathf.Max(1, pieces / colors.Length);
            _size = size;
            _clear = clear * clear;
            _meshes = new Mesh[colors.Length];
            _objects = new GameObject[colors.Length];
            _vertices = new List<Vector3>(_perColor * 4);
            var triangles = new int[_perColor * 6];
            for (int i = 0; i < _perColor; i++)
            {
                int v = i * 4, t = i * 6;
                triangles[t] = triangles[t + 3] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                for (int k = 0; k < 4; k++)
                {
                    _vertices.Add(Vector3.zero);
                }
            }

            for (int c = 0; c < colors.Length; c++)
            {
                var mesh = new Mesh { name = "LluviaDePapelitos" };
                mesh.MarkDynamic();
                mesh.SetVertices(_vertices);
                mesh.SetTriangles(triangles, 0);
                mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
                ownedMeshes.Add(mesh);
                var go = new GameObject("LluviaDePapelitos");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Materials.Get(colors[c]);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                go.SetActive(false);
                _meshes[c] = mesh;
                _objects[c] = go;
            }
        }

        /// <summary>Empieza a caer (o cambia de lugar con un corte de cámara: ya está cayendo desde hace rato).</summary>
        /// <param name="centre">Centro de la franja, a la altura del piso.</param>
        /// <param name="half">Mitad de la franja a lo largo y a lo ancho; en Y, la altura desde la que caen (m).</param>
        public void Place(Vector3 centre, Vector3 half)
        {
            _centre = centre;
            _half = half;
            _share = 1f;
            _on = true;
            for (int c = 0; c < _objects.Length; c++)
            {
                _objects[c].SetActive(true);
            }
        }

        /// <summary>Salen disparados de dos cañones y, desde arriba, caen como siempre.</summary>
        /// <param name="left">Boca de un cañón.</param>
        /// <param name="right">Boca del otro.</param>
        /// <param name="seconds">Lo que tardan en llegar arriba (s).</param>
        public void Burst(Vector3 left, Vector3 right, float seconds)
        {
            _cannonLeft = left;
            _cannonRight = right;
            _burst = _burstSeconds = seconds;
        }

        /// <summary>Deja de caer: los que quedan se terminan enseguida.</summary>
        public void Stop() => _on = false;

        /// <summary>Anima un fotograma.</summary>
        /// <param name="deltaTime">Segundos.</param>
        /// <param name="camera">Dónde está la cámara.</param>
        public void Update(float deltaTime, Vector3 camera)
        {
            if (_share <= 0f)
            {
                return;
            }

            _time += deltaTime;
            _burst = Mathf.Max(0f, _burst - deltaTime);
            _share = Mathf.MoveTowards(_share, _on ? 1f : 0f, deltaTime / FadeSeconds);
            for (int c = 0; c < _meshes.Length; c++)
            {
                if (_share <= 0f)
                {
                    _objects[c].SetActive(false);
                    continue;
                }

                Fill(c, camera);
                _meshes[c].SetVertices(_vertices);
            }
        }

        private void Fill(int color, Vector3 camera)
        {
            float size = _size * 0.5f * _share, fly = _burst > 0f ? _burst / _burstSeconds : 0f;
            fly *= fly * fly; // salen rápido y se van frenando
            for (int i = 0; i < _perColor; i++)
            {
                uint h = FanShapes.Mix(color * 7919 + i * 31 + 5);
                float across = (h & 1023u) * Unit * 2f - 1f, along = ((h >> 10) & 1023u) * Unit * 2f - 1f, start = ((h >> 20) & 1023u) * Unit;
                float drop = Mathf.Repeat(start * _half.y + _time * (Fall + FallSpread * start), _half.y), turn = _time * (SpinRate + 2f * along) + i;
                float swing = Mathf.Sin(_time * SwayRate + i) * Sway, sin = Mathf.Sin(turn), cos = Mathf.Cos(turn);
                var p = new Vector3(_centre.x + across * _half.x + swing, _centre.y + _half.y - drop, _centre.z + along * _half.z + swing * 0.6f);
                if (fly > 0f)
                {
                    p = Vector3.Lerp(p, across < 0f ? _cannonLeft : _cannonRight, fly);
                }

                float s = (p - camera).sqrMagnitude < _clear ? 0f : size;
                Vector3 a = new Vector3(cos * s, sin * 0.7f * s, sin * s), b = new Vector3(-sin * s, 0.45f * s, cos * s);
                int v = i * 4;
                _vertices[v] = p - a - b;
                _vertices[v + 1] = p - a + b;
                _vertices[v + 2] = p + a + b;
                _vertices[v + 3] = p + a - b;
            }
        }
    }
}
