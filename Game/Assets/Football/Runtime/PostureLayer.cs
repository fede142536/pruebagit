using UnityEngine;

namespace Football.Game
{
    /// <summary>Lo que hace con las manos un jugador que está esperando o quiere decir algo.</summary>
    public enum Posture
    {
        /// <summary>Nada en particular.</summary>
        None,
        /// <summary>Las manos en la cintura.</summary>
        HandsOnHips,
        /// <summary>Agachado con las manos en las rodillas, recuperando el aire.</summary>
        HandsOnKnees,
        /// <summary>Levanta un brazo para pedir la pelota.</summary>
        AskForBall,
        /// <summary>Señala con el brazo estirado (acomoda a un compañero).</summary>
        Point,
        /// <summary>Aplaude para alentar.</summary>
        Clap
    }

    /// <summary>
    /// Los gestos chicos del que está esperando: manos en la cintura, en las rodillas, un brazo en alto, señalar, aplaudir. Se ponen sobre la animación con cinemática inversa,
    /// entran y salen de a poco y no tocan las piernas (salvo para agacharse). Sin asignaciones por fotograma.
    /// </summary>
    public sealed class PostureLayer
    {
        private const float KneesHips = 0.36f, KneesSpine = 0.34f, KneesChest = 0.3f; // cómo se reparte la espalda agachada
        private static readonly Vector3 HipSpot = new Vector3(0.205f, 0.055f, -0.01f), HipHand = new Vector3(-0.5f, -0.42f, 0.76f), HipElbow = new Vector3(1f, -0.1f, -0.75f);
        private static readonly Vector3 KneeSpot = new Vector3(0.03f, 0.07f, 0.055f), KneeElbow = new Vector3(1f, 0f, -0.35f);
        private static readonly Vector3 AskSpot = new Vector3(0.13f, 0.5f, 0.12f), AskElbow = new Vector3(1f, -0.2f, 0.3f);
        private static readonly Vector3 PointSpot = new Vector3(0.12f, 0.05f, 0.52f), PointElbow = new Vector3(0.8f, -1f, 0f);
        private static readonly Vector3 ClapSpot = new Vector3(0.05f, -0.2f, 0.36f), ClapElbow = new Vector3(1f, -0.8f, -0.1f), ClapHand = new Vector3(-0.15f, 0.45f, 0.9f);
        private const float AskWave = 0.05f, AskWaves = 1.9f, ClapOpen = 0.13f, Claps = 2.6f, TwoPi = Mathf.PI * 2f;

        private readonly Transform _root, _pelvis, _spine, _chest;
        private readonly Transform[] _shoulder = new Transform[2], _elbow = new Transform[2], _wrist = new Transform[2], _hip = new Transform[2], _knee = new Transform[2], _ankle = new Transform[2];
        private readonly Vector3[] _handRest = new Vector3[2];
        private readonly LivingTuning _tuning = ViewTuning.Current.Living;
        private readonly int _favourite;
        private Posture _shown;
        private const float TurnShare = 0.4f; // parte del gesto que tarda en darse vuelta
        private float _weight, _rate, _clock;

        /// <summary>Crea la capa de un jugador.</summary>
        /// <param name="root">Raíz del jugador (mira hacia donde mira el cuerpo).</param>
        /// <param name="bones">Los 20 huesos (<see cref="BodyBone"/>), todavía en reposo.</param>
        /// <param name="personality">Número que identifica al jugador: decide con qué brazo llama o señala.</param>
        public PostureLayer(Transform root, Transform[] bones, int personality)
        {
            _root = root;
            _pelvis = bones[(int)BodyBone.Pelvis];
            _spine = bones[(int)BodyBone.Spine];
            _chest = bones[(int)BodyBone.Chest];
            for (int side = 0; side < 2; side++)
            {
                int arm = (int)(side == 0 ? BodyBone.ShoulderL : BodyBone.ShoulderR), leg = (int)(side == 0 ? BodyBone.HipL : BodyBone.HipR);
                _shoulder[side] = bones[arm];
                _elbow[side] = bones[arm + 1];
                _wrist[side] = bones[arm + 2];
                _hip[side] = bones[leg];
                _knee[side] = bones[leg + 1];
                _ankle[side] = bones[leg + 2];
                _handRest[side] = (SkinnedBodyGeometry.BindPositions[arm + 2] - SkinnedBodyGeometry.BindPositions[arm + 1]).normalized;
            }

            _favourite = LivingPose.PhaseOf(personality + 2) < 0.5f ? 0 : 1;
            _clock = LivingPose.PhaseOf(personality);
        }

        /// <summary>Cuánto se ve el gesto en este momento (0 a 1).</summary>
        public float Weight => Mathf.SmoothStep(0f, 1f, _weight);

        /// <summary>Pone el gesto sobre la pose de este fotograma. Se llama al final, con el cuerpo ya inclinado.</summary>
        /// <param name="posture">Qué gesto hace.</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        public void Apply(Posture posture, float deltaTime)
        {
            _clock += deltaTime;
            bool leaving = posture != _shown;
            // El brazo arranca y frena de a poco también si cambia de idea a mitad de camino.
            float full = 1f / _tuning.PostureBlend;
            _rate = Mathf.MoveTowards(_rate, leaving || _shown == Posture.None ? -full : full, deltaTime * full / (_tuning.PostureBlend * TurnShare));
            _weight += _rate * deltaTime;
            if (_weight <= 0f || _weight >= 1f)
            {
                _weight = Mathf.Clamp01(_weight);
                _rate = 0f;
            }

            if (leaving && _weight <= 0f)
            {
                _shown = posture; // primero baja los brazos y después hace el otro gesto
            }

            if (_weight <= 0f || _shown == Posture.None)
            {
                return;
            }

            float weight = Weight;
            switch (_shown)
            {
                case Posture.HandsOnHips:
                    for (int side = 0; side < 2; side++)
                    {
                        Place(side, _pelvis.position + _pelvis.rotation * Mirror(HipSpot, side), _pelvis.rotation * Mirror(HipElbow, side), weight);
                        AimHand(side, _pelvis.rotation * Mirror(HipHand, side), weight);
                    }

                    break;
                case Posture.HandsOnKnees:
                    BendOver(weight);
                    for (int side = 0; side < 2; side++)
                    {
                        Place(side, _knee[side].position + _root.rotation * Mirror(KneeSpot, side), _root.rotation * Mirror(KneeElbow, side), weight);
                    }

                    break;
                case Posture.AskForBall:
                {
                    Vector3 spot = Mirror(AskSpot, _favourite);
                    // Dos llamados y una pausa, con la palma visible al pasador.
                    float cycle = Mathf.Repeat(_clock * AskWaves, 3f);
                    float wave = Mathf.Sin(Mathf.Min(cycle, 2f) * TwoPi);
                    float pause = Mathf.SmoothStep(0f, 1f, 1f - Mathf.Abs(cycle - 2.5f) * 2f);
                    spot.x += wave * AskWave;
                    spot.y -= 0.13f * pause;
                    spot.z += 0.08f * pause;
                    Place(_favourite, _shoulder[_favourite].position + _root.rotation * spot, _root.rotation * Mirror(AskElbow, _favourite), weight);
                    AimHand(_favourite, _root.rotation * new Vector3(wave * 0.52f, 1f, 0.12f), weight);
                    break;
                }

                case Posture.Point:
                {
                    float sweep = Mathf.Sin(_clock * 4f);
                    Vector3 point = Mirror(PointSpot, _favourite) + new Vector3(0.14f * sweep, 0.055f * sweep * sweep, 0f);
                    Place(_favourite, _shoulder[_favourite].position + _root.rotation * point, _root.rotation * Mirror(PointElbow, _favourite), weight);
                    AimHand(_favourite, _root.rotation * point, weight);
                    break;
                }
                case Posture.Clap:
                {
                    float separation = Mathf.Abs(Mathf.Sin(_clock * Claps * Mathf.PI));
                    float open = Mathf.Max(0f, separation - 0.15f) * (ClapOpen / 0.85f);
                    Vector3 centre = (_shoulder[0].position + _shoulder[1].position) * 0.5f;
                    for (int side = 0; side < 2; side++)
                    {
                        Vector3 spot = ClapSpot;
                        spot.x += open;
                        Place(side, centre + _root.rotation * Mirror(spot, side), _root.rotation * Mirror(ClapElbow, side), weight);
                        AimHand(side, _root.rotation * Mirror(ClapHand, side), weight);
                    }

                    break;
                }
            }
        }

        /// <summary>Dobla la espalda hacia adelante sin mover los pies: las piernas compensan lo que gira la pelvis.</summary>
        private void BendOver(float weight)
        {
            float bend = _tuning.KneesBend * weight;
            _pelvis.localRotation = Quaternion.Euler(bend * KneesHips, 0f, 0f) * _pelvis.localRotation;
            _spine.localRotation = Quaternion.Euler(bend * KneesSpine, 0f, 0f) * _spine.localRotation;
            _chest.localRotation = Quaternion.Euler(bend * KneesChest, 0f, 0f) * _chest.localRotation;
            Quaternion undo = Quaternion.Euler(-bend * KneesHips, 0f, 0f);
            _hip[0].localRotation = undo * _hip[0].localRotation;
            _hip[1].localRotation = undo * _hip[1].localRotation;
        }

        private void Place(int side, Vector3 target, Vector3 bend, float weight) => LimbReach.Solve(_shoulder[side], _elbow[side], _wrist[side], target, bend, weight);

        private void AimHand(int side, Vector3 direction, float weight) => LimbReach.Swing(_wrist[side], _wrist[side].rotation * _handRest[side], direction, weight);

        /// <summary>Los puntos están escritos para el lado derecho (X positivo).</summary>
        private static Vector3 Mirror(Vector3 v, int side) => side == 0 ? new Vector3(-v.x, v.y, v.z) : v;
    }
}
