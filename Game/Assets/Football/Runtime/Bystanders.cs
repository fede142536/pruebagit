using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// La gente que rodea la cancha sin jugar: los suplentes de los dos bancos (con la camiseta, una pechera o el buzo del club) y los fotógrafos detrás de los arcos.
    /// Tienen el mismo cuerpo que los jugadores y se posan una sola vez (<see cref="FigureBaker"/>); con un gol, el banco que lo hizo se para a festejarlo.
    /// </summary>
    public sealed class Bystanders
    {
        /// <summary>Suplentes por banco.</summary>
        public const int PerBench = 5;

        private const int PerEnd = 3, NearBody = 0;
        private const float SeatPitch = 1.2f, StandUp = 0.75f, HopHeight = 0.16f, HopRate = 2.3f, VestShare = 0.62f, SeatForward = 0.13f;
        private static readonly Color Bib = new Color(0.86f, 0.33f, 0.08f), OtherBib = new Color(0.55f, 0.86f, 0.12f), Press = new Color(0.93f, 0.55f, 0.06f), Dark = new Color(0.09f, 0.09f, 0.11f), Lens = new Color(0.83f, 0.82f, 0.78f), Denim = new Color(0.16f, 0.2f, 0.3f);
        private static readonly int[] Hair = { 0, 1, 7, 5, 9, 4, 3, 1, 0, 8 };

        private readonly GameObject[] _seated = new GameObject[2];
        private readonly Transform[] _party = new Transform[4];
        private readonly BenchHuddle[] _huddle = new BenchHuddle[2];
        private float _partyTime, _clock;
        private int _partyTeam = -1;

        /// <summary>El abrazo de un banco con su DT (null si en esta calidad no hay).</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <returns>El grupo.</returns>
        public BenchHuddle Huddle(int team) => _huddle[team];

        /// <summary>Sienta a los suplentes de un equipo.</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <param name="parent">Grupo de los bancos.</param>
        /// <param name="meshes">Lista donde se anotan las mallas para liberarlas.</param>
        /// <param name="seat">Centro del borde de adelante del asiento, a la altura del césped.</param>
        /// <param name="kit">Equipación de los jugadores de campo.</param>
        /// <param name="live">Festejan con movimiento propio, abrazados con el DT (<see cref="BenchHuddle"/>); si no, saltan en dos grupos quietos.</param>
        public void Seat(int team, Transform parent, List<Mesh> meshes, Vector3 seat, KitColors kit, bool live)
        {
            var bodies = new SkinnedBodyGeometry[PerBench];
            var baker = new FigureBaker();
            for (int i = 0; i < PerBench; i++)
            {
                bodies[i] = SkinnedBodyGeometry.Build(Substitute(kit, team, i), SkinnedBodyGeometry.FarLod);
                float open = 0.03f + 0.02f * (i % 3);
                FigurePose pose = i % PerBench == 1 ? FanPoses.Seated(0.95f, open) : i % PerBench == 3 ? FanPoses.SeatedCrossed(open) : FanPoses.Seated(0.12f + 0.16f * (i % 3), open);
                baker.Add(bodies[i], pose, seat + Along(i, team) + Vector3.forward * SeatForward, (i * 7 + team * 3) % 5 * 6f - 12f, 1f);
            }

            _seated[team] = baker.Attach("Suplentes", parent, meshes, true).gameObject;
            if (live)
            {
                _huddle[team] = new BenchHuddle(parent, meshes, bodies, seat);
                return;
            }

            for (int half = 0; half < 2; half++)
            {
                for (int i = half; i < PerBench; i += 2)
                {
                    FigurePose pose = i % 3 == 0 ? FanPoses.ArmsUp(0.44f, 1.95f, 0.05f) : i % 3 == 1 ? FanPoses.ArmsUp(0.27f, 1.86f, 0.22f) : FanPoses.Chant(1f, 0f);
                    baker.Add(bodies[i], pose, seat + Along(i, team) + Vector3.forward * (StandUp + 0.2f * half), (i * 11 + team) % 5 * 14f - 28f, 1f);
                }

                Transform party = baker.Attach("SuplentesFestejo", parent, meshes, true).transform;
                party.gameObject.SetActive(false);
                _party[team * 2 + half] = party;
            }
        }

        private static Vector3 Along(int i, int team) => Vector3.right * ((i - (PerBench - 1) * 0.5f) * SeatPitch + ((i * 5 + team * 3) % 4 - 1.5f) * 0.05f);

        private static BodySpec Substitute(KitColors kit, int team, int i)
        {
            Color shorts = kit.Shorts;
            var spec = new BodySpec
            {
                Shirt = kit.Shirt, Secondary = kit.Secondary, Pattern = (int)kit.Pattern, Shorts = shorts, Socks = kit.Socks, Skin = MatchView.SkinTones[(i * 3 + team * 2 + 1) % 4], Hair = MatchView.HairColors[(i * 2 + team) % 3],
                HairStyle = Hair[(i + team * PerBench) % Hair.Length], FacialHair = (i + team) % 3, FaceVariant = i * 7 + team * 3 + 1, Boots = MatchView.BootColors[(i * 5 + team) % MatchView.BootColors.Length], Crest = i % 3 == 1 ? 0 : kit.Crest // la pechera tapa el escudo
            };
            if (i % 3 == 1)
            {
                // Pechera por encima de la camiseta: las mangas quedan del color del equipo.
                spec.Shirt = Mathf.Abs(kit.Shirt.r - Bib.r) + Mathf.Abs(kit.Shirt.g - Bib.g) < 0.5f ? OtherBib : Bib;
                spec.Secondary = kit.Shirt;
                spec.Pattern = (int)KitPattern.Sleeves;
            }
            else if (i % 3 == 2)
            {
                // Con el buzo y el pantalón largo del club.
                spec.Pattern = (int)KitPattern.Solid;
                spec.LongSleeves = spec.Trousers = true;
                spec.Hood = i % 2 == 0;
            }

            return spec;
        }

        /// <summary>Pone a los fotógrafos detrás de un arco, rodilla en tierra y con el teleobjetivo hacia la jugada.</summary>
        /// <param name="end">Arco: −1 o 1.</param>
        /// <param name="x">Distancia al centro de la cancha a lo largo (m, positiva).</param>
        /// <param name="halfWidth">Medio ancho de la cancha (m).</param>
        /// <param name="parent">Dónde van.</param>
        /// <param name="meshes">Lista donde se anotan las mallas para liberarlas.</param>
        public static void Photographers(int end, float x, float halfWidth, Transform parent, List<Mesh> meshes)
        {
            var baker = new FigureBaker();
            for (int k = 0; k < PerEnd; k++)
            {
                var spec = new BodySpec
                {
                    Shirt = Press, Secondary = Dark, Pattern = (int)KitPattern.Sleeves, LongSleeves = true, Trousers = true, Shorts = k % 2 == 0 ? Denim : Dark, Socks = Dark, Skin = MatchView.SkinTones[(k + end + 1) % 3], Hair = MatchView.HairColors[k % 3],
                    HairStyle = k == 1 ? SkinnedBodyGeometry.LongStyle : k * 2, FacialHair = k == 0 ? 1 : 0, FaceVariant = 4 + k * 6 + end, Boots = Dark, Hat = k == 2 ? Headwear.Cap : Headwear.None, HatColor = Dark, Bulk = 0.06f * k, Belly = 0.03f * k
                };
                var feet = new Vector3(end * x, 0f, -halfWidth * (0.25f + 0.2f * k));
                // Miran a la zona del área: el rumbo sale de adónde está cada uno.
                float yaw = Mathf.Atan2(-end * x * VestShare, -feet.z) * Mathf.Rad2Deg;
                baker.Add(SkinnedBodyGeometry.Build(spec, NearBody), FanPoses.Photographer(), feet, yaw, 1f);
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 eye = baker.Point(BodyBone.Head, new Vector3(0.02f, 0.045f, 0.155f));
                baker.AddBox(eye, new Vector3(0.15f, 0.115f, 0.085f), turn, Dark, SkinnedBodyGeometry.BootId);
                baker.AddCylinder(eye + turn * new Vector3(0f, -0.005f, 0.04f), eye + turn * new Vector3(0f, -0.005f, 0.33f), 0.05f, 12, k == 1 ? Dark : Lens, Dark, SkinnedBodyGeometry.BootId);
                baker.AddCylinder(eye + turn * new Vector3(0f, -0.005f, 0.33f), eye + turn * new Vector3(0f, -0.005f, 0.41f), 0.062f, 12, Dark, Dark, SkinnedBodyGeometry.BootId);
            }

            baker.Attach("Fotografos", parent, meshes, true);
        }

        /// <summary>El banco de un equipo festeja un gol.</summary>
        /// <param name="team">Equipo (0 o 1).</param>
        /// <param name="seconds">Cuánto dura (s).</param>
        public void Cheer(int team, float seconds)
        {
            Sit();
            if (_seated[team] == null)
            {
                return;
            }

            _partyTeam = team;
            _partyTime = seconds;
            Show(team, true);
        }

        private void Sit()
        {
            if (_partyTeam >= 0)
            {
                Show(_partyTeam, false);
            }

            _partyTeam = -1;
        }

        private void Show(int team, bool party)
        {
            _seated[team].SetActive(!party);
            if (_huddle[team] != null)
            {
                _huddle[team].Show(party);
                return;
            }

            _party[team * 2].gameObject.SetActive(party);
            _party[team * 2 + 1].gameObject.SetActive(party);
        }

        /// <summary>Avanza el festejo del banco. No reserva memoria.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void Update(float deltaTime)
        {
            if (_partyTeam < 0)
            {
                return;
            }

            _clock += deltaTime;
            _partyTime -= deltaTime;
            if (_partyTime <= 0f)
            {
                Sit();
                return;
            }

            if (_huddle[_partyTeam] != null)
            {
                _huddle[_partyTeam].Update(deltaTime);
                return;
            }

            for (int half = 0; half < 2; half++)
            {
                float hop = Mathf.Abs(Mathf.Sin((_clock * HopRate + half * 0.37f) * Mathf.PI));
                _party[_partyTeam * 2 + half].localPosition = new Vector3(0f, hop * HopHeight, 0f);
            }
        }
    }
}
