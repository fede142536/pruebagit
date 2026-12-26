using System.Collections.Generic;
using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// El banco cuando su equipo hace un gol: un suplente se abraza de frente con el DT, otro se les tira encima, dos saltan abrazados y uno grita con los puños en alto.
    /// Los suplentes son de esta clase; el DT es el del costado de la cancha (<see cref="MatchOfficials"/>), que viene corriendo y toma el lugar que se le indica acá.
    /// Mientras no hay gol está apagado y no cuesta nada.
    /// </summary>
    public sealed class BenchHuddle
    {
        private enum Part
        {
            WithCoach,
            OnTop,
            PairLeft,
            PairRight,
            Alone
        }

        private const float Ahead = 1.75f, HopRate = 1.9f, HugHop = 0.07f, JumpHop = 0.17f, PairGap = 0.25f, TurnSway = 7f;
        private static readonly Vector3[] Spots =
        {
            new Vector3(FanPoses.HugGap * 0.5f, 0f, 0f), new Vector3(0.02f, 0f, -0.42f), new Vector3(0.86f - PairGap, 0f, -0.3f), new Vector3(0.86f + PairGap, 0f, -0.3f), new Vector3(-0.84f, 0f, -0.25f)
        };
        private static readonly float[] Yaws = { -90f, 0f, -12f, -12f, 24f };

        private readonly GameObject _group;
        private readonly LiveFigure[] _figures;
        private readonly FootShade[] _shades;
        private float _clock;

        /// <summary>Centro del grupo, a la altura del piso.</summary>
        public Vector3 Centre { get; }

        /// <summary>Dónde se para el DT.</summary>
        public Vector3 CoachSpot => Centre + new Vector3(-FanPoses.HugGap * 0.5f, CoachHop, 0f);

        /// <summary>Hacia dónde mira el DT, en grados desde +X hacia +Z.</summary>
        public float CoachHeading => TurnSway * Mathf.Sin(_clock * 1.7f);

        /// <summary>Pose del DT en el abrazo.</summary>
        public FigurePose CoachPose { get; private set; }

        private float CoachHop => HugHop * FanPoses.Hop(_clock * HopRate);

        /// <summary>Viste a los suplentes; quedan apagados hasta <see cref="Show"/>.</summary>
        /// <param name="parent">Grupo de los bancos.</param>
        /// <param name="meshes">Lista donde se anotan las mallas para liberarlas.</param>
        /// <param name="bodies">Los suplentes, ya vestidos.</param>
        /// <param name="seat">Centro del borde de adelante del asiento, a la altura del césped.</param>
        public BenchHuddle(Transform parent, List<Mesh> meshes, SkinnedBodyGeometry[] bodies, Vector3 seat)
        {
            Centre = seat + Vector3.forward * Ahead;
            _group = new GameObject("BancoAbrazado");
            _group.transform.SetParent(parent, false);
            _group.transform.localPosition = Centre;
            _figures = new LiveFigure[Mathf.Min(bodies.Length, Spots.Length)];
            _shades = new FootShade[_figures.Length];
            for (int i = 0; i < _figures.Length; i++)
            {
                Mesh mesh = PlayerModel.BuildMesh(bodies[i], out Material[] materials);
                meshes.Add(mesh);
                _figures[i] = new LiveFigure(_group.transform, "Suplente", mesh, materials);
                _shades[i] = new FootShade(_figures[i].Root, _figures[i].Bones);
            }

            _group.SetActive(false);
            CoachPose = FanPoses.Hugging(0f);
        }

        /// <summary>Muestra o guarda el abrazo.</summary>
        /// <param name="on">Verdadero para mostrarlo.</param>
        public void Show(bool on) => _group.SetActive(on);

        /// <summary>El DT ya está en pose: él y el suplente se cierran en el abrazo y el que se les tira encima se agarra de los dos. No reserva memoria.</summary>
        /// <param name="coach">El DT.</param>
        /// <param name="weight">Cuánto está abrazado (0 a 1).</param>
        public void Close(PlayerModel coach, float weight)
        {
            if (_figures.Length > (int)Part.WithCoach)
            {
                coach.Embrace(_figures[(int)Part.WithCoach], weight);
            }

            if (_figures.Length > (int)Part.OnTop)
            {
                LiveFigure top = _figures[(int)Part.OnTop];
                HugArms.Hold(top.Bones, 0, coach.Bones, false, weight);
                HugArms.Hold(top.Bones, 1, _figures[(int)Part.WithCoach].Bones, false, 1f);
                top.SettleArms();
            }
        }

        /// <summary>Lo mueve un cuadro. No reserva memoria.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void Update(float deltaTime)
        {
            _clock += deltaTime;
            float squeeze = FanPoses.Wave(_clock * 0.8f);
            FigurePose coach = FanPoses.Hugging(squeeze);
            FanPoses.Land(ref coach, CoachHop);
            CoachPose = coach;
            for (int i = 0; i < _figures.Length; i++)
            {
                var part = (Part)i;
                float beat = _clock * HopRate + (part == Part.Alone ? 0.4f : part == Part.PairLeft || part == Part.PairRight ? 0.22f : 0f), hop = JumpHop * FanPoses.Hop(beat), yaw = Yaws[i];
                FigurePose pose;
                switch (part)
                {
                    case Part.WithCoach:
                        hop = CoachHop;
                        pose = FanPoses.Hugging(1f - squeeze);
                        yaw -= CoachHeading;
                        break;
                    case Part.OnTop:
                        hop = CoachHop * 1.6f;
                        pose = FanPoses.PilingOn(squeeze);
                        break;
                    case Part.PairLeft:
                        pose = FanPoses.Embraced(1f, FanPoses.Wave(beat * 0.5f));
                        break;
                    case Part.PairRight:
                        pose = FanPoses.Embraced(-1f, FanPoses.Wave(beat * 0.5f));
                        break;
                    default:
                        pose = FigurePose.Lerp(FanPoses.ArmsUp(0.28f, 1.82f, 0.26f), FanPoses.ArmsUp(0.44f, 1.98f, 0.02f), FanPoses.Wave(beat * 0.5f));
                        break;
                }

                FanPoses.Land(ref pose, hop);
                _figures[i].Show(pose);
                _figures[i].Root.localPosition = Spots[i] + Vector3.up * hop;
                _figures[i].Root.localRotation = Quaternion.Euler(0f, yaw, 0f);
                _shades[i].Follow(Materials.PlanarShadowsEnabled, hop);
            }

            if (_figures.Length > (int)Part.PairRight)
            {
                LiveFigure left = _figures[(int)Part.PairLeft], right = _figures[(int)Part.PairRight];
                HugArms.Hold(left.Bones, 1, right.Bones, false, 1f);
                HugArms.Hold(right.Bones, 0, left.Bones, true, 1f);
                left.SettleArms();
                right.SettleArms();
            }
        }
    }
}
