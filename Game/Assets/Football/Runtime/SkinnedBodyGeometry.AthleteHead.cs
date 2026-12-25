using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Cabeza del cuerpo real: la cara elegida, los ojos y el peinado. Las cejas, los labios, la barba y el cuero cabelludo están dibujados en la textura de detalle y
    /// el shader los tiñe con el color de pelo; el volumen del pelo es una cáscara que sigue el cráneo desde el remolino hasta el nacimiento.
    /// </summary>
    public sealed partial class SkinnedBodyGeometry
    {
        // Marcas en el canal de decales. Cabeza: x = cuánto pelo se pinta, y = desde qué valor de la textura aparece. Pelo macizo: x = cuánto tapa la piel (degradé).
        // En las dos la tinta lleva el color (del pelo o, en el ojo, del iris).
        private const float HeadFlag = 4f, HairFlag = 5f;
        private const float DarkSkinLimit = 0.45f;
        // Umbrales de la textura: todo el pelo dibujado, o solo el bigote y el mentón (candado).
        private const float AllHair = 0f, GoateeOnly = 0.66f;
        private const float BeardPaint = 0.93f, GoateePaint = 0.95f;
        private static readonly float[] Stubble = { 0f, 0.16f, 0.06f, 0.26f, 0.12f };
        private static readonly Vector2 FaceMask = new Vector2(0.85f, NoWaves), HairMask = new Vector2(0f, NoWaves);
        private const float ShinyFromZ = 0.1f, ShinyFromY = 1.66f;

        /// <summary>Un peinado: espesores del pelo (m) y cuánto cubre el cuero cabelludo.</summary>
        private struct HairLook
        {
            public float Top, Front, Side, Back;   // espesor arriba, sobre la frente, a los costados y atrás
            public float Lump;                     // irregularidad de la superficie (mechones, rulos), como parte del espesor
            public float Lift;                     // cuánto se levanta el frente en lugar de seguir el cráneo (jopo)
            public float Paint, EdgePaint;         // cuánto tapa la piel: arriba y abajo de los costados (degradé)
            public bool Curly, Flat, Long, Braids, Band;
            public float Drop;                     // cuánto más largo cuelga el pelo largo (0 = a la nuca, 1 = pasa los hombros)
        }

        private const int BraidedStyle = 6, BandStyle = 2;

        /// <summary>Peinado largo y suelto, sin vincha: lo lleva gente de la hinchada, no los jugadores.</summary>
        public const int LongStyle = 10;

        private static HairLook LookOf(int style)
        {
            switch (style)
            {
                case 1: return new HairLook { Top = 0.014f, Front = 0.016f, Side = 0.0016f, Back = 0.0024f, Lump = 0.2f, Paint = 1f, EdgePaint = 0.35f };
                case BandStyle: return new HairLook { Top = 0.013f, Front = 0.01f, Side = 0.014f, Back = 0.018f, Lump = 0.12f, Paint = 1f, EdgePaint = 1f, Long = true, Band = true };
                case 3: return new HairLook { Top = 0.027f, Front = 0.022f, Side = 0.019f, Back = 0.022f, Lump = 0.3f, Paint = 1f, EdgePaint = 1f, Curly = true };
                case 4: return new HairLook { Top = 0.0014f, Front = 0.0014f, Side = 0.0012f, Back = 0.0012f, Paint = 0.74f, EdgePaint = 0.55f };
                case 5: return new HairLook { Top = 0.017f, Front = 0.029f, Side = 0.0022f, Back = 0.0032f, Lump = 0.16f, Lift = 0.7f, Paint = 1f, EdgePaint = 0.45f };
                case BraidedStyle: return new HairLook { Top = 0.0014f, Front = 0.0014f, Side = 0.0012f, Back = 0.0012f, Paint = 0.66f, EdgePaint = 0.5f, Braids = true };
                case 7: return new HairLook { Top = 0.011f, Front = 0.01f, Side = 0.006f, Back = 0.007f, Lump = 0.22f, Paint = 1f, EdgePaint = 0.92f, Curly = true };
                case 8: return new HairLook { Top = 0.015f, Front = 0.014f, Side = 0.0018f, Back = 0.0026f, Lump = 0.08f, Paint = 1f, EdgePaint = 0.3f, Curly = true, Flat = true };
                case 9: return new HairLook { Top = 0.022f, Front = 0.021f, Side = 0.0016f, Back = 0.0028f, Lump = 0.3f, Paint = 1f, EdgePaint = 0.3f, Curly = true };
                case LongStyle: return new HairLook { Top = 0.013f, Front = 0.01f, Side = 0.015f, Back = 0.02f, Lump = 0.1f, Paint = 1f, EdgePaint = 1f, Long = true, Drop = 1f };
                default: return new HairLook { Top = 0.01f, Front = 0.011f, Side = 0.0038f, Back = 0.005f, Lump = 0.2f, Paint = 1f, EdgePaint = 0.95f };
            }
        }

        private AthleteBody.HeadLod _headLod;
        private Vector3[] _scalp;
        private float _crownY, _eyeLine;
        private Color _skinColor;

        private void BuildAthleteHead()
        {
            _headLod = _athlete.Heads[Lod];
            float light = _spec.Skin.r * 0.3f + _spec.Skin.g * 0.59f + _spec.Skin.b * 0.11f;
            int face = AthleteBody.FaceOf(_spec.FaceVariant, light < DarkSkinLimit);
            _scalp = _headLod.Grid[face];
            _crownY = _scalp[0].y;
            _eyeLine = _athlete.Eyes[face].y;
            _skinColor = Tag(_spec.Skin, SkinId);
            HairLook look = UnderHat(LookOf(_spec.HairStyle));
            BuildFaceSkin(face, look);
            Vector3 eye = _athlete.Eyes[face];
            BuildEye(eye);
            BuildEye(new Vector3(-eye.x, eye.y, eye.z));
            BuildHairShell(look);
            if (look.Braids)
            {
                BuildBraids();
            }

            BuildHat();
            BuildGlasses(eye);
        }

        private const float FadeFrom = 6f, FadeTo = 42f;

        /// <summary>Cuánto tapa el pelo la piel en un punto del cuero cabelludo, a <paramref name="over"/> mm del nacimiento: el degradé es de los costados y la nuca, no del frente.</summary>
        private static float ScalpPaint(HairLook look, Vector3 p, float over)
        {
            float side = Smooth01(0.045f, 0.06f, Mathf.Abs(p.x)) + Smooth01(0f, -0.05f, p.z);
            return Mathf.Lerp(look.Paint, look.EdgePaint, Mathf.Clamp01(side) * Smooth01(FadeTo, FadeFrom, over));
        }

        private void BuildFaceSkin(int face, HairLook look)
        {
            _group++;
            Vector3[] points = _headLod.Positions[face], normals = _headLod.NormalsOf(face);
            float beardPaint = _spec.FacialHair == 1 ? BeardPaint : _spec.FacialHair == 2 ? GoateePaint : Stubble[(_spec.FaceVariant % Stubble.Length + Stubble.Length) % Stubble.Length];
            float beardFrom = _spec.FacialHair == 2 ? GoateeOnly : AllHair;
            int first = Vertices.Count;
            for (int i = 0; i < _headLod.Source.Length; i++)
            {
                int s = _headLod.Source[i];
                Vector3 p = points[s];
                float beard = _headLod.Beard[s] / 255f;
                AddAthleteVertex(p, normals[s], _headLod.Uv[i], _skinColor, p.z > ShinyFromZ && p.y > ShinyFromY ? FaceMask : LimbSkinMask, _headLod.Bone0[s], _headLod.Bone1[s], _headLod.Weight0[s] / 255f);
                AddHeadDecal(Mathf.Lerp(ScalpPaint(look, p, _headLod.HairLine[s]), beardPaint, beard), Mathf.Lerp(AllHair, beardFrom, beard), HeadFlag, _spec.Hair);
            }

            for (int t = 0; t < _headLod.Triangles.Length; t += 3)
            {
                AddTriangle(first + _headLod.Triangles[t], first + _headLod.Triangles[t + 1], first + _headLod.Triangles[t + 2]);
            }
        }

        private void AddHeadDecal(float paint, float from, float flag, Color ink)
        {
            DecalUv.Add(new Vector3(paint, from, flag));
            DecalData.Add(new Vector3(-1f, -1f, -1f));
            DecalInk.Add(new Vector3(ink.r, ink.g, ink.b));
        }

        // Ojo: casquete de esfera; el iris, la pupila, el blanco y la sombra del párpado están dibujados en la textura.
        private const float EyeCapAngle = 1.2f, EyeMiddleAngle = 0.62f, IrisTone = 1.25f, IrisFrom = 0.35f;
        private const int EyeSides = 8, EyeSidesLow = 6;
        private static readonly Color EyeWhite = new Color(0.82f, 0.79f, 0.76f);

        private void BuildEye(Vector3 centre)
        {
            _group++;
            Color iris = ScaleRgb(EyeColorOf(_spec), IrisTone);
            int sides = _low ? EyeSidesLow : EyeSides, pole = AddEyePoint(centre, 0f, 0f, iris), ring = Vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                AddEyePoint(centre, _low ? EyeCapAngle : EyeMiddleAngle, Mathf.PI * 2f * i / sides, iris);
            }

            for (int i = 0; i < sides; i++)
            {
                AddTriangle(pole, ring + (i + 1) % sides, ring + i);
            }

            if (_low)
            {
                return;
            }

            int edge = Vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                AddEyePoint(centre, EyeCapAngle, Mathf.PI * 2f * i / sides, iris);
            }

            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                AddTriangle(ring + i, ring + j, edge + j);
                AddTriangle(ring + i, edge + j, edge + i);
            }
        }

        private int AddEyePoint(Vector3 centre, float from, float around, Color iris)
        {
            var n = new Vector3(Mathf.Sin(from) * Mathf.Cos(around), Mathf.Sin(from) * Mathf.Sin(around), Mathf.Cos(from));
            Vector4 patch = _athlete.EyePatch;
            float reach = 1f / Mathf.Sin(EyeCapAngle);
            var uv = new Vector2(patch.x + n.x * reach * patch.z, patch.y + n.y * reach * patch.w);
            AddAthleteVertex(centre + n * _athlete.EyeRadius, n, uv, Tag(EyeWhite, BootId), HairMask, (int)BodyBone.Head, (int)BodyBone.Head, 1f);
            AddHeadDecal(1f, IrisFrom, HeadFlag, iris);
            return Vertices.Count - 1;
        }

        private void AddTriangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        // ---- pelo ----

        // Mosaicos de pelo en la textura de detalle (lacio y, al lado, rizado), con su margen. Cada uno cubre media cabeza, del frente a la nuca; la otra mitad es su espejo.
        private const float HairTileX = 0.5f, HairTileW = 0.25f, HairTileH = 0.5f, HairMarginU = 8f / 2048f, HairMarginV = 8f / 1024f;

        private static Vector2 HairUv(float around, float along, bool curly) =>
            new Vector2(HairTileX + (curly ? HairTileW : 0f) + HairMarginU + Mathf.Clamp01(Mathf.Abs(around - 0.5f) * 2f) * (HairTileW - 2f * HairMarginU), HairMarginV + Mathf.Clamp01(along) * (HairTileH - 2f * HairMarginV));

        private int GridColumns => _headLod.Columns;

        // La grilla guarda las columnas desde el frente; acá se recorren de nuca a nuca (0–1, 0,5 al frente), con la de la nuca repetida al final.
        private int ColumnAt(int k) => (k + GridColumns / 2) % GridColumns;

        private float AroundAt(int k) => k == GridColumns ? 1f : _headLod.GridUv[ColumnAt(k)].x;

        private Vector3 ScalpPoint(int row, int k) => _scalp[row * GridColumns + ColumnAt(k)];

        private Vector3 ScalpNormal(int row, int k)
        {
            int last = _headLod.Rows - 1, n = GridColumns;
            Vector3 along = ScalpPoint(Mathf.Min(last, row + 1), k) - ScalpPoint(Mathf.Max(0, row - 1), k);
            if (row == 0)
            {
                return new Vector3(0f, 0.95f, -0.3f).normalized;
            }

            Vector3 across = ScalpPoint(row, (k + 1) % n) - ScalpPoint(row, (k + n - 1) % n);
            Vector3 normal = Vector3.Cross(along, across).normalized;
            return Vector3.Dot(normal, ScalpPoint(row, k) - new Vector3(0f, _eyeLine, 0.02f)) < 0f ? -normal : normal;
        }

        // Número fijo entre −1 y 1 para cada punto: los rulos no cambian de un partido a otro.
        private static float Bump(int row, int column)
        {
            uint h = (uint)(row * 73856093) ^ (uint)((column + 7) * 19349663);
            h = (h ^ (h >> 13)) * 1274126177u;
            return ((h >> 8) & 1023) / 511.5f - 1f;
        }

        private const float FrontDegrees = 60f, FrontFullDegrees = 35f, NapeDegrees = 110f, NapeFullDegrees = 150f, SideFrom = 0.32f, SideTo = 0.58f;
        private const float EdgeThickness = -0.0005f, EdgeDepth = 17f, EdgeRise = 0.0004f, EdgeRiseMost = 0.0012f, SweepBack = 0.012f, CurtainFromDegrees = 72f, CurtainFullDegrees = 92f;
        private const float FlatLift = 0.5f, FlatTop = 0.45f; // corte cuadrado: cuánto sube recto y cuánto se empareja arriba
        private const int CurtainRows = 3;
        private const float LongExtra = 1.2f; // el pelo suelto cuelga hasta los hombros
        private const float LongShare = 0.7f; // parte del mechón largo que va sobre la cabeza; el resto cuelga
        private static readonly float[] CurtainDrop = { 0.028f, 0.056f, 0.08f }, CurtainFlare = { 0.004f, 0.003f, -0.004f };

        private void BuildHairShell(HairLook look)
        {
            _group++;
            int rows = _headLod.Rows, columns = GridColumns + 1, first = Vertices.Count, all = rows + (look.Long ? CurtainRows : 0);
            var points = new Vector3[all * columns];
            for (int r = 0; r < rows; r++)
            {
                for (int k = 0; k < columns; k++)
                {
                    points[r * columns + k] = HairPoint(look, r, k % GridColumns, _headLod.GridUv[r * GridColumns].y, Degrees(k));
                }
            }

            for (int r = rows; r < all; r++)
            {
                for (int k = 0; k < columns; k++)
                {
                    Vector3 root = points[(rows - 1) * columns + k];
                    float hang = Smooth01(CurtainFromDegrees, CurtainFullDegrees, Degrees(k));
                    Vector3 outward = new Vector3(root.x, 0f, root.z).normalized;
                    points[r * columns + k] = root + (new Vector3(0f, -CurtainDrop[r - rows] * (1f + LongExtra * look.Drop), 0f) + outward * (CurtainFlare[r - rows] * (1f + look.Drop))) * hang;
                }
            }

            for (int r = 0; r < all; r++)
            {
                float t = _headLod.GridUv[Mathf.Min(r, rows - 1) * GridColumns].y;
                for (int k = 0; k < columns; k++)
                {
                    float along = r < rows ? t * (look.Long ? LongShare : 1f) : LongShare + (1f - LongShare) * (r - rows + 1) / CurtainRows;
                    Vector3 p = points[r * columns + k];
                    AddAthleteVertex(p, ShellNormal(points, r, k, all, columns), HairUv(AroundAt(k), along, look.Curly), _skinColor, HairMask, (int)BodyBone.Head, (int)BodyBone.Head, 1f);
                    AddHeadDecal(r < rows ? ScalpPaint(look, p, _headLod.GridDepth[r * GridColumns + ColumnAt(k % GridColumns)]) : 1f, 0f, HairFlag, _spec.Hair);
                }
            }

            for (int r = 0; r < all - 1; r++)
            {
                for (int k = 0; k < columns - 1; k++)
                {
                    int a = first + r * columns + k;
                    if (r >= rows - 1 && Degrees(k) < CurtainFromDegrees && Degrees(k + 1) < CurtainFromDegrees)
                    {
                        continue;
                    }

                    if (r > 0)
                    {
                        AddTriangle(a, a + 1, a + columns + 1);
                    }

                    AddTriangle(a, a + columns + 1, a + columns);
                }
            }

            if (look.Band)
            {
                BuildHeadband(points, columns, rows);
            }
        }

        /// <summary>Grados desde el frente (0) hasta la nuca (180) de una columna.</summary>
        private float Degrees(int k) => Mathf.Abs(AroundAt(k) - 0.5f) * 360f;

        private Vector3 HairPoint(HairLook look, int row, int k, float t, float degrees)
        {
            Vector3 p = ScalpPoint(row, k), n = ScalpNormal(row, k);
            float drop = (_crownY - p.y) / Mathf.Max(0.05f, _crownY - _eyeLine);
            float low = Smooth01(SideFrom, SideTo, drop), front = Smooth01(FrontDegrees, FrontFullDegrees, degrees) * Smooth01(0.3f, 0.75f, t);
            float thick = Mathf.Lerp(Mathf.Lerp(look.Top, look.Front, front), Mathf.Lerp(look.Side, look.Back, Smooth01(NapeDegrees, NapeFullDegrees, degrees)), low);
            thick *= 1f + look.Lump * Bump(row, row == 0 ? 0 : k);
            bool loose = look.Long && degrees > CurtainFromDegrees;
            float depth = _headLod.GridDepth[row * GridColumns + ColumnAt(k)], keep = loose ? 1f : Smooth01(0f, EdgeDepth, depth); // nace al ras de la piel
            thick = Mathf.Max(EdgeThickness + Mathf.Min(EdgeRiseMost, depth * EdgeRise), Mathf.Lerp(EdgeThickness, thick, keep));
            Vector3 direction = Vector3.Lerp(n, Vector3.up, look.Lift * front).normalized;
            if (look.Flat)
            {
                direction = Vector3.Lerp(n, Vector3.up, FlatLift * (1f - low)).normalized;
            }

            Vector3 q = p + direction * thick;
            if (look.Lift > 0f)
            {
                q += new Vector3(0f, 0f, -SweepBack * front * keep);
            }

            if (look.Flat && low < 0.5f)
            {
                q.y = Mathf.Lerp(q.y, _crownY + look.Top, FlatTop * keep * (1f - 2f * low));
            }

            return q;
        }

        private static Vector3 ShellNormal(Vector3[] points, int r, int k, int rows, int columns)
        {
            if (r == 0)
            {
                return Vector3.up;
            }

            int left = k == 0 ? columns - 2 : k - 1, right = k == columns - 1 ? 1 : k + 1;
            Vector3 across = points[r * columns + right] - points[r * columns + left];
            Vector3 along = points[Mathf.Min(rows - 1, r + 1) * columns + k] - points[(r - 1) * columns + k];
            Vector3 normal = Vector3.Cross(along, across).normalized, at = points[r * columns + k], outward = new Vector3(at.x, 0.02f, at.z);
            if (normal.sqrMagnitude < 0.5f)
            {
                return outward.normalized; // donde la cortina todavía no cuelga, sus filas coinciden
            }

            return Vector3.Dot(normal, outward) < 0f ? -normal : normal;
        }

        // Vincha: cinta que rodea el pelo por un plano inclinado, de la frente a la nuca.
        private const float BandHalf = 0.008f, BandLift = 0.0025f, BandHeight = 0.045f, BandSlope = 0.42f;

        private void BuildHeadband(Vector3[] points, int columns, int rows)
        {
            _group++;
            int first = Vertices.Count;
            Color band = Tag(_spec.Secondary, FabricId);
            for (int k = 0; k < columns; k++)
            {
                int r = 1;
                while (r < rows - 2 && AboveBand(points[(r + 1) * columns + k]) > 0f)
                {
                    r++;
                }

                Vector3 a = points[r * columns + k], b = points[(r + 1) * columns + k], down = (b - a).normalized, n = ShellNormal(points, r, k, rows, columns);
                float above = AboveBand(a), below = AboveBand(b);
                Vector3 centre = Vector3.Lerp(a, b, above > below ? Mathf.Clamp01(above / (above - below)) : 0f) + n * BandLift;
                for (int e = -1; e <= 1; e += 2)
                {
                    AddAthleteVertex(centre + down * (BandHalf * e), n, Vector2.zero, band, ClothMask, (int)BodyBone.Head, (int)BodyBone.Head, 1f);
                    AddDecal(DecalMode.None, centre);
                }
            }

            for (int k = 0; k < columns - 1; k++)
            {
                int a = first + k * 2;
                AddTriangle(a, a + 2, a + 3);
                AddTriangle(a, a + 3, a + 1);
            }
        }

        /// <summary>Altura de un punto sobre el plano de la vincha (m).</summary>
        private float AboveBand(Vector3 p) => p.y - (_eyeLine + BandHeight + BandSlope * p.z);

        // Trenzas pegadas: cordones del nacimiento al remolino, donde se juntan en un rodete.
        private const int BraidCount = 18, BraidCountLow = 9, BraidSteps = 6, BraidStepsLow = 2;
        private const float BraidHalf = 0.0062f, BraidHeight = 0.0085f, BraidFrom = 0.1f, BunRadius = 0.026f, BraidUv = 0.05f;

        private void BuildBraids()
        {
            _group++;
            int count = _low ? BraidCountLow : BraidCount, steps = _low ? BraidStepsLow : BraidSteps;
            for (int b = 0; b < count; b++)
            {
                float around = (b + 0.5f) / count;
                int first = Vertices.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float t = Mathf.Lerp(BraidFrom, 0.985f, i / (float)steps), half = BraidHalf * (_low ? 1.6f : 1f) * Mathf.Lerp(0.55f, 1f, Smooth01(0f, 0.4f, t));
                    Vector3 p = ScalpAt(around, t), beside = (ScalpAt(around + 0.01f, t) - ScalpAt(around - 0.01f, t)).normalized, down = (ScalpAt(around, t + 0.02f) - ScalpAt(around, t - 0.02f)).normalized;
                    Vector3 n = Vector3.Cross(down, beside).normalized;
                    n = Vector3.Dot(n, p - new Vector3(0f, _eyeLine, 0.02f)) < 0f ? -n : n;
                    float height = BraidHeight * (i == steps ? 0.4f : 1f);
                    AddBraidPoint(p - beside * half, (n * 0.4f - beside).normalized, around - BraidUv * 0.5f, t);
                    AddBraidPoint(p + n * height, n, around, t);
                    AddBraidPoint(p + beside * half, (n * 0.4f + beside).normalized, around + BraidUv * 0.5f, t);
                }

                for (int i = 0; i < steps; i++)
                {
                    int a = first + i * 3;
                    for (int e = 0; e < 2; e++)
                    {
                        AddTriangle(a + e, a + e + 1, a + e + 4);
                        AddTriangle(a + e, a + e + 4, a + e + 3);
                    }
                }
            }

            BuildBun(_scalp[0] + new Vector3(0f, 0.004f, -0.012f));
        }

        private void AddBraidPoint(Vector3 p, Vector3 n, float around, float t)
        {
            AddAthleteVertex(p, n, HairUv(Mathf.Clamp01(around), t, true), _skinColor, HairMask, (int)BodyBone.Head, (int)BodyBone.Head, 1f);
            AddHeadDecal(1f, 0f, HairFlag, _spec.Hair);
        }

        private void BuildBun(Vector3 centre)
        {
            int sides = _low ? 6 : 10, rings = _low ? 3 : 5, first = Vertices.Count;
            for (int r = 0; r <= rings; r++)
            {
                float a = Mathf.PI * r / rings;
                for (int s = 0; s <= sides; s++)
                {
                    float b = Mathf.PI * 2f * s / sides;
                    var n = new Vector3(Mathf.Sin(a) * Mathf.Sin(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Cos(b));
                    AddBraidPoint(centre + new Vector3(n.x, n.y * 0.72f, n.z) * BunRadius, n, s / (float)sides * 0.4f, r / (float)rings * 0.6f);
                }
            }

            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a = first + r * (sides + 1) + s;
                    AddTriangle(a, a + 1, a + sides + 2);
                    AddTriangle(a, a + sides + 2, a + sides + 1);
                }
            }
        }

        /// <summary>Punto del cuero cabelludo a una vuelta (0–1, 0,5 al frente) y una distancia del remolino (0–1, 1 en el nacimiento del pelo).</summary>
        private Vector3 ScalpAt(float around, float t)
        {
            around -= Mathf.Floor(around);
            t = Mathf.Clamp01(t);
            int k = 0, r = 0;
            while (k < GridColumns - 1 && AroundAt(k + 1) < around)
            {
                k++;
            }

            while (r < _headLod.Rows - 2 && _headLod.GridUv[(r + 1) * GridColumns].y < t)
            {
                r++;
            }

            float u = (around - AroundAt(k)) / Mathf.Max(1e-4f, AroundAt(k + 1) - AroundAt(k)), t0 = _headLod.GridUv[r * GridColumns].y, t1 = _headLod.GridUv[(r + 1) * GridColumns].y;
            int next = (k + 1) % GridColumns;
            float v = (t - t0) / Mathf.Max(1e-4f, t1 - t0);
            return Vector3.Lerp(Vector3.Lerp(ScalpPoint(r, k), ScalpPoint(r, next), u), Vector3.Lerp(ScalpPoint(r + 1, k), ScalpPoint(r + 1, next), u), v);
        }
    }
}
