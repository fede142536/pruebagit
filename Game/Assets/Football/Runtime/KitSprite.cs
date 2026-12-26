using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Dibuja en una textura la silueta natural de la camiseta (hombros inclinados, cuello redondo con vivo, mangas anguladas con puño) y del pantalón
    /// (cintura y piernas separadas), con el diseño de la equipación recortado a esa forma. Las texturas se guardan por equipación: se crean una sola vez.
    /// </summary>
    public static class KitSprite
    {
        /// <summary>Ancho de la textura de la camiseta, en píxeles.</summary>
        public const int ShirtPixelsW = 160;
        /// <summary>Alto de la textura de la camiseta, en píxeles.</summary>
        public const int ShirtPixelsH = 115;
        /// <summary>Ancho de la textura del pantalón, en píxeles.</summary>
        public const int ShortsPixelsW = 100;
        /// <summary>Alto de la textura del pantalón, en píxeles.</summary>
        public const int ShortsPixelsH = 48;
        /// <summary>Ancho del dibujo de la camiseta en su sistema de coordenadas de diseño.</summary>
        public const float ShirtGeoW = 240f;
        /// <summary>Alto del dibujo de la camiseta en su sistema de coordenadas de diseño.</summary>
        public const float ShirtGeoH = 172f;
        /// <summary>Ancho del dibujo del pantalón en su sistema de coordenadas de diseño.</summary>
        public const float ShortsGeoW = 130f;
        /// <summary>Alto del dibujo del pantalón en su sistema de coordenadas de diseño.</summary>
        public const float ShortsGeoH = 62f;
        /// <summary>Centro horizontal del pecho del lado derecho de la imagen (donde va el escudo, del lado izquierdo de quien la usa).</summary>
        public const float CrestGeoX = 150f;
        /// <summary>Altura del escudo en el dibujo.</summary>
        public const float CrestGeoY = 116f;

        private const float SleeveEdge = 62f;           // x donde termina el torso y empieza la manga
        private const float SleeveBottom = 86f;         // debajo de esta altura el borde del torso no es manga
        private const float DarkenSleeve = 0.92f;
        private const float HemShade = 0.93f, HemHeight = 8f;
        private const float TopShade = 0.04f;           // el pecho es un poco más claro que el ruedo
        private const float NeckX = 120f, NeckY = 164f, NeckRx = 22f, NeckRy = 20f, CollarWidth = 5f, CollarTop = 170f;
        private const float CuffThickness = 7f;
        private const float StripeCount = 7f, StripeFrom = 60f, StripeTo = 180f;
        private const float BandFrom = 62f, BandTo = 94f;
        private const float CenterBandFrom = 60f, CenterBandTo = 98f, CenterBandInset = 7f;
        private const float SashAngle = 38f, SashHalfWidth = 15f, SashCenterY = 80f;
        private const float ChevronBase = 76f, ChevronSlope = 1.3f, ChevronHalfThickness = 16f;
        private const int SuperSamples = 2;

        private static readonly Color Skin = new Color(0.87f, 0.68f, 0.52f);
        private static readonly float[] ShirtOutline =
        {
            59f, 0f, 63f, 114f, 32f, 88f, 6f, 106f, 62f, 152f, 98f, 166f,
            142f, 166f, 178f, 152f, 234f, 106f, 208f, 88f, 177f, 114f, 181f, 0f
        };
        private static readonly float[] ShortsOutline = { 8f, 62f, 122f, 62f, 128f, 0f, 70f, 0f, 65f, 24f, 60f, 0f, 2f, 0f };
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        /// <summary>Camiseta de una equipación (se crea la primera vez y después se reutiliza).</summary>
        /// <param name="kit">Colores y diseño.</param>
        /// <param name="trim">Color del cuello y los puños.</param>
        public static Sprite Shirt(KitColors kit, Color trim)
        {
            string key = "S" + kit.Pattern + ColorUtility.ToHtmlStringRGB(kit.Shirt) + ColorUtility.ToHtmlStringRGB(kit.Secondary)
                + ColorUtility.ToHtmlStringRGB(kit.Tertiary) + ColorUtility.ToHtmlStringRGB(trim);
            if (!Cache.TryGetValue(key, out Sprite sprite))
            {
                var pixels = new Color32[ShirtPixelsW * ShirtPixelsH];
                PaintShirt(kit, trim, pixels);
                sprite = Make(pixels, ShirtPixelsW, ShirtPixelsH);
                Cache[key] = sprite;
            }

            return sprite;
        }

        /// <summary>Pantalón de una equipación (se crea la primera vez y después se reutiliza).</summary>
        /// <param name="shorts">Color del pantalón.</param>
        /// <param name="trim">Color de la cintura.</param>
        public static Sprite Shorts(Color shorts, Color trim)
        {
            string key = "P" + ColorUtility.ToHtmlStringRGB(shorts) + ColorUtility.ToHtmlStringRGB(trim);
            if (!Cache.TryGetValue(key, out Sprite sprite))
            {
                var pixels = new Color32[ShortsPixelsW * ShortsPixelsH];
                PaintShorts(shorts, trim, pixels);
                sprite = Make(pixels, ShortsPixelsW, ShortsPixelsH);
                Cache[key] = sprite;
            }

            return sprite;
        }

        /// <summary>Pinta la camiseta en un arreglo de píxeles (fila 0 = abajo). Público para poder probar el dibujo sin Unity.</summary>
        public static void PaintShirt(KitColors kit, Color trim, Color32[] pixels)
        {
            Paint(pixels, ShirtPixelsW, ShirtPixelsH, ShirtGeoW, ShirtGeoH, ShirtOutline, true, kit, trim);
        }

        /// <summary>Pinta el pantalón en un arreglo de píxeles (fila 0 = abajo).</summary>
        public static void PaintShorts(Color shorts, Color trim, Color32[] pixels)
        {
            var kit = new KitColors { Shirt = shorts };
            Paint(pixels, ShortsPixelsW, ShortsPixelsH, ShortsGeoW, ShortsGeoH, ShortsOutline, false, kit, trim);
        }

        private static Sprite Make(Color32[] pixels, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void Paint(Color32[] pixels, int width, int height, float geoW, float geoH, float[] outline, bool shirt, KitColors kit, Color trim)
        {
            float sx = geoW / width, sy = geoH / height;
            for (int py = 0; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    int covered = 0;
                    for (int j = 0; j < SuperSamples; j++)
                    {
                        for (int i = 0; i < SuperSamples; i++)
                        {
                            float gx = (px + (i + 0.5f) / SuperSamples) * sx, gy = (py + (j + 0.5f) / SuperSamples) * sy;
                            if (Inside(gx, gy, outline, shirt))
                            {
                                covered++;
                            }
                        }
                    }

                    if (covered == 0)
                    {
                        pixels[py * width + px] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    Color c = shirt ? ShirtColor((px + 0.5f) * sx, (py + 0.5f) * sy, kit, trim) : ShortsColor((px + 0.5f) * sx, (py + 0.5f) * sy, kit.Shirt, trim);
                    float alpha = covered / (float)(SuperSamples * SuperSamples);
                    pixels[py * width + px] = new Color32((byte)(c.r * 255f + 0.5f), (byte)(c.g * 255f + 0.5f), (byte)(c.b * 255f + 0.5f), (byte)(alpha * 255f + 0.5f));
                }
            }
        }

        private static bool Inside(float x, float y, float[] outline, bool shirt)
        {
            if (PointInPolygon(x, y, outline))
            {
                return true;
            }

            return shirt && (InNeckHole(x, y) || InCollar(x, y));
        }

        private static bool InEllipse(float x, float y, float rx, float ry)
        {
            float dx = (x - NeckX) / rx, dy = (y - NeckY) / ry;
            return dx * dx + dy * dy <= 1f;
        }

        private static bool InNeckHole(float x, float y) => y <= NeckY && InEllipse(x, y, NeckRx, NeckRy);

        private static bool InCollar(float x, float y) => y <= CollarTop && InEllipse(x, y, NeckRx + CollarWidth, NeckRy + CollarWidth) && !InEllipse(x, y, NeckRx, NeckRy);

        private static bool PointInPolygon(float x, float y, float[] poly)
        {
            bool inside = false;
            int n = poly.Length / 2;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float xi = poly[i * 2], yi = poly[i * 2 + 1], xj = poly[j * 2], yj = poly[j * 2 + 1];
                if ((yi > y) != (yj > y) && x < (xj - xi) * (y - yi) / (yj - yi) + xi)
                {
                    inside = !inside;
                }
            }

            return inside;
        }

        private static Color ShirtColor(float x, float y, KitColors kit, Color trim)
        {
            if (InNeckHole(x, y))
            {
                return Skin;
            }

            if (InCollar(x, y))
            {
                return trim;
            }

            float mx = x > ShirtGeoW * 0.5f ? ShirtGeoW - x : x;     // espejo: el puño y la manga son iguales de los dos lados
            bool sleeve = y > SleeveBottom && (x < SleeveEdge || x > ShirtGeoW - SleeveEdge);
            if (sleeve && (mx - 6f) * 0.57f + (y - 106f) * 0.823f < CuffThickness)
            {
                return trim;
            }

            Color c = kit.Shirt;
            if (sleeve)
            {
                c = kit.Pattern == KitPattern.Sleeves ? kit.Secondary : Scale(kit.Shirt, DarkenSleeve);
            }
            else
            {
                c = TorsoPattern(x, y, kit);
            }

            float shade = 1f - TopShade * (1f - y / ShirtGeoH);
            if (y < HemHeight)
            {
                shade *= HemShade;
            }

            return Scale(c, shade);
        }

        private static Color TorsoPattern(float x, float y, KitColors kit)
        {
            switch (kit.Pattern)
            {
                case KitPattern.Stripes:
                    return x >= StripeFrom && x < StripeTo && (int)((x - StripeFrom) / ((StripeTo - StripeFrom) / StripeCount)) % 2 == 1 ? kit.Secondary : kit.Shirt;
                case KitPattern.Band:
                    return y >= BandFrom && y <= BandTo ? kit.Secondary : kit.Shirt;
                case KitPattern.BandCenter:
                    if (y < CenterBandFrom || y > CenterBandTo)
                    {
                        return kit.Shirt;
                    }

                    return y >= CenterBandFrom + CenterBandInset && y <= CenterBandTo - CenterBandInset ? kit.Tertiary : kit.Secondary;
                case KitPattern.Sash: // del hombro izquierdo de quien la usa (a la derecha de la imagen) a la cadera derecha
                    float angle = SashAngle * Mathf.Deg2Rad;
                    return Mathf.Abs((x - ShirtGeoW * 0.5f) * Mathf.Cos(angle) - (y - SashCenterY) * Mathf.Sin(angle)) < SashHalfWidth ? kit.Secondary : kit.Shirt;
                case KitPattern.Chevron:
                    return Mathf.Abs(y - (ChevronBase + ChevronSlope * Mathf.Abs(x - ShirtGeoW * 0.5f))) < ChevronHalfThickness ? kit.Secondary : kit.Shirt;
                case KitPattern.Halves:
                    return x > ShirtGeoW * 0.5f ? kit.Secondary : kit.Shirt;
                default:
                    return kit.Shirt;
            }
        }

        private static Color ShortsColor(float x, float y, Color shorts, Color trim)
        {
            if (y > ShortsGeoH - 7f)
            {
                return trim;
            }

            return Scale(shorts, 1f - TopShade * (1f - y / ShortsGeoH));
        }

        private static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);
    }
}
