using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    public sealed partial class MatchView
    {
        private const int UmbrellaWaves = 4, UmbrellaPanels = 8;
        private static readonly Color UmbrellaBlue = new Color(0.035f, 0.16f, 0.43f);
        private static readonly Color UmbrellaGold = new Color(1f, 0.77f, 0.04f);
        private bool _bocaWelcome;
        private Transform[] _umbrellas;

        private void BuildBocaWelcome()
        {
            _umbrellas = new Transform[UmbrellaWaves];
            for (int wave = 0; wave < _umbrellas.Length; wave++)
            {
                var vertices = new List<Vector3>();
                var colors = new List<Color>();
                var triangles = new List<int>();
                FillUmbrellas(vertices, colors, triangles, wave, _rows.Left, false, -1);
                FillUmbrellas(vertices, colors, triangles, wave, _rows.Right, false, 1);
                FillUmbrellas(vertices, colors, triangles, wave, _rows.Far, true, 1);

                var mesh = new Mesh { name = "Sombrillas azul y oro" };
                mesh.SetVertices(vertices);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                _meshes.Add(mesh);

                var section = new GameObject("SombrillasBoca");
                section.transform.SetParent(_crowd, false);
                section.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = section.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = Materials.GetCrowd(Color.white);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                section.SetActive(false);
                _umbrellas[wave] = section.transform;
            }
        }

        private void FillUmbrellas(List<Vector3> vertices, List<Color> colors, List<int> triangles, int wave, int rows, bool lateral, int side)
        {
            float length = lateral ? 2f * (_pitch.HalfLength + BoardDistance) + CrowdLateralExtra
                : 2f * (_pitch.HalfWidth + BoardDistance) + CrowdEndExtra;
            float across = (lateral ? _pitch.HalfWidth : _pitch.HalfLength) + BoardDistance;
            float spacing = GraphicsQuality.Level >= 1 ? 2.1f : 3.3f;
            for (int row = 1; row < rows; row++)
            {
                if (lateral && InBox(row)) continue;
                int seat = 0;
                for (float along = -length * 0.5f + spacing * (0.5f + (row % 2) * 0.45f);
                    along < length * 0.5f - spacing * 0.5f; along += spacing, seat++)
                {
                    int seed = row * 211 + seat * 17 + (lateral ? 3709 : side * 983);
                    if ((seat / 6 + row / 4) % UmbrellaWaves != wave || OnAisle(along, length)
                        || Chance(seed, PlaceSalt) > _look.Attendance * (lateral || side > 0 ? 0.47f : 0.91f)) continue;

                    float offset = (across + StepOffset(row)) * side;
                    float height = StepTop(row) + Mathf.Lerp(1.83f, 2.19f, Chance(seed, BodySalt));
                    Vector3 center = lateral ? new Vector3(along, height, offset) : new Vector3(offset, height, along);
                    AddUmbrella(vertices, colors, triangles, center, seed);
                }
            }
        }

        private static void AddUmbrella(List<Vector3> vertices, List<Color> colors, List<int> triangles, Vector3 center, int seed)
        {
            float phase = Chance(seed, PhaseSalt) * Mathf.PI * 2f;
            float radius = Mathf.Lerp(0.57f, 0.85f, Chance(seed, StyleSalt));
            for (int panel = 0; panel < UmbrellaPanels; panel++)
            {
                float a = phase + panel * (2f * Mathf.PI / UmbrellaPanels);
                float b = a + 2f * Mathf.PI / UmbrellaPanels;
                Vector3 first = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Vector3 last = new Vector3(Mathf.Cos(b), 0f, Mathf.Sin(b));
                int start = vertices.Count;
                vertices.Add(center + Vector3.up * 0.28f);
                vertices.Add(center + last * radius + Vector3.up * (last.x * 0.14f));
                vertices.Add(center + first * radius + Vector3.up * (first.x * 0.14f));
                Color cloth = ((panel + seed) & 1) == 0 ? UmbrellaGold : UmbrellaBlue;
                colors.Add(cloth);
                colors.Add(cloth * new Color(0.74f, 0.74f, 0.74f, 1f));
                colors.Add(cloth * new Color(0.84f, 0.84f, 0.84f, 1f));
                triangles.Add(start);
                triangles.Add(start + 1);
                triangles.Add(start + 2);
            }
        }

        private void ShowBocaWelcome(bool visible)
        {
            if (_umbrellas == null) return;
            foreach (Transform section in _umbrellas) section.gameObject.SetActive(visible);
        }

        private void UpdateBocaWelcome()
        {
            if (!_bocaWelcome || _umbrellas == null) return;
            for (int i = 0; i < _umbrellas.Length; i++)
            {
                Transform section = _umbrellas[i];
                if (!section.gameObject.activeSelf) continue;
                float wave = Mathf.Sin(_teamIntroTime * 5.8f - i * 0.95f);
                section.localPosition = new Vector3(0.09f * wave, 0.10f + 0.09f * wave, 0f);
            }
        }
    }
}
