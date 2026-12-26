using System;
using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Armado del jugador con el cuerpo real de <see cref="AthleteBody"/>: viste las piezas que le tocan (camiseta con el diseño del club, short, medias, botines,
    /// guantes, o el buzo y el pantalón largo del cuerpo técnico), pinta cada región con su color y corta la camiseta por los bordes del diseño. Encima van la cara,
    /// los ojos y el peinado (<c>SkinnedBodyGeometry.AthleteHead.cs</c>).
    /// </summary>
    public sealed partial class SkinnedBodyGeometry
    {
        private static AthleteBody _athlete;

        /// <summary>Normales de la tela y la piel originales, una por vértice; vacía si la malla las calcula de sus triángulos (cuerpo procedural).</summary>
        public readonly List<Vector3> Normals = new List<Vector3>();
        /// <summary>Lugar de cada vértice en la textura de detalle (<see cref="AthleteSkin"/>); (0, 0) = sin detalle.</summary>
        public readonly List<Vector2> DetailUv = new List<Vector2>();

        /// <summary>Vértices de la camiseta: van primeros en la malla (0 con el cuerpo procedural).</summary>
        public int ShirtCount { get; private set; }

        // El dorsal y el escudo se proyectan de forma plana sobre la camiseta; sobre este cuerpo van un poco más arriba que en el procedural.
        private const float AthleteDecalShift = 0.055f;
        // Tela con los pliegues en la textura: las ondas dibujadas por el shader (canal y) quedan apagadas (0 significaría «las de siempre»).
        private const float NoWaves = 0.001f;
        private static readonly Vector2 ClothMask = new Vector2(0f, NoWaves), LimbSkinMask = new Vector2(0.35f, NoWaves);
        private const float LapelTone = 1.16f; // el brillo de las solapas respecto del paño del saco
        private const float HeelShade = 0.78f, StrapContrast = 0.5f;
        private const int RegionCount = (int)AthleteRegion.Lapel + 1;
        private const float DarkBootLimit = 0.55f, SoleOnDark = 0.82f, SoleOnLight = 0.16f;
        // Diseños de la camiseta (m, en el cuerpo en reposo): rayas, franja, banda cruzada y V. La izquierda del jugador es −X.
        private const int SleevesPattern = 6, MaxCutPieces = 24;
        private const float PatternStripeHalf = 0.042f, PatternStripeStep = 0.14f, PatternBandLow = 1.255f, PatternBandHigh = 1.4f;
        private const float PatternSashRise = 0.75f, PatternSashHalf = 0.055f, PatternSashCentreY = 1.27f, PatternChevronHalf = 0.052f, PatternChevronY = 1.265f;
        private const float PatternChevronSlope = 0.78f, PatternPlaneEpsilon = 1e-5f;
        private static readonly Vector4[] PlaneBuffer = new Vector4[10], GuardBuffer = new Vector4[10];   // plano de corte y, opcional, semiespacio donde ese corte importa (cero = en todo)

        /// <summary>Usa el cuerpo real en las mallas que se armen después; con null vuelve al procedural.</summary>
        /// <param name="body">Cuerpo leído del archivo o null.</param>
        public static void UseAthlete(AthleteBody body)
        {
            _athlete = body;
            BindPositions = body != null ? body.Bones : ProceduralBind;
        }

        /// <summary>Hay un cuerpo real en uso.</summary>
        public static bool UsesAthlete => _athlete != null;

        /// <summary>Huesos que mueven la malla: los del esqueleto y, con el cuerpo real, los auxiliares de <see cref="HalfTurnBones"/>.</summary>
        public static int BindPoseCount => _athlete != null ? BoneCount + HalfTurnBones.Length : BoneCount;

        /// <summary>Normales para la malla: las del cuerpo real o, con el procedural, las suaves de sus triángulos.</summary>
        /// <returns>Una por vértice.</returns>
        public List<Vector3> MeshNormals() => Normals.Count == Vertices.Count ? Normals : SmoothNormals();

        private void BuildAthlete()
        {
            AthleteBody.Piece[] pieces = _athlete.Pieces[Lod];
            Color[] colors = RegionColors();
            bool kit = _spec.Outfit == Outfit.Kit, suit = _spec.Outfit == Outfit.Suit;
            Dress(pieces[(int)(suit ? AthletePart.Jacket : !kit ? AthletePart.TrackTop : _spec.LongSleeves ? AthletePart.LongShirt : AthletePart.Shirt)], false, colors);
            ShirtCount = Vertices.Count;
            if (kit)
            {
                Dress(pieces[(int)AthletePart.Collar], false, colors);
            }

            Dress(pieces[(int)(!kit && !suit ? AthletePart.TrackTrousers : _spec.Trousers ? AthletePart.Trousers : AthletePart.Shorts)], false, colors);
            for (int side = 0; side < 2; side++)
            {
                bool mirror = side == 1;
                if (!_spec.Trousers)
                {
                    Dress(pieces[(int)AthletePart.Knee], mirror, colors);
                    Dress(pieces[(int)AthletePart.Sock], mirror, colors);
                }

                if (!_spec.LongSleeves)
                {
                    Dress(pieces[(int)AthletePart.Forearm], mirror, colors);
                }

                Dress(pieces[(int)AthletePart.Boot], mirror, colors);
                Dress(pieces[(int)(_spec.Keeper ? AthletePart.Glove : AthletePart.Hand)], mirror, colors);
            }

            ShapeBody();
            _clothCount = Vertices.Count;
            BuildNeckwear();
            BuildAthleteHead();
        }

        private Color[] RegionColors()
        {
            bool dark = _spec.Boots.grayscale < DarkBootLimit;
            float sole = dark && _spec.Outfit != Outfit.Suit ? SoleOnDark : SoleOnLight;
            var colors = new Color[RegionCount];
            colors[(int)AthleteRegion.Skin] = Tag(_spec.Skin, SkinId);
            colors[(int)AthleteRegion.Shirt] = Tag(_spec.Shirt, FabricId);
            colors[(int)AthleteRegion.Sleeve] = Tag(_spec.Pattern == SleevesPattern ? _spec.Secondary : _spec.Shirt, FabricId);
            colors[(int)AthleteRegion.Collar] = Tag(_spec.Secondary, FabricId);
            colors[(int)AthleteRegion.Shorts] = Tag(_spec.Shorts, FabricId);
            colors[(int)AthleteRegion.Sock] = _spec.BareLegs ? Tag(_spec.Skin, SkinId) : Tag(_spec.Socks, FabricId);
            colors[(int)AthleteRegion.Stripe] = _spec.BareLegs ? Tag(_spec.Skin, SkinId) : Tag(SockStripe(), FabricId);
            colors[(int)AthleteRegion.Boot] = Tag(_spec.Boots, BootId);
            colors[(int)AthleteRegion.Sole] = Tag(new Color(sole, sole, sole), BootId);
            colors[(int)AthleteRegion.Heel] = Tag(ScaleRgb(_spec.Boots, HeelShade), BootId);
            colors[(int)AthleteRegion.Glove] = Tag(_spec.Gloves, FabricId);
            colors[(int)AthleteRegion.Strap] = Tag(_spec.Gloves.grayscale > StrapContrast ? new Color(InkDark, InkDark, InkDark) : new Color(InkLight, InkLight, InkLight), FabricId);
            colors[(int)AthleteRegion.Tie] = colors[(int)AthleteRegion.Trim] = Tag(_spec.Accent, FabricId);
            colors[(int)AthleteRegion.Button] = Tag(new Color(InkDark, InkDark, InkDark), BootId);
            colors[(int)AthleteRegion.Lapel] = Tag(ScaleRgb(_spec.Shirt, LapelTone), FabricId);
            return colors;
        }

        /// <summary>Vértice de una pieza con todo lo que hay que interpolar al cortarla por el diseño de la camiseta.</summary>
        private struct ClothVertex
        {
            public Vector3 P, N;
            public Vector2 Uv;
            public byte Bone0, Bone1;
            public float Weight0;
        }

        private readonly List<int> _pieceIndex = new List<int>();
        private readonly HashSet<long> _shirtPoints = new HashSet<long>();
        private static readonly int[] SeamCorners = new int[3];
        private static readonly List<float> SeamCuts = new List<float>();

        /// <summary>Agrega una pieza a la malla; <paramref name="mirror"/> arma la del lado derecho a partir de la izquierda.</summary>
        private void Dress(AthleteBody.Piece piece, bool mirror, Color[] colors)
        {
            _group++;
            _cutVertices.Clear();
            bool cutPattern = _spec.Pattern != 0 && _spec.Pattern != SleevesPattern;
            _pieceIndex.Clear();
            for (int i = 0; i < piece.Positions.Length; i++)
            {
                _pieceIndex.Add(-1); // los vértices se agregan cuando un triángulo los usa: los que el diseño corta no quedan sueltos
            }

            _shirtPoints.Clear();
            for (int i = 0; cutPattern && i < piece.Positions.Length; i++)
            {
                if (piece.Region[i] == (byte)AthleteRegion.Shirt)
                {
                    _shirtPoints.Add(PointKey(piece.Positions[i]));
                }
            }

            for (int t = 0; t < piece.Triangles.Length; t += 3)
            {
                int a = piece.Triangles[t], b = piece.Triangles[t + 1], c = piece.Triangles[t + 2];
                bool shirt = piece.Region[a] == (byte)AthleteRegion.Shirt;
                if (_shirtPoints.Count > 0 && (shirt ? EmitClubPattern(piece, a, b, c, colors) : EmitSeam(piece, a, b, c, mirror, colors)))
                {
                    continue;
                }

                Triangles.Add(PieceVertex(piece, a, mirror, colors));
                Triangles.Add(PieceVertex(piece, mirror ? c : b, mirror, colors));
                Triangles.Add(PieceVertex(piece, mirror ? b : c, mirror, colors));
            }
        }

        private int PieceVertex(AthleteBody.Piece piece, int i, bool mirror, Color[] colors)
        {
            if (_pieceIndex[i] < 0)
            {
                _pieceIndex[i] = Vertices.Count;
                AddCloth(Read(piece, i, mirror), piece.Region[i], colors[piece.Region[i]]);
            }

            return _pieceIndex[i];
        }

        private static ClothVertex Read(AthleteBody.Piece piece, int i, bool mirror)
        {
            Vector3 p = piece.Positions[i], n = piece.Normals[i];
            return new ClothVertex
            {
                P = mirror ? new Vector3(-p.x, p.y, p.z) : p, N = mirror ? new Vector3(-n.x, n.y, n.z) : n, Uv = piece.Uv[i],
                Bone0 = mirror ? MirrorBone(piece.Bone0[i]) : piece.Bone0[i], Bone1 = mirror ? MirrorBone(piece.Bone1[i]) : piece.Bone1[i], Weight0 = piece.Weight0[i] / 255f
            };
        }

        private const int ArmBones = 3, LegBones = 4;

        private static byte MirrorBone(byte bone)
        {
            if (bone >= BoneCount) return (byte)(BoneCount + ((bone - BoneCount) ^ 1)); // los auxiliares vienen de a pares: izquierdo y derecho
            if (bone >= (int)BodyBone.ShoulderL && bone <= (int)BodyBone.WristL) return (byte)(bone + ArmBones);
            if (bone >= (int)BodyBone.ShoulderR && bone <= (int)BodyBone.WristR) return (byte)(bone - ArmBones);
            if (bone >= (int)BodyBone.HipL && bone <= (int)BodyBone.ToeL) return (byte)(bone + LegBones);
            return bone >= (int)BodyBone.HipR ? (byte)(bone - LegBones) : bone;
        }

        // Soltura de la tela (para el shader): 0 donde va pegada al cuerpo y cerca de 1 en el borde que cuelga. Alturas y largos en el cuerpo en reposo (m).
        private const float ShirtLooseFrom = 1.3f, ShirtHem = 0.876f, ShirtProfile = 1.5f, ShortsLooseFrom = 0.9f, ShortsHem = 0.599f, ShortsProfile = 1.4f;
        private const float SleeveLooseFrom = 0.04f, SleeveCuff = 0.2f, SleeveProfile = 1.2f, LongSleeveCuff = 0.52f, LongSleeveLoose = 0.5f, TrouserLooseFrom = 0.6f, TrouserHem = 0.15f, TrouserLoose = 0.4f;
        private const float LooseScale = 0.98f; // la parte entera dice qué parte de la ropa es (ClothSway) y la fracción, cuánto se suelta
        private const float TorsoFlatness = 2f, LegFlatness = 0.65f; // el torso es más ancho que hondo y el pantalón, al revés: (ancho / fondo)²
        private const int LeftSleevePart = 1, RightSleevePart = 2, LeftLegPart = 3, RightLegPart = 4;

        private const float SuitStiffness = 0.6f, FrontHalf = 0.12f, LegsUnder = 1.1f, LegsHalf = 0.25f; // el paño del traje se mueve menos que una camiseta

        /// <summary>De qué parte de la ropa cuelga un adorno del traje o del conjunto deportivo: se mueve con la tela que tiene debajo, así no se separa ni la atraviesa.</summary>
        private byte ClothOf(byte region, Vector3 p)
        {
            bool front = Mathf.Abs(p.x) < FrontHalf;
            switch ((AthleteRegion)region)
            {
                case AthleteRegion.Lapel:
                case AthleteRegion.Tie:
                case AthleteRegion.Button: return (byte)AthleteRegion.Shirt;
                case AthleteRegion.Collar: return (byte)(front ? AthleteRegion.Shirt : AthleteRegion.Sleeve);
                case AthleteRegion.Trim: return (byte)(front && p.y > ShirtHem - SeamMargin ? AthleteRegion.Shirt : p.y < LegsUnder && Mathf.Abs(p.x) < LegsHalf ? AthleteRegion.Shorts : AthleteRegion.Sleeve);
                default: return region;
            }
        }

        private const float SeamMargin = 0.03f;

        /// <summary>Cuánto se suelta la tela en un punto y hacia dónde se abre: desde el eje del cuerpo, del brazo o de la pierna, así todo el borde se mueve parejo.</summary>
        private Vector2 SwayMask(byte region, Vector3 p, out Vector3 outward)
        {
            float loose;
            int part;
            bool left = p.x < 0f;
            region = _spec.Outfit == Outfit.Kit ? region : ClothOf(region, p);
            if (region == (byte)AthleteRegion.Shirt)
            {
                part = 0;
                loose = Mathf.Pow(Mathf.Clamp01((ShirtLooseFrom - p.y) / (ShirtLooseFrom - ShirtHem)), ShirtProfile);
                outward = new Vector3(p.x, 0f, p.z * TorsoFlatness);
            }
            else if (region == (byte)AthleteRegion.Sleeve)
            {
                part = left ? LeftSleevePart : RightSleevePart;
                Vector3 shoulder = BindPositions[(int)(left ? BodyBone.ShoulderL : BodyBone.ShoulderR)], elbow = BindPositions[(int)(left ? BodyBone.ElbowL : BodyBone.ElbowR)];
                Vector3 axis = (elbow - shoulder).normalized, from = shoulder;
                float down = Vector3.Dot(p - shoulder, axis), t = Mathf.Clamp01((down - SleeveLooseFrom) / ((_spec.LongSleeves ? LongSleeveCuff : SleeveCuff) - SleeveLooseFrom));
                loose = _spec.LongSleeves ? LongSleeveLoose * Mathf.Sin(t * Mathf.PI) : Mathf.Pow(t, SleeveProfile);
                if (down > Vector3.Distance(elbow, shoulder))
                {
                    from = elbow; // manga larga: del codo para abajo se abre desde el antebrazo
                    axis = (BindPositions[(int)(left ? BodyBone.WristL : BodyBone.WristR)] - elbow).normalized;
                }

                outward = p - from - axis * Vector3.Dot(p - from, axis);
            }
            else if (region == (byte)AthleteRegion.Shorts)
            {
                part = left ? LeftLegPart : RightLegPart;
                loose = _spec.Trousers ? TrouserLoose * Mathf.Clamp01((TrouserLooseFrom - p.y) / (TrouserLooseFrom - TrouserHem))
                    : Mathf.Pow(Mathf.Clamp01((ShortsLooseFrom - p.y) / (ShortsLooseFrom - ShortsHem)), ShortsProfile);
                Vector3 knee = BindPositions[(int)(left ? BodyBone.KneeL : BodyBone.KneeR)];
                outward = new Vector3(p.x - knee.x, 0f, (p.z - knee.z) * LegFlatness);
            }
            else
            {
                outward = Vector3.zero;
                return region == (byte)AthleteRegion.Skin ? LimbSkinMask : ClothMask;
            }

            outward = outward.normalized;
            return new Vector2(part + loose * LooseScale * (_spec.Outfit == Outfit.Suit ? SuitStiffness : 1f), NoWaves);
        }

        private void AddCloth(ClothVertex v, byte region, Color color)
        {
            Vector2 mask = SwayMask(region, v.P, out Vector3 outward);
            AddAthleteVertex(v.P, v.N, v.Uv, color, mask, v.Bone0, v.Bone1, v.Weight0);
            Outward[Outward.Count - 1] = outward;
            AddDecal(region == (byte)AthleteRegion.Shirt ? DecalMode.Torso : DecalMode.None, v.P);
        }

        /// <summary>Agrega un vértice con su normal y su lugar en la textura; quien llama agrega después su decal.</summary>
        private void AddAthleteVertex(Vector3 p, Vector3 n, Vector2 uv, Color color, Vector2 mask, int bone0, int bone1, float weight0)
        {
            Vertices.Add(p);
            Normals.Add(n);
            DetailUv.Add(uv);
            BaseColors.Add(color);
            Colors.Add(color);
            Masks.Add(mask);
            Outward.Add(Vector4.zero);
            Bone0.Add(bone0);
            Bone1.Add(bone1);
            Weight0.Add(weight0);
            Group.Add(_group);
        }

        /// <summary>
        /// Corta un triángulo de la camiseta por los bordes del diseño del club y agrega cada pedazo con su color. Devuelve falso si el triángulo entero queda del
        /// color principal: ese usa los vértices compartidos de la pieza. Los pedazos también comparten los suyos (<see cref="CutVertex"/>).
        /// </summary>
        private bool EmitClubPattern(AthleteBody.Piece piece, int a, int b, int c, Color[] colors)
        {
            for (int g = 0; g < GuardBuffer.Length; g++)
            {
                GuardBuffer[g] = default;
            }

            int planes = PatternPlanes(_spec.Pattern, PlaneBuffer, GuardBuffer);
            var parts = new List<ClothVertex[]> { new[] { Read(piece, a, false), Read(piece, b, false), Read(piece, c, false) } };
            for (int k = 0; k < planes && parts.Count < MaxCutPieces; k++)
            {
                var next = new List<ClothVertex[]>(parts.Count + 1);
                foreach (ClothVertex[] part in parts)
                {
                    SplitCloth(part, PlaneBuffer[k], GuardBuffer[k], _spec.Pattern == ChevronPattern, next);
                }

                parts = next;
            }

            if (parts.Count == 1 && parts[0].Length == 3 && !InShirtPattern(_spec.Pattern, Centre(parts[0])))
            {
                return false;
            }

            foreach (ClothVertex[] part in parts)
            {
                bool trim = InShirtPattern(_spec.Pattern, Centre(part));
                Color color = colors[(int)(trim ? AthleteRegion.Collar : AthleteRegion.Shirt)];
                int first = CutVertex(part[0], trim, color), last = CutVertex(part[1], trim, color);
                for (int v = 2; v < part.Length; v++) // los pedazos son convexos: se arman en abanico
                {
                    int next = CutVertex(part[v], trim, color);
                    Triangles.Add(first);
                    Triangles.Add(last);
                    Triangles.Add(next);
                    last = next;
                }
            }

            return true;
        }

        /// <summary>
        /// Triángulo de la manga pegado al torso: el diseño no llega a la manga, pero el borde que comparten lleva los mismos vértices en los dos lados para que la costura no se abra.
        /// </summary>
        private bool EmitSeam(AthleteBody.Piece piece, int a, int b, int c, bool mirror, Color[] colors)
        {
            if (mirror)
            {
                return false;
            }

            SeamCorners[0] = a;
            SeamCorners[1] = b;
            SeamCorners[2] = c;
            int planes = PatternPlanes(_spec.Pattern, PlaneBuffer, GuardBuffer);
            for (int k = 0; k < 3; k++)
            {
                int from = SeamCorners[k], to = SeamCorners[(k + 1) % 3];
                if (!_shirtPoints.Contains(PointKey(piece.Positions[from])) || !_shirtPoints.Contains(PointKey(piece.Positions[to])))
                {
                    continue;
                }

                ClothVertex v = Read(piece, from, false), next = Read(piece, to, false);
                SeamCuts.Clear();
                for (int i = 0; i < planes; i++)
                {
                    Vector4 plane = PlaneBuffer[i];
                    var n = new Vector3(plane.x, plane.y, plane.z);
                    float d = Vector3.Dot(n, v.P) - plane.w, e = Vector3.Dot(n, next.P) - plane.w;
                    if ((d > PatternPlaneEpsilon && e < -PatternPlaneEpsilon || d < -PatternPlaneEpsilon && e > PatternPlaneEpsilon)
                        && Reaches(GuardBuffer[i], _spec.Pattern == ChevronPattern, v.P + (next.P - v.P) * (d / (d - e))))
                    {
                        SeamCuts.Add(d / (d - e));
                    }
                }

                if (SeamCuts.Count == 0)
                {
                    continue;
                }

                SeamCuts.Sort();
                int apex = PieceVertex(piece, SeamCorners[(k + 2) % 3], false, colors), last = PieceVertex(piece, from, false, colors);
                foreach (float t in SeamCuts)
                {
                    int cut = Vertices.Count;
                    AddCloth(Blend(v, next, t), piece.Region[from], colors[piece.Region[from]]);
                    AddTriangle(apex, last, cut);
                    last = cut;
                }

                AddTriangle(apex, last, PieceVertex(piece, to, false, colors));
                return true;
            }

            return false;
        }

        private static Vector3 Centre(ClothVertex[] part)
        {
            Vector3 sum = Vector3.zero;
            foreach (ClothVertex v in part)
            {
                sum += v.P;
            }

            return sum / part.Length;
        }

        // Clave de un vértice cortado en 63 bits: posición (en 1/16384 m, corrida 1 m), lugar en la textura (en 1/255) y color.
        private const float CutKeyOffset = 1f, CutKeyScale = 16384f, CutKeyUvScale = 255f;
        private const int CutKeyWideBits = 16, CutKeyNarrowBits = 15, CutKeyUvBits = 8;
        private readonly Dictionary<long, int> _cutVertices = new Dictionary<long, int>();

        /// <summary>Vértice de un pedazo cortado. Los pedazos vecinos del mismo color usan el mismo: así la placa calcula cada uno una sola vez.</summary>
        private int CutVertex(ClothVertex v, bool trim, Color color)
        {
            long key = KeyPart(v.P.y);
            key = key << CutKeyNarrowBits | KeyPart(v.P.x);
            key = key << CutKeyNarrowBits | KeyPart(v.P.z);
            key = key << CutKeyUvBits | (long)(v.Uv.x * CutKeyUvScale);
            key = key << CutKeyUvBits | (long)(v.Uv.y * CutKeyUvScale);
            key = key << 1 | (trim ? 1L : 0L);
            if (!_cutVertices.TryGetValue(key, out int index))
            {
                index = Vertices.Count;
                _cutVertices.Add(key, index);
                AddCloth(v, (byte)AthleteRegion.Shirt, color);
            }

            return index;
        }

        private static long PointKey(Vector3 p) => (KeyPart(p.y) << CutKeyNarrowBits | KeyPart(p.x)) << CutKeyNarrowBits | KeyPart(p.z);

        private static long KeyPart(float metres) => (long)Math.Round((metres + CutKeyOffset) * CutKeyScale);

        /// <summary>
        /// Si el corte llega a este punto. Se decide punto por punto y no por triángulo: un borde lo comparten dos triángulos y los dos tienen que partirlo igual, o la tela se
        /// abre al doblarse el cuerpo.
        /// </summary>
        private static bool Reaches(Vector4 guard, bool front, Vector3 p) =>
            guard.x * p.x + guard.y * p.y + guard.z * p.z >= guard.w - PatternPlaneEpsilon && (!front || p.z >= -PatternPlaneEpsilon);

        private static readonly List<ClothVertex> Over = new List<ClothVertex>(), Under = new List<ClothVertex>(), Whole = new List<ClothVertex>();

        /// <summary>
        /// Parte un polígono convexo por un plano (dot(n, p) = d); el vértice nuevo interpola posición, normal y textura, y reparte los huesos de los dos extremos. Si el corte
        /// llega a un solo borde, el polígono queda entero con ese vértice de más.
        /// </summary>
        private static void SplitCloth(ClothVertex[] part, Vector4 plane, Vector4 guard, bool front, List<ClothVertex[]> output)
        {
            var n = new Vector3(plane.x, plane.y, plane.z);
            Over.Clear();
            Under.Clear();
            Whole.Clear();
            int cuts = 0;
            bool above = false, below = false;
            for (int i = 0; i < part.Length; i++)
            {
                ClothVertex v = part[i], next = part[(i + 1) % part.Length];
                float d = Vector3.Dot(n, v.P) - plane.w, e = Vector3.Dot(n, next.P) - plane.w;
                Whole.Add(v);
                if (d >= -PatternPlaneEpsilon)
                {
                    Over.Add(v);
                    above |= d > PatternPlaneEpsilon;
                }

                if (d <= PatternPlaneEpsilon)
                {
                    Under.Add(v);
                    below |= d < -PatternPlaneEpsilon;
                    cuts += d >= -PatternPlaneEpsilon && Reaches(guard, front, v.P) ? 1 : 0; // el plano pasa justo por el vértice
                }

                if (d > PatternPlaneEpsilon && e < -PatternPlaneEpsilon || d < -PatternPlaneEpsilon && e > PatternPlaneEpsilon)
                {
                    ClothVertex cut = Blend(v, next, d / (d - e));
                    if (!Reaches(guard, front, cut.P))
                    {
                        continue;
                    }

                    cuts++;
                    Whole.Add(cut);
                    Over.Add(cut);
                    Under.Add(cut);
                }
            }

            if (cuts < 2 || !above || !below)
            {
                output.Add(Whole.Count == part.Length ? part : Whole.ToArray());
                return;
            }

            output.Add(Over.ToArray());
            output.Add(Under.ToArray());
        }

        private static ClothVertex Blend(ClothVertex a, ClothVertex b, float t)
        {
            ClothVertex near = t < 0.5f ? a : b;
            near.P = a.P + (b.P - a.P) * t;
            near.N = (a.N + (b.N - a.N) * t).normalized;
            near.Uv = a.Uv + (b.Uv - a.Uv) * t;
            BlendBones(a, b, t, ref near);
            return near;
        }

        /// <summary>
        /// Huesos de un punto cortado: suma lo que pesa cada hueso en los dos extremos y deja los dos más fuertes. Si tomara los del extremo más cercano, el borde de una
        /// franja se quebraría al doblarse el cuerpo.
        /// </summary>
        private static void BlendBones(ClothVertex a, ClothVertex b, float t, ref ClothVertex result)
        {
            float best = -1f, second = -1f;
            byte first = a.Bone0, other = a.Bone0;
            for (int k = 0; k < 4; k++)
            {
                byte bone = k == 0 ? a.Bone0 : k == 1 ? a.Bone1 : k == 2 ? b.Bone0 : b.Bone1;
                float weight = (WeightOf(a, bone) * (1f - t)) + (WeightOf(b, bone) * t);
                if (bone == first && best >= 0f || bone == other && second >= 0f)
                {
                    continue; // ya contado
                }

                if (weight > best)
                {
                    second = best;
                    other = first;
                    best = weight;
                    first = bone;
                }
                else if (weight > second)
                {
                    second = weight;
                    other = bone;
                }
            }

            second = Mathf.Max(second, 0f);
            result.Bone0 = first;
            result.Bone1 = second > 0f ? other : first;
            result.Weight0 = second > 0f ? best / (best + second) : 1f;
        }

        private static float WeightOf(ClothVertex v, byte bone) => (v.Bone0 == bone ? v.Weight0 : 0f) + (v.Bone1 == bone && v.Bone1 != v.Bone0 ? 1f - v.Weight0 : 0f);

        /// <summary>
        /// Planos (normal, desplazamiento) donde cambia el diseño de la camiseta. Los triángulos se cortan por estos planos, así el borde del diseño es recto y nítido sin
        /// importar lo grande que sea el triángulo del cuerpo (por vértice salía con flecos y degradado). Las mangas son otra región: el diseño no llega a ellas.
        /// </summary>
        private static int PatternPlanes(int pattern, Vector4[] planes, Vector4[] guards)
        {
            int n = 0;
            switch (pattern)
            {
                case 1: // rayas verticales
                    for (int k = -1; k <= 1; k++)
                    {
                        planes[n++] = new Vector4(1f, 0f, 0f, k * PatternStripeStep - PatternStripeHalf);
                        planes[n++] = new Vector4(1f, 0f, 0f, k * PatternStripeStep + PatternStripeHalf);
                    }

                    break;
                case 2: // franja horizontal
                    planes[n++] = new Vector4(0f, 1f, 0f, PatternBandLow);
                    planes[n++] = new Vector4(0f, 1f, 0f, PatternBandHigh);
                    break;
                case 3: // banda cruzada, del hombro izquierdo a la cadera derecha: x + subida·(y − centro) = ±mitad
                    planes[n++] = new Vector4(1f, PatternSashRise, 0f, PatternSashRise * PatternSashCentreY - PatternSashHalf);
                    planes[n++] = new Vector4(1f, PatternSashRise, 0f, PatternSashRise * PatternSashCentreY + PatternSashHalf);
                    break;
                case 4: // V, solo en el pecho (atrás taparía el número): baja de los hombros al vértice; cada brazo solo se corta de su lado
                    planes[n++] = new Vector4(0f, 0f, 1f, 0f);
                    planes[n++] = new Vector4(1f, 0f, 0f, 0f);
                    for (int side = 1; side >= -1; side -= 2)
                    {
                        guards[n] = guards[n + 1] = new Vector4(side, 0f, 0f, 0f);
                        planes[n++] = new Vector4(side, -PatternChevronSlope, 0f, -PatternChevronSlope * PatternChevronY - PatternChevronHalf);
                        planes[n++] = new Vector4(side, -PatternChevronSlope, 0f, -PatternChevronSlope * PatternChevronY + PatternChevronHalf);
                    }

                    break;
                case 5: // mitades
                    planes[n++] = new Vector4(1f, 0f, 0f, 0f);
                    break;
            }

            return n;
        }

        /// <summary>Si un punto de la camiseta cae sobre el diseño (rayas, franja, banda cruzada, V o mitades) y entonces va en el color secundario.</summary>
        private static bool InShirtPattern(int pattern, Vector3 p)
        {
            switch (pattern)
            {
                case 1: // tres rayas: en el centro y a cada lado
                    double k = Math.Round(p.x / PatternStripeStep);
                    return Math.Abs(k) <= 1 && Math.Abs(p.x - k * PatternStripeStep) < PatternStripeHalf;
                case 2:
                    return p.y > PatternBandLow && p.y < PatternBandHigh;
                case 3:
                    return Mathf.Abs((p.y - PatternSashCentreY) * PatternSashRise + p.x) < PatternSashHalf;
                case 4:
                    return p.z > 0f && Mathf.Abs(Mathf.Abs(p.x) - (p.y - PatternChevronY) * PatternChevronSlope) < PatternChevronHalf;
                case 5: // el segundo color, del lado izquierdo del jugador
                    return p.x < 0f;
                default:
                    return false;
            }
        }
    }
}
