using UnityEngine;
using UnityEngine.Rendering;

namespace Football.Game
{
    /// <summary>
    /// La hinchada dibujada con la foto de <see cref="CrowdAtlas"/>: miles de personas con el mismo cuerpo y la misma ropa que los jugadores. Cada una elige sola qué hace
    /// (mirar, sentarse, cantar, aplaudir, saltar, sufrir) según cómo va el partido en su tribuna y cuánto le cuesta sumarse; todo eso lo resuelve el shader. Si el
    /// dispositivo no puede sacar la foto quedan los muñecos de <see cref="FanShapes"/>.
    /// </summary>
    public sealed partial class MatchView
    {
        /// <summary>Qué clase de público va a cada tribuna. Todos son del local.</summary>
        private enum FanMix
        {
            /// <summary>Platea: hay gente sentada y más ropa de calle.</summary>
            Side,
            /// <summary>Platea y palcos: casi todos sentados.</summary>
            Seats,
            /// <summary>Popular: casi todos con la titular, de pie y cantando.</summary>
            Popular,
            /// <summary>Cabecera de enfrente: de pie, con más camisetas suplentes.</summary>
            End
        }

        private const int FanSections = 4;                       // tramos de cada tribuna: los que quedan fuera de cámara no se dibujan
        private const uint StyleSalt = 0x9E3779B9u, BodySalt = 0x85EBCA6Bu, PhaseSalt = 0xC2B2AE35u, PlaceSalt = 0x27D4EB2Fu;
        private const float ChildFrom = 0.02f, ChildTo = 0.3f, AdultFrom = 0.62f, HashUnit = 1f / 4294967296f;
        private static readonly int MoodId = Shader.PropertyToID("_FootballCrowdMood");
        private static readonly int[] StyleFirst = new int[5]; // primer lugar de cada clase de ropa en la foto (y, al final, el total)

        private CrowdAtlas _fans;
        private LiveFans _closeFans;
        private float _beat, _hush;

        private static CrowdTuning Fans => ViewTuning.Current.Crowd;

        private static float[] FanSpacing => Fans.Spacing;

        /// <summary>Filas de gente por escalón en las cabeceras.</summary>
        private int FilesPerStep => _fans != null ? Mathf.Max(1, Fans.EndFiles) : 1;

        /// <summary>Corrimiento de cada una de esas filas respecto del centro del escalón (m).</summary>
        private float FileOffset(int file) => (file - (FilesPerStep - 1) * 0.5f) * Fans.FileGap;

        /// <summary>Viste y retrata a la hinchada del local, si el dispositivo puede.</summary>
        private void DressFans(KitColors first, KitColors second)
        {
            if (!CrowdAtlas.Available)
            {
                return;
            }

            _fans = new CrowdAtlas(first, second, GraphicsQuality.Level);
            for (int style = 0, i = 0; style < StyleFirst.Length; style++)
            {
                while (i < _fans.Looks.Length && (int)_fans.Looks[i].Style < style)
                {
                    i++;
                }

                StyleFirst[style] = i;
            }

            int close = ByQuality(Fans.CloseFans);
            if (close > 0)
            {
                _closeFans = new LiveFans(_crowd, _meshes, _fans.Looks, close, FilesPerStep, SeatSpacing, Fans.FileGap, first.Shirt, first.Secondary);
            }
        }

        private const float CloseRows = 1.5f; // escalones en los que los reemplazan los de tres dimensiones

        /// <summary>Pone gente en tres dimensiones en la primera fila de la cabecera que muestra la cámara; con <paramref name="show"/> falso la guarda.</summary>
        private void ShowCloseFans(bool show, float along, float rows = CloseRows)
        {
            if (_closeFans == null)
            {
                return;
            }

            if (show)
            {
                _closeFans.Show(_partyEnd, _pitch.HalfLength + BoardDistance + StepOffset(0), StepTop(0), along, StepDepth * rows);
            }
            else
            {
                _closeFans.Hide();
            }
        }

        private static float Chance(int seed, uint salt) => FanShapes.Mix(seed ^ unchecked((int)salt)) * HashUnit;

        /// <summary>Anota un hincha en su tramo de la tribuna: elige quién es, qué estatura tiene, si se sienta y cuánto le cuesta cantar.</summary>
        private void PlaceFan(CrowdBlock block, float along, Vector3 feet, FanMix mix, int seed)
        {
            if (_europeanCrowd) mix = FanMix.Seats;
            CrowdTuning t = Fans;
            Vector3 shares = mix == FanMix.Popular ? t.Popular : mix == FanMix.End ? t.End : t.Side;
            float pick = Chance(seed, StyleSalt), body = Chance(seed, BodySalt), phase = Chance(seed, PhaseSalt), place = Chance(seed, PlaceSalt);
            int style = pick < shares.x ? (int)FanStyle.First : pick < shares.x + shares.y ? (int)FanStyle.Second : pick < shares.x + shares.y + shares.z ? (int)FanStyle.Coat : (int)FanStyle.Street;
            int from = StyleFirst[style], count = Mathf.Max(1, StyleFirst[style + 1] - from), look = from + Mathf.Min(count - 1, (int)(Mathf.Repeat(body * 7.13f, 1f) * count));
            bool child = Mathf.Repeat(phase * 11.7f, 1f) < t.ChildShare, seated = !child && (mix == FanMix.Seats || mix == FanMix.Side) && Mathf.Repeat(place * 5.3f, 1f) < (mix == FanMix.Seats ? t.BoxSeatedShare : t.SeatedShare);
            float tall = child ? Mathf.Lerp(ChildFrom, ChildTo, body) : Mathf.Lerp(AdultFrom, 1f, body), calm = Mathf.Repeat(phase * 3.7f, 1f) * (mix == FanMix.Popular ? t.PopularReserve : 1f);
            float tone = 1f - t.ToneSpread * Mathf.Repeat(place * 13.1f, 1f), warm = (Mathf.Repeat(body * 17.9f, 1f) - 0.5f) * 0.05f;
            feet += new Vector3((place - 0.5f) * 2f * t.Scatter, 0f, (Mathf.Repeat(place * 29f, 1f) - 0.5f) * 2f * t.Scatter);
            int section = Mathf.Clamp((int)(along * FanSections), 0, FanSections - 1);
            FanSheet sheet = block.Sheets[section] ?? (block.Sheets[section] = new FanSheet());
            sheet.Add(feet, look, Mathf.Repeat(body * 31f, 1f) < 0.5f, tall, seated, calm, phase, new Color(tone * (1f + warm), tone, tone * (1f - warm), 1f));
            _crowdFans++;
        }

        private void FinishFans(CrowdBlock block, Transform parent)
        {
            foreach (FanSheet sheet in block.Sheets)
            {
                if (sheet == null || sheet.Count == 0)
                {
                    continue;
                }

                Mesh mesh = sheet.Build();
                _meshes.Add(mesh);
                _crowdTriangles += sheet.Count * 2;
                var go = new GameObject("Hinchas");
                go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = _fans.Material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
        }

        /// <summary>Marca el compás de los cantos, cuánto silencio hay (gol en contra) y el viento de las telas. No reserva memoria.</summary>
        private void UpdateFans(float deltaTime)
        {
            if (_fans == null && _banners == null)
            {
                return;
            }

            _fans?.Tick();
            CrowdTuning t = Fans;
            float loud = Mathf.Max(_agitation[0], Mathf.Max(_agitation[1], _agitation[2]));
            _beat += deltaTime * Mathf.Lerp(t.BeatCalm, t.BeatLoud, loud);
            bool mute = _hushTimer > 0f;
            _hush = Mathf.MoveTowards(_hush, mute ? 1f : 0f, (mute ? t.HushRate : t.HushRecovery) * deltaTime);
            UpdateCloths(deltaTime, Mathf.Max(loud, _cheerTimer > 0f ? _cheerLevel : 0f), _inPlay);
            Shader.SetGlobalVector(MoodId, new Vector4(_hush, _beat, _wind, _tifo));
        }

        private void FreeFans()
        {
            _closeFans?.Hide();
            _closeFans = null;
            _fans?.Destroy();
            _fans = null;
            FreeCloths();
        }
    }
}
