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

        /// <summary>Lado de la imagen (píxeles).</summary>
        public int Size { get; }

        /// <summary>Píxeles, fila por fila desde abajo.</summary>
        public Color32[] Pixels { get; }

        /// <summary>Crea una tela cuadrada.</summary>
        /// <param name="size">Lado (píxeles).</param>
        public BannerCanvas(int size)
        {
            Size = size;
            Pixels = new Color32[size * size];
        }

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
                        Stroke(glyph, pen, y + b * HandDrop * 2f * size, own, (weight * 0.5f + (pass == 0 ? border : 0f)) * own, pass == 0 ? outline : ink, area);
                    }

                    pen += (glyph.Width + gap) * size;
                }
            }
        }

        private void Stroke(BrushFont.Glyph glyph, float x, float y, float size, float radius, Color color, RectInt clip)
        {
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
                        float cover = Mathf.Clamp01(radius + 0.5f - Mathf.Sqrt(qx * qx + qy * qy));
                        if (cover > 0f)
                        {
                            int i = py * Size + px;
                            Pixels[i] = Color.Lerp(Pixels[i], color, cover);
                        }
                    }
                }
            }
        }

        private static float Hash(int seed) => FanShapes.Mix(seed) / 4294967296f;
    }
}
