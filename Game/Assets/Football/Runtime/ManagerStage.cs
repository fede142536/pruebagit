using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Football.Game
{
    /// <summary>
    /// Escenario de la creación del DT: la persona elegida, de cuerpo entero, al borde del césped de un estadio de noche con su hinchada cantando detrás. Tiene cámara propia sobre
    /// una textura que se muestra en la interfaz. El DT actúa solo (<see cref="CoachActing"/>), la tela de su ropa se mueve y, al cambiarlo de cara o de ropa, da una vuelta.
    /// </summary>
    public sealed class ManagerStage
    {
        private const int TextureHeight = 640, CrowdPeople = 9, CrowdPhoto = 1024, Seed = 11;
        private const float CameraDistance = 5.4f, CameraHeight = 1.32f, LookHeight = 0.99f, CameraFov = 23f, CameraFar = 70f, CameraDrift = 0.12f, CameraDriftRate = 0.21f;
        private const float StageDepth = -650f, FacingCamera = 180f, RestTurn = 13f, RestRate = 0.23f, TurnSeconds = 1.15f, FullTurn = 360f, Height = 1.02f;
        // Decorado (m): el DT en el origen, la cancha hacia el fondo y la tribuna del otro lado.
        private const float GrassFrom = -4f, GrassTo = 30f, GrassHalf = 22f, StripeStep = 3.4f, LineAt = 0.75f, LineWidth = 0.11f, BoardAt = 30f, BoardHeight = 0.95f, BoardLength = 5.2f;
        private const float StandAt = 32f, StepDepth = 0.85f, StepHeight = 0.42f, StandBase = 1.1f, SeatSpacing = 0.56f, SeatJitter = 0.13f, SeatHalf = 11f, FanTone = 0.62f, FanToneSpread = 0.22f;
        private const int Steps = 15, BoardCount = 5;
        private const float LampAt = 47f, LampHeight = 10.1f, LampGlow = 5.5f, LampStep = 6.2f, ContactRadius = 0.62f, CrowdSing = 0.8f, BeatRate = 1.05f, Wind = 0.4f;
        private static readonly Color Night = new Color(0.03f, 0.05f, 0.1f), GrassLight = new Color(0.2f, 0.46f, 0.2f), GrassDark = new Color(0.165f, 0.4f, 0.175f), Chalk = new Color(0.9f, 0.92f, 0.9f), Concrete = new Color(0.12f, 0.13f, 0.17f), Lamp = new Color(1f, 0.97f, 0.88f);
        private static readonly int MoodId = Shader.PropertyToID("_FootballCrowdMood"), CrowdId = Shader.PropertyToID("_FootballCrowd"), PitchId = Shader.PropertyToID("_FootballCrowdPitch"), GapId = Shader.PropertyToID("_FootballCrowdGap"), CheerId = Shader.PropertyToID("_FootballCheer");

        private readonly GameObject _root;
        private readonly Camera _camera;
        private readonly RenderTexture _texture;
        private readonly List<Mesh> _wear = new List<Mesh>();
        private readonly CoachActing _acting = new CoachActing(Seed);
        private LiveFigure _figure;
        private PlayerModel _plain;   // calidad BAJA: el cuerpo procedural, sin poses propias
        private CrowdAtlas _crowd;
        private GameObject _fans;
        private Mesh _fansMesh;
        private float _clock, _turn = 1f, _beat;
        private bool _visible;

        /// <summary>Arma el escenario y el recuadro de la interfaz donde se ve.</summary>
        /// <param name="uiParent">Padre de la interfaz.</param>
        /// <param name="center">Centro del recuadro.</param>
        /// <param name="size">Tamaño del recuadro.</param>
        public ManagerStage(Transform uiParent, Vector2 center, Vector2 size)
        {
            _root = new GameObject("EscenarioDT");
            _root.transform.position = new Vector3(0f, StageDepth, 0f);
            _texture = new RenderTexture(Mathf.RoundToInt(TextureHeight * size.x / size.y), TextureHeight, 24) { antiAliasing = 2 };
            _texture.Create();
            var eye = new GameObject("CamaraDT");
            eye.transform.SetParent(_root.transform, false);
            _camera = eye.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Night;
            _camera.fieldOfView = CameraFov;
            _camera.nearClipPlane = 0.5f;
            _camera.farClipPlane = CameraFar;
            _camera.allowHDR = false;
            _camera.targetTexture = _texture;
            _camera.enabled = false;
            Aim();
            BuildGround();

            var go = new GameObject("DT3D", typeof(RectTransform));
            go.transform.SetParent(uiParent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = center;
            rect.sizeDelta = size;
            var image = go.AddComponent<RawImage>();
            image.texture = _texture;
            image.raycastTarget = false;
        }

        private void Aim()
        {
            _camera.transform.localPosition = new Vector3(Mathf.Sin(_clock * CameraDriftRate) * CameraDrift, CameraHeight, -CameraDistance);
            _camera.transform.LookAt(_root.transform.position + new Vector3(0f, LookHeight, 0f));
        }

        private void BuildGround()
        {
            var batches = new Dictionary<Color, MeshMerge>();
            void Box(Color color, Vector3 at, Vector3 size)
            {
                if (!batches.TryGetValue(color, out MeshMerge batch))
                {
                    batches[color] = batch = new MeshMerge();
                }

                batch.Add(MeshKit.Box, at, Quaternion.identity, size, color);
            }

            int stripe = 0;
            for (float z = GrassFrom; z < GrassTo; z += StripeStep, stripe++)
            {
                Box(stripe % 2 == 0 ? GrassLight : GrassDark, new Vector3(0f, -0.05f, z + StripeStep * 0.5f), new Vector3(GrassHalf * 2f, 0.1f, StripeStep));
            }

            Box(Chalk, new Vector3(0f, 0.002f, LineAt), new Vector3(GrassHalf * 2f, 0.006f, LineWidth));
            for (int i = 0; i < BoardCount; i++)
            {
                Box(i % 2 == 0 ? UiTheme.AccentDark : UiTheme.Gold, new Vector3((i - (BoardCount - 1) * 0.5f) * BoardLength, BoardHeight * 0.5f, BoardAt), new Vector3(BoardLength, BoardHeight, 0.12f));
            }

            for (int s = 0; s < Steps; s++)
            {
                float top = StandBase + s * StepHeight;
                Box(s % 2 == 0 ? Concrete : Concrete * 0.82f, new Vector3(0f, top * 0.5f, StandAt + s * StepDepth), new Vector3(GrassHalf * 2f, top, StepDepth));
            }

            foreach (KeyValuePair<Color, MeshMerge> batch in batches)
            {
                Place("Decorado", batch.Value.Build(), Materials.Get(batch.Key));
            }

            Material glow = Materials.GetGlow();
            if (glow != null)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Glow(new Vector3(i * LampStep, LampHeight, LampAt), Quaternion.identity, LampGlow, Lamp, glow);
                }

                Glow(new Vector3(0f, 0.012f, 0f), Quaternion.Euler(90f, 0f, 0f), ContactRadius * 2f, new Color(0f, 0f, 0f, 0.75f), glow); // sombra de contacto
            }
        }

        private GameObject Place(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go;
        }

        private void Glow(Vector3 at, Quaternion turn, float size, Color color, Material material)
        {
            var mesh = new Mesh { name = "Resplandor" };
            float h = size * 0.5f;
            mesh.SetVertices(new List<Vector3> { new Vector3(-h, -h, 0f), new Vector3(-h, h, 0f), new Vector3(h, h, 0f), new Vector3(h, -h, 0f) });
            mesh.SetUVs(0, new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) });
            mesh.SetColors(new List<Color> { color, color, color, color });
            mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);
            mesh.RecalculateBounds();
            Transform t = Place("Resplandor", mesh, material).transform;
            t.localPosition = at;
            t.localRotation = turn;
        }

        /// <summary>Viste a la tribuna con los colores de un club: todos son hinchas suyos.</summary>
        /// <param name="first">Camiseta titular.</param>
        /// <param name="second">Camiseta suplente.</param>
        public void SetClub(KitColors first, KitColors second)
        {
            FreeCrowd();
            _first = first;
            _second = second;
            _hasClub = true;
        }

        private KitColors _first, _second;
        private bool _hasClub;

        /// <summary>La hinchada se retrata un cuadro después de abrir la pantalla: primero aparece el DT.</summary>
        private void DressCrowd()
        {
            _crowd = new CrowdAtlas(_first, _second, CrowdPeople, CrowdPhoto);
            var sheet = new FanSheet();
            int columns = Mathf.RoundToInt(SeatHalf * 2f / SeatSpacing);
            for (int s = 0; s < Steps; s++)
            {
                for (int c = 0; c < columns; c++)
                {
                    uint h = FanShapes.Mix((s * 977 + c) * 31 + Seed);
                    float a = (h & 1023) / 1023f, b = ((h >> 10) & 1023) / 1023f, d = ((h >> 20) & 1023) / 1023f, tone = FanTone * (1f - FanToneSpread * a);
                    var feet = new Vector3(-SeatHalf + (c + 0.5f * (s % 2)) * SeatSpacing + (b - 0.5f) * SeatJitter, StandBase + s * StepHeight, StandAt + s * StepDepth);
                    sheet.Add(feet, (int)(d * 0.999f * _crowd.Looks.Length), (h >> 30) % 2 == 0, 0.6f + 0.4f * b, false, a * CrowdSing, Mathf.Repeat(b + d, 1f), new Color(tone, tone, tone * 1.06f, 1f));
                }
            }

            _fansMesh = sheet.Build();
            _fans = Place("Hinchada", _fansMesh, _crowd.Material);
        }

        private void FreeCrowd()
        {
            if (_crowd == null)
            {
                return;
            }

            _crowd.Destroy();
            _crowd = null;
            Object.Destroy(_fans);
            Object.Destroy(_fansMesh);
        }

        /// <summary>Viste al DT.</summary>
        /// <param name="look">Aspecto.</param>
        /// <param name="turn">Da una vuelta para mostrarse.</param>
        public void SetLook(PlayerLook look, bool turn)
        {
            var old = new List<Mesh>(_wear);
            _wear.Clear();
            if (!SkinnedBodyGeometry.UsesAthlete || !Materials.PlayerShaderAvailable)
            {
                Forget();
                _plain = new PlayerModel(_root.transform, "DT", look, 0f, Height, _wear);
            }
            else
            {
                if (_figure == null)
                {
                    Forget();
                    _figure = new LiveFigure(_root.transform, "DT", null, System.Array.Empty<Material>(), true);
                    _figure.Root.localScale = Vector3.one * Height;
                }

                Mesh mesh = PlayerModel.BuildMesh(SkinnedBodyGeometry.Build(PlayerModel.SpecOf(look)), out Material[] materials, _figure.ClothPlace);
                _wear.Add(mesh);
                _figure.Wear(mesh, materials);
                if (turn)
                {
                    _turn = 0f;
                    _acting.FixClothes();
                }
            }

            foreach (Mesh mesh in old)
            {
                Object.Destroy(mesh);
            }

            Update(0f);
        }

        private void Forget()
        {
            if (_plain != null)
            {
                Object.Destroy(_plain.Root.gameObject);
                _plain = null;
            }

            if (_figure != null)
            {
                Object.Destroy(_figure.Root.gameObject);
                _figure = null;
            }
        }

        /// <summary>Enciende o apaga el escenario; apagado no cuesta nada y libera la foto de la hinchada.</summary>
        /// <param name="visible">Verdadero para verlo.</param>
        public void SetVisible(bool visible)
        {
            _visible = visible;
            _camera.enabled = visible;
            _root.SetActive(visible);
            if (!visible)
            {
                FreeCrowd();
            }
        }

        /// <summary>Avanza un cuadro.</summary>
        /// <param name="deltaTime">Tiempo del cuadro (s).</param>
        public void Update(float deltaTime)
        {
            if (!_visible)
            {
                return;
            }

            _clock += deltaTime;
            Aim();
            float rest = FacingCamera + Mathf.Sin(_clock * RestRate) * RestTurn;
            if (_figure != null)
            {
                _turn = Mathf.Min(1f, _turn + deltaTime / TurnSeconds);
                float back = 1f - _turn;
                _figure.Root.localRotation = Quaternion.Euler(0f, rest - FullTurn * back * back * back, 0f); // arranca rápido y frena: la ropa sigue de largo
                _acting.Update(deltaTime);
                _figure.Show(_acting.Current);
                _figure.MoveCloth(deltaTime);
                ClothSway.Push();
            }
            else
            {
                _plain?.Pose(Vector3.zero, 90f - rest, 0f, 1f, Football.Core.MatchCore.PlayerAction.Idle, 0f, false, deltaTime);
            }

            if (_crowd != null)
            {
                _crowd.Tick();
                _beat += deltaTime * BeatRate;
                // Los partidos ponen estos valores al armarse; aquí la única tribuna está al fondo.
                Shader.SetGlobalVector(PitchId, new Vector4(GrassHalf * 2f, LineAt, 0f, 0f));
                Shader.SetGlobalVector(CrowdId, new Vector4(0f, 0f, CrowdSing, 0f));
                Shader.SetGlobalVector(MoodId, new Vector4(0f, _beat, Wind, 0f));
                Shader.SetGlobalVector(GapId, Vector4.zero);
                Shader.SetGlobalVector(CheerId, Vector4.zero);
            }
            else if (_hasClub && deltaTime > 0f && CrowdAtlas.Available)
            {
                DressCrowd();
            }
        }
    }
}
