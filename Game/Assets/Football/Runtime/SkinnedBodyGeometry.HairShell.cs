using System;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Pelo y barba de la cabeza importada: en vez de bloques y mechones sueltos, son cascarones que copian la superficie de la cabeza (cada vértice
    /// del pelo sale de uno de la piel, empujado a lo largo de su normal). Así el pelo y la barba siguen la forma real del cráneo y la mandíbula, la
    /// línea del nacimiento del pelo es suave (el color se mezcla con la piel en el borde) y los rulos son ondulaciones del mismo cascarón.
    /// </summary>
    public sealed partial class SkinnedBodyGeometry
    {
        /// <summary>Forma de un peinado respecto de los ojos (alturas en espacio de la cabeza) y de su cascarón (espesores).</summary>
        private struct HairShape
        {
            public float Front, Side, Back;        // altura de la línea del pelo al frente, a los costados y atrás, sobre la altura de los ojos
            public float Thick, FadeThick;         // espesor arriba y en los costados rapados
            public float FadeLow, FadeHigh;        // altura (sobre los ojos) donde el degradé pasa de rapado a largo; FadeHigh <= FadeLow = sin degradé
            public float Quiff, Lump, LumpFreq;    // volumen del jopo, altura y frecuencia de las ondulaciones
            public float SkinMix;                  // cuánto se parece al color de la piel (rapado)
        }

        private const float EyeballRadius = 0.0118f;
        private const int EyeballRings = 6, EyeballSides = 12;
        private const float EyeballReach = 1.75f; // hasta dónde sigue el globo (radianes desde la pupila): poco más que media esfera, el resto queda dentro de la cabeza

        // Dos globos oculares (casquete de esfera hacia adelante) centrados en los ojos de la cabeza; llevan el dibujo de la celda de ojos de FaceAtlas.
        private void BuildEyeballs(Vector3 left, Vector3 right, Bind bind)
        {
            for (int side = 0; side < 2; side++)
            {
                Vector3 centre = side == 0 ? left : right;
                BeginShell();
                for (int ring = 1; ring <= EyeballRings; ring++)
                {
                    float theta = EyeballReach * ring / EyeballRings;
                    for (int i = 0; i < EyeballSides; i++)
                    {
                        float phi = Mathf.PI * 2f * i / EyeballSides;
                        _local.Add(centre + new Vector3(Mathf.Sin(theta) * Mathf.Cos(phi), Mathf.Sin(theta) * Mathf.Sin(phi), Mathf.Cos(theta)) * EyeballRadius);
                    }
                }

                int pole = _local.Count;
                _local.Add(centre + new Vector3(0f, 0f, EyeballRadius));
                for (int i = 0; i < EyeballSides; i++)
                {
                    int j = (i + 1) % EyeballSides;
                    Tri(pole, i, j);
                    for (int ring = 0; ring < EyeballRings - 1; ring++)
                    {
                        int a = ring * EyeballSides;
                        Quad(a + i, a + EyeballSides + i, a + EyeballSides + j, a + j);
                    }
                }

                EndShell(HeadAt(Vector3.zero, Vector3.zero, Vector3.one), HeadSclera, bind, NoMask, Orientation.Centroid, DecalMode.Eye, (p, c) => c);
            }
        }

        private const float HairMinThick = 0.0016f, HairFeather = 0.014f, HairKeep = 0.05f, HairEdgeKeep = 0.5f; // el borde del casquete incluye las celdas medio cubiertas y las afina contra la piel
        private const float BeardThick = 0.0065f, MoustacheThick = 0.0045f;

        private Vector3[] _fitHead;
        private ImportedHead _fitSource;
        private Vector3 _fitLeftEye, _fitRightEye, _fitMouth;

        // Guarda la cabeza ya ajustada al tamaño del juego para armar encima el pelo y la barba.
        private void KeepFittedHead(ImportedHead head, Func<Vector3, Vector3> fit, Vector3 left, Vector3 right, Vector3 mouth)
        {
            _fitSource = head;
            _fitHead = new Vector3[head.Positions.Length];
            for (int i = 0; i < _fitHead.Length; i++)
            {
                _fitHead[i] = fit(head.Positions[i]);
            }

            _fitLeftEye = left;
            _fitRightEye = right;
            _fitMouth = mouth;
        }

        // Normal suave de cada vértice de la piel, hacia afuera del cráneo.
        private Vector3[] FittedNormals()
        {
            var normals = new Vector3[_fitHead.Length];
            Vector3 centre = new Vector3(0f, _fitLeftEye.y, 0f);
            ushort[] t = _fitSource.SkinTriangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 a = _fitHead[t[i]], b = _fitHead[t[i + 1]], c = _fitHead[t[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, (a + b + c) / 3f - centre) < 0f)
                {
                    n = -n;
                }

                normals[t[i]] += n;
                normals[t[i + 1]] += n;
                normals[t[i + 2]] += n;
            }

            for (int i = 0; i < normals.Length; i++)
            {
                float m = normals[i].magnitude;
                normals[i] = m > 1e-9f ? normals[i] / m : Vector3.up;
            }

            return normals;
        }

        private static HairShape ShapeOf(int style)
        {
            switch (style)
            {
                case 1: return new HairShape { Front = 0.085f, Side = 0.055f, Back = -0.02f, Thick = 0.017f, FadeThick = 0.0026f, FadeLow = 0.03f, FadeHigh = 0.1f, Quiff = 0.006f, Lump = 0.0015f, LumpFreq = 90f };
                case LongStyle: return new HairShape { Front = 0.085f, Side = -0.07f, Back = -0.4f, Thick = 0.015f, FadeThick = 0.015f, Lump = 0.0025f, LumpFreq = 100f };
                case BraidsStyle: return new HairShape { Front = 0.075f, Side = 0.03f, Back = -0.05f, Thick = 0.0045f, FadeThick = 0.0045f, SkinMix = 0.2f };
                case 3: return new HairShape { Front = 0.075f, Side = 0.03f, Back = -0.06f, Thick = 0.02f, FadeThick = 0.02f, Lump = 0.013f, LumpFreq = 150f };
                case 4: return new HairShape { Front = 0.08f, Side = 0.045f, Back = -0.03f, Thick = 0.0032f, FadeThick = 0.0032f, SkinMix = 0.55f };
                case 5: return new HairShape { Front = 0.09f, Side = 0.06f, Back = -0.01f, Thick = 0.016f, FadeThick = 0.003f, FadeLow = 0.04f, FadeHigh = 0.11f, Quiff = 0.034f, Lump = 0.002f, LumpFreq = 80f };
                case CurlyCropStyle: return new HairShape { Front = 0.078f, Side = 0.04f, Back = -0.04f, Thick = 0.016f, FadeThick = 0.016f, Lump = 0.008f, LumpFreq = 170f };
                case HighTopStyle: return new HairShape { Front = 0.085f, Side = 0.06f, Back = 0f, Thick = 0.02f, FadeThick = 0.0026f, FadeLow = 0.05f, FadeHigh = 0.13f, Quiff = 0.016f, SkinMix = 0.3f };
                case CurlFadeStyle: return new HairShape { Front = 0.085f, Side = 0.06f, Back = 0f, Thick = 0.02f, FadeThick = 0.0026f, FadeLow = 0.05f, FadeHigh = 0.12f, Lump = 0.011f, LumpFreq = 160f, SkinMix = 0.3f };
                default: return new HairShape { Front = 0.085f, Side = 0.05f, Back = -0.03f, Thick = 0.0125f, FadeThick = 0.0125f, Lump = 0.002f, LumpFreq = 90f };
            }
        }

        private static float Wobble(Vector3 p, float frequency, float phase) =>
            0.5f * (Mathf.Sin(p.x * frequency + phase) * Mathf.Sin(p.y * frequency * 1.13f + phase * 1.7f)
                + Mathf.Sin(p.z * frequency * 0.91f + phase * 0.6f) * Mathf.Sin((p.x + p.y) * frequency * 0.7f + 1.3f));

        // Cobertura (0–1) del pelo en un punto de la cabeza y su espesor.
        private float HairCover(HairShape s, Vector3 p, out float thick)
        {
            float eye = (_fitLeftEye.y + _fitRightEye.y) * 0.5f;
            float azimuth = Mathf.Abs(Mathf.Atan2(p.x, p.z)); // 0 al frente, π atrás
            float line = Mathf.Lerp(eye + s.Front, eye + s.Side, Smooth01(0.35f, 1.35f, azimuth));
            line = Mathf.Lerp(line, eye + s.Back, Smooth01(1.7f, 2.6f, azimuth));
            float cover = Smooth01(line, line + HairFeather, p.y);
            thick = s.FadeHigh > s.FadeLow ? Mathf.Lerp(s.FadeThick, s.Thick, Smooth01(eye + s.FadeLow, eye + s.FadeHigh, p.y)) : s.Thick;
            if (s.Quiff > 0f)
            {
                float dx = p.x / 0.07f, dy = (p.y - 0.255f) / 0.045f, dz = (p.z - 0.05f) / 0.075f;
                thick += s.Quiff * Mathf.Exp(-(dx * dx + dy * dy + dz * dz));
            }

            if (s.Lump > 0f)
            {
                float top = s.FadeHigh > s.FadeLow ? Smooth01(eye + s.FadeLow, eye + s.FadeHigh, p.y) : 1f; // los costados rapados no ondulan
                thick += s.Lump * top * Wobble(p, s.LumpFreq, _spec.FaceVariant * 1.7f);
            }

            thick = Mathf.Max(HairMinThick, thick);
            return cover;
        }

        // Arma el cascarón con los triángulos de la piel que tienen cobertura en sus tres vértices: cada vértice sube por su normal el espesor dado
        // (casi nada en el borde) y su color va de «raíz» (borde, mezclado con la piel) a «cuerpo» según la cobertura.
        private bool EmitShell(float[] cover, float[] thick, Color roots, Color body, Color material, Bind bind)
        {
            Vector3[] normals = FittedNormals();
            int n = _fitHead.Length;
            BeginShell();
            var map = new int[n];
            var weights = new System.Collections.Generic.List<float>();
            for (int i = 0; i < n; i++)
            {
                map[i] = -1;
            }

            ushort[] t = _fitSource.SkinTriangles;
            for (int i = 0; i < t.Length; i += 3)
            {
                if (cover[t[i]] < HairKeep || cover[t[i + 1]] < HairKeep || cover[t[i + 2]] < HairKeep)
                {
                    continue;
                }

                for (int k = 0; k < 3; k++)
                {
                    int v = t[i + k];
                    if (map[v] < 0)
                    {
                        map[v] = _local.Count;
                        _local.Add(_fitHead[v] + normals[v] * (HairMinThick + (thick[v] - HairMinThick) * Smooth01(0f, 0.6f, cover[v])));
                        weights.Add(cover[v]);
                    }

                    _localTris.Add(map[v]);
                }
            }

            return _localTris.Count > 0 && FinishShell(weights, roots, body, material, bind);
        }

        // Colorea y cierra el cascarón armado en _local / _localTris: en el borde (peso bajo) se funde con la piel y adentro tiene el color del pelo.
        private bool FinishShell(System.Collections.Generic.List<float> weights, Color roots, Color body, Color material, Bind bind, DecalMode decal = DecalMode.None, Orientation orientation = Orientation.Centroid)
        {
            var weightOf = new System.Collections.Generic.Dictionary<Vector3, float>();
            for (int i = 0; i < _local.Count; i++)
            {
                weightOf[_local[i]] = weights[i];
            }

            Func<Vector3, Color, Color> tint = (p, c) =>
            {
                float w = weightOf.TryGetValue(p, out float value) ? value : 1f;
                Color mixed = Color.Lerp(roots, body, Smooth01(0.1f, 0.9f, w));
                return new Color(mixed.r, mixed.g, mixed.b, c.a);
            };
            EndShell(HeadAt(Vector3.zero, Vector3.zero, Vector3.one), material, bind, NoMask, orientation, decal, tint);
            return true;
        }

        // ---- casquete de pelo: una rejilla propia (azimut × altura) que se apoya en la cabeza por trazado de rayos desde su centro ----

        private const int CapColumns = 40, CapRings = 22;
        private const float CapThetaMax = 2.3f;
        private static readonly System.Collections.Generic.Dictionary<ImportedHead, float[]> CapRadii = new System.Collections.Generic.Dictionary<ImportedHead, float[]>();

        private Vector3 CapCentre => new Vector3(0f, (_fitLeftEye.y + _fitRightEye.y) * 0.5f + 0.01f, -0.004f);

        private static Vector3 CapDirection(int ring, int column)
        {
            float theta = CapThetaMax * ring / CapRings, phi = Mathf.PI * 2f * column / CapColumns;
            float s = Mathf.Sin(theta);
            return new Vector3(s * Mathf.Sin(phi), Mathf.Cos(theta), s * Mathf.Cos(phi));
        }

        // Distancia desde el centro hasta la superficie de la piel en cada dirección de la rejilla (el primer golpe: la oreja queda afuera del cráneo y no la agranda).
        private float[] CapRadiiOfHead()
        {
            if (CapRadii.TryGetValue(_fitSource, out float[] known))
            {
                return known;
            }

            Vector3 origin = CapCentre;
            var radii = new float[(CapRings + 1) * CapColumns];
            ushort[] t = _fitSource.SkinTriangles;
            for (int ring = 0; ring <= CapRings; ring++)
            {
                for (int column = 0; column < CapColumns; column++)
                {
                    Vector3 dir = CapDirection(ring, ring == 0 ? 0 : column);
                    float near = float.MaxValue;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        if (RayHits(origin, dir, _fitHead[t[i]], _fitHead[t[i + 1]], _fitHead[t[i + 2]], out float distance) && distance < near)
                        {
                            near = distance;
                        }
                    }

                    radii[ring * CapColumns + column] = near < float.MaxValue ? near : 0.1f;
                }
            }

            CapRadii[_fitSource] = radii;
            return radii;
        }

        // Möller–Trumbore: distancia a lo largo del rayo hasta el triángulo (sin tener en cuenta hacia qué lado mira).
        private static bool RayHits(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float distance)
        {
            distance = 0f;
            Vector3 e1 = b - a, e2 = c - a, h = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-9f)
            {
                return false;
            }

            float f = 1f / det;
            Vector3 sv = o - a;
            float u = f * Vector3.Dot(sv, h);
            if (u < 0f || u > 1f)
            {
                return false;
            }

            Vector3 q = Vector3.Cross(sv, e1);
            float v = f * Vector3.Dot(d, q);
            if (v < 0f || u + v > 1f)
            {
                return false;
            }

            distance = f * Vector3.Dot(e2, q);
            return distance > 1e-5f;
        }

        private bool EmitCap(HairShape shape, Color roots, Color body, Color material, Bind bind, DecalMode decal = DecalMode.None)
        {
            float[] radii = CapRadiiOfHead();
            Vector3 centre = CapCentre;
            int count = (CapRings + 1) * CapColumns;
            var surface = new Vector3[count];
            var cover = new float[count];
            var thick = new float[count];
            for (int ring = 0; ring <= CapRings; ring++)
            {
                for (int column = 0; column < CapColumns; column++)
                {
                    int k = ring * CapColumns + column;
                    surface[k] = centre + CapDirection(ring, ring == 0 ? 0 : column) * radii[k];
                    cover[k] = HairCover(shape, surface[k], out thick[k]);
                }
            }

            BeginShell();
            var map = new int[count];
            var weights = new System.Collections.Generic.List<float>();
            for (int i = 0; i < count; i++)
            {
                map[i] = -1;
            }

            Action<int> use = k =>
            {
                if (map[k] >= 0)
                {
                    _localTris.Add(map[k]);
                    return;
                }

                Vector3 dir = (surface[k] - centre).normalized;
                map[k] = _local.Count;
                _local.Add(surface[k] + dir * (HairMinThick + (thick[k] - HairMinThick) * Smooth01(0f, 0.6f, cover[k])));
                weights.Add(cover[k]);
                _localTris.Add(map[k]);
            };
            for (int ring = 0; ring < CapRings; ring++)
            {
                for (int column = 0; column < CapColumns; column++)
                {
                    int next = (column + 1) % CapColumns;
                    int a = ring * CapColumns + column, b = ring * CapColumns + next;
                    int c = (ring + 1) * CapColumns + next, d = (ring + 1) * CapColumns + column;
                    if (ring == 0)
                    {
                        a = 0; // el polo es un solo vértice: sus triángulos se reducen
                        b = 0;
                        if (Mathf.Max(cover[0], Mathf.Max(cover[c], cover[d])) >= HairEdgeKeep)
                        {
                            use(0);
                            use(d);
                            use(c);
                        }

                        continue;
                    }

                    if (Mathf.Max(Mathf.Max(cover[a], cover[b]), Mathf.Max(cover[c], cover[d])) >= HairEdgeKeep)
                    {
                        use(a);
                        use(d);
                        use(c);
                        use(a);
                        use(c);
                        use(b);
                    }
                }
            }

            return _localTris.Count > 0 && FinishShell(weights, roots, body, material, bind, decal);
        }

        /// <summary>Peinado como cascarón sobre la cabeza importada. Devuelve falso solo si no hay cabeza ajustada (queda el peinado armado con piezas).</summary>
        private bool BuildHairShell(Color hair, Bind bind)
        {
            if (_fitHead == null)
            {
                return false;
            }

            int style = _spec.HairStyle;
            HairShape shape = ShapeOf(style);
            Color roots = Color.Lerp(_spec.Hair, _spec.Skin, 0.55f + shape.SkinMix * 0.3f);
            Color body = Color.Lerp(_spec.Hair, _spec.Skin, shape.SkinMix);
            bool ok = EmitCap(shape, roots, body, hair, bind, style == BraidsStyle ? DecalMode.Braids : DecalMode.None);
            if (ok && style == LongStyle)
            {
                EmitCurtain(hair, bind);
                EmitHeadband(bind);
            }
            else if (ok && style == BraidsStyle)
            {
                EmitHangingBraids(hair, bind);
            }

            return ok;
        }

        // ---- pelo largo: una cortina que cae desde el casquete por los costados y la nuca ----

        private const int LongStyle = 2;
        private const int CurtainColumns = 30, CurtainRings = 10;
        private const float CurtainStart = 1.9f;          // azimut (rad, 0 = frente) donde empieza la cortina; las orejas quedan adelante
        private const float CurtainTop = 0.17f, CurtainBackEnd = -0.085f, CurtainSideEnd = 0.03f;
        private const float CurtainThick = 0.0155f, CurtainFlare = 0.008f, CurtainRipple = 0.0022f;
        private const float CurtainHang = 0.97f;       // cuánto se angosta la cortina por cada tramo hacia abajo
        private const float SkullHalfWidth = 0.103f, SkullHalfDepth = 0.11f;
        private static readonly float[] CurtainSampleY = { 0.17f, 0.13f, 0.09f };
        private static readonly System.Collections.Generic.Dictionary<ImportedHead, float[]> CurtainRadii = new System.Collections.Generic.Dictionary<ImportedHead, float[]>();

        private static float CurtainAzimuth(int column) => CurtainStart + (Mathf.PI * 2f - 2f * CurtainStart) * column / CurtainColumns;

        // Radio del cráneo (rayo horizontal desde el eje) en cada columna y a tres alturas; la oreja se descarta acotando con una elipse del cráneo.
        private float[] CurtainRadiiOfHead()
        {
            if (CurtainRadii.TryGetValue(_fitSource, out float[] known))
            {
                return known;
            }

            var radii = new float[(CurtainColumns + 1) * CurtainSampleY.Length];
            ushort[] t = _fitSource.SkinTriangles;
            for (int c = 0; c <= CurtainColumns; c++)
            {
                float a = CurtainAzimuth(c);
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                float bound = 1f / Mathf.Sqrt(dir.x * dir.x / (SkullHalfWidth * SkullHalfWidth) + dir.z * dir.z / (SkullHalfDepth * SkullHalfDepth));
                for (int s = 0; s < CurtainSampleY.Length; s++)
                {
                    Vector3 origin = new Vector3(0f, CurtainSampleY[s], -0.004f);
                    float near = float.MaxValue;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        if (RayHits(origin, dir, _fitHead[t[i]], _fitHead[t[i + 1]], _fitHead[t[i + 2]], out float distance) && distance < near)
                        {
                            near = distance;
                        }
                    }

                    radii[c * CurtainSampleY.Length + s] = Mathf.Min(near < float.MaxValue ? near : bound, bound);
                }

                // El pelo cae derecho desde la parte más ancha del cráneo: en la nuca la cabeza se angosta hacia el cuello, pero la cortina no la sigue hacia adentro.
                for (int s = 1; s < CurtainSampleY.Length; s++)
                {
                    int k = c * CurtainSampleY.Length + s;
                    radii[k] = Mathf.Max(radii[k], radii[k - 1] * CurtainHang);
                }
            }

            CurtainRadii[_fitSource] = radii;
            return radii;
        }

        private void EmitCurtain(Color hair, Bind bind)
        {
            float[] radii = CurtainRadiiOfHead();
            BeginShell();
            int perRing = CurtainColumns + 1;
            for (int ring = 0; ring <= CurtainRings; ring++)
            {
                float t = (float)ring / CurtainRings;
                for (int c = 0; c <= CurtainColumns; c++)
                {
                    float a = CurtainAzimuth(c);
                    float back = 1f - Mathf.Abs(a - Mathf.PI) / (Mathf.PI - CurtainStart); // 1 en el centro de la nuca, 0 en los costados
                    float bottom = Mathf.Lerp(CurtainSideEnd, CurtainBackEnd, Smooth01(0f, 1f, back)) + 0.012f * Wobble(new Vector3(a, 0f, 0f), 9f, _spec.FaceVariant);
                    float y = Mathf.Lerp(CurtainTop, bottom, t);
                    float r = SkullRadiusAt(radii, c, y) + CurtainThick + CurtainFlare * t + CurtainRipple * t * Mathf.Sin(a * 22f + t * 3f);
                    _local.Add(new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a) - 0.004f));
                }
            }

            for (int ring = 0; ring < CurtainRings; ring++)
            {
                for (int c = 0; c < CurtainColumns; c++)
                {
                    int a = ring * perRing + c, b = a + 1, d = a + perRing, e = d + 1;
                    Quad(a, d, e, b);
                }
            }

            var weights = new System.Collections.Generic.List<float>(_local.Count);
            for (int i = 0; i < _local.Count; i++)
            {
                weights.Add(1f);
            }

            FinishShell(weights, hair, hair, hair, bind, DecalMode.None, Orientation.Axis);
        }

        // Radio del cráneo a una altura: interpola entre las tres alturas medidas y, más abajo (nuca), se achica hacia el cuello.
        private static float SkullRadiusAt(float[] radii, int column, float y)
        {
            int n = CurtainSampleY.Length;
            float low = CurtainSampleY[n - 1];
            if (y >= CurtainSampleY[0])
            {
                return radii[column * n];
            }

            for (int s = 0; s < n - 1; s++)
            {
                if (y >= CurtainSampleY[s + 1])
                {
                    return Mathf.Lerp(radii[column * n + s + 1], radii[column * n + s], (y - CurtainSampleY[s + 1]) / (CurtainSampleY[s] - CurtainSampleY[s + 1]));
                }
            }

            return radii[column * n + n - 1] * Mathf.Lerp(1f, 0.94f, Smooth01(0f, 0.14f, low - y));
        }

        // ---- vincha: una cinta que da la vuelta a la cabeza por encima de las cejas, apoyada en la piel y, a los costados y atrás, sobre el pelo ----

        private const int BandColumns = 40;
        private const float BandAboveEyes = 0.043f, BandHalfHeight = 0.013f, BandOnSkin = 0.0045f, BandOnHair = CurtainThick + 0.0065f;
        private static readonly System.Collections.Generic.Dictionary<ImportedHead, float[]> BandRadii = new System.Collections.Generic.Dictionary<ImportedHead, float[]>();

        // Radio de la cabeza en tres alturas de la cinta y en cada columna (rayo horizontal desde el eje; el primer golpe).
        private float[] BandRadiiOfHead(float y0)
        {
            if (BandRadii.TryGetValue(_fitSource, out float[] known))
            {
                return known;
            }

            var radii = new float[BandColumns * 3];
            ushort[] t = _fitSource.SkinTriangles;
            for (int c = 0; c < BandColumns; c++)
            {
                float a = Mathf.PI * 2f * c / BandColumns;
                Vector3 dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int ring = 0; ring < 3; ring++)
                {
                    Vector3 origin = new Vector3(0f, y0 + (ring - 1) * BandHalfHeight, -0.004f);
                    float near = float.MaxValue;
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        if (RayHits(origin, dir, _fitHead[t[i]], _fitHead[t[i + 1]], _fitHead[t[i + 2]], out float distance) && distance < near)
                        {
                            near = distance;
                        }
                    }

                    radii[c * 3 + ring] = near < float.MaxValue ? near : 0.1f;
                }
            }

            BandRadii[_fitSource] = radii;
            return radii;
        }

        private void EmitHeadband(Bind bind)
        {
            float y0 = (_fitLeftEye.y + _fitRightEye.y) * 0.5f + BandAboveEyes;
            float[] radii = BandRadiiOfHead(y0);
            BeginShell();
            for (int ring = 0; ring < 3; ring++)
            {
                for (int c = 0; c < BandColumns; c++)
                {
                    float a = Mathf.PI * 2f * c / BandColumns;
                    float azimuth = Mathf.Min(a, Mathf.PI * 2f - a);
                    float lift = Mathf.Lerp(BandOnSkin, BandOnHair, Smooth01(0.45f, 1.0f, azimuth)) + (ring == 1 ? 0.0012f : 0f); // el medio un poco más alto: la cinta se ve abultada
                    float r = radii[c * 3 + ring] + lift;
                    _local.Add(new Vector3(r * Mathf.Sin(a), y0 + (ring - 1) * BandHalfHeight, r * Mathf.Cos(a) - 0.004f));
                }
            }

            for (int ring = 0; ring < 2; ring++)
            {
                for (int c = 0; c < BandColumns; c++)
                {
                    int next = (c + 1) % BandColumns;
                    Quad(ring * BandColumns + c, (ring + 1) * BandColumns + c, (ring + 1) * BandColumns + next, ring * BandColumns + next);
                }
            }

            EndShell(HeadAt(Vector3.zero, Vector3.zero, Vector3.one), Tag(Color.white, FabricId), bind, NoMask, Orientation.Axis, DecalMode.None, (p, c) => new Color(1f, 1f, 1f, c.a));
        }

        private const int BraidCount = 6, BraidBeads = 11;

        // Trenzas colgantes: cadenas de cuentas de pelo que salen de la nuca y los costados y caen un poco hacia afuera.
        private void EmitHangingBraids(Color hair, Bind bind)
        {
            float[] radii = CurtainRadiiOfHead();
            for (int k = 0; k < BraidCount; k++)
            {
                int column = Mathf.Clamp(Mathf.RoundToInt((k + 0.5f) * CurtainColumns / BraidCount), 0, CurtainColumns);
                float a = CurtainAzimuth(column);
                for (int bead = 0; bead < BraidBeads; bead++)
                {
                    float t = (float)bead / (BraidBeads - 1);
                    float y = Mathf.Lerp(0.14f, -0.05f, t);
                    float r = SkullRadiusAt(radii, column, y) + 0.006f + 0.016f * t;
                    float size = Mathf.Lerp(0.0115f, 0.0075f, t);
                    Vector3 at = new Vector3(r * Mathf.Sin(a), y, r * Mathf.Cos(a) - 0.004f);
                    Ellipsoid(HeadAt(at, new Vector3(0f, 0f, 0f), new Vector3(size, size * 1.1f, size)), hair, bind, 2, 5);
                }
            }
        }

        /// <summary>Barba, candado y bigote como cascarones sobre la mandíbula, el mentón y el labio superior.</summary>
        private bool BuildBeardShell(Color hair, Bind bind)
        {
            if (_fitHead == null)
            {
                return false;
            }

            if (_spec.FacialHair == 0)
            {
                return true; // nada que armar y tampoco hay que caer en los mechones
            }

            Vector3 mouth = _fitMouth;
            float eye = (_fitLeftEye.y + _fitRightEye.y) * 0.5f;
            bool goatee = _spec.FacialHair != 1;
            int n = _fitHead.Length;
            var cover = new float[n];
            var thick = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 p = _fitHead[i];
                float ax = Mathf.Abs(p.x);
                // Barba: desde bajo el labio en el centro hasta la patilla en las mejillas; nunca por detrás de la mandíbula.
                float top = Mathf.Lerp(mouth.y - 0.005f, eye - 0.055f, Smooth01(0.024f, 0.058f, ax));
                float beard = Smooth01(0f, 0.01f, top - p.y) * Smooth01(-0.03f, 0.005f, p.z) * Smooth01(0.006f, 0.016f, p.y);
                if (goatee)
                {
                    beard *= Smooth01(0.05f, 0.032f, ax) * Smooth01(mouth.y - 0.075f, mouth.y - 0.02f, p.y + 0.06f);
                }

                // Bigote: sobre el labio superior, bajo la nariz.
                float moustache = Smooth01(0.04f, 0.026f, ax) * Smooth01(mouth.y + 0.002f, mouth.y + 0.008f, p.y) * Smooth01(mouth.y + 0.04f, mouth.y + 0.026f, p.y)
                    * Smooth01(mouth.z - 0.04f, mouth.z - 0.01f, p.z);
                cover[i] = Mathf.Max(beard, moustache);
                thick[i] = moustache > beard ? MoustacheThick : BeardThick;
            }

            Color stubble = Color.Lerp(_spec.Hair, _spec.Skin, 0.5f);
            EmitShell(cover, thick, stubble, _spec.Hair, hair, bind);
            return true; // si no hubo nada que cubrir, tampoco hay que caer en los mechones
        }
    }
}
