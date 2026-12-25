using UnityEngine;

namespace Football.Game
{
    /// <summary>
    /// Lo que hace un director técnico mientras está parado: cruza los brazos, piensa con la mano en el mentón, se lleva las manos a la cintura o a los bolsillos, se acomoda la
    /// ropa, mira el reloj, da una indicación o aplaude. Pasa de un gesto a otro sin saltos, respira y cambia el peso de pierna. Solo calcula la pose
    /// (<see cref="Current"/>); la usan la creación del DT y los DT del costado de la cancha. No reserva memoria.
    /// </summary>
    public sealed class CoachActing
    {
        private enum Gesture
        {
            Relaxed,
            Crossed,
            Thinking,
            OnHips,
            Pockets,
            FixClothes,
            Watch,
            Instruct,
            Clap
        }

        private const int Gestures = (int)Gesture.Clap + 1;
        private const float BlendSeconds = 0.85f, HoldMin = 2.6f, HoldSpan = 3.2f, ShortHold = 1.7f, LongestStep = 0.1f;
        private const float BreathRate = 1.55f, BreathTrunk = 0.7f, BreathHands = 0.004f, BreathHips = 0.0022f, DriftRate = 0.47f, DriftHead = 5f, DriftNod = 1.8f, DriftHips = 0.007f;
        private const float ClearChest = 0.07f, FoldArms = 0.075f, ClapRate = 2.3f, ClapOpen = 0.12f, InstructRate = 1.1f, InstructReach = 0.07f, FixRate = 1.3f, FixPull = 0.018f, HashUnit = 1f / 4294967296f;

        private readonly int _seed;
        private FigurePose _from, _to;
        private Gesture _gesture = Gesture.Relaxed;
        private float _clock, _blend = 1f, _hold, _side = 1f;
        private int _count;

        /// <summary>Pose de este cuadro.</summary>
        public FigurePose Current { get; private set; }

        /// <summary>Crea la actuación.</summary>
        /// <param name="seed">Número propio: cada DT hace sus gestos en otro orden y a su tiempo.</param>
        public CoachActing(int seed)
        {
            _seed = seed;
            _clock = Chance(0) * 7f;
            _hold = HoldMin * Chance(1);
            _from = _to = Current = Pose(Gesture.Relaxed, _side);
        }

        private float Chance(int salt) => FanShapes.Mix(_seed * 7919 + salt * 104729) * HashUnit;

        /// <summary>Se acomoda la ropa ya mismo (recién se cambió).</summary>
        public void FixClothes() => Begin(Gesture.FixClothes, ShortHold);

        private void Begin(Gesture next, float hold)
        {
            _from = Current;
            _gesture = next;
            _side = -_side;
            _to = Pose(next, _side);
            _blend = 0f;
            _hold = hold;
        }

        /// <summary>Avanza un cuadro.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void Update(float deltaTime)
        {
            float dt = Mathf.Min(deltaTime, LongestStep);
            _clock += dt;
            _blend = Mathf.Min(1f, _blend + dt / BlendSeconds);
            _hold -= _blend >= 1f ? dt : 0f;
            if (_hold <= 0f)
            {
                _count++;
                // Nunca repite el gesto anterior: salta entre uno y todos menos uno.
                var next = (Gesture)(((int)_gesture + 1 + (int)(Chance(_count * 2) * (Gestures - 1))) % Gestures);
                bool brief = next == Gesture.FixClothes || next == Gesture.Watch || next == Gesture.Clap;
                Begin(next, brief ? ShortHold : HoldMin + HoldSpan * Chance(_count * 2 + 1));
            }

            float t = Mathf.SmoothStep(0f, 1f, _blend), way = Mathf.Sin(_blend * Mathf.PI) * ClearChest;
            FigurePose p = FigurePose.Lerp(_from, Alive(_to), t);
            p.HandL += new Vector3(-way * 0.5f, 0f, way); // a mitad de camino las manos pasan por delante del cuerpo, no a través
            p.HandR += new Vector3(way * 0.5f, 0f, way);
            float breath = Mathf.Sin(_clock * BreathRate), drift = Mathf.Sin(_clock * DriftRate), slow = Mathf.Sin(_clock * DriftRate * 0.61f + 1.3f);
            p.Trunk.x -= breath * BreathTrunk;
            p.Hips += new Vector3(slow * DriftHips, breath * BreathHips, 0f);
            p.HandL.y += breath * BreathHands;
            p.HandR.y += breath * BreathHands;
            p.Head.y += drift * DriftHead;
            p.Head.x += slow * DriftNod;
            Current = p;
        }

        /// <summary>Movimiento propio de los gestos que no son quietos.</summary>
        private FigurePose Alive(FigurePose p)
        {
            switch (_gesture)
            {
                case Gesture.Clap:
                    float open = ClapOpen * (0.5f - 0.5f * Mathf.Cos(_clock * ClapRate * Mathf.PI * 2f));
                    p.HandL.x -= open;
                    p.HandR.x += open;
                    break;
                case Gesture.Instruct:
                    float beat = Mathf.Sin(_clock * InstructRate * Mathf.PI * 2f);
                    p.HandR += new Vector3(beat * InstructReach * 0.5f, beat * InstructReach, 0f);
                    p.Trunk.y += beat * 1.5f;
                    break;
                case Gesture.FixClothes:
                    float pull = Mathf.Sin(_clock * FixRate * Mathf.PI * 2f) * FixPull;
                    p.HandL.y += pull;
                    p.HandR.y += pull;
                    break;
            }

            return p;
        }

        private static FigurePose Pose(Gesture gesture, float side)
        {
            FigurePose p;
            switch (gesture)
            {
                case Gesture.Crossed:
                    p = FanPoses.Crossed(side);
                    p.HandL += new Vector3(-FoldArms, 0f, 0.02f); // con mangas de abrigo las manos quedan sobre los brazos, no por afuera
                    p.HandR += new Vector3(FoldArms, 0f, 0.02f);
                    return p;
                case Gesture.Thinking:
                    p = FanPoses.Thinking();
                    p.HandL += new Vector3(-FoldArms * 0.5f, 0f, 0.02f);
                    return p;
                case Gesture.Pockets:
                    return FanPoses.Pockets(side);
                case Gesture.Clap:
                    p = FanPoses.Clapping(0f);
                    p.HandL.y -= 0.07f;
                    p.HandR.y -= 0.07f;
                    return p;
                case Gesture.OnHips:
                    p = FanPoses.Standing(side);
                    p.HandL = new Vector3(-0.2f, 1.045f, 0.035f);
                    p.HandR = new Vector3(0.2f, 1.045f, 0.035f);
                    p.ElbowL = new Vector3(-1f, 0f, -0.55f);
                    p.ElbowR = new Vector3(1f, 0f, -0.55f);
                    p.WristL = new Vector3(0f, 0f, 38f);
                    p.WristR = new Vector3(0f, 0f, -38f);
                    p.Trunk.x = -1f;
                    return p;
                case Gesture.FixClothes:
                    p = FanPoses.Standing(side);
                    p.HandL = new Vector3(-0.095f, 1.17f, 0.2f);
                    p.HandR = new Vector3(0.095f, 1.17f, 0.2f);
                    p.ElbowL = new Vector3(-1f, -0.7f, -0.2f);
                    p.ElbowR = new Vector3(1f, -0.7f, -0.2f);
                    p.Head.x = 9f;
                    return p;
                case Gesture.Watch:
                    p = FanPoses.Standing(side);
                    p.HandL = new Vector3(0.02f, 1.2f, 0.27f);
                    p.HandR = new Vector3(0.13f, 1.17f, 0.2f);
                    p.ElbowL = new Vector3(-1f, -0.5f, 0f);
                    p.ElbowR = new Vector3(1f, -0.8f, -0.1f);
                    p.Head = new Vector3(20f, -7f, 0f);
                    p.Trunk.x = 5f;
                    return p;
                case Gesture.Instruct:
                    p = FanPoses.Standing(-1f);
                    p.HandR = new Vector3(0.34f, 1.32f, 0.42f);
                    p.ElbowR = new Vector3(0.8f, -1f, -0.1f);
                    p.WristR = new Vector3(-35f, 0f, 0f);
                    p.HandL = new Vector3(-0.2f, 1.045f, 0.035f);
                    p.ElbowL = new Vector3(-1f, 0f, -0.55f);
                    p.WristL = new Vector3(0f, 0f, 38f);
                    p.Trunk = new Vector3(5f, -5f, 2f);
                    p.Head = new Vector3(0f, 8f, 0f);
                    return p;
                default:
                    return FanPoses.Standing(side);
            }
        }
    }
}
