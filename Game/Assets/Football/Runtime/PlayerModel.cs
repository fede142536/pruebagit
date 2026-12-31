using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Football.Core.MatchCore;
using Football.Core.Domain;

namespace Football.Game
{
    /// <summary>Colores de un jugador.</summary>
    public struct PlayerLook
    {
        /// <summary>Camiseta.</summary>
        public Color Shirt;
        /// <summary>Color secundario de la camiseta.</summary>
        public Color Secondary;
        /// <summary>Diseño de la camiseta.</summary>
        public KitPattern Pattern;
        /// <summary>Pantalón corto.</summary>
        public Color Shorts;
        /// <summary>Medias.</summary>
        public Color Socks;
        /// <summary>Piel.</summary>
        public Color Skin;
        /// <summary>Pelo.</summary>
        public Color Hair;
        /// <summary>Botines.</summary>
        public Color Boots;
        /// <summary>Peinado (0 corto, 1 degradé, 2 melena con vincha, 3 rulos, 4 rapado, 5 jopo, 6 trenzas).</summary>
        public int HairStyle;
        /// <summary>Pantalón largo (traje o buzo del DT): las piernas van del color del pantalón.</summary>
        public bool Trousers;
        /// <summary>Manga larga (traje o buzo del DT): los brazos van del color de la camiseta.</summary>
        public bool LongSleeves;
        /// <summary>Con barba (equivale a <see cref="FacialHair"/> = 1 si este no se indica).</summary>
        public bool Beard;
        /// <summary>Vello facial: 0 nada, 1 barba, 2 candado (si es 0 y <see cref="Beard"/> está, barba).</summary>
        public int FacialHair;
        /// <summary>Es arquero (lleva guantes).</summary>
        public bool Keeper;
        /// <summary>Color de los guantes del arquero.</summary>
        public Color Gloves;
        /// <summary>Dorsal de la espalda (1–99); 0 o menos = sin dorsal.</summary>
        public int Number;
        /// <summary>Escudo del pecho: su lugar en <see cref="ChestCrests"/> (de 1 en adelante); 0 = sin escudo.</summary>
        public int Crest;
        /// <summary>Rostro (0 a <see cref="FaceAtlas.Looks"/> − 1).</summary>
        public int FaceVariant;
        /// <summary>Fila del apellido en la textura de nombres (<see cref="PlayerNames.Register"/>), de 1 en adelante; 0 = sin nombre en la espalda.</summary>
        public int NameSlot;
        /// <summary>Conjunto que viste (los DT van de traje o de conjunto deportivo).</summary>
        public Outfit Outfit;
        /// <summary>Corbata del traje, o franjas y cierre del conjunto deportivo.</summary>
        public Color Accent;
        /// <summary>Usa anteojos.</summary>
        public bool Glasses;
        /// <summary>Contextura: ancho del tronco respecto del de un futbolista (0 = igual).</summary>
        public float Bulk;
        /// <summary>Panza (m).</summary>
        public float Belly;
    }

    /// <summary>
    /// Figura humana: una malla con un <see cref="SkinnedMeshRenderer"/> de 20 huesos (<see cref="BodyBone"/>, más cuatro auxiliares con el cuerpo real) armada por
    /// <see cref="SkinnedBodyGeometry"/> en tres niveles de detalle con el cuerpo real (~6.500, ~2.300 y ~1.000 triángulos) y dos con el procedural (~2.900 y ~900), todos sobre el mismo esqueleto: el
    /// partido elige según la distancia a la cámara (<see cref="FarDistance"/>, <see cref="MiddleDistance"/>). Animación procedural sin basura por fotograma: zancada acompasada con la
    /// velocidad del suelo, giro de pelvis y contragiro del pecho, inclinación de las curvas repartida entre pelvis y columna,
    /// brazos en oposición y gestos de patada, barrida, estirada, achique, saque de banda y festejo, todo suavizado con
    /// amortiguación exponencial (<c>1 − e^(−λ·dt)</c>) para que los cambios de estado tengan peso. Durante el apoyo de cada paso el
    /// pie se fija en el césped (anclaje de pies con cinemática inversa de dos huesos en el plano de la pierna; el pie de apoyo
    /// también se ancla al patear) y la puntera se dobla al despegar; la mirada al balón se reparte entre cuello y cabeza con
    /// límites anatómicos. Si el shader de jugadores no está, la misma malla se dibuja con un material plano por color (submallas).
    /// </summary>
    public sealed class PlayerModel
    {
        // El compás de los gestos va en radianes por segundo desde que empiezan: atado a la zancada, la bicicleta sacudía las piernas 25 veces por segundo.
        private const float WaveBeat = 9f;
        private const float MoveBeat = 11f, FeintRoll = 14f, MoveLean = 12f, MoveLeg = 45f, MoveKnee = 35f, MoveArms = 25f;
        private const float ProtestLean = 6f, ProtestRoll = 7f, ProtestBeat = 5f, ProtestArm = 40f, ProtestSpread = 55f, ProtestShake = 12f;
        private const float HurtLean = 26f, HurtRoll = 5f, HurtThigh = 46f, HurtKnee = 78f, HurtArm = 52f, HurtSpread = 9f, HurtBeat = 3.2f, HurtBreath = 3f, ShowCardArm = 172f, ShowCardSpread = 12f;
        private const float ChargeLean = 18f, ChargeRoll = -10f, ChargeArm = 55f, ShieldArms = 40f;
        private const float StumbleLean = 28f;
        private const float StumbleRoll = 12f;
        private const float StumbleArms = 60f;
        private const float ElbowRest = 14f;
        private const float ElbowRunFactor = 1.3f;
        private const float ElbowStraight = 4f;
        private const float ElbowHold = 85f;
        private const float HoldArm = -42f, HoldSpread = 14f; // brazos abrazando el balón contra el pecho, las manos a los costados
        private const float IdleSpeed = 0.35f;
        private const float MinSwing = 14f;
        private const float MaxSwing = 52f;
        private const float MinCadence = 1.3f;
        private const float MaxCadence = 2.7f;
        private const float SwingResponse = 10f;
        private const float KneeFactor = 1.3f;
        private const float KneeLead = 1.1f;
        private const float ArmFactor = 0.85f;
        private const float ArmSpread = 8f;
        private const float MaxLean = 14f;
        private const float Bob = 0.05f;
        private const float TouchDuration = 0.4f;        // primer toque o cabezazo (igual que TouchDisplaySeconds del motor)
        private const float ControlThigh = 38f, ControlKnee = 58f, ControlLean = -7f, ControlArms = 28f;
        private const float HeaderArch = -14f, HeaderThrust = 12f, HeaderJump = 0.16f, HeaderArms = 42f, HeaderKnee = 22f;
        private const float KickDuration = 0.32f;
        private const float TackleLean = -68f;
        private const float ShotDuration = 0.45f;
        // El motor suelta el balón en el primer instante del golpeo: el pie tiene que estar en el balón casi enseguida, así que el armado es cortísimo
        // (antes duraba 0,18 s y el balón salía antes de que la pierna llegara; ahora el contacto cae a ~26 ms de la salida del balón).
        private const float ShotWindUp = 0.06f;       // fracción del tiro dedicada al armado
        private const float PassContact = 0.08f;      // fracción del pase en que el pie toca el balón
        private const float ShotBackSwing = 45f;
        private const float ShotFollowThrough = 105f;
        private const float ShotKneeBend = 80f;
        private const float ShotLean = 14f;
        private const float ShotArmSwing = 40f;
        private const float PassSwing = 60f;
        private const float PassHipOpen = 30f;
        private const float PassTwist = 18f;
        private const float SlideRoll = 62f;
        private const float SlideDrop = 0.55f;
        private const float LowDiveRoll = 82f;
        private const float HighDiveRoll = 60f;
        private const float LowDiveLift = 0.15f;
        private const float HighDiveLift = 0.85f;
        private const float HighDiveHeight = 2f;
        private const float RushLean = 28f;
        private const float RushArms = 50f;
        private const float ThrowArch = -14f;
        private const float MaxLook = 70f;
        private const float TwoPi = Mathf.PI * 2f;
        private const float Gravity = 9.81f;
        private const float TurnLeanShare = 0.5f; // fracción del ángulo físico real (atan(v·ω/g)), que exagerado queda raro
        private const float MaxTurnLean = 18f;
        private const float TurnLeanResponse = 10f;
        private const float PartyLeanFrom = 2.5f, PartyLeanFull = 5.5f; // festejando, el cuerpo se inclina recién al correr (m/s): para dos pasitos se da vuelta derecho
        private const float ShadowLiftShrink = 0.9f; // la sombra se achica al despegarse del suelo (estirada, salto)
        private static readonly Vector3 ShadowScale = new Vector3(0.95f, 1f, 0.95f);

        // Reparto de la inclinación entre la raíz (todo el cuerpo desde los pies), la pelvis y la columna.
        private const float LeanRootShare = 0.5f, LeanSpineShare = 0.25f, LeanChestShare = 0.25f;
        private const float BankRootShare = 0.5f, BankPelvisShare = 0.2f, BankSpineShare = 0.3f;
        private const float PelvisSwingYaw = 0.18f;   // la pelvis gira con la zancada…
        private const float ChestCounterYaw = 0.22f;  // …y el pecho contragira
        // Mirada: cuello y cabeza se reparten el giro, cada uno con su tope anatómico.
        private const float NeckLookShare = 0.4f;
        private const float NeckMaxYaw = 35f, HeadMaxYaw = 50f;
        private const float NeckMaxUp = 25f, NeckMaxDown = 20f, HeadMaxUp = 35f, HeadMaxDown = 30f;
        // Apoyo del pie.
        private const float PlantKneeLimit = 35f;     // con la rodilla más doblada que esto el pie está en el aire
        private const float AnkleMin = -35f, AnkleMax = 45f;
        private const float ToePushShare = 0.6f, ToeMaxBend = 40f, ToePushFrom = 10f;
        private const float MaxPelvisDrop = 0.08f;
        private static readonly Vector3 RendererBoundsCenter = new Vector3(0f, 0.9f, 0f);
        private static readonly Vector3 RendererBoundsSize = new Vector3(2.4f, 2.4f, 2.4f);

        // Amortiguación exponencial (λ por segundo) de la diferencia entre la pose pedida y la zancada base.
        private const float LegLambda = 18f, KneeLambda = 20f, ArmLambda = 14f, SpreadLambda = 12f, ElbowLambda = 12f;
        private const float LeanLambda = 9f, TwistLambda = 14f, RollLambda = 10f, LiftLambda = 12f, LegOutLambda = 16f;
        private const int ChLegL = 0, ChLegR = 1, ChKneeL = 2, ChKneeR = 3, ChArmL = 4, ChArmR = 5, ChSpreadL = 6, ChSpreadR = 7, ChElbow = 8,
            ChLean = 9, ChTwist = 10, ChRoll = 11, ChLift = 12, ChLegOut = 13, ChElbowR = 14, Channels = 15;

        // Anclaje de pies: rampa de entrada y salida del apoyo y alcance máximo.
        private const float StanceRampIn = 0.08f, StanceRampOut = 0.72f;
        private const float PinEnableLambda = 14f;
        private const float ReachLimit = 0.985f;
        private const float MinStrideReach = 0.05f;
        private const float HalfPi = Mathf.PI * 0.5f;
        private const float StillAmplitude = 2f;        // grados: por debajo, el jugador está parado

        /// <summary>Distancia a la cámara (m) desde la que el partido deja la malla completa (se usa con histéresis de 2 m).</summary>
        public const float FarDistance = 16f;

        /// <summary>Distancia a la cámara (m) desde la que alcanza la malla más liviana. La cámara del partido está a unos 30 m de la jugada: hasta acá se usa la intermedia, porque con la liviana el cuerpo se veía cuadrado.</summary>
        public const float MiddleDistance = 46f;

        /// <summary>Raíz del jugador, a la altura de los pies.</summary>
        public readonly Transform Root;

        private readonly Transform[] _bones = new Transform[SkinnedBodyGeometry.BoneCount];
        private readonly Transform[] _skinBones;    // los del esqueleto y, con el cuerpo real, los auxiliares que giran la mitad
        private readonly Transform _body, _pelvis, _spine, _chest, _neck, _head;
        private readonly Transform _legL, _legR, _kneeL, _kneeR, _ankleL, _ankleR, _toeL, _toeR;
        private readonly Transform _armL, _armR, _elbowL, _elbowR, _wristL, _wristR;
        private readonly Transform _shadow;
        private readonly FootShade _shade;
        private readonly SkinnedMeshRenderer[] _levels = new SkinnedMeshRenderer[SkinnedBodyGeometry.FarLod + 1]; // el del medio falta con el cuerpo procedural
        private readonly ClothSway _sway;
        private readonly ClipPlayer _clips;
        private readonly LivingPose _living;
        private readonly float[] _delta = new float[Channels];
        private readonly bool[] _pinned = new bool[2];
        private readonly bool[] _wasStance = new bool[2];
        private readonly float[] _pinEnable = new float[2];
        private readonly Vector3[] _pinPosition = new Vector3[2];
        private bool _hasPose;
        private float _gaitSpeed;
        private int _level;
        private readonly float _pelvisHeight;
        private readonly float _armOutDegrees;   // cuánto se abre el brazo del cuerpo en reposo (pose en A del cuerpo importado; 0 en el procedural)
        private readonly float _ankleHeight;
        private readonly float _thighLength, _shinLength;    // largos del hueso del muslo y la pierna (m, sin escala)
        private float _phase;
        private float _amplitude;
        private float _kickTimer;
        private float _touchTimer;
        private PlayerAction _touch;
        private PlayerAction _lastAction;
        private PlayerAction _strike;
        private float _lastHeading;
        private float _limpPhase;
        private const float LimpLean = 9f, LimpRoll = 7f, LimpDip = 0.04f, LimpSwingShare = 0.6f, LimpBaseRate = 2.2f, LimpSpeedRate = 0.9f;

        /// <summary>El jugador está lesionado (cojea).</summary>
        public bool Injured { get; set; }

        /// <summary>
        /// Firmes, como los árbitros formados antes del partido: parado derecho, los brazos caídos a los costados pegados al cuerpo, los pies a la altura de los hombros y la mirada al
        /// frente. Se usa en la presentación de los equipos; no reproduce clips.
        /// </summary>
        public bool Attention { get; set; }

        /// <summary>Reloj común de los festejos (s), que pone el partido en cada fotograma: los que se abrazan saltan todos juntos.</summary>
        public static float CelebrationBeat { get; set; }

        private readonly int _personality;
        private readonly bool _isKeeper;
        private float _actionTime;

        private const float AttentionElbow = 5f, AttentionArmGap = 6f;     // codo casi estirado; los brazos cuelgan a 6° de la vertical, sin tocar el cuerpo

        private HeavyTurn _shownHeading;
        private readonly StrideTuning _turns = ViewTuning.Current.Stride;
        private bool _hasShownHeading;
        private const float MaxTurnFrame = 0.25f;
        private float _turnRoll;
        private bool _hasHeading;

        /// <summary>Construye la figura.</summary>
        /// <param name="parent">Objeto padre.</param>
        /// <param name="name">Nombre del objeto.</param>
        /// <param name="look">Colores y aspecto.</param>
        /// <param name="phaseSeed">Desfase de la zancada, para que no corran todos al compás.</param>
        /// <param name="build">Contextura: escala de la figura (1 = normal), para que no sean todos iguales.</param>
        /// <param name="ownedMeshes">Lista donde se anotan las mallas creadas, para destruirlas al cerrar la escena.</param>
        public PlayerModel(Transform parent, string name, PlayerLook look, float phaseSeed, float build, List<Mesh> ownedMeshes)
        {
            Root = Pivot(parent, name, Vector3.zero);
            Root.localScale = new Vector3(build, build, build);
            _phase = phaseSeed;

            // Sombra de contacto bajo los pies (malla y material compartidos por todos): ancla la figura al césped.
            _shadow = new GameObject("Sombra").transform;
            _shadow.SetParent(Root, false);
            _shadow.localPosition = new Vector3(0f, 0.025f, 0f);
            _shadow.localScale = ShadowScale;
            _shadow.gameObject.AddComponent<MeshFilter>().sharedMesh = MeshKit.Disc;
            var shadowRenderer = _shadow.gameObject.AddComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = Materials.Get(new Color(0.03f, 0.14f, 0.05f));
            shadowRenderer.shadowCastingMode = ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;

            // Esqueleto en reposo (rotaciones identidad): cada hueso, a su altura relativa al padre.
            for (int b = 0; b < _bones.Length; b++)
            {
                int p = SkinnedBodyGeometry.Parents[b];
                Transform owner = p < 0 ? Root : _bones[p];
                Vector3 local = SkinnedBodyGeometry.BindPositions[b] - (p < 0 ? Vector3.zero : SkinnedBodyGeometry.BindPositions[p]);
                _bones[b] = Pivot(owner, SkinnedBodyGeometry.BoneNames[b], local);
            }

            _shade = new FootShade(Root, _bones);
            BodyBone[] half = SkinnedBodyGeometry.HalfTurnBones;
            _skinBones = new Transform[SkinnedBodyGeometry.BindPoseCount];
            for (int b = 0; b < _skinBones.Length; b++)
            {
                int source = b < _bones.Length ? b : (int)half[b - _bones.Length];
                _skinBones[b] = b < _bones.Length ? _bones[b] : Pivot(_bones[source].parent, SkinnedBodyGeometry.BoneNames[source] + "_half", _bones[source].localPosition);
            }

            _body = Bone(BodyBone.Root);
            _pelvis = Bone(BodyBone.Pelvis);
            _spine = Bone(BodyBone.Spine);
            _chest = Bone(BodyBone.Chest);
            _neck = Bone(BodyBone.Neck);
            _head = Bone(BodyBone.Head);
            _legL = Bone(BodyBone.HipL);
            _legR = Bone(BodyBone.HipR);
            _kneeL = Bone(BodyBone.KneeL);
            _kneeR = Bone(BodyBone.KneeR);
            _ankleL = Bone(BodyBone.AnkleL);
            _ankleR = Bone(BodyBone.AnkleR);
            _toeL = Bone(BodyBone.ToeL);
            _toeR = Bone(BodyBone.ToeR);
            _armL = Bone(BodyBone.ShoulderL);
            _armR = Bone(BodyBone.ShoulderR);
            _elbowL = Bone(BodyBone.ElbowL);
            _elbowR = Bone(BodyBone.ElbowR);
            _wristL = Bone(BodyBone.WristL);
            _wristR = Bone(BodyBone.WristR);
            _pelvisHeight = SkinnedBodyGeometry.BindPositions[(int)BodyBone.Pelvis].y;
            Vector3 shoulder = SkinnedBodyGeometry.BindPositions[(int)BodyBone.ShoulderL], wrist = SkinnedBodyGeometry.BindPositions[(int)BodyBone.WristL];
            _armOutDegrees = Mathf.Atan2(Mathf.Abs(wrist.x - shoulder.x), Mathf.Max(0.01f, shoulder.y - wrist.y)) * Mathf.Rad2Deg;
            _personality = look.Number * 10 + look.FaceVariant;
            _isKeeper = look.Keeper;
            _clips = new ClipPlayer(_bones, look.Keeper, _personality);
            _living = new LivingPose(Root, _bones, _personality);
            _thighLength = Vector3.Distance(SkinnedBodyGeometry.BindPositions[(int)BodyBone.HipL], SkinnedBodyGeometry.BindPositions[(int)BodyBone.KneeL]);
            _shinLength = Vector3.Distance(SkinnedBodyGeometry.BindPositions[(int)BodyBone.KneeL], SkinnedBodyGeometry.BindPositions[(int)BodyBone.AnkleL]);
            _ankleHeight = SkinnedBodyGeometry.BindPositions[(int)BodyBone.AnkleL].y;

            // Varios niveles de detalle sobre el mismo esqueleto: se alterna encendiendo y apagando el renderer (el apagado no se anima ni se dibuja).
            BodySpec spec = SpecOf(look);
            _sway = SkinnedBodyGeometry.UsesAthlete && Materials.PlayerShaderAvailable ? new ClothSway(_bones) : null; // la tela suelta solo la tiene el cuerpo real
            SkinnedBodyGeometry.FaceTextured = Materials.PlayerShaderAvailable; // sin el shader de jugadores no hay textura de cara: los rasgos van por vértice
            for (int lod = 0; lod < _levels.Length; lod++)
            {
                if (lod != SkinnedBodyGeometry.MiddleLod || SkinnedBodyGeometry.UsesAthlete)
                {
                    _levels[lod] = CreateRenderer(SkinnedBodyGeometry.Build(spec, lod), LevelNames[lod], ownedMeshes);
                    _levels[lod].enabled = lod == 0;
                }
            }
        }

        private SkinnedMeshRenderer CreateRenderer(SkinnedBodyGeometry geometry, string name, List<Mesh> ownedMeshes)
        {
            Mesh mesh = BuildMesh(geometry, out Material[] materials, _sway?.Place ?? 0);
            ownedMeshes?.Add(mesh);
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.bones = _skinBones;
            skin.rootBone = _body;
            skin.sharedMaterials = materials;
            skin.quality = SkinQuality.Bone2;          // dos huesos por vértice: lo que arma la geometría
            skin.updateWhenOffscreen = false;
            skin.skinnedMotionVectors = false;
            skin.localBounds = new Bounds(RendererBoundsCenter, RendererBoundsSize);
            skin.shadowCastingMode = ShadowCastingMode.Off;
            skin.receiveShadows = false;
            return skin;
        }

        /// <summary>
        /// Elige el nivel de detalle. Solo toca los renderers cuando el estado cambia.
        /// </summary>
        /// <param name="level">0 = completo, <see cref="SkinnedBodyGeometry.MiddleLod"/> o <see cref="SkinnedBodyGeometry.FarLod"/>.</param>
        public void SetDetail(int level)
        {
            level = _levels[level] == null ? SkinnedBodyGeometry.FarLod : level;
            if (_level == level)
            {
                return;
            }

            _levels[_level].enabled = false;
            _levels[level].enabled = true;
            _level = level;
            if (level > 0)
            {
                _shade.Follow(false, 0f);
            }
        }

        /// <summary>Nivel de detalle con que está dibujado.</summary>
        public int Detail => _level;

        private static readonly string[] LevelNames = { "MallaLOD0", "MallaLOD1", "MallaLOD2" };

        private Transform Bone(BodyBone bone) => _bones[(int)bone];

        internal static BodySpec SpecOf(PlayerLook look) => new BodySpec
        {
            Shirt = look.Shirt, Secondary = look.Secondary, Pattern = (int)look.Pattern, Shorts = look.Shorts, Socks = look.Socks,
            Skin = look.Skin, Hair = look.Hair, Boots = look.Boots, Gloves = look.Gloves, HairStyle = look.HairStyle,
            FacialHair = look.FacialHair != 0 ? look.FacialHair : (look.Beard ? 1 : 0),
            Keeper = look.Keeper, Trousers = look.Trousers, LongSleeves = look.LongSleeves, Number = look.Number, Crest = look.Crest, NameSlot = look.NameSlot, FaceVariant = look.FaceVariant,
            Outfit = look.Outfit, Accent = look.Accent, Glasses = look.Glasses, Bulk = look.Bulk, Belly = look.Belly
        };

        /// <summary>
        /// Malla con huesos y poses de enlace (traslaciones, porque el reposo no tiene giros). Con el shader de jugadores, un
        /// solo material y el color por vértice; sin él, una submalla por color con el material plano.
        /// </summary>
        /// <param name="g">Cuerpo vestido.</param>
        /// <param name="materials">Recibe los materiales de la malla.</param>
        /// <param name="swayPlace">Lugar de su ropa en movimiento (<see cref="ClothSway.Place"/>), o 0 si la tela no se mueve sola.</param>
        /// <returns>La malla; la libera quien la pide.</returns>
        internal static Mesh BuildMesh(SkinnedBodyGeometry g, out Material[] materials, int swayPlace = 0)
        {
            var mesh = new Mesh { name = "Jugador" };
            for (int i = 0; swayPlace > 0 && i < g.Masks.Count; i++)
            {
                g.Masks[i] += new Vector2(0f, swayPlace); // el shader separa la parte entera (el lugar) de la fracción (los pliegues)
            }

            mesh.SetVertices(g.Vertices);
            mesh.SetColors(g.Colors);
            mesh.SetUVs(0, g.Masks);
            mesh.SetUVs(1, g.Vertices); // reposo: el shader pega pliegues y trama a la tela
            mesh.SetUVs(2, g.DecalUv);   // dorsal y escudo: proyección plana sobre la camiseta
            mesh.SetUVs(3, g.DecalData);
            mesh.SetUVs(4, g.DecalInk);
            if (g.DetailUv.Count == g.Vertices.Count)
            {
                mesh.SetUVs(5, g.DetailUv); // lugar en la textura de pliegues, cara y pelo (el cuerpo procedural no la usa)
            }

            if (swayPlace > 0 && g.Outward.Count == g.Vertices.Count)
            {
                mesh.SetTangents(g.Outward);
            }

            var weights = new BoneWeight[g.Vertices.Count];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = new BoneWeight
                {
                    boneIndex0 = g.Bone0[i], weight0 = g.Weight0[i], boneIndex1 = g.Bone1[i], weight1 = 1f - g.Weight0[i]
                };
            }

            mesh.boneWeights = weights;
            var bindposes = new Matrix4x4[SkinnedBodyGeometry.BindPoseCount];
            for (int b = 0; b < bindposes.Length; b++)
            {
                bindposes[b] = Matrix4x4.Translate(-SkinnedBodyGeometry.BindPositions[b < SkinnedBodyGeometry.BoneCount ? b : (int)SkinnedBodyGeometry.HalfTurnBones[b - SkinnedBodyGeometry.BoneCount]]);
            }

            mesh.bindposes = bindposes;
            if (Materials.PlayerShaderAvailable)
            {
                mesh.SetTriangles(g.Triangles, 0);
                materials = new[] { Materials.GetPlayer(Color.white) };
            }
            else
            {
                materials = SplitByColor(mesh, g);
            }

            mesh.SetNormals(g.MeshNormals());
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true); // ya está completa: pasa a la placa gráfica y suelta la copia en memoria (D-229)
            return mesh;
        }

        private static Material[] SplitByColor(Mesh mesh, SkinnedBodyGeometry g)
        {
            var groups = new List<List<int>>();
            var colors = new List<Color>();
            for (int t = 0; t < g.Triangles.Count; t += 3)
            {
                Color c = g.BaseColors[g.Triangles[t]];
                c.a = 1f;
                int k = colors.IndexOf(c);
                if (k < 0)
                {
                    k = colors.Count;
                    colors.Add(c);
                    groups.Add(new List<int>());
                }

                groups[k].Add(g.Triangles[t]);
                groups[k].Add(g.Triangles[t + 1]);
                groups[k].Add(g.Triangles[t + 2]);
            }

            mesh.subMeshCount = groups.Count;
            var materials = new Material[groups.Count];
            for (int k = 0; k < groups.Count; k++)
            {
                mesh.SetTriangles(groups[k], k);
                materials[k] = Materials.Get(colors[k]);
            }

            return materials;
        }

        private static Transform Pivot(Transform parent, string name, Vector3 localPosition)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            return go.transform;
        }

        /// <summary>Alguna cámara lo ve (en el último fotograma): fuera de cuadro no hace falta animarlo en cada fotograma.</summary>
        public bool OnCamera => _levels[_level] != null && _levels[_level].isVisible;

        /// <summary>Cuelga un objeto de un hueso (el banderín del asistente en la mano); sigue al hueso cuando se anima.</summary>
        /// <param name="bone">Hueso.</param>
        /// <param name="child">Objeto a colgar.</param>
        public void Attach(BodyBone bone, Transform child)
        {
            child.SetParent(_bones[(int)bone], false);
        }

        /// <summary>Solo lo mueve de lugar, sin animarlo (jugadores que no se ven).</summary>
        /// <param name="position">Posición de los pies en coordenadas de Unity.</param>
        public void MoveOnly(Vector3 position) => Root.localPosition = position;

        /// <summary>Muestra u oculta al jugador (por ejemplo, si lo expulsan).</summary>
        public void SetVisible(bool visible)
        {
            if (Root.gameObject.activeSelf != visible)
            {
                Root.gameObject.SetActive(visible);
            }
        }

        /// <summary>Coloca y anima al jugador para este fotograma (sin crear objetos).</summary>
        /// <param name="position">Posición de los pies en coordenadas de Unity.</param>
        /// <param name="headingDegrees">Orientación en grados en el plano del motor (0 = hacia +X).</param>
        /// <param name="speed">Rapidez (m/s).</param>
        /// <param name="topSpeed">Velocidad de referencia para la zancada máxima (m/s).</param>
        /// <param name="action">Acción visible.</param>
        /// <param name="lookYaw">Giro de la mirada hacia el balón (grados, positivo a la derecha).</param>
        /// <param name="diveRight">En una estirada, verdadero si se lanza hacia su derecha.</param>
        /// <param name="deltaTime">Tiempo del fotograma (s).</param>
        /// <param name="diveHeight">Altura del balón en la estirada del arquero (m).</param>
        /// <param name="holdingThrow">Espera para sacar de banda: el balón con las dos manos detrás de la cabeza.</param>
        /// <param name="holdingBall">Arquero con el balón en las manos (tras atajar o descolgar un centro).</param>
        /// <param name="lookPitch">Mirada hacia arriba (positivo) o abajo (negativo), en grados.</param>
        public void Pose(Vector3 position, float headingDegrees, float speed, float topSpeed, PlayerAction action, float lookYaw,
            bool diveRight, float deltaTime, float diveHeight = 0f, bool holdingThrow = false, bool holdingBall = false, float lookPitch = 0f)
        {
            Root.localPosition = position;
            float before = _hasShownHeading ? _shownHeading.Value : headingDegrees;
            // El cuerpo gira con peso y hasta una velocidad máxima: un cambio brusco del rumbo (un pase o un remate hacia otro lado, un choque) se ve como un giro y no como un salto.
            if (_hasShownHeading && deltaTime > 0f && deltaTime < MaxTurnFrame)
            {
                _shownHeading.Follow(Mathf.DeltaAngle(_shownHeading.Value, headingDegrees), _turns.TurnSpeed, _turns.TurnForce, deltaTime);
            }
            else
            {
                _shownHeading.Set(headingDegrees);
            }

            _hasShownHeading = true;
            Root.localRotation = Quaternion.Euler(0f, 90f - _shownHeading.Value, 0f);

            // Conserva el apoyo al frenar y evita que el busto cambie de inclinación en un solo cuadro.
            _gaitSpeed = Mathf.Lerp(speed, _gaitSpeed, Mathf.Exp(-deltaTime * (speed < _gaitSpeed ? 14f : 9f)));
            float relative = Mathf.Clamp01(_gaitSpeed / topSpeed);
            float target = speed < IdleSpeed ? 0f : Mathf.Lerp(MinSwing, MaxSwing, relative);
            _amplitude = Mathf.Lerp(_amplitude, target, 1f - Mathf.Exp(-SwingResponse * deltaTime));
            // La cadencia sale de la velocidad del suelo y del largo de la zancada (cuatro alcances por ciclo): así el pie de apoyo
            // recorre hacia atrás justo lo que avanza el cuerpo y puede quedar fijo sin estirar la pierna.
            float strideReach = (_thighLength + _shinLength) * Mathf.Sin(_amplitude * Mathf.Deg2Rad);
            float cadence = speed < IdleSpeed ? MinCadence : Mathf.Clamp(speed / (4f * Mathf.Max(strideReach, MinStrideReach)), MinCadence * 0.75f, MaxCadence * 1.25f);
            _phase += deltaTime * cadence * TwoPi;
            if (_phase > TwoPi)
            {
                _phase -= TwoPi;
            }

            bool strike = action == PlayerAction.Kick || action == PlayerAction.Pass || action == PlayerAction.Shoot;
            if (action != _lastAction && (strike || action == PlayerAction.ThrowIn))
            {
                _kickTimer = action == PlayerAction.Shoot ? ShotDuration : KickDuration;
                _strike = action;
            }

            if (action != _lastAction && (action == PlayerAction.Control || action == PlayerAction.Header))
            {
                _touchTimer = TouchDuration;
                _touch = action;
            }

            _actionTime = action == _lastAction ? _actionTime + deltaTime : 0f;
            _lastAction = action;
            float touchU = 0f; // avance del primer toque (0 = empieza, 1 = terminó)
            if (_touchTimer > 0f)
            {
                _touchTimer -= deltaTime;
                touchU = 1f - Mathf.Clamp01(_touchTimer / TouchDuration);
            }

            float u = 0f; // avance del golpeo (0 = empieza, 1 = terminó)
            if (_kickTimer > 0f)
            {
                _kickTimer -= deltaTime;
                u = 1f - Mathf.Clamp01(_kickTimer / (_strike == PlayerAction.Shoot ? ShotDuration : KickDuration));
            }

            // Zancada de base (curvas suaves: seno de la fase).
            float swing = Mathf.Sin(_phase) * _amplitude;
            float legL = -swing * (Injured ? 0.8f : 1f), legR = swing * (Injured ? 0.4f : 1f); // lesionado: arrastra una pierna
            float kneeL = _amplitude * KneeFactor * Mathf.Max(0f, Mathf.Sin(_phase + KneeLead));
            float kneeR = _amplitude * KneeFactor * Mathf.Max(0f, Mathf.Sin(_phase + Mathf.PI + KneeLead)) * (Injured ? 0.4f : 1f);
            float armL = swing * ArmFactor, armR = -swing * ArmFactor;
            float armSpreadL = -ArmSpread, armSpreadR = ArmSpread;
            float legOut = 0f; // apertura de la pierna que golpea (pase con el interior)
            float twist = 0f;  // giro de cadera
            float lean = relative * MaxLean;
            float stepWeight = Mathf.Clamp01(_amplitude / MaxSwing);
            float roll = Mathf.Cos(_phase) * 2.3f * stepWeight;
            // Dos apoyos por ciclo. La cadera baja al cargar el peso y sube al pasar sobre el pie.
            float lift = -Mathf.Cos(2f * _phase + 0.35f) * Bob * relative * 0.55f;
            float baseLegL = legL, baseLegR = legR, baseKneeL = kneeL, baseKneeR = kneeR, baseArmL = armL, baseArmR = armR;
            float baseSpreadL = armSpreadL, baseSpreadR = armSpreadR, baseLean = lean, baseLift = lift;

            if (_kickTimer > 0f && _strike != PlayerAction.ThrowIn)
            {
                if (_strike == PlayerAction.Shoot)
                {
                    // Tiro: armado amplio hacia atrás, golpe y acompañamiento; el torso se inclina sobre el balón.
                    float back = u < ShotWindUp ? Mathf.SmoothStep(0f, 1f, u / ShotWindUp) : 1f - Mathf.SmoothStep(0f, 1f, (u - ShotWindUp) / (1f - ShotWindUp));
                    float through = u < ShotWindUp ? 0f : Mathf.SmoothStep(0f, 1f, (u - ShotWindUp) / (1f - ShotWindUp));
                    legR = ShotBackSwing * back - ShotFollowThrough * through;
                    kneeR = ShotKneeBend * back;
                    legL = -8f;
                    lean = ShotLean * Mathf.Sin(u * Mathf.PI);
                    armL = -ShotArmSwing * through;
                    armSpreadL = -40f;
                    armSpreadR = 35f;
                }
                else
                {
                    // Pase: la cadera se abre y la pierna golpea con el interior (más corto que el tiro).
                    float hit = u < PassContact ? Mathf.SmoothStep(0f, 1f, u / PassContact) : 1f - Mathf.SmoothStep(0f, 1f, (u - PassContact) / (1f - PassContact));
                    legR = -PassSwing * hit + 15f * (1f - u);
                    kneeR = 20f * hit;
                    legOut = _strike == PlayerAction.Pass ? PassHipOpen * hit : 0f;
                    twist = _strike == PlayerAction.Pass ? PassTwist * hit : 0f;
                    lean = 6f;
                    armSpreadL = -25f;
                }
            }

            if (_touchTimer > 0f && _kickTimer <= 0f)
            {
                float hit = Mathf.Sin(touchU * Mathf.PI);
                if (_touch == PlayerAction.Header)
                {
                    // Cabezazo: el cuerpo se arquea hacia atrás, salta y cabecea hacia delante con los brazos abiertos.
                    float thrust = Mathf.SmoothStep(0f, 1f, touchU);
                    lean = Mathf.Lerp(HeaderArch, HeaderThrust, thrust);
                    lift = HeaderJump * hit;
                    armSpreadL = -HeaderArms;
                    armSpreadR = HeaderArms;
                    kneeL = HeaderKnee * hit;
                    kneeR = HeaderKnee * hit;
                }
                else
                {
                    // Primer toque: el muslo sube y la pierna cede hacia atrás para amortiguar el balón; los brazos se abren para el equilibrio.
                    legR = -ControlThigh * hit;
                    kneeR = ControlKnee * hit;
                    lean = ControlLean * hit;
                    armSpreadL = -ControlArms;
                    armSpreadR = ControlArms;
                }
            }

            switch (action)
            {
                case PlayerAction.Tackle:
                    lean = TackleLean * 0.4f; // entrada de pie: se agacha y estira la pierna
                    legR = -55f;
                    break;
                case PlayerAction.Slide:
                    // Barrida: deslizamiento rasante de costado, una pierna extendida al frente y la otra doblada.
                    roll = SlideRoll;
                    lean = 0f;
                    lift = -SlideDrop;
                    legR = -85f;
                    kneeR = 0f;
                    legL = -30f;
                    kneeL = 70f;
                    armL = -20f;
                    armSpreadL = -70f;
                    armR = 10f;
                    break;
                case PlayerAction.Dive:
                {
                    // Estirada hacia el palo según la altura del balón: abajo, a ras del piso; arriba, en el aire.
                    float high = Mathf.Clamp01(diveHeight / HighDiveHeight);
                    roll = (diveRight ? -1f : 1f) * Mathf.Lerp(LowDiveRoll, HighDiveRoll, high);
                    lift = Mathf.Lerp(LowDiveLift, HighDiveLift, high);
                    lean = 0f;
                    float reach = Mathf.Lerp(-120f, -175f, high);
                    armL = reach;
                    armR = reach;
                    armSpreadL = -15f;
                    armSpreadR = 15f;
                    legL = 15f;
                    legR = -10f;
                    break;
                }

                case PlayerAction.Rush:
                    // Achique: agachado, brazos abiertos para tapar el ángulo.
                    lean = RushLean;
                    lift = -0.08f;
                    armSpreadL = -RushArms;
                    armSpreadR = RushArms;
                    armL = -20f;
                    armR = -20f;
                    kneeL += 25f;
                    kneeR += 25f;
                    break;
                case PlayerAction.Feint:
                    // Amague: el cuerpo se carga de un lado al otro, con el pie sobre el balón.
                    roll = Mathf.Sin(_actionTime * MoveBeat) * FeintRoll;
                    lean = MoveLean;
                    legR = -MoveLeg * Mathf.Abs(Mathf.Sin(_actionTime * MoveBeat * 0.5f));
                    armSpreadL = -MoveArms;
                    armSpreadR = MoveArms;
                    break;
                case PlayerAction.StepOver:
                    // Bicicleta: las piernas pasan alternadas por encima del balón.
                    lean = MoveLean;
                    legR = -MoveLeg * Mathf.Sin(_actionTime * MoveBeat * 1.5f);
                    legL = MoveLeg * Mathf.Sin(_actionTime * MoveBeat * 1.5f);
                    kneeR = MoveKnee;
                    armSpreadL = -MoveArms;
                    armSpreadR = MoveArms;
                    break;
                case PlayerAction.Roulette:
                    // Ruleta: agachado y girando sobre el balón, con los brazos abiertos para el equilibrio.
                    lean = MoveLean * 1.5f;
                    roll = Mathf.Sin(_actionTime * MoveBeat) * FeintRoll * 0.5f;
                    kneeL = MoveKnee;
                    kneeR = MoveKnee;
                    armSpreadL = -MoveArms * 1.5f;
                    armSpreadR = MoveArms * 1.5f;
                    break;
                case PlayerAction.Protest:
                    // Protesta: brazos abiertos con las palmas arriba y el cuerpo que se balancea reclamando.
                    lean = -ProtestLean;
                    roll = Mathf.Sin(_actionTime * ProtestBeat) * ProtestRoll;
                    armL = -ProtestArm;
                    armR = -ProtestArm;
                    armSpreadL = -ProtestSpread + Mathf.Sin(_actionTime * ProtestBeat * 2f) * ProtestShake;
                    armSpreadR = ProtestSpread - Mathf.Sin(_actionTime * ProtestBeat * 2f) * ProtestShake;
                    break;
                case PlayerAction.Hurt:
                    // Sufre la falta: agachado sobre las dos piernas, con las manos en las rodillas y el cuerpo que se mueve al respirar hondo.
                    lean = HurtLean + Mathf.Sin(_actionTime * HurtBeat) * HurtBreath;
                    roll = HurtRoll;
                    legL = -HurtThigh;
                    legR = -HurtThigh * 0.8f;
                    kneeL = HurtKnee;
                    kneeR = HurtKnee * 0.8f;
                    armL = armR = -HurtArm;
                    armSpreadL = -HurtSpread;
                    armSpreadR = HurtSpread;
                    break;
                case PlayerAction.ShowCard:
                    // El árbitro levanta el brazo derecho con la tarjeta.
                    armR = -ShowCardArm;
                    armSpreadR = ShowCardSpread;
                    lean = 0f;
                    break;
                case PlayerAction.Charge:
                    // Choque de hombro: el cuerpo entra de costado con el brazo flexionado.
                    lean = ChargeLean;
                    roll = ChargeRoll;
                    armSpreadR = ChargeArm;
                    armR = -40f;
                    break;
                case PlayerAction.Shield:
                    // Protege el balón: cuerpo bajo y de costado, brazos abiertos para contener al rival.
                    lean = MoveLean;
                    kneeL = MoveKnee;
                    kneeR = MoveKnee;
                    armSpreadL = -ShieldArms;
                    armSpreadR = ShieldArms;
                    break;
                case PlayerAction.Stumble:
                    lean = StumbleLean;
                    roll = Mathf.Sin(_phase * 2f) * StumbleRoll;
                    armL = -30f;
                    armR = -30f;
                    armSpreadL = -StumbleArms;
                    armSpreadR = StumbleArms;
                    break;
                case PlayerAction.Celebrate:
                {
                    float wave = Mathf.Sin(_actionTime * WaveBeat) * 15f;
                    armL = -170f + wave;
                    armR = -170f - wave;
                    armSpreadL = -20f;
                    armSpreadR = 20f;
                    lean = -5f;
                    break;
                }
            }

            bool celebrating = CelebrationPoses.Handles(action);
            CelebrationPose party = default;
            if (celebrating)
            {
                party = CelebrationPoses.Get(action, _actionTime, CelebrationBeat, _personality, _isKeeper);
                armL = party.ArmL;
                armR = party.ArmR;
                armSpreadL = _armOutDegrees - party.OutL; // en reposo la malla ya trae los brazos algo abiertos
                armSpreadR = party.OutR - _armOutDegrees;
                lean = CelebrationPoses.IsRun(action) ? lean * 0.5f + party.Lean : party.Lean; // festejando se corre más erguido
                roll = CelebrationPoses.IsRun(action) ? party.Roll * PartyLean(speed) : party.Roll;
                lookYaw = 0f;   // no mira el balón: mira a la tribuna, al cielo o al piso
                lookPitch = party.Look;
                if (party.Legs)
                {
                    legL = party.LegL;
                    legR = party.LegR;
                    kneeL = party.KneeL;
                    kneeR = party.KneeR;
                    lift = party.Lift;
                }
            }

            if (holdingThrow || (_kickTimer > 0f && _strike == PlayerAction.ThrowIn))
            {
                // Saque de banda: balón con las dos manos por detrás de la nuca, espalda arqueada; al sacar, los brazos
                // pasan por encima de la cabeza hacia delante.
                float release = holdingThrow ? 0f : Mathf.SmoothStep(0f, 1f, u);
                armL = Mathf.Lerp(-200f, -110f, release);
                armR = armL;
                armSpreadL = -12f;
                armSpreadR = 12f;
                lean = Mathf.Lerp(ThrowArch, 10f, release);
                legL = -10f;
                legR = 8f;
            }
            else if (holdingBall)
            {
                // Arquero con el balón: lo sujeta contra el pecho con los dos brazos hacia delante.
                armL = HoldArm;
                armR = HoldArm;
                armSpreadL = -HoldSpread;
                armSpreadR = HoldSpread;
            }

            if (Attention && speed < IdleSpeed)
            {
                // Los brazos cuelgan de los hombros: se giran hacia adentro lo que el cuerpo trae abierto (pose en A) menos un pequeño hueco; piernas rectas y sin zancada.
                float inward = Mathf.Max(0f, _armOutDegrees - AttentionArmGap);
                armL = 0f;
                armR = 0f;
                armSpreadL = inward;
                armSpreadR = -inward;
                legL = 0f;
                legR = 0f;
                kneeL = 0f;
                kneeR = 0f;
                lean = 0f;
                baseLegL = baseLegR = baseKneeL = baseKneeR = 0f;
                baseArmL = baseArmR = 0f;
                baseSpreadL = inward;
                baseSpreadR = -inward;
                baseLean = 0f;
            }

            // Codo: algo doblado en reposo y más al correr; estirado al lanzarse, festejar o sacar de banda.
            float baseElbow = (Attention && speed < IdleSpeed) ? AttentionElbow : ElbowRest + _amplitude * ElbowRunFactor;
            float elbow = baseElbow;
            if (action == PlayerAction.Dive || action == PlayerAction.Celebrate || holdingThrow || (_kickTimer > 0f && _strike == PlayerAction.ThrowIn))
            {
                elbow = ElbowStraight;
            }
            else if (holdingBall)
            {
                elbow = ElbowHold;
            }

            float elbowR = celebrating ? party.ElbowR : elbow;
            elbow = celebrating ? party.ElbowL : elbow;

            // Amortiguación exponencial: la pose pedida se suaviza respecto de la zancada base (1 − e^(−λ·dt)), así los cambios de
            // estado (correr, frenar, girar, patear, barrer, festejar) tienen peso e inercia sin apagar el vaivén de la marcha.
            legL = Damp(ChLegL, legL, baseLegL, LegLambda, deltaTime);
            legR = Damp(ChLegR, legR, baseLegR, LegLambda, deltaTime);
            kneeL = Damp(ChKneeL, kneeL, baseKneeL, KneeLambda, deltaTime);
            kneeR = Damp(ChKneeR, kneeR, baseKneeR, KneeLambda, deltaTime);
            armL = Damp(ChArmL, armL, baseArmL, ArmLambda, deltaTime);
            armR = Damp(ChArmR, armR, baseArmR, ArmLambda, deltaTime);
            armSpreadL = Damp(ChSpreadL, armSpreadL, baseSpreadL, SpreadLambda, deltaTime);
            armSpreadR = Damp(ChSpreadR, armSpreadR, baseSpreadR, SpreadLambda, deltaTime);
            elbow = Damp(ChElbow, elbow, baseElbow, ElbowLambda, deltaTime);
            elbowR = Damp(ChElbowR, elbowR, baseElbow, ElbowLambda, deltaTime);
            lean = Damp(ChLean, lean, baseLean, LeanLambda, deltaTime);
            twist = Damp(ChTwist, twist, 0f, TwistLambda, deltaTime);
            roll = Damp(ChRoll, roll, 0f, RollLambda, deltaTime);
            lift = Damp(ChLift, lift, baseLift, LiftLambda, deltaTime);
            legOut = Damp(ChLegOut, legOut, 0f, LegOutLambda, deltaTime);
            _hasPose = true;

            _armL.localRotation = Quaternion.Euler(armL, 0f, armSpreadL);
            _armR.localRotation = Quaternion.Euler(armR, 0f, armSpreadR);
            _elbowL.localRotation = Quaternion.Euler(-elbow, 0f, 0f);
            _elbowR.localRotation = Quaternion.Euler(-elbowR, 0f, 0f);

            // Tronco: la acción (estirada, barrida, tropiezo) inclina todo el cuerpo desde los pies; la inclinación hacia
            // delante y la de la curva se reparten entre raíz, pelvis y columna, y la pelvis gira con la zancada.
            if (Injured)
            {
                // Lesionado: cojea (se inclina hacia delante, se balancea de lado y se hunde en cada paso) y camina menos suelto.
                _limpPhase += deltaTime * (LimpBaseRate + speed * LimpSpeedRate);
                float step = Mathf.Sin(_limpPhase);
                lean += LimpLean;
                roll += LimpRoll * step;
                lift -= LimpDip * Mathf.Abs(step);
                swing *= LimpSwingShare;
            }

            float course = MoveHeading ?? headingDegrees; // hacia dónde se mueve
            float bank = TurnLean(course, speed, deltaTime) * (celebrating ? PartyLean(speed) : 1f);
            float stride = swing * PelvisSwingYaw;
            _body.localPosition = new Vector3(0f, lift, 0f);
            _body.localRotation = Quaternion.Euler(lean * LeanRootShare, twist * 0.5f, roll + bank * BankRootShare);
            _pelvis.localRotation = Quaternion.Euler(0f, stride, bank * BankPelvisShare);
            _spine.localRotation = Quaternion.Euler(lean * LeanSpineShare, twist * 0.25f - stride * 0.5f, bank * BankSpineShare);
            _chest.localRotation = Quaternion.Euler(lean * LeanChestShare, twist * 0.25f - swing * ChestCounterYaw, 0f);

            bool grounded = action != PlayerAction.Dive && action != PlayerAction.Slide && action != PlayerAction.Celebrate && action != PlayerAction.Stumble && (!celebrating || party.Grounded);
            bool still = speed < IdleSpeed && _amplitude < StillAmplitude;
            bool kicking = _kickTimer > 0f && _strike != PlayerAction.ThrowIn;
            PlantFeet(legL, kneeL, legR, kneeR, legOut, lean, grounded, still, kicking, deltaTime);
            _shadow.localScale = ShadowScale * (1f - Mathf.Clamp(lift, 0f, HighDiveLift) * ShadowLiftShrink);
            bool disc = !Materials.PlanarShadowsEnabled; // con la sombra proyectada, el disco de contacto sobra
            if (_shadow.gameObject.activeSelf != disc)
            {
                _shadow.gameObject.SetActive(disc);
            }

            Look(lookYaw, lookPitch);
            // Animaciones de fútbol (Mixamo): si hay clip para lo que hace el jugador pisan la pose procedural, con fundido en los cambios.
            _clips.Suppress = Attention && speed < IdleSpeed;
            float moveYaw = MoveHeading.HasValue ? -Mathf.DeltaAngle(_shownHeading.Value, course) : 0f, spin = deltaTime > 0f ? Mathf.DeltaAngle(before, _shownHeading.Value) / deltaTime : 0f;
            _clips.Injured = Injured;
            // La mezcla de caminar, trotar y correr también sigue la transición de velocidad.
            // Al quedar quieto, se usa el reposo del clip para no seguir dando pasos en el lugar.
            float clipSpeed = speed < IdleSpeed ? speed : Mathf.Clamp(_gaitSpeed, speed * 0.85f, speed * 1.15f);
            _clips.Update(deltaTime, action, clipSpeed, moveYaw, spin, diveRight, diveHeight, holdingThrow, holdingBall);
            ShapeKick(u);
            _living.Apply(new LivingState
            {
                DeltaTime = deltaTime, Velocity = new Vector3(Mathf.Cos(course * Mathf.Deg2Rad), 0f, Mathf.Sin(course * Mathf.Deg2Rad)) * speed, LookYaw = lookYaw, LookPitch = lookPitch,
                OnBall = OnBall, Guard = Guarding, Tired = Tired, Posture = Posture, Free = _clips.Moving && !holdingThrow && !holdingBall, Attention = _clips.Suppress
            });
            if (ActWeight > 0f)
            {
                Act();
            }

            FollowHalfTurns();
            _sway?.Update(deltaTime);
            _shade.Follow(!disc && _level == 0, Airborne);
        }

        private const float InsideOpen = 38f, OutsideClose = 30f, CurveSpineLean = 9f; // grados

        /// <summary>Con qué parte del pie le pega: 1 interior, −1 exterior, 0 empeine (D-311). Se pone antes de <see cref="Pose"/>.</summary>
        public int KickFoot { get; set; }

        /// <summary>Tiro con comba: con el interior la pierna se abre y el cuerpo se vuelca para afuera; con el exterior, la punta del pie va para adentro.</summary>
        /// <param name="u">Avance del golpeo (0 a 1).</param>
        private void ShapeKick(float u)
        {
            if (KickFoot == 0 || _kickTimer <= 0f)
            {
                return;
            }

            float weight = Mathf.Sin(u * Mathf.PI);
            Transform hip = _bones[(int)BodyBone.HipR], spine = _bones[(int)BodyBone.Spine];
            hip.localRotation *= Quaternion.Euler(0f, (KickFoot > 0 ? InsideOpen : -OutsideClose) * weight, 0f);
            spine.localRotation *= Quaternion.Euler(0f, 0f, KickFoot * CurveSpineLean * weight);
        }

        /// <summary>Cuánto levantó el salto a la raíz del piso (m), para que la sombra de contacto no salte con ella. Se pone antes de <see cref="Pose"/>.</summary>
        public float Airborne { get; set; }

        private static readonly Quaternion[] ActLocal = new Quaternion[SkinnedBodyGeometry.BoneCount], ActWorld = new Quaternion[SkinnedBodyGeometry.BoneCount];
        private static readonly Vector3[] ActPoints = new Vector3[SkinnedBodyGeometry.BoneCount];

        /// <summary>Gesto que reemplaza a la pose de siempre (<see cref="ActWeight"/>): lo usan los DT.</summary>
        public FigurePose ActPose { get; set; }

        /// <summary>Cuánto manda <see cref="ActPose"/> (0 = nada; 1 = del todo). Se pone antes de <see cref="Pose"/>.</summary>
        public float ActWeight { get; set; }

        /// <summary>El gesto es solo de la cintura para arriba: las piernas siguen caminando o firmes.</summary>
        public bool ActUpper { get; set; }

        /// <summary>Con <see cref="ActUpper"/>, el torso no sigue la inclinación de la carrera: para correr con los brazos en alto.</summary>
        public bool ActSteady { get; set; }

        /// <summary>Hubo un corte de cámara y aparece en otro lado: el cuerpo no gira hasta el rumbo nuevo, ya está así.</summary>
        public void Cut()
        {
            _hasShownHeading = false;
            _gaitSpeed = 0f;
        }

        private void Act()
        {
            float amount = Mathf.SmoothStep(0f, 1f, ActWeight); // arranca y termina suave
            FigureSolver.Solve(ActPose, ActLocal, ActWorld, ActPoints);
            int first = ActUpper ? (int)BodyBone.Spine : 0, last = ActUpper ? (int)BodyBone.WristR : _bones.Length - 1;
            if (ActUpper && ActSteady)
            {
                // El torso del gesto se apoya en el piso y no en la cadera, que corriendo va inclinada: si no, los brazos en alto terminan apuntando hacia adelante.
                Quaternion hips = _bones[(int)BodyBone.Root].localRotation * _bones[(int)BodyBone.Pelvis].localRotation;
                ActLocal[(int)BodyBone.Spine] = Quaternion.Inverse(hips) * ActWorld[(int)BodyBone.Pelvis] * ActLocal[(int)BodyBone.Spine];
            }

            for (int b = first; b <= last; b++)
            {
                _bones[b].localRotation = Quaternion.Slerp(_bones[b].localRotation, ActLocal[b], amount);
            }

            if (ActUpper)
            {
                return;
            }

            Transform root = _bones[(int)BodyBone.Root], pelvis = _bones[(int)BodyBone.Pelvis];
            root.localPosition = Vector3.Lerp(root.localPosition, ActPoints[(int)BodyBone.Root], amount);
            pelvis.localPosition = Vector3.Lerp(pelvis.localPosition, ActPoints[(int)BodyBone.Pelvis] - ActPoints[(int)BodyBone.Root], amount);
        }

        /// <summary>Se abraza de frente con una persona de las livianas (el DT con el suplente), los dos ya en pose.</summary>
        /// <param name="other">La otra persona.</param>
        /// <param name="weight">Cuánto pesa sobre las poses (0 a 1).</param>
        public void Embrace(LiveFigure other, float weight)
        {
            for (int side = 0; side < 2; side++)
            {
                HugArms.Hold(_bones, side, other.Bones, side == 0, weight);
                HugArms.Hold(other.Bones, side, _bones, side == 0, weight);
            }

            SettleArms();
            other.SettleArms();
        }

        /// <summary>Acomoda la malla después de mover los brazos.</summary>
        public void SettleArms() => FollowHalfTurns();

        /// <summary>Esqueleto, para que otro lo abrace.</summary>
        internal Transform[] Bones => _bones;

        /// <summary>Los huesos auxiliares giran la mitad que el suyo (el cuaternión sumado a la identidad). Va al final de cada pose.</summary>
        private void FollowHalfTurns()
        {
            for (int b = _bones.Length; b < _skinBones.Length; b++)
            {
                Quaternion q = _bones[(int)SkinnedBodyGeometry.HalfTurnBones[b - _bones.Length]].localRotation;
                q.w += q.w < 0f ? -1f : 1f;
                _skinBones[b].localRotation = q.normalized;
            }
        }

        /// <summary>
        /// Hacia dónde se mueve, en grados del plano del motor, si no es hacia donde mira el cuerpo: retrocede o va de costado sin perder de vista la pelota (se pone antes de
        /// <see cref="Pose"/>). Sin valor, va hacia donde mira.
        /// </summary>
        public float? MoveHeading { get; set; }

        /// <summary>Marca de cerca al que tiene la pelota: agazapado y con los brazos abiertos (se pone antes de <see cref="Pose"/>).</summary>
        public bool Guarding { get; set; }

        /// <summary>Cansancio (0 a 1): respira más hondo y más rápido (se pone antes de <see cref="Pose"/>).</summary>
        public float Tired { get; set; }

        /// <summary>Qué hace con las manos si está esperando o moviéndose sin otro gesto (se pone antes de <see cref="Pose"/>).</summary>
        public Posture Posture { get; set; }

        /// <summary>Lleva la pelota en los pies: alterna la mirada entre ella y lo que tiene adelante (se pone antes de <see cref="Pose"/>).</summary>
        public bool OnBall { get; set; }

        /// <summary>El arquero tiene la jugada cerca y espera en guardia; si no, parado (se pone antes de <see cref="Pose"/>).</summary>
        public bool Alert
        {
            get => _clips.Alert;
            set => _clips.Alert = value;
        }

        /// <summary>El arquero espera arrodillado una pelota baja al cuerpo, o ya la tiene y sigue abajo (se pone antes de <see cref="Pose"/>).</summary>
        public bool Kneeling
        {
            get => _clips.Kneeling;
            set => _clips.Kneeling = value;
        }

        /// <summary>Segundos que faltan para que la pelota pase por las manos del arquero que se lanza (se pone antes de <see cref="Pose"/>).</summary>
        public float DiveIn
        {
            get => _clips.DiveIn;
            set => _clips.DiveIn = value;
        }

        /// <summary>Punto medio entre las dos manos, un poco más allá de las muñecas: donde queda la pelota agarrada.</summary>
        public Vector3 HandsCentre
        {
            get
            {
                Vector3 left = Palm(_elbowL, _wristL), right = Palm(_elbowR, _wristR);
                return (left + right) * 0.5f;
            }
        }

        private const float ChestForward = 0.34f, ChestBelowShoulders = 0.24f; // dónde se abraza la pelota de pie (m)
        private const float LyingShoulders = 0.55f, UprightShoulders = 1.1f;   // altura de los hombros tirado y ya incorporándose (m)

        /// <summary>Cuánto se incorporó en este fotograma: 0 tirado en el césped, 1 de pie.</summary>
        public float Upright => Mathf.SmoothStep(0f, 1f, ((_armL.position.y + _armR.position.y) * 0.5f - LyingShoulders) / (UprightShoulders - LyingShoulders));

        /// <summary>Dónde queda la pelota abrazada contra el pecho en este fotograma (mundo).</summary>
        public Vector3 ChestHold => (_armL.position + _armR.position) * 0.5f + Root.forward * ChestForward + Vector3.down * ChestBelowShoulders;

        private static Vector3 Palm(Transform elbow, Transform wrist) => wrist.position + (wrist.position - elbow.position).normalized * PalmLength;

        /// <summary>
        /// Lleva las dos manos a la pelota sobre la pose de este fotograma: dobla o estira cada brazo y, si la pelota queda un poco más lejos de lo que
        /// dan los brazos, arrima el cuerpo. Se llama después de <see cref="Pose"/>.
        /// </summary>
        /// <param name="ball">Centro de la pelota (mundo).</param>
        /// <param name="radius">Radio de la pelota (m).</param>
        /// <param name="weight">Cuánto pesa sobre la animación (0 a 1).</param>
        public void ReachFor(Vector3 ball, float radius, float weight)
        {
            if (weight <= 0f)
            {
                return;
            }

            float arm = (Vector3.Distance(_armL.position, _elbowL.position) + Vector3.Distance(_elbowL.position, _wristL.position) + PalmLength) * ReachLimit;
            Vector3 shoulders = (_armL.position + _armR.position) * 0.5f;
            float beyond = Vector3.Distance(shoulders, ball) - arm;
            if (beyond > 0f)
            {
                Vector3 closer = (ball - shoulders).normalized * Mathf.Min(beyond, MaxBodyShift) * weight;
                closer.y = Mathf.Max(closer.y, -MaxBodyDrop);
                Root.position += closer;
            }

            // Una mano de cada lado de la pelota, en la dirección en que ya están separadas.
            Vector3 apart = _wristR.position - _wristL.position;
            Vector3 toward = (ball - shoulders).normalized;
            apart -= toward * Vector3.Dot(apart, toward);
            apart = apart.sqrMagnitude > 1e-4f ? apart.normalized * radius : Root.right * radius;
            ReachArm(_armL, _elbowL, _wristL, ball - apart, weight);
            ReachArm(_armR, _elbowR, _wristR, ball + apart, weight);
            FollowHalfTurns();
        }

        /// <summary>Cinemática inversa de un brazo: primero el codo, para que el largo alcance justo; después el hombro, para apuntar.</summary>
        private static void ReachArm(Transform shoulder, Transform elbow, Transform wrist, Vector3 target, float weight)
        {
            Vector3 aim = target - shoulder.position;
            float distance = aim.magnitude;
            if (distance < 1e-3f)
            {
                return;
            }

            target -= aim / distance * Mathf.Min(PalmLength, distance * 0.5f); // la muñeca queda antes que la palma
            float upper = Vector3.Distance(shoulder.position, elbow.position), fore = Vector3.Distance(elbow.position, wrist.position);
            float reach = Mathf.Clamp(Vector3.Distance(shoulder.position, target), Mathf.Abs(upper - fore) + 1e-3f, (upper + fore) * ReachLimit);
            Vector3 toShoulder = shoulder.position - elbow.position, toWrist = wrist.position - elbow.position;
            Vector3 hinge = Vector3.Cross(toShoulder, toWrist);
            hinge = hinge.sqrMagnitude > 1e-8f ? hinge.normalized : shoulder.right;
            float wanted = Mathf.Acos(Mathf.Clamp((upper * upper + fore * fore - reach * reach) / (2f * upper * fore), -1f, 1f)) * Mathf.Rad2Deg;
            float bend = (wanted - Vector3.Angle(toShoulder, toWrist)) * weight;
            elbow.rotation = Quaternion.AngleAxis(bend, hinge) * elbow.rotation;
            Quaternion turn = Quaternion.FromToRotation(wrist.position - shoulder.position, target - shoulder.position);
            shoulder.rotation = Quaternion.Slerp(Quaternion.identity, turn, weight) * shoulder.rotation;
        }

        private const float PalmLength = 0.09f, MaxBodyShift = 0.6f, MaxBodyDrop = 0.25f;

        /// <summary>Suaviza la diferencia entre la pose pedida y la base de la zancada; el primer fotograma salta directo a la pose.</summary>
        private float Damp(int channel, float target, float baseValue, float lambda, float deltaTime)
        {
            float delta = target - baseValue;
            _delta[channel] = _hasPose ? _delta[channel] + (delta - _delta[channel]) * (1f - Mathf.Exp(-lambda * deltaTime)) : delta;
            return baseValue + _delta[channel];
        }

        /// <summary>
        /// Apoyo de los pies. Primero se pone la pose procedural de las piernas y la pelvis sube o baja lo justo para que el pie más
        /// bajo toque el suelo; después, mientras cada pie está en apoyo, se ancla donde aterrizó (<see cref="PinFoot"/>); por último,
        /// la suela queda paralela al césped y la puntera se dobla al despegar.
        /// </summary>
        private void PlantFeet(float legL, float kneeL, float legR, float kneeR, float legOut, float lean, bool grounded, bool still, bool kicking, float deltaTime)
        {
            _legL.localRotation = Quaternion.Euler(legL, 0f, 0f);
            _legR.localRotation = Quaternion.Euler(legR, -legOut, 0f);
            _kneeL.localRotation = Quaternion.Euler(kneeL, 0f, 0f);
            _kneeR.localRotation = Quaternion.Euler(kneeR, 0f, 0f);
            float trunk = lean * LeanRootShare;
            Foot(_ankleL, _toeL, legL, kneeL, trunk, grounded);
            Foot(_ankleR, _toeR, legR, kneeR, trunk, grounded);
            _pelvis.localPosition = new Vector3(0f, _pelvisHeight, 0f);
            if (grounded)
            {
                float scale = Mathf.Max(Root.lossyScale.y, 1e-4f);
                float lowest = Mathf.Min(_ankleL.position.y, _ankleR.position.y) - Root.position.y;
                float drop = Mathf.Clamp(_ankleHeight - lowest / scale, -MaxPelvisDrop, MaxPelvisDrop);
                _pelvis.localPosition = new Vector3(0f, _pelvisHeight + drop, 0f);
            }

            float hipL = legL, hipR = legR, bendL = kneeL, bendR = kneeR;
            PinFoot(0, _legL, _kneeL, _ankleL, ref hipL, ref bendL, 0f, grounded, still, kicking, deltaTime);
            PinFoot(1, _legR, _kneeR, _ankleR, ref hipR, ref bendR, -legOut, grounded, still, kicking, deltaTime);
            Foot(_ankleL, _toeL, hipL, bendL, trunk, grounded);
            Foot(_ankleR, _toeR, hipR, bendR, trunk, grounded);
        }

        /// <summary>
        /// Anclaje de un pie (foot locking). Mientras dura el apoyo (media zancada, o siempre si el jugador está parado, o el pie de
        /// apoyo al patear) se guarda dónde aterrizó el botín y cada fotograma se resuelven la cadera y la rodilla para que el tobillo
        /// vuelva a ese punto del césped: no patina aunque el cuerpo avance. La cinemática inversa es de dos huesos, en el plano de la
        /// pierna, con ley de cosenos; la fuerza del anclaje sube y baja en las puntas del apoyo para mezclarse sin saltos con la
        /// pose procedural, y se suelta si el punto queda fuera de alcance.
        /// </summary>
        private void PinFoot(int foot, Transform hip, Transform knee, Transform ankle, ref float hipPitch, ref float kneeBend, float hipYaw,
            bool grounded, bool still, bool kicking, float deltaTime)
        {
            bool inStance;
            float progress = 0.5f;
            if (still || kicking)
            {
                inStance = !kicking || foot == 0; // al patear con la derecha, la izquierda apoya
            }
            else
            {
                float q = Mathf.Repeat(foot == 1 ? _phase + HalfPi : _phase - HalfPi, TwoPi); // la derecha apoya con cos(fase) > 0
                inStance = q < Mathf.PI;
                progress = q / Mathf.PI;
            }

            float ramp = !inStance ? 0f : progress < StanceRampIn ? progress / StanceRampIn : progress > StanceRampOut ? (1f - progress) / (1f - StanceRampOut) : 1f;
            _pinEnable[foot] = Mathf.Lerp(_pinEnable[foot], grounded ? 1f : 0f, 1f - Mathf.Exp(-PinEnableLambda * deltaTime));
            float weight = ramp * _pinEnable[foot];
            if (!inStance)
            {
                _pinned[foot] = false;
            }
            else if (!_pinned[foot] && weight > 0.001f)
            {
                Vector3 at = ankle.position; // donde aterrizó con la pose procedural
                at.y = Root.position.y + _ankleHeight * Mathf.Max(Root.lossyScale.y, 1e-4f);
                _pinPosition[foot] = at;
                _pinned[foot] = true;
            }

            if (!_pinned[foot] || weight <= 0.001f)
            {
                return;
            }

            Vector3 d = _pelvis.InverseTransformPoint(_pinPosition[foot]) - hip.localPosition;
            float reach = d.magnitude;
            if (reach > (_thighLength + _shinLength) * ReachLimit)
            {
                _pinned[foot] = false; // fuera de alcance: se suelta y sigue la pose procedural
                return;
            }

            reach = Mathf.Max(reach, Mathf.Abs(_thighLength - _shinLength) + 0.001f);
            Vector3 toTarget = d / Mathf.Max(d.magnitude, 1e-5f);
            float cosHip = Mathf.Clamp((_thighLength * _thighLength + reach * reach - _shinLength * _shinLength) / (2f * _thighLength * reach), -1f, 1f);
            float hipOffset = Mathf.Acos(cosHip); // cuánto se adelanta el muslo respecto de la línea cadera–tobillo
            float cosKnee = Mathf.Clamp((_thighLength * _thighLength + _shinLength * _shinLength - reach * reach) / (2f * _thighLength * _shinLength), -1f, 1f);
            float bend = (Mathf.PI - Mathf.Acos(cosKnee)) * Mathf.Rad2Deg; // la rodilla dobla hacia atrás
            Vector3 axis = Vector3.Cross(toTarget, Vector3.forward);
            axis = axis.sqrMagnitude < 1e-6f ? new Vector3(-1f, 0f, 0f) : axis.normalized;
            Vector3 thigh = toTarget * Mathf.Cos(hipOffset) + Vector3.Cross(axis, toTarget) * Mathf.Sin(hipOffset);
            float roll = Mathf.Asin(Mathf.Clamp(thigh.x, -1f, 1f)) * Mathf.Rad2Deg;
            float pitch = Mathf.Atan2(-thigh.z, -thigh.y) * Mathf.Rad2Deg;
            hipPitch = Mathf.Lerp(hipPitch, pitch, weight);
            kneeBend = Mathf.Lerp(kneeBend, bend, weight);
            hip.localRotation = Quaternion.Euler(hipPitch, hipYaw * (1f - weight), roll * weight);
            knee.localRotation = Quaternion.Euler(kneeBend, 0f, 0f);
        }

        private static void Foot(Transform ankle, Transform toe, float hip, float knee, float trunk, bool grounded)
        {
            float plant = grounded ? Mathf.Clamp01(1f - knee / PlantKneeLimit) : 0f;
            float flat = -(hip + knee + trunk);
            ankle.localRotation = Quaternion.Euler(Mathf.Clamp(flat * plant, AnkleMin, AnkleMax), 0f, 0f);
            float push = grounded ? Mathf.Clamp((hip - ToePushFrom) * ToePushShare, 0f, ToeMaxBend) : 0f;
            toe.localRotation = Quaternion.Euler(-push, 0f, 0f);
        }

        /// <summary>Mirada al balón: el cuello toma una parte del giro y la cabeza el resto, cada uno con su tope.</summary>
        private void Look(float yaw, float pitch)
        {
            yaw = Mathf.Clamp(yaw, -MaxLook, MaxLook);
            float neckYaw = Mathf.Clamp(yaw * NeckLookShare, -NeckMaxYaw, NeckMaxYaw);
            float headYaw = Mathf.Clamp(yaw - neckYaw, -HeadMaxYaw, HeadMaxYaw);
            float neckPitch = Mathf.Clamp(pitch * NeckLookShare, -NeckMaxDown, NeckMaxUp);
            float headPitch = Mathf.Clamp(pitch - neckPitch, -HeadMaxDown, HeadMaxUp);
            _neck.localRotation = Quaternion.Euler(-neckPitch, neckYaw, 0f);
            _head.localRotation = Quaternion.Euler(-headPitch, headYaw, 0f);
        }

        private static float PartyLean(float speed) => Mathf.Clamp01((speed - PartyLeanFrom) / (PartyLeanFull - PartyLeanFrom));

        /// <summary>
        /// Inclinación hacia dentro de la curva, como un corredor real: proporcional a velocidad × giro,
        /// suavizada para que no tiemble con los cambios bruscos de orientación.
        /// </summary>
        private float TurnLean(float headingDegrees, float speed, float deltaTime)
        {
            if (!_hasHeading || deltaTime <= 0f)
            {
                _hasHeading = true;
                _lastHeading = headingDegrees;
                return _turnRoll;
            }

            float turnRate = Mathf.DeltaAngle(_lastHeading, headingDegrees) * Mathf.Deg2Rad / deltaTime;
            _lastHeading = headingDegrees;
            float target = Mathf.Atan(speed * turnRate / Gravity) * Mathf.Rad2Deg * TurnLeanShare;
            target = Mathf.Clamp(target, -MaxTurnLean, MaxTurnLean);
            _turnRoll = Mathf.Lerp(_turnRoll, target, 1f - Mathf.Exp(-TurnLeanResponse * deltaTime));
            return _turnRoll;
        }
    }
}
