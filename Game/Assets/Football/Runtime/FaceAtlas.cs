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
        /// <summary>Lado de cada cara en píxeles.</summary>
        public const int CellSize = 128;
        /// <summary>Caras distintas en la textura (2 × 2).</summary>
        public const int Variants = 4;
        /// <summary>Lado de la textura en píxeles.</summary>
        public const int Size = CellSize * 2;
        /// <summary>Ancho de la cara que cubre cada celda, en metros de la cabeza (sin escala).</summary>
        public const float WidthMetres = 0.24f;
        /// <summary>Alto que cubre cada celda (desde la base del mentón), en metros de la cabeza.</summary>
        public const float HeightMetres = 0.26f;
        /// <summary>Altura (V de la celda) bajo la que el canal G son labios y sobre la que son ojos.</summary>
        public const float LipEyeSplitV = 0.45f;

        /// <summary>Rasgos de una cara: así se distinguen los jugadores aunque compartan la textura.</summary>
        private struct Face
        {
            public float EyeX, EyeY, EyeHalfWidth, EyeUpper, EyeLower, Iris, BrowY, BrowArch, BrowThick, BrowInnerX, MouthHalfWidth, LipUpper, LipLower, Stubble, NoseShade;
        }

        private static readonly Face[] Faces =
        {
            // 0 · media
            new Face { EyeX = 0.036f, EyeY = 0.158f, EyeHalfWidth = 0.02f, EyeUpper = 0.0098f, EyeLower = 0.0075f, Iris = 0.0088f, BrowY = 0.18f, BrowArch = 0.0095f, BrowThick = 0.0078f, BrowInnerX = 0.012f, MouthHalfWidth = 0.026f, LipUpper = 0.0085f, LipLower = 0.0105f, Stubble = 0f, NoseShade = 0.1f },
            // 1 · ojos separados, cejas gruesas y rectas, boca ancha
            new Face { EyeX = 0.039f, EyeY = 0.158f, EyeHalfWidth = 0.0215f, EyeUpper = 0.0092f, EyeLower = 0.007f, Iris = 0.0086f, BrowY = 0.177f, BrowArch = 0.005f, BrowThick = 0.0105f, BrowInnerX = 0.009f, MouthHalfWidth = 0.029f, LipUpper = 0.0075f, LipLower = 0.0095f, Stubble = 0.1f, NoseShade = 0.14f },
            // 2 · ojos achinados, cejas finas, barba incipiente
            new Face { EyeX = 0.034f, EyeY = 0.157f, EyeHalfWidth = 0.019f, EyeUpper = 0.0078f, EyeLower = 0.0062f, Iris = 0.0082f, BrowY = 0.181f, BrowArch = 0.0075f, BrowThick = 0.0052f, BrowInnerX = 0.014f, MouthHalfWidth = 0.025f, LipUpper = 0.0065f, LipLower = 0.0085f, Stubble = 0.5f, NoseShade = 0.09f },
            // 3 · ojos grandes, cejas arqueadas, sombra de barba marcada
            new Face { EyeX = 0.035f, EyeY = 0.159f, EyeHalfWidth = 0.0205f, EyeUpper = 0.0112f, EyeLower = 0.0082f, Iris = 0.0094f, BrowY = 0.184f, BrowArch = 0.0125f, BrowThick = 0.0072f, BrowInnerX = 0.013f, MouthHalfWidth = 0.0255f, LipUpper = 0.0078f, LipLower = 0.01f, Stubble = 0.85f, NoseShade = 0.12f }
        };

        private const float PupilRadius = 0.0038f, IrisLift = 0.0012f;
        private const float BrowSpanX = 0.054f, BrowThin = 0.0034f;
        private const float MouthY = 0.075f;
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

        /// <summary>Píxeles RGBA de las caras (fila 0 = abajo; las cuatro variantes en una grilla de 2 × 2, la 0 abajo a la izquierda). Público para dibujarla y probarla sin Unity.</summary>
        public static byte[] Build()
        {
            var pixels = new byte[Size * Size * 4];
            for (int variant = 0; variant < Variants; variant++)
            {
                Face face = Faces[variant];
                int ox = (variant % 2) * CellSize, oy = (variant / 2) * CellSize;
                for (int py = 0; py < CellSize; py++)
                {
                    for (int px = 0; px < CellSize; px++)
                    {
                        float x = ((px + 0.5f) / CellSize - 0.5f) * WidthMetres, y = (py + 0.5f) / CellSize * HeightMetres;
                        float hair = 0f, white = 0f, iris = 0f, shade = 0f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            Eye(face, x - side * face.EyeX, y - face.EyeY, side, ref white, ref iris, ref shade);
                            hair = Mathf.Max(hair, Brow(face, x * side, y, px, py));
                            shade += Gauss(x - side * face.EyeX, y - (face.EyeY + 0.014f), 0.03f, 0.007f) * 0.18f;      // pliegue del párpado
                            shade += Gauss(x - side * face.EyeX, y - (face.EyeY - 0.017f), 0.026f, 0.006f) * 0.1f;      // ojera
                            shade += Gauss(x - side * 0.014f, y - 0.128f, 0.005f, 0.026f) * face.NoseShade;             // costado del puente de la nariz
                            shade += Gauss(x - side * NostrilX, y - NoseY, 0.0042f, 0.0032f) * 0.6f;                    // fosa nasal
                            shade += Gauss(x - side * 0.036f, y - 0.088f, 0.004f, 0.02f) * 0.07f;                      // surco nasolabial
                        }

                        white = Mathf.Max(white, Lips(face, x, y, ref shade));
                        hair = Mathf.Max(hair, Stubble(face, x, y, px, py));
                        shade += (Pores(px, py) - 0.5f) * PoreStrength + PoreBase;
                        int i = ((oy + py) * Size + ox + px) * 4;
                        pixels[i] = ToByte(hair);
                        pixels[i + 1] = ToByte(white);
                        pixels[i + 2] = ToByte(iris);
                        pixels[i + 3] = ToByte(shade);
                    }
                }
            }

            return pixels;
        }

        private static void Eye(Face f, float dx, float dy, int side, ref float white, ref float iris, ref float shade)
        {
            float t = Mathf.Clamp01(1f - (dx / f.EyeHalfWidth) * (dx / f.EyeHalfWidth));
            float limit = Mathf.Pow(t, 0.8f) * (dy >= 0f ? f.EyeUpper : f.EyeLower);
            float inside = limit > 0.0001f ? 1f - Smooth(0.82f, 1f, Mathf.Abs(dy) / limit) : 0f;
            if (inside > 0f)
            {
                white = Mathf.Max(white, inside);
                float ix = dx - side * 0.0015f, iy = dy - IrisLift;                                      // la mirada va un poco hacia adentro
                float r = Mathf.Sqrt(ix * ix + iy * iy);
                float ring = 1f - Smooth(f.Iris * 0.85f, f.Iris, r);
                float pupil = 1f - Smooth(PupilRadius * 0.8f, PupilRadius, r);
                float light = 1f - Smooth(0.0011f, 0.0018f, Mathf.Sqrt((ix + 0.0032f) * (ix + 0.0032f) + (iy - 0.0034f) * (iy - 0.0034f)));
                iris = Mathf.Max(iris, Mathf.Clamp01(Mathf.Max(ring * 0.55f, pupil) * (1f - light)) * inside);
            }

            // Línea del párpado superior: un trazo oscuro a lo largo del borde de arriba.
            float lid = Mathf.Abs(dy - limit) < 0.0013f && dy > 0f && Mathf.Abs(dx) < f.EyeHalfWidth * 1.05f ? 1f : 0f;
            shade += lid * 0.75f;
        }

        private static float Brow(Face f, float mirroredX, float y, int px, int py)
        {
            float t = (mirroredX - f.BrowInnerX) / BrowSpanX;
            if (t < -0.05f || t > 1.05f)
            {
                return 0f;
            }

            float tc = Mathf.Clamp01(t);
            float centre = f.BrowY + f.BrowArch * (1f - (2f * tc - 1f) * (2f * tc - 1f)) * 0.9f - 0.0035f * tc * tc;
            float thick = Mathf.Lerp(f.BrowThick, BrowThin, tc * tc);
            float d = Mathf.Abs(y - centre) / (thick * 0.5f);
            float edge = 1f - Smooth(0.6f, 1f, d);
            float strand = 0.78f + 0.22f * Hash(px / 2, py);                                            // pelitos
            return Mathf.Clamp01(edge * strand * (1f - Smooth(0.85f, 1.05f, tc)) * Smooth(-0.05f, 0.1f, t));
        }

        /// <summary>Labios finos y casi rectos: el de arriba más delgado, el de abajo un poco más lleno, con la boca como una línea que baja en las comisuras.</summary>
        private static float Lips(Face f, float x, float y, ref float shade)
        {
            float lx = x / f.MouthHalfWidth;
            if (Mathf.Abs(lx) > 1f)
            {
                return 0f;
            }

            float corner = 1f - Smooth(0.7f, 1f, Mathf.Abs(lx));                                          // los labios se afinan hacia las comisuras
            float mouth = MouthY - 0.0022f * lx * lx;                                                      // la línea de la boca baja un poco en los costados
            float dy = y - mouth;
            float span = dy >= 0f ? f.LipUpper * (1f - 0.35f * lx * lx) : f.LipLower * (1f - 0.25f * lx * lx);
            float lipMask = (1f - Smooth(0.78f, 1f, Mathf.Abs(dy) / Mathf.Max(span * corner, 1e-4f))) * corner;
            float line = (1f - Smooth(0.0007f, 0.0014f, Mathf.Abs(dy + 0.0004f))) * (1f - Smooth(0.85f, 1f, Mathf.Abs(lx)));
            shade += line * 0.95f;
            return lipMask * 0.8f;
        }

        /// <summary>Barba incipiente: puntitos del color del pelo sobre la mandíbula, el mentón y el bigote (más densos cuanto mayor es <c>Stubble</c>).</summary>
        private static float Stubble(Face f, float x, float y, int px, int py)
        {
            if (f.Stubble <= 0f)
            {
                return 0f;
            }

            float jaw = Smooth(0.13f, 0.09f, y) * Smooth(0.118f, 0.08f, Mathf.Abs(x) + (y - 0.07f) * 0.25f);           // mandíbula y mentón
            float moustache = (1f - Smooth(0.0f, 0.016f, Mathf.Abs(y - 0.103f))) * (1f - Smooth(0.016f, 0.03f, Mathf.Abs(x)));
            float mouthClear = 1f - Gauss(x, y - 0.0745f, 0.03f, 0.011f);                                                  // sin barba en los labios
            float density = Mathf.Max(jaw * 0.8f, moustache * 0.9f) * mouthClear * f.Stubble;
            return Hash(px + 17, py + 31) < density ? 0.42f : 0f;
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
