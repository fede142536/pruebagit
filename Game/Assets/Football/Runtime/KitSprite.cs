using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Dibuja en una textura la silueta natural de la camiseta (hombros inclinados, cuello redondo con vivo, mangas anguladas con puño) y del pantalón
    /// (cintura y piernas separadas), con el diseño de la equipación recortado a esa forma y luz de estudio: volumen, pliegues, costuras y un filo claro que la despega del fondo
    /// (D-238). La forma y la luz se calculan una sola vez para todas las camisetas y cada textura se guarda por equipación.
    /// </summary>
    public static class KitSprite
    {
        /// <summary>Ancho de la textura de la camiseta, en píxeles.</summary>
        public const int ShirtPixelsW = 240;
        /// <summary>Alto de la textura de la camiseta, en píxeles.</summary>
        public const int ShirtPixelsH = 172;
        /// <summary>Ancho de la textura del pantalón, en píxeles.</summary>
        public const int ShortsPixelsW = 130;
        /// <summary>Alto de la textura del pantalón, en píxeles.</summary>
        public const int ShortsPixelsH = 62;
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
        private const float HemHeight = 7f, StitchWidth = 1.1f, StitchShade = 0.8f, StitchGap = 2.6f;
        // Luz de la prenda: de arriba a la izquierda. Volumen del torso, brillo del pecho, pliegues que nacen en la axila y caen al ruedo, y mangas.
        private const float LightTop = 1.1f, LightBottom = 0.86f, SideShade = 0.3f, GlowX = 96f, GlowY = 122f, GlowReach = 46f, Glow = 0.2f;
        private const float FoldDepth = 0.085f, FoldWidth = 13f, SeamShade = 0.72f, SeamWidth = 1.6f, SleeveUnder = 0.3f, RightSleeve = 0.92f;
        private const float EdgeWidth = 1.8f, EdgeLight = 0.2f, InsideShade = 0.42f, SheenShare = 0.55f;
        private const float NeckX = 120f, NeckY = 164f, NeckRx = 22f, NeckRy = 20f, CollarWidth = 5f, CollarTop = 166f;
        private const float CuffThickness = 7f;
        private const float StripeCount = 7f, StripeFrom = 60f, StripeTo = 180f;
        private const float BandFrom = 62f, BandTo = 94f;
        private const float CenterBandFrom = 60f, CenterBandTo = 98f, CenterBandInset = 7f;
        private const float SashAngle = 38f, SashHalfWidth = 15f, SashCenterY = 80f;
        private const float ChevronBase = 76f, ChevronSlope = 1.3f, ChevronHalfThickness = 16f;
        private const float ShortsFold = 0.09f, FlyX = 65f;

        private static readonly float[] ShirtOutline =
        {
            59f, 0f, 63f, 114f, 32f, 88f, 6f, 106f, 62f, 152f, 98f, 166f,
            142f, 166f, 178f, 152f, 234f, 106f, 208f, 88f, 177f, 114f, 181f, 0f
        };
        private static readonly float[] ShortsOutline = { 8f, 62f, 122f, 62f, 128f, 0f, 70f, 0f, 65f, 24f, 60f, 0f, 2f, 0f };
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Color32[] ShirtDraft = new Color32[ShirtPixelsW * ShirtPixelsH], ShortsDraft = new Color32[ShortsPixelsW * ShortsPixelsH]; // borradores: se reutilizan
        private static Thread[] _shirtMold, _shortsMold;

        // De qué está hecho cada punto de la prenda.
        private enum Zone : byte
        {
            None,
            Torso,
            Sleeve,
            Trim,
            Inside,
            Cloth
        }

        // Un píxel del molde: qué parte es, cuánta luz le da, cuánto cubre y si es el filo.
        private struct Thread
        {
            public Zone Zone;
            public byte Alpha;
            public bool Edge;
            public float Light;
        }

        /// <summary>Camiseta de una equipación (se crea la primera vez y después se reutiliza).</summary>
        /// <param name="kit">Colores y diseño.</param>
        /// <param name="trim">Color del cuello y los puños.</param>
        public static Sprite Shirt(KitColors kit, Color trim)
        {
            string key = "S" + kit.Pattern + ColorUtility.ToHtmlStringRGB(kit.Shirt) + ColorUtility.ToHtmlStringRGB(kit.Secondary)
                + ColorUtility.ToHtmlStringRGB(kit.Tertiary) + ColorUtility.ToHtmlStringRGB(trim);
            if (!Cache.TryGetValue(key, out Sprite sprite))
            {
                PaintShirt(kit, trim, ShirtDraft);
                sprite = Make(ShirtDraft, ShirtPixelsW, ShirtPixelsH);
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
                PaintShorts(shorts, trim, ShortsDraft);
                sprite = Make(ShortsDraft, ShortsPixelsW, ShortsPixelsH);
                Cache[key] = sprite;
            }

            return sprite;
        }

        /// <summary>Pinta la camiseta en un arreglo de píxeles (fila 0 = abajo). Público para poder probar el dibujo sin Unity.</summary>
        public static void PaintShirt(KitColors kit, Color trim, Color32[] pixels)
        {
            _shirtMold ??= Mold(ShirtPixelsW, ShirtPixelsH, ShirtGeoW, ShirtGeoH, ShirtOutline, true);
            Color sleeve = kit.Pattern == KitPattern.Sleeves ? kit.Secondary : kit.Shirt, inside = kit.Pattern == KitPattern.Stripes || kit.Pattern == KitPattern.Halves ? kit.Shirt : trim;
            bool plain = kit.Pattern == KitPattern.Solid || kit.Pattern == KitPattern.Sleeves;
            const float sx = ShirtGeoW / ShirtPixelsW, sy = ShirtGeoH / ShirtPixelsH;
            for (int i = 0; i < pixels.Length; i++)
            {
                Thread t = _shirtMold[i];
                Color c = t.Zone == Zone.Trim ? trim : t.Zone == Zone.Sleeve ? sleeve : t.Zone == Zone.Inside ? inside : kit.Shirt;
                if (t.Zone == Zone.Torso && !plain)
                {
                    int px = i % ShirtPixelsW, py = i / ShirtPixelsW; // dos muestras en diagonal: la banda y la V no quedan dentadas
                    c = Color.Lerp(TorsoPattern((px + 0.25f) * sx, (py + 0.25f) * sy, kit), TorsoPattern((px + 0.75f) * sx, (py + 0.75f) * sy, kit), 0.5f);
                }

                pixels[i] = Weave(c, t);
            }
        }

        /// <summary>Pinta el pantalón en un arreglo de píxeles (fila 0 = abajo).</summary>
        public static void PaintShorts(Color shorts, Color trim, Color32[] pixels)
        {
            _shortsMold ??= Mold(ShortsPixelsW, ShortsPixelsH, ShortsGeoW, ShortsGeoH, ShortsOutline, false);
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = Weave(_shortsMold[i].Zone == Zone.Trim ? trim : shorts, _shortsMold[i]);
            }
        }

        private static Sprite Make(Color32[] pixels, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
        }

        // Ilumina una tela: en la sombra conserva el color y, donde la luz pasa de 1, además de aclararse toma un brillo suave.
        private static Color32 Weave(Color c, Thread t)
        {
            if (t.Alpha == 0)
            {
                return default;
            }

            float shine = Mathf.Max(0f, t.Light - 1f) * SheenShare;
            c = new Color(Mathf.Clamp01(c.r * t.Light + shine), Mathf.Clamp01(c.g * t.Light + shine), Mathf.Clamp01(c.b * t.Light + shine));
            if (t.Edge)
            {
                c = Color.Lerp(c, Color.white, EdgeLight * (1f - c.grayscale)); // filo de luz: una camiseta oscura no se pierde en el fondo oscuro
            }

            return new Color32(ToByte(c.r), ToByte(c.g), ToByte(c.b), t.Alpha);
        }

        private static Thread[] Mold(int width, int height, float geoW, float geoH, float[] outline, bool shirt)
        {
            // La silueta se mira en las esquinas de cada píxel, que son compartidas: con una fila guardada alcanza para suavizar el borde.
            float sx = geoW / width, sy = geoH / height;
            var mold = new Thread[width * height];
            var below = new bool[width + 1];
            var above = new bool[width + 1];
            CornerRow(below, 0f, sx, outline, shirt);
            for (int py = 0; py < height; py++)
            {
                CornerRow(above, (py + 1) * sy, sx, outline, shirt);
                for (int px = 0; px < width; px++)
                {
                    int covered = (below[px] ? 1 : 0) + (below[px + 1] ? 1 : 0) + (above[px] ? 1 : 0) + (above[px + 1] ? 1 : 0);
                    if (covered == 0)
                    {
                        continue;
                    }

                    float x = (px + 0.5f) * sx, y = (py + 0.5f) * sy;
                    Thread t = shirt ? ShirtThread(x, y) : ShortsThread(x, y);
                    t.Alpha = (byte)(covered * 255 / 4);
                    t.Edge = covered < 4 || !Inside(x - EdgeWidth, y, outline, shirt) || !Inside(x + EdgeWidth, y, outline, shirt) || !Inside(x, y + EdgeWidth, outline, shirt);
                    mold[py * width + px] = t;
                }

                bool[] swap = below;
                below = above;
                above = swap;
            }

            return mold;
        }

        private static void CornerRow(bool[] row, float y, float sx, float[] outline, bool shirt)
        {
            for (int i = 0; i < row.Length; i++)
            {
                row[i] = Inside(i * sx, y, outline, shirt);
            }
        }

        private static byte ToByte(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);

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

        private static Thread ShirtThread(float x, float y)
        {
            if (InNeckHole(x, y))
            {
                // Se ve la espalda de la camiseta por dentro, más oscura hacia el fondo, y no piel: la prenda está sola.
                return new Thread { Zone = Zone.Inside, Light = InsideShade * (1.25f - 0.5f * Mathf.Clamp01((NeckY - y) / NeckRy)) };
            }

            if (InCollar(x, y) || y > NeckY && Mathf.Abs(x - NeckX) < NeckRx)
            {
                return new Thread { Zone = Zone.Trim, Light = 1f + 0.18f * (NeckX - x) / (NeckRx + CollarWidth) }; // el cuello (por detrás también) toma la luz de la izquierda
            }

            bool left = x < ShirtGeoW * 0.5f;
            float mx = left ? x : ShirtGeoW - x;     // espejo: el puño y la manga son iguales de los dos lados
            bool sleeve = y > SleeveBottom && mx < SleeveEdge;
            float cuff = (mx - 6f) * 0.57f + (y - 106f) * 0.823f; // distancia al borde de la manga
            float light = sleeve ? SleeveLight(mx, y, left) : TorsoLight(x, y);
            if (sleeve && Mathf.Abs(cuff - CuffThickness) < StitchWidth || !sleeve && (Mathf.Abs(y - HemHeight) < StitchWidth * 0.6f || Mathf.Abs(y - HemHeight - StitchGap) < StitchWidth * 0.5f))
            {
                light *= StitchShade; // costuras del puño y del ruedo
            }

            float seam = Mathf.Abs(mx - SleeveEdge - (y - SleeveBottom) * 0.04f);
            if (y > SleeveBottom && seam < SeamWidth)
            {
                light *= Mathf.Lerp(SeamShade, 1f, seam / SeamWidth);
            }

            return new Thread { Zone = !sleeve ? Zone.Torso : cuff < CuffThickness ? Zone.Trim : Zone.Sleeve, Light = light };
        }

        // Luz del torso: cilindro iluminado desde arriba a la izquierda, brillo en el pecho y pliegues que se abren hacia el ruedo.
        private static float TorsoLight(float x, float y)
        {
            float side = (x - ShirtGeoW * 0.5f) / (ShirtGeoW * 0.5f - SleeveEdge), up = y / ShirtGeoH;
            float light = Mathf.Lerp(LightBottom, LightTop, up) - SideShade * side * side * (side > 0f ? 1f : 0.65f);
            float gx = (x - GlowX) / GlowReach, gy = (y - GlowY) / GlowReach;
            light += Glow * Mathf.Exp(-gx * gx - gy * gy);
            float low = 1f - up, armpit = Mathf.Clamp01((Mathf.Abs(side) - 0.25f) * 1.4f);
            float drape = Mathf.Sin((x + side * low * 26f) / FoldWidth * 2.2f + Mathf.Sin(y / 31f) * 0.9f) * low;                        // caída hacia el ruedo
            float pull = Mathf.Sin((y + Mathf.Abs(x - ShirtGeoW * 0.5f) * 0.9f) / FoldWidth * 1.9f) * armpit * Mathf.Clamp01(1f - Mathf.Abs(y - 88f) / 46f); // tirones desde la axila
            return light + FoldDepth * (drape + pull);
        }

        private static float SleeveLight(float mx, float y, bool left)
        {
            float under = Mathf.Clamp01((152f - (SleeveEdge - mx) * 0.82f - y) / 44f); // 0 arriba del brazo, 1 abajo
            float fold = Mathf.Sin((mx * 0.8f - y * 0.55f) / FoldWidth * 3f) * FoldDepth * 0.8f;
            return (LightTop + 0.06f - SleeveUnder * under * under + fold) * (left ? 1f : RightSleeve);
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

        private static Thread ShortsThread(float x, float y)
        {
            float up = y / ShortsGeoH, leg = Mathf.Abs(x - FlyX) / FlyX;
            float light = Mathf.Lerp(LightBottom, LightTop, up) - SideShade * 0.6f * leg * leg + (x < FlyX ? 0.05f : -0.03f);
            light += ShortsFold * Mathf.Sin((x + (x - FlyX) * (1f - up) * 0.35f) / 6.2f) * (1f - up);
            if (y > ShortsGeoH - 7f)
            {
                return new Thread { Zone = Zone.Trim, Light = light };
            }

            if (Mathf.Abs(x - FlyX) < StitchWidth && y > 24f || Mathf.Abs(y - 4f) < StitchWidth * 0.6f)
            {
                light *= StitchShade; // costura del medio y dobladillo
            }

            return new Thread { Zone = Zone.Cloth, Light = light };
        }
    }
}
