using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// La red de un arco: fondo, costados y techo en una sola malla de hilos que se deforma donde pega la pelota, vuelve con un rebote y ondula
    /// (D-287). Cuelga de los palos y del travesaño; lo demás es soga, esquinas incluidas: por eso una pelota al ángulo también se lleva la red
    /// puesta. La pelota manda: el hilo llega siempre hasta donde está ella, así que no la atraviesa. Quieta no cuesta nada: la malla solo se
    /// recalcula mientras se mueve. Sin basura por fotograma.
    /// </summary>
    public sealed class GoalNet
    {
        private const int Back = 0, Left = 1, Right = 2, Roof = 3, Panels = 4;
        private const float SpringStep = 1f / 120f;

        private readonly Mesh _mesh;
        private readonly Vector3[] _rest, _moved;
        private readonly float[] _free;       // cuánto se puede mover cada vértice: nada en los caños de la boca, todo lejos de ellos
        private readonly Vector3[] _outward = new Vector3[Panels];
        private readonly Vector3[] _contact = new Vector3[Panels], _impact = new Vector3[Panels];
        private readonly float[] _give = new float[Panels], _speed = new float[Panels], _wave = new float[Panels], _age = new float[Panels], _lastPush = new float[Panels];
        private readonly float _depth, _half, _height, _end;
        private readonly Vector3 _origin;
        private bool _moving, _inside;

        /// <summary>Arma la red en su lugar, quieta.</summary>
        /// <param name="parent">Padre en la escena.</param>
        /// <param name="line">Centro de la línea de gol, en el piso.</param>
        /// <param name="end">Extremo de la cancha (+1 o −1 en X).</param>
        /// <param name="halfWidth">Mitad de la distancia entre los palos (m).</param>
        /// <param name="height">Altura del travesaño (m).</param>
        /// <param name="depth">De la línea al fondo (m).</param>
        /// <param name="color">Color de los hilos.</param>
        /// <param name="ownedMeshes">Recibe la malla para destruirla con el estadio.</param>
        public GoalNet(Transform parent, Vector3 line, float end, float halfWidth, float height, float depth, Color color, List<Mesh> ownedMeshes)
        {
            _origin = line;
            _end = end;
            _half = halfWidth;
            _height = height;
            _depth = depth;
            _outward[Back] = new Vector3(end, 0f, 0f);
            _outward[Left] = new Vector3(0f, 0f, -1f);
            _outward[Right] = new Vector3(0f, 0f, 1f);
            _outward[Roof] = new Vector3(0f, 1f, 0f);

            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var triangles = new List<int>();
            var free = new List<float>();
            Vector3 along = new Vector3(end, 0f, 0f), up = Vector3.up, across = new Vector3(0f, 0f, 1f);
            Panel(Back, along * depth - across * halfWidth, across, halfWidth * 2f, up, height);
            Panel(Left, -across * halfWidth, along, depth, up, height);
            Panel(Right, across * halfWidth, along, depth, up, height);
            Panel(Roof, up * height - across * halfWidth, across, halfWidth * 2f, along, depth);

            _rest = vertices.ToArray();
            _moved = vertices.ToArray();
            _free = free.ToArray();
            _mesh = new Mesh { name = "Red" };
            _mesh.MarkDynamic();
            _mesh.SetVertices(vertices);
            _mesh.SetNormals(normals);
            _mesh.SetTriangles(triangles, 0);
            _mesh.bounds = new Bounds(new Vector3(end * depth * 0.5f, height * 0.5f, 0f), new Vector3(depth, height, halfWidth * 2f) + Vector3.one * 2f);
            ownedMeshes.Add(_mesh);
            var go = new GameObject("Red");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = line;
            go.AddComponent<MeshFilter>().sharedMesh = _mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Get(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            void Panel(int panel, Vector3 corner, Vector3 u, float width, Vector3 v, float tall)
            {
                NetTuning t = ViewTuning.Current.Net;
                int columns = Mathf.Max(1, Mathf.RoundToInt(width / t.Cell)), rows = Mathf.Max(1, Mathf.RoundToInt(tall / t.Cell));
                for (int i = 0; i <= columns; i++)
                {
                    Thread(corner + u * (width * i / columns), v, tall, u, rows, i == 0 || i == columns ? t.Border : t.Thread);
                }

                for (int i = 0; i <= rows; i++)
                {
                    Thread(corner + v * (tall * i / rows), u, width, v, columns, i == 0 || i == rows ? t.Border : t.Thread);
                }

                // Cada hilo se dobla en los cruces, así los nudos contiguos se mueven juntos.
                void Thread(Vector3 start, Vector3 direction, float length, Vector3 wide, int cells, float thickness)
                {
                    int bends = cells;
                    Vector3 thick = wide * (thickness * 0.5f);
                    for (int face = -1; face <= 1; face += 2)
                    {
                        Vector3 normal = _outward[panel] * face;
                        bool turned = Vector3.Dot(Vector3.Cross(direction, wide), normal) < 0f;
                        int first = vertices.Count;
                        for (int k = 0; k <= bends; k++)
                        {
                            Vector3 at = start + direction * (length * k / bends);
                            float loose = Mathf.Clamp01(end * at.x / t.EdgeWidth);
                            for (int s = -1; s <= 1; s += 2)
                            {
                                vertices.Add(at + thick * s);
                                normals.Add(normal);
                                free.Add(loose);
                            }

                            if (k == 0)
                            {
                                continue;
                            }

                            int n = first + 2 * k;
                            triangles.Add(n - 2);
                            triangles.Add(turned ? n - 1 : n);
                            triangles.Add(turned ? n : n - 1);
                            triangles.Add(n - 1);
                            triangles.Add(turned ? n + 1 : n);
                            triangles.Add(turned ? n : n + 1);
                        }
                    }
                }
            }
        }

        /// <summary>Tiembla entera (la pelota dio en el palo o en el travesaño).</summary>
        public void Tremble(float y, float z)
        {
            for (int p = 0; p < Panels; p++)
            {
                _impact[p] = new Vector3(0f, Mathf.Clamp(y, 0f, _height), Mathf.Clamp(z, -_half, _half));
                _wave[p] = Mathf.Max(_wave[p], ViewTuning.Current.Net.TremblePush);
                _age[p] = 0f;
            }

            _moving = true;
        }

        /// <summary>Anima un fotograma: si la pelota toca alguna cara la estira hasta donde está; si no, la red vuelve sola.</summary>
        /// <param name="ball">Centro de la pelota.</param>
        /// <param name="radius">Radio con el que se dibuja (m).</param>
        /// <param name="inside">La pelota está adentro del arco.</param>
        /// <param name="deltaTime">Segundos.</param>
        public void Update(Vector3 ball, float radius, bool inside, float deltaTime)
        {
            Vector3 at = ball - _origin;
            float depth = _end * at.x;
            bool near = depth > -radius && depth < _depth + 2f && Mathf.Abs(at.z) < _half + 1f && at.y < _height + 1f;
            _inside = near && (inside && depth >= 0f || _inside && depth > 0f);
            deltaTime = Mathf.Clamp(deltaTime, 0f, 0.1f);
            if (!near && !_moving)
            {
                return;
            }

            NetTuning t = ViewTuning.Current.Net;
            bool still = true;
            for (int p = 0; p < Panels; p++)
            {
                float push = near ? Push(p, at, depth, radius) : 0f;
                float before = _give[p];
                float force = Mathf.Abs(push);
                bool newContact = force > t.Still && Mathf.Abs(_lastPush[p]) <= t.Still;
                bool harderImpact = force * t.WaveShare > _wave[p] * 1.25f && force > Mathf.Abs(_lastPush[p]) + t.Slack;
                if (newContact || harderImpact)
                {
                    _impact[p] = at;
                    _wave[p] = Mathf.Max(_wave[p], force * t.WaveShare);
                    _age[p] = 0f;
                }

                int steps = Mathf.Max(1, Mathf.CeilToInt(deltaTime / SpringStep));
                float dt = deltaTime / steps;
                for (int i = 0; i < steps; i++)
                {
                    _speed[p] += (-t.Spring * _give[p] - t.Damping * _speed[p]) * dt;
                    _give[p] += _speed[p] * dt;
                }

                if (force > 0f && (push > 0f ? _give[p] < push : _give[p] > push))
                {
                    _give[p] = push;
                    _speed[p] = deltaTime > 0f
                        ? Mathf.Clamp((push - before) / deltaTime, -3f, 3f) * 0.35f
                        : 0f;
                }

                if (force > 0f) _contact[p] = at;
                _lastPush[p] = push;
                _age[p] += deltaTime;
                _wave[p] *= Mathf.Exp(-t.WaveDecay * deltaTime);
                bool rests = force <= t.Still && Mathf.Abs(_give[p]) < t.Still && Mathf.Abs(_speed[p]) < t.Still * 4f && _wave[p] < t.Still;
                if (rests)
                {
                    _give[p] = _speed[p] = _wave[p] = 0f;
                }

                still &= rests;
            }

            if (still && !_moving)
            {
                return;
            }

            _moving = !still;
            Bend(t);
            _mesh.SetVertices(_moved);
        }

        /// <summary>Cuánto empuja la pelota una cara: positivo hacia afuera, negativo hacia adentro (un tiro que se va y pega del otro lado).</summary>
        private float Push(int panel, Vector3 at, float depth, float radius)
        {
            float side = panel == Left ? -at.z : at.z, wall = panel == Back ? _depth : panel == Roof ? _height : _half;
            float coordinate = panel == Back ? depth : panel == Roof ? at.y : side;
            if (_inside)
            {
                return Mathf.Max(0f, coordinate + radius - wall);
            }

            bool beside = depth > 0f && (panel == Back || depth <= _depth + radius);
            beside &= panel == Roof || at.y < _height;
            beside &= panel == Left || panel == Right || Mathf.Abs(at.z) < _half;
            float into = wall + radius - coordinate;
            return beside && into > 0f && into <= radius * 2.2f ? -into : 0f;
        }

        /// <summary>
        /// Mueve cada nudo según las caras que están cediendo. El tirón de una cara se reparte por toda la red (entero en esa cara y cada vez menos
        /// hasta la de enfrente), así los paños siguen unidos en las esquinas.
        /// </summary>
        private void Bend(NetTuning t)
        {
            System.Array.Copy(_rest, _moved, _rest.Length);
            for (int p = 0; p < Panels; p++)
            {
                float give = _give[p], wave = _wave[p], phase = _age[p] * t.WaveSpeed;
                if (give == 0f && wave == 0f)
                {
                    continue;
                }

                Vector3 outward = _outward[p], contact = _contact[p], impact = _impact[p];
                float width = p == Back ? _depth : p == Roof ? _height : _half * 2f, middle = p == Left || p == Right ? 0.5f : 0f;
                for (int i = 0; i < _rest.Length; i++)
                {
                    if (_free[i] == 0f)
                    {
                        continue;
                    }

                    Vector3 rest = _rest[i];
                    float share = _free[i] * (Vector3.Dot(rest, outward) / width + middle);
                    Vector3 away = rest - contact;
                    away -= outward * Vector3.Dot(away, outward);
                    float distance = away.magnitude, past = Mathf.Max(0f, distance - t.TipRadius) / t.Spread;
                    Vector3 fromImpact = rest - impact;
                    fromImpact -= outward * Vector3.Dot(fromImpact, outward);
                    float travel = fromImpact.magnitude;
                    float localPhase = phase - travel * t.WaveLength;
                    float ripple = wave * Mathf.Sin(Mathf.Max(0f, localPhase)) * Mathf.Clamp01(localPhase) / (1f + travel);
                    float move = give / (1f + past * past) + ripple;
                    _moved[i] += outward * (move * share);
                }
            }
        }
    }
}
