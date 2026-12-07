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

        /// <summary>Cuántos rostros distintos puede pedir un jugador (<c>BodySpec.FaceVariant</c>): con cabeza procedural se repiten las <see cref="Variants"/> caras; con cabezas importadas son bases × formas (<see cref="ImportedHead.Looks"/>).</summary>
        public const int Looks = ImportedHead.Looks;
        /// <summary>Lado de la textura en píxeles.</summary>
        public const int Size = CellSize * 2;
        /// <summary>Ancho de la cara que cubre cada celda, en metros de la cabeza (sin escala).</summary>
        public const float WidthMetres = 0.24f;
        /// <summary>Alto que cubre cada celda (desde la base del mentón), en metros de la cabeza.</summary>
        public const float HeightMetres = 0.26f;
        /// <summary>Celda de los ojos de las cabezas importadas (con cabezas importadas, la cuarta de la textura): un solo ojo centrado, que vale para todas.</summary>
        public const int EyeCell = 3;
        /// <summary>Ancho y alto que cubre la celda de los ojos, en metros de la cabeza: cuatro veces más fina que la cara, porque el iris mide apenas un centímetro.</summary>
        public const float EyeWidthMetres = 0.06f, EyeHeightMetres = 0.065f;
        /// <summary>Altura (V de la celda) bajo la que el canal G son labios y sobre la que son ojos.</summary>
        public const float LipEyeSplitV = 0.45f;

        /// <summary>Rasgos de una cara: así se distinguen los jugadores aunque compartan la textura.</summary>
        private struct Face
        {
            public float EyeX, EyeY, EyeHalfWidth, EyeUpper, EyeLower, Iris, BrowY, BrowArch, BrowThick, BrowInnerX, MouthHalfWidth, LipUpper, LipLower, Stubble, NoseShade, NoseWidth, NoseBridge, Cheek, Jaw, Socket; public int Beard;
        }

        private static readonly Face[] Faces =
        {
            // 0 · media
            new Face { EyeX = 0.036f, EyeY = 0.158f, EyeHalfWidth = 0.02f, EyeUpper = 0.0098f, EyeLower = 0.0075f, Iris = 0.0088f, BrowY = 0.18f, BrowArch = 0.0095f, BrowThick = 0.0078f, BrowInnerX = 0.012f, MouthHalfWidth = 0.03f, LipUpper = 0.0076f, LipLower = 0.0102f, Stubble = 0f, Beard = 0, NoseShade = 0.1f, NoseWidth = 1f, NoseBridge = 0.5f, Cheek = 0.5f, Jaw = 0.5f, Socket = 0.5f },
            // 1 · ojos separados, cejas gruesas y rectas, boca ancha
            new Face { EyeX = 0.039f, EyeY = 0.158f, EyeHalfWidth = 0.0215f, EyeUpper = 0.0092f, EyeLower = 0.007f, Iris = 0.0086f, BrowY = 0.177f, BrowArch = 0.005f, BrowThick = 0.0105f, BrowInnerX = 0.009f, MouthHalfWidth = 0.033f, LipUpper = 0.0072f, LipLower = 0.0098f, Stubble = 0.9f, Beard = 2, NoseShade = 0.14f, NoseWidth = 1.2f, NoseBridge = 0.8f, Cheek = 0.7f, Jaw = 0.85f, Socket = 0.8f },
            // 2 · ojos achinados, cejas finas, barba incipiente
            new Face { EyeX = 0.034f, EyeY = 0.157f, EyeHalfWidth = 0.019f, EyeUpper = 0.0078f, EyeLower = 0.0062f, Iris = 0.0082f, BrowY = 0.181f, BrowArch = 0.0075f, BrowThick = 0.0052f, BrowInnerX = 0.014f, MouthHalfWidth = 0.028f, LipUpper = 0.0064f, LipLower = 0.0086f, Stubble = 0.55f, Beard = 1, NoseShade = 0.09f, NoseWidth = 0.85f, NoseBridge = 0.35f, Cheek = 0.35f, Jaw = 0.65f, Socket = 0.35f },
            // 3 · ojos grandes, cejas arqueadas, sombra de barba marcada
            new Face { EyeX = 0.035f, EyeY = 0.159f, EyeHalfWidth = 0.0205f, EyeUpper = 0.0112f, EyeLower = 0.0082f, Iris = 0.0094f, BrowY = 0.184f, BrowArch = 0.0125f, BrowThick = 0.0072f, BrowInnerX = 0.013f, MouthHalfWidth = 0.0305f, LipUpper = 0.0078f, LipLower = 0.0108f, Stubble = 0.85f, Beard = 3, NoseShade = 0.12f, NoseWidth = 1.1f, NoseBridge = 0.65f, Cheek = 0.85f, Jaw = 1f, Socket = 0.6f }
        };

        private const float PupilRadius = 0.0038f, IrisLift = 0.0012f;
        private const float BrowSpanX = 0.054f, BrowThin = 0.0034f;
        private const float MouthY = 0.075f, LipTint = 0.7f;           // los labios casi no se tiñen: la boca se lee por su línea y su sombra
        private const float CheekY = 0.105f, CheekX = 0.052f, JawY = 0.045f, EyeLashLift = 0.0016f;
        private const float PhiltrumX = 0.0048f, PhiltrumY = 0.093f, BowHeight = 0.3f, BowDip = 0.2f, UpperLipShare = 0.82f;
        private const float NoseY = 0.108f, NostrilX = 0.0095f;
        private const float BrowReach = 1.4f, BrowBulk = 1.5f;
        private const float EyeIrisRadius = 0.0105f, EyePupilRadius = 0.0042f, EyeLightX = 0.0034f, EyeLightY = 0.0036f, EyeLightRadius = 0.0017f;
        private const float Flush = 0.16f, NoseFlush = 0.14f;
        private const float DesignChinY = 0.012f;   // altura del mentón y de los rasgos en la cara con la que se dibujaron los detalles
        private const float PoreStrength = 0.1f, PoreBase = 0.05f;   // el canal A vale PoreBase sin sombra: el shader resta ese valor, así los poros oscurecen y aclaran un poco

        private const float StubbleDensity = 1.5f, StubbleInk = 0.26f;   // más puntos pero más tenues: se lee como sombra de barba y no como suciedad

        private static byte[] _pixels;
        private static Texture2D _texture;
        private static float[][] _imported;

        /// <summary>
        /// Elige qué caras lleva la textura: con <paramref name="importedHeads"/> (rasgos de cada cabeza importada, de <c>SkinnedBodyGeometry.FaceLandmarksOf</c>) las celdas 0, 1, … son las de
        /// esas cabezas (cejas, sombras, labios y poros alineados con su malla, sin ojos: los ojos son geometría); con null, las cuatro caras de siempre para la cabeza procedural.
        /// Si la textura ya estaba publicada se vuelve a subir.
        /// </summary>
        /// <param name="importedHeads">Un arreglo por cabeza: EyeX, EyeY, NoseY, MouthY, ChinY; o null.</param>
        public static void Configure(float[][] importedHeads)
        {
            _imported = importedHeads != null && importedHeads.Length > 0 ? importedHeads : null;
            _pixels = null;
            if (_texture != null)
            {
                Upload();
            }
        }

        /// <summary>Crea la textura (si hace falta) y la publica para los shaders. Es seguro llamarla más de una vez.</summary>
        public static void Publish()
        {
            if (_pixels == null || _texture == null)
            {
                Upload();
            }
        }

        private static void Upload()
        {
            _pixels = Build(_imported);
            if (_texture == null)
            {
                _texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false) { name = "FootballFace", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }

            _texture.LoadRawTextureData(_pixels);
            _texture.Apply(false, false);
            Shader.SetGlobalTexture(Shader.PropertyToID("_FootballFace"), _texture);
        }

        /// <summary>Píxeles RGBA de las caras (fila 0 = abajo; las cuatro variantes en una grilla de 2 × 2, la 0 abajo a la izquierda). Público para dibujarla y probarla sin Unity.</summary>
        public static byte[] Build() => Build(null);

        /// <summary>Píxeles RGBA con las caras de las cabezas importadas en las primeras celdas (ver <see cref="Configure"/>); con null, las cuatro caras procedurales.</summary>
        /// <param name="importedHeads">Rasgos de cada cabeza importada, o null.</param>
        public static byte[] Build(float[][] importedHeads)
        {
            var pixels = new byte[Size * Size * 4];
            for (int variant = 0; variant < Variants; variant++)
            {
                Face face = Faces[variant];
                if (importedHeads != null && variant == EyeCell)
                {
                    PaintEyeCell(pixels, (variant % 2) * CellSize, (variant / 2) * CellSize);
                    continue;
                }

                float[] head = importedHeads != null && variant < importedHeads.Length ? importedHeads[variant] : null;
                if (head != null)
                {
                    face.BrowThick *= BrowBulk; // las cejas pintadas sobre la cabeza real se ven más llenas que las del diseño plano
                    face.Beard = 0; // el vello facial es geometría de la cabeza (barba y bigote modelados): nada pintado debajo
                }

                int ox = (variant % 2) * CellSize, oy = (variant / 2) * CellSize;
                for (int py = 0; py < CellSize; py++)
                {
                    for (int px = 0; px < CellSize; px++)
                    {
                        float x = ((px + 0.5f) / CellSize - 0.5f) * WidthMetres, y = (py + 0.5f) / CellSize * HeightMetres;
                        if (head != null)
                        {
                            x *= face.EyeX / head[0]; // se lleva el punto de la cabeza importada a las proporciones de la cara con la que se diseñó el dibujo
                            y = ToDesignY(head, y);
                        }

                        float hair = 0f, white = 0f, iris = 0f, shade = 0f;
                        for (int side = -1; side <= 1; side += 2)
                        {
                            if (head == null)
                            {
                                Eye(face, x - side * face.EyeX, y - face.EyeY, side, ref white, ref iris, ref shade); // con cabeza importada los ojos son malla, no pintura
                            }

                            hair = Mathf.Max(hair, Brow(face, x * side, y, px, py));
                            shade += Gauss(x - side * face.EyeX, y - (face.EyeY + 0.014f), 0.03f, 0.007f) * (head != null ? 0.1f : 0.18f);      // pliegue del párpado
                            shade += Gauss(x - side * face.EyeX, y - (face.EyeY - 0.017f), 0.026f, 0.006f) * 0.1f;      // ojera
                            shade += Gauss(x - side * 0.014f * face.NoseWidth, y - 0.128f, 0.005f, 0.026f) * face.NoseShade;   // costado del puente de la nariz
                            shade += Gauss(x - side * NostrilX * face.NoseWidth, y - NoseY, 0.0042f, 0.0032f) * 0.6f;           // fosa nasal
                            shade += Gauss(x - side * 0.0135f * face.NoseWidth, y - (NoseY + 0.004f), 0.0045f, 0.0052f) * 0.22f; // ala de la nariz
                            shade += Gauss(x - side * 0.03f, y - (face.EyeY + 0.011f), 0.026f, 0.0085f) * 0.2f * face.Socket;   // cuenca bajo la ceja
                            shade += Gauss(x - side * CheekX, y - CheekY, 0.026f, 0.02f) * 0.13f * face.Cheek;                  // hueco bajo el pómulo
                            shade += Gauss(x - side * 0.056f, y - 0.185f, 0.012f, 0.026f) * 0.1f;                               // sien
                            shade += Mathf.Clamp01((Mathf.Abs(x) - 0.088f) / 0.03f) * Smooth(0.14f, 0.04f, y) * 0.14f * face.Jaw; // línea de la mandíbula
                            shade += Gauss(x - side * 0.036f, y - 0.088f, 0.004f, 0.02f) * 0.07f;                      // surco nasolabial
                        }

                        shade += Gauss(x, y - (NoseY - 0.0085f), 0.0095f * face.NoseWidth, 0.0045f) * 0.3f;                       // sombra bajo la punta de la nariz
                        shade += Gauss(x, y - 0.136f, 0.0042f, 0.02f) * 0.06f * face.NoseBridge;                                    // puente central
                        shade += Gauss(x, y - 0.0525f, 0.016f, 0.0065f) * 0.17f;                                                    // hueco bajo el labio inferior
                        shade += Gauss(x, y - 0.025f, 0.02f, 0.012f) * 0.05f * face.Jaw;                                            // mentón
                        white = Mathf.Max(white, Lips(face, x, y, ref shade));
                        hair = Mathf.Max(hair, Stubble(face, x, y, px, py));
                        shade += (Pores(px, py) - 0.5f) * PoreStrength + PoreBase;
                        if (head != null)
                        {
                            white = Mathf.Max(white, Gauss(Mathf.Abs(x) - CheekX, y - CheekY, 0.026f, 0.02f) * Flush * face.Cheek + Gauss(x, y - NoseY, 0.012f, 0.008f) * NoseFlush); // rubor: mejillas y punta de la nariz un poco más rojizas
                        }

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
            shade += lid * 0.85f;
            float lash = Mathf.Abs(dy - limit - EyeLashLift) < 0.0016f && dy > 0f && dx * side > -0.3f * f.EyeHalfWidth && dx * side < f.EyeHalfWidth * 1.05f ? 0.55f : 0f;   // pestañas: el borde se engrosa hacia afuera
            shade += lash;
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

        /// <summary>Labios con arco de cupido: el de arriba más fino y con dos picos, el de abajo más lleno, la boca como una línea que baja en las comisuras y el surco bajo la nariz.</summary>
        private static float Lips(Face f, float x, float y, ref float shade)
        {
            float lx = x / f.MouthHalfWidth;
            shade += Gauss(Mathf.Abs(x) - PhiltrumX, y - PhiltrumY, 0.0022f, 0.0085f) * 0.1f;                  // surco entre la nariz y el labio
            if (Mathf.Abs(lx) > 1f)
            {
                return 0f;
            }

            float corner = 1f - Smooth(0.72f, 1f, Mathf.Abs(lx));                                          // los labios se afinan hacia las comisuras
            float mouth = MouthY - 0.0022f * lx * lx;                                                      // la línea de la boca baja un poco en los costados
            float dy = y - mouth;
            float ax = Mathf.Abs(lx);
            float bow = 1f + BowHeight * Smooth(0f, 0.3f, ax) * (1f - Smooth(0.3f, 0.75f, ax)) - BowDip * (1f - Smooth(0f, 0.16f, ax));   // dos picos y una muesca al centro
            float span = dy >= 0f ? f.LipUpper * bow * (1f - 0.3f * lx * lx) : f.LipLower * (1f - 0.3f * lx * lx);
            float lipMask = (1f - Smooth(0.8f, 1f, Mathf.Abs(dy) / Mathf.Max(span * corner, 1e-4f))) * corner;
            float line = (1f - Smooth(0.0007f, 0.0015f, Mathf.Abs(dy + 0.0004f))) * (1f - Smooth(0.85f, 1f, ax));
            shade += line * 0.95f;
            return lipMask * (dy >= 0f ? LipTint * UpperLipShare : LipTint);
        }

        /// <summary>Vello facial del color del pelo según el estilo: 1 sombra de barba, 2 candado con bigote, 3 barba corta completa. Sin vello sobre los labios.</summary>
        private static float Stubble(Face f, float x, float y, int px, int py)
        {
            if (f.Beard == 0)
            {
                return 0f;
            }

            float ax = Mathf.Abs(x);
            float mouthClear = 1f - Gauss(x, y - 0.0745f, 0.029f, 0.0085f);
            float noise = Hash(px + 17, py + 31);
            if (f.Beard == 2)
            {
                float moustache = (1f - Smooth(0.0045f, 0.0075f, Mathf.Abs(y - 0.0925f))) * (1f - Smooth(0.022f, 0.03f, ax));
                float chinWidth = Mathf.Lerp(0.011f, 0.024f, Smooth(0.012f, 0.05f, y));                                  // el candado se afina hacia la punta del mentón
                float chin = (1f - Smooth(chinWidth * 0.7f, chinWidth, ax)) * Smooth(0.058f, 0.05f, y) * Smooth(0.008f, 0.022f, y);
                float link = (1f - Smooth(0.0035f, 0.006f, Mathf.Abs(ax - 0.0295f))) * Smooth(0.045f, 0.06f, y) * Smooth(0.095f, 0.085f, y);
                float solid = Mathf.Max(moustache, Mathf.Max(chin, link * 0.9f)) * mouthClear;
                return solid * (0.62f + 0.38f * noise) * f.Stubble;
            }

            if (f.Beard == 3)
            {
                float jaw = Smooth(0.092f, 0.082f, y) * (1f - Smooth(0.058f, 0.085f, ax + (y - 0.04f) * 0.35f)) * Smooth(0.016f, 0.03f, y);
                float sideburn = Smooth(0.05f, 0.058f, ax) * Smooth(0.15f, 0.12f, y) * Smooth(0.07f, 0.09f, y) * 0.7f;
                float moustache = (1f - Smooth(0.0f, 0.016f, Mathf.Abs(y - 0.099f))) * (1f - Smooth(0.02f, 0.034f, ax));
                float solid = Mathf.Max(jaw, Mathf.Max(sideburn, moustache * 0.9f)) * mouthClear;
                return solid * (0.45f + 0.4f * noise) * f.Stubble;
            }

            float jawLine = Smooth(0.13f, 0.09f, y) * Smooth(0.118f, 0.08f, ax + (y - 0.07f) * 0.25f);                    // sombra de barba: mandíbula, mentón y bigote
            float lip = (1f - Smooth(0.0f, 0.016f, Mathf.Abs(y - 0.103f))) * (1f - Smooth(0.016f, 0.03f, ax));
            float density = Mathf.Max(jawLine * 0.8f, lip * 0.9f) * mouthClear * f.Stubble;
            return noise < Mathf.Min(1f, density * StubbleDensity) ? StubbleInk : 0f;
        }

        // Celda de los ojos: iris con fibras claras y anillo oscuro en el borde (límbico), pupila, brillo de la ventana y sombra del párpado superior sobre el globo.
        // Coordenadas relativas al centro del ojo; R no se usa, G vale 0 (la esclerótica es el color de la malla), B es iris y pupila, A la sombra.
        private static void PaintEyeCell(byte[] pixels, int ox, int oy)
        {
            for (int py = 0; py < CellSize; py++)
            {
                for (int px = 0; px < CellSize; px++)
                {
                    float x = ((px + 0.5f) / CellSize - 0.5f) * EyeWidthMetres, y = ((py + 0.5f) / CellSize - 0.5f) * EyeHeightMetres;
                    float r = Mathf.Sqrt(x * x + y * y);
                    float angle = Mathf.Atan2(y, x);
                    float disc = 1f - Smooth(EyeIrisRadius * 0.92f, EyeIrisRadius, r);
                    float fibre = Hash(Mathf.FloorToInt((angle + Mathf.PI) * 18f), 3) * 2f - 1f;                       // fibras radiales del iris
                    float depth = 1f - Mathf.Clamp01(r / EyeIrisRadius);
                    float iris = (0.5f + 0.1f * fibre * (0.4f + depth)) + 0.12f * Smooth(0.78f * EyeIrisRadius, 0.97f * EyeIrisRadius, r);   // el centro más claro y el borde más oscuro
                    float pupil = 1f - Smooth(EyePupilRadius * 0.8f, EyePupilRadius, r);
                    float lx = x - EyeLightX, ly = y - EyeLightY;
                    float light = 1f - Smooth(EyeLightRadius * 0.6f, EyeLightRadius, Mathf.Sqrt(lx * lx + ly * ly));
                    float b = Mathf.Clamp01(Mathf.Max(iris * disc, pupil) * (1f - light));
                    float shade = PoreBase;
                    shade += Gauss(x, y - 0.0125f, 0.03f, 0.0085f) * 0.55f;                                       // sombra del párpado superior
                    shade += Gauss(x, y + 0.012f, 0.03f, 0.007f) * 0.12f;                                         // y, más leve, del inferior
                    shade += Smooth(0.011f, 0.021f, Mathf.Abs(x)) * 0.3f;                                         // los rincones del ojo, más oscuros
                    int i = ((oy + py) * Size + ox + px) * 4;
                    pixels[i] = 0;
                    pixels[i + 1] = 0;
                    pixels[i + 2] = ToByte(b);
                    pixels[i + 3] = ToByte(shade);
                }
            }
        }

        // Altura (en el espacio de la cabeza importada) → altura equivalente en el diseño: lineal por tramos entre mentón, boca, nariz y ojos; debajo del mentón 1:1 y encima de los ojos con BrowReach.
        private static float ToDesignY(float[] head, float y)
        {
            float[] from = { head[4], head[3], head[2], head[1] };            // mentón, boca, nariz, ojos de la cabeza importada
            float[] to = { DesignChinY, MouthY, NoseY, Faces[0].EyeY };      // los mismos rasgos en el diseño
            if (y <= from[0])
            {
                return to[0] + (y - from[0]);
            }

            for (int k = 1; k < from.Length; k++)
            {
                if (y <= from[k])
                {
                    return Mathf.Lerp(to[k - 1], to[k], (y - from[k - 1]) / Mathf.Max(1e-5f, from[k] - from[k - 1]));
                }
            }

            return to[3] + (y - from[3]) * BrowReach; // las cejas de la cabeza real están más cerca del ojo que en el diseño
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
