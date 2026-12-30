using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Humo de los colores del club, bengalas y destellos de cámaras en las tribunas mientras se festeja un gol del local. Todo es una sola malla de cuadrados
    /// que miran a la cámara, con la textura del resplandor (una llamada de dibujo), y se apaga al terminar. Movimiento determinista y sin reservar memoria.
    /// </summary>
    public sealed class CrowdEffects
    {
        private const int PuffsPerPlume = 9;
        private const float PuffLife = 4.2f, PlumeSeconds = 5.5f, PuffStart = 1.6f, PuffEnd = 7.5f, PuffRise = 1.5f, PuffDrift = 1f, PuffAlpha = 0.95f, PuffLight = 0.18f, StandLight = 0.07f;
        private const float FlareHeight = 1.7f, FlareCore = 0.45f, FlareHalo = 3.6f, FlareLight = 0.8f, FlashSize = 1.1f, FlashSeconds = 0.09f, FlashSpan = 0.28f;
        private static readonly Color FlareRed = new Color(1f, 0.28f, 0.16f), White = Color.white;

        private readonly int _plumes, _flares, _flashes;
        private readonly Mesh _mesh;
        private readonly GameObject _object;
        private readonly List<Vector3> _vertices;
        private readonly List<Color> _colors;
        private readonly Vector3[] _plumeAt, _flareAt;
        private readonly Color[] _plumeColor;
        private readonly System.Func<uint, Vector3> _seat;
        private float _time, _length, _strength;
        private const uint EntranceSeed = 90210u;
        private const float NearSize = 0.62f, NearHead = 3.5f, FlareAside = 1.4f; // junto a la manga el humo es más chico, y al cortar a la cancha ya venía saliendo

        private float _emit = PlumeSeconds, _scale = 1f;
        private int _nearPlumes;
        private bool _on, _quietStands;
        private uint _seed;

        /// <summary>Prepara la malla (apagada).</summary>
        /// <param name="parent">Padre en la escena.</param>
        /// <param name="ownedMeshes">Recibe la malla para destruirla con el estadio.</param>
        /// <param name="plumes">Columnas de humo (cuestan relleno: pocas en los celulares).</param>
        /// <param name="flares">Bengalas.</param>
        /// <param name="flashes">Destellos de cámaras a la vez.</param>
        /// <param name="seat">Lugar de una tribuna a partir de un número al azar (hash).</param>
        public CrowdEffects(Transform parent, List<Mesh> ownedMeshes, int plumes, int flares, int flashes, System.Func<uint, Vector3> seat)
        {
            Material material = Materials.GetGlow();
            if (material == null)
            {
                return;
            }

            _plumes = plumes;
            _flares = flares;
            _flashes = flashes;
            _seat = seat;
            _plumeAt = new Vector3[plumes];
            _plumeColor = new Color[plumes];
            _flareAt = new Vector3[flares];
            int quads = plumes * PuffsPerPlume + flares * 2 + flashes;
            _vertices = new List<Vector3>(quads * 4);
            _colors = new List<Color>(quads * 4);
            var uv = new List<Vector2>(quads * 4);
            var triangles = new int[quads * 6];
            for (int i = 0; i < quads; i++)
            {
                uv.Add(new Vector2(0f, 0f));
                uv.Add(new Vector2(0f, 1f));
                uv.Add(new Vector2(1f, 1f));
                uv.Add(new Vector2(1f, 0f));
                int v = i * 4, t = i * 6;
                triangles[t] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = v + 2;
                triangles[t + 3] = v;
                triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
                for (int k = 0; k < 4; k++)
                {
                    _vertices.Add(Vector3.zero);
                    _colors.Add(Color.clear);
                }
            }

            _mesh = new Mesh { name = "Humo" };
            _mesh.MarkDynamic();
            _mesh.SetVertices(_vertices);
            _mesh.SetUVs(0, uv);
            _mesh.SetColors(_colors);
            _mesh.SetTriangles(triangles, 0);
            _mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 400f);
            ownedMeshes.Add(_mesh);
            _object = new GameObject("Humo");
            _object.transform.SetParent(parent, false);
            _object.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = _object.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            _object.SetActive(false);
        }

        /// <summary>Enciende humo, bengalas y destellos.</summary>
        /// <param name="first">Color principal del club.</param>
        /// <param name="second">Color secundario.</param>
        /// <param name="seconds">Duración (s).</param>
        /// <param name="strength">Intensidad de 0 a 1.</param>
        /// <param name="seed">Número del festejo: cambia los lugares.</param>
        /// <param name="near">Primera columna de humo y primera bengala: cerca de donde se festeja.</param>
        public void Begin(Color first, Color second, float seconds, float strength, uint seed, Vector3 near)
        {
            if (_object == null)
            {
                return;
            }

            _seed = seed;
            _emit = PlumeSeconds;
            _nearPlumes = 0;
            _scale = 1f;
            _quietStands = false;
            for (int i = 0; i < _plumes; i++)
            {
                _plumeAt[i] = i == 0 ? near : _seat(FanHash(seed + (uint)i * 31u));
                _plumeColor[i] = i % 2 == 0 ? second : first;
            }

            for (int i = 0; i < _flares; i++)
            {
                _flareAt[i] = (i == 0 ? near + new Vector3(0f, 0f, 3f) : _seat(FanHash(seed + 1000u + (uint)i * 17u))) + Vector3.up * FlareHeight;
            }

            _time = 0f;
            _length = seconds;
            _strength = strength;
            _on = true;
            _object.SetActive(true);
        }

        /// <summary>Humo solo en las tribunas durante toda la tanda (los clásicos).</summary>
        /// <param name="first">Color principal del club.</param>
        /// <param name="second">Color secundario.</param>
        /// <param name="seconds">Duración (s).</param>
        /// <param name="strength">Intensidad de 0 a 1.</param>
        /// <param name="seed">Número de la tanda: cambia los lugares.</param>
        /// <param name="scale">Tamaño de las columnas respecto de las del festejo de gol.</param>
        public void BeginStands(Color first, Color second, float seconds, float strength, uint seed, float scale)
        {
            if (_object == null || _plumes == 0)
            {
                return;
            }

            Begin(first, second, seconds, strength, seed, _seat(FanHash(seed)));
            _emit = seconds;
            _scale = scale;
        }

        /// <summary>Recibimiento: dos columnas de humo a los lados de la manga, y el resto del humo, las bengalas y los destellos en las tribunas, durante toda la salida.</summary>
        /// <param name="first">Color principal del club.</param>
        /// <param name="second">Color secundario.</param>
        /// <param name="seconds">Duración (s).</param>
        /// <param name="strength">Intensidad de 0 a 1.</param>
        /// <param name="left">Columna de un lado de la manga.</param>
        /// <param name="right">Columna del otro lado.</param>
        public void BeginEntrance(Color first, Color second, float seconds, float strength, Vector3 left, Vector3 right)
        {
            if (_object == null)
            {
                return;
            }

            Begin(first, second, seconds, strength, EntranceSeed, left);
            _emit = seconds;
            _nearPlumes = Mathf.Min(2, _plumes);
            if (_plumes > 1)
            {
                _plumeAt[1] = right;
            }

            if (_flares > 1)
            {
                _flareAt[0] = left + new Vector3(FlareAside, FlareHeight, 0f);
                _flareAt[1] = right + new Vector3(-FlareAside, FlareHeight, 0f);
            }
        }

        /// <summary>Premiación: humo y bengalas a los lados del podio. Si festeja el visitante, en las tribunas (que son del local) no se prende nada.</summary>
        /// <param name="first">Color principal del campeón.</param>
        /// <param name="second">Color secundario.</param>
        /// <param name="seconds">Duración (s).</param>
        /// <param name="strength">Intensidad de 0 a 1.</param>
        /// <param name="left">Columna de un lado del podio.</param>
        /// <param name="right">Columna del otro lado.</param>
        /// <param name="stands">La gente también festeja.</param>
        public void BeginPodium(Color first, Color second, float seconds, float strength, Vector3 left, Vector3 right, bool stands)
        {
            if (_object == null)
            {
                return;
            }

            BeginEntrance(first, second, seconds, strength, left, right);
            if (stands)
            {
                return;
            }

            _nearPlumes = _plumes;
            for (int i = 2; i < _plumes; i++)
            {
                _plumeAt[i] = (i % 2 == 0 ? left : right) + new Vector3((i % 2 == 0 ? -1f : 1f) * PodiumSpread * (i / 2), 0f, PodiumSpread * 0.5f);
            }

            for (int i = 2; i < _flares; i++)
            {
                _flareAt[i] = (i % 2 == 0 ? left : right) + new Vector3((i % 2 == 0 ? -1f : 1f) * PodiumSpread * (i / 2), FlareHeight, 0f);
            }

            _quietStands = true;
        }

        private const float PodiumSpread = 2.2f;

        /// <summary>Apaga todo (por ejemplo, al sacar del medio).</summary>
        public void Stop()
        {
            _on = false;
            if (_object != null)
            {
                _object.SetActive(false);
            }
        }

        /// <summary>Anima un fotograma.</summary>
        /// <param name="deltaTime">Segundos.</param>
        /// <param name="camera">Cámara a la que miran los cuadrados.</param>
        public void Update(float deltaTime, Transform camera)
        {
            if (!_on)
            {
                return;
            }

            _time += deltaTime;
            if (_time > _length)
            {
                Stop();
                return;
            }

            Vector3 right = camera.right, up = camera.up;
            float fade = Mathf.Clamp01((_length - _time) / 1f) * _strength;
            int q = 0;
            for (int i = 0; i < _plumes; i++)
            {
                float clock = _nearPlumes > 0 ? _time + NearHead : _time, size = i < _nearPlumes ? NearSize : _scale, spread = Mathf.Sqrt(_scale), light = PuffLight + StandLight * (_scale - 1f);
                for (int k = 0; k < PuffsPerPlume; k++)
                {
                    // Cada bocanada nace, sube, se agranda y se deshace; al morir vuelve a nacer mientras dure la columna.
                    float cycle = (clock - k * PuffLife / PuffsPerPlume) / PuffLife, age = cycle - Mathf.Floor(cycle);
                    float born = _time - age * PuffLife;
                    float show = cycle < 0f || born > _emit ? 0f : Mathf.Clamp01(age * 6f) * (1f - age);
                    float sway = k * 2.4f + i * 1.7f;
                    Vector3 at = _plumeAt[i] + new Vector3(Mathf.Sin(sway) * PuffDrift * (0.4f + age * 2f) * spread, 1.2f + age * PuffLife * PuffRise * spread, Mathf.Cos(sway * 1.3f) * PuffDrift * (0.4f + age * 2.6f) * spread);
                    Color c = Color.Lerp(_plumeColor[i], White, light + 0.08f * (k % 3));
                    c.a = PuffAlpha * show * fade;
                    Quad(ref q, at, right, up, Mathf.Lerp(PuffStart, PuffEnd, Mathf.Sqrt(age)) * size, c);
                }
            }

            for (int i = 0; i < _flares; i++)
            {
                float flicker = 0.75f + 0.25f * Mathf.Sin(_time * 31f + i * 2.1f) * Mathf.Sin(_time * 17f + i);
                Color halo = FlareRed, core = new Color(1f, 0.92f, 0.8f);
                halo.a = FlareLight * flicker * fade;
                core.a = flicker * fade;
                Quad(ref q, _flareAt[i], right, up, FlareHalo * (0.85f + 0.15f * flicker), halo);
                Quad(ref q, _flareAt[i], right, up, FlareCore, core);
            }

            for (int i = 0; i < _flashes; i++)
            {
                float turn = _time / FlashSpan + i * 0.37f;
                int beat = (int)turn;
                Color c = White;
                c.a = (turn - beat) * FlashSpan < FlashSeconds && !_quietStands ? fade : 0f;
                Vector3 at = c.a > 0f ? _seat(FanHash(_seed + (uint)(beat * 7919 + i * 131))) + Vector3.up : _flareAt.Length > 0 ? _flareAt[0] : Vector3.zero;
                Quad(ref q, at, right, up, FlashSize, c);
            }

            _mesh.SetVertices(_vertices);
            _mesh.SetColors(_colors);
        }

        private static uint FanHash(uint seed) => FanShapes.Mix((int)(seed & 0x7fffffff));

        private void Quad(ref int index, Vector3 center, Vector3 right, Vector3 up, float size, Color color)
        {
            int v = index++ * 4;
            Vector3 r = right * (size * 0.5f), u = up * (size * 0.5f);
            _vertices[v] = center - r - u;
            _vertices[v + 1] = center - r + u;
            _vertices[v + 2] = center + r + u;
            _vertices[v + 3] = center + r - u;
            for (int k = 0; k < 4; k++)
            {
                _colors[v + k] = color;
            }
        }
    }
}
