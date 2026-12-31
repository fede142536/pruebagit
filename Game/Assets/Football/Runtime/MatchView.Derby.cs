using System.Collections.Generic;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// La fiesta de un clásico (D-363): papelitos tirados en el césped y otros que llueven al empezar cada tiempo, humo con los colores del local en las tribunas
    /// y más banderas y trapos. Lo tirado es una malla quieta: no cuesta nada por cuadro.
    /// </summary>
    public sealed partial class MatchView
    {
        private const uint LitterSalt = 0x51f3u, DerbySeed = 4242u;
        private const float LitterLift = 0.012f, LitterGoalShare = 0.45f, LitterSideShare = 0.3f, LitterGoalDeep = 20f, LitterSideDeep = 7f;
        private CrowdEffects _derbySmoke;
        private PaperRain _derbyPapers;
        private float _smokeClock, _paperClock;
        private uint _smokeTurn;

        private static DerbyTuning DerbyParty => ViewTuning.Current.Derby;

        /// <summary>Prepara la fiesta, si es un clásico.</summary>
        private void BuildDerby()
        {
            if (_europeanCrowd || !_look.Derby || _pitch.Config.Walls)
            {
                return;
            }

            DerbyTuning t = DerbyParty;
            KitColors club = HostKit;
            var colors = new[] { Color.white, club.Shirt, club.Secondary };
            int pieces = ByQuality(t.Litter) / colors.Length;
            for (int i = 0; i < colors.Length; i++)
            {
                Litter(colors[i], pieces, (uint)i * 100003u);
            }

            _derbyPapers = new PaperRain(_root.transform, colors, ByQuality(t.Papers), t.PaperSize, t.PaperClear, _meshes);
            int steps = Mathf.Min(_rows.Far, Mathf.Min(_rows.Left, _rows.Right));
            _derbySmoke = new CrowdEffects(_root.transform, _meshes, ByQuality(t.Plumes), 0, 0, hash => SeatFor(hash, steps));
        }

        // Papelitos en el piso: más cerca de los arcos (donde los tira la popular) y de los costados que en el medio.
        private void Litter(Color color, int pieces, uint salt)
        {
            float halfL = _pitch.HalfLength + GrassMargin, halfW = _pitch.HalfWidth + GrassMargin, half = DerbyParty.LitterSize * 0.5f;
            var vertices = new List<Vector3>(pieces * 4);
            var triangles = new int[pieces * 6];
            for (int i = 0; i < pieces; i++)
            {
                uint h = FanShapes.Mix((int)(LitterSalt + salt + (uint)i * 31u)), k = FanShapes.Mix((int)(h & 0x7fffffff));
                float where = (h & 1023u) / 1023f, across = ((h >> 10) & 1023u) / 1023f * 2f - 1f, deep = ((h >> 20) & 1023u) / 1023f, turn = (k & 1023u) / 1023f * Mathf.PI, side = (k & 1024u) == 0u ? -1f : 1f;
                Vector2 at = where < LitterGoalShare ? new Vector2(side * (halfL - deep * deep * LitterGoalDeep), across * halfW)
                    : where < LitterGoalShare + LitterSideShare ? new Vector2(across * halfL, side * (halfW - deep * deep * LitterSideDeep))
                    : new Vector2(across * halfL, side * deep * halfW);
                float size = half * (0.7f + ((k >> 12) & 255u) / 255f * 0.6f);
                var a = new Vector3(Mathf.Cos(turn) * size, 0f, Mathf.Sin(turn) * size);
                var b = new Vector3(-a.z * 0.7f, 0f, a.x * 0.7f);
                var c = new Vector3(at.x, LineHeight + LitterLift, at.y);
                int v = i * 4, t = i * 6;
                vertices.Add(c - a - b);
                vertices.Add(c - a + b);
                vertices.Add(c + a + b);
                vertices.Add(c + a - b);
                triangles[t] = triangles[t + 3] = v;
                triangles[t + 1] = v + 1;
                triangles[t + 2] = triangles[t + 4] = v + 2;
                triangles[t + 5] = v + 3;
            }

            var mesh = new Mesh { name = "Papelitos" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            _meshes.Add(mesh);
            var go = new GameObject("Papelitos");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Materials.Get(color);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Llueven papelitos sobre la cancha un rato (al empezar un tiempo o tras un gol del local).</summary>
        private void ShowerPapers()
        {
            if (_derbyPapers == null)
            {
                return;
            }

            _paperClock = DerbyParty.PaperSeconds;
            _derbyPapers.Place(Vector3.zero, new Vector3(_pitch.HalfLength, DerbyParty.PaperHigh, _pitch.HalfWidth + BoardDistance));
        }

        /// <summary>El humo va por tandas y cada una sale de otro lugar de las tribunas. No reserva memoria.</summary>
        private void UpdateDerby(float deltaTime)
        {
            if (_derbySmoke == null)
            {
                return;
            }

            DerbyTuning t = DerbyParty;
            _smokeClock -= deltaTime;
            if (_smokeClock <= 0f)
            {
                _smokeClock = t.SmokeSeconds + t.SmokeRest;
                uint turn = DerbySeed + ++_smokeTurn * 7919u;
                KitColors club = HostKit;
                _derbySmoke.BeginStands(club.Shirt, club.Secondary, t.SmokeSeconds, t.SmokeStrength, turn, t.SmokeScale);
            }

            _derbySmoke.Update(deltaTime, _camera.transform);
            if (_paperClock > 0f)
            {
                _paperClock -= deltaTime;
                if (_paperClock <= 0f)
                {
                    _derbyPapers.Stop();
                }
            }

            _derbyPapers.Update(deltaTime, _camPosition);
        }
    }
}
