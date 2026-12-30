using Football.Core.Common;
using Football.Core.Data;
using Football.Core.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Lo que hay detrás del estadio (D-341): cielo con nubes o estrellas, el horizonte del lugar (cordillera, sierras, mar, río, puerto, campo o ciudad) y el
    /// barrio que rodea la cancha. Reemplaza el fondo de un solo color.
    /// </summary>
    public sealed partial class MatchView
    {
        private const float FarPlane = 420f, SkyRadius = 260f, SkyLow = -30f, SkyTop = 170f, HorizonRadius = 235f, GroundInner = 20f, GroundPit = 57f, GroundLevel = -0.3f, WaterLevel = -0.2f;
        private const float StreetGap = 9f, StreetDepth = 120f, HorizonPale = 0.62f, HazeMost = 0.6f, WarmLight = 0.16f, TallStandRows = 13f;
        private const int SkyParts = 40, Stars = 90;
        private static readonly int[] StreetItems = { 110, 190, 260 };
        private static readonly Color[] HouseWalls =
        {
            new Color(0.9f, 0.86f, 0.77f), new Color(0.85f, 0.66f, 0.5f), new Color(0.93f, 0.91f, 0.88f), new Color(0.75f, 0.8f, 0.82f), new Color(0.88f, 0.76f, 0.5f), new Color(0.78f, 0.55f, 0.46f), new Color(0.7f, 0.77f, 0.66f)
        };

        private static readonly Color Brick = new Color(0.6f, 0.33f, 0.25f), Tile = new Color(0.72f, 0.36f, 0.22f), Slate = new Color(0.33f, 0.35f, 0.4f), Concrete = new Color(0.68f, 0.68f, 0.7f), Leaf = new Color(0.22f, 0.44f, 0.2f), Pine = new Color(0.14f, 0.33f, 0.22f),
            Trunk = new Color(0.36f, 0.27f, 0.2f), Pane = new Color(0.27f, 0.36f, 0.46f), PaneLit = new Color(1f, 0.82f, 0.46f), SeaColor = new Color(0.13f, 0.42f, 0.6f), RiverColor = new Color(0.45f, 0.47f, 0.42f), Snow = new Color(0.95f, 0.97f, 1f), Rock = new Color(0.45f, 0.45f, 0.53f);

        private SceneryMesh _scene;
        private IRandom _sceneRandom;
        private Color _horizon, _light;
        private bool _nightScene;

        /// <summary>Construye el fondo. Sin él (dispositivos que no lo admiten, cancha cerrada) queda el cielo liso.</summary>
        private void BuildBackdrop()
        {
            Material material = _pitch.Config.Walls ? null : Materials.CreateScenery();
            if (material == null)
            {
                return;
            }

            _nightScene = _look.Weather == MatchWeather.Night;
            _light = _nightScene ? new Color(0.2f, 0.23f, 0.34f) : _look.Weather == MatchWeather.Rain ? new Color(0.58f, 0.62f, 0.68f) : _look.Weather == MatchWeather.Cloudy ? new Color(0.82f, 0.84f, 0.87f) : Color.white;
            Color zenith = _camera.backgroundColor;
            _horizon = _nightScene ? Color.Lerp(zenith, new Color(0.3f, 0.27f, 0.36f), HorizonPale) : Color.Lerp(zenith, new Color(0.93f, 0.95f, 0.97f), HorizonPale);
            _scene = new SceneryMesh();
            _sceneRandom = new SeededRandom(HashUtil.Fnv1a64(_look.Club ?? string.Empty));
            StadiumPlace place = _classic ? StadiumPlace.City : _style.PlaceKind;
            Sky(zenith);
            Ground(place);
            Horizon(place);
            Streets(place);
            Mesh mesh = _scene.Build();
            _scene = null;
            _meshes.Add(mesh);
            var go = new GameObject("Entorno");
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private float Chance(float from, float to) => Mathf.Lerp(from, to, _sceneRandom.NextFloat());

        private static Vector3 Around(float angle, float radius, float y) => new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);

        /// <summary>Color de algo a cierta distancia: con la luz del clima y más lavado cuanto más lejos.</summary>
        private Color Seen(Color color, float distance)
        {
            var lit = new Color(color.r * _light.r, color.g * _light.g, color.b * _light.b, 1f);
            return Color.Lerp(lit, _horizon, HazeMost * Mathf.Clamp01((distance - 60f) / (HorizonRadius - 60f)));
        }

        private void Sky(Color zenith)
        {
            _scene.Begin(SkyRadius * 2f);
            float[] heights = { SkyLow, 0f, 28f, 75f, SkyTop };
            float[] pale = { 1f, 1f, 0.72f, 0.3f, 0f };
            for (int i = 0; i < SkyParts; i++)
            {
                float a = Mathf.PI * 2f * i / SkyParts, b = Mathf.PI * 2f * (i + 1) / SkyParts;
                for (int h = 0; h + 1 < heights.Length; h++)
                {
                    _scene.Quad(Around(a, SkyRadius, heights[h]), Around(b, SkyRadius, heights[h]), Around(b, SkyRadius, heights[h + 1]), Around(a, SkyRadius, heights[h + 1]), Color.Lerp(zenith, _horizon, pale[h]), Color.Lerp(zenith, _horizon, pale[h + 1]));
                }
            }

            _scene.Begin(SkyRadius * 1.5f);
            if (_nightScene)
            {
                for (int i = 0; i < Stars; i++)
                {
                    float size = Chance(0.25f, 0.6f);
                    Puff(Chance(0f, Mathf.PI * 2f), Chance(35f, 160f), size, size, new Color(0.9f, 0.93f, 1f, Chance(0.4f, 0.95f)), 6, true);
                }

                Puff(Chance(0.9f, 2.2f), 92f, 7f, 7f, new Color(0.96f, 0.95f, 0.86f, 1f), 20, true);
                return;
            }

            bool heavy = _look.Weather != MatchWeather.Sunny;
            Color cloud = _look.Weather == MatchWeather.Rain ? new Color(0.42f, 0.45f, 0.5f, 0.55f) : heavy ? new Color(0.8f, 0.82f, 0.86f, 0.55f) : new Color(1f, 1f, 1f, 0.75f);
            for (int i = 0; i < (heavy ? 30 : 15); i++)
            {
                float angle = Chance(0f, Mathf.PI * 2f), y = Chance(30f, 110f), wide = Chance(16f, 34f);
                for (int p = 0; p < 4; p++)
                {
                    Puff(angle + (p - 1.5f) * wide * 0.55f / SkyRadius, y + Chance(-2f, 4f), wide * Chance(0.45f, 0.75f), wide * Chance(0.12f, 0.22f), cloud, 12, false);
                }
            }
        }

        private void Puff(float angle, float y, float wide, float tall, Color color, int sides, bool sharp)
        {
            var edge = new Color(color.r, color.g, color.b, sharp ? color.a : 0f);
            _scene.Oval(Around(angle, SkyRadius - 5f, y), new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * wide, Vector3.up * tall, color, edge, sides);
        }

        private void Ground(StadiumPlace place)
        {
            Color near = place == StadiumPlace.City || place == StadiumPlace.Port || place == StadiumPlace.Terraces ? new Color(0.42f, 0.43f, 0.44f) : place == StadiumPlace.Old ? new Color(0.6f, 0.54f, 0.45f) : place == StadiumPlace.Barrio ? new Color(0.48f, 0.49f, 0.44f)
                : place == StadiumPlace.Fields ? new Color(0.58f, 0.62f, 0.34f) : place == StadiumPlace.Mountains ? new Color(0.55f, 0.53f, 0.42f) : new Color(0.36f, 0.52f, 0.3f);
            _scene.Begin(SkyRadius);
            float[] rings = { _pit != null ? GroundPit : GroundInner, 90f, 150f, SkyRadius };
            for (int i = 0; i < SkyParts; i++)
            {
                float a = Mathf.PI * 2f * i / SkyParts, b = Mathf.PI * 2f * (i + 1) / SkyParts;
                for (int r = rings.Length - 2; r >= 0; r--)
                {
                    _scene.Quad(Around(a, rings[r], GroundLevel), Around(b, rings[r], GroundLevel), Around(b, rings[r + 1], GroundLevel), Around(a, rings[r + 1], GroundLevel), Seen(near, rings[r]), r + 2 == rings.Length ? _horizon : Seen(near, rings[r + 1]));
                }
            }
        }

        /// <summary>Lo que se ve a lo lejos, detrás de la tribuna de enfrente y de las cabeceras.</summary>
        private void Horizon(StadiumPlace place)
        {
            switch (place)
            {
                case StadiumPlace.Mountains:
                    Ridge(HorizonRadius, 38f, 26f, new Color(0.5f, 0.55f, 0.66f), true);
                    Ridge(HorizonRadius - 25f, 14f, 11f, new Color(0.44f, 0.42f, 0.36f), false);
                    break;
                case StadiumPlace.Hills:
                    Ridge(HorizonRadius, 19f, 9f, new Color(0.36f, 0.5f, 0.45f), false);
                    Ridge(HorizonRadius - 25f, 9f, 6f, new Color(0.32f, 0.5f, 0.28f), false);
                    break;
                case StadiumPlace.Sea:
                    Water(118f, SkyRadius, SeaColor, 26);
                    for (int i = 0; i < 5; i++)
                    {
                        Boat(Chance(0.35f, 2.8f), Chance(150f, 215f), i % 2 == 0);
                    }

                    break;
                case StadiumPlace.River:
                    Water(120f, 200f, RiverColor, 16);
                    Ridge(HorizonRadius, 5f, 2.5f, new Color(0.3f, 0.42f, 0.28f), false);
                    Boat(Chance(0.8f, 2.3f), 160f, true);
                    break;
                case StadiumPlace.Port:
                    Water(135f, SkyRadius, Color.Lerp(SeaColor, RiverColor, 0.5f), 16);
                    for (int i = 0; i < 7; i++)
                    {
                        Crane(0.35f + i * 0.4f, Chance(125f, 160f));
                    }

                    break;
                case StadiumPlace.Fields:
                    Ridge(HorizonRadius, 4f, 2f, new Color(0.34f, 0.46f, 0.28f), false);
                    for (int i = 0; i < 22; i++)
                    {
                        Plot(i * Mathf.PI * 2f / 22f, Chance(110f, 180f), i % 3);
                    }

                    break;
                case StadiumPlace.City:
                case StadiumPlace.Terraces:
                case StadiumPlace.Barrio:
                    Skyline(place == StadiumPlace.City ? 30f : 13f);
                    break;
                default:
                    Ridge(HorizonRadius, 8f, 4f, new Color(0.34f, 0.46f, 0.34f), false);
                    break;
            }
        }

        private void Ridge(float radius, float height, float swing, Color color, bool snow)
        {
            _scene.Begin(radius);
            const int parts = 72;
            float one = Chance(0f, 6f), two = Chance(0f, 6f), three = Chance(0f, 6f);
            float Height(int i)
            {
                float a = Mathf.PI * 2f * (i % parts) / parts;
                return Mathf.Max(1f, height + swing * (0.5f * Mathf.Sin(3f * a + one) + 0.32f * Mathf.Sin(7f * a + two) + 0.28f * Mathf.Sin((snow ? 23f : 13f) * a + three)));
            }

            Color low = Seen(color, radius - 60f), high = Seen(Color.Lerp(color, Rock, snow ? 0.4f : 0f), radius - 60f), top = Color.Lerp(new Color(Snow.r * _light.r, Snow.g * _light.g, Snow.b * _light.b), _horizon, 0.15f);
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.PI * 2f * i / parts, b = Mathf.PI * 2f * (i + 1) / parts, from = Height(i), to = Height(i + 1);
                _scene.Quad(Around(a, radius, GroundLevel), Around(b, radius, GroundLevel), Around(b, radius, to), Around(a, radius, from), Color.Lerp(low, _horizon, 0.35f), high);
                if (snow)
                {
                    float line = height * 0.86f, fromLow = Mathf.Min(from, line + (i % 2 == 0 ? -3f : 3f)), toLow = Mathf.Min(to, line + (i % 2 == 0 ? 3f : -3f));
                    _scene.Quad(Around(a, radius, fromLow), Around(b, radius, toLow), Around(b, radius, to), Around(a, radius, from), top, top);
                }
            }
        }

        private void Water(float near, float far, Color color, int glints)
        {
            _scene.Begin(far - 1f);
            const int parts = 24;
            Color front = Seen(color, 80f), back = Seen(color, far);
            for (int i = 0; i < parts; i++)
            {
                float a = Mathf.PI * (i / (float)parts * 1.2f - 0.1f), b = Mathf.PI * ((i + 1) / (float)parts * 1.2f - 0.1f);
                _scene.Quad(Around(a, near, WaterLevel), Around(b, near, WaterLevel), Around(b, far, WaterLevel), Around(a, far, WaterLevel), front, back);
            }

            Color light = Color.Lerp(front, Color.white, _nightScene ? 0.12f : 0.4f);
            for (int i = 0; i < glints; i++)
            {
                float a = Chance(0.1f, 3f), r = Chance(near + 5f, Mathf.Min(far, 200f) - 5f), wide = Chance(0.015f, 0.05f);
                _scene.Quad(Around(a, r, WaterLevel), Around(a + wide, r, WaterLevel), Around(a + wide, r + 0.9f, WaterLevel), Around(a, r + 0.9f, WaterLevel), light, light);
            }
        }

        private void Boat(float angle, float radius, bool cargo)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color hull = Seen(cargo ? new Color(0.62f, 0.2f, 0.16f) : Color.white, radius), white = Seen(Color.white, radius);
            float half = cargo ? 13f : 3f;
            _scene.Quad(at - side * half * 0.85f, at + side * half * 0.85f, at + side * half + Vector3.up * half * 0.22f, at - side * half + Vector3.up * half * 0.22f, hull, hull);
            if (cargo)
            {
                Slab(at + side * half * 0.6f + Vector3.up * half * 0.22f, side, 4f, 5f, white);
                Slab(at - side * half * 0.2f + Vector3.up * half * 0.22f, side, 12f, 2.6f, Seen(HouseWalls[1], radius));
            }
            else
            {
                _scene.Triangle(at + Vector3.up, at + side * 2.4f + Vector3.up, at + Vector3.up * 8f, white);
            }
        }

        private void Crane(float angle, float radius)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color steel = Seen(_sceneRandom.NextInt(0, 2) == 0 ? new Color(0.85f, 0.35f, 0.12f) : new Color(0.2f, 0.4f, 0.65f), radius);
            Slab(at - side * 4f, side, 1f, 24f, steel);
            Slab(at + side * 4f, side, 1f, 24f, steel);
            Slab(at + side * 3f + Vector3.up * 22f, side, 34f, 1.6f, steel);
            Slab(at + Vector3.up * 23f, side, 1f, 9f, steel);
            _scene.Triangle(at + Vector3.up * 32f, at + side * 19f + Vector3.up * 23.6f, at + side * 18f + Vector3.up * 23.6f, steel);
            for (int i = 0; i < 6; i++)
            {
                Slab(at + side * ((i % 3 - 1) * 7f + 9f) + Vector3.up * (i / 3 * 2.6f), side, 6.4f, 2.5f, Seen(i % 2 == 0 ? new Color(0.72f, 0.24f, 0.18f) : new Color(0.2f, 0.45f, 0.62f), radius));
            }
        }

        private void Plot(float angle, float radius, int kind)
        {
            _scene.Begin(radius + 70f);
            Color crop = kind == 0 ? new Color(0.78f, 0.7f, 0.34f) : kind == 1 ? new Color(0.4f, 0.56f, 0.26f) : new Color(0.52f, 0.42f, 0.28f);
            _scene.Quad(Around(angle, radius, WaterLevel), Around(angle + 0.25f, radius, WaterLevel), Around(angle + 0.25f, radius + 45f, WaterLevel), Around(angle, radius + 45f, WaterLevel), Seen(crop, radius), Seen(crop, radius + 45f));
        }

        private void Skyline(float tall)
        {
            for (int i = 0; i < 90; i++)
            {
                Tower(i * Mathf.PI * 2f / 90f + Chance(-0.02f, 0.02f), Chance(185f, HorizonRadius - 5f), Chance(tall * 0.25f, tall), Chance(9f, 17f), false);
            }
        }

        /// <summary>Las calles de alrededor: casas, edificios, árboles y galpones, cada lugar con los suyos.</summary>
        private void Streets(StadiumPlace place)
        {
            // Con tribunas altas casi no se ve la calle: hacen falta menos.
            float hidden = Mathf.Clamp01((_rows.Far - StepsPerTier) / (TallStandRows - StepsPerTier));
            int count = Mathf.RoundToInt(StreetItems[Mathf.Clamp(GraphicsQuality.Level, 0, StreetItems.Length - 1)] * Mathf.Lerp(1f, 0.55f, hidden));
            float outX = _pitch.HalfLength + _rows.Tallest * StepDepth + StreetGap, outZ = _pitch.HalfWidth + _rows.Tallest * StepDepth + StreetGap;
            bool water = place == StadiumPlace.Sea || place == StadiumPlace.River || place == StadiumPlace.Port;
            for (int i = 0; i < count; i++)
            {
                float angle = Mathf.PI * 2f * (i + _sceneRandom.NextFloat()) / count, share = _sceneRandom.NextFloat(), away = share * share * StreetDepth + (i % 3 == 0 ? 0f : 8f);
                var spot = new Vector3(Mathf.Cos(angle) * (outX * 1.12f + away), 0f, Mathf.Sin(angle) * (outZ * 1.12f + away));
                float radius = spot.magnitude, real = Mathf.Atan2(spot.z, spot.x);
                if (water && spot.z > 0f && radius > 108f)
                {
                    continue;
                }

                Item(place, real, radius, _sceneRandom.NextInt(0, 100));
            }
        }

        private void Item(StadiumPlace place, float angle, float radius, int roll)
        {
            switch (place)
            {
                case StadiumPlace.City:
                    if (roll < 62) Tower(angle, radius, Chance(12f, 34f), Chance(9f, 15f), true);
                    else if (roll < 78) House(angle, radius, false, HouseWalls[roll % HouseWalls.Length], Slate, false);
                    else Tree(angle, radius, false);
                    break;
                case StadiumPlace.Park:
                    if (roll < 78) Tree(angle, radius, roll % 5 == 0);
                    else if (roll < 90) House(angle, radius, true, HouseWalls[roll % HouseWalls.Length], Tile, false);
                    else Tower(angle, radius + 25f, Chance(14f, 26f), Chance(9f, 13f), true);
                    break;
                case StadiumPlace.Mountains:
                case StadiumPlace.Hills:
                    if (roll < 48) Tree(angle, radius, roll % 2 == 0);
                    else if (roll < 88) House(angle, radius, roll % 3 != 0, HouseWalls[roll % HouseWalls.Length], Tile, roll % 7 == 0);
                    else Tower(angle, radius, Chance(9f, 18f), Chance(8f, 12f), true);
                    break;
                case StadiumPlace.Fields:
                    if (roll < 52) Tree(angle, radius, roll % 4 == 0);
                    else if (roll < 78) House(angle, radius, true, HouseWalls[roll % HouseWalls.Length], Tile, roll % 4 == 0);
                    else if (roll < 92) Silo(angle, radius);
                    else Shed(angle, radius);
                    break;
                case StadiumPlace.Port:
                    if (roll < 34) Shed(angle, radius);
                    else if (roll < 74) House(angle, radius, false, HouseWalls[roll % HouseWalls.Length], Slate, roll % 5 == 0);
                    else if (roll < 88) Tower(angle, radius, Chance(9f, 20f), Chance(8f, 13f), true);
                    else Tree(angle, radius, false);
                    break;
                case StadiumPlace.Terraces:
                    if (roll < 72) Terrace(angle, radius);
                    else if (roll < 80) Shed(angle, radius);
                    else Tree(angle, radius, false);
                    break;
                case StadiumPlace.Old:
                    if (roll < 72) House(angle, radius, true, HouseWalls[roll % 2 == 0 ? 0 : 4], Tile, false);
                    else if (roll < 80) BellTower(angle, radius);
                    else Tree(angle, radius, true);
                    break;
                default: // barrio, mar y río
                    if (roll < 62) House(angle, radius, roll % 3 == 0, HouseWalls[roll % HouseWalls.Length], Tile, roll % 3 == 1);
                    else if (roll < 78) Tower(angle, radius, Chance(9f, 21f), Chance(8f, 12f), true);
                    else if (roll < 82) Shed(angle, radius);
                    else Tree(angle, radius, false);
                    break;
            }
        }

        private static void Facing(float angle, float radius, out Vector3 at, out Vector3 side)
        {
            at = Around(angle, radius, GroundLevel);
            side = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle));
        }

        private void Slab(Vector3 foot, Vector3 side, float wide, float tall, Color color)
        {
            Vector3 half = side * wide * 0.5f, up = Vector3.up * tall;
            _scene.Quad(foot - half, foot + half, foot + half + up, foot - half + up, Color.Lerp(color, Color.black, 0.14f), color);
        }

        private Color Glass(float radius, float litShare) => _nightScene && _sceneRandom.NextFloat() < litShare ? PaneLit : Seen(Pane, radius);

        private void House(float angle, float radius, bool gable, Color wall, Color roof, bool tank)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            float wide = Chance(7f, 11f), tall = _sceneRandom.NextInt(0, 3) == 0 ? 6.4f : 3.6f;
            Color face = Seen(wall, radius), cover = Seen(roof, radius);
            // La cara del costado, más oscura, le da volumen.
            Slab(at + side * (wide * 0.5f + 0.9f), side, 1.8f, tall * 0.97f, Color.Lerp(face, Color.black, 0.3f));
            Slab(at, side, wide, tall, face);
            Vector3 up = Vector3.up, eave = at + up * tall;
            if (gable)
            {
                _scene.Quad(eave - side * (wide * 0.5f + 0.5f), eave + side * (wide * 0.5f + 2f), eave + side * wide * 0.34f + up * 2.3f, eave - side * wide * 0.34f + up * 2.3f, cover, Color.Lerp(cover, Color.white, 0.08f));
            }
            else
            {
                Slab(eave, side, wide + 0.5f, 0.45f, Color.Lerp(face, Color.black, 0.22f));
            }

            for (float y = 1.1f; y < tall - 1f; y += 2.9f)
            {
                for (int w = -1; w <= 1; w++)
                {
                    Slab(at + side * w * wide * 0.3f + up * y, side, 1.3f, 1.35f, Glass(radius, 0.5f));
                }
            }

            if (tank)
            {
                Slab(eave + side * wide * 0.2f + up * 0.4f, side, 1.6f, 1.9f, Seen(new Color(0.32f, 0.42f, 0.55f), radius));
            }
        }

        private void Terrace(float angle, float radius)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color face = Seen(_sceneRandom.NextInt(0, 4) == 0 ? HouseWalls[2] : Brick, radius), cover = Seen(Slate, radius);
            Vector3 up = Vector3.up;
            const int homes = 4;
            const float each = 5f, tall = 5.6f;
            Slab(at, side, homes * each, tall, face);
            Vector3 eave = at + up * tall, half = side * homes * each * 0.5f;
            _scene.Quad(eave - half, eave + half, eave + half * 0.98f + up * 2.4f, eave - half * 0.98f + up * 2.4f, cover, Color.Lerp(cover, Color.white, 0.12f));
            for (int h = 0; h < homes; h++)
            {
                Vector3 mid = at + side * ((h - (homes - 1) * 0.5f) * each);
                Slab(mid + side * 1.9f + up * (tall + 1.4f), side, 0.9f, 2.2f, face);
                Slab(mid - side * 1.1f, side, 1f, 2.1f, Seen(HouseWalls[(h * 3 + 1) % HouseWalls.Length], radius));
                Slab(mid + side * 1f + up * 0.8f, side, 1.3f, 1.4f, Glass(radius, 0.5f));
                Slab(mid + up * 3.4f, side, 1.3f, 1.4f, Glass(radius, 0.4f));
            }
        }

        private void Tower(float angle, float radius, float tall, float wide, bool windows)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color face = Seen(_sceneRandom.NextInt(0, 3) == 0 ? HouseWalls[_sceneRandom.NextInt(0, HouseWalls.Length)] : Color.Lerp(Concrete, new Color(0.5f, 0.56f, 0.65f), _sceneRandom.NextFloat()), radius);
            Slab(at + side * (wide * 0.5f + 1.4f), side, 2.8f, tall, Color.Lerp(face, Color.black, 0.28f));
            Slab(at, side, wide, tall, face);
            Slab(at + Vector3.up * tall, side, wide * 0.35f, 2.2f, Color.Lerp(face, Color.black, 0.2f));
            float floor = windows ? 3.1f : 5f;
            int across = windows ? 4 : 3;
            for (float y = 2.4f; y < tall - 1.5f; y += floor)
            {
                if (!_nightScene)
                {
                    Slab(at + Vector3.up * y, side, wide * 0.84f, floor * 0.45f, Seen(Pane, radius)); // de día alcanza con una franja por piso
                    continue;
                }

                for (int w = 0; w < across; w++)
                {
                    Slab(at + side * ((w + 0.5f) / across - 0.5f) * wide * 0.9f + Vector3.up * y, side, wide / across * 0.6f, floor * 0.45f, Glass(radius, 0.42f));
                }
            }

            for (int w = 1; windows && !_nightScene && w < across; w++)
            {
                Slab(at + side * (w / (float)across - 0.5f) * wide * 0.84f, side, 0.5f, tall, face);
            }
        }

        private void Tree(float angle, float radius, bool pine)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            float tall = Chance(5f, 10f);
            Slab(at, side, 0.5f, tall * 0.4f, Seen(Trunk, radius));
            Color leaf = Seen(Color.Lerp(pine ? Pine : Leaf, new Color(0.4f, 0.55f, 0.22f), Chance(0f, 0.4f)), radius), shade = Color.Lerp(leaf, Color.black, 0.25f);
            if (pine)
            {
                for (int i = 0; i < 3; i++)
                {
                    float y = tall * (0.2f + i * 0.24f), half = tall * (0.24f - i * 0.055f);
                    _scene.Triangle(at + side * half + Vector3.up * y, at - side * half + Vector3.up * y, at + Vector3.up * (y + tall * 0.42f), i % 2 == 0 ? shade : leaf);
                }

                return;
            }

            for (int i = 0; i < 3; i++)
            {
                float size = tall * (i == 2 ? 0.3f : 0.26f);
                _scene.Oval(at + side * (i == 2 ? 0f : (i - 0.5f) * tall * 0.36f) + Vector3.up * tall * (i == 2 ? 0.76f : 0.58f), side * size, Vector3.up * size * 0.86f, leaf, shade, 9);
            }
        }

        private void Silo(float angle, float radius)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color metal = Seen(new Color(0.78f, 0.8f, 0.83f), radius);
            for (int i = 0; i < 3; i++)
            {
                Vector3 foot = at + side * (i - 1) * 5f;
                Slab(foot, side, 4.4f, 11f, metal);
                Slab(foot + side * 1.5f, side, 1.4f, 11f, Color.Lerp(metal, Color.black, 0.2f));
                _scene.Triangle(foot - side * 2.4f + Vector3.up * 11f, foot + side * 2.4f + Vector3.up * 11f, foot + Vector3.up * 13.4f, Color.Lerp(metal, Color.black, 0.1f));
            }
        }

        private void Shed(float angle, float radius)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            float wide = Chance(16f, 24f);
            Color face = Seen(_sceneRandom.NextInt(0, 2) == 0 ? new Color(0.62f, 0.66f, 0.7f) : Brick, radius);
            Slab(at, side, wide, 5.5f, face);
            _scene.Triangle(at - side * wide * 0.52f + Vector3.up * 5.5f, at + side * wide * 0.52f + Vector3.up * 5.5f, at + Vector3.up * 8.6f, Color.Lerp(face, Color.black, 0.18f));
            Slab(at, side, 4.5f, 4f, Color.Lerp(face, Color.black, 0.45f));
        }

        private void BellTower(float angle, float radius)
        {
            _scene.Begin(radius);
            Facing(angle, radius, out Vector3 at, out Vector3 side);
            Color stone = Seen(new Color(0.86f, 0.76f, 0.6f), radius);
            Slab(at, side, 4.4f, 20f, stone);
            Slab(at + side * 1.7f, side, 1f, 20f, Color.Lerp(stone, Color.black, 0.2f));
            Slab(at + Vector3.up * 15.5f, side, 1.6f, 3f, Seen(new Color(0.2f, 0.17f, 0.15f), radius));
            _scene.Triangle(at - side * 2.6f + Vector3.up * 20f, at + side * 2.6f + Vector3.up * 20f, at + Vector3.up * 25.5f, Seen(Tile, radius));
        }
    }
}
