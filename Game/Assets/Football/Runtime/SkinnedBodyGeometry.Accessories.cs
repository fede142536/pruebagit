using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Lo que la gente lleva encima de la ropa: gorra, gorro de lana o piluso, capucha y bufanda, y la contextura de cada uno (ancho del tronco y panza). Se arma sobre
    /// el cuerpo real, siguiendo la forma de cada cabeza; lo usan la hinchada, los suplentes y el cuerpo técnico, no los jugadores.
    /// </summary>
    public sealed partial class SkinnedBodyGeometry
    {
        private const int HatSides = 20, HatSidesLow = 12, HatRings = 6, HatRingsLow = 3, EdgeSearchSteps = 12;
        private const float HatEdge = 0.05f, HatSlope = 0.14f, BeanieEdge = 0.034f, BeanieSlope = 0.3f, HatUnder = 0.006f;
        private const float VisorDegrees = 56f, VisorLength = 0.078f, VisorDrop = 0.16f, VisorSpread = 0.35f, BrimLength = 0.05f, BrimDrop = 0.026f, HatFold = 0.006f, HatFoldFrom = 0.78f, BucketTop = 0.015f;

        private bool Dressed => _spec.Hat != Headwear.None;

        /// <summary>El pelo que queda bajo la gorra se aplasta: si no, la atraviesa.</summary>
        private HairLook UnderHat(HairLook look)
        {
            if (!Dressed)
            {
                return look;
            }

            look.Top = Mathf.Min(look.Top, HatUnder);
            look.Front = Mathf.Min(look.Front, HatUnder);
            look.Side = Mathf.Min(look.Side, HatUnder);
            look.Back = Mathf.Min(look.Back, look.Long ? look.Back : HatUnder);
            look.Lift = 0f;
            look.Band = look.Flat = look.Braids = false;
            return look;
        }

        private void BuildHat()
        {
            if (!Dressed)
            {
                return;
            }

            _group++;
            bool beanie = _spec.Hat == Headwear.Beanie, bucket = _spec.Hat == Headwear.Bucket;
            int sides = _low ? HatSidesLow : HatSides, rings = _low ? HatRingsLow : HatRings, columns = sides + 1, rows = rings + 1;
            var points = new Vector3[rows * columns];
            for (int k = 0; k < columns; k++)
            {
                float around = k % sides / (float)sides, edge = HatEdgeAt(around, beanie ? BeanieEdge : HatEdge, beanie ? BeanieSlope : HatSlope);
                for (int r = 0; r < rows; r++)
                {
                    float t = r / (float)rings;
                    Vector3 p = ScalpAt(around, edge * t), outward = (p - new Vector3(0f, _eyeLine + 0.02f, 0.02f)).normalized;
                    points[r * columns + k] = p + outward * HatThickness(t, Mathf.Abs(around - 0.5f) * 360f);
                    if (bucket)
                    {
                        points[r * columns + k].y = Mathf.Min(points[r * columns + k].y, _crownY + BucketTop); // copa chata
                    }
                }
            }

            int first = Vertices.Count;
            Color color = Tag(_spec.HatColor, FabricId), fold = Tag(ScaleRgb(_spec.HatColor, 0.82f), FabricId);
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < columns; k++)
                {
                    AddAccessory(points[r * columns + k], ShellNormal(points, r, k, rows, columns), beanie && r == rows - 1 ? fold : color, BodyBone.Head, BodyBone.Head, 1f);
                }
            }

            StitchGrid(first, rows, columns, true);
            if (bucket)
            {
                HatFlap(points, rings, columns, 0f, 360f, BrimLength, color);
            }
            else if (!beanie)
            {
                HatFlap(points, rings, columns, _spec.Hat == Headwear.Cap ? 0f : 180f, VisorDegrees, VisorLength, fold);
            }
        }

        private float HatThickness(float t, float degrees)
        {
            float front = Smooth01(80f, 30f, degrees) * Mathf.Sin(Mathf.PI * t);
            switch (_spec.Hat)
            {
                case Headwear.Beanie: return 0.013f + 0.014f * (1f - t) + (t > HatFoldFrom ? HatFold : 0f);
                case Headwear.Bucket: return 0.012f + 0.012f * (1f - t);
                default: return 0.011f + 0.009f * (1f - t) + 0.01f * (_spec.Hat == Headwear.Cap ? front : 0f);
            }
        }

        /// <summary>Hasta qué distancia del remolino baja la gorra: donde el cuero cabelludo cruza el plano de su borde.</summary>
        private float HatEdgeAt(float around, float height, float slope)
        {
            float low = 0.2f, high = 1f;
            for (int i = 0; i < EdgeSearchSteps; i++)
            {
                float middle = (low + high) * 0.5f;
                Vector3 p = ScalpAt(around, middle);
                if (p.y > _eyeLine + height + slope * p.z)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return high;
        }

        /// <summary>Visera o ala: sale del borde de la gorra, ancha en el medio y angosta en las puntas; se ve de los dos lados.</summary>
        private void HatFlap(Vector3[] points, int row, int columns, float centre, float reach, float length, Color color)
        {
            for (int face = 0; face < 2; face++)
            {
                _group++;
                int first = Vertices.Count, count = 0;
                Color tone = face == 0 ? color : Tag(ScaleRgb(color, 0.6f), FabricId);
                for (int j = 0; j < columns; j++)
                {
                    // De nuca a nuca; para la visera de atrás se arranca del frente, así la tira queda seguida.
                    int k = centre > 90f ? (j + columns / 2) % (columns - 1) : j;
                    float around = k / (float)(columns - 1), degrees = Mathf.Abs(Mathf.Abs(around - 0.5f) * 360f - centre);
                    if (degrees > reach)
                    {
                        continue;
                    }

                    Vector3 root = points[row * columns + k], outward = reach > 180f ? new Vector3(root.x, 0f, root.z - 0.01f).normalized
                        : new Vector3(root.x * VisorSpread * 4f, 0f, centre > 90f ? -1f : 1f).normalized;
                    float size = reach > 180f ? length : length * Mathf.Sqrt(Mathf.Max(0f, Mathf.Cos(degrees / reach * Mathf.PI * 0.5f)));
                    Vector3 tip = root + outward * size + new Vector3(0f, reach > 180f ? -BrimDrop : -VisorDrop * size, 0f);
                    Vector3 normal = (face == 0 ? 1f : -1f) * (Vector3.up + outward * 0.25f).normalized;
                    AddAccessory(root, normal, tone, BodyBone.Head, BodyBone.Head, 1f);
                    AddAccessory(tip, normal, tone, BodyBone.Head, BodyBone.Head, 1f);
                    count++;
                }

                for (int i = 0; i < count - 1; i++)
                {
                    int a = first + i * 2;
                    Quad(a, a + 1, a + 3, a + 2, true);
                }
            }
        }

        // ---- capucha y bufanda ----

        private const int TubeSides = 10, TubeSidesLow = 6, HoodSteps = 14, HoodStepsLow = 8, ScarfSteps = 16, ScarfStepsLow = 10, TailRows = 7, TailRowsLow = 4;
        private const float HoodFrom = 24f, HoodY = 1.558f, HoodRx = 0.098f, HoodRz = 0.082f, HoodThin = 0.024f, HoodThick = 0.052f, HoodDrop = 0.04f;
        private const float ScarfY = 1.552f, ScarfRx = 0.088f, ScarfRz = 0.083f, ScarfTube = 0.027f, ScarfTall = 1.5f, TailTop = 1.52f, TailLength = 0.42f, TailHalf = 0.058f, TailX = 0.064f, TailGap = 0.013f, TailGapLow = 0.022f, TailOver = 0.012f, TailMargin = 0.02f;

        private void BuildNeckwear()
        {
            if (_spec.Hood)
            {
                BuildHood();
            }

            if (_spec.ScarfA.a > 0.5f)
            {
                BuildScarf();
            }
        }

        private void BuildHood()
        {
            _group++;
            int steps = _low ? HoodStepsLow : HoodSteps, sides = _low ? TubeSidesLow : TubeSides, first = Vertices.Count;
            Color color = Tag(ScaleRgb(_spec.Shirt, 0.92f), FabricId);
            for (int i = 0; i <= steps; i++)
            {
                float degrees = Mathf.Lerp(HoodFrom, 360f - HoodFrom, i / (float)steps), back = Smooth01(60f, 180f, 180f - Mathf.Abs(degrees - 180f));
                TubeRing(degrees, HoodY - HoodDrop * back, HoodRx + 0.012f * back, HoodRz + 0.03f * back, Mathf.Lerp(HoodThin, HoodThick, back), 1f, sides, color, BodyBone.Chest, 1f);
            }

            StitchGrid(first, steps + 1, sides + 1, false);
        }

        /// <summary>Un anillo del tubo que rodea el cuello, a <paramref name="degrees"/> del frente.</summary>
        private void TubeRing(float degrees, float y, float rx, float rz, float tube, float tall, int sides, Color color, BodyBone bone, float weight)
        {
            float a = degrees * Mathf.Deg2Rad;
            var outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            var centre = new Vector3(outward.x * rx, y, outward.z * rz);
            for (int s = 0; s <= sides; s++)
            {
                float b = Mathf.PI * 2f * s / sides;
                Vector3 n = outward * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                AddAccessory(centre + outward * (Mathf.Cos(b) * tube) + Vector3.up * (Mathf.Sin(b) * tube * tall), n, color, bone, BodyBone.Neck, weight);
            }
        }

        private void BuildScarf()
        {
            int steps = _low ? ScarfStepsLow : ScarfSteps, sides = _low ? TubeSidesLow : TubeSides;
            Color a = Tag(_spec.ScarfA, FabricId), b = Tag(_spec.ScarfB, FabricId);
            for (int i = 0; i < steps; i++)
            {
                _group++;
                int first = Vertices.Count;
                for (int e = 0; e < 2; e++)
                {
                    float degrees = 360f * (i + e) / steps;
                    TubeRing(degrees, ScarfY - 0.012f * Mathf.Cos(degrees * Mathf.Deg2Rad), ScarfRx, ScarfRz, ScarfTube, ScarfTall, sides, i % 2 == 0 ? a : b, BodyBone.Chest, 0.45f);
                }

                StitchGrid(first, 2, sides + 1, false);
            }

            BuildScarfTail(-TailX, 0f, a, b);
            BuildScarfTail(TailX * 0.55f, 0.07f, a, b);
        }

        /// <summary>Punta de la bufanda que cae sobre el pecho, con franjas a lo ancho. Va atada a los mismos huesos que la tela que tiene debajo, para que no la atraviese al moverse.</summary>
        private void BuildScarfTail(float x, float shorter, Color a, Color b)
        {
            int rows = _low ? TailRowsLow : TailRows;
            float length = TailLength - shorter, step = length / rows, gap = (_low ? TailGapLow : TailGap) + (shorter > 0f ? TailOver : 0f);
            for (int r = 0; r < rows; r++)
            {
                _group++;
                int first = Vertices.Count;
                Color color = r % 2 == 0 ? b : a;
                for (int e = 0; e < 2; e++)
                {
                    float y = TailTop - step * (r + e), z = ChestFront(y, x, step, out int under) + gap;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        AddAccessory(new Vector3(x + s * TailHalf, y, z), new Vector3(s * 0.25f, 0.1f, 1f).normalized, color, (BodyBone)Bone0[under], (BodyBone)Bone1[under], Weight0[under]);
                    }
                }

                Quad(first, first + 1, first + 3, first + 2, true);
            }
        }

        /// <summary>Hasta dónde sale el pecho vestido alrededor de una altura (m), medido en la ropa del cuerpo real.</summary>
        /// <param name="y">Altura (m).</param>
        /// <param name="x">Posición a lo ancho (m).</param>
        /// <param name="reach">Alto de la franja que se mira (m): la tira es recta entre dos filas y la tela no.</param>
        /// <param name="under">Vértice de la tela que más sale.</param>
        /// <returns>Profundidad de ese punto (m).</returns>
        private float ChestFront(float y, float x, float reach, out int under)
        {
            float z = -1f;
            under = 0;
            for (int i = 0; i < _clothCount; i++)
            {
                Vector3 p = Vertices[i];
                if (p.z > z && Mathf.Abs(p.y - y) < reach && Mathf.Abs(p.x - x) < TailHalf + TailMargin)
                {
                    z = p.z;
                    under = i;
                }
            }

            return z;
        }

        private int _clothCount;

        // ---- contextura ----

        private const float BulkTop = 1.52f, BulkFrom = 1.44f, BulkBottom = 0.62f, BulkFull = 0.9f, BellyY = 1.1f, BellyReach = 0.17f, BellySide = 0.17f;

        /// <summary>Ensancha el tronco y agrega la panza de cada uno; la ropa ya armada acompaña.</summary>
        private void ShapeBody()
        {
            if (_spec.Bulk == 0f && _spec.Belly == 0f)
            {
                return;
            }

            for (int i = 0; i < Vertices.Count; i++)
            {
                Vector3 p = Vertices[i];
                int bone = Weight0[i] >= 0.5f ? Bone0[i] : Bone1[i];
                bool arm = bone >= (int)BodyBone.ShoulderL && bone <= (int)BodyBone.WristR || bone >= BoneCount && HalfTurnBones[bone - BoneCount] <= BodyBone.ShoulderR;
                float body = Smooth01(BulkTop, BulkFrom, p.y) * Smooth01(BulkBottom, BulkFull, p.y);
                if (body <= 0f || arm && Mathf.Abs(p.x) > 0.24f)
                {
                    continue; // los brazos no engordan: se corren con el hombro
                }

                float d = (p.y - BellyY) / BellyReach, across = p.x / BellySide;
                p.z += p.z > 0f ? _spec.Belly * Mathf.Exp(-d * d) * Mathf.Exp(-across * across) : 0f;
                Vertices[i] = new Vector3(p.x * (1f + _spec.Bulk * body * (arm ? 0.4f : 1f)), p.y, p.z * (1f + _spec.Bulk * body * 1.3f));
            }
        }

        // ---- anteojos ----

        private const int LensSides = 16, LensSidesLow = 8, WireSides = 4;
        private const float LensWide = 0.0265f, LensTall = 0.0195f, LensSquare = 3.2f, LensAhead = 0.023f, LensDrop = 0.004f, LensWrap = 0.009f, WireThick = 0.0019f, WireThickLow = 0.003f;
        private const float TempleX = 0.0735f, TempleBend = 0.026f, TempleRise = 0.006f, TempleBack = -0.012f, EarDrop = 0.022f, EarBack = -0.03f, BridgeRise = 0.006f, BridgeAhead = 0.007f;
        private static readonly Color FrameColor = new Color(0.07f, 0.065f, 0.07f);

        /// <summary>Anteojos: dos aros casi rectangulares delante de los ojos, el puente sobre la nariz y las patillas hasta las orejas.</summary>
        private void BuildGlasses(Vector3 eye)
        {
            if (!_spec.Glasses)
            {
                return;
            }

            Color color = Tag(FrameColor, BootId);
            float across = Mathf.Abs(eye.x), y = eye.y - LensDrop, z = eye.z + LensAhead;
            int sides = _low ? LensSidesLow : LensSides;
            for (int side = -1; side <= 1; side += 2)
            {
                var ring = new Vector3[sides];
                for (int i = 0; i < sides; i++)
                {
                    float a = Mathf.PI * 2f * i / sides, c = Mathf.Cos(a), s = Mathf.Sin(a), r = Mathf.Pow(Mathf.Pow(Mathf.Abs(c), LensSquare) + Mathf.Pow(Mathf.Abs(s), LensSquare), -1f / LensSquare);
                    ring[i] = new Vector3(side * (across + c * r * LensWide), y + s * r * LensTall, z - LensWrap * Mathf.Max(0f, c)); // la punta de afuera acompaña la curva de la cara
                }

                Wire(ring, true, color);
                float hinge = across + LensWide;
                Wire(new[] { new Vector3(side * hinge, y + TempleRise, z - LensWrap), new Vector3(side * TempleX, y + TempleRise, z - TempleBend), new Vector3(side * TempleX, y + TempleRise, TempleBack), new Vector3(side * TempleX, y - EarDrop, EarBack) }, false, color);
            }

            float inner = across - LensWide;
            Wire(new[] { new Vector3(-inner, y + TempleRise, z), new Vector3(0f, y + TempleRise + BridgeRise * 0.5f, z + BridgeAhead), new Vector3(inner, y + TempleRise, z) }, false, color);
        }

        /// <summary>Alambre de sección cuadrada que sigue un camino, fijo a la cabeza.</summary>
        private void Wire(Vector3[] path, bool closed, Color color)
        {
            _group++;
            int first = Vertices.Count, n = path.Length;
            float thick = _low ? WireThickLow : WireThick;
            for (int i = 0; i < n; i++)
            {
                Vector3 along = (path[closed ? (i + 1) % n : Mathf.Min(i + 1, n - 1)] - path[closed ? (i + n - 1) % n : Mathf.Max(i - 1, 0)]).normalized;
                Vector3 u = Vector3.Cross(along, Mathf.Abs(along.z) > 0.7f ? Vector3.up : Vector3.forward).normalized, v = Vector3.Cross(along, u);
                for (int k = 0; k < WireSides; k++)
                {
                    float a = Mathf.PI * 2f * (k + 0.5f) / WireSides;
                    Vector3 normal = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                    AddAccessory(path[i] + normal * thick, normal, color, BodyBone.Head, BodyBone.Head, 1f);
                }
            }

            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                int a = first + i * WireSides, b = first + (i + 1) % n * WireSides;
                for (int k = 0; k < WireSides; k++)
                {
                    int next = (k + 1) % WireSides;
                    Quad(a + k, b + k, b + next, a + next, true);
                }
            }
        }

        // ---- piezas comunes ----

        private void AddAccessory(Vector3 p, Vector3 n, Color color, BodyBone bone0, BodyBone bone1, float weight0)
        {
            AddAthleteVertex(p, n, Vector2.zero, color, ClothMask, (int)bone0, (int)bone1, weight0);
            AddDecal(DecalMode.None, p);
        }

        /// <summary>Cuadrilátero con la cara hacia las normales de sus vértices; sin <paramref name="first"/> se arma solo la mitad (a, c, d).</summary>
        private void Quad(int a, int b, int c, int d, bool first)
        {
            Vector3 face = Vector3.Cross(Vertices[c] - Vertices[a], Vertices[d] - Vertices[b]);
            bool flip = Vector3.Dot(face, Normals[a] + Normals[c]) < 0f;
            if (first)
            {
                AddTriangle(a, flip ? c : b, flip ? b : c);
            }

            AddTriangle(a, flip ? d : c, flip ? c : d);
        }

        /// <summary>Une con triángulos una grilla de filas y columnas ya agregada; con <paramref name="pole"/> la primera fila es un solo punto.</summary>
        private void StitchGrid(int first, int rows, int columns, bool pole)
        {
            for (int r = 0; r < rows - 1; r++)
            {
                for (int k = 0; k < columns - 1; k++)
                {
                    int a = first + r * columns + k;
                    Quad(a, a + 1, a + columns + 1, a + columns, !pole || r > 0);
                }
            }
        }
    }
}
