using System.Collections.Generic;
using Football.Core.Data;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Dibuja el escudo de fantasía de un club: silueta curva, marco metálico biselado, el diseño de la camiseta adentro, brillo de esmalte y, si se pide, la cinta donde van las
    /// siglas. Usa solo los colores del club; no reproduce ningún escudo real (D-12). Lo usan los menús (<see cref="ClubCrest"/>) y el pecho de los jugadores (<see cref="ChestCrests"/>).
    /// La forma y la luz son las mismas para todos los clubes: se calculan una vez por tamaño y cada escudo solo pone sus colores.
    /// </summary>
    public static class CrestArt
    {
        /// <summary>Ancho del escudo respecto de su alto.</summary>
        public const float Aspect = 0.82f;
        /// <summary>Altura del centro de la cinta de las siglas (0 abajo, 1 arriba).</summary>
        public const float RibbonY = 0.36f;

        private const int SuperSamples = 2;
        // Silueta: u de −1 a 1 y v de 0 (punta) a 1.
        private const float HalfWidth = 0.95f, TopV = 0.985f, TopDip = 0.12f, TipV = 0.012f, WaistV = 0.52f, SideCurve = 0.8f, CentreV = 0.54f;
        // Capas, de afuera hacia adentro, como escala de la silueta respecto del centro: contorno oscuro, marco y línea interior.
        private const float FrameFrom = 0.945f, FrameTo = 0.83f, FieldFrom = 0.795f, ShadeDepth = 0.12f, FieldTop = 0.9f, FieldBottom = 0.12f;
        // Sin cinta es el escudo chico (el pecho, la miniatura): marco más grueso y sin línea interior, que de lejos lo ensuciaría.
        private const float SmallFrameFrom = 0.955f, SmallFrameTo = 0.79f, SmallMetalFloor = 0.35f;
        private const float RibbonHalf = 0.118f, RibbonEdge = 0.022f, RibbonBend = 0.02f, RibbonTint = 0.1f;
        private const float Gloss = 0.16f, LightX = -0.5f, LightY = 0.86f;
        private const int Stripes = 5, ShadeSteps = 3;
        private const float PlainContrast = 0.25f, VividSaturation = 0.35f;
        // Alto de la imagen según el tamaño en pantalla: chico, mediano y grande.
        private const float SmallCrest = 64f, MediumCrest = 120f;
        private const int SmallPixels = 96, MediumPixels = 160, LargePixels = 256;
        private static readonly Color Ink = new Color(0.03f, 0.045f, 0.09f), Silver = new Color(0.8f, 0.84f, 0.9f);
        private static readonly Dictionary<int, Texel[]> Shapes = new Dictionary<int, Texel[]>();
        private static readonly Dictionary<string, Texture2D> Images = new Dictionary<string, Texture2D>();
        private static Color32[] _draft = new Color32[0];

        // Un píxel del molde: cuánto lleva del contorno, del marco, de blanco y del diseño de la camiseta, en 1/Steps (bytes: el molde grande ocupa 270 KB y no 1 MB).
        private const float Steps = 200f;
        private struct Texel
        {
            public byte Ink, Frame, White, Field, Alpha;
        }

        /// <summary>Imagen del escudo de un club para los menús (se pinta la primera vez y después se reutiliza).</summary>
        /// <param name="kit">Camiseta titular del club.</param>
        /// <param name="size">Alto en pantalla.</param>
        /// <param name="ribbon">Con la cinta oscura para las siglas.</param>
        public static Texture2D Image(KitColors kit, float size, bool ribbon)
        {
            int height = size <= SmallCrest ? SmallPixels : size <= MediumCrest ? MediumPixels : LargePixels, width = Mathf.RoundToInt(height * Aspect);
            string key = KeyOf(kit) + height + ribbon;
            if (!Images.TryGetValue(key, out Texture2D image) || image == null)
            {
                if (_draft.Length != width * height)
                {
                    _draft = new Color32[width * height]; // el borrador se reutiliza: una lista de escudos son todos del mismo tamaño
                }

                Paint(kit, ribbon, _draft, width, 0, 0, width, height);
                image = new Texture2D(width, height, TextureFormat.RGBA32, true) { name = "Escudo", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                image.SetPixels32(_draft);
                image.Apply(true, true);
                Images[key] = image;
            }

            return image;
        }

        /// <summary>Identifica el diseño de una camiseta: dos camisetas con la misma clave llevan el mismo escudo.</summary>
        /// <param name="kit">Camiseta.</param>
        public static string KeyOf(KitColors kit) =>
            (int)kit.Pattern + ColorUtility.ToHtmlStringRGB(kit.Shirt) + ColorUtility.ToHtmlStringRGB(kit.Secondary) + ColorUtility.ToHtmlStringRGB(kit.Tertiary);

        /// <summary>Pinta el escudo en un rectángulo de un arreglo de píxeles (fila 0 = abajo). Lo de afuera queda transparente.</summary>
        /// <param name="kit">Camiseta titular del club.</param>
        /// <param name="ribbon">Con la cinta oscura para las siglas.</param>
        /// <param name="pixels">Imagen.</param>
        /// <param name="stride">Ancho de la imagen (píxeles).</param>
        /// <param name="x0">Columna donde empieza el escudo.</param>
        /// <param name="y0">Fila donde empieza el escudo.</param>
        /// <param name="width">Ancho del escudo (píxeles).</param>
        /// <param name="height">Alto del escudo (píxeles).</param>
        public static void Paint(KitColors kit, bool ribbon, Color32[] pixels, int stride, int x0, int y0, int width, int height)
        {
            Texel[] shape = Shape(width, height, ribbon);
            Color frame = FrameColor(kit);
            KitColors art = FieldOf(kit);
            float bottom = ribbon ? RibbonY + RibbonHalf : FieldBottom;
            for (int y = 0, i = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++, i++)
                {
                    Texel t = shape[i];
                    float dark = t.Ink / Steps, metal = t.Frame / Steps, white = t.White / Steps;
                    Color c = new Color(Ink.r * dark + frame.r * metal + white, Ink.g * dark + frame.g * metal + white, Ink.b * dark + frame.b * metal + white);
                    if (t.Field > 0)
                    {
                        // Dos muestras en diagonal: las franjas inclinadas no quedan dentadas.
                        Color a = FieldAt(art, (x + 0.25f) / width, (y + 0.25f) / height, bottom), b = FieldAt(art, (x + 0.75f) / width, (y + 0.75f) / height, bottom);
                        float half = t.Field / Steps * 0.5f;
                        c = new Color(c.r + (a.r + b.r) * half, c.g + (a.g + b.g) * half, c.b + (a.b + b.b) * half);
                    }

                    pixels[(y0 + y) * stride + x0 + x] = new Color32(ToByte(c.r), ToByte(c.g), ToByte(c.b), t.Alpha);
                }
            }
        }

        /// <summary>Color del marco: el secundario si es un color; si es blanco, negro o se confunde con la camiseta, plata.</summary>
        /// <param name="kit">Camiseta titular del club.</param>
        public static Color FrameColor(KitColors kit)
        {
            Color c = kit.Secondary;
            float max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
            return max - min > VividSaturation && Contrast(kit) > PlainContrast ? c : Silver;
        }

        private static float Contrast(KitColors kit) => Mathf.Abs(kit.Secondary.r - kit.Shirt.r) + Mathf.Abs(kit.Secondary.g - kit.Shirt.g) + Mathf.Abs(kit.Secondary.b - kit.Shirt.b);

        // Con el pecho liso, el escudo lleva una franja del segundo color (o blanca si no se distingue).
        private static KitColors FieldOf(KitColors kit)
        {
            if (kit.Pattern == KitPattern.Solid || kit.Pattern == KitPattern.Sleeves)
            {
                kit.Pattern = KitPattern.Band;
                kit.Secondary = Contrast(kit) > PlainContrast ? kit.Secondary : Color.white;
            }

            return kit;
        }

        // El diseño entra entero en lo que se ve del campo (con la cinta, la parte de arriba).
        private static Color FieldAt(KitColors art, float x, float y, float bottom) =>
            BannerArt.PatternAt(art, Mathf.Clamp((x - 0.5f) / (FieldFrom * HalfWidth) + 0.5f, 0f, 0.999f), (FieldTop - y) / (FieldTop - bottom), Stripes);

        private static Texel[] Shape(int width, int height, bool ribbon)
        {
            int key = (width * 4096 + height) * 2 + (ribbon ? 1 : 0);
            if (Shapes.TryGetValue(key, out Texel[] shape))
            {
                return shape;
            }

            shape = new Texel[width * height];
            const int samples = SuperSamples * SuperSamples;
            for (int i = 0; i < shape.Length; i++)
            {
                Vector4 sum = default;
                int covered = 0;
                for (int s = 0; s < samples; s++)
                {
                    float u = (i % width + (s % SuperSamples + 0.5f) / SuperSamples) / width * 2f - 1f, v = (i / width + (s / SuperSamples + 0.5f) / SuperSamples) / height;
                    if (Sample(ribbon, u, v, out Vector4 t))
                    {
                        sum = new Vector4(sum.x + t.x, sum.y + t.y, sum.z + t.z, sum.w + t.w);
                        covered++;
                    }
                }

                float k = covered > 0 ? Steps / covered : 0f;
                // Afuera, el color del contorno con alfa 0: al achicar la imagen el borde no se aclara.
                shape[i] = new Texel { Ink = covered > 0 ? ToStep(sum.x * k) : (byte)Steps, Frame = ToStep(sum.y * k), White = ToStep(sum.z * k), Field = ToStep(sum.w * k), Alpha = (byte)(covered * 255 / samples) };
            }

            Shapes[key] = shape;
            return shape;
        }

        private static bool Inside(float u, float v, float scale)
        {
            float au = Mathf.Abs(u) / scale, sv = (v - CentreV) / scale + CentreV;
            if (au > HalfWidth || sv < TipV || sv > TopV - TopDip * au * (1f - au))
            {
                return false;
            }

            return sv >= WaistV || au < HalfWidth * Mathf.Pow(Mathf.Sin((sv - TipV) / (WaistV - TipV) * Mathf.PI * 0.5f), SideCurve);
        }

        private static byte ToStep(float v) => (byte)Mathf.Clamp(v + 0.5f, 0f, 255f);

        // Un punto del escudo: x contorno, y marco, z blanco, w diseño de la camiseta.
        private static bool Sample(bool ribbon, float u, float v, out Vector4 texel)
        {
            if (ribbon)
            {
                float d = Mathf.Abs(v - RibbonY - RibbonBend * (u * u - 0.35f));
                if (d < RibbonHalf)
                {
                    float tint = RibbonTint * (1f + (v - RibbonY) / RibbonHalf);
                    texel = d > RibbonHalf - RibbonEdge ? Metal(0.35f) : new Vector4(1f - tint, tint, 0f, 0f);
                    return true;
                }
            }

            texel = new Vector4(1f, 0f, 0f, 0f);
            if (!Inside(u, v, 1f))
            {
                return false;
            }

            float frameFrom = ribbon ? FrameFrom : SmallFrameFrom, frameTo = ribbon ? FrameTo : SmallFrameTo, field = ribbon ? FieldFrom : SmallFrameTo;
            if (!Inside(u, v, frameFrom))
            {
                return true;
            }

            if (!Inside(u, v, frameTo))
            {
                float ny = (v - CentreV) * 2f, lit = (ny * LightY + u * LightX) / (Mathf.Sqrt(u * u + ny * ny) + 0.0001f);
                texel = !ribbon ? Metal(Mathf.Max(lit, 0f) * (1f - SmallMetalFloor) + SmallMetalFloor)
                    : Metal(Inside(u, v, (frameFrom + frameTo) * 0.5f) ? -lit : lit); // bisel: la cara de adentro mira para el otro lado
                return true;
            }

            if (!Inside(u, v, field))
            {
                return true;
            }

            float light = 0.86f + 0.3f * v;
            for (int k = 1; k <= ShadeSteps; k++)
            {
                light *= Inside(u, v, field - ShadeDepth * k / ShadeSteps) ? 1f : 0.93f; // hundido respecto del marco
            }

            float gloss = v > 0.7f + 0.13f * u * u - 0.16f * u ? Gloss : 0f; // brillo del esmalte
            texel = new Vector4(0f, 0f, gloss, light * (1f - gloss));
            return true;
        }

        // Metal pintado: oscuro del lado de la sombra y con un destello casi blanco donde le pega la luz.
        private static Vector4 Metal(float lit)
        {
            float flash = Mathf.Clamp01(lit - 0.45f) * 0.9f;
            return new Vector4(0f, (0.78f + 0.34f * lit) * (1f - flash), flash, 0f);
        }

        private static byte ToByte(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
    }
}
