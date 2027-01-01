using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Textura procedural del césped: franjas de corte con borde suave, ruido de varias escalas (manchones de sol y sombra, moteado), veta fina en el
    /// sentido del corte y zonas gastadas con borde irregular frente a los arcos, en los puntos penales y en el medio. Se genera una vez (y se reutiliza
    /// entre partidos) y se dibuja con una sola malla y un material sin iluminación: es barato para el A13. Todo es determinista (ruido con semilla, sin
    /// <c>Random</c>); los colores y las intensidades salen de <see cref="PitchTuning"/>.
    /// </summary>
    public static class PitchTexture
    {
        private const float LargeNoiseMeters = 14f, MidNoiseMeters = 1.6f, WornNoiseMeters = 0.8f;
        private const float GrainAcross = 8f, GrainAlong = 1.5f, GrainWhiteShare = 0.3f, YellowShift = 0.5f, WornFloor = 0.55f, WornEdge = 0.2f, WornGoalWidthFactor = 1.7f;
        private const float GoalWornCenter = 0.45f, GoalWornRadius = 0.55f, PoolCenter = 0.55f, PoolRadius = 0.7f;
        private static Texture2D _cached;
        private static string _cachedKey;

        /// <summary>Medidas del campo que la textura necesita.</summary>
        public struct Layout
        {
            /// <summary>Mitad del largo del campo (m).</summary>
            public float HalfLength;
            /// <summary>Mitad del ancho del campo (m).</summary>
            public float HalfWidth;
            /// <summary>Césped que se extiende más allá de las líneas (m).</summary>
            public float Margin;
            /// <summary>Mitad del ancho del arco (m).</summary>
            public float GoalHalfWidth;
            /// <summary>Distancia del punto penal a la línea de gol (m).</summary>
            public float PenaltySpotDistance;
        }

        /// <summary>Textura del césped para el campo dado: la reutiliza si ya se generó con los mismos datos.</summary>
        /// <param name="tuning">Aspecto del césped.</param>
        /// <param name="layout">Medidas del campo.</param>
        /// <returns>La textura (sin copia en memoria del procesador).</returns>
        public static Texture2D Get(PitchTuning tuning, Layout layout)
        {
            int quality = GraphicsQuality.Level;
            int requested = quality <= 0 ? Math.Min(tuning.TextureWidth, tuning.LowQualityWidth)
                : quality >= 2 ? Math.Min(2048, tuning.TextureWidth * 4 / 3) : tuning.TextureWidth;
            int w = Mathf.Max(64, requested);
            int filtering = quality >= GraphicsQuality.PcLevel ? Mathf.Clamp(tuning.Aniso, 4, 8) : quality >= 2 ? 4 : 2;
            string key = w + "|" + filtering + "|" + tuning.Seed + "|" + layout.HalfLength + "|" + layout.HalfWidth + "|" + layout.Margin
                         + "|" + layout.GoalHalfWidth + "|" + layout.PenaltySpotDistance + "|" + tuning.MowBands + "|" + tuning.PatchStrength + "|" + tuning.GrainStrength
                         + "|" + tuning.EdgeShade + "|" + tuning.EdgeShadeMeters + "|" + tuning.LightPool + "|" + tuning.MottleStrength + "|" + tuning.StripeSoftness
                         + "|" + tuning.WornStrength + "|" + tuning.WornGoalDepth + "|" + tuning.WornSpotRadius + "|" + tuning.Base + tuning.MowLight + tuning.MowDark + tuning.Worn;
            if (_cached != null && key == _cachedKey)
            {
                return _cached;
            }

            int h = Mathf.Max(32, Mathf.RoundToInt(w * (layout.HalfWidth + layout.Margin) / (layout.HalfLength + layout.Margin)));
            Color32[] pixels = Generate(tuning, layout, w, h);
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true);
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Trilinear; // sin bandas al cambiar de nivel de mip sobre las franjas
            texture.anisoLevel = filtering;
            texture.SetPixels32(pixels);
            texture.Apply(true, true);
            _cached = texture;
            _cachedKey = key;
            return texture;
        }

        /// <summary>Calcula los píxeles de la textura (la fila 0 es el borde de abajo, z negativo).</summary>
        /// <param name="t">Aspecto del césped.</param>
        /// <param name="l">Medidas del campo.</param>
        /// <param name="w">Ancho en píxeles.</param>
        /// <param name="h">Alto en píxeles.</param>
        public static Color32[] Generate(PitchTuning t, Layout l, int w, int h)
        {
            var result = new Color32[w * h];
            float spanX = 2f * (l.HalfLength + l.Margin), spanZ = 2f * (l.HalfWidth + l.Margin);
            int bands = Math.Max(2, t.MowBands);
            float band = 2f * l.HalfLength / bands;
            float goalHalf = l.GoalHalfWidth * WornGoalWidthFactor;
            float goalRadiusX = t.WornGoalDepth * GoalWornRadius;
            for (int py = 0; py < h; py++)
            {
                float z = -(l.HalfWidth + l.Margin) + (py + 0.5f) / h * spanZ;
                for (int px = 0; px < w; px++)
                {
                    float x = -(l.HalfLength + l.Margin) + (px + 0.5f) / w * spanX;
                    float r, g, b;
                    bool inside = Math.Abs(x) <= l.HalfLength && Math.Abs(z) <= l.HalfWidth;
                    if (inside)
                    {
                        float pos = (x + l.HalfLength) / band;
                        int index = Math.Min(bands - 1, (int)pos);
                        float frac = pos - index;
                        float edge = Math.Min(frac, 1f - frac) * band;
                        float own = index % 2 == 0 ? 1f : 0f;
                        float tone = Lerp(1f - own, own, 0.5f + 0.5f * Smooth(0f, Math.Max(0.01f, t.StripeSoftness), edge));
                        r = Lerp(t.MowDark.r, t.MowLight.r, tone);
                        g = Lerp(t.MowDark.g, t.MowLight.g, tone);
                        b = Lerp(t.MowDark.b, t.MowLight.b, tone);
                    }
                    else
                    {
                        r = t.Base.r;
                        g = t.Base.g;
                        b = t.Base.b;
                    }

                    float large = Fbm(x / LargeNoiseMeters, z / LargeNoiseMeters, t.Seed);                                 // sol y sombra, humedad
                    float mid = Noise(x / MidNoiseMeters, z / MidNoiseMeters, t.Seed + 11);                                 // moteado
                    float streak = Noise(x * GrainAcross, z * GrainAlong, t.Seed + 23) * (1f - GrainWhiteShare)            // veta en el sentido del corte
                                   + (Hash(px, py, t.Seed + 31) * 2f - 1f) * GrainWhiteShare;                                 // y grano de cada pixel
                    float light = 1f + t.PatchStrength * large + t.MottleStrength * mid + t.GrainStrength * streak;
                    float toBorder = Math.Min(l.HalfLength + l.Margin - Math.Abs(x), l.HalfWidth + l.Margin - Math.Abs(z));
                    light *= 1f - t.EdgeShade * (1f - Smooth(0f, Math.Max(0.01f, t.EdgeShadeMeters), toBorder));            // sombra de las tribunas en el borde
                    light *= 1f + t.LightPool * PoolLight(x / (l.HalfLength + l.Margin), z / (l.HalfWidth + l.Margin));     // zonas bajo los cuatro focos
                    // El grano claro de las hojas calienta el verde sin aclarar toda la franja.
                    float grassTone = YellowShift * t.PatchStrength * large + t.GrainStrength * 0.4f * streak;
                    r *= light * (1f + grassTone);
                    b *= light * (1f - grassTone);
                    g *= light;

                    float wear = 0f;
                    if (inside)
                    {
                        float along = Math.Abs(x); // las zonas son simétricas: basta probar con el arco más próximo
                        float goalFrom = l.HalfLength - t.WornGoalDepth * GoalWornCenter;
                        wear = Falloff((along - goalFrom) / goalRadiusX, z / goalHalf);
                        float spotFrom = l.HalfLength - l.PenaltySpotDistance;
                        wear = Math.Max(wear, Falloff((along - spotFrom) / t.WornSpotRadius, z / t.WornSpotRadius));

                        wear = Math.Max(wear, Falloff(x / t.WornSpotRadius, z / t.WornSpotRadius));
                        wear *= WornFloor + (1f - WornFloor) * (0.5f + 0.5f * Noise(x / WornNoiseMeters, z / WornNoiseMeters, t.Seed + 47)); // borde roto, no un óvalo liso
                    }

                    float k = Math.Min(1f, wear * t.WornStrength);
                    r = Lerp(r, t.Worn.r * light, k);
                    g = Lerp(g, t.Worn.g * light, k);
                    b = Lerp(b, t.Worn.b * light, k);
                    result[py * w + px] = new Color32(To8(r), To8(g), To8(b), 255);
                }
            }

            return result;
        }

        /// <summary>Resplandor suave de los focos de las esquinas (0–1): más luz hacia cada esquina y menos en los lados.</summary>
        private static float PoolLight(float nx, float nz)
        {
            float dx = Math.Abs(nx) - PoolCenter, dz = Math.Abs(nz) - PoolCenter;
            return 1f - Smooth(0f, PoolRadius, (float)Math.Sqrt(dx * dx + dz * dz));
        }

        /// <summary>1 en el centro de una elipse, que baja hasta 0 en su borde (con una franja de transición).</summary>
        private static float Falloff(float nx, float nz)
        {
            float d = (float)Math.Sqrt(nx * nx + nz * nz);
            return 1f - Smooth(1f - WornEdge * 2f, 1f, d);
        }

        private static byte To8(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255f + 0.5f)));

        private static float Lerp(float a, float b, float t) => a + (b - a) * t;

        private static float Smooth(float a, float b, float v)
        {
            float t = Math.Max(0f, Math.Min(1f, (v - a) / Math.Max(1e-5f, b - a)));
            return t * t * (3f - 2f * t);
        }

        /// <summary>Número entre 0 y 1 fijo para una celda y una semilla (sin estado: no usa generadores aleatorios).</summary>
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / (float)0x1000000;
            }
        }

        /// <summary>Ruido de valores suave entre -1 y 1.</summary>
        private static float Noise(float x, float y, int seed)
        {
            int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
            float fx = x - xi, fy = y - yi;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Lerp(Hash(xi, yi, seed), Hash(xi + 1, yi, seed), fx);
            float b = Lerp(Hash(xi, yi + 1, seed), Hash(xi + 1, yi + 1, seed), fx);
            return Lerp(a, b, fy) * 2f - 1f;
        }

        private static float Fbm(float x, float y, int seed) =>
            (Noise(x, y, seed) * 0.55f + Noise(x * 2.1f, y * 2.1f, seed + 5) * 0.3f + Noise(x * 4.3f, y * 4.3f, seed + 9) * 0.15f);
    }
}
