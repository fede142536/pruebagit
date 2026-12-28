using UnityEngine;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>La toma del VAR: el árbitro con la mano en el auricular y, al decidir, el gesto (D-334).</summary>
    public sealed partial class MatchView
    {
        private const int VarSides = 8; // lugares que se prueban alrededor del árbitro

        private bool _varOn, _varGiven;
        private float _varTime;
        private Vector2 _varSpot, _varEye;

        /// <summary>Se está viendo la revisión.</summary>
        public bool VarScene => _varOn;

        /// <summary>Una toma cerrada con el árbitro: tarjeta o VAR (sin nombres, flechas ni mapa).</summary>
        public bool RefereeScene => _cardOn || _varOn;

        /// <summary>Empieza la toma: el árbitro donde está, de frente a la cámara.</summary>
        /// <param name="s">Estado del partido.</param>
        public void BeginVar(MatchSnapshot s)
        {
            if (_officials == null)
            {
                return;
            }

            VarTuning t = ViewTuning.Current.Var;
            _varOn = true;
            _varGiven = false;
            _varTime = 0f;
            Vector2 at = _officials.RefereeAt;
            at.x = Mathf.Clamp(at.x, -_pitch.HalfLength + t.Inside, _pitch.HalfLength - t.Inside);
            at.y = Mathf.Clamp(at.y, -_pitch.HalfWidth + t.Inside, _pitch.HalfWidth - t.Inside);
            _varSpot = at;
            float best = float.MaxValue;
            for (int k = 0; k < VarSides; k++)
            {
                float angle = 2f * Mathf.PI * k / VarSides;
                Vector2 eye = at + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * t.Distance;
                float cost = 0f;
                for (int i = 0; i < _players.Length; i++)
                {
                    var p = new Vector2(s.PlayerX[i], s.PlayerY[i]);
                    cost += !s.SentOff[i] && Crosses(p, eye, at, t.Clear) ? 1f : 0f;
                }

                cost += Vector2.Dot((eye - at).normalized, at) * -t.Behind; // con la tribuna más cercana de fondo, no el otro lado vacío
                if (cost < best)
                {
                    best = cost;
                    _varEye = eye;
                }
            }

            ShowMarks(false);
            SnapCamera();
        }

        /// <summary>La decisión: el gesto.</summary>
        /// <param name="given">Se cobra; si no, se borra.</param>
        public void VarVerdict(bool given)
        {
            _varGiven = given;
            _varTime = VerdictFrom;
        }

        /// <summary>Termina la toma.</summary>
        public void EndVar()
        {
            if (!_varOn)
            {
                return;
            }

            _varOn = false;
            _officials?.EndGesture();
            ShowMarks(true);
            SnapCamera();
        }

        private const float VerdictFrom = 1000f; // el reloj del gesto final va aparte del de la espera

        private void AdvanceVar(float deltaTime)
        {
            if (!_varOn)
            {
                return;
            }

            _varTime += deltaTime;
            float time = _varTime >= VerdictFrom ? _varTime - VerdictFrom : _varTime;
            FigurePose pose = _varTime >= VerdictFrom ? _varGiven ? RefereePoses.Given(time) : RefereePoses.Wiped(time)
                : time < ViewTuning.Current.Var.ScreenSeconds ? RefereePoses.Screen(time) : RefereePoses.Listening(time);
            _officials.Gesture(_varSpot, Mathf.Atan2(_varEye.y - _varSpot.y, _varEye.x - _varSpot.x) * Mathf.Rad2Deg, pose);
        }

        private void VarCamera(out Vector3 position, out Vector3 lookAt)
        {
            VarTuning t = ViewTuning.Current.Var;
            float time = _varTime >= VerdictFrom ? _varTime - VerdictFrom : _varTime;
            position = ToUnity(_varEye.x, _varEye.y, t.Height);
            lookAt = ToUnity(_varSpot.x, _varSpot.y, t.Look);
            float height = position.y;
            position = Vector3.Lerp(position, lookAt, Mathf.Clamp01(time * t.PushRate));
            position.y = height;
            _camPosition = position;
            _camLook = lookAt;
            _camReady = true;
        }

        /// <summary>El que quedó entre la cámara y el árbitro no se dibuja en la toma del VAR.</summary>
        private bool HidesTheReferee(float x, float y) => _varOn && Crosses(new Vector2(x, y), _varEye, _varSpot, ViewTuning.Current.Var.Clear);

        /// <summary>Manchones de tierra: más y más marcados cuanto peor está el césped (D-335). Una sola malla y un material.</summary>
        private void BuildWornPatches(float halfL, float halfW)
        {
            PitchTuning t = ViewTuning.Current.Pitch;
            float wear = Mathf.Clamp01((_look.Wear - t.PatchesFrom) / (1f - t.PatchesFrom));
            Material material = wear > 0f ? Materials.CreateStain(t.Bare, wear * t.PatchAlpha) : null;
            if (material == null)
            {
                return;
            }

            int count = Mathf.RoundToInt(Mathf.Lerp(t.PatchesMin, t.PatchesMax, wear));
            var rng = new Football.Core.Common.SeededRandom((ulong)t.Seed);
            var vertices = new System.Collections.Generic.List<Vector3>(count * 4);
            var uvs = new System.Collections.Generic.List<Vector2>(count * 4);
            var colors = new System.Collections.Generic.List<Color>(count * 4);
            var triangles = new System.Collections.Generic.List<int>(count * 6);
            for (int i = 0; i < count; i++)
            {
                // Donde más se pisa: la mitad en las áreas, un tercio en el medio y el resto por las bandas.
                float kind = rng.NextFloat(), end = rng.NextFloat() < 0.5f ? -1f : 1f, u = rng.NextFloat() * 2f - 1f, v = rng.NextFloat() * 2f - 1f;
                float x = kind < 0.5f ? end * (halfL - 9f + 8f * u) : kind < 0.82f ? 14f * u : u * halfL * 0.85f;
                float z = kind < 0.5f ? 13f * v : kind < 0.82f ? 17f * v : end * (halfW - 4f + 3f * v);
                float a = t.PatchSize * (0.6f + 1.1f * rng.NextFloat()), b = a * (0.45f + 0.4f * rng.NextFloat()), turn = rng.NextFloat() * Mathf.PI;
                var along = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * a;
                var across = new Vector3(-Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * b;
                var at = new Vector3(x, PatchHeight, z);
                int first = vertices.Count;
                vertices.Add(at - along - across);
                vertices.Add(at - along + across);
                vertices.Add(at + along + across);
                vertices.Add(at + along - across);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
                var tone = new Color(1f, 1f, 1f, 0.55f + 0.45f * rng.NextFloat());
                for (int k = 0; k < 4; k++)
                {
                    colors.Add(tone);
                }

                triangles.AddRange(new[] { first, first + 1, first + 2, first, first + 2, first + 3 });
            }

            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(colors);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject("Peladas");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private const float PatchHeight = 0.024f;
    }
}
