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
        private const float FlagHand = 1.45f, FlagOut = 0.18f, RagRailGap = 0.05f, RagWallGap = 0.12f, RagWallLift = 0.62f, RagWallShare = 0.36f, RagShake = 0.22f;
        private const uint RagSalt = 0x165667B1u, FlagSalt = 0xD3A2646Cu;

        private StandBanners _banners;
        private float _wind, _tifo, _tifoStay;
        private bool _tifoOut, _inPlay;
        private int _halfSeen;

        /// <summary>Cuelga las telas de las tres tribunas que se ven durante el partido.</summary>
        /// <returns>Verdadero si se colgaron; si el dispositivo no puede dibujarlas quedan las tablas de siempre.</returns>
        private bool HangCloths(float halfL, float halfW, int steps, KitColors first, KitColors second)
        {
            if (!StandBanners.Available)
            {
                return false;
            }

            var phrases = new string[StandDecor.PhraseCount];
            for (int i = 0; i < phrases.Length; i++)
            {
                phrases[i] = Locale.Get("crowd.banner." + i);
            }

            _banners = new StandBanners(first, second, ClubWords.Tifo(_hostClub, _hostName), ClubWords.Flag(_hostClub, _hostName), Locale.Get("crowd.idol"), phrases);
            float endLen = 2f * halfW + CrowdEndExtra, lateralLen = 2f * halfL + CrowdLateralExtra;
            Dress(CrowdEnd.Left, halfL, halfW, steps, endLen, 0, true);
            Dress(CrowdEnd.Right, halfL, halfW, steps, endLen, 2, false);
            Dress(CrowdEnd.Lateral, halfL, halfW, steps, lateralLen, 1, false);
            _tifo = 0f;
            _tifoOut = true;
            return true;
        }

        private void Dress(CrowdEnd stand, float halfL, float halfW, int steps, float length, int index, bool popular)
        {
            CrowdTuning t = Fans;
            StandPlane plane = PlaneOf(stand, halfL, halfW);
            float slope = steps * Mathf.Sqrt(StepDepth * StepDepth + StepRise * StepRise);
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

            PlaceFlags(sheet, plane, stand == CrowdEnd.Lateral ? Vector3.right : Vector3.forward, steps, length, popular ? t.FlagSpacing.x : stand == CrowdEnd.Lateral ? t.FlagSpacing.y : t.FlagSpacing.z, seed, covered);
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

            float aspect = StandBanners.Aspect(BannerPiece.Rag), railZ = RailOffset - StepOffset(0) - RagRailGap, wallZ = steps * StepDepth - StepDepth * 0.5f - RagWallGap;
            int count = Mathf.Max(1, Mathf.FloorToInt(length / t.RagSpacing));
            for (int i = 0; i < count; i++)
            {
                uint h = FanShapes.Mix(seed++ ^ unchecked((int)RagSalt));
                float height = t.RagOnRail * (0.85f + (h & 255) / 255f * 0.2f), width = height * aspect * (0.8f + ((h >> 8) & 255) / 255f * 0.2f), u = (i + 0.5f - count * 0.5f) * length / count + (((h >> 16) & 255) / 255f - 0.5f) * 1.6f;
                Vector3 corner = plane.Origin + plane.Side * (u - width * 0.5f) + back * railZ;
                corner.y = RailHeight - 0.02f;
                sheet.Hang(corner, plane.Side, Vector3.down, width, height, StandBanners.Uv(BannerPiece.Rag, (int)(h >> 24) % StandBanners.Rags), 0f, RagShake * 0.3f, 2.6f, 0.3f, 10, 2, false);
            }

            count = Mathf.Max(1, Mathf.RoundToInt(length / 28f));
            float tall = Mathf.Min(t.RagOnWall, length * RagWallShare / aspect);
            for (int i = 0; i < count; i++)
            {
                float width = tall * aspect;
                Vector3 corner = plane.Origin + plane.Side * ((i + 0.5f - count * 0.5f) * length / count - width * 0.5f) + back * wallZ;
                corner.y = StepTop(steps - 1) + RagWallLift + tall;
                sheet.Hang(corner, plane.Side, Vector3.down, width, tall, StandBanners.Uv(BannerPiece.Rag, (i * 3 + seed) % StandBanners.Rags), 0f, RagShake * 0.35f, 2.2f, 0.3f, 12, 2, false);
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
