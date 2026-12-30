using Football.Core.MatchCore;
using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// Telas de la hinchada (<see cref="StandBanners"/>): el telón y los banderones que bajan por la popular al empezar cada tiempo, las cintas que cuelgan de arriba abajo,
    /// las banderas de palo y los trapos de la baranda y del muro. Ondean en el shader; aquí solo se colocan y se decide cuándo aparece el telón.
    /// </summary>
    public sealed partial class MatchView
    {
        private const float ClothLift = 2.45f, RibbonLift = 1.95f, RibbonWidth = 1.05f, RibbonShift = 3.2f, RibbonFrom = 0.97f, RibbonTo = 0.07f, RibbonShare = 0.84f;
        private const float TelonTop = 0.86f, TelonSlopeShare = 0.6f, TelonLengthShare = 0.6f, IdolShare = 0.52f, IdolSeparation = 1.4f;
        private const float FlagHand = 1.45f, FlagOut = 0.18f, RagRailGap = 0.05f, RagWallGap = 0.12f, RagWallLift = 0.62f, RagWallShare = 0.36f, RagShake = 0.22f, RagTilt = 0.16f, RagTie = 1.5f, RagSag = 0.07f, RagRope = 0.08f;
        private const uint RagSalt = 0x165667B1u, FlagSalt = 0xD3A2646Cu;

        private StandBanners _banners;
        private float _wind, _tifo, _tifoStay;
        private bool _tifoOut, _inPlay;
        private int _halfSeen;

        /// <summary>Cuelga las telas de las tres tribunas que se ven durante el partido.</summary>
        /// <returns>Verdadero si se colgaron; si el dispositivo no puede dibujarlas quedan las tablas de siempre.</returns>
        private bool HangCloths(float halfL, float halfW, KitColors first, KitColors second)
        {
            if (!StandBanners.Available)
            {
                return false;
            }

            CrowdWords words = ClubWords.Crowd(_hostClub);
            string name = ClubWords.Flag(_hostClub, _hostName);
            string[] shortPhrases = words?.Short ?? new[] { name, Locale.Get("crowd.rag.0"), Locale.Get("crowd.rag.1") };
            _banners = new StandBanners(first, second, ClubWords.Tifo(_hostClub, _hostName), words?.Flag ?? name, Locale.Get("crowd.idol"), LongPhrases(words), shortPhrases);
            float endLen = 2f * halfW + CrowdEndExtra, lateralLen = 2f * halfL + CrowdLateralExtra;
            Dress(CrowdEnd.Left, halfL, halfW, _rows.Left, endLen, 0, true);
            Dress(CrowdEnd.Right, halfL, halfW, _rows.Right, endLen, 2, false);
            if (!HasTower) // en la platea y los palcos no hay hinchada con banderas
            {
                Dress(CrowdEnd.Lateral, halfL, halfW, _rows.Far, lateralLen, 1, false);
            }

            _tifo = 0f;
            _tifoOut = true;
            return true;
        }

        /// <summary>Leyendas de los trapos largos: las propias del club y, para completar, las de cualquier hinchada.</summary>
        private static string[] LongPhrases(CrowdWords words)
        {
            int own = words?.Long?.Length ?? 0;
            var phrases = new string[Mathf.Max(own, StandBanners.LongRags)];
            for (int i = 0; i < phrases.Length; i++)
            {
                phrases[i] = i < own ? words.Long[i] : Locale.Get("crowd.banner." + (i - own) % StandDecor.PhraseCount);
            }

            return phrases;
        }

        private void Dress(CrowdEnd stand, float halfL, float halfW, int steps, float length, int index, bool popular)
        {
            CrowdTuning t = Fans;
            StandPlane plane = PlaneOf(stand, halfL, halfW);
            int lower = LowerRows(steps); // el telón, las tiras y las banderas de abajo no pasan el frente de la bandeja alta
            float slope = lower * Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise);
            var sheet = new ClothSheet();
            var covered = new Rect(0f, 0f, 0f, 0f); // lo que tapa el telón: a lo largo de la fila y subiendo por la tribuna
            int seed = ArtSeed + index * 1000;
            Vector3 down = -plane.Tangent;
            if (popular)
            {
                float aspect = StandBanners.Aspect(BannerPiece.Tifo), height = Mathf.Min(slope * TelonSlopeShare, length * TelonLengthShare / aspect), width = height * aspect;
                sheet.Hang(plane.At(-width * 0.5f, slope * TelonTop, ClothLift), plane.Side, down, width, height, StandBanners.Uv(BannerPiece.Tifo), 0.12f, 0.2f, 2.2f, 1.3f, 40, 14, true);
                covered = new Rect(-width * 0.5f, slope * TelonTop - height, width, height);
                float idol = slope * IdolShare, idolWidth = idol * StandBanners.Aspect(BannerPiece.IdolA);
                for (int side = -1; side <= 1; side += 2)
                {
                    float u = side * (width * 0.5f + IdolSeparation + idolWidth * 0.5f);
                    if (Mathf.Abs(u) + idolWidth * 0.5f < length * 0.5f)
                    {
                        covered.xMin = Mathf.Min(covered.xMin, u - idolWidth * 0.5f);
                        covered.xMax = Mathf.Max(covered.xMax, u + idolWidth * 0.5f);
                        sheet.Hang(plane.At(u - idolWidth * 0.5f, slope * TelonTop, ClothLift), plane.Side, down, idolWidth, idol, StandBanners.Uv(side < 0 ? BannerPiece.IdolA : BannerPiece.IdolB), 0.08f, 0.14f, 0.7f, 1.5f, 10, 12, true);
                    }
                }
            }

            int ribbons = t.Ribbons != null && index < t.Ribbons.Length ? t.Ribbons[index] : 0;
            for (int i = 0; i < ribbons; i++)
            {
                float u = (i - (ribbons - 1) * 0.5f) * length * RibbonShare / ribbons, shift = (i % 2 == 0 ? 1f : -1f) * RibbonShift;
                Vector3 top = plane.At(u, slope * RibbonFrom, RibbonLift), run = plane.At(u + shift, slope * RibbonTo, RibbonLift) - top;
                sheet.Hang(top, plane.Side, run.normalized, RibbonWidth, run.magnitude, StandBanners.Uv(BannerPiece.Ribbon), 0.1f, 0.18f, 0.15f, 3.6f, 1, 26, false);
            }

            Vector3 along = stand == CrowdEnd.Lateral ? Vector3.right : Vector3.forward;
            float spacing = (popular ? t.FlagSpacing.x : stand == CrowdEnd.Lateral ? t.FlagSpacing.y : t.FlagSpacing.z) * (_look.Derby ? DerbyParty.FlagGap : 1f);
            PlaceFlags(sheet, plane, along, lower, length, spacing, seed, covered);
            int[] cuts = Cuts(steps);
            for (int i = 0; i < cuts.Length; i++)
            {
                StandPlane high = plane;
                high.Origin += cuts[i] * (plane.Tangent * Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise)) + Vector3.up * ((i + 1) * StadiumLook.Styles.UpperRise);
                PlaceFlags(sheet, high, along, (i + 1 < cuts.Length ? cuts[i + 1] : steps) - cuts[i], length, spacing * UpperFlagGap, seed + UpperSeed * (i + 1), default);
            }

            PlaceRags(sheet, plane, steps, length, seed);
            Mesh mesh = sheet.Build();
            _meshes.Add(mesh);
            _crowdTriangles += sheet.Triangles;
            var go = new GameObject("TelasHinchada");
            go.transform.SetParent(_crowd, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _banners.Material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Banderas de palo repartidas en tres alturas de la tribuna.</summary>
        private void PlaceFlags(ClothSheet sheet, StandPlane plane, Vector3 along, int steps, float length, float spacing, int seed, Rect covered)
        {
            Vector3 size = Fans.FlagSize, outward = Vector3.Cross(plane.Side, Vector3.up).normalized;
            if (Vector3.Dot(outward, plane.Normal) < 0f)
            {
                outward = -outward;
            }

            Vector4 stick = StandBanners.Uv(BannerPiece.Plain);
            float rise = Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise);
            int row = 0;
            foreach (int step in new[] { steps / 5, steps / 2, steps - 2 })
            {
                float shift = row++ * spacing * 0.37f;
                for (float a = -length * 0.5f + spacing * 0.5f + shift; a < length * 0.5f - 1f; a += spacing)
                {
                    uint h = FanShapes.Mix(seed++ ^ unchecked((int)FlagSalt));
                    float place = ((h & 255) / 255f - 0.5f) * spacing * 0.4f, tall = 0.85f + ((h >> 8) & 255) / 255f * 0.4f;
                    Vector3 foot = plane.Origin + plane.Side * (a + place);
                    // Origin está en el primer escalón: los demás suben y se alejan de a uno.
                    foot += -outward * (step * StepDepth) + Vector3.up * (step * StepRise + FlagHand) + outward * FlagOut;
                    var piece = (BannerPiece)((int)BannerPiece.FlagFirst + (int)((h >> 16) & 3));
                    sheet.Flag(foot, along, outward, ((h >> 20) & 1) == 0, size.x * tall, size.y * tall, size.z * tall, StandBanners.Uv(piece), stick, 7, 3, covered.width > 0f && covered.Contains(new Vector2(a + place, step * rise + tall * size.x)));
                }
            }
        }

        /// <summary>Trapos con frases: colgados de la baranda, delante de la primera fila, y otros más grandes en el muro del fondo.</summary>
        private void PlaceRags(ClothSheet sheet, StandPlane plane, int steps, float length, int seed)
        {
            CrowdTuning t = Fans;
            Vector3 back = -Vector3.Cross(plane.Side, Vector3.up).normalized;
            if (Vector3.Dot(back, plane.Normal) > 0f)
            {
                back = -back; // hacia afuera del estadio
            }

            HangRow(sheet, plane, back * (RailOffset - StepOffset(0) - RagRailGap), RailHeight - 0.02f, length, t.RagGap, seed);
            foreach (int cut in Cuts(steps))
            {
                HangRow(sheet, plane, back * (BalconyFront(cut) - BalconyReach - BalconyRailThick * 0.5f - StepOffset(0) - RagRailGap), BalconyFloor(cut) + BalconyRailOver, length, t.RagGap * BalconyRagGap, seed + UpperSeed * _rows.Tray(cut));
            }

            float wallZ = steps * StepDepth - StepDepth * 0.5f - RagWallGap;
            Vector4 rope = StandBanners.Uv(BannerPiece.Plain);
            int count = Mathf.Max(1, Mathf.RoundToInt(length / (_look.Derby ? DerbyParty.WallRagEvery : WallRagEvery)));
            for (int i = 0; i < count; i++)
            {
                int rag = (i * 3 + seed) % StandBanners.LongRags;
                float aspect = StandBanners.Aspect(BannerPiece.Rag, rag), tall = Mathf.Min(t.RagOnWall, length * RagWallShare / aspect), width = tall * aspect;
                Vector3 corner = plane.Origin + plane.Side * ((i + 0.5f - count * 0.5f) * length / count - width * 0.5f) + back * wallZ;
                corner.y = StepTop(steps - 1) + RagWallLift + tall;
                sheet.Tied(corner, plane.Side, Vector3.down, width, tall, StandBanners.Uv(BannerPiece.Rag, rag), rope, Mathf.RoundToInt(width / RagTie), RagSag * 1.3f, RagRope, RagShake * 0.35f, seed + i);
            }
        }

        private const float UpperFlagGap = 1.5f, BalconyRagGap = 5f, WallRagEvery = 28f;
        private const int UpperSeed = 500;

        /// <summary>Una hilera de trapos atados a una baranda, a la distancia <paramref name="away"/> del primer escalón y a la altura <paramref name="height0"/>.</summary>
        private void HangRow(ClothSheet sheet, StandPlane plane, Vector3 away, float height0, float length, float gap, int seed)
        {
            CrowdTuning t = Fans;
            gap *= _look.Derby ? DerbyParty.RagGap : 1f;
            float u = -length * 0.5f + gap;
            Vector4 rope = StandBanners.Uv(BannerPiece.Plain);
            int first = (int)(FanShapes.Mix(seed) % StandBanners.Rags); // cada tribuna empieza por otro trapo y no se repiten hasta que pasaron todos
            for (int i = 0; u < length * 0.5f; i++)
            {
                // Uno al lado del otro, largos y cortos mezclados, cada cual a su altura y atado como se pudo.
                uint h = FanShapes.Mix(seed++ ^ unchecked((int)RagSalt));
                int turn = i / 2 + first, rag = (i & 1) == 0 ? turn % StandBanners.LongRags : StandBanners.LongRags + turn % StandBanners.ShortRags;
                float height = t.RagOnRail * (0.8f + (h & 255) / 255f * 0.35f), width = height * StandBanners.Aspect(BannerPiece.Rag, rag);
                if (u + width > length * 0.5f - gap * 0.5f)
                {
                    break;
                }

                Vector3 corner = plane.Origin + plane.Side * u + away, right = (plane.Side + Vector3.up * ((((h >> 8) & 255) / 255f - 0.5f) * RagTilt / width)).normalized;
                corner.y = height0;
                sheet.Tied(corner, right, Vector3.down, width, height, StandBanners.Uv(BannerPiece.Rag, rag), rope, Mathf.Max(2, Mathf.RoundToInt(width / RagTie)), RagSag, RagRope, RagShake * 0.5f, seed);
                u += width + gap * (0.4f + ((h >> 16) & 255) / 255f * 1.2f);
            }
        }

        /// <summary>Sigue el partido: al empezar cada tiempo la popular despliega el telón.</summary>
        /// <param name="current">Estado del partido.</param>
        private void WatchMatch(MatchSnapshot current)
        {
            _inPlay = current.Phase == MatchPhase.Playing;
            if (current.Half != _halfSeen)
            {
                _halfSeen = current.Half;
                _tifo = 0f;
                _tifoStay = 0f;
                _tifoOut = true;
                ShowerPapers();
            }
        }

        /// <summary>Viento de las telas y recorrido del telón. No reserva memoria.</summary>
        private void UpdateCloths(float deltaTime, float loud, bool playing)
        {
            if (_banners == null)
            {
                return;
            }

            _banners.Tick();
            CrowdTuning t = Fans;
            _wind += deltaTime * Mathf.Lerp(t.WindCalm, t.WindLoud, loud);
            if (_tifoOut)
            {
                _tifo = Mathf.MoveTowards(_tifo, 1f, deltaTime / t.TifoUnfold);
                _tifoStay += playing ? deltaTime : 0f;
                _tifoOut = _tifoStay < t.TifoStay;
            }
            else
            {
                _tifo = Mathf.MoveTowards(_tifo, 2f, deltaTime / t.TifoFold);
            }
        }

        private void FreeCloths()
        {
            _banners?.Destroy();
            _banners = null;
        }
    }
}
