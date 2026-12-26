using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// La escenografía de la premiación: el podio de dos escalones con su alfombra, el arco inflable con los colores del campeón, el cartel, el atril, la copa y los papelitos ya caídos.
    /// La copa es un diseño propio (cáliz dorado de asas anchas con gajos marcados y cintas del club): no imita a ningún trofeo real. Se arma una vez, al empezar la fiesta.
    /// </summary>
    public sealed class ChampionStage
    {
        private const int SignWidth = 768, SignHeight = 256, SignTop = 176, Margin = 14, LitterColors = 4;
        private const float SignGap = 0.32f, SignDrop = 0.42f, Lift = 0.012f, CarpetHalf = 1.1f, CarpetAhead = 5.6f, Plush = 0.045f;
        private const float ArchRadius = 0.26f, ArchBulge = 0.07f, ArchCorner = 1f, LitterWide = 15f, LitterDeep = 7.5f, LitterSize = 0.1f, Unit = 1f / 1023f;
        private static readonly Color Gold = new Color(1f, 0.78f, 0.28f), Dark = new Color(0.13f, 0.09f, 0.08f), Inside = new Color(0.62f, 0.44f, 0.14f), Platform = new Color(0.17f, 0.18f, 0.21f), Night = new Color(0.07f, 0.08f, 0.1f);

        private readonly Transform _root, _plinth, _litter;
        private readonly Texture2D _paint;
        private readonly Material _sign;

        /// <summary>La copa: su origen es la base, y las asas quedan a los lados (eje X).</summary>
        public Transform Cup { get; }

        /// <summary>Arma la escenografía.</summary>
        /// <param name="parent">Raíz de la escena del partido.</param>
        /// <param name="meshes">Recibe las mallas, para liberarlas con el estadio.</param>
        /// <param name="tuning">Ajustes.</param>
        /// <param name="kit">Camiseta del campeón.</param>
        /// <param name="sign">Lo que dice el cartel del arco.</param>
        /// <param name="title">Título ganado: va en el frente del podio.</param>
        /// <param name="papers">Papelitos caídos en el césped.</param>
        public ChampionStage(Transform parent, List<Mesh> meshes, ChampionTuning tuning, KitColors kit, string sign, string title, int papers)
        {
            _root = new GameObject("Premiacion").transform;
            _root.SetParent(parent, false);
            Color second = Contrast(kit);
            Platforms(tuning, kit.Shirt, second).Place(_root, "Podio", meshes);
            _plinth = Plinth(tuning, kit.Shirt, second).Place(_root, "Atril", meshes);
            _plinth.localPosition = new Vector3(0f, 0f, tuning.PodiumAcross - tuning.StandAhead);
            Cup = Trophy(tuning.CupSize, kit.Shirt, second).Place(_root, "Copa", meshes);
            _litter = Litter(tuning, papers, kit.Shirt, second).Place(_root, "PapelitosCaidos", meshes);
            _litter.gameObject.SetActive(false);
            _paint = Paint(kit.Shirt, second, sign, title);
            _sign = Materials.CreateTextured(_paint, Color.white);
            if (_sign != null)
            {
                Boards(tuning, meshes);
            }
        }

        /// <summary>Muestra u oculta el atril: cuando el capitán se lleva la copa, lo retiran.</summary>
        /// <param name="show">Se ve.</param>
        public void ShowPlinth(bool show) => _plinth.gameObject.SetActive(show);

        /// <summary>Muestra los papelitos que ya cayeron en el césped.</summary>
        public void ShowLitter() => _litter.gameObject.SetActive(true);

        /// <summary>Muestra u oculta toda la escenografía.</summary>
        /// <param name="show">Se ve.</param>
        public void Show(bool show) => _root.gameObject.SetActive(show);

        /// <summary>Libera la imagen del cartel (las mallas y los objetos se van con el estadio).</summary>
        public void Destroy()
        {
            Object.Destroy(_paint);
            if (_sign != null)
            {
                Object.Destroy(_sign);
            }
        }

        /// <summary>El segundo color del club; si se confunde con el primero, uno que contraste.</summary>
        /// <param name="kit">Camiseta.</param>
        public static Color Contrast(KitColors kit)
        {
            Color a = kit.Shirt, b = kit.Secondary;
            return Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) > 0.3f ? b : a.grayscale > 0.6f ? kit.Shorts.grayscale < 0.5f ? kit.Shorts : Night : Color.white;
        }

        private static SolidBuilder Platforms(ChampionTuning t, Color first, Color second)
        {
            var b = new SolidBuilder();
            float wide = t.PodiumHalf * 2f, back = t.PodiumAcross + t.StepDepth;
            b.Box(new Vector3(0f, t.StepHeight * 0.5f, t.PodiumAcross), new Vector3(wide, t.StepHeight, t.StepDepth), first, Platform, SolidBuilder.Cloth);
            b.Box(new Vector3(0f, t.StepHeight, back), new Vector3(wide, t.StepHeight * 2f, t.StepDepth), second, Platform, SolidBuilder.Cloth);
            // La alfombra que va del podio al atril.
            float near = t.PodiumAcross - t.StepDepth * 0.5f, end = near - CarpetAhead;
            b.Quad(new Vector3(-CarpetHalf, Plush, end), new Vector3(-CarpetHalf, Plush, near), new Vector3(CarpetHalf, Plush, near), new Vector3(CarpetHalf, Plush, end), Vector3.up, first, SolidBuilder.Cloth);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * CarpetHalf, w = side * CarpetHalf * 0.86f;
                b.Quad(new Vector3(w, Plush + Lift, end), new Vector3(w, Plush + Lift, near), new Vector3(x, Plush + Lift, near), new Vector3(x, Plush + Lift, end), Vector3.up, second, SolidBuilder.Cloth);
            }

            float z = back + t.StepDepth * 0.5f + ArchRadius * 1.6f, h = t.ArchHeight, half = t.ArchHalf;
            const int Corner = 5;
            var path = new Vector3[Corner * 2 + 2];
            path[0] = new Vector3(-half, 0f, z);
            path[path.Length - 1] = new Vector3(half, 0f, z);
            for (int i = 0; i < Corner; i++)
            {
                float a = i / (float)(Corner - 1) * Mathf.PI * 0.5f, x = half - ArchCorner + Mathf.Cos(a) * ArchCorner, y = h - ArchCorner + Mathf.Sin(a) * ArchCorner;
                path[1 + i] = new Vector3(-x, y, z);
                path[path.Length - 2 - i] = new Vector3(x, y, z);
            }

            b.Tube(path, ArchRadius, ArchBulge, 25, 10, first, second, SolidBuilder.Cloth);
            return b;
        }

        private static SolidBuilder Plinth(ChampionTuning t, Color first, Color second)
        {
            var b = new SolidBuilder();
            float h = t.StandHeight;
            Color low = first * 0.62f;
            b.Lathe(new[] { new Vector2(0.34f, 0f), new Vector2(0.27f, 0.1f), new Vector2(0.235f, h * 0.55f), new Vector2(0.25f, h - 0.09f), new Vector2(0.29f, h - 0.03f) },
                new[] { low, first * 0.8f, first, first, first }, 20, 0, SolidBuilder.Cloth); // mantel del color del club, cayendo hasta el piso
            b.Lathe(new[] { new Vector2(0.295f, h - 0.1f), new Vector2(0.305f, h - 0.03f), new Vector2(0.3f, h), new Vector2(0.001f, h) }, new[] { second, second, second, second }, 20, 0, SolidBuilder.Cloth);
            return b;
        }

        /// <summary>La copa: base de madera con un aro, tallo con nudo, cáliz con gajos marcados, boca ancha, dos asas y una cinta de cada color.</summary>
        private static SolidBuilder Trophy(float size, Color first, Color second)
        {
            var b = new SolidBuilder();
            Vector2[] foot = Scale(size, 0.19f, 0f, 0.19f, 0.03f, 0.165f, 0.045f, 0.155f, 0.13f, 0.12f, 0.145f);
            b.Lathe(foot, new[] { Dark, Dark, Dark, Dark, Dark }, 22, 0, SolidBuilder.Shiny);
            Vector2[] ring = Scale(size, 0.168f, 0.075f, 0.176f, 0.088f, 0.168f, 0.101f);
            b.Lathe(ring, new[] { Gold, Gold, Gold }, 22, 0, SolidBuilder.Shiny);
            Vector2[] stem = Scale(size, 0.13f, 0.14f, 0.125f, 0.165f, 0.062f, 0.2f, 0.04f, 0.25f, 0.036f, 0.29f, 0.064f, 0.325f, 0.064f, 0.345f, 0.036f, 0.38f, 0.05f, 0.415f);
            b.Lathe(stem, Fill(Gold, stem.Length), 22, 0, SolidBuilder.Shiny);
            Vector2[] cup = Scale(size, 0.05f, 0.415f, 0.115f, 0.45f, 0.172f, 0.52f, 0.198f, 0.61f, 0.2f, 0.66f);
            b.Lathe(cup, Fill(Gold, cup.Length), 36, 12, SolidBuilder.Shiny);
            Vector2[] neck = Scale(size, 0.2f, 0.66f, 0.212f, 0.672f, 0.212f, 0.69f, 0.196f, 0.704f, 0.185f, 0.78f, 0.186f, 0.88f, 0.205f, 0.96f, 0.232f, 0.995f, 0.23f, 1.005f, 0.215f, 1f);
            b.Lathe(neck, Fill(Gold, neck.Length), 30, 0, SolidBuilder.Shiny);
            Vector2[] hollow = Scale(size, 0.215f, 1f, 0.178f, 0.93f, 0.166f, 0.8f, 0.001f, 0.72f);
            b.Lathe(hollow, new[] { Gold, Inside, Inside * 0.7f, Inside * 0.4f }, 24, 0, SolidBuilder.Shiny);
            for (int side = -1; side <= 1; side += 2)
            {
                const int Bend = 11;
                var path = new Vector3[Bend];
                for (int i = 0; i < Bend; i++)
                {
                    // Curva de Bézier: sale de la boca, se abre y vuelve al cáliz.
                    float u = i / (float)(Bend - 1), v = 1f - u;
                    float x = v * v * v * 0.19f + 3f * v * v * u * 0.44f + 3f * v * u * u * 0.4f + u * u * u * 0.17f, y = v * v * v * 0.9f + 3f * v * v * u * 1.02f + 3f * v * u * u * 0.56f + u * u * u * 0.52f;
                    path[i] = new Vector3(side * x, y, 0f) * size;
                }

                b.Tube(path, 0.019f * size, 0.002f * size, 10, 7, Gold, Gold, SolidBuilder.Shiny);
                Ribbon(b, side, size, side < 0 ? first : second);
            }

            return b;
        }

        /// <summary>Una cinta atada al asa que cae ondeada.</summary>
        private static void Ribbon(SolidBuilder b, int side, float size, Color color)
        {
            const int Folds = 7;
            const float Half = 0.03f;
            for (int tail = 0; tail < 2; tail++)
            {
                float drop = tail == 0 ? 0.62f : 0.5f, shift = tail == 0 ? 0f : 0.035f;
                Vector3 last = Vector3.zero;
                for (int i = 0; i <= Folds; i++)
                {
                    float u = i / (float)Folds;
                    var at = new Vector3(side * (0.335f + shift * u * 2f + 0.02f * Mathf.Sin(u * 9f + tail)), 0.68f - drop * u, 0.035f * Mathf.Sin(u * 7f + tail * 2f) + shift) * size;
                    if (i > 0)
                    {
                        var wide = new Vector3(Half * size, 0f, 0.012f * size);
                        b.Quad(last - wide, last + wide, at + wide, at - wide, new Vector3(0f, 0.35f, -1f).normalized, color * Mathf.Lerp(1f, 0.82f, 0.5f + 0.5f * Mathf.Sin(u * 14f)), SolidBuilder.Cloth);
                    }

                    last = at;
                }
            }
        }

        private static SolidBuilder Litter(ChampionTuning t, int pieces, Color first, Color second)
        {
            var b = new SolidBuilder();
            for (int i = 0; i < pieces; i++)
            {
                uint h = FanShapes.Mix(i * 53 + 17);
                float x = (h & 1023u) * Unit * 2f - 1f, z = ((h >> 10) & 1023u) * Unit * 2f - 1f, turn = ((h >> 20) & 1023u) * Unit * Mathf.PI, half = LitterSize * 0.5f;
                var at = new Vector3(x * Mathf.Abs(x) * LitterWide, Plush + Lift * 2f, t.PodiumAcross - t.StandAhead + z * LitterDeep);
                Vector3 u = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * half, v = new Vector3(-Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * (half * 0.7f);
                int kind = i % LitterColors;
                b.Quad(at - u - v, at - u + v, at + u + v, at + u - v, Vector3.up, kind == 0 ? first : kind == 1 ? second : kind == 2 ? Gold : Color.white, SolidBuilder.Cloth);
            }

            return b;
        }

        /// <summary>El cartel del arco y el frente del podio salen de la misma imagen.</summary>
        private static Texture2D Paint(Color first, Color second, string sign, string title)
        {
            var canvas = new BannerCanvas(SignWidth, SignHeight);
            var top = new RectInt(0, SignHeight - SignTop, SignWidth, SignTop);
            var front = new RectInt(0, 0, SignWidth, SignHeight - SignTop);
            canvas.Fill(top, first);
            canvas.Fill(new RectInt(0, SignHeight - SignTop, SignWidth, Margin), second);
            canvas.Fill(new RectInt(0, SignHeight - Margin, SignWidth, Margin), second);
            canvas.Fill(front, first);
            Color ink = Readable(second, first), line = ink.grayscale > 0.5f ? Night : Color.white;
            canvas.Write(sign.ToUpperInvariant(), new RectInt(Margin, top.y + Margin, SignWidth - Margin * 2, SignTop - Margin * 2), 0.66f, 0.21f, ink, line, 0.05f, 0);
            canvas.Write(title.ToUpperInvariant(), new RectInt(Margin, Margin / 2, SignWidth - Margin * 2, front.height - Margin), 0.68f, 0.17f, ink, line, 0.04f, 0);
            var texture = new Texture2D(SignWidth, SignHeight, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(canvas.Pixels);
            texture.Apply(false, true);
            return texture;
        }

        private static Color Readable(Color ink, Color ground) => Mathf.Abs(ink.grayscale - ground.grayscale) > 0.25f ? ink : ground.grayscale > 0.5f ? Night : Color.white;

        private void Boards(ChampionTuning t, List<Mesh> meshes)
        {
            float split = (SignHeight - SignTop) / (float)SignHeight, wide = t.SignWidth * 0.5f, top = t.ArchHeight - SignDrop, low = top - t.SignHeight, front = t.PodiumAcross - t.StepDepth * 0.5f - Lift;
            float z = t.PodiumAcross + t.StepDepth * 1.5f + ArchRadius * 1.6f - SignGap, half = t.StepHeight * SignWidth / (SignHeight - SignTop) * 0.5f;
            var mesh = new Mesh { name = "CartelDeCampeon" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-wide, low, z), new Vector3(-wide, top, z), new Vector3(wide, top, z), new Vector3(wide, low, z),
                new Vector3(-half, 0f, front), new Vector3(-half, t.StepHeight, front), new Vector3(half, t.StepHeight, front), new Vector3(half, 0f, front)
            });
            mesh.SetUVs(0, new List<Vector2>
            {
                new Vector2(0f, split), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, split), new Vector2(0f, 0f), new Vector2(0f, split), new Vector2(1f, split), new Vector2(1f, 0f)
            });
            mesh.SetTriangles(new List<int> { 0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7 }, 0);
            mesh.RecalculateBounds();
            meshes.Add(mesh);
            var go = new GameObject("CartelDeCampeon");
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _sign;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private static Vector2[] Scale(float size, params float[] pairs)
        {
            var points = new Vector2[pairs.Length / 2];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = new Vector2(pairs[i * 2], pairs[i * 2 + 1]) * size;
            }

            return points;
        }

        private static Color[] Fill(Color color, int count)
        {
            var colors = new Color[count];
            for (int i = 0; i < count; i++)
            {
                colors[i] = color;
            }

            return colors;
        }
    }
}
