using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Tela donde se pintan los telones, trapos y banderas de la hinchada: fondos con el diseño de la camiseta, letras de pincel con contorno (<see cref="BrushFont"/>)
    /// y guardas. Trabaja sobre píxeles en memoria (el origen es abajo a la izquierda, como en las texturas).
    /// </summary>
    public sealed class BannerCanvas
    {
        private const float LetterGap = 0.3f, HandSize = 0.05f, HandDrop = 0.035f;

        /// <summary>Ancho de la imagen (píxeles).</summary>
        public int Size { get; }

        /// <summary>Píxeles, fila por fila desde abajo.</summary>
        public Color32[] Pixels { get; }

        /// <summary>Crea una tela.</summary>
        /// <param name="width">Ancho (píxeles).</param>
        /// <param name="height">Alto (píxeles).</param>
        public BannerCanvas(int width, int height)
        {
            Size = width;
            Pixels = new Color32[width * height];
        }

        private const int Grain = 128, GrainMask = Grain - 1, Full = 256;
        private const float FoldDepth = 0.2f, SeamDepth = 0.2f, HemDepth = 0.24f, CreaseDepth = 0.1f, StainDepth = 0.22f;
        private static float[] _folds, _blots;

        /// <summary>
        /// Le da cuerpo a lo pintado: arrugas, las marcas de haber estado doblada, las costuras entre paños, el dobladillo, manchas y colores lavados por el sol.
        /// </summary>
        /// <param name="area">Rectángulo (píxeles).</param>
        /// <param name="panels">Paños cosidos uno al lado del otro.</param>
        /// <param name="hem">Ancho del dobladillo (píxeles; 0 = sin dobladillo).</param>
        /// <param name="wear">Cuánto uso tiene (0–1).</param>
        /// <param name="seed">Cambia el dibujo de las arrugas y las manchas.</param>
        public void Weather(RectInt area, int panels, int hem, float wear, int seed)
        {
            _folds = _folds ?? Noise(11, 8, 3);
            _blots = _blots ?? Noise(29, 5, 5);
            int shiftX = (int)(Hash(seed) * Grain), shiftY = (int)(Hash(seed + 5) * Grain), dust = (int)(wear * 26f), keep = Full - (int)(wear * 34f), lean = Hash(seed + 9) > 0.5f ? 1 : -1;
            int panel = Mathf.Max(1, area.width / Mathf.Max(1, panels)), creaseX = Mathf.Max(8, area.width / 6), creaseY = Mathf.Max(8, area.height / 2);
            for (int y = 0; y < area.height; y++)
            {
                bool hemRow = hem > 0 && (y == hem || y == area.height - 1 - hem);
                float crease = Mathf.Abs(y - creaseY) <= 1 ? CreaseDepth : 0f;
                for (int x = 0, i = (area.y + y) * Size + area.x; x < area.width; x++, i++)
                {
                    float fold = _folds[(((y >> 1) + shiftY) & GrainMask) * Grain + (((x + lean * (y >> 1)) + shiftX) & GrainMask)], blot = _blots[(((y >> 1) + shiftX) & GrainMask) * Grain + (((x >> 1) + shiftY) & GrainMask)];
                    float light = 1f + (fold - 0.5f) * 2f * FoldDepth - crease - Mathf.Max(0f, blot - 0.62f) * wear * StainDepth * 4f + (((x ^ y) & 1) == 0 ? 0.012f : -0.012f); // el damero es la trama
                    int seam = x % panel, bend = x % creaseX;
                    if (panels > 1 && seam <= 1 && x > 1)
                    {
                        light -= SeamDepth * (seam == 0 ? 1f : -0.4f);
                    }
                    else if (bend <= 1)
                    {
                        light -= CreaseDepth * (bend == 0 ? 1f : -0.8f);
                    }

                    if (hemRow || hem > 0 && (x == hem || x == area.width - 1 - hem))
                    {
                        light -= ((x + y) & 7) < 5 ? HemDepth : 0f; // puntadas
                    }

                    int k = (int)(light * keep);
                    Color32 c = Pixels[i];
                    Pixels[i] = new Color32(Tone(c.r, k, dust), Tone(c.g, k, dust), Tone(c.b, k, dust), c.a);
                }
            }
        }

        private static byte Tone(byte value, int light, int dust) => (byte)Mathf.Clamp((value * light >> 8) + dust, 0, 255);

        /// <summary>Ruido suave que se repite sin que se note la unión, de 0 a 1: más angosto que alto para las arrugas, parejo para las manchas.</summary>
        private static float[] Noise(int seed, int across, int up)
        {
            var noise = new float[Grain * Grain];
            float total = 0f, weight = 1f;
            for (int octave = 0; octave < 3; octave++, across *= 2, up *= 2, weight *= 0.5f)
            {
                total += weight;
                for (int y = 0; y < Grain; y++)
                {
                    float v = y * up / (float)Grain;
                    int row = (int)v;
                    float ty = Mathf.SmoothStep(0f, 1f, v - row);
                    for (int x = 0; x < Grain; x++)
                    {
                        float u = x * across / (float)Grain;
                        int column = (int)u;
                        float tx = Mathf.SmoothStep(0f, 1f, u - column);
                        float low = Mathf.Lerp(Knot(seed, octave, column, row, across, up), Knot(seed, octave, column + 1, row, across, up), tx);
                        float high = Mathf.Lerp(Knot(seed, octave, column, row + 1, across, up), Knot(seed, octave, column + 1, row + 1, across, up), tx);
                        noise[y * Grain + x] += Mathf.Lerp(low, high, ty) * weight;
                    }
                }
            }

            for (int i = 0; i < noise.Length; i++)
            {
                noise[i] /= total;
            }

            return noise;
        }

        private static float Knot(int seed, int octave, int x, int y, int across, int up) => Hash(seed + octave * 7919 + x % across * 131 + y % up * 3571);

        /// <summary>Pinta un rectángulo liso.</summary>
        /// <param name="area">Rectángulo (píxeles).</param>
        /// <param name="color">Color.</param>
        public void Fill(RectInt area, Color color)
        {
            Color32 c = color;
            for (int y = area.yMin; y < area.yMax; y++)
            {
                for (int x = area.xMin, i = y * Size + x; x < area.xMax; x++, i++)
                {
                    Pixels[i] = c;
                }
            }
        }

        /// <summary>Pinta el diseño de una camiseta.</summary>
        /// <param name="area">Rectángulo (píxeles).</param>
        /// <param name="kit">Camiseta.</param>
        /// <param name="stripes">Cantidad de rayas verticales, si las lleva.</param>
        public void Pattern(RectInt area, KitColors kit, int stripes)
        {
            for (int y = 0; y < area.height; y++)
            {
                float v = 1f - (y + 0.5f) / area.height;
                for (int x = 0, i = (area.y + y) * Size + area.x; x < area.width; x++, i++)
                {
                    Pixels[i] = BannerArt.PatternAt(kit, (x + 0.5f) / area.width, v, stripes);
                }
            }
        }

        /// <summary>Color medio de un rectángulo (para elegir con qué escribir encima).</summary>
        /// <param name="area">Rectángulo (píxeles).</param>
        /// <returns>El color medio.</returns>
        public Color Average(RectInt area)
        {
            const int Step = 8;
            Color sum = Color.clear;
            int n = 0;
            for (int y = area.yMin; y < area.yMax; y += Step)
            {
                for (int x = area.xMin; x < area.xMax; x += Step, n++)
                {
                    sum += (Color)Pixels[y * Size + x];
                }
            }

            return n > 0 ? sum * (1f / n) : Color.black;
        }

        /// <summary>Escribe un texto centrado, achicándolo si no entra.</summary>
        /// <param name="text">Texto.</param>
        /// <param name="area">Dónde (píxeles).</param>
        /// <param name="height">Alto de las letras respecto del alto del rectángulo (0–1).</param>
        /// <param name="weight">Grosor del trazo respecto del alto de la letra.</param>
        /// <param name="ink">Color de las letras.</param>
        /// <param name="outline">Color del contorno.</param>
        /// <param name="border">Grosor del contorno respecto del alto de la letra (0 = sin contorno).</param>
        /// <param name="seed">Pulso de quien lo pintó: cada letra queda apenas distinta (0 = letras parejas).</param>
        public void Write(string text, RectInt area, float height, float weight, Color ink, Color outline, float border, int seed)
        {
            float gap = LetterGap + weight * 0.4f, span = BrushFont.Measure(text, gap) + weight + border * 2f, tall = 1f + weight + border * 2f;
            float size = Mathf.Min(area.height * height, area.width * 0.94f / span);
            size = Mathf.Min(size, area.height * 0.96f / tall);
            float x = area.x + (area.width - (span - weight - border * 2f) * size) * 0.5f, y = area.y + (area.height - size) * 0.5f;
            for (int pass = 0; pass < 2; pass++)
            {
                float pen = x;
                for (int i = 0; i < text.Length; i++)
                {
                    BrushFont.Glyph glyph = BrushFont.Of(text[i]);
                    if (glyph == null)
                    {
                        pen += BrushFont.Space * size;
                        continue;
                    }

                    float a = seed == 0 ? 0f : Hash(seed + i * 17) - 0.5f, b = seed == 0 ? 0f : Hash(seed + i * 31 + 7) - 0.5f, own = size * (1f + a * HandSize * 2f);
                    if (pass == 1 || border > 0f)
                    {
                        float foot = y + b * HandDrop * 2f * size, radius = (weight * 0.5f + (pass == 0 ? border : 0f)) * own;
                        Stroke(glyph, pen, foot, own, radius, pass == 0 ? outline : ink, area, seed == 0 ? 0 : seed + i);
                        if (seed != 0 && pass == 1 && Hash(seed + i * 53 + 3) < DripShare)
                        {
                            Drip(glyph, pen, foot, own, radius, ink, area, seed + i);
                        }
                    }

                    pen += (glyph.Width + gap) * size;
                }
            }
        }

        private const float DripShare = 0.2f, Wobble = 0.16f, DryFrom = 0.6f, DryDepth = 1.5f;

        /// <summary>Una gota de pintura que corrió hacia abajo desde el primer trazo de la letra.</summary>
        private void Drip(BrushFont.Glyph glyph, float x, float y, float size, float radius, Color color, RectInt clip, int seed)
        {
            Vector4 s = glyph.Strokes[0];
            float px = x + s.x * size + (Hash(seed + 71) - 0.5f) * radius, from = y + Mathf.Min(s.y, s.w) * size, run = (0.12f + 0.22f * Hash(seed + 73)) * size, thin = Mathf.Max(0.8f, radius * 0.22f);
            var drip = new BrushFont.Glyph { Strokes = new[] { new Vector4(0f, 0f, 0f, -run / size) } };
            Stroke(drip, px, from, size, thin, color, clip, 0);
        }

        private void Stroke(BrushFont.Glyph glyph, float x, float y, float size, float radius, Color color, RectInt clip, int seed)
        {
            _blots = _blots ?? Noise(29, 5, 5);
            float hand = radius;
            foreach (Vector4 s in glyph.Strokes)
            {
                float ax = x + s.x * size, ay = y + s.y * size, bx = x + s.z * size, by = y + s.w * size, dx = bx - ax, dy = by - ay, length = dx * dx + dy * dy;
                int x0 = Mathf.Max(clip.xMin, Mathf.FloorToInt(Mathf.Min(ax, bx) - radius - 1f)), x1 = Mathf.Min(clip.xMax - 1, Mathf.CeilToInt(Mathf.Max(ax, bx) + radius + 1f));
                int y0 = Mathf.Max(clip.yMin, Mathf.FloorToInt(Mathf.Min(ay, by) - radius - 1f)), y1 = Mathf.Min(clip.yMax - 1, Mathf.CeilToInt(Mathf.Max(ay, by) + radius + 1f));
                for (int py = y0; py <= y1; py++)
                {
                    for (int px = x0; px <= x1; px++)
                    {
                        float qx = px + 0.5f - ax, qy = py + 0.5f - ay, t = length > 0f ? Mathf.Clamp01((qx * dx + qy * dy) / length) : 0f;
                        qx -= dx * t;
                        qy -= dy * t;
                        if (seed != 0)
                        {
                            radius = hand * (1f + (_blots[((py + seed * 31) & GrainMask) * Grain + ((px + seed * 17) & GrainMask)] - 0.5f) * 2f * Wobble); // el pulso de quien pinta
                        }

                        float cover = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(qx * qx + qy * qy));
                        if (cover > 0f)
                        {
                            int i = py * Size + px;
                            if (seed != 0)
                            {
                                cover *= 1f - Mathf.Clamp01((_blots[((px * 3 + seed * 7) & GrainMask) * Grain + ((py * 3 + seed * 11) & GrainMask)] - DryFrom) * DryDepth); // donde el pincel iba seco se ve la tela
                            }

                            Pixels[i] = Color.Lerp(Pixels[i], color, cover);
                        }
                    }
                }
            }
        }

        private static float Hash(int seed) => FanShapes.Mix(seed) / 4294967296f;
    }
}
