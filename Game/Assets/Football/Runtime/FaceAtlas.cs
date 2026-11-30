using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Textura de la cara: una RGBA32 de 128×128 (64 KB) dibujada por código y compartida por todos los jugadores, publicada como la textura global
    /// <c>_FootballFace</c>. Cada canal es una máscara y el shader las tiñe con el color del jugador (piel, pelo): R cejas (color del pelo), G ojos (esclerótica)
    /// y labios (según la altura), B iris y pupila, A sombras (párpados, cuencas, fosas nasales, línea de la boca, poros). Se proyecta de frente sobre la cabeza.
    /// </summary>
    public static class FaceAtlas
    {
        /// <summary>Lado de la textura en píxeles.</summary>
        public const int Size = 128;
        /// <summary>Ancho de la cara que cubre la textura, en metros de la cabeza (sin escala).</summary>
        public const float WidthMetres = 0.24f;
        /// <summary>Alto que cubre la textura (desde la base del mentón), en metros de la cabeza.</summary>
        public const float HeightMetres = 0.26f;
        /// <summary>Altura (V) bajo la que el canal G son labios y sobre la que son ojos.</summary>
        public const float LipEyeSplitV = 0.45f;

        private const float EyeX = 0.036f, EyeY = 0.158f, EyeHalfWidth = 0.02f, EyeUpper = 0.0098f, EyeLower = 0.0075f;
        private const float IrisRadius = 0.0088f, PupilRadius = 0.0038f, IrisLift = 0.0012f;
        private const float BrowInnerX = 0.012f, BrowSpanX = 0.054f, BrowBaseY = 0.18f, BrowArch = 0.0095f, BrowThick = 0.0078f, BrowThin = 0.0034f;
        private const float MouthY = 0.075f, MouthHalfWidth = 0.024f, UpperLipTop = 0.088f, LowerLipBottom = 0.063f;
        private const float NoseY = 0.108f, NostrilX = 0.0095f;
        private const float PoreStrength = 0.1f, PoreBase = 0.05f;   // el canal A vale PoreBase sin sombra: el shader resta ese valor, así los poros oscurecen y aclaran un poco

        private static byte[] _pixels;

        /// <summary>Crea la textura (si hace falta) y la publica para los shaders. Es seguro llamarla más de una vez.</summary>
        public static void Publish()
        {
            if (_pixels == null)
            {
                _pixels = Build();
                var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "FootballFace", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                texture.LoadRawTextureData(_pixels);
                texture.Apply(false, true);
                Shader.SetGlobalTexture(Shader.PropertyToID("_FootballFace"), texture);
            }
        }

        /// <summary>Píxeles RGBA de la cara (fila 0 = abajo). Público para poder dibujarla y probarla sin Unity.</summary>
        public static byte[] Build()
        {
            var pixels = new byte[Size * Size * 4];
            for (int py = 0; py < Size; py++)
            {
                for (int px = 0; px < Size; px++)
                {
                    float x = ((px + 0.5f) / Size - 0.5f) * WidthMetres, y = (py + 0.5f) / Size * HeightMetres;
                    float hair = 0f, white = 0f, iris = 0f, shade = 0f;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Eye(x - side * EyeX, y - EyeY, side, ref white, ref iris, ref shade);
                        hair = Mathf.Max(hair, Brow(x * side, y, px, py));
                        shade += Gauss(x - side * EyeX, y - (EyeY + 0.014f), 0.03f, 0.007f) * 0.18f;      // pliegue del párpado
                        shade += Gauss(x - side * EyeX, y - (EyeY - 0.017f), 0.026f, 0.006f) * 0.1f;      // ojera
                        shade += Gauss(x - side * 0.014f, y - 0.128f, 0.005f, 0.026f) * 0.1f;             // costado del puente de la nariz
                        shade += Gauss(x - side * NostrilX, y - NoseY, 0.0042f, 0.0032f) * 0.6f;           // fosa nasal
                        shade += Gauss(x - side * 0.036f, y - 0.088f, 0.004f, 0.02f) * 0.07f;             // surco nasolabial
                    }

                    white = Mathf.Max(white, Lips(x, y, ref shade));
                    shade += (Pores(px, py) - 0.5f) * PoreStrength + PoreBase;
                    int i = (py * Size + px) * 4;
                    pixels[i] = ToByte(hair);
                    pixels[i + 1] = ToByte(white);
                    pixels[i + 2] = ToByte(iris);
                    pixels[i + 3] = ToByte(shade);
                }
            }

            return pixels;
        }

        private static void Eye(float dx, float dy, int side, ref float white, ref float iris, ref float shade)
        {
            float t = Mathf.Clamp01(1f - (dx / EyeHalfWidth) * (dx / EyeHalfWidth));
            float limit = Mathf.Pow(t, 0.8f) * (dy >= 0f ? EyeUpper : EyeLower);
            float inside = limit > 0.0001f ? 1f - Smooth(0.82f, 1f, Mathf.Abs(dy) / limit) : 0f;
            if (inside > 0f)
            {
                white = Mathf.Max(white, inside);
                float ix = dx - side * 0.0015f, iy = dy - IrisLift;                                      // la mirada va un poco hacia adentro
                float r = Mathf.Sqrt(ix * ix + iy * iy);
                float ring = 1f - Smooth(IrisRadius * 0.85f, IrisRadius, r);
                float pupil = 1f - Smooth(PupilRadius * 0.8f, PupilRadius, r);
                float light = 1f - Smooth(0.0011f, 0.0018f, Mathf.Sqrt((ix + 0.0032f) * (ix + 0.0032f) + (iy - 0.0034f) * (iy - 0.0034f)));
                iris = Mathf.Max(iris, Mathf.Clamp01(Mathf.Max(ring * 0.55f, pupil) * (1f - light)) * inside);
            }

            // Línea del párpado superior: un trazo oscuro a lo largo del borde de arriba.
            float lid = Mathf.Abs(dy - limit) < 0.0013f && dy > 0f && Mathf.Abs(dx) < EyeHalfWidth * 1.05f ? 1f : 0f;
            shade += lid * 0.75f;
        }

        private static float Brow(float mirroredX, float y, int px, int py)
        {
            float t = (mirroredX - BrowInnerX) / BrowSpanX;
            if (t < -0.05f || t > 1.05f)
            {
                return 0f;
            }

            float tc = Mathf.Clamp01(t);
            float centre = BrowBaseY + BrowArch * (1f - (2f * tc - 1f) * (2f * tc - 1f)) * 0.9f - 0.0035f * tc * tc;
            float thick = Mathf.Lerp(BrowThick, BrowThin, tc * tc);
            float d = Mathf.Abs(y - centre) / (thick * 0.5f);
            float edge = 1f - Smooth(0.6f, 1f, d);
            float strand = 0.78f + 0.22f * Hash(px / 2, py);                                            // pelitos
            return Mathf.Clamp01(edge * strand * (1f - Smooth(0.85f, 1.05f, tc)) * Smooth(-0.05f, 0.1f, t));
        }

        private static float Lips(float x, float y, ref float shade)
        {
            float lx = x / MouthHalfWidth;
            if (Mathf.Abs(lx) > 1f)
            {
                return 0f;
            }

            float curve = 1f - lx * lx;
            float upper = (UpperLipTop - MouthY) * Mathf.Pow(curve, 0.7f), lower = (MouthY - LowerLipBottom) * Mathf.Pow(curve, 0.6f);
            float dy = y - MouthY;
            float lipMask = dy >= 0f ? 1f - Smooth(0.85f, 1f, dy / Mathf.Max(upper, 1e-4f)) : 1f - Smooth(0.85f, 1f, -dy / Mathf.Max(lower, 1e-4f));
            lipMask = Mathf.Clamp01(lipMask) * (1f - Smooth(0.85f, 1f, Mathf.Abs(lx)));
            float line = (1f - Smooth(0.0009f, 0.0018f, Mathf.Abs(dy + 0.0015f * (1f - 2f * lx * lx)))) * (1f - Smooth(0.8f, 1f, Mathf.Abs(lx)));
            shade += line;
            return lipMask;
        }

        private static float Gauss(float dx, float dy, float rx, float ry)
        {
            float a = dx / rx, b = dy / ry;
            return Mathf.Exp(-(a * a + b * b));
        }

        private static float Smooth(float e0, float e1, float v)
        {
            float t = Mathf.Clamp01((v - e0) / (e1 - e0));
            return t * t * (3f - 2f * t);
        }

        private static float Hash(int x, int y)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        // Poros y pequeñas irregularidades de la piel: ruido de valor de dos octavas (0–1, centrado en 0,5).
        private static float Pores(int px, int py) => Hash(px, py) * 0.6f + Hash(px / 3 + 101, py / 3 + 53) * 0.4f;

        private static byte ToByte(float v) => (byte)(Mathf.Clamp01(v) * 255f + 0.5f);
    }
}
