using System;
using System.Collections.Generic;
using UnityEngine;
using Football.Core.Domain;
using Football.Core.MatchCore;

namespace Football.Game
{
    /// <summary>
    /// Árbitro, dos asistentes y los dos directores técnicos del partido, dibujados con el mismo cuerpo de los jugadores. Son figuras de presentación (no entran en el motor):
    /// el árbitro acompaña la jugada desde cerca, los asistentes corren por las bandas siguiendo el balón y cada director técnico recorre su área técnica mirando el partido y
    /// festeja los goles de su equipo. En calidad gráfica BAJA solo se dibuja el árbitro.
    /// </summary>
    public sealed class MatchOfficials
    {
        /// <summary>Camisetas posibles del árbitro (negra, amarilla, verde flúor, celeste, roja y turquesa); se elige la que más se diferencia de los dos equipos y los arqueros.</summary>
        public static readonly Color[] RefereeShirts =
        {
            new Color(0.07f, 0.07f, 0.08f), new Color(0.96f, 0.84f, 0.14f), new Color(0.74f, 0.95f, 0.16f), new Color(0.2f, 0.66f, 0.95f),
            new Color(0.84f, 0.12f, 0.14f), new Color(0.16f, 0.74f, 0.64f)
        };

        private const float RefereeTopSpeed = 5.6f, AssistantTopSpeed = 6.2f, ManagerWalkSpeed = 1.3f, ReferenceTopSpeed = 9f;
        private const float RefereeBehind = 9f;            // el árbitro se coloca a esta distancia del balón, del lado del centro de la cancha
        private const float RefereeSetPieceDistance = 6f;
        private const float RefereePlayerClearance = 3.5f;   // el árbitro no se para encima de los jugadores: mantiene esta distancia
        private const float RefereeTouchlineMargin = 3f;   // no sale de la cancha
        private const float AssistantMargin = 1.4f;        // distancia de los asistentes a la línea de banda
        private const float AssistantHalfOverlap = 8f;     // cada asistente cubre su mitad más este solape
        private const float ManagerMargin = 2.2f;          // el área técnica está a esta distancia de la línea de banda
        private const float ManagerRange = 3.4f;           // recorrido del director técnico a cada lado del banco
        private const float ManagerStillMin = 5f, ManagerStillSpan = 8f;
        private const float CelebrateSeconds = 4f;
        private const float Follow = 2.2f;                 // qué tan rápido corrige la posición (1/s)
        private const float BenchOffset = 9f;              // como MatchView.BenchOffset: los bancos están a ±9 m del medio
        private const float OffscreenPoseMask = 3;
        private const float RunningMin = 0.6f;

        private sealed class Figure
        {
            public PlayerModel Model;
            public Vector2 Position;     // plano del motor
            public float Heading;        // grados del motor
            public float Speed;
            public Vector2 Target;
            public bool Initialised;
            public float Timer;          // para el director técnico: cuánto falta para volver a caminar
            public float Celebrate;      // segundos de festejo que quedan
            public float Suffer;         // segundos que lamenta un gol en contra
            public float Phase;
            public bool Follows, Facing; // sigue la jugada (árbitro y líneas) y ahora mismo lleva el cuerpo hacia la pelota
            public CoachActing Acting;   // gestos del director técnico
            public BenchHuddle Huddle;   // el abrazo con los suplentes al que corre en un gol (null = festeja solo)
            public float Height;         // cuánto está en el aire (m)
            public float Turn;           // cuánto se aparta el cuerpo de hacia dónde se mueve (grados)
        }

        private readonly Figure _referee;
        private readonly Figure[] _assistants = new Figure[2];
        private readonly Figure[] _managers = new Figure[2];
        private readonly float _halfL, _halfW;
        private readonly Action<PlayerModel, Vector3> _detail;
        private int _frame;
        private float _clock;
        private int _lastHome, _lastAway;
        private bool _hasScore;

        /// <summary>Camiseta del árbitro (índice de <see cref="RefereeShirts"/>) que más se diferencia de las camisetas dadas.</summary>
        /// <param name="avoid">Colores de camiseta a evitar (equipos y arqueros).</param>
        public static int PickRefereeKit(params Color[] avoid)
        {
            int best = 0;
            float bestScore = -1f;
            for (int i = 0; i < RefereeShirts.Length; i++)
            {
                float worst = float.MaxValue;
                foreach (Color c in avoid)
                {
                    float dr = RefereeShirts[i].r - c.r, dg = RefereeShirts[i].g - c.g, db = RefereeShirts[i].b - c.b;
                    worst = Mathf.Min(worst, Mathf.Sqrt(dr * dr + dg * dg + db * db));
                }

                if (worst > bestScore)
                {
                    bestScore = worst;
                    best = i;
                }
            }

            return best;
        }

        /// <summary>Aspecto del árbitro o de un asistente: los tres visten igual (camiseta de color, pantalón negro, medias del color de la camiseta y botines negros).</summary>
        /// <param name="kitIndex">Índice de <see cref="RefereeShirts"/>.</param>
        /// <param name="variant">Rostro (0 a <see cref="FaceAtlas.Variants"/> − 1); también cambia piel y peinado.</param>
        public static PlayerLook Look(int kitIndex, int variant)
        {
            Color shirt = RefereeShirts[kitIndex];
            bool dark = shirt.grayscale < 0.3f;
            Color black = new Color(0.07f, 0.07f, 0.08f);
            return new PlayerLook
            {
                Shirt = shirt, Secondary = dark ? new Color(0.96f, 0.84f, 0.14f) : black, Pattern = KitPattern.Solid, Shorts = black, Socks = dark ? black : shirt,
                Skin = MatchView.SkinTones[(variant * 2 + 1) % MatchView.SkinTones.Length], Hair = black, Boots = black, HairStyle = variant % 3, FaceVariant = variant,
                Crest = ChestCrests.Slot(new KitColors { Shirt = Color.white, Secondary = black, Pattern = KitPattern.Solid }) // la insignia: blanca y negra (la dorada, al lado de Boca, parecía el escudo de Boca)
            };
        }

        /// <summary>Crea las figuras.</summary>
        /// <param name="root">Raíz de la escena del partido.</param>
        /// <param name="meshes">Lista de mallas del partido (se liberan al terminarlo).</param>
        /// <param name="halfLength">Mitad del largo de la cancha (m).</param>
        /// <param name="halfWidth">Mitad del ancho de la cancha (m).</param>
        /// <param name="homeKit">Camiseta del local.</param>
        /// <param name="awayKit">Camiseta del visitante.</param>
        /// <param name="build">Tamaño de los que comparten la cancha con los jugadores (1 = real): en la cancha grande los jugadores se agrandan, y los árbitros con ellos.</param>
        /// <param name="detail">Cómo se elige el nivel de detalle de una figura según la distancia a la cámara.</param>
        public MatchOfficials(Transform root, List<Mesh> meshes, float halfLength, float halfWidth, KitColors homeKit, KitColors awayKit, float build, Action<PlayerModel, Vector3> detail)
        {
            _halfL = halfLength;
            _halfW = halfWidth;
            _detail = detail;
            int kit = PickRefereeKit(homeKit.Shirt, awayKit.Shirt, new Color(0.55f, 0.85f, 0.15f), new Color(0.95f, 0.55f, 0.1f));
            _referee = Make(root, meshes, "Arbitro", Look(kit, 1), new Vector2(0f, 0f), 0f, build);
            _referee.Follows = true;
            AttachCards(_referee.Model);
            if (GraphicsQuality.Level <= 0)
            {
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                float y = (i == 0 ? -1f : 1f) * (_halfW + AssistantMargin);
                _assistants[i] = Make(root, meshes, "Asistente" + i, Look(kit, i == 0 ? 2 : 3), new Vector2(i == 0 ? -_halfL * 0.5f : _halfL * 0.5f, y), i * 1.7f, build);
                _assistants[i].Follows = true;
                GameObject flag = AttachFlag(_assistants[i].Model);
                _nearFlag = i == 0 ? flag : _nearFlag;
            }

            for (int side = 0; side < 2; side++)
            {
                KitColors club = side == 0 ? homeKit : awayKit;
                int avatar = (side * 3 + 1) % ManagerLooks.Count;
                ManagerOutfit outfit = side == 0 ? ManagerOutfit.Suit : ManagerOutfit.Tracksuit;
                PlayerLook look = ManagerLooks.Look(avatar, outfit, club);
                float x = (side == 0 ? -1f : 1f) * BenchOffset;
                _managers[side] = Make(root, meshes, "DT" + side, look, new Vector2(x, -(_halfW + ManagerMargin)), side * 2.3f, 1f); // junto al banco, que está en tamaño real
                _managers[side].Timer = ManagerStillMin + side * 3f;
                _managers[side].Acting = SkinnedBodyGeometry.UsesAthlete ? new CoachActing(ActingSeed + side) : null;
            }
        }

        // Banderín: mástil fino y paño mitad amarillo y mitad rojo, en la mano derecha, apuntando hacia arriba y un poco al frente.
        private const float FlagPole = 0.5f, FlagCloth = 0.32f, FlagLean = 25f;

        private const float CardRaiseAfter = 0.35f, CardSwap = 0.55f; // saca la tarjeta del bolsillo; con la doble amarilla, qué parte del tiempo se ve la amarilla
        private const float CardTurn = 55f, CardLength = 0.15f, CardWidth = 0.11f, CardThickness = 0.006f;
        private GameObject _yellowCard, _redCard;
        private float _cardTimer, _cardSeconds;
        private Vector2 _cardAt;
        private bool _cardRed, _cardSecond;

        /// <summary>Dónde está el árbitro (plano del motor).</summary>
        public Vector2 RefereeAt => _referee.Position;

        /// <summary>El árbitro le muestra la tarjeta a un jugador con el brazo en alto.</summary>
        /// <param name="playerAt">Posición del jugador (plano del motor).</param>
        /// <param name="spot">Dónde se para él.</param>
        /// <param name="red">Tarjeta roja (si no, amarilla).</param>
        /// <param name="second">Doble amarilla: primero la amarilla y después la roja.</param>
        /// <param name="seconds">Cuánto la muestra.</param>
        public void ShowCard(Vector2 playerAt, Vector2 spot, bool red, bool second, float seconds)
        {
            _cardAt = playerAt;
            _cardRed = red;
            _cardSecond = second;
            _cardTimer = _cardSeconds = seconds;
            _referee.Position = spot;
            _referee.Heading = Mathf.Atan2(playerAt.y - spot.y, playerAt.x - spot.x) * Mathf.Rad2Deg;
            _referee.Speed = 0f;
        }

        private bool _gesturing;
        private Vector2 _gestureAt;
        private float _gestureHeading;
        private FigurePose _gesture;

        /// <summary>El árbitro parado en un lugar haciendo un gesto (el VAR), hasta <see cref="EndGesture"/>.</summary>
        /// <param name="at">Lugar (plano del motor).</param>
        /// <param name="heading">Hacia dónde mira (grados del motor).</param>
        /// <param name="pose">El gesto de este cuadro.</param>
        public void Gesture(Vector2 at, float heading, in FigurePose pose)
        {
            if (!_gesturing)
            {
                _referee.Model.Cut();
            }

            _gesturing = true;
            _gestureAt = at;
            _gestureHeading = heading;
            _gesture = pose;
        }

        /// <summary>Terminó el gesto: vuelve a seguir la jugada.</summary>
        public void EndGesture()
        {
            _gesturing = false;
            _referee.Model.ActWeight = 0f;
        }

        /// <summary>Guarda la tarjeta y sigue el partido.</summary>
        public void PutCardAway() => _cardTimer = 0f;

        private const float FlagSeconds = 2.6f;
        private float _flagTimer;
        private int _flagSide;
        private Vector2 _flagAt;

        /// <summary>El juez de línea de ese lado se para a la altura del fuera de juego y levanta el banderín.</summary>
        /// <param name="at">Lugar de la infracción (plano del motor).</param>
        public void RaiseFlag(Vector2 at)
        {
            _flagAt = at;
            _flagSide = at.x < 0f ? 0 : 1;
            _flagTimer = FlagSeconds;
        }

        private void AttachCards(PlayerModel model)
        {
            _yellowCard = AttachCard(model, new Color(0.98f, 0.84f, 0.1f));
            _redCard = AttachCard(model, new Color(0.86f, 0.1f, 0.1f));
            _yellowCard.SetActive(false);
            _redCard.SetActive(false);
        }

        private static GameObject AttachCard(PlayerModel model, Color color)
        {
            var holder = new GameObject("Tarjeta").transform;
            model.Attach(BodyBone.WristR, holder);
            holder.localPosition = new Vector3(0f, -0.1f, 0.02f);
            holder.localRotation = Quaternion.Euler(180f, CardTurn, 0f); // un poco girada: la cámara está de costado y de canto no se vería
            AddPart(holder, "Carton", color, new Vector3(0f, CardLength * 0.5f, 0f), new Vector3(CardWidth, CardLength, CardThickness));
            return holder.gameObject;
        }

        private GameObject _nearFlag;

        /// <summary>El cuarto árbitro, con los brazos en alto para sostener el cartel de los cambios. No hay uno aparte: durante la escena lo hace el asistente de ese lado, sin el banderín.</summary>
        /// <param name="at">Lugar (plano del motor).</param>
        /// <param name="heading">Rumbo (grados del motor).</param>
        /// <param name="act">Cómo sostiene el cartel.</param>
        /// <param name="cut">Hubo un corte de cámara.</param>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <returns>El medio de las dos manos.</returns>
        public Vector3 Fourth(Vector2 at, float heading, in FigurePose act, bool cut, float deltaTime)
        {
            int who = _assistants[0] != null ? 1 : 0;
            _nearFlag?.SetActive(false);
            Entrance(who, at, heading, 0f, act, 1f, false, false, cut, deltaTime);
            return OfficialOf(who).Model.HandsCentre;
        }

        /// <summary>Terminó la escena del cambio: cada uno vuelve a su lugar.</summary>
        public void EndFourth()
        {
            _nearFlag?.SetActive(true);
            EndEntrance();
            CutTo();
        }

        private static GameObject AttachFlag(PlayerModel model)
        {
            var holder = new GameObject("Banderin").transform;
            model.Attach(BodyBone.WristR, holder);
            holder.localPosition = new Vector3(0f, -0.04f, 0.03f);
            holder.localRotation = Quaternion.Euler(FlagLean + 180f, 0f, 0f);
            AddPart(holder, "Mastil", new Color(0.1f, 0.1f, 0.1f), new Vector3(0f, FlagPole * 0.5f, 0f), new Vector3(0.012f, FlagPole, 0.012f));
            AddPart(holder, "PanoAmarillo", new Color(0.97f, 0.82f, 0.1f), new Vector3(0.003f, FlagPole - FlagCloth * 0.25f, FlagCloth * 0.25f), new Vector3(0.004f, FlagCloth * 0.5f, FlagCloth * 0.5f));
            AddPart(holder, "PanoRojo", new Color(0.86f, 0.12f, 0.12f), new Vector3(0.003f, FlagPole - FlagCloth * 0.75f, FlagCloth * 0.25f), new Vector3(0.004f, FlagCloth * 0.5f, FlagCloth * 0.5f));
            return holder.gameObject;
        }

        private static void AddPart(Transform parent, string name, Color color, Vector3 position, Vector3 scale)
        {
            var part = new GameObject(name);
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = MeshKit.Box;
            part.AddComponent<MeshRenderer>().sharedMaterial = Materials.Get(color);
        }

        private Figure Make(Transform root, List<Mesh> meshes, string name, PlayerLook look, Vector2 position, float phase, float build)
        {
            var figure = new Figure { Model = new PlayerModel(root, name, look, phase, build, meshes), Position = position, Target = position, Phase = phase, Heading = 90f };
            figure.Model.SetVisible(false);
            return figure;
        }

        /// <summary>Coloca y anima a las figuras para el cuadro actual.</summary>
        /// <param name="previous">Cuadro anterior del motor.</param>
        /// <param name="current">Cuadro actual.</param>
        /// <param name="alpha">Interpolación entre los dos.</param>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        /// <param name="visible">Falso durante la presentación y la salida del campo.</param>
        public void Update(MatchSnapshot previous, MatchSnapshot current, float alpha, float deltaTime, bool visible)
        {
            _frame++;
            _clock += deltaTime;
            SetVisible(visible);
            if (!visible)
            {
                return;
            }

            float bx = Mathf.Lerp(previous.BallX, current.BallX, alpha), by = Mathf.Lerp(previous.BallY, current.BallY, alpha);
            var ball = new Vector2(bx, by);
            DetectGoals(current);
            UpdateReferee(ball, current, deltaTime);
            for (int i = 0; i < _assistants.Length; i++)
            {
                if (_assistants[i] != null)
                {
                    UpdateAssistant(_assistants[i], i, ball, deltaTime);
                }
            }

            for (int side = 0; side < _managers.Length; side++)
            {
                if (_managers[side] != null)
                {
                    UpdateManager(_managers[side], side, ball, deltaTime);
                }
            }
        }

        /// <summary>Corte de escena (córner): el árbitro y los asistentes aparecen donde les toca en vez de cruzar la cancha corriendo.</summary>
        public void CutTo()
        {
            _cardTimer = _flagTimer = 0f;
            _referee.Initialised = false;
            for (int i = 0; i < _assistants.Length; i++)
            {
                if (_assistants[i] != null)
                {
                    _assistants[i].Initialised = false;
                }
            }
        }

        /// <summary>El árbitro y los dos asistentes.</summary>
        public const int Trio = 3;

        private const float EntranceLook = 10f;

        private Figure OfficialOf(int official) => official == 0 ? _referee : _assistants[official - 1];

        /// <summary>Puesto de un asistente al empezar el partido (plano del motor).</summary>
        /// <param name="assistant">0 o 1.</param>
        public Vector2 AssistantPost(int assistant) => new Vector2((assistant == 0 ? -0.5f : 0.5f) * _halfL, (assistant == 0 ? -1f : 1f) * (_halfW + AssistantMargin));

        /// <summary>Entrada de los equipos: coloca y anima a uno de los tres donde dice el guion.</summary>
        /// <param name="official">0 el árbitro, 1 y 2 los asistentes.</param>
        /// <param name="at">Lugar (plano del motor).</param>
        /// <param name="heading">Rumbo (grados del motor).</param>
        /// <param name="speed">Velocidad (m/s).</param>
        /// <param name="act">Gesto.</param>
        /// <param name="weight">Cuánto manda el gesto (0 a 1).</param>
        /// <param name="upper">El gesto es solo de la cintura para arriba.</param>
        /// <param name="attention">Formado: firme, con los brazos caídos.</param>
        /// <param name="cut">Hubo un corte de cámara: aparece ahí, sin giros.</param>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void Entrance(int official, Vector2 at, float heading, float speed, in FigurePose act, float weight, bool upper, bool attention, bool cut, float deltaTime)
        {
            Figure f = OfficialOf(official);
            if (f == null)
            {
                return;
            }

            f.Model.SetVisible(true);
            f.Position = at;
            f.Initialised = true;
            f.Speed = speed;
            f.Heading = heading;
            f.Model.ActPose = act;
            f.Model.ActWeight = weight;
            f.Model.ActUpper = upper;
            f.Model.Attention = attention;
            if (cut)
            {
                f.Turn = 0f;
                f.Model.Cut();
            }

            float rad = heading * Mathf.Deg2Rad;
            Pose(f, PlayerAction.Idle, at + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * EntranceLook, deltaTime);
        }

        /// <summary>Los técnicos esperan en su área durante la entrada.</summary>
        /// <param name="visible">Se los ve.</param>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void EntranceManagers(bool visible, float deltaTime)
        {
            _frame++;
            _clock += deltaTime;
            for (int side = 0; side < _managers.Length; side++)
            {
                if (_managers[side] == null)
                {
                    continue;
                }

                _managers[side].Model.SetVisible(visible);
                if (visible)
                {
                    UpdateManager(_managers[side], side, Vector2.zero, deltaTime);
                }
            }
        }

        /// <summary>Terminó la entrada: sin gestos ni firmes, cada uno sigue desde donde está.</summary>
        public void EndEntrance()
        {
            for (int o = 0; o < Trio; o++)
            {
                Figure f = OfficialOf(o);
                if (f != null)
                {
                    f.Model.ActWeight = 0f;
                    f.Model.ActUpper = false;
                    f.Model.Attention = false;
                    f.Initialised = false;
                }
            }
        }

        /// <summary>Dónde queda la pelota que el árbitro lleva en las manos (mundo).</summary>
        public Vector3 BallHold => _referee.Model.HandsCentre;

        /// <summary>El equipo tiene DT en la cancha (en calidad gráfica BAJA no se dibuja).</summary>
        /// <param name="side">Equipo (0 o 1).</param>
        public bool HasManager(int side) => _managers[side] != null;

        /// <summary>Se dibuja al árbitro.</summary>
        public bool HasReferee => OfficialOf(0) != null;

        /// <summary>Entre las manos del DT (mundo).</summary>
        /// <param name="side">Equipo (0 o 1).</param>
        public Vector3 ManagerHands(int side) => _managers[side].Model.HandsCentre;

        /// <summary>No se ve a nadie: la toma es de los jugadores o de la tribuna.</summary>
        public void Hide() => SetVisible(false);

        /// <summary>Premiación: se van los árbitros y el otro DT, y queda solo el del campeón.</summary>
        /// <param name="side">Equipo campeón (0 o 1).</param>
        public void BeginPodium(int side)
        {
            SetVisible(false);
            if (_managers[side] != null)
            {
                _managers[side].Huddle = null;
                _managers[side].Celebrate = 0f;
            }
        }

        /// <summary>Premiación: coloca y anima al DT del campeón donde dice el guion.</summary>
        /// <param name="side">Equipo (0 o 1).</param>
        /// <param name="at">Lugar (plano del motor).</param>
        /// <param name="height">Altura del piso donde está parado (m).</param>
        /// <param name="heading">Rumbo (grados del motor).</param>
        /// <param name="speed">Velocidad (m/s).</param>
        /// <param name="act">Gesto.</param>
        /// <param name="weight">Cuánto manda el gesto (0 a 1).</param>
        /// <param name="upper">El gesto es solo de la cintura para arriba.</param>
        /// <param name="cut">Hubo un corte de cámara: aparece ahí, sin giros.</param>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void PoseManager(int side, Vector2 at, float height, float heading, float speed, in FigurePose act, float weight, bool upper, bool cut, float deltaTime)
        {
            Figure f = _managers[side];
            if (f == null)
            {
                return;
            }

            _frame++;
            _clock += deltaTime;
            f.Model.SetVisible(true);
            f.Position = at;
            f.Height = height;
            f.Speed = speed;
            f.Heading = heading;
            f.Model.ActPose = act;
            f.Model.ActUpper = f.Model.ActSteady = upper;
            f.Model.ActWeight = cut ? weight : Mathf.MoveTowards(f.Model.ActWeight, weight, EmbraceRate * deltaTime);
            if (cut)
            {
                f.Turn = 0f;
                f.Model.Cut();
            }

            float rad = heading * Mathf.Deg2Rad;
            Pose(f, PlayerAction.Idle, at + new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * EntranceLook, deltaTime);
        }

        /// <summary>El DT y un jugador, ya en su lugar, se abrazan de frente: cada mano se apoya en la espalda del otro.</summary>
        /// <param name="side">Lado del DT: 0 o 1.</param>
        /// <param name="player">El jugador.</param>
        /// <param name="weight">Cuánto se cerró (0 a 1).</param>
        public void EmbraceManager(int side, PlayerModel player, float weight)
        {
            PlayerModel coach = _managers[side]?.Model;
            if (coach == null || weight <= 0f)
            {
                return;
            }

            for (int arm = 0; arm < 2; arm++)
            {
                HugArms.Hold(coach.Bones, arm, player.Bones, arm == 0, weight);
                HugArms.Hold(player.Bones, arm, coach.Bones, arm == 0, weight);
            }

            coach.SettleArms();
            player.SettleArms();
        }

        private void SetVisible(bool visible)
        {
            if (_referee != null)
            {
                _referee.Model.SetVisible(visible);
            }

            foreach (Figure f in _assistants)
            {
                f?.Model.SetVisible(visible);
            }

            foreach (Figure f in _managers)
            {
                f?.Model.SetVisible(visible);
            }
        }

        /// <summary>El DT de un equipo corre a abrazarse con sus suplentes, en lugar de festejar solo.</summary>
        /// <param name="side">Equipo (0 o 1).</param>
        /// <param name="huddle">El abrazo del banco.</param>
        /// <param name="seconds">Cuánto dura (s).</param>
        public void JoinBench(int side, BenchHuddle huddle, float seconds)
        {
            if (_managers[side] != null)
            {
                _managers[side].Huddle = huddle;
                _managers[side].Celebrate = seconds;
            }
        }

        /// <summary>Corre hasta el banco y se abraza.</summary>
        private void Embrace(Figure f, float deltaTime)
        {
            Vector3 spot = f.Huddle.CoachSpot;
            var at = new Vector2(spot.x, spot.z);
            Vector2 step = at - f.Position;
            float distance = step.magnitude, act = f.Model.ActWeight;
            if (distance > 0.02f)
            {
                f.Position += step / distance * Mathf.Min(distance, ManagerRunSpeed * deltaTime);
            }

            bool there = distance < EmbraceFrom;
            f.Speed = there ? 0f : ManagerRunSpeed;
            f.Heading = there ? Mathf.LerpAngle(f.Heading, f.Huddle.CoachHeading, 1f - Mathf.Exp(-EmbraceTurn * deltaTime)) : Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg;
            f.Model.ActPose = f.Huddle.CoachPose;
            f.Model.ActWeight = Mathf.MoveTowards(act, there ? 1f : 0f, EmbraceRate * deltaTime);
            f.Height = f.Model.Airborne = there ? spot.y : 0f;
            Pose(f, there ? PlayerAction.Idle : PlayerAction.CelebrateRun, f.Position + new Vector2(Mathf.Cos(f.Heading * Mathf.Deg2Rad), Mathf.Sin(f.Heading * Mathf.Deg2Rad)) * 5f, deltaTime);
            if (there)
            {
                f.Huddle.Close(f.Model, f.Model.ActWeight);
            }
        }

        private const float ManagerRunSpeed = 4.6f, EmbraceFrom = 0.35f, EmbraceTurn = 9f, EmbraceRate = 5f;

        private void DetectGoals(MatchSnapshot current)
        {
            if (_hasScore)
            {
                if (current.HomeGoals > _lastHome && _managers[0] != null)
                {
                    _managers[0].Celebrate = Mathf.Max(_managers[0].Celebrate, CelebrateSeconds);
                    Suffer(_managers[1]);
                }

                if (current.AwayGoals > _lastAway && _managers[1] != null)
                {
                    _managers[1].Celebrate = Mathf.Max(_managers[1].Celebrate, CelebrateSeconds);
                    Suffer(_managers[0]);
                }
            }

            _lastHome = current.HomeGoals;
            _lastAway = current.AwayGoals;
            _hasScore = true;
        }

        private static void Suffer(Figure manager)
        {
            if (manager != null)
            {
                manager.Celebrate = 0f;
                manager.Suffer = CelebrateSeconds;
            }
        }

        private const float PenaltyDepth = 5.5f, PenaltyAside = 10.5f, WallDepth = 8f;

        /// <summary>Costado (Y del motor) desde donde el árbitro mira un penal o un tiro libre con mira: el de la carrera del que patea.</summary>
        public float PenaltySide { get; set; } = 1f;

        private void UpdateReferee(Vector2 ball, MatchSnapshot current, float deltaTime)
        {
            // Cerca del balón pero del lado del centro (ve la jugada sin estorbar); en las pelotas paradas se queda más cerca.
            Vector2 toCentre = new Vector2(-ball.x, -ball.y);
            float distance = toCentre.magnitude;
            Vector2 away = distance > 0.5f ? toCentre / distance : new Vector2(0f, 1f);
            float gap = current.Phase == MatchPhase.SetPiece ? RefereeSetPieceDistance : RefereeBehind;
            if (_cardTimer > 0f)
            {
                // Tarjeta: parado frente al jugador, la saca del bolsillo y la levanta.
                _cardTimer -= deltaTime;
                _referee.Speed = 0f;
                Face(_referee, _cardAt, deltaTime);
                bool up = _cardSeconds - _cardTimer >= CardRaiseAfter, red = _cardRed && (!_cardSecond || _cardTimer < _cardSeconds * (1f - CardSwap));
                Pose(_referee, up ? PlayerAction.ShowCard : PlayerAction.Idle, _cardAt, deltaTime);
                _yellowCard?.SetActive(up && !red);
                _redCard?.SetActive(up && red);
                return;
            }

            _yellowCard?.SetActive(false);
            _redCard?.SetActive(false);
            if (_gesturing)
            {
                Entrance(0, _gestureAt, _gestureHeading, 0f, _gesture, 1f, false, false, false, deltaTime);
                return;
            }

            Vector2 target = ball + away * Mathf.Min(gap, Mathf.Max(0f, distance));
            target.x = Mathf.Clamp(target.x, -_halfL, _halfL);
            target.y = Mathf.Clamp(target.y, -_halfW + RefereeTouchlineMargin, _halfW - RefereeTouchlineMargin);
            if (current.PenaltyScene)
            {
                // Penal: al costado del arco, sobre la línea del área chica, donde ve la línea y no tapa la cámara.
                target = new Vector2((ball.x < 0f ? -1f : 1f) * (_halfL - PenaltyDepth), PenaltyAside * PenaltySide);
            }
            else if (current.FreeKickScene && current.Phase == MatchPhase.SetPiece)
            {
                // Tiro libre con mira: a la altura de la barrera y abierto, afuera de la línea de la cámara.
                float end = ball.x < 0f ? -1f : 1f;
                Vector2 line = (new Vector2(end * _halfL, 0f) - ball).normalized;
                target = ball + line * WallDepth + new Vector2(-line.y, line.x) * (PenaltyAside * PenaltySide * end);
            }

            target = KeepClearOfPlayers(target, current);
            Run(_referee, target, RefereeTopSpeed, ball, deltaTime);
            Pose(_referee, PlayerAction.Idle, ball, deltaTime);
        }

        /// <summary>Aparta el punto del árbitro de los jugadores: si hay alguno más cerca que <see cref="RefereePlayerClearance"/>, se corre en sentido contrario (una pasada por jugador, sin reservar memoria).</summary>
        private static Vector2 KeepClearOfPlayers(Vector2 spot, MatchSnapshot s)
        {
            for (int i = 0; i < s.PlayerX.Length; i++)
            {
                var offset = new Vector2(spot.x - s.PlayerX[i], spot.y - s.PlayerY[i]);
                float d = offset.magnitude;
                if (d < RefereePlayerClearance)
                {
                    Vector2 dir = d > 0.05f ? offset / d : Vector2.up;
                    spot += dir * (RefereePlayerClearance - d);
                }
            }

            return spot;
        }

        private void UpdateAssistant(Figure f, int index, Vector2 ball, float deltaTime)
        {
            float sign = index == 0 ? -1f : 1f;
            float lo = sign < 0f ? -_halfL : -AssistantHalfOverlap, hi = sign < 0f ? AssistantHalfOverlap : _halfL;
            bool flag = _flagTimer > 0f && index == _flagSide;
            if (flag)
            {
                _flagTimer -= deltaTime;
            }

            var target = new Vector2(Mathf.Clamp(flag ? _flagAt.x : ball.x, lo, hi), sign * (_halfW + AssistantMargin));
            Run(f, target, AssistantTopSpeed, flag ? _flagAt : ball, deltaTime);
            Pose(f, flag ? PlayerAction.ShowCard : PlayerAction.Idle, flag ? _flagAt : ball, deltaTime); // el mismo brazo en alto de la tarjeta, con el banderín
        }

        private const int ActingSeed = 23;
        private const float ActingRate = 2.4f; // qué tan rápido pasa de caminar o festejar a sus gestos (por segundo)

        /// <summary>Parado hace sus gestos de DT; al caminar, festejar o lamentarse los deja de a poco.</summary>
        private static void Act(Figure f, bool on, float deltaTime)
        {
            if (f.Acting == null)
            {
                return;
            }

            f.Acting.Update(deltaTime);
            f.Model.ActPose = f.Acting.Current;
            f.Model.ActWeight = Mathf.MoveTowards(f.Model.ActWeight, on ? 1f : 0f, ActingRate * deltaTime);
        }

        private void UpdateManager(Figure f, int side, Vector2 ball, float deltaTime)
        {
            if (f.Huddle != null)
            {
                f.Celebrate -= deltaTime;
                if (f.Celebrate > 0f)
                {
                    Embrace(f, deltaTime);
                    return;
                }

                f.Huddle = null;
                f.Height = f.Model.Airborne = 0f;
                f.Target = new Vector2(Mathf.Clamp(f.Position.x, -_halfL, _halfL), -(_halfW + ManagerMargin)); // vuelve a su área técnica
            }

            Act(f, f.Celebrate <= 0f && f.Suffer <= 0f && (f.Target - f.Position).sqrMagnitude < 0.05f, deltaTime);
            float benchX = (side == 0 ? -1f : 1f) * BenchOffset;
            float y = -(_halfW + ManagerMargin);
            if (f.Celebrate > 0f)
            {
                f.Celebrate -= deltaTime;
                f.Speed = 0f;
                Face(f, ball, deltaTime);
                Pose(f, PlayerAction.ArmsUp, ball, deltaTime);
                return;
            }

            if (f.Suffer > 0f)
            {
                f.Suffer -= deltaTime;
                f.Speed = 0f;
                Pose(f, PlayerAction.Dejected, ball, deltaTime);
                return;
            }

            f.Timer -= deltaTime;
            bool arrived = (f.Target - f.Position).sqrMagnitude < 0.05f;
            if (arrived && f.Timer <= 0f)
            {
                // Nuevo punto del área técnica y nueva pausa antes de volver a caminar.
                float n = Mathf.Sin(_clock * 1.7f + f.Phase * 5f);
                f.Target = new Vector2(benchX + n * ManagerRange, y);
                f.Timer = ManagerStillMin + (0.5f + 0.5f * Mathf.Sin(_clock * 0.9f + f.Phase * 9f)) * ManagerStillSpan;
            }

            if (!arrived)
            {
                Vector2 step = f.Target - f.Position;
                f.Speed = ManagerWalkSpeed;
                f.Heading = Mathf.Atan2(step.y, step.x) * Mathf.Rad2Deg;
                f.Position += step.normalized * Mathf.Min(step.magnitude, ManagerWalkSpeed * deltaTime);
            }
            else
            {
                f.Speed = 0f;
                Face(f, ball, deltaTime);
            }

            Pose(f, PlayerAction.Idle, ball, deltaTime);
        }

        /// <summary>Mueve la figura hacia el punto con aceleración suave y la hace mirar hacia donde corre (o al balón si casi no se mueve).</summary>
        private void Run(Figure f, Vector2 target, float topSpeed, Vector2 ball, float deltaTime)
        {
            if (!f.Initialised)
            {
                f.Position = target;
                f.Initialised = true;
            }

            Vector2 delta = target - f.Position;
            float wanted = Mathf.Min(topSpeed, delta.magnitude * Follow);
            f.Speed = Mathf.Lerp(f.Speed, wanted, 1f - Mathf.Exp(-6f * deltaTime));
            if (delta.sqrMagnitude > 1e-6f)
            {
                f.Position += delta.normalized * Mathf.Min(delta.magnitude, f.Speed * deltaTime);
            }

            if (f.Speed > RunningMin)
            {
                f.Heading = Mathf.LerpAngle(f.Heading, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg, 1f - Mathf.Exp(-8f * deltaTime));
            }
            else
            {
                Face(f, ball, deltaTime);
            }
        }

        private static void Face(Figure f, Vector2 ball, float deltaTime)
        {
            Vector2 toBall = ball - f.Position;
            if (toBall.sqrMagnitude > 0.01f)
            {
                f.Heading = Mathf.LerpAngle(f.Heading, Mathf.Atan2(toBall.y, toBall.x) * Mathf.Rad2Deg, 1f - Mathf.Exp(-4f * deltaTime));
            }
        }

        private void Pose(Figure f, PlayerAction action, Vector2 ball, float deltaTime)
        {
            var spot = new Vector3(f.Position.x, f.Height, f.Position.y);
            if (!f.Model.OnCamera && ((_frame + (int)(f.Phase * 10f)) & (int)OffscreenPoseMask) != 0)
            {
                f.Model.MoveOnly(spot);
                return;
            }

            _detail?.Invoke(f.Model, spot);
            Vector2 toBall = ball - f.Position;
            float ballHeading = Mathf.Atan2(toBall.y, toBall.x) * Mathf.Rad2Deg;
            // Mientras no tenga que correr de verdad, sigue la jugada de costado o de espaldas, sin perderla de vista (los técnicos caminan mirando adelante).
            BearingTuning bearing = ViewTuning.Current.Bearing;
            f.Facing = f.Follows && action == PlayerAction.Idle && f.Speed > RunningMin && f.Speed < (f.Facing ? bearing.FaceUntil : bearing.FaceBelow);
            float step = Mathf.DeltaAngle(f.Turn, f.Facing ? Mathf.DeltaAngle(f.Heading, ballHeading) : 0f) * (1f - Mathf.Exp(-bearing.FaceRate * deltaTime));
            f.Turn = Mathf.DeltaAngle(0f, f.Turn + Mathf.Clamp(step, -bearing.FaceMaxTurn * deltaTime, bearing.FaceMaxTurn * deltaTime));
            f.Model.MoveHeading = f.Heading;
            float heading = f.Heading + f.Turn;
            f.Model.Pose(spot, heading, f.Speed, ReferenceTopSpeed, action, -Mathf.DeltaAngle(heading, ballHeading), false, deltaTime);
        }
    }
}
